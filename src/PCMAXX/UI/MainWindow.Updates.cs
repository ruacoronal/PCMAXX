using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace PCMAXX
{
    // Güncellemeler sayfası ve kurulum
    public sealed partial class MainWindow
    {
        private readonly ClipPlayer stripClip;
        private List<UpdateItem> updates = new List<UpdateItem>();
        private bool installing, stopRequested;

        private void InitializeUpdates()
        {
            StripStop.Click += delegate { StopInstall(); };
            UpdateButton.Click += async delegate { await Install(Selected()); };
            OnRowClick<UpdateItem>(UpdateList, async (item, button) =>
            {
                if (button.Name == "SkipButton") Skip(item); else await Install(new List<UpdateItem> { item });
            });
            SelectAllCheck.Click += delegate
            {
                bool value = SelectAllCheck.IsChecked == true;
                foreach (UpdateItem item in updates.Where(u => u.Selectable)) item.Selected = value && item.Recommended;
            };
        }

        // Kurulum şeridi, güncellemeler sayfasının üstünde
        private void ShowStrip(string clip, string title, string text, bool running)
        {
            if (Strip.Visibility != Visibility.Visible)
            {
                Strip.Visibility = Visibility.Visible;
                Motion.Enter(Strip);
            }
            stripClip.Play(clip, running ? 0 : 1);
            StripTitle.Text = title;
            StripText.Text = text;
            StripBar.Visibility = StripPercent.Visibility = StripStop.Visibility =
                running ? Visibility.Visible : Visibility.Collapsed;
        }

        private List<UpdateItem> Selected()
        {
            return updates.Where(u => u.Selected && u.Selectable).ToList();
        }

        // Başlıkta ve kartta sayılanlar. Aygıt yazılımı ve eski tarihli sürücüler listede durur ama sayılmaz.
        private int Recommended { get { return updates.Count(u => u.Selectable && u.Recommended); } }

        private void StopInstall()
        {
            stopRequested = true;
            Detail.Text = StripText.Text = Lang.T("Süren kurulum bitince durulacak.");
            UpdateControls();
        }

        private async Task Install(List<UpdateItem> items)
        {
            if (busy || items.Count == 0 || WaitsForCommand()) return;

            bool battery = tools.OnBattery, firmware = items.Any(u => u.IsFirmware), older = items.Any(u => u.IsOlder);
            if (battery && firmware)    // Yarıda kesilen bir aygıt yazılımı bilgisayarı açılmaz hale getirebilir
            {
                await AskForPower(Lang.T("Aygıt yazılımı pille güncellenmez: bilgisayar yarıda kapanırsa bir daha açılmayabilir. Şarja takın ya da aygıt yazılımının seçimini kaldırın."));
                return;
            }
            List<string> parts = new List<string>();    // Uyarılar listeden önce: uzun listede kaydırmadan görünsünler
            if (firmware) parts.Add(FirmwareWarning);
            if (older) parts.Add(Lang.T("Kurulu sürücüden daha eski bir sürücü seçtiniz."));
            if (battery) parts.Add(Lang.T("Bilgisayar pille çalışıyor. Başlamadan önce şarja takın."));
            if (items.Count > 1) parts.Add(Names(items));
            parts.Add(Lang.T("Bu sırada ekran kısa süre kararabilir, ağ veya ses kesilebilir. Açık işlerinizi kaydedin."));
            string question = string.Join("\n\n", parts);
            dialogClip = firmware || older ? "warn" : "updates";
            if (!await Confirm(items.Count == 1 ? Lang.T("{0} güncellensin mi?", items[0].Name) : Lang.T("{0} sürücü güncellensin mi?", items.Count), question, Lang.T("Güncelle"))) return;

            foreach (UpdateItem item in items.Where(u => u.LicenseText != null).ToList())
            {
                dialogClip = "protect";
                if (await Confirm(Lang.T("{0} lisans koşulları", item.Name), item.LicenseText, Lang.T("Kabul et"))) continue;
                item.Selected = false;
                items.Remove(item);
            }
            if (busy || items.Count == 0) return;

            BeginWork(Lang.T("Sürücü güncelleme"));
            try { await InstallItems(items); }
            finally { EndWork(); }
        }

        private Task<bool> AskForPower(string text)
        {
            return Ask("warn", Lang.T("Önce şarja takın"), text, Lang.T("Tamam"), false);
        }

        // Seçimi olmayan işlerde: yedekten yükleme ve geri alma
        private Task<bool> AskForFirmwarePower()
        {
            return AskForPower(Lang.T("Aygıt yazılımı pille değiştirilmez: bilgisayar yarıda kapanırsa bir daha açılmayabilir. Şarja takıp yeniden deneyin."));
        }

        private static string FirmwareWarning { get { return Lang.T("Aygıt yazılımı güncellenirken bilgisayarı kapatmayın. Bu güncelleme geri alınamayabilir."); } }

        // Fiş, onaydan sonra ya da uzun bir indirme sırasında çekilmiş olabilir.
        private void RequirePower(bool firmware)
        {
            if (firmware && tools.OnBattery) throw new UserException(Lang.T("Bilgisayar pile geçtiği için kurulmadı. Şarja takıp yeniden deneyin."));
        }

        private static string Names(List<UpdateItem> items)
        {
            const int shown = 8;
            IEnumerable<string> lines = items.Take(shown).Select(u => "•  " + u.Name
                + (u.IsFirmware ? " (" + Lang.T("aygıt yazılımı") + ")" : u.IsOlder ? " (" + Lang.T("daha eski") + ")" : ""));
            return string.Join("\n", lines) + (items.Count > shown ? "\n" + Lang.T("ve {0} sürücü daha", items.Count - shown) : "");
        }

        private async Task InstallItems(List<UpdateItem> items)
        {
            NavUpdates.IsChecked = true;
            waitLabel = Lang.T("Hazırlanıyor");
            SetBusy(true, PrimaryAction.None);
            dial.SetMood(Mood.Working);
            dial.Gauge.Set(0, 0);
            string restorePoint = "";
            if (RestorePointCheck.IsChecked == true)
            {
                SetDial("protect", 0, "");
                dial.Spin();
                Show(Lang.T("Hazırlanıyor"), Lang.T("Geri yükleme noktası oluşturuluyor."));
                ShowStrip("protect", Lang.T("Hazırlanıyor"), Lang.T("Geri yükleme noktası oluşturuluyor."), true);
                StripStop.Visibility = Visibility.Collapsed;
                string error = null;
                try { restorePoint = await Task.Run(() => engine.CreateRestorePoint()); }
                catch (Exception e) { error = e.Message; }
                dialogClip = "warn";
                if (error != null && !await Confirm(Lang.T("Geri yükleme noktası olmadan devam edilsin mi?"),
                    error + "\n\n" + Lang.T("Bir sürücü sorun çıkarırsa önceki duruma dönmek zorlaşır."), Lang.T("Devam et")))
                {
                    dial.Rest();
                    dial.SetMood(Mood.Attention);
                    SetBusy(false, PrimaryAction.Update);
                    SetDial("warn", 2, "");
                    Show(Lang.T("Güncelleme yapılmadı"), error);
                    ShowStrip("warn", Lang.T("Güncelleme yapılmadı"), error, false);
                    return;
                }
            }

            installing = true;
            stopRequested = false;
            SetBusy(true, PrimaryAction.Stop);
            TaskbarItemInfo.ProgressState = TaskbarItemProgressState.Normal;
            SetDial("work", 0, "");
            showPercent = true;
            dial.Spin();
            OnProgress(dial.Gauge.Value);
            int done = 0, succeeded = 0;
            bool reboot = false;
            List<string> troubled = new List<string>();    // Kuruldu ama cihazı bozulanlar
            List<string> reasons = new List<string>();     // Kurulamayanlar ve nedenleri
            foreach (UpdateItem item in items)
            {
                if (stopRequested) break;
                UpdateItem current = item;
                int index = done;
                int total = items.Count;
                string order = total == 1 ? "" : (index + 1) + "/" + total + "  ·  ";
                Show(Lang.T("Sürücüler güncelleniyor"), item.Name);
                ShowStrip("work", Lang.T("Sürücüler güncelleniyor"), order + item.Name, true);
                BringIntoView(item);
                Action<ItemState> report = state => Dispatcher.BeginInvoke(new Action(delegate
                {
                    // Gecikmiş bir bildirim, bitmiş bir satırı geri almasın.
                    if (current.State == ItemState.Done || current.State == ItemState.Failed) return;
                    bool downloading = state == ItemState.Downloading;
                    current.State = state;
                    current.Status = downloading ? Lang.T("İndiriliyor") : Lang.T("Kuruluyor");
                    if (!stopRequested)
                        Detail.Text = StripText.Text = order + (downloading ? Lang.T("{0} indiriliyor", current.Name) : Lang.T("{0} kuruluyor", current.Name));
                    // Windows Update adım içindeki ilerlemeyi bildirmez; ara değerler tahmindir.
                    dial.Gauge.Creep((index + (downloading ? 0.05 : 0.5)) / total, (index + (downloading ? 0.48 : 0.95)) / total, 15000);
                }));
                item.State = ItemState.Ready;    // Önceki denemede başarısız olmuş olabilir
                item.Status = "";
                try
                {
                    uint? problem = 0;
                    bool needsReboot = await Task.Run(() =>
                    {
                        bool worked = current.DeviceId != null && tools.DeviceProblem(current.DeviceId) == 0;
                        if (settings.BackupBeforeUpdate && current.CurrentInf != null)    // Yedek alınamazsa sürücü değiştirilmez
                            tools.BackupPackage(current.CurrentInf, current.Name, settings.BackupFolder);
                        const uint restart = 14;    // Aygıt Yöneticisi: yeniden başlatınca çalışacak
                        RequirePower(current.IsFirmware);
                        bool restartNeeded = engine.Install(current, state =>
                        {
                            if (state == ItemState.Installing) RequirePower(current.IsFirmware);    // İndirme bitti, kurulum başlamak üzere
                            report(state);
                        });
                        if (current.IsFirmware) tools.SetFirmwarePending();    // Yeniden başlatırken yazılacak
                        if (worked && !restartNeeded) problem = tools.WaitForDevice(current.DeviceId);
                        return restartNeeded || problem == restart;
                    });
                    reboot |= needsReboot;
                    succeeded++;
                    item.Selectable = false;
                    item.Selected = false;
                    bool broken = !needsReboot && problem != 0;
                    if (broken) troubled.Add(item.Name);
                    item.State = broken ? ItemState.Failed : ItemState.Done;
                    item.Status = needsReboot ? Lang.T("Kuruldu, yeniden başlatın") : !broken ? Lang.T("Kuruldu")
                        : problem == null ? Lang.T("Kuruldu ama cihaz artık görünmüyor") : Lang.T("Kuruldu ama cihaz çalışmıyor (kod {0})", problem);
                }
                catch (Exception e)
                {
                    item.State = ItemState.Failed;
                    item.Status = e.Message;
                    reasons.Add(item.Name + ": " + e.Message);
                    Journal.Write("Kurulamadı: " + item.Name + " " + item.NewVersion + ": " + e.Message, e is UserException ? null : e);
                }
                done++;
                dial.Gauge.Set((double)done / total, 500);
            }

            if (Motion.Enabled) await Task.Delay(550);    // Kadran dolarken
            installing = false;
            dial.Rest();
            if (reboot) ShowRestart();
            int failed = done - succeeded;
            int left = Recommended;
            UpdatesCount.Text = left.ToString(Lang.Culture);
            SetBusy(false, reboot ? PrimaryAction.Restart : left > 0 ? PrimaryAction.Update : PrimaryAction.Scan);

            string clip = failed == 0 && troubled.Count == 0 ? "good" : succeeded == 0 ? "bad" : "warn";
            string title = failed > 0 ? Lang.T("{0} sürücü güncellendi, {1} kurulamadı", succeeded, failed) : Lang.T("{0} sürücü güncellendi", succeeded);
            string text = ((stopRequested && done < items.Count ? Lang.T("İşlem durduruldu.") + " " : "")
                + (troubled.Count > 0 ? Lang.T("Güncellemeden sonra çalışmayan cihaz: {0}. Sürücüler sayfasında cihazı açıp önceki sürücüye dönebilirsiniz.", string.Join(", ", troubled)) + " " : "")
                + (failed > 0 ? Lang.T("Nedenleri güncellemeler listesinde yazıyor.") + " " : "")
                + (reboot ? Lang.T("Tamamlanması için bilgisayarı yeniden başlatın.") + " " : "") + restorePoint).Trim();
            dial.SetMood(clip == "good" ? Mood.Good : succeeded == 0 ? Mood.Bad : Mood.Attention);
            SetDial(clip, 1, "");
            Show(title, text);
            ShowStrip(clip, title, text, false);
            if (troubled.Count > 0 || failed > 0) AddHistory("drivers", title, (text + "\n" + string.Join("\n", reasons)).Trim(), true);
            if (clip == "good" && succeeded > 0)    // Sorun varsa nedenlerin yazdığı listede kalınır
            {
                NavHome.IsChecked = true;
                dial.Celebrate();
            }
        }

        private void BringIntoView(UpdateItem item)
        {
            FrameworkElement row = UpdateList.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
            if (row != null) row.BringIntoView();
        }

        private void Skip(UpdateItem item)
        {
            if (busy) return;
            settings.Skipped.Add(new SkippedUpdate { Key = item.Key, Name = item.Name, Version = item.NewVersion });
            SaveSettings();
            updates = updates.Where(u => u != item).ToList();
            UpdateList.ItemsSource = updates;
            UpdatesCount.Text = Recommended.ToString(Lang.Culture);
            UpdatesEmpty.Visibility = updates.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdatesEmptyText.Text = Lang.T("Kalan güncellemeleri atladınız. Ayarlar sayfasından geri alabilirsiniz.");
            UpdatesEmptyIcon.Source = Clips.Still("good");
            ShowSettings();
            if (rebootNeeded) { UpdateControls(); return; }
            RefreshHome();
        }

        private void OnItemChanged(object sender, PropertyChangedEventArgs e)
        {
            UpdateItem item = (UpdateItem)sender;
            if (e.PropertyName == "Selected") UpdateControls();
            if (e.PropertyName != "State") return;

            ContentPresenter row = UpdateList.ItemContainerGenerator.ContainerFromItem(item) as ContentPresenter;
            if (row == null || VisualTreeHelper.GetChildrenCount(row) == 0) return;
            Image icon = row.ContentTemplate.FindName("StateIcon", row) as Image;
            if (icon == null) return;
            Turn(icon, item.State == ItemState.Downloading || item.State == ItemState.Installing);
            if (item.State == ItemState.Done) Motion.Pop(icon);
        }
    }
}
