using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    // Bildirim penceresi, ne zaman gösterileceği ve ayarları
    public static class NoticeTests
    {
        private static NoticeWindow Window(Notice notice)
        {
            NoticeWindow.TestArea = new Rect(-5600, 0, 500, 700);
            return new NoticeWindow(notice, new Settings(null) { Animations = false });
        }

        [Test]
        public static async Task The_notice_opens_quietly_in_the_corner()
        {
            NoticeWindow window = Window(MainWindow.SampleNotice());
            window.Show();
            await Task.Delay(50);
            Check.That(!window.IsActive && window.Topmost && !window.ShowInTaskbar && !window.ShowActivated, "odağı almaz");
            Check.That(Math.Abs(window.Left + window.ActualWidth - -5100) < 1 && Math.Abs(window.Top + window.ActualHeight - 700) < 1, "sağ alt köşe");
            Check.Equal(3, window.Rows.Items.Count);
            Button row = TestWindow.Descendants(window.Rows).OfType<Button>().ElementAt(1);
            TestWindow.Press(row);
            Check.That(window.Answer == NoticeAnswer.Opened && window.Page == "Apps" && !window.IsVisible, "satır kendi sayfasını açar");
        }

        [Test]
        public static async Task An_ordinary_notice_leaves_by_itself()
        {
            NoticeWindow window = Window(MainWindow.SampleNotice());
            window.Show();
            window.Tick(20);
            Check.That(window.IsVisible, "henüz süresi var");
            window.Tick(6);
            Check.Equal(NoticeAnswer.Expired, window.Answer);
            Notice urgent = MainWindow.SampleNotice();
            urgent.Findings[0].Urgent = true;
            window = Window(urgent);
            window.Show();
            window.Tick(600);
            Check.That(window.IsVisible && window.Life.Visibility == Visibility.Collapsed, "acil olan bekler");
            window.Close();
            window = Window(new Notice { Title = "Her şey yolunda" });
            window.Show();
            Check.That(window.LaterButton.Visibility == Visibility.Collapsed && (string)window.OpenButton.Content == "PCMAXX'i aç", "ertelenecek bir şey yok");
            window.Close();
            await Task.Delay(1);
        }

        private sealed class Desk
        {
            public DateTime Now = new DateTime(2026, 12, 23, 9, 0, 0);
            public bool CanShow = true, CloseWanted, Quit, Muted;
            public string Opened;
            public readonly NoticeHost Host;

            public Desk()
            {
                Host = new NoticeHost { Create = () => Window(MainWindow.SampleNotice()), CanShow = () => CanShow, CloseWanted = () => CloseWanted, Now = () => Now, Open = p => Opened = p, Mute = () => Muted = true, Quit = () => Quit = true };
            }

            public void Pass(double minutes) { Now = Now.AddMinutes(minutes); Host.Check(); }
        }

        [Test]
        public static async Task A_notice_waits_for_the_game_to_end()
        {
            Desk desk = new Desk { CanShow = false };
            desk.Host.Start();
            desk.Pass(30);
            Check.That(desk.Host.Shown == null && !desk.Quit, "oyun sürerken bekler");
            desk.CanShow = true;
            desk.Pass(1);
            Check.That(desk.Host.Shown != null, "oyun bitince gösterir");
            TestWindow.Press(desk.Host.Shown.MuteButton);
            Check.That(desk.Muted && desk.Quit, "susturur ve kapanır");
            desk = new Desk { CanShow = false };
            desk.Host.Start();
            desk.Pass(61);
            Check.That(desk.Quit && desk.Host.Shown == null, "bir saatten eski bildirim gösterilmez");
            await Task.Delay(1);
        }

        [Test]
        public static async Task A_notice_can_be_postponed_and_opened()
        {
            Desk desk = new Desk();
            desk.Host.Start();
            TestWindow.Press(desk.Host.Shown.LaterButton);
            Check.That(!desk.Quit && desk.Host.Shown == null, "program bekler");
            desk.Pass(59);
            Check.That(desk.Host.Shown == null, "bir saat dolmadı");
            desk.Pass(1);
            TestWindow.Press(desk.Host.Shown.OpenButton);
            Check.That(desk.Opened == "Home" && desk.Quit, "birden çok konu genel bakışı açar");
            desk = new Desk();
            desk.Host.Start();
            NoticeWindow shown = desk.Host.Shown;
            desk.CloseWanted = true;
            desk.Pass(0);
            Check.That(desk.Quit && !shown.IsVisible && desk.Opened == null, "kurulum isteyince kapanır");
            await Task.Delay(1);
        }

        [Test]
        public static void Only_known_pages_are_opened()
        {
            Check.Equal("Apps", Program.AskedPage(new[] { "/sorma", "/sayfa:Apps" }));
            foreach (string bad in new[] { "/sayfa:", "/sayfa:Yok", "/sayfa:Apps & calc", "Apps" }) Check.Equal(null, Program.AskedPage(new[] { bad }), bad);
        }

        [Test]
        public static async Task Every_page_of_a_notice_exists()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                Dictionary<string, string> places = new Dictionary<string, string>
                {
                    { "Home", "HomePage" }, { "Updates", "UpdatesPage" }, { "Problems", "ProblemsPage" }, { "Apps", "AppUpdatesTab" }, { "Cleaner", "CleanerPage" }, { "Disks", "DisksTab" }, { "Crashes", "CrashesTab" }, { "History", "HistoryPage" }, { "Version", "SettingsPage" }
                };
                Check.Sequence(MainWindow.Pages.Except(places.Keys));
                foreach (string page in MainWindow.Pages)
                {
                    window.Window.OpenPage(page);
                    await window.Idle();
                    Check.That(window.Find<UIElement>(places[page]).IsVisible, page);
                }
            }
        }

        [Test]
        public static async Task Notices_are_managed_in_settings()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavSettings");
                Check.That(!window.Enabled("NoticeChoices") && window.Text("ScheduleText").StartsWith("Kapalı"), "başta kapalı");
                window.Select("Schedule_Daily");
                await window.Until(() => window.Tools.Times != null, "görev kurulmadı");
                Check.Sequence(window.Tools.Times, ScanTime.Morning, ScanTime.Noon);
                Check.Contains("09:00, 13:00", window.Text("ScheduleText"));
                window.Toggle("Time_Evening");
                await window.Until(() => window.Tools.Times.Length == 3, "saat eklenmedi");
                window.Toggle("Time_Morning");
                window.Toggle("Time_Noon");
                window.Toggle("Time_Evening");
                Check.That(window.Find<CheckBox>("Time_Evening").IsChecked == true, "son saat kaldırılamaz");
                await window.Until(() => window.Tools.Times.Length == 1, "saatler azalmadı");
                window.Toggle("Notice_Cokme");
                window.Select("NoticeWhen_News");
                Check.That(!window.Settings.Notices.Contains("Cokme") && window.Settings.NoticeWhen == NoticeMode.News, "seçimler ayara yazılır");
                window.Select("NoticeWhen_Never");
                Check.That(window.Settings.NoticeWhen == NoticeMode.Never && window.Settings.Schedule == ScanSchedule.Daily, "bildirim taramadan ayrı kapatılır");
                window.Settings.MutedUntil = DateTime.Today.AddDays(1);
                window.Select("Schedule_Weekly");
                Check.That(window.Shows("MutedButton"), "susturma görünür");
                window.Click("MutedButton");
                Check.That(window.Settings.MutedUntil == null && !window.Shows("MutedButton"), "kaldırılabilir");

                window.Tools.ScheduleFails = true;
                window.Select("Schedule_Daily");
                await window.Until(() => window.Shows("Dialog"), "hata gösterilmedi");
                Check.Equal(ScanSchedule.Weekly, window.Settings.Schedule, "kurulamayan görev seçili kalmaz");
                window.Click("DialogOk");
                window.Click("SampleButton");
                NoticeWindow sample = Application.Current.Windows.OfType<NoticeWindow>().Single();
                TestWindow.Press(sample.OpenButton);
                Check.That(window.Shows("HomePage"), "örnek de sayfa açar");
            }
        }

        [Test]
        public static async Task Setup_offers_automatic_scans()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Settings.Load(folder.At("ayarlar.xml"));
                settings.Animations = false;
                FakeTools tools = new FakeTools();
                SetupWindow window = SetupTests.Open(tools, false, settings);
                Check.That(window.AutoPanel.IsVisible && window.AutoCheck.IsChecked == true && window.MaintenanceCheck.IsChecked == false && window.VersionCheck.IsChecked == true, "tarama önerilir, silen bakım önerilmez");
                window.Time_Morning.IsChecked = false;
                window.Time_Evening.IsChecked = true;
                window.Notice_Program.IsChecked = false;
                window.VersionCheck.IsChecked = false;
                window.NotifyCheck.IsChecked = false;
                window.MaintenanceCheck.IsChecked = true;
                TestWindow.Press(window.MainButton);
                await SetupTests.Until(() => window.TitleText.Text == "PCMAXX kuruldu", "kurulmadı");
                Check.Sequence(tools.Calls, "kur True", "zamanla Daily", "bakım True");
                Check.Sequence(tools.Times, ScanTime.Noon, ScanTime.Evening);
                Settings saved = Settings.Load(folder.At("ayarlar.xml"));
                Check.That(saved.Schedule == ScanSchedule.Daily && saved.NoticeWhen == NoticeMode.Never && saved.ScanTimes.Length == 2 && !saved.Notices.Contains("Program") && !saved.CheckVersion && saved.Maintenance && saved.MaintenanceJunk.Single() == "Gecici", "ayarlara yazılır");
                Check.That(!window.AutoPanel.IsVisible, "bitince gizlenir");
                window.Close();

                // Yeniden kurarken seçimler eski haliyle gelir, kapatılınca görevler silinir.
                tools = new FakeTools { Installed = new InstallState { Path = "x", Version = "6.0.0" } };
                window = SetupTests.Open(tools, false, saved);
                Check.That(window.AutoCheck.IsChecked == true && window.Time_Evening.IsChecked == true && window.Time_Morning.IsChecked == false && window.Notice_Program.IsChecked == false && window.NotifyCheck.IsChecked == false, "eski seçimler");
                window.AutoCheck.IsChecked = false;
                window.MaintenanceCheck.IsChecked = false;
                TestWindow.Press(window.MainButton);
                await SetupTests.Until(() => window.TitleText.Text == "PCMAXX kuruldu", "kurulmadı");
                Check.Sequence(tools.Calls, "kur False", "zamanla Off", "bakım False");
                Check.That(Settings.Load(folder.At("ayarlar.xml")).Schedule == ScanSchedule.Off, "kapalı kalır");
                window.Close();

                tools = new FakeTools();
                tools.Fake.Machine.Account = AccountMatch.Other;
                window = SetupTests.Open(tools, false);
                Check.That(!window.AutoPanel.IsVisible, "başka hesapla önerilmez");
                TestWindow.Press(window.MainButton);
                await SetupTests.Until(() => window.TitleText.Text == "PCMAXX kuruldu", "kurulmadı");
                Check.Sequence(tools.Calls, "kur True");
                window.Close();
            }
        }

        [Test]
        public static async Task The_network_page_measures_and_repairs()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavNetwork");
                window.Select("TabInternet");
                await window.Idle();
                Check.Equal(0, window.Tools.Fake.Network.Calls.Count, "sayfa açılınca ölçülmez");
                window.Click("InternetButton");
                await window.Until(() => window.Text("InternetText").StartsWith("Çok hızlı"), "ölçülmedi");
                Check.That(window.Text("DownloadValue") == "100" && window.Text("UploadValue") == "20" && window.Text("PingValue") == "12", "değerler");
                window.Tools.NetworkGate.Reset();
                window.Click("InternetButton");
                Check.That(window.Label("InternetButton") == "Durdur" && !window.Enabled("FixNetworkButton") && !window.Enabled("TestButton"), "aynı anda tek iş");
                window.Click("InternetButton");
                await window.Until(() => window.Text("InternetText") == "Durduruldu.", "durmadı");
                window.Tools.NetworkGate.Set();

                window.Select("TabTest");
                window.Answer = question => false;
                window.Click("FixNetworkButton");
                await window.Idle();
                Check.That(!window.Tools.Calls.Contains("bağlantı çöz"), "vazgeçilebilir");
                window.Answer = question => true;
                window.Click("FixNetworkButton");
                await window.Idle();
                Check.Equal("Bağlantı çalışıyor", window.Text("TaskTitle"));
                window.Tools.RepairFails = true;
                window.Click("FixNetworkButton");
                await window.Idle();
                Check.Equal("Bağlantı düzelmedi", window.Text("TaskTitle"));
                Check.That(!window.Tools.Calls.Contains("ağ sıfırla"), "sıfırlama kendiliğinden yapılmaz");
                window.Click("ResetNetworkButton");
                await window.Idle();
                Check.Contains("geri alınamaz", window.Asked.Last());
                Check.That(window.Shows("RestartPanel"), "yeniden başlatma istenir");
            }
            using (TestWindow window = await TestWindow.Ready(elevated: false))
            {
                window.Select("NavNetwork");
                Check.That(window.Enabled("TestButton") && !window.Enabled("FixNetworkButton") && !window.Enabled("ResetNetworkButton"), "onarım yönetici ister");
            }
        }
    }
}
