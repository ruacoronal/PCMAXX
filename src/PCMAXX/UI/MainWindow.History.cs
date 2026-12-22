using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;

namespace PCMAXX
{
    // Geçmiş sayfası
    public sealed partial class MainWindow
    {
        private void InitializeHistory()
        {
            NavHistory.Checked += async delegate { await ReadHistory(); };
            SystemRestoreButton.Click += delegate { Start("rstrui.exe", ""); };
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
