using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;

namespace PCMAXX
{
    // Temizleyici: artıklar, kopuk cihazlar ve büyük dosyalar
    public sealed partial class MainWindow
    {
        private readonly ClipPlayer junkClip;
        private List<JunkItem> junk;             // null: henüz okunmadı
        private List<CleanItem> cleanable;       // null: henüz okunmadı
        private List<LargeFile> large;           // null: henüz okunmadı
        private Task junkTask, cleanTask, largeTask;
        private bool readingJunk, readingClean, readingLarge;

        private Task ReadJunk() { return Once(ref junkTask, LoadJunk); }
        private Task ReadCleanable() { return Once(ref cleanTask, LoadCleanable); }
        private Task ReadLarge() { return Once(ref largeTask, LoadLarge); }

        private void InitializeCleaner()
        {
            TabDuplicates.Checked += delegate { ShowCleanerTab(); };
            TabJunk.Checked += delegate { ShowCleanerTab(); };
            TabDevices.Checked += async delegate { ShowCleanerTab(); if (cleanable == null) await ReadCleanable(); };
            TabLarge.Checked += async delegate { ShowCleanerTab(); if (large == null) await ReadLarge(); };
            NavCleaner.Checked += async delegate { if (junk == null) await ReadJunk(); };
            JunkRefresh.Click += async delegate { await ReadJunk(); };
            JunkButton.Click += async delegate { await CleanJunk(); };
            JunkAllCheck.Click += delegate
            {
                bool value = JunkAllCheck.IsChecked == true;
                foreach (JunkItem item in junk.Where(i => i.Selectable)) item.Selected = value;
            };
            LargeRefresh.Click += async delegate { await ReadLarge(); };
            CleanRefresh.Click += async delegate { await ReadCleanable(); };
            CleanButton.Click += async delegate { await Clean(); };
            CleanAllCheck.Click += delegate
            {
                bool value = CleanAllCheck.IsChecked == true;
                foreach (CleanItem item in cleanable) item.Selected = value && !item.Recent;
            };
            OnRowClick<LargeFile>(LargeList, async (file, button) =>
            {
                if (button.Name == "ShowButton") Start("..\\explorer.exe", "/select,\"" + file.Path + "\"");
                else await Recycle(file);
            });
        }

        private void ShowCleanerTab()
        {
            FrameworkElement[] tabs = { JunkTab, DeviceTab, LargeTab, DuplicateTab };
            int shown = TabJunk.IsChecked == true ? 0 : TabDevices.IsChecked == true ? 1 : TabLarge.IsChecked == true ? 2 : 3;
            for (int i = 0; i < tabs.Length; i++) tabs[i].Visibility = i == shown ? Visibility.Visible : Visibility.Collapsed;
            Motion.Enter(tabs[shown]);
        }

        private async Task LoadJunk()
        {
            readingJunk = true;
            string error = null;
            HashSet<string> known = new HashSet<string>(junk == null ? new string[0] : junk.Select(j => j.Name));
            HashSet<string> chosen = new HashSet<string>(junk == null ? new string[0] : junk.Where(j => j.Selected).Select(j => j.Name));
            junkClip.Play("scan", 0);
            UpdatePageControls();
            try
            {
                List<JunkItem> found = await Task.Run(() => tools.FindJunk(settings.TempDays));
                // Yeniden bakınca kullanıcının seçimi korunur.
                foreach (JunkItem item in found.Where(i => i.Selectable && known.Contains(i.Name))) item.Selected = chosen.Contains(item.Name);
                junk = found;
            }
            catch (Exception e)
            {
                error = e.Message;
                junk = new List<JunkItem>();
            }
            foreach (JunkItem item in junk) item.PropertyChanged += delegate { UpdatePageControls(); };
            ListCollectionView view = new ListCollectionView(junk);
            view.GroupDescriptions.Add(new PropertyGroupDescription("Group"));
            JunkList.ItemsSource = view;
            readingJunk = false;
            junkClip.Play(error != null ? "bad" : junk.Count == 0 ? "good" : "clean", 1);
            UpdatePageControls();
            RefreshHome();
            if (error != null) JunkText.Text = error;
        }

        private async Task CleanJunk()
        {
            List<JunkItem> items = junk.Where(i => i.Selected && i.Selectable).ToList();
            if (busy || items.Count == 0) return;
            StringBuilder text = new StringBuilder(Lang.T("Şunlar kalıcı olarak silinecek:") + "\n");
            foreach (JunkItem item in items) text.Append("\n•  ").Append(item.Name).Append(", ").Append(item.SizeText).Append(item.Note == "" ? "" : "\n    " + item.Note);
            dialogClip = "clean";
            if (!await Confirm(Lang.T("{0} temizlensin mi?", Format.Bytes(items.Sum(i => i.Size))), text.ToString(), Lang.T("Temizle"))) return;

            junkClip.Play("clean", 0);
            await RunTask(Lang.T("Temizleniyor"), items[0].Name, Lang.T("Temizlenemedi"), () =>
            {
                long freed = 0;
                List<string> failed = new List<string>();
                foreach (JunkItem item in items)
                {
                    JunkItem current = item;
                    Dispatcher.BeginInvoke(new Action(delegate { if (busy) TaskText.Text = current.Name; }));
                    try { freed += tools.CleanJunk(item); }
                    catch (UserException e) { failed.Add(item.Name + ": " + e.Message); }
                }
                if (failed.Count == items.Count) throw new UserException(string.Join("\n", failed.Take(3)));
                return Tuple.Create(freed == 0 ? Lang.T("Silinebilecek dosya kalmamış") : Lang.T("{0} temizlendi", Format.Bytes(freed)),
                    failed.Count > 0 ? string.Join("\n", failed.Take(3)) : freed == 0 ? Lang.T("Kalan dosyalar şu an kullanımda.") : string.Join(", ", items.Take(4).Select(i => i.Name)) + (items.Count > 4 ? " " + Lang.T("ve {0} öğe daha", items.Count - 4) : ""), false);
            }, "broom");
            await ReadJunk();
        }

