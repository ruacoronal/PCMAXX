using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace PCMAXX
{
    // Geçmiş sayfası
    public sealed partial class MainWindow
    {
        private void InitializeHistory()
        {
            NavHistory.Checked += async delegate { await ShowHistoryTab(); };
            Dictionary<RadioButton, FrameworkElement> tabs = new Dictionary<RadioButton, FrameworkElement> { { TabActions, ActionsTab }, { TabTimeline, TimelineTab }, { TabCrashes, CrashesTab } };
            foreach (RadioButton tab in tabs.Keys) tab.Checked += async delegate { ShowTab(tabs); await ShowHistoryTab(); };
            OnRowClick<CrashItem>(CrashList, (crash, button) => ShowDriver(crash.Driver));
            SystemRestoreButton.Click += delegate { Start("rstrui.exe", ""); };
        }

        private DriverTimeline timeline;    // null: yeniden okunacak
        private Task timelineTask, crashTask;

        private async Task ShowHistoryTab()
        {
            if (TabTimeline.IsChecked == true) { if (timeline == null) await Once(ref timelineTask, LoadTimeline); }
            else if (TabCrashes.IsChecked == true) await Once(ref crashTask, LoadCrashes);
            else await ReadHistory();
        }

        private async Task LoadTimeline()
        {
            TimelineText.Text = Lang.T("Okunuyor");
            DriverTimeline found;
            try { found = await Task.Run(() => engine.ReadTimeline()); }
            catch (Exception e) { TimelineText.Text = e.Message; return; }
            timeline = found;
            int latest = found.Changes.Count(c => c.Latest);
            string last = found.Last == null ? "" : Ago(found.Last.Value);
            TimelineText.Text = found.Last == null ? Lang.T("Sürücü sürümleri her taramada saklanır. Başlamak için bir tarama yapın.")
                : found.Previous == null ? Lang.T("İlk kayıt {0} alındı. Bundan sonraki taramalar bununla karşılaştırılır.", last) + (found.Changes.Count > 0 ? " " + Lang.T("Aşağıdakiler Windows'un günlüğünden okundu.") : "")
                : latest == 0 ? Lang.T("Son iki tarama arasında sürücü değişmedi ({0} ile {1}).", Ago(found.Previous.Value), last)
                : Lang.T("Son iki tarama arasında {2} sürücü değişti ({0} ile {1}).", Ago(found.Previous.Value), last, latest);
            ListCollectionView view = new ListCollectionView(found.Changes.Take(200).ToList());
            view.GroupDescriptions.Add(new PropertyGroupDescription("Day"));
            TimelineList.ItemsSource = view;
        }

        private async Task LoadCrashes()
        {
            CrashText.Text = Lang.T("Windows'un kayıtları okunuyor.");
            Inventory known = inventory;
            bool dumps = true;
            List<CrashItem> crashes;
            try
            {
                crashes = await Task.Run(() =>
                {
                    List<CrashItem> found = tools.ReadCrashes(out dumps);
                    if (found.Count > 0) SystemTools.FindDrivers(found, known.Drivers.Count > 0 ? known : engine.ReadInventory(delegate { }));
                    return found;
                });
            }
            catch (Exception e) { CrashText.Text = e.Message; return; }
            CrashText.Text = (crashes.Count == 0 ? Lang.T("Windows'un günlüğünde mavi ekran, beklenmedik kapanma ya da sürücü çökmesi yok.")
                : Lang.T("{0} kayıt bulundu. Nedenler kesin değildir; Windows'un yazdıklarına dayanan olasılıklardır.", crashes.Count)) + (dumps ? "" : " " + Lang.T("Bellek dökümlerine bakmak için programı yönetici olarak açın."));
            ListCollectionView view = new ListCollectionView(crashes.Take(200).ToList());
            view.GroupDescriptions.Add(new PropertyGroupDescription("Day"));
            CrashList.ItemsSource = view;
        }

        // Kurulu sürücüler sayfasında o sürücünün ayrıntısını açar.
        private async void ShowDriver(DriverItem driver)
        {
            if (inventory.Drivers.Count == 0) await RefreshInventory();
            DriverItem same = inventory.Drivers.FirstOrDefault(d => d.DeviceId == driver.DeviceId);
            NavDrivers.IsChecked = true;
            if (same == null) return;
            SearchBox.Text = "";
            if (!DriverList.Items.Contains(same)) MicrosoftCheck.IsChecked = true;
            FilterDrivers();
            DriverList.SelectedItem = same;
            DriverList.ScrollIntoView(same);
        }

        private void AddHistory(string icon, string title, string text, bool failed)
        {
            settings.Log(icon, title, text, failed);
            SaveSettings();
        }

        private async Task ReadHistory()
        {
            ShowHistory(settings.History);
            RestorePointText.Text = elevated ? Lang.T("Okunuyor") : Lang.T("Görmek için programı yönetici olarak açın.");
            Task<List<HistoryEntry>> installs = Task.Run(() => engine.ReadHistory());
            Task<List<HistoryEntry>> points = elevated ? Task.Run(() => engine.ReadRestorePoints()) : null;
            try { ShowHistory(settings.History.Concat(await installs)); }
            catch (Exception) { }    // Windows Update geçmişi okunamazsa programın kendi kayıtları kalır
            if (points == null) return;
            try
            {
                List<HistoryEntry> found = await points;
                RestorePointText.Text = found.Count == 0 ? Lang.T("Hiç geri yükleme noktası yok.")
                    : Lang.T("{0} nokta var. En yenisi: {1}", found.Count, found[0].Date.ToString("d MMMM yyyy HH:mm", Lang.Culture));
            }
            catch (Exception e) { RestorePointText.Text = e.Message; }
        }

        private void ShowHistory(IEnumerable<HistoryEntry> entries)
        {
            List<HistoryEntry> sorted = entries.OrderByDescending(h => h.Date).Take(150).ToList();
            ListCollectionView view = new ListCollectionView(sorted);
            view.GroupDescriptions.Add(new PropertyGroupDescription("Day"));
            HistoryList.ItemsSource = view;
            HistoryEmpty.Visibility = sorted.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
