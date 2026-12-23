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

        private void InitializeNetwork()
        {
            Dictionary<RadioButton, FrameworkElement> tabs = new Dictionary<RadioButton, FrameworkElement> { { TabTest, TestTab }, { TabDns, DnsTab }, { TabConnections, ConnectionsTab } };
            foreach (RadioButton tab in tabs.Keys) tab.Checked += delegate { ShowTab(tabs); };
            TestButton.Click += async delegate { await TestConnection(); };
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
                foreach (Button other in new[] { TestButton, DnsButton, ConnectionButton }) other.IsEnabled = other == button;
                button.Content = Lang.T("Durdur");
                text.Text = waiting;
                try { text.Text = await test(cancel.Token); }
                catch (OperationCanceledException) { text.Text = Lang.T("Durduruldu."); }
                catch (Exception e) { text.Text = Lang.T("Test yapılamadı.") + " " + e.Message; }
                networkCancel = null;
            }
            button.Content = label;
            foreach (Button other in new[] { TestButton, DnsButton, ConnectionButton }) other.IsEnabled = true;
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