        private async Task LoadLarge()
        {
            if (tools.OtherAccount) return;    // Buraya sekmeden başka yollarla da gelinebilir
            readingLarge = true;
            LargeText.Text = Lang.T("Kullanıcı klasörünüzdeki 100 MB'tan büyük dosyalar aranıyor.");
            UpdatePageControls();
            try
            {
                large = await Task.Run(() => tools.FindLargeFiles());
                LargeText.Text = large.Count == 0 ? Lang.T("100 MB'tan büyük dosya yok.")
                    : Lang.T("{0} büyük dosya, toplam {1}. Sildikleriniz Geri Dönüşüm Kutusu'na gider.", large.Count, Format.Bytes(large.Sum(f => f.Size)));
            }
            catch (Exception e)
            {
                large = new List<LargeFile>();
                LargeText.Text = e.Message;
            }
            LargeList.ItemsSource = large;
            readingLarge = false;
            UpdatePageControls();
            RefreshHome();
            EnterRows(LargeList);
        }

        private async Task Recycle(LargeFile file)
        {
            dialogClip = "clean";
            if (busy || !await Confirm(Lang.T("Geri Dönüşüm Kutusu'na taşınsın mı?"), file.Path + "\n\n" + file.SizeText + ". " + Lang.T("Yer, kutuyu boşalttığınızda açılır."), Lang.T("Taşı"))) return;
            bool moved = false;
            await RunTask(Lang.T("Dosya taşınıyor"), file.Name, Lang.T("Dosya taşınamadı"), () =>
            {
                tools.Recycle(file.Path);
                moved = true;
                return Tuple.Create(Lang.T("Dosya Geri Dönüşüm Kutusu'na taşındı"), file.Name, false);
            }, "broom");
            if (moved) await ReadLarge();
        }

        private async Task LoadCleanable()
        {
            readingClean = true;
            cleanable = new List<CleanItem>();
            DeviceList.ItemsSource = PackageList.ItemsSource = null;
            ShowCleanEmpty("scan", Lang.T("Kopuk cihazlar ve eski sürücü paketleri aranıyor."));
            UpdatePageControls();
            string error = null, note = "";
            try { cleanable = await Task.Run(() => tools.FindCleanable(out note)); }
            catch (Exception e) { error = e.Message; }

            foreach (CleanItem item in cleanable) item.PropertyChanged += delegate { UpdatePageControls(); };
            DeviceList.ItemsSource = cleanable.Where(i => !i.IsPackage).ToList();
            PackageList.ItemsSource = cleanable.Where(i => i.IsPackage).ToList();
            if (error != null) ShowCleanEmpty("bad", error);
            else ShowCleanEmpty(note == "" ? "good" : "warn", note == "" ? Lang.T("Temizlenecek bir şey yok.") : note);
            CleanNote.Text = note;
            CleanNote.Visibility = note != "" && cleanable.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            readingClean = false;
            UpdatePageControls();
            RefreshHome();
            EnterRows(DeviceList);
            EnterRows(PackageList);
        }

        private void ShowCleanEmpty(string clip, string text)
        {
            bool any = cleanable.Count > 0;
            CleanEmpty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
            CleanEmptyIcon.Source = Clips.Still(clip);
            CleanEmptyText.Text = text;
            DeviceSection.Visibility = cleanable.Any(i => !i.IsPackage) ? Visibility.Visible : Visibility.Collapsed;
            PackageSection.Visibility = cleanable.Any(i => i.IsPackage) ? Visibility.Visible : Visibility.Collapsed;
        }

