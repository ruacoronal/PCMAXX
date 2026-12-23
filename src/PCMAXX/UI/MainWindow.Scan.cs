using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace PCMAXX
{
    // Hızlı ve detaylı tarama
    public sealed partial class MainWindow
    {
        private bool scanning;        // busy iken: yalnızca okuma yapılıyor
        private bool scanned;         // En az bir tarama sonuçlandı
        private bool fullScan;        // Son tarama detaylıydı
        private string updateFailure, inventoryFailure;    // Son taramanın hataları
        private TaskCompletionSource<bool> scanCancelled;

        private void ShowIdle()
        {
            SetBusy(false, PrimaryAction.Scan);
            SetDial("scan", 1, "");
            UpdatesEmptyText.Text = Lang.T("Henüz tarama yapılmadı.");
            UpdatesEmptyIcon.Source = Clips.Still("scan");
            Show(Lang.T("Taramaya hazır"), Lang.T("Hızlı tarama sürücülere, detaylı tarama bütün bilgisayara bakar."));
        }

        // Hızlı tarama yalnızca sürücülere ve cihazlara, detaylı tarama ayrıca temizliğe, büyük dosyalara ve performansa bakar.
        private async Task Scan(bool full)
        {
            if (busy) return;
            scanning = true;
            scanned = false;
            fullScan = full;
            updateFailure = inventoryFailure = null;
            scanCancelled = new TaskCompletionSource<bool>();
            SetBusy(true, PrimaryAction.StopScan);
            NavHome.IsChecked = true;
            Strip.Visibility = Visibility.Collapsed;
            dial.SetMood(Mood.Neutral);
            SetDial("scan", 0, "");
            showPercent = true;
            dial.Gauge.Set(0, 0);
            dial.Spin();
            Show(Lang.T("Cihazlar okunuyor"), "");

            updates = new List<UpdateItem>();
            UpdateList.ItemsSource = null;
            UpdatesCount.Text = ProblemsCount.Text = DriversCount.Text = "";
            UpdatesEmptyText.Text = Lang.T("Tarama sürüyor.");
            UpdatesEmptyIcon.Source = Clips.Still("scan");
            UpdatesEmpty.Visibility = Visibility.Visible;
            UpdateControls();

            // Okunan cihazların adları sırayla akar. Hepsi gösterilince ikinci adıma geçilir.
            ConcurrentQueue<string> names = new ConcurrentQueue<string>();
            int expected = Math.Max(inventory.DeviceCount, 200);
            int shown = 0;
            bool inventoryDone = false;
            DispatcherTimer ticker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(28) };
            ticker.Tick += delegate
            {
                string name;
                if (names.TryDequeue(out name))
                {
                    Detail.Text = name;
                    dial.Gauge.Set(0.4 * Math.Min(1, (double)++shown / expected), 120);
                }
                else if (inventoryDone)
                {
                    ticker.Stop();
                    Show(Lang.T("Windows Update'e soruluyor"), Lang.T("Yanıt gelmesi bir dakikayı bulabilir."));
                    dial.Gauge.Creep(0.4, 0.95, 30000);
                }
            };
            ticker.Start();

            Task others = full ? Task.WhenAll(ReadJunk(), ReadCleanable(), ReadPerformance(), tools.OtherAccount ? Task.FromResult(true) : ReadLarge(), tools.OtherAccount ? Task.FromResult(true) : ReadAppUpdates()) : Task.FromResult(true);
            Task<Inventory> inventoryTask = Task.Run(() => engine.ReadInventory(names.Enqueue));
            Task<List<UpdateItem>> updateTask = Task.Run(() => engine.SearchUpdates());

            if (await Task.WhenAny(inventoryTask, scanCancelled.Task) == scanCancelled.Task) { ScanStopped(ticker); return; }
            try { inventory = await inventoryTask; }
            catch (Exception e)
            {
                inventoryFailure = e.Message;
                inventory = new Inventory();
            }
            inventoryDone = true;
            ShowInventory(inventoryFailure);
            Inventory read = inventory;
            Task record = inventoryFailure == null ? Task.Run(() => engine.RecordDrivers(read)) : Task.FromResult(true);

            if (await Task.WhenAny(updateTask, scanCancelled.Task) == scanCancelled.Task) { ScanStopped(ticker); return; }
            try { updates = await updateTask; }
            catch (Exception e) { updateFailure = e.Message; }
            ticker.Stop();
            if (!others.IsCompleted)
            {
                Show(Lang.T("Bilgisayar inceleniyor"), Lang.T("Gereksiz ve büyük dosyalar aranıyor."));
                dial.Gauge.Creep(dial.Gauge.Value, 0.97, 9000);
                if (await Task.WhenAny(others, scanCancelled.Task) == scanCancelled.Task) { ScanStopped(ticker); return; }
            }
            await others;
            await record;
            timeline = null;
            dial.Gauge.Set(1, 450);
            if (Motion.Enabled) await Task.Delay(500);    // Kadran dolarken

            Engine.Match(inventory, updates);
            updates = updates.Where(u => !settings.IsSkipped(u) && (settings.ShowFirmware || !u.IsFirmware)).ToList();
            foreach (UpdateItem item in updates) item.PropertyChanged += OnItemChanged;
            UpdateList.ItemsSource = updates;
            if (NavUpdates.IsChecked == true) EnterRows(UpdateList);
            UpdatesCount.Text = updateFailure == null ? Recommended.ToString(Lang.Culture) : "";
            UpdatesEmptyText.Text = updateFailure ?? Lang.T("Windows Update'te bu bilgisayar için yeni sürücü yok.");
            UpdatesEmptyIcon.Source = Clips.Still(updateFailure == null ? "good" : "bad");
            UpdatesEmpty.Visibility = updates.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            scanning = false;
            scanned = true;
            dial.Rest();
            SetBusy(false, PrimaryAction.Scan);
            if (updateFailure == null)
            {
                settings.LastScan = DateTime.Now;
                SaveSettings();
            }
            ShowScanResult(true);
        }

        // Süren sorgular arka planda biter, sonuçları kullanılmaz.
        private void ScanStopped(DispatcherTimer ticker)
        {
            ticker.Stop();
            scanning = false;
            dial.Rest();
            dial.Gauge.Set(0);
            SetBusy(false, PrimaryAction.Scan);
            SetDial("scan", 1, "");
            UpdatesEmptyText.Text = Lang.T("Tarama durduruldu.");
            Show(Lang.T("Tarama durduruldu"), Lang.T("Sonuçları görmek için taramayı tamamlayın."));
        }

        private void ShowInventory(string error)
        {
            timeline = null;    // Sayfa açılınca yeniden okunur
            int problems = inventory.Problems.Count;
            ProblemList.ItemsSource = inventory.Problems;
            ProblemsCount.Text = error == null ? problems.ToString(Lang.Culture) : "";
            ProblemsEmptyText.Text = error ?? Lang.T("Bütün cihazlar düzgün çalışıyor.");
            ProblemsEmpty.Visibility = problems == 0 ? Visibility.Visible : Visibility.Collapsed;
            ProblemsEmptyIcon.Source = Clips.Still(error == null ? "good" : "bad");
            DriversCount.Text = error == null ? inventory.Drivers.Count.ToString(Lang.Culture) : "";
            FilterDrivers();
        }

        private async Task RefreshInventory()
        {
            if (busy) return;
            Inventory fresh;
            // Zaman çizelgesine yazılmaz: bu bir tarama değildir, son iki taramanın farkını silerdi. Değişikliği bir sonraki tarama yazar.
            try { fresh = await Task.Run(() => engine.ReadInventory(delegate { })); }
            catch (Exception) { return; }    // Eldeki liste kalır; bir sonraki tarama hatayı gösterir
            if (busy) return;
            inventory = fresh;
            inventoryFailure = null;
            ShowInventory(null);
            RefreshHome();
        }
    }
}
