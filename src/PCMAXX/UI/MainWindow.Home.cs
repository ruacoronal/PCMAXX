using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;

namespace PCMAXX
{
    // Genel bakış: konuların durumu, kartlar, kadran ve gereken sayfaya yönlendirme
    public sealed partial class MainWindow
    {
        // Taramanın baktığı bir konu. Kartı ve sayfası vardır; öncelik sırasıyla dizilir.
        private sealed class Step
        {
            public string Id, Title, Text;
            public bool Known;                  // Bakıldı ve sonucu belli
            public bool Attention;              // Kullanıcının yapabileceği bir şey var
            public string Headline, Advice;     // Tek konu buysa
            public string First;                // Birden çok konu varsa ilk adım
            public string Clip = "clean";
            public Mood Mood = Mood.Neutral;
            public Action Open;
        }

        // Kadranın o an ne yapacağı
        private enum PrimaryAction { None, Scan, StopScan, Update, OpenList, Open, Stop, Restart }

        private const long WorthCleaning = 200L * 1024 * 1024;
        private const int ManyStartupPrograms = 8;

        private static readonly Brush AttentionBrush = Frozen(0xD9, 0x6C, 0x00), GoodBrush = Frozen(0x0B, 0x8F, 0x62);

        private static Brush Frozen(byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private PrimaryAction primary = PrimaryAction.None;
        private string dialNote = "";
        private string waitLabel = Lang.T("Bekleyin");            // Kadran düğme değilken üzerinde yazan
        private bool showPercent;
        private Step nextStep;                            // Kadranın götüreceği konu

        private void InitializeHome()
        {
            Resources["Clip.updates"] = Clips.Still("updates");
            PrimaryButton.Click += async delegate { await RunPrimary(); };
            dial.Gauge.Changed += OnProgress;
            QuickButton.Click += async delegate { await Scan(false); };
            FullButton.Click += async delegate { await Scan(true); };
            foreach (Step step in Steps())
            {
                Action open = step.Open;
                Find<Button>("Card" + step.Id).Click += delegate { open(); };
            }
        }

        // Aynı bilgi iki yerden istenirse süren okuma paylaşılır.
        private static Task Once(ref Task running, Func<Task> load)
        {
            return running != null && !running.IsCompleted ? running : (running = load());
        }

        private List<Step> Steps()
        {
            string unknown = Lang.T("Detaylı taramada bakılır");
            int left = Recommended, optional = updates.Count(u => u.Selectable) - left, problems = inventory.Problems.Count;
            long junkSize = junk == null ? 0 : junk.Where(j => j.Selected).Sum(j => j.Size);
            long cleanSize = cleanable == null ? 0 : cleanable.Where(c => c.Selected).Sum(c => c.Size);
            int startup = performance == null ? 0 : performance.Startup.Count(s => s.Enabled);
            double free = performance == null || performance.DiskSize <= 0 ? 1 : (double)performance.DiskFree / performance.DiskSize;
            int newApps = appUpdates == null ? 0 : appUpdates.Count(u => u.Selectable);
            bool full = free < 0.1, failing = performance != null && performance.DiskWarning;

            return new List<Step>
            {
                new Step
                {
                    Id = "Updates", Title = Lang.T("Güncellemeler"), Open = () => NavUpdates.IsChecked = true, Clip = "updates",
                    Known = scanned && updateFailure == null, Attention = scanned && left > 0,
                    Text = scanning ? Lang.T("Aranıyor") : updateFailure != null ? Lang.T("Denetlenemedi") : !scanned ? Lang.T("Henüz bakılmadı") : left == 0 ? (optional == 0 ? Lang.T("Sürücüler güncel") : Lang.T("Güncel, {0} isteğe bağlı", optional)) : Lang.T("{0} güncelleme hazır", left),
                    Headline = Lang.T("{0} güncelleme var", left), Advice = Lang.T("{0} sürücü tarandı. Güncellemelerin hepsi Windows Update'ten gelir.", inventory.Drivers.Count),
                    First = Lang.T("Önce sürücüleri güncelleyin.")
                },
                new Step
                {
                    Id = "Problems", Title = Lang.T("Sorun giderici"), Open = () => NavProblems.IsChecked = true, Clip = "warn", Mood = Mood.Attention,
                    Known = scanned && inventoryFailure == null, Attention = scanned && problems > 0,
                    Text = scanning ? Lang.T("Cihazlar denetleniyor") : inventoryFailure != null ? Lang.T("Okunamadı") : !scanned ? Lang.T("Henüz bakılmadı") : problems == 0 ? Lang.T("Cihazlar çalışıyor") : Lang.T("{0} sorunlu cihaz", problems),
                    Headline = Lang.T("{0} cihazda sorun var", problems), Advice = Lang.T("Sorun gidericiyi deneyebilirsiniz."), First = Lang.T("Önce sorunlu cihazı onarmayı deneyin.")
                },
                new Step
                {
                    Id = "Apps", Title = Lang.T("Program güncellemeleri"), Open = OpenAppUpdates, Clip = "updates",
                    Known = appUpdates != null && !readingAppUpdates, Attention = !readingAppUpdates && newApps > 0,
                    Text = readingAppUpdates ? Lang.T("Aranıyor") : appUpdateFailure != null ? Lang.T("Denetlenemedi") : appUpdates == null ? unknown : newApps == 0 ? (appUpdates.Incomplete ? Lang.T("Liste eksik") : Lang.T("Yeni sürüm yok")) : Lang.T("{0} yeni sürüm", newApps),
                    Headline = Lang.T("{0} programın yeni sürümü var", newApps), Advice = Lang.T("Hangilerinin güncelleneceğini Uygulamalar sayfasında seçersiniz."), First = Lang.T("Önce programlarınızı güncelleyin.")
                },
                new Step
                {
                    Id = "Junk", Title = Lang.T("Gereksiz dosyalar"), Open = () => OpenCleaner(TabJunk),
                    Known = junk != null && !readingJunk, Attention = !readingJunk && junkSize >= WorthCleaning,
                    Text = readingJunk ? Lang.T("Hesaplanıyor") : junk == null ? unknown : junkSize == 0 ? Lang.T("Temiz") : junkSize < WorthCleaning ? Lang.T("Yalnızca {0}", Format.Bytes(junkSize)) : Lang.T("{0} temizlenebilir", Format.Bytes(junkSize)),
                    Headline = Lang.T("{0} temizlenebilir", Format.Bytes(junkSize)), Advice = Lang.T("Neyin silineceğini temizleyicide seçersiniz."), First = Lang.T("Önce gereksiz dosyaları temizleyin.")
                },
                new Step
                {
                    Id = "Clean", Title = Lang.T("Eski sürücüler"), Open = () => OpenCleaner(TabDevices),
                    Known = cleanable != null && !readingClean, Attention = !readingClean && cleanSize >= WorthCleaning,
                    Text = readingClean ? Lang.T("Aranıyor") : cleanable == null ? unknown : cleanable.Count == 0 ? Lang.T("Kalıntı yok")
                        : cleanSize >= WorthCleaning ? Lang.T("{0} temizlenebilir", Format.Bytes(cleanSize)) : Lang.T("{0} küçük kalıntı", cleanable.Count),
                    Headline = Lang.T("Eski sürücüler {0} yer kaplıyor", Format.Bytes(cleanSize)), Advice = Lang.T("Yenisi kurulu olan eski sürücü paketlerini silebilirsiniz."), First = Lang.T("Önce eski sürücü paketlerini temizleyin.")
                },
                new Step
                {
                    Id = "Large", Title = Lang.T("Büyük dosyalar"), Open = () => OpenCleaner(TabLarge),
                    Known = large != null && !readingLarge, Attention = !readingLarge && full && large != null && large.Count > 0,
                    Text = readingLarge ? Lang.T("Aranıyor") : large == null ? unknown : large.Count == 0 ? Lang.T("Büyük dosya yok") : Lang.T("{0} dosya, {1}", large.Count, Format.Bytes(large.Sum(f => f.Size))),
                    Headline = Lang.T("Disk dolmak üzere"), Advice = Lang.T("Büyük dosyalara bakarak yer açabilirsiniz."), First = Lang.T("Önce büyük dosyalara bakın.")
                },
                new Step
                {
                    Id = "Performance", Title = Lang.T("Performans"), Open = () => NavPerformance.IsChecked = true,
                    Clip = failing ? "warn" : "work", Mood = failing ? Mood.Attention : Mood.Neutral,
                    Known = performance != null && !readingPerformance, Attention = !readingPerformance && (failing || full || startup >= ManyStartupPrograms),
                    Text = readingPerformance ? Lang.T("Denetleniyor") : performance == null ? unknown : failing ? Lang.T("Bir disk uyarı veriyor") : full ? Lang.T("Disk dolmak üzere") : startup == 0 ? Lang.T("Açılış hafif") : Lang.T("Açılışta {0} program", startup),
                    Headline = failing ? Lang.T("Bir disk uyarı veriyor") : full ? Lang.T("Disk dolmak üzere") : Lang.T("Açılışta {0} program başlıyor", startup),
                    Advice = failing ? Lang.T("Önemli dosyalarınızı hemen yedekleyin.") : full ? Lang.T("Temizleyiciyle yer açabilirsiniz.") : Lang.T("Kullanmadıklarınızı performans sayfasından kapatabilirsiniz."),
                    First = failing ? Lang.T("Önce önemli dosyalarınızı yedekleyin.") : Lang.T("Önce performans sayfasına bakın.")
                }
            };
        }

        private void OpenCleaner(RadioButton tab)
        {
            tab.IsChecked = true;
            NavCleaner.IsChecked = true;
        }

        private void OpenAppUpdates()
        {
            TabAppUpdates.IsChecked = true;
            NavApps.IsChecked = true;
        }

        // Arızalanan disk her şeyden önce gelir.
        private List<Step> Todo()
        {
            return Steps().Where(s => s.Attention).OrderBy(s => s.Id == "Performance" && performance.DiskWarning ? 0 : 1).ToList();
        }

        private void UpdateHome()
        {
            foreach (Step step in Steps())
            {
                Button card = Find<Button>("Card" + step.Id);
                TextBlock text = Find<TextBlock>("Home" + step.Id);
                Border badge = Find<Border>("Badge" + step.Id);
                bool shown = step.Known || step.Attention, neutral = step.Id == "Large" && !step.Attention;
                if (text.Text != step.Text && text.Text != "" && shown) Motion.Enter(text);
                text.Text = step.Text;
                text.SetResourceReference(TextBlock.ForegroundProperty, shown ? "Ink" : "Muted");
                badge.Visibility = shown && !neutral ? Visibility.Visible : Visibility.Collapsed;
                badge.Background = step.Attention ? AttentionBrush : GoodBrush;
                TextBlock mark = (TextBlock)badge.Child;
                mark.Text = step.Attention ? "!" : "\uE73E";
                mark.FontFamily = (FontFamily)Resources[step.Attention ? "Display" : "Icons"];    // Simge yazı tipinde ünlem yok
                card.Tag = step.Attention ? "attention" : null;
                AutomationProperties.SetName(card, step.Title + ", " + step.Text + (step.Attention ? ", " + Lang.T("önerilir") : ""));
            }
            LastScanText.Text = settings.LastScan == null ? "" : Lang.T("Son tarama {0}", Ago(settings.LastScan.Value));
            QuickButton.Visibility = FullButton.Visibility = busy ? Visibility.Hidden : Visibility.Visible;
        }

        // Yapılacak iş yokken kadran tarar; varsa sıradaki konuya götürür.
        private void ChoosePrimary()
        {
            if (busy || primary == PrimaryAction.None || primary == PrimaryAction.Restart) return;
            nextStep = scanned && updateFailure == null ? Todo().FirstOrDefault() : null;
            primary = nextStep == null ? PrimaryAction.Scan : nextStep.Id != "Updates" ? PrimaryAction.Open
                : Selected().Count > 0 ? PrimaryAction.Update : PrimaryAction.OpenList;
        }

        // Başka bir sayfada iş bitince özet de yenilenir.
        private void RefreshHome()
        {
            if (busy || !scanned || rebootNeeded) return;
            ShowScanResult(false);
        }

        private void ShowScanResult(bool celebrate)
        {
            List<Step> todo = Todo();
            bool anyUpdate = Recommended > 0;
            if (updateFailure != null || (inventoryFailure != null && !anyUpdate))
            {
                dial.SetMood(Mood.Bad);
                SetDial("bad", 2, "");
                Show(updateFailure != null ? Lang.T("Güncellemeler denetlenemedi") : Lang.T("Kurulu sürücüler okunamadı"), updateFailure ?? inventoryFailure);
            }
            else if (todo.Count == 0)
            {
                dial.SetMood(Mood.Good);
                SetDial("good", 1, "");
                if (celebrate) dial.Celebrate();
                if (fullScan) Show(Lang.T("Bilgisayarınız iyi durumda"), appUpdates != null && !appUpdates.Incomplete ? Lang.T("Sürücüler, cihazlar, programlar, gereksiz dosyalar ve performans denetlendi.") : Lang.T("Sürücüler, cihazlar, gereksiz dosyalar ve performans denetlendi. Programların yeni sürümlerine bakılamadı."));
                else Show(Lang.T("Sürücüleriniz güncel"), Lang.T("{0} sürücü tarandı ve bütün cihazlar düzgün çalışıyor.", inventory.Drivers.Count));
            }
            else
            {
                Step first = todo[0];
                dial.SetMood(first.Mood);
                SetDial(first.Clip, 3, "");
                if (celebrate) dial.CallForAction();
                if (fullScan && todo.Count > 1) Show(Lang.T("{0} konuda öneri var", todo.Count), first.First + " " + Lang.T("Diğerleri sağdaki kartlarda."));
                else Show(first.Headline, first.Advice);
            }
        }

        // Kadranın yazısı UpdateControls'ta, yapılacak işe göre belirlenir.
        private void SetDial(string clip, int times, string note)
        {
            dialNote = note;
            showPercent = false;
            dial.Play(clip, times);
            UpdateControls();
        }

        private void OnProgress(double value)
        {
            string percent = Format.Percent((int)Math.Round(value * 100));
            StripPercent.Text = percent;
            StripBarScale.ScaleX = value;
            if (installing) TaskbarItemInfo.ProgressValue = value;
            if (showPercent) dial.SetText(PrimaryLabel(), percent, primary != PrimaryAction.None);
        }

        private async Task RunPrimary()
        {
            switch (primary)
            {
                case PrimaryAction.Scan: await Scan(false); break;
                case PrimaryAction.Open: nextStep.Open(); break;
                case PrimaryAction.StopScan: scanCancelled.TrySetResult(true); break;
                case PrimaryAction.Update: await Install(Selected()); break;
                case PrimaryAction.OpenList: NavUpdates.IsChecked = true; break;
                case PrimaryAction.Restart: await Restart(); break;
                case PrimaryAction.Stop: StopInstall(); break;
            }
        }

        private string PrimaryLabel()
        {
            switch (primary)
            {
                case PrimaryAction.Scan: return Lang.T("Tara");
                case PrimaryAction.Update: return Lang.T("Güncelle");
                case PrimaryAction.OpenList: return Lang.T("Listeyi aç");
                case PrimaryAction.Open: return Lang.T("İncele");
                case PrimaryAction.StopScan:
                case PrimaryAction.Stop: return Lang.T("Durdur");
                case PrimaryAction.Restart: return Lang.T("Yeniden başlat");
                default: return waitLabel;
            }
        }
    }
}