        private async Task Clean()
        {
            // Önce cihazlar: bir paketi yalnızca silinen cihaz kullanıyor olabilir.
            List<CleanItem> items = cleanable.Where(i => i.Selected).OrderBy(i => i.IsPackage).ToList();
            int devices = items.Count(i => !i.IsPackage), packages = items.Count - devices;
            if (busy || items.Count == 0) return;

            string text = (devices > 0 ? Lang.T("{0} kopuk cihazın kaydı silinecek. Cihazı yeniden takarsanız Windows onu baştan kurar.", devices) + "\n\n" : "")
                + (packages > 0 ? Lang.T("{0} eski sürücü paketi silinecek. Aygıt Yöneticisi'ndeki \"Sürücüyü geri al\" ile bu sürümlere dönemezsiniz.", packages) : "")
                + (items.Any(i => i.Recent) ? "\n\n" + Lang.T("Son {0} günde değiştirilmiş olanlar silinmeden önce yedek klasörüne kopyalanır.", SystemTools.KeepDays) : "");
            dialogClip = "clean";
            if (!await Confirm(Lang.T("{0} öğe temizlensin mi?", items.Count), text.Trim(), Lang.T("Temizle"))) return;

            if (CleanRestoreCheck.IsChecked == true && !await MakeRestorePoint()) return;

            bool backup = CleanBackupCheck.IsChecked == true, reboot = false;
            List<string> failed = new List<string>();
            await RunTask(Lang.T("Temizleniyor"), Lang.T("{0} öğe siliniyor.", items.Count), Lang.T("Temizlenemedi"), () =>
            {
                long freed = 0;
                foreach (CleanItem item in items)
                {
                    try { reboot |= tools.Remove(item, backup, settings.BackupFolder); freed += item.Size; }
                    catch (CommandStillRunningException e)    // Kalanlara geçilmez
                    {
                        int left = items.Count - items.IndexOf(item) - 1;
                        throw new CommandStillRunningException(item.Name + ": " + e.Message + (left > 0 ? " " + Lang.T("Kalan {0} öğeye dokunulmadı.", left) : ""));
                    }
                    catch (UserException e) { failed.Add(item.Name + ": " + e.Message); }
                }
                int removed = items.Count - failed.Count;
                if (removed == 0) throw new UserException(string.Join("\n", failed.Take(4)));
                return Tuple.Create(failed.Count > 0 ? Lang.T("{0} öğe temizlendi, {1} silinemedi", removed, failed.Count) : Lang.T("{0} öğe temizlendi", removed),
                    failed.Count > 0 ? string.Join("\n", failed.Take(4)) : freed > 0 ? Lang.T("{0} yer açıldı.", Format.Bytes(freed)) : Lang.T("Kopuk cihaz kayıtları silindi."), reboot);
            }, "broom");
            await ReadCleanable();
        }

        private void UpdateCleanerControls()
        {
            string hint = ElevationHint;
            int total = cleanable == null ? 0 : cleanable.Count;
            int selected = total == 0 ? 0 : cleanable.Count(i => i.Selected);
            long size = total == 0 ? 0 : cleanable.Where(i => i.Selected).Sum(i => i.Size);
            CleanButton.Content = selected == 0 ? Lang.T("Seçilenleri temizle") : Lang.T("{0} öğeyi temizle", selected) + (size > 0 ? "  ·  " + Format.Bytes(size) : "");
            CleanButton.IsEnabled = !busy && !readingClean && elevated && selected > 0;
            CleanButton.ToolTip = hint;
            CleanAllCheck.Visibility = total > 0 ? Visibility.Visible : Visibility.Collapsed;
            CleanAllCheck.IsChecked = selected == 0 ? false : cleanable.All(i => i.Selected != i.Recent) ? true : (bool?)null;
            CleanAllCheck.IsEnabled = CleanRestoreCheck.IsEnabled = CleanBackupCheck.IsEnabled = !busy;
            CleanRefresh.IsEnabled = !busy && !readingClean;
            DeviceList.IsHitTestVisible = PackageList.IsHitTestVisible = !busy;
            UpdateJunkControls();
            LargeRefresh.IsEnabled = !busy && !readingLarge;
            LargeList.IsEnabled = !busy;
        }

        private void UpdateJunkControls()
        {
            int selectable = junk == null ? 0 : junk.Count(j => j.Selectable), selected = junk == null ? 0 : junk.Count(j => j.Selected);
            long size = junk == null ? 0 : junk.Where(j => j.Selected).Sum(j => j.Size);
            bool ready = !busy && !readingJunk;
            JunkTitle.Text = readingJunk ? Lang.T("İnceleniyor") : junk == null ? Lang.T("Henüz bakılmadı") : junk.Count == 0 ? Lang.T("Tertemiz") : Lang.T("{0} bulundu", Format.Bytes(junk.Sum(j => j.Size)));
            JunkText.Text = readingJunk ? Lang.T("Tarayıcı, Windows ve uygulama artıklarının boyutu hesaplanıyor.") : junk == null || junk.Count == 0 ? Lang.T("Temizlenecek bir şey yok.")
                : selected == 0 ? Lang.T("Silinecekleri seçin.") : Lang.T("{0} öğe seçili, {1} yer açılacak.", selected, Format.Bytes(size));
            JunkButton.IsEnabled = ready && selected > 0;
            JunkRefresh.IsEnabled = ready;
            JunkList.IsHitTestVisible = ready;
            JunkAllCheck.Visibility = selectable > 0 ? Visibility.Visible : Visibility.Collapsed;
            JunkAllCheck.IsEnabled = ready;
            JunkAllCheck.IsChecked = selected == 0 ? false : selected == selectable ? true : (bool?)null;
        }
    }
}
