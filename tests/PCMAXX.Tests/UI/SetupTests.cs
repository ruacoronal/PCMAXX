using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    // Kurulum penceresi, ayarlardaki kurulum bölümü ve varsayılan uygulamalar
    public static class SetupTests
    {
        internal static SetupWindow Open(FakeTools tools, bool removing, Settings settings = null)
        {
            SetupWindow window = new SetupWindow(tools, settings ?? new Settings(null) { Animations = false }, removing, true)
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0, ShowInTaskbar = false, ShowActivated = false, IsRunning = () => false, Launch = delegate { }
            };
            window.Show();
            return window;
        }

        internal static async Task Until(Func<bool> condition, string message)
        {
            for (int i = 0; i < 3000 && !condition(); i++) await Task.Delay(10);
            Check.That(condition(), message);
        }

        [Test]
        public static async Task The_setup_window_installs_and_opens_the_program()
        {
            FakeTools tools = new FakeTools();
            Settings settings = new Settings(null) { Animations = false, Schedule = ScanSchedule.Daily };
            SetupWindow window = Open(tools, false, settings);
            bool closed = false;
            string opened = null;
            window.Closed += delegate { closed = true; };
            window.Launch = (file, arguments) => opened = file + arguments;
            window.DesktopCheck.IsChecked = false;
            Check.That(window.AutoCheck.IsChecked == true, "eski seçim");
            TestWindow.Press(window.MainButton);
            Check.That(!window.CloseButton.IsEnabled, "kurulum yarıda kesilemez");
            await Until(() => window.TitleText.Text == "PCMAXX kuruldu", "kurulmadı");
            Check.Sequence(tools.Calls, "kur False", "zamanla Daily");
            TestWindow.Press(window.MainButton);
            Check.That(closed && opened == Program.Location, "kurulu program açılır");
        }

        [Test]
        public static async Task Setup_errors_can_be_retried()
        {
            FakeTools tools = new FakeTools { InstallFails = true };
            SetupWindow window = Open(tools, false);
            TestWindow.Press(window.MainButton);
            await Until(() => window.ErrorText.IsVisible, "hata gösterilmedi");
            tools.InstallFails = false;
            TestWindow.Press(window.MainButton);
            await Until(() => window.TitleText.Text == "PCMAXX kuruldu", "yeniden denenemedi");
            Check.That(!window.ErrorText.IsVisible, "eski hata silinir");
            window.Close();
        }

        [Test]
        public static async Task Removing_waits_for_the_open_program()
        {
            FakeTools tools = new FakeTools { Installed = new InstallState { Path = Program.Location, Version = "6.0.0" } };
            SetupWindow window = Open(tools, true);
            window.IsRunning = () => true;
            TestWindow.Press(window.MainButton);
            Check.Contains("PCMAXX açık", window.ErrorText.Text);
            Check.Equal(0, tools.Calls.Count);
            window.IsRunning = () => false;
            TestWindow.Press(window.MainButton);
            await Until(() => window.TitleText.Text == "PCMAXX kaldırıldı", "kaldırılmadı");
            Check.Sequence(tools.Calls, "zamanla Off", "bakım False", "pcmaxx kaldır");
            window.Close();
        }

        [Test]
        public static async Task Another_accounts_settings_are_not_claimed_to_be_deleted()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Settings.Load(folder.At("ayarlar.xml"));
                settings.Animations = false;
                settings.Save();
                FakeTools tools = new FakeTools { Installed = new InstallState { Path = "x", Version = "6.0" } };
                tools.Fake.Machine.Account = AccountMatch.Other;
                SetupWindow window = Open(tools, true, settings);
                Check.That(!window.DeleteSettingsCheck.IsEnabled && ((string)window.DeleteSettingsCheck.Content).Contains("başka bir hesap"), "nedeni yazar");
                Check.Throws<UserException>(() => tools.RemoveProgram(settings, true));
                tools.ProgramOpen = true;
                TestWindow.Press(window.MainButton);
                await Until(() => window.ErrorText.IsVisible, "başka oturumdaki kopya söylenmedi");
                Check.That(!window.DeleteSettingsCheck.IsEnabled && tools.Calls.Count == 0, "kapalı kalır, hiçbir şeye dokunulmaz");
                tools.ProgramOpen = false;
                TestWindow.Press(window.MainButton);
                await Until(() => window.TitleText.Text == "PCMAXX kaldırıldı", "kaldırılmadı");
                Check.That(System.IO.File.Exists(folder.At("ayarlar.xml")) && !window.BodyText.Text.Contains("silindi"), "silindi denmez");
                Check.Sequence(tools.Fake.Machine.Awake, "uyanık: PCMAXX kaldırılıyor", "serbest", "uyanık: PCMAXX kaldırılıyor", "serbest");
                window.Close();
            }
        }

        [Test]
        public static async Task The_program_can_be_installed_and_removed_from_settings()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                bool closed = false;
                window.Window.Closed += delegate { closed = true; };
                window.Select("NavSettings");
                Check.That(window.Shows("InstallButton") && !window.Shows("RemoveButton"), "önce yalnızca kurulabilir");
                window.Click("InstallButton");
                await window.Until(() => window.Shows("RemoveButton"), "kurulmadı");
                await window.Idle();
                Check.Equal("Bu bilgisayarda kurulu", window.Text("InstallTitle"));
                Check.That(!window.Shows("InstallButton"), "kurulu program kendini yeniden kurmaz");
                window.Toggle("DesktopSwitch");
                await window.Until(() => window.Tools.Calls.Contains("masaüstü False"), "kısayol değişmedi");
                window.Click("RemoveButton");
                await window.Until(() => closed, "kaldırılınca kapanmadı");
                Check.Sequence(window.Tools.Calls, "kur True", "masaüstü False", "zamanla Off", "bakım False", "pcmaxx kaldır");
            }
        }

        [Test]
        public static async Task Default_apps_are_changed_in_windows_settings()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavApps");
                window.Select("TabDefaults");
                await window.Until(() => window.Count("DefaultList") == 4, "varsayılanlar okunmadı");
                DefaultType pdf = window.Find<ItemsControl>("DefaultList").Items.Cast<DefaultType>().First(t => t.Id == ".pdf");
                TestWindow.Press(window.Row("DefaultList", 1, "ChangeButton"));
                Check.That(pdf.Selected, "seçenekler açılır");
                window.Window.UpdateLayout();
                Button other = TestWindow.Descendants(window.Find<ItemsControl>("DefaultList")).OfType<Button>().First(b => b.IsVisible && b.DataContext is AppChoice && !((AppChoice)b.DataContext).IsCurrent);
                TestWindow.Press(other);
                Check.Sequence(window.Tools.Calls, "varsayılan Adobe Acrobat");
                Check.Contains(".pdf satırına", window.Text("TaskText"));

                window.Click("AppRefresh");
                await window.Idle();
                Check.Equal(0, window.Settings.History.Count, "Windows'ta seçilmeden değişti denmez");
                window.Tools.PdfApp = "Adobe Acrobat";
                window.Click("AppRefresh");
                await window.Until(() => window.Settings.History.Count == 1, "değişiklik görülmedi");
                Check.Equal("PDF belgeleri: Adobe Acrobat", window.Text("TaskTitle"));
                Check.That(!window.Row("DefaultList", 3, "ChangeButton").IsEnabled, "seçeneği olmayan tür değiştirilemez");
            }
        }
    }
}
