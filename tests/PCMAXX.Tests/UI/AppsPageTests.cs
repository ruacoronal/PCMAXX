using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    public static class AppsPageTests
    {
        private static async Task<TestWindow> Open(FakeTools tools = null)
        {
            TestWindow window = await TestWindow.Ready(null, tools);
            window.Select("NavApps");
            await window.Until(() => window.Count("AppList") == 5, "programlar okunmadı");
            return window;
        }

        private static string[] Names(TestWindow window)
        {
            return window.Find<ItemsControl>("AppList").Items.Cast<InstalledApp>().Select(a => a.Name).ToArray();
        }

        [Test]
        public static async Task Apps_can_be_sorted_and_searched()
        {
            using (TestWindow window = await Open())
            {
                Check.Sequence(Names(window), "Blender", "Çizim Aracı", "Eski Oyun", "İnternet Hızı", "VLC media player");
                window.Select("AppSort_Size");
                Check.Equal("Eski Oyun", Names(window)[0]);
                window.Select("AppSort_Date");
                Check.Equal("Blender", Names(window)[0]);
                window.Find<TextBox>("AppSearch").Text = "INTERNET";
                Check.Sequence(Names(window), "İnternet Hızı");
                window.Find<TextBox>("AppSearch").Text = "yok böyle";
                Check.Equal(0, window.Count("AppList"));
            }
        }

        [Test]
        public static async Task Removed_apps_leave_the_list()
        {
            using (TestWindow window = await Open())
            {
                TestWindow.Press(window.Row("AppList", 0, "RowButton"));
                await window.Until(() => window.Count("AppList") == 4, "liste yenilenmedi");
                await window.Until(() => window.Tools.Calls.Count == 2, "kalan klasörlere bakılmadı");
                Check.Sequence(window.Tools.Calls, "kaldır Blender", "kalan Blender");
                Check.Equal("Blender kaldırıldı", window.Text("TaskTitle"));
                Check.Equal("Blender kaldırıldı", window.Settings.History[0].Title);
            }
        }

        [Test]
        public static async Task An_unfinished_uninstaller_is_not_reported_as_success()
        {
            // Kaldırıcı işi başka bir sürece devredip hemen kapanır.
            using (TestWindow window = await Open(new FakeTools { OnUninstall = delegate { } }))
            {
                TestWindow.Press(window.Row("AppList", 0, "RowButton"));
                await window.Until(() => window.Text("TaskTitle").Contains("hâlâ kurulu"), "durum yazılmadı");
                Check.Equal(0, window.Settings.History.Count);
            }
        }

        [Test]
        public static async Task Declining_changes_nothing()
        {
            using (TestWindow window = await Open(new FakeTools { UninstallCancelled = true }))
            {
                window.Answer = question => false;
                TestWindow.Press(window.Row("AppList", 0, "RowButton"));
                Check.Equal(0, window.Tools.Calls.Count);
                window.Answer = question => true;
                TestWindow.Press(window.Row("AppList", 0, "RowButton"));
                await window.Until(() => window.Text("TaskText").Contains("onaylamadınız"), "neden yazılmadı");
                Check.Equal(5, window.Count("AppList"));
            }
        }
    }
}
