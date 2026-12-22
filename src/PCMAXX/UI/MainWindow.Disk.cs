using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace PCMAXX
{
    // Disk analizi: hangi klasör ne kadar yer kaplıyor
    public sealed partial class MainWindow
    {
        private readonly ClipPlayer diskClip;
        private readonly Treemap treemap = new Treemap();
        private readonly DispatcherTimer diskTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        private CancellationTokenSource diskCancel;    // null: analiz sürmüyor
        private DiskAnalyzer analyzer;
        private FolderNode diskRoot, diskFolder;
        private string diskPath;                       // Seçili disk ya da klasör
        private long diskExpected;                     // İlerleme için: diskin dolu kısmı; klasörde 0

        private void InitializeDisk()
        {
            TreemapHost.Children.Add(treemap);
            treemap.Opened += ShowFolder;
            NavDisk.Checked += delegate { if (DriveChoices.Children.Count == 0) ReadDrives(); };
            FolderButton.Click += async delegate
            {
                string folder = PickFolder(Lang.T("İncelenecek klasörü seçin"));
                if (folder == null) return;
                foreach (RadioButton drive in DriveChoices.Children) drive.IsChecked = false;
                diskPath = folder;
                diskExpected = 0;
                await AnalyzeDisk();
            };
            DiskStart.Click += async delegate { if (diskCancel != null) diskCancel.Cancel(); else await AnalyzeDisk(); };
            DiskAgain.Click += async delegate { await AnalyzeDisk(); };
            DiskUp.Click += delegate { if (diskFolder != null && diskFolder.Parent != null) ShowFolder(diskFolder.Parent); };
            OnRowClick<FolderNode>(FolderList, (node, button) =>
            {
                if (button.Name == "ShowButton") Start("..\\explorer.exe", node.IsFolder ? "\"" + node.Path + "\"" : "/select,\"" + node.Path + "\"");
                else if (node.CanOpen) ShowFolder(node);
            });
            diskTimer.Tick += delegate { ShowDiskProgress(); };
        }

        private void ReadDrives()
        {
            foreach (DriveSpace drive in tools.ReadDrives())
            {
                DriveSpace current = drive;
                RadioButton choice = new RadioButton
                {
                    Style = (Style)FindResource("Segment"),
                    GroupName = "Drive",
                    Content = drive.Name.Substring(0, 2) + "  " + Lang.T("{0} dolu", Format.Bytes(drive.Used))
                };
                choice.Checked += delegate
                {
                    diskPath = current.Name;
                    diskExpected = current.Used;
                    diskRoot = null;
                    UpdateDiskControls();
                };
                DriveChoices.Children.Add(choice);
                if (drive.IsSystem) choice.IsChecked = true;
            }
        }

        private async Task AnalyzeDisk()
        {
            if (diskCancel != null || diskPath == null) return;
            CancellationTokenSource cancel = diskCancel = new CancellationTokenSource();
            string path = diskPath, error = null;
            DiskAnalyzer current = analyzer = tools.CreateAnalyzer();
            diskRoot = null;
            diskClip.Play("scan", 0);
            diskTimer.Start();
            UpdateDiskControls();
            ShowDiskProgress();
            try { diskRoot = await Task.Run(() => current.Analyze(path, cancel.Token)); }
            catch (OperationCanceledException) { error = Lang.T("Analiz durduruldu."); }
            catch (Exception e) { error = e is AggregateException ? e.GetBaseException().Message : e.Message; }
            diskTimer.Stop();
            diskCancel = null;
            cancel.Dispose();
            diskClip.Play(error == null ? "good" : "bad", 1);
            UpdateDiskControls();
            if (error != null) DiskEmptyText.Text = error;
            if (diskRoot != null) ShowFolder(diskRoot);
        }

        private void ShowDiskProgress()
        {
            DiskEmptyText.Text = Lang.T("{0} incelendi", Format.Bytes(Math.Max(1, analyzer.Bytes)));
            DiskCurrent.Text = analyzer.Current;
            DiskBar.IsIndeterminate = diskExpected == 0;
            if (diskExpected > 0) DiskBar.Value = Math.Min(99, 100.0 * analyzer.Bytes / diskExpected);
        }

        private void ShowFolder(FolderNode folder)
        {
            diskFolder = folder;
            FolderTitle.Text = folder.Parent == null ? folder.Path : folder.Name;
            FolderTitle.ToolTip = folder.Path;
            int unreadable = analyzer.Unreadable;
            FolderSizeText.Text = folder.SizeText + (folder.Parent == null ? unreadable == 0 ? "" : ". " + Lang.T("{0} klasöre izin olmadığı için bakılamadı", unreadable) : ", " + Lang.T("{0} içinde {1}", folder.Parent.Name, folder.ShareText));
            DiskUp.Visibility = folder.Parent == null ? Visibility.Collapsed : Visibility.Visible;
            FolderList.ItemsSource = folder.Children.Where(c => c.Size > 0).Take(200).ToList();
            FolderScroll.ScrollToTop();
            treemap.Show(folder);
            Motion.Enter(treemap);
        }

        private void UpdateDiskControls()
        {
            bool working = diskCancel != null;
            DiskResult.Visibility = diskRoot != null ? Visibility.Visible : Visibility.Collapsed;
            DiskEmpty.Visibility = diskRoot != null ? Visibility.Collapsed : Visibility.Visible;
            DiskBar.Visibility = DiskCurrent.Visibility = working ? Visibility.Visible : Visibility.Hidden;
            DiskStart.Content = working ? Lang.T("Durdur") : Lang.T("İncele");
            DiskStart.IsEnabled = diskPath != null;
            DrivePanel.IsEnabled = FolderButton.IsEnabled = !working;
            DiskAgain.Visibility = diskRoot != null ? Visibility.Visible : Visibility.Collapsed;
            if (working || diskRoot != null) return;
            DiskEmptyIcon.Source = Clips.Still("scan");
            DiskEmptyText.Text = diskPath == null ? Lang.T("Disk bulunamadı.") : Lang.T("Yeri neyin kapladığını görmek için diski inceleyin.");
        }
    }
}
