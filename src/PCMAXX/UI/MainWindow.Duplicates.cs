using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace PCMAXX
{
    // Temizleyicinin "Yinelenenler" sekmesi
    public sealed partial class MainWindow
    {
        private const int ShownGroups = 200;
        private List<DuplicateGroup> duplicates;            // null: henüz aranmadı
        private CancellationTokenSource duplicateCancel;    // null: arama sürmüyor

        private void InitializeDuplicates()
        {
            DuplicateStart.Click += async delegate { if (duplicateCancel != null) duplicateCancel.Cancel(); else await FindDuplicates(); };
            DuplicateSelect.Click += delegate
            {
                bool clear = duplicates.Any(g => g.Files.Any(f => f.Selected));
                foreach (DuplicateGroup group in duplicates)
                    if (!clear) group.SelectCopies();
                    else foreach (DuplicateFile file in group.Files) file.Selected = false;
            };
            DuplicateButton.Click += async delegate { await RecycleDuplicates(); };
            OnRowClick<DuplicateFile>(DuplicateList, (file, button) => Start("..\\explorer.exe", "/select,\"" + file.Path + "\""));
        }

        private async Task FindDuplicates()
        {
            if (tools.OtherAccount) return;
            CancellationTokenSource cancel = duplicateCancel = new CancellationTokenSource();
            duplicates = null;
            DuplicateList.ItemsSource = null;
            string current = "", error = null;
            System.Windows.Threading.DispatcherTimer timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            timer.Tick += delegate { DuplicateText.Text = current == "" ? Lang.T("Dosyalar listeleniyor.") : current; };
            timer.Start();
            UpdateDuplicateControls();
            try { duplicates = await Task.Run(() => tools.FindDuplicates(path => current = path, cancel.Token)); }
            catch (OperationCanceledException) { error = Lang.T("Arama durduruldu."); }
            catch (Exception e) { error = e.Message; }
            timer.Stop();
            duplicateCancel = null;
            cancel.Dispose();
            if (duplicates != null)
            {
                duplicates = duplicates.Take(ShownGroups).ToList();
                foreach (DuplicateGroup group in duplicates) Watch(group);
                DuplicateList.ItemsSource = duplicates;
            }
            UpdateDuplicateControls();
            if (error != null) DuplicateText.Text = error;
            EnterRows(DuplicateList);
        }

        // Bir grubun bütün kopyaları seçilemez: en az biri yerinde kalır.
        private void Watch(DuplicateGroup group)
        {
            foreach (DuplicateFile file in group.Files)
            {
                DuplicateFile current = file;
                file.PropertyChanged += delegate
                {
                    if (current.Selected && group.Files.All(f => f.Selected))
                    {
                        // Onay kutusu değeri yazmayı bitirince geri alınır, yoksa kutu işaretli kalır.
                        Dispatcher.BeginInvoke(new Action(delegate { current.Selected = false; }));
                        ShowNotice("duplicate", Lang.T("En az bir kopya kalmalı"), Lang.T("{0} dosyasının bütün kopyaları birden taşınamaz.", group.Name));
                    }
                    UpdateDuplicateControls();
                };
            }
        }

        private async Task RecycleDuplicates()
        {
            List<DuplicateGroup> groups = duplicates.Where(g => g.Files.Any(f => f.Selected)).ToList();
            int count = groups.Sum(g => g.Files.Count(f => f.Selected));
            if (busy || count == 0) return;
            dialogClip = "clean";
            if (!await Confirm(Lang.T("{0} kopya Geri Dönüşüm Kutusu'na taşınsın mı?", count), Lang.T("Her dosyanın en az bir kopyası yerinde kalır. Yer, kutuyu boşalttığınızda açılır."), Lang.T("Taşı"))) return;

            await RunTask(Lang.T("Kopyalar taşınıyor"), Lang.T("{0} dosya", count), Lang.T("Kopyalar taşınamadı"), () =>
            {
                long moved = 0;
                List<string> failed = new List<string>();
                foreach (DuplicateGroup group in groups)
                {
                    try { moved += tools.RecycleCopies(group); }
                    catch (UserException e) { failed.Add(e.Message); }
                }
                if (failed.Count == groups.Count) throw new UserException(string.Join("\n", failed.Take(3)));
                return Tuple.Create(Lang.T("{0} kopya Geri Dönüşüm Kutusu'nda", Format.Bytes(moved)), failed.Count == 0 ? Lang.T("Yer, kutuyu boşalttığınızda açılır.") : string.Join("\n", failed.Take(3)), false);
            }, "duplicate");
            await FindDuplicates();
        }

        private void UpdateDuplicateControls()
        {
            bool searching = duplicateCancel != null, any = duplicates != null && duplicates.Count > 0;
            int selected = any ? duplicates.Sum(g => g.Files.Count(f => f.Selected)) : 0;
            long size = any ? duplicates.Sum(g => g.Size * g.Files.Count(f => f.Selected)) : 0;
            DuplicateTitle.Text = searching ? Lang.T("Aranıyor") : duplicates == null ? Lang.T("Yinelenen dosyalar") : !any ? Lang.T("Kopya yok") : Lang.T("{0} boşa gidiyor", Format.Bytes(duplicates.Sum(g => g.Wasted)));
            if (!searching)
                DuplicateText.Text = duplicates == null ? Lang.T("Kullanıcı klasörünüzde içeriği bire bir aynı olan, 1 MB'tan büyük dosyaları bulur.")
                    : !any ? Lang.T("Kullanıcı klasörünüzde 1 MB'tan büyük yinelenen dosya yok.")
                    : selected > 0 ? Lang.T("{0} kopya seçili, {1}.", selected, Format.Bytes(size)) : duplicates.Count == ShownGroups ? Lang.T("{0} en büyük dosyanın kopyası var.", duplicates.Count) : Lang.T("{0} dosyanın kopyası var.", duplicates.Count);
            DuplicateStart.Content = searching ? Lang.T("Durdur") : duplicates == null ? Lang.T("Ara") : Lang.T("Yeniden ara");
            DuplicateStart.IsEnabled = !busy && !tools.OtherAccount;
            DuplicateSelect.Visibility = DuplicateButton.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            DuplicateSelect.Content = selected > 0 ? Lang.T("Seçimi kaldır") : Lang.T("En eskiler kalsın, kopyaları seç");
            DuplicateSelect.IsEnabled = !busy;
            DuplicateButton.IsEnabled = !busy && selected > 0;
            DuplicateList.IsHitTestVisible = !busy;
        }
    }
}
