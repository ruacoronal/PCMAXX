using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace PCMAXX
{
    // Performans sayfası ve canlı izleme
    public sealed partial class MainWindow
    {
        private readonly DispatcherTimer monitorTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly Chart processorChart = new Chart(100), memoryChart = new Chart(100), networkChart = new Chart(0);
        private PerformanceInfo performance;      // null: henüz okunmadı
        private Task performanceTask;
        private bool readingPerformance, sampling;
        private bool showingPower;                // Güç modu koddan işaretleniyor

        private Task ReadPerformance() { return Once(ref performanceTask, LoadPerformance); }

        private void InitializePerformance()
        {
            NavPerformance.Checked += async delegate
            {
                startupTasks = startupServices = null;    // Başka bir program bu arada değiştirmiş olabilir
                await ReadPerformance();
            };
            DiskButton.Click += async delegate
            {
                await RunTask(Lang.T("Disk iyileştiriliyor"), Lang.T("Diskin türüne göre birkaç dakika sürebilir."), Lang.T("Disk iyileştirilemedi"), () =>
                {
                    tools.OptimizeDisk();
                    return Tuple.Create(Lang.T("Disk iyileştirildi"), Lang.T("Windows bu işlemi haftada bir kendisi de yapar."), false);
                }, "gauge");
            };
            PowerSaver.Checked += async delegate { await SetPower(PowerMode.Saver); };
            PowerBalanced.Checked += async delegate { await SetPower(PowerMode.Balanced); };
            PowerPerformance.Checked += async delegate { await SetPower(PowerMode.Performance); };
            TabStartPrograms.Checked += delegate { ShowStartup(); };
            TabStartTasks.Checked += delegate { ShowStartup(); };
            TabStartServices.Checked += delegate { ShowStartup(); };
            StartupList.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnStartupClick));
            ProcessorChart.Children.Add(processorChart);
            MemoryChart.Children.Add(memoryChart);
            NetworkChart.Children.Add(networkChart);
            // Yalnızca sayfa görünürken ölçer.
            monitorTimer.Tick += async delegate { await ReadSample(); };
            PerformancePage.IsVisibleChanged += delegate(object sender, DependencyPropertyChangedEventArgs e)
            {
                if ((bool)e.NewValue) monitorTimer.Start(); else monitorTimer.Stop();
            };
        }

        private async Task LoadPerformance()
        {
            readingPerformance = true;
            UpdatePageControls();
            try { performance = await Task.Run(() => tools.ReadPerformance()); }
            catch (Exception e) { DiskText.Text = e.Message; }
            readingPerformance = false;
            if (performance != null) ShowPerformance();
            UpdatePageControls();
            RefreshHome();
        }

        private void ShowPerformance()
        {
            showingPower = true;
            PowerSaver.IsChecked = performance.Power == PowerMode.Saver;
            PowerBalanced.IsChecked = performance.Power == PowerMode.Balanced;
            PowerPerformance.IsChecked = performance.Power == PowerMode.Performance;
            showingPower = false;
            PowerText.Text = performance.Power == PowerMode.Unsupported ? Lang.T("Bu bilgisayarda güç modu değiştirilemiyor.")
                : performance.Power == PowerMode.Performance ? Lang.T("İşlemci en yüksek hızda. Pil daha çabuk biter, fan daha çok çalışır.")
                : performance.Power == PowerMode.Saver ? Lang.T("Pil ömrü önde. Ağır işlerde yavaşlık hissedebilirsiniz.")
                : Lang.T("Hız ve pil ömrü dengede.");
            int hours = (int)performance.Uptime.TotalHours;
            UptimeValue.Text = hours < 1 ? Lang.T("Az önce") : hours < 48 ? Lang.T("{0} saat önce", hours) : Lang.T("{0} gün önce", hours / 24);
            if (performance.Disks != "") DiskText.Text = performance.Disks;
            FreeValue.Text = Lang.T("{0} boş", Format.Bytes(performance.DiskFree));
            ShowBattery(performance.Battery);
            ShowStartup();
            ShowStartupCount();
        }

        private List<StartupItem> startupTasks, startupServices;    // null: henüz okunmadı
        private bool changingStartup;

        // Görevler ve hizmetler ancak sekmesi açılınca okunur.
        private async void ShowStartup()
        {
            bool tasks = TabStartTasks.IsChecked == true, services = TabStartServices.IsChecked == true;
            string needed = elevated ? "" : " " + Lang.T("Değiştirmek için programı yönetici olarak açın.");
            StartupText.Text = tasks ? Lang.T("Programların kurduğu görevler. Windows'unkiler gösterilmez. Kapattığınız görevi buradan yeniden açabilirsiniz.") + needed
                : services ? Lang.T("Başka yayıncıların, kendiliğinden başlayan hizmetleri. Kapattığınız hizmet çalışıyorsa durdurulmaz; bundan sonra yalnızca programı gerek duyunca başlar.") + needed
                : Lang.T("Kapattığınız program Windows ile birlikte açılmaz, kendiniz açtığınızda yine çalışır.");
            if (!tasks && !services) StartupList.ItemsSource = performance == null ? null : performance.Startup;
            else if ((tasks ? startupTasks : startupServices) != null) StartupList.ItemsSource = tasks ? startupTasks : startupServices;
            else
            {
                StartupList.ItemsSource = null;
                List<StartupItem> found;
                string error = null;
                try { found = await Task.Run(() => tasks ? tools.ReadStartupTasks() : tools.ReadStartupServices()); }
                catch (Exception e)
                {
                    found = new List<StartupItem>();
                    error = e.Message;
                }
                if (tasks) startupTasks = found; else startupServices = found;
                if ((tasks ? TabStartTasks : TabStartServices).IsChecked != true) return;    // Bu arada başka sekmeye geçildi
                StartupList.ItemsSource = found;
                if (error != null) StartupText.Text = error;
                else if (found.Count == 0) StartupText.Text = tasks ? Lang.T("Başka programların kurduğu görev yok.") : Lang.T("Kendiliğinden başlayan, başka yayıncılara ait hizmet yok.");
            }
            UpdatePerformanceControls();
        }

        private void ShowBattery(BatteryInfo battery)
        {
            BatteryPanel.Visibility = battery == null ? Visibility.Collapsed : Visibility.Visible;
            if (battery == null) return;
            double health = battery.Health;
            BatteryTitle.Text = health < 0 ? Lang.T("Pil") : Lang.T("Pil sağlığı {0}", Format.Percent((int)Math.Round(health * 100)));
            string state = battery.Percent < 0 ? "" : (battery.PluggedIn ? Lang.T("Şu an {0} dolu, fişe takılı.", Format.Percent(battery.Percent)) : Lang.T("Şu an {0} dolu.", Format.Percent(battery.Percent))) + " ";
            BatteryText.Text = state + (health < 0 ? Lang.T("Pil, kapasitesini bildirmiyor.")
                : (battery.Cycles > 0 ? Lang.T("Yeniyken {0}, şimdi {1} alıyor, {2} kez şarj edildi.", WattHours(battery.Design), WattHours(battery.Full), battery.Cycles)
                    : Lang.T("Yeniyken {0}, şimdi {1} alıyor.", WattHours(battery.Design), WattHours(battery.Full)))
                    + (health < 0.6 ? " " + Lang.T("Çalışma süresi kısaldıysa pili değiştirmeyi düşünün.") : ""));
            BatteryBar.Visibility = health < 0 ? Visibility.Collapsed : Visibility.Visible;
            BatteryBar.Value = 100 * Math.Max(0, health);
        }

        private static string WattHours(long milliwattHours)
        {
            return (milliwattHours / 1000.0).ToString("0.#", Lang.Culture) + " Wh";
        }

        private void ShowStartupCount()
        {
            StartupValue.Text = Lang.T("{0} program", performance.Startup.Count(s => s.Enabled));
        }

        private async Task SetPower(PowerMode mode)
        {
            if (showingPower || performance == null) return;
            string error = null;
            try
            {
                await Task.Run(() => tools.SetPower(mode));
                performance.Power = mode;
            }
            catch (Exception e) { error = e.Message; }
            ShowPerformance();
            if (error != null) await Ask("warn", Lang.T("Güç modu değişmedi"), error, Lang.T("Tamam"), false);
        }

        private async void OnStartupClick(object sender, RoutedEventArgs e)
        {
            CheckBox box = e.OriginalSource as CheckBox;
            StartupItem item = box == null ? null : box.DataContext as StartupItem;
            if (item == null) return;
            if (changingStartup) { box.IsChecked = item.Enabled; return; }    // Önceki değişiklik sürüyor
            bool wanted = box.IsChecked == true;
            if (item.Kind != StartupKind.Program && !wanted)
            {
                box.IsChecked = true;    // Onaylanana kadar eski halinde görünür
                dialogClip = "warn";
                if (!await Confirm(Lang.T("{0} kendiliğinden başlamasın mı?", item.Name), item.Kind == StartupKind.Service ? Lang.T("Donanım ve güncelleme hizmetleri kapanınca bazı özellikler çalışmayabilir. Buradan yeniden açabilirsiniz.")
                    : Lang.T("Güncelleme görevleri kapanınca program eski kalabilir. Güvenlik yazılımınızın göreviyse kapatmayın. Buradan yeniden açabilirsiniz."), Lang.T("Kapat")) || busy) return;
            }
            string error = null;
            changingStartup = true;
            try { await Task.Run(() => tools.SetStartup(item, wanted)); }
            catch (Exception x) { error = x.Message; }
            changingStartup = false;
            box.IsChecked = item.Enabled;
            if (error == null && item.Kind != StartupKind.Program)
                AddHistory("component", item.Enabled ? Lang.T("{0} yeniden açıldı", item.Name) : Lang.T("{0} kapatıldı", item.Name), item.Kind == StartupKind.Task ? Lang.T("Zamanlanmış görev") : Lang.T("Hizmet"), false);
            ShowStartupCount();
            RefreshHome();
            if (error != null) await Ask("warn", Lang.T("{0} değiştirilemedi", item.Name), error, Lang.T("Tamam"), false);
        }

        private async Task ReadSample()
        {
            if (sampling || WindowState == WindowState.Minimized) return;
            sampling = true;
            try
            {
                Sample sample = await Task.Run(() => monitor.Read());
                ProcessorValue.Text = Format.Percent((int)sample.Processor);
                MemoryValue.Text = Format.Percent((int)sample.Memory);
                NetworkValue.Text = "↓ " + Speed(sample.Download) + "   ↑ " + Speed(sample.Upload);
                processorChart.Add(sample.Processor);
                memoryChart.Add(sample.Memory);
                networkChart.Add(sample.Download + sample.Upload);
            }
            catch (System.Net.NetworkInformation.NetworkInformationException) { }    // Ağ kartı tam bu sırada kapandı
            finally { sampling = false; }
        }

        private static string Speed(double bytes)
        {
            return bytes < 1024 ? "0 KB" : Format.Bytes((long)bytes);
        }

        private void UpdatePerformanceControls()
        {
            PowerPanel.IsEnabled = !busy && performance != null && performance.Power != PowerMode.Unsupported;
            StartupList.IsEnabled = !busy && (elevated || TabStartPrograms.IsChecked == true);
            DiskButton.IsEnabled = !busy && elevated;
            DiskButton.ToolTip = ElevationHint;
        }
    }
}
