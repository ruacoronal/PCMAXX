using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace PCMAXX
{
    // Sistem bilgisi sayfası: donanım, diskler ve hız testi
    public sealed partial class MainWindow
    {
        internal Action<string> CopyText;            // Panoya yazar
        private List<InfoSection> info;              // null: henüz okunmadı
        private List<DiskDetail> diskDetails;
        private Task infoTask, diskDetailTask;
        private CancellationTokenSource speedCancel; // null: test sürmüyor

        private Task ReadInfo() { return Once(ref infoTask, LoadInfo); }
        private Task ReadDiskDetails() { return Once(ref diskDetailTask, LoadDiskDetails); }

        private void InitializeSystem()
        {
            CopyText = text => Clipboard.SetDataObject(text, true);
            NavSystem.Checked += async delegate { await ShowSystemTab(false); };
            TabHardware.Checked += async delegate { await ShowSystemTab(false); };
            TabDisks.Checked += async delegate { await ShowSystemTab(false); };
            InfoRefresh.Click += async delegate { await ShowSystemTab(true); };
            SecretCheck.Click += delegate { ShowInfo(); };
            InfoCopy.Click += delegate
            {
                try
                {
                    CopyText(SystemTools.InfoText(ShownInfo()));
                    ShowNotice("check", Lang.T("Sistem bilgisi kopyalandı"), SecretCheck.IsChecked == true ? Lang.T("Metinde seri numaraları da var; paylaşırken dikkat edin.") : Lang.T("Seri numaraları metne yazılmadı."));
                }
                catch (System.Runtime.InteropServices.ExternalException) { ShowNotice("error", Lang.T("Kopyalanamadı"), Lang.T("Pano şu an başka bir programda. Yeniden deneyin.")); }
            };
            InfoSave.Click += async delegate { await SaveInfo(); };
            SpeedButton.Click += async delegate { await TestSpeed(); };
        }

        private async Task ShowSystemTab(bool refresh)
        {
            bool hardware = TabHardware.IsChecked == true;
            HardwareTab.Visibility = hardware ? Visibility.Visible : Visibility.Collapsed;
            DisksTab.Visibility = hardware ? Visibility.Collapsed : Visibility.Visible;
            SecretCheck.Visibility = InfoCopy.Visibility = InfoSave.Visibility = HardwareTab.Visibility;
            if (hardware && (info == null || refresh)) await ReadInfo();
            else if (!hardware && (diskDetails == null || refresh)) await ReadDiskDetails();
            else ShowInfoText();
        }

        private void ShowInfoText()
        {
            InfoText.Text = TabHardware.IsChecked == true ? Lang.T("Bilgisayarınızın parçaları. Hiçbir yere gönderilmez.") : Lang.T("Disklerin kendi bildirdiği sağlık değerleri.");
        }

        private async Task LoadInfo()
        {
            InfoText.Text = Lang.T("Bilgiler okunuyor.");
            string error = null;
            try { info = await Task.Run(() => tools.ReadSystemInfo()); }
            catch (Exception e) { error = e.Message; }
            ShowInfo();
            ShowInfoText();
            if (error != null) InfoText.Text = error;
            UpdateSystemControls();
        }

        private List<InfoSection> ShownInfo() { return info.Select(s => s.Shown(SecretCheck.IsChecked == true)).ToList(); }

        // Kartlar iki sütuna, boyları birbirine yakın olacak biçimde sırayla dağıtılır.
        private void ShowInfo()
        {
            if (info == null) return;
            List<InfoSection> left = new List<InfoSection>(), right = new List<InfoSection>();
            int leftSize = 0, rightSize = 0;
            foreach (InfoSection section in ShownInfo())
            {
                bool toLeft = leftSize <= rightSize;
                (toLeft ? left : right).Add(section);
                if (toLeft) leftSize += section.Fields.Count + 2; else rightSize += section.Fields.Count + 2;
            }
            InfoLeft.ItemsSource = left;
            InfoRight.ItemsSource = right;
        }

        private async Task SaveInfo()
        {
            string file = PickFile(Lang.T("Sistem bilgisi") + " " + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".html");
            if (file == null || info == null) return;
            string html = Report.System(ShownInfo(), DateTime.Now);
            await RunTask(Lang.T("Rapor hazırlanıyor"), file, Lang.T("Rapor kaydedilemedi"), () =>
            {
                File.WriteAllText(file, html, new UTF8Encoding(true));
                return Tuple.Create(Lang.T("Rapor kaydedildi"), file, false);
            }, null);
        }

        private async Task LoadDiskDetails()
        {
            InfoText.Text = Lang.T("Diskler okunuyor.");
            string error = null;
            try { diskDetails = await Task.Run(() => tools.ReadDiskDetails()); }
            catch (Exception e) { error = e.Message; }
            DiskDetailList.ItemsSource = diskDetails;
            ShowInfoText();
            if (error != null || diskDetails.Count == 0) InfoText.Text = error ?? Lang.T("Disk bilgisi okunamadı.");
        }

        private async Task TestSpeed()
        {
            if (speedCancel != null) { speedCancel.Cancel(); return; }
            if (busy) return;
            CancellationTokenSource cancel = speedCancel = new CancellationTokenSource();
            string before = SpeedText.Text;
            SpeedText.Text = Lang.T("Ölçülüyor. Bu sırada büyük dosya kopyalamayın.");
            SpeedResults.Visibility = Visibility.Collapsed;
            SpeedBar.Value = 0;
            SpeedBar.Visibility = Visibility.Visible;
            UpdateSystemControls();
            Progress<double> progress = new Progress<double>(v => SpeedBar.Value = v);
            try
            {
                SpeedResult result = await Task.Run(() => tools.TestSpeed(((IProgress<double>)progress).Report, cancel.Token));
                SpeedText.Text = Lang.T("Test bitti, geçici dosya silindi.");
                SpeedResults.ItemsSource = new[]
                {
                    new InfoField { Name = Lang.T("Sıralı okuma"), Value = PerSecond(result.Read) }, new InfoField { Name = Lang.T("Sıralı yazma"), Value = PerSecond(result.Write) },
                    new InfoField { Name = Lang.T("Rastgele okuma, 4 KB"), Value = PerSecond(result.Random) }
                };
                SpeedResults.Visibility = Visibility.Visible;
            }
            catch (OperationCanceledException) { SpeedText.Text = before; }
            catch (Exception e) { SpeedText.Text = e.Message; }
            speedCancel = null;
            SpeedBar.Visibility = Visibility.Collapsed;
            UpdateSystemControls();
        }

        // Disk üreticilerinin yazdığı gibi onluk birimle
        private static string PerSecond(double bytes) { return (bytes / 1000000).ToString(bytes < 100000000 ? "0.#" : "N0", Lang.Culture) + " MB/" + Lang.T("sn"); }

        private void UpdateSystemControls()
        {
            InfoCopy.IsEnabled = info != null;
            InfoSave.IsEnabled = info != null && !busy;
            SpeedButton.Content = speedCancel == null ? Lang.T("Testi başlat") : Lang.T("Durdur");
            SpeedButton.IsEnabled = speedCancel != null || !busy;
        }
    }
}
