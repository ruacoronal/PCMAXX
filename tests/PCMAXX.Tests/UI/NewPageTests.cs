using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace PCMAXX.Tests
{
    // Sistem bilgisi, ağ, sürücü değişiklikleri, çökmeler, başlangıç sekmeleri, bakım ayarı ve kalan klasörler
    public static class NewPageTests
    {
        private static string Shown(TestWindow window, string element)
        {
            window.Window.UpdateLayout();
            return string.Join("\n", TestWindow.Descendants(window.Find<DependencyObject>(element)).Select(d => d is TextBlock ? ((TextBlock)d).Text : d is TextBox ? ((TextBox)d).Text : ""));
        }

        [Test]
        public static async Task Serial_numbers_stay_hidden_until_asked()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                string copied = null;
                window.Window.CopyText = text => copied = text;
                Check.That(!window.Enabled("InfoCopy"), "okunmadan kopyalanamaz");
                window.Select("NavSystem");
                await window.Until(() => window.Enabled("InfoCopy"), "bilgi okunmadı");
                Check.That(Shown(window, "HardwareTab").Contains("Legion Pro 5") && !Shown(window, "HardwareTab").Contains("GIZLI"), "seri numarası görünmez");
                window.Click("InfoCopy");
                Check.That(copied.Contains("Legion Pro 5") && !copied.Contains("GIZLI"), "panoya da yazılmaz");
                window.Toggle("SecretCheck");
                Check.Contains("PF4GIZLI", Shown(window, "HardwareTab"));
                window.Click("InfoCopy");
                Check.Contains("PF4GIZLI", copied);
                window.Window.CopyText = text => { throw new System.Runtime.InteropServices.COMException("pano"); };
                window.Click("InfoCopy");    // Pano doluyken program çökmez
                window.Select("NavHome");
                window.Select("NavSystem");
                await window.Idle();
                Check.Equal(1, window.Tools.Calls.Count(c => c == "bilgi"), "yeniden okunmaz");
                window.Click("InfoRefresh");
                await window.Until(() => window.Tools.Calls.Count(c => c == "bilgi") == 2, "yenilenmedi");
            }
        }

        [Test]
        public static async Task The_system_report_follows_the_switch()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Window.PickFile = name => folder.At("rapor.html");
                window.Select("NavSystem");
                await window.Until(() => window.Enabled("InfoSave"), "bilgi okunmadı");
                window.Click("InfoSave");
                await window.Idle();
                string html = System.IO.File.ReadAllText(folder.At("rapor.html"));
                Check.That(html.Contains("Legion Pro 5") && !html.Contains("GIZLI"), "raporda seri numarası yok");
            }
        }

        [Test]
        public static async Task Unreadable_system_info_is_reported()
        {
            using (TestWindow window = await TestWindow.Ready(null, new FakeTools { InfoFails = true }))
            {
                window.Select("NavSystem");
                await window.Until(() => window.Text("InfoText") == "Bilgiler okunamadı.", "hata yazılmadı");
                Check.That(!window.Enabled("InfoCopy") && !window.Enabled("InfoSave"), "kopyalanacak bir şey yok");
            }
        }

        [Test]
        public static async Task The_speed_test_starts_and_stops_only_when_asked()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavSystem");
                window.Select("TabDisks");
                await window.Until(() => window.Count("DiskDetailList") == 2, "diskler okunmadı");
                Check.That(!window.Tools.Calls.Contains("hız testi"), "kendiliğinden başlamaz");
                Check.Contains("1 GB", window.Text("SpeedText"));    // Yazılacak miktar önceden söylenir
                window.Tools.SpeedGate.Reset();
                window.Click("SpeedButton");
                await window.Until(() => window.Tools.Calls.Contains("hız testi"), "başlamadı");
                Check.That(window.Label("SpeedButton") == "Durdur" && window.Shows("SpeedBar"), "durdurulabilir");
                window.Click("SpeedButton");
                await window.Until(() => window.Label("SpeedButton") == "Testi başlat", "durmadı");
                Check.That(!window.Shows("SpeedBar") && !window.Shows("SpeedResults") && window.Text("SpeedText").Contains("1 GB"), "eski haline döner");
                window.Tools.SpeedGate.Set();
                window.Click("SpeedButton");
                await window.Until(() => window.Shows("SpeedResults"), "sonuç yok");
                Check.Contains("6.890 MB/sn", Shown(window, "SpeedResults"));
                Check.Contains("68,4 MB/sn", Shown(window, "SpeedResults"));
                window.Tools.SpeedFails = true;
                window.Click("SpeedButton");
                await window.Until(() => window.Text("SpeedText").Contains("5 GB boş"), "hata yazılmadı");
                window.Tools.SpeedFails = false;
                window.Tools.SpeedGate.Reset();
                window.Click("SpeedButton");
                await window.Until(() => window.Shows("SpeedBar"), "başlamadı");    // Pencere test sürerken kapanır, asılı kalmamalı
            }
        }

        [Test]
        public static async Task Opening_the_network_page_sends_nothing()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                List<string> calls = window.Tools.Fake.Network.Calls;
                window.Select("NavNetwork");
                foreach (string tab in new[] { "TabDns", "TabConnections", "TabTest" }) window.Select(tab);
                await window.Idle();
                Check.Equal(0, calls.Count, "istek yok");
                window.Click("TestButton");
                await window.Until(() => window.Text("TestText") == "Bağlantı çalışıyor.", "test bitmedi");
                await window.Until(() => window.Count("TestList") == 4, "adımlar eksik");
                Check.That(calls.Count > 0, "düğme başlatır");

                window.Tools.NetworkGate.Reset();
                window.Click("TestButton");
                Check.That(!window.Enabled("DnsButton") && window.Label("TestButton") == "Durdur", "aynı anda tek test");
                window.Click("TestButton");
                await window.Until(() => window.Text("TestText") == "Durduruldu.", "durmadı");
                Check.That(window.Enabled("DnsButton") && window.Label("TestButton") == "Testi başlat", "düğmeler geri gelir");

                window.Select("TabDns");
                window.Click("DnsButton");
                await window.Until(() => window.Count("DnsList") == 5, "karşılaştırma bitmedi");
                Check.That(!window.Shows("DnsBar"), "çubuk gizlenir");
                window.Tools.Fake.Network.Dns = server => null;
                window.Click("DnsButton");
                await window.Until(() => window.Text("DnsText").Contains("Hiçbir sunucu"), "yanıtsız ağ söylenmedi");
                window.Select("TabConnections");
                window.Click("ConnectionButton");
                await window.Until(() => window.Count("ConnectionList") == 2, "bağlantılar gelmedi");
                Check.Contains("2 programın", window.Text("ConnectionText"));
            }
        }

        [Test]
        public static async Task Every_scan_is_recorded_in_the_timeline()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                Check.Equal(1, window.Engine.Recorded, "ilk tarama yazıldı");
                window.Select("NavDrivers");
                window.Find<ListBox>("DriverList").SelectedIndex = 0;
                window.Click("DriverSwitch");
                await window.Idle();
                await window.Until(() => window.Tools.Calls.Any(c => c.StartsWith("kapat ")), "cihaz kapanmadı");
                await window.Idle();
                Check.Equal(1, window.Engine.Recorded, "işlemden sonraki sessiz yenileme tarama sayılmaz");
                window.Select("NavHistory");
                window.Select("TabTimeline");
                await window.Until(() => window.Count("TimelineList") == 3, "değişiklikler gelmedi");
                Check.Contains("2 sürücü değişti", window.Text("TimelineText"));
                Check.Contains("eski sürüme dönüldü", Shown(window, "TimelineList"));
                Check.That(!window.Shows("ActionsTab") && window.Shows("TimelineTab"), "sekme değişir");
            }
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, ReadFails = true }))
                Check.Equal(0, window.Engine.Recorded, "okunamayan liste yazılmaz");
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, TimelineFails = true }))
            {
                window.Select("NavHistory");
                window.Select("TabTimeline");
                await window.Until(() => window.Text("TimelineText") == "Sürücü geçmişi okunamadı.", "hata yazılmadı");
            }
        }

        [Test]
        public static async Task A_crash_leads_to_its_device()
        {
            using (TestWindow window = await TestWindow.Ready(null, new FakeTools { DumpsClosed = false }))
            {
                window.Find<TextBox>("SearchBox").Text = "realtek";
                window.Select("NavHistory");
                window.Select("TabCrashes");
                await window.Until(() => window.Count("CrashList") == 3, "çökmeler gelmedi");
                Check.Contains("kesin değildir", window.Text("CrashText"));
                Check.Contains("Olası ilgili aygıt: " + FakeEngine.Graphics, Shown(window, "CrashList"));
                window.Window.UpdateLayout();
                List<Button> buttons = TestWindow.Descendants(window.Find<DependencyObject>("CrashList")).OfType<Button>().Where(b => b.Name == "DeviceButton").ToList();
                Check.Equal(2, buttons.Count(b => b.Visibility == Visibility.Visible), "aygıtı bilinmeyen satırda düğme yok");
                TestWindow.Press(buttons.First(b => b.Visibility == Visibility.Visible));
                await window.Until(() => window.Find<RadioButton>("NavDrivers").IsChecked == true, "sürücüler açılmadı");
                await window.Until(() => window.Find<ListBox>("DriverList").SelectedItem != null, "sürücü seçilmedi");
                Check.Equal("GPU", ((DriverItem)window.Find<ListBox>("DriverList").SelectedItem).DeviceId);
            }
        }

        [Test]
        public static async Task No_crashes_and_unreadable_logs_are_told_apart()
        {
            FakeTools tools = new FakeTools { NoCrashes = true, DumpsClosed = true };
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                window.Select("NavHistory");
                window.Select("TabCrashes");
                await window.Until(() => window.Text("CrashText").Contains("çökmesi yok"), "temiz günlük söylenmedi");
                Check.Contains("yönetici olarak", window.Text("CrashText"));
                tools.CrashesFail = true;
                window.Select("TabActions");
                window.Select("TabCrashes");
                await window.Until(() => window.Text("CrashText") == "Windows olay günlüğü okunamadı.", "hata yazılmadı");
            }
        }

        [Test]
        public static async Task Startup_tasks_and_services_can_be_managed()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavPerformance");
                await window.Until(() => window.Count("StartupList") == 4, "programlar gelmedi");
                window.Select("TabStartTasks");
                await window.Until(() => window.Count("StartupList") == 3, "görevler gelmedi");
                Check.That(!((CheckBox)window.Row("StartupList", 2)).IsEnabled, "güvenlik yazılımı kilitli");
                CheckBox box = (CheckBox)window.Row("StartupList", 0);
                box.IsChecked = false;
                TestWindow.Press(box);
                await window.Until(() => window.Tools.Calls.Contains("başlangıç Adobe Acrobat Update Task False"), "görev kapanmadı");
                await window.Until(() => window.Settings.History.Count > 0, "geçmişe yazılmadı");
                Check.Contains("Adobe Acrobat Update Task", window.Asked.Single());
                window.Asked.Clear();
                Check.Contains("kapatıldı", window.Settings.History[0].Title);

                window.Select("TabStartServices");
                await window.Until(() => window.Count("StartupList") == 2, "hizmetler gelmedi");
                window.Answer = question => false;
                box = (CheckBox)window.Row("StartupList", 0);
                box.IsChecked = false;
                TestWindow.Press(box);
                await window.Until(() => window.Asked.Count == 1, "sorulmadı");
                await window.Idle();
                Check.That(box.IsChecked == true && !window.Tools.Calls.Any(c => c.Contains("Genuine")), "vazgeçilince değişmez");
                window.Answer = question => true;
                box.IsChecked = false;
                TestWindow.Press(box);
                await window.Until(() => window.Tools.Calls.Contains("başlangıç Adobe Genuine Monitor Service False"), "hizmet kapanmadı");
                await window.Until(() => box.IsChecked == false, "kutu güncellenmedi");
                Check.Equal("3 program", window.Text("StartupValue"), "sayı yalnızca programlarındır");
            }
        }

        [Test]
        public static async Task Tasks_and_services_need_an_administrator()
        {
            using (TestWindow window = await TestWindow.Ready(elevated: false))
            {
                window.Select("NavPerformance");
                await window.Until(() => window.Count("StartupList") == 4, "programlar gelmedi");
                Check.That(window.Enabled("StartupList"), "programlar yönetici istemez");
                window.Select("TabStartServices");
                await window.Until(() => window.Count("StartupList") == 2, "hizmetler gelmedi");
                Check.That(!window.Enabled("StartupList") && window.Text("StartupText").Contains("yönetici"), "nedeni yazar");
                window.Select("TabStartPrograms");
                await window.Until(() => window.Enabled("StartupList"), "programlar yeniden açılmadı");
            }
            using (TestWindow window = await TestWindow.Ready(null, new FakeTools { StartupFails = true }))
            {
                window.Select("NavPerformance");
                window.Select("TabStartTasks");
                await window.Until(() => window.Text("StartupText") == "Zamanlanmış görevler okunamadı.", "hata yazılmadı");
            }
        }

        [Test]
        public static async Task Weekly_maintenance_is_chosen_by_the_user()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavSettings");
                Check.That(window.Find<CheckBox>("MaintenanceSwitch").IsChecked == false && !window.Enabled("MaintenanceChoices"), "başta kapalı");
                window.Toggle("MaintenanceSwitch");
                await window.Until(() => window.Tools.Calls.Contains("bakım True"), "görev kurulmadı");
                Check.That(window.Enabled("MaintenanceChoices") && window.Find<CheckBox>("Maintenance_Gecici").IsChecked == true && window.Find<CheckBox>("Maintenance_Tarayici").IsChecked == false, "yalnızca geçici dosyalar seçili gelir");
                window.Toggle("Maintenance_Tarayici");
                window.Toggle("Maintenance_Gecici");
                Check.Sequence(window.Settings.MaintenanceJunk, "Tarayici");
                window.Toggle("MaintenanceSwitch");
                await window.Until(() => window.Tools.Calls.Contains("bakım False"), "görev silinmedi");

                window.Tools.ScheduleFails = true;
                window.Toggle("MaintenanceSwitch");
                await window.Until(() => window.Shows("Dialog"), "hata gösterilmedi");
                Check.That(!window.Settings.Maintenance && window.Find<CheckBox>("MaintenanceSwitch").IsChecked == false, "kurulamayan görev açık görünmez");
            }
        }

        [Test]
        public static async Task Leftover_folders_move_only_when_chosen()
        {
            FakeTools tools = new FakeTools();
            Func<string, Leftover> folder = name => new Leftover { Path = @"C:\Program Files\" + name, Size = 5000 };
            tools.Leftovers = new List<Leftover> { folder("Blender"), folder("Blender Ayar"), folder("Blender Kullanımda") };
            tools.LeftoverStays = @"C:\Program Files\Blender Kullanımda";
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                window.Select("NavApps");
                await window.Until(() => window.Count("AppList") == 5, "programlar gelmedi");
                TestWindow.Press(window.Row("AppList", Index(window, "Blender")));
                await window.Until(() => window.Shows("LeftoverPanel"), "kalanlar gösterilmedi");
                await window.Idle();
                Check.Sequence(tools.KeptFolders, window.Settings.BackupFolder);
                Check.That(!window.Enabled("LeftoverButton") && tools.Leftovers.All(f => !f.Selected), "hiçbiri seçili gelmez");
                Check.That(!tools.Calls.Any(c => c.StartsWith("kutu")), "kendiliğinden taşınmaz");
                tools.Leftovers[0].Selected = tools.Leftovers[2].Selected = true;
                window.Answer = question => false;
                window.Click("LeftoverButton");
                await window.Idle();
                Check.That(!tools.Calls.Any(c => c.StartsWith("kutu")), "vazgeçilebilir");
                window.Answer = question => true;
                window.Click("LeftoverButton");
                await window.Idle();
                Check.Sequence(tools.Calls.Where(c => c.StartsWith("kutu")), "kutu Blender");
                Check.Equal(2, window.Count("LeftoverList"), "taşınmayanlar listede kalır");
                Check.Contains("Klasör kullanımda", window.Text("TaskText"));
                window.Click("LeftoverClose");
                Check.That(!window.Shows("LeftoverPanel"), "kapatılır");
            }
        }

        private static int Index(TestWindow window, string app)
        {
            return window.Find<ItemsControl>("AppList").Items.Cast<InstalledApp>().ToList().FindIndex(a => a.Name == app);
        }

        [Test]
        public static async Task New_rows_have_names_for_screen_readers()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Tools.Leftovers = new List<Leftover> { new Leftover { Path = @"C:\Program Files\Blender" } };
                window.Select("NavHistory");
                window.Select("TabCrashes");
                await window.Until(() => window.Count("CrashList") == 3, "çökmeler gelmedi");
                List<string> nameless = new List<string>();
                foreach (Tuple<string, string> page in new[] { Tuple.Create("NavHistory", "TabCrashes"), Tuple.Create("NavSystem", "TabDisks"), Tuple.Create("NavSystem", "TabHardware"), Tuple.Create("NavPerformance", "TabStartTasks"), Tuple.Create("NavNetwork", "TabDns"), Tuple.Create("NavSettings", "NavSettings") })
                {
                    window.Select(page.Item1);
                    window.Select(page.Item2);
                    await window.Idle();
                    window.Window.UpdateLayout();
                    foreach (Control control in TestWindow.Descendants(window.Window).OfType<Control>().Where(c => c.IsVisible && c.Focusable && (c is ButtonBase || c is TextBox)))
                        if (string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetName(control)) && !(((control as ContentControl) ?? new ContentControl()).Content is string) && !TestWindow.Descendants(control).OfType<TextBlock>().Any(t => t.Text != ""))
                            nameless.Add(page.Item2 + ": " + control.GetType().Name + " " + control.Name);
                }
                Check.Sequence(nameless.Distinct());
            }
        }
    }
}
