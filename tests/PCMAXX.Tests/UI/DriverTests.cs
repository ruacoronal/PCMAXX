using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    public static class DriverTests
    {
        [Test]
        public static async Task Drivers_can_be_searched_and_sorted()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavDrivers");
                Check.Equal(3, window.Count("DriverList"), "Microsoft sürücüleri gizli gelir");
                window.Toggle("MicrosoftCheck");
                Check.Equal(4, window.Count("DriverList"));
                window.Find<TextBox>("SearchBox").Text = "intel";
                Check.Equal(1, window.Count("DriverList"), "INTEL ile eşleşir");
                window.Find<TextBox>("SearchBox").Text = "yok böyle";
                Check.That(window.Shows("DriversEmpty"), "boş sonuç açıklanır");
                window.Find<TextBox>("SearchBox").Text = "";
                window.Select("Sort_New");
                Check.Equal(FakeEngine.Audio, ((DriverItem)window.Find<ListBox>("DriverList").Items[0]).Name);
            }
        }

        [Test]
        public static async Task A_driver_can_be_disabled_and_enabled()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavDrivers");
                window.Find<ListBox>("DriverList").SelectedIndex = 0;
                window.Click("DriverSwitch");
                await window.Until(() => window.Label("DriverSwitch") == "Etkinleştir", "devre dışı kalmadı");
                Check.Contains("Kod 22", window.Text("DriverState"));
                window.Click("DriverSwitch");
                await window.Until(() => window.Text("DriverState") == "Düzgün çalışıyor", "etkinleşmedi");
                Check.Sequence(window.Tools.Calls, "kapat NET", "aç NET");
            }
        }

        [Test]
        public static async Task The_display_driver_cannot_be_disabled()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavDrivers");
                window.Find<ListBox>("DriverList").SelectedIndex = 1;
                Check.Equal(FakeEngine.Graphics, window.Text("DriverName"));
                Check.That(!window.Enabled("DriverSwitch"), "ekran kararmasın diye kapalıdır");
                window.Click("DriverRollBack");
                await window.Idle();
                Check.Sequence(window.Tools.Calls, "geri al GPU");
                Check.That(window.Shows("RestartPanel"), "yeniden başlatma istenir");
            }
        }

        [Test]
        public static async Task The_report_escapes_html()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await TestWindow.Ready())
            {
                string file = folder.At("rapor.html");
                window.Window.PickFile = name => file;
                window.Select("NavDrivers");
                window.Click("ReportButton");
                await window.Idle();
                string html = File.ReadAllText(file);
                Check.Contains("DEV_51A3", html);
                Check.That(!html.Contains("VEN_8086&DEV"), "& işareti kaçırılmalı");
            }
        }

        [Test]
        public static async Task An_empty_backup_folder_is_refused()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Window.PickFolder = text => folder.Path;
                window.Select("NavBackup");
                window.Click("RestoreButton");
                await window.Idle();
                Check.Contains(".inf", window.Text("TaskText"));
                window.Click("BackupButton");
                await window.Idle();
                Check.Equal("54 sürücü paketi yedeklendi", window.Text("TaskTitle"));
            }
        }
    }
}
