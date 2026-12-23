using System.Linq;
using System.Threading.Tasks;

namespace PCMAXX.Tests
{
    public static class SelfUpdatePageTests
    {
        private static Task<TestWindow> Open(FakeTools tools) { return TestWindow.Ready(null, tools, new Settings(null) { Animations = false, CheckVersion = true }); }

        [Test]
        public static async Task One_click_updates_and_reopens()
        {
            FakeTools tools = new FakeTools { NewVersion = "99.1" };
            using (TestWindow window = await Open(tools))
            {
                bool handed = false, closed = false;
                window.Window.HandOver = () => handed = true;
                window.Window.Closed += delegate { closed = true; };
                await window.Until(() => window.Shows("SelfUpdatePanel"), "bildirilmedi");
                Check.Equal("PCMAXX 99.1 çıktı", window.Text("SelfUpdateText"));
                Check.Equal("İndir ve güncelle", window.Label("VersionButton"));
                window.Answer = question => false;
                window.Click("SelfUpdateButton");
                await window.Idle();
                Check.That(!tools.Calls.Any(c => c.StartsWith("pcmaxx güncelle")) && window.Asked.Single().Contains("7,6 MB"), "sormadan indirilmez");
                window.Answer = question => true;
                window.Click("SelfUpdateButton");
                await window.Until(() => closed, "kapanmadı");
                Check.That(handed && tools.Calls.Contains("pcmaxx güncelle 99.1"), "yeni sürüme devredilir");
            }
        }

        [Test]
        public static async Task A_failed_update_keeps_the_program_open()
        {
            FakeTools tools = new FakeTools { NewVersion = "99.1", UpdateFails = "İndirilen dosya aynı değil." };
            using (TestWindow window = await Open(tools))
            {
                bool handed = false;
                window.Window.HandOver = () => handed = true;
                await window.Until(() => window.Shows("SelfUpdatePanel"), "bildirilmedi");
                window.Click("SelfUpdateButton");
                await window.Idle();
                Check.That(!handed && window.Window.IsVisible && window.Text("TaskTitle") == "PCMAXX güncellenemedi" && window.Text("TaskText") == tools.UpdateFails, "nedeni yazar");
                Check.That(window.Enabled("SelfUpdateButton"), "yeniden denenebilir");
            }
        }

        [Test]
        public static async Task The_next_start_tells_what_happened()
        {
            foreach (UpdateNews news in new[] { UpdateNews.Updated, UpdateNews.Failed, UpdateNews.None })
            {
                FakeTools tools = new FakeTools();
                Settings settings = new Settings(null) { Animations = false, ScanAtStart = false };
                NoticeWindow.TestArea = new System.Windows.Rect(-5600, 0, 500, 700);
                MainWindow window = new MainWindow(new FakeEngine(), tools, new FakeMonitor(), settings, true) { UpdateNews = news, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -5000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
                window.Show();
                await Task.Delay(150);
                Check.Equal(news == UpdateNews.Updated ? "PCMAXX " + Program.Version + " sürümüne güncellendi" : news == UpdateNews.Failed ? "PCMAXX güncellenemedi" : "", window.TaskTitle.Text);
                Check.Equal(news == UpdateNews.Updated, tools.Calls.Contains("güncelleme bitti"));
                Check.Equal(news != UpdateNews.None, tools.Calls.Contains("eskiyi sil"));
                Check.Equal(news == UpdateNews.Updated ? 1 : 0, settings.History.Count);
                window.Close();
            }
        }
    }
}
