using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace PCMAXX
{
    // Ağ sayfası. Sayfayı ya da sekmeyi açmak istek göndermez; testler düğmeyle başlar.
    public sealed partial class MainWindow
    {
        private CancellationTokenSource networkCancel;    // null: test sürmüyor
        private Button networkButton;                     // Süren testi durduran düğme

        private void InitializeNetwork()
        {
            Dictionary<RadioButton, FrameworkElement> tabs = new Dictionary<RadioButton, FrameworkElement> { { TabTest, TestTab }, { TabInternet, InternetTab }, { TabDns, DnsTab }, { TabConnections, ConnectionsTab } };
            foreach (RadioButton tab in tabs.Keys) tab.Checked += delegate { ShowTab(tabs); };
            TestButton.Click += async delegate { await TestConnection(); };
            FixNetworkButton.Click += async delegate { await FixConnection(); };
            ResetNetworkButton.Click += async delegate { await ResetNetwork(); };
            InternetButton.Click += async delegate { await MeasureInternet(); };
            DnsButton.Click += async delegate { await CompareDns(); };
            ConnectionButton.Click += async delegate { await ReadConnections(); };
        }

        private static void ShowTab(Dictionary<RadioButton, FrameworkElement> tabs)
        {
            foreach (KeyValuePair<RadioButton, FrameworkElement> tab in tabs)
            {
                tab.Value.Visibility = tab.Key.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                if (tab.Key.IsChecked == true) Motion.Enter(tab.Value);
            }
        }

        // Aynı anda tek test çalışır; süren testin düğmesi durdurur.
        private async Task RunNetworkTest(Button button, TextBlock text, string waiting, Func<CancellationToken, Task<string>> test)
        {
            if (networkCancel != null) { networkCancel.Cancel(); return; }
            string label = (string)button.Content;
            using (CancellationTokenSource cancel = networkCancel = new CancellationTokenSource())
            {
                networkButton = button;
                UpdateNetworkControls();
                button.Content = Lang.T("Durdur");
                text.Text = waiting;
                try { text.Text = await test(cancel.Token); }
                catch (OperationCanceledException) { text.Text = Lang.T("Durduruldu."); }
                catch (Exception e) { text.Text = Lang.T("Test yapılamadı.") + " " + e.Message; }
                networkCancel = null;
                networkButton = null;
            }
            button.Content = label;
            UpdateNetworkControls();
        }

        private void UpdateNetworkControls()
        {
            foreach (Button button in new[] { TestButton, InternetButton, DnsButton, ConnectionButton }) button.IsEnabled = button == networkButton || (!busy && networkCancel == null);
            FixNetworkButton.IsEnabled = ResetNetworkButton.IsEnabled = !busy && networkCancel == null && elevated;
            FixNetworkButton.ToolTip = ResetNetworkButton.ToolTip = ElevationHint;
        }

        private Task MeasureInternet()
        {
            return RunNetworkTest(InternetButton, InternetText, Lang.T("Ölçülüyor. Doğru sonuç için bu sırada indirme yapmayın."), async cancel =>
            {
                Action<InternetSpeed, double> show = (speed, done) =>
                {
                    PingValue.Text = speed.Ping == null ? "-" : Math.Round(speed.Ping.Value).ToString(Lang.Culture);
                    DownloadValue.Text = InternetSpeed.Text(speed.Download);
                    UploadValue.Text = InternetSpeed.Text(speed.Upload);
                    InternetBar.Value = done;
                };
                show(new InternetSpeed(), 0);
                InternetBar.Visibility = InternetTiles.Visibility = Visibility.Visible;
                try
                {
                    InternetSpeed result = await Task.Run(() => tools.MeasureInternet((speed, done) =>
                    {
                        InternetSpeed now = new InternetSpeed { Ping = speed.Ping, Download = speed.Download, Upload = speed.Upload };
                        Dispatcher.BeginInvoke(new Action(delegate { if (networkCancel != null) show(now, done); }));
                    }, cancel), cancel);
                    show(result, 1);
                    return result.Meaning;
                }
                finally { InternetBar.Visibility = Visibility.Collapsed; }
            });
        }

        private async Task FixConnection()
        {
            if (busy || networkCancel != null || WaitsForCommand()) return;
            dialogClip = "work";
            if (!await Confirm(Lang.T("Bağlantı sorunu çözülsün mü?"), Lang.T("Önce DNS önbelleği boşaltılır, sonra yeni adres istenir, en son ağ kartları yeniden başlatılır. Düzelince durulur. Bağlantınız kısa süre kesilebilir."), Lang.T("Çöz")) || busy) return;
            await RunTask(Lang.T("Bağlantı sorunu çözülüyor"), "", Lang.T("Bağlantı düzelmedi"), () =>
            {
                Outcome outcome = tools.FixConnection(step => Dispatcher.BeginInvoke(new Action(delegate { TaskText.Text = TestText.Text = step; })));
                return Tuple.Create(outcome.Reboot ? Lang.T("Yeniden başlatma gerekiyor") : Lang.T("Bağlantı çalışıyor"), outcome.Text, outcome.Reboot);
            }, "network");
            TestText.Text = TaskText.Text;
        }

        private async Task ResetNetwork()
        {
            if (busy || networkCancel != null || WaitsForCommand()) return;
            dialogClip = "warn";
            if (!await Confirm(Lang.T("Ağ ayarları sıfırlansın mı?"), Lang.T("Windows'un ağ bileşenleri ilk haline döner. Elle girdiğiniz IP ve DNS adresleri silinebilir, VPN programlarını yeniden kurmanız gerekebilir. Bilgisayarı yeniden başlatmanız gerekir. Bu işlem geri alınamaz."), Lang.T("Sıfırla")) || busy) return;
            await RunTask(Lang.T("Ağ ayarları sıfırlanıyor"), "", Lang.T("Ağ ayarları sıfırlanamadı"), () =>
            {
                Outcome outcome = tools.ResetNetwork();
                return Tuple.Create(outcome.Text, Lang.T("Tamamlanması için bilgisayarı yeniden başlatın."), outcome.Reboot);
            }, "network");
        }

        private Task TestConnection()
        {
            return RunNetworkTest(TestButton, TestText, Lang.T("Bağlantıya adım adım bakılıyor."), async cancel =>
            {
                ObservableCollection<NetworkStep> steps = new ObservableCollection<NetworkStep>();
                TestList.ItemsSource = steps;
                NetworkResult result = await Task.Run(() => tools.TestConnection(step => Dispatcher.BeginInvoke(new Action(delegate { steps.Add(step); })), cancel), cancel);
                return result.Summary;
            });
        }

        private Task CompareDns()
        {
            return RunNetworkTest(DnsButton, DnsText, Lang.T("Sunuculara sırayla soruluyor."), async cancel =>
            {
                DnsList.ItemsSource = null;
                DnsBar.Value = 0;
                DnsBar.Visibility = Visibility.Visible;
                Progress<double> progress = new Progress<double>(v => DnsBar.Value = v);
                try
                {
                    List<DnsServer> servers = await Task.Run(() => tools.CompareDns(((IProgress<double>)progress).Report, cancel), cancel);
                    DnsList.ItemsSource = servers;
                    EnterRows(DnsList);
                    return !servers[0].Fastest ? Lang.T("Hiçbir sunucu yanıt vermedi. Ağınız dışarıdaki DNS sunucularını engelliyor olabilir.")
                        : servers[0].Current ? Lang.T("Kullandığınız sunucu zaten en hızlısı.")
                        : Lang.T("Şu an en hızlısı {0}. Değiştirmek için Windows Ayarları'nda ağınızın DNS ayarına bu adresi yazın; PCMAXX ayarı değiştirmez.", servers[0].Name);
                }
                finally { DnsBar.Visibility = Visibility.Collapsed; }
            });
        }

        private Task ReadConnections()
        {
            return RunNetworkTest(ConnectionButton, ConnectionText, Lang.T("Bağlantılar okunuyor."), async cancel =>
            {
                List<ProgramConnections> programs = await Task.Run(() => tools.ReadConnections(), cancel);
                ConnectionList.ItemsSource = programs;
                EnterRows(ConnectionList);
                return programs.Count == 0 ? Lang.T("Açık bağlantı yok.") : Lang.T("{0} programın açık bağlantısı var. Liste o anı gösterir.", programs.Count);
            });
        }
    }
}
