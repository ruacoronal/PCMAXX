using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    public static class CleanerTests
    {
        private static async Task<TestWindow> OpenJunk(FakeTools tools)
        {
            TestWindow window = await TestWindow.Ready(null, tools);
            window.Select("NavCleaner");
            await window.Until(() => window.Text("JunkTitle").Contains("bulundu"), "artıklar okunmadı");
            return window;
        }

        [Test]
        public static async Task Only_the_chosen_junk_is_deleted()
        {
            FakeTools tools = new FakeTools { OneFails = true };
            using (TestWindow window = await OpenJunk(tools))
            {
                Check.Contains("3 öğe seçili", window.Text("JunkText"));
                window.Click("JunkButton");
                await window.Until(() => tools.Junk.Count == 4 && !window.Window.Busy, "temizlik bitmedi");
                Check.Sequence(tools.Calls, "çöp Microsoft Edge önbelleği", "çöp Geçici dosyalar");
                Check.That(!window.Asked[0].Contains("çerez"), "seçilmeyenler onayda yazmaz");
                Check.Contains("temizlendi", window.Text("TaskTitle"));
                Check.Contains("yeniden başlatın", window.Text("TaskText"));
            }
        }

        [Test]
        public static async Task Select_all_leaves_out_running_browsers()
        {
            using (TestWindow window = await OpenJunk(new FakeTools()))
            {
                CheckBox all = window.Find<CheckBox>("JunkAllCheck");
                all.IsChecked = true;
                TestWindow.Press(all);
                Check.Equal(5, window.Tools.Junk.Count(j => j.Selected));
                Check.That(!window.Tools.Junk[0].Selected, "açık tarayıcı seçilmez");
            }
        }

        [Test]
        public static async Task Old_drivers_are_removed_after_devices_and_failures_are_listed()
        {
            FakeTools tools = new FakeTools { OneFails = true };
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                window.Select("NavCleaner");
                window.Select("TabDevices");
                await window.Until(() => window.Enabled("CleanButton"), "liste okunmadı");
                Check.Equal(2, window.Count("DeviceList"));
                window.Click("CleanButton");
                await window.Until(() => window.Text("TaskTitle").Contains("silinemedi"), "sonuç yazılmadı");
                Check.Equal("2 öğe temizlendi, 1 silinemedi", window.Text("TaskTitle"));
                Check.Sequence(tools.Calls, "sil USB1", "sil oem21.inf");
                Check.Equal(1, window.Engine.RestorePoints);
            }
        }

        [Test]
        public static async Task Large_files_go_to_the_recycle_bin()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavCleaner");
                window.Select("TabLarge");
                await window.Until(() => window.Count("LargeList") == 2, "dosyalar okunmadı");
                TestWindow.Press(window.Row("LargeList", 1, "RecycleButton"));
                await window.Until(() => window.Count("LargeList") == 1, "liste yenilenmedi");
                Check.Sequence(window.Tools.Calls, "kutu tatil.mp4");
            }
        }

        private static async Task<TestWindow> OpenDuplicates(FakeTools tools)
        {
            TestWindow window = await TestWindow.Ready(null, tools);
            window.Select("NavCleaner");
            window.Select("TabDuplicates");
            Check.Equal("Ara", window.Label("DuplicateStart"), "arama kendiliğinden başlamaz");
            window.Click("DuplicateStart");
            await window.Until(() => window.Shows("DuplicateSelect"), "kopyalar bulunmadı");
            return window;
        }

        [Test]
        public static async Task Duplicates_start_unselected_and_keep_the_oldest()
        {
            using (TestFolder folder = new TestFolder())
            {
                folder.Write("özgün.txt", "aynı", 30);
                folder.Write("kopya 1.txt", "aynı", 10);
                folder.Write("kopya 2.txt", "aynı", 5);
                using (TestWindow window = await OpenDuplicates(new FakeTools { DuplicateRoot = folder.Path }))
                {
                    Check.That(!window.Enabled("DuplicateButton"), "seçim yapılmadan taşınmaz");
                    window.Click("DuplicateSelect");
                    Check.Contains("2 kopya seçili", window.Text("DuplicateText"));
                    window.Click("DuplicateButton");
                    await window.Until(() => window.Tools.Calls.Count == 2 && !window.Window.Busy, "kopyalar taşınmadı");
                    Check.Sequence(window.Tools.Calls, "kutu kopya 1.txt", "kutu kopya 2.txt");
                }
            }
        }

        [Test]
        public static async Task The_last_copy_cannot_be_selected()
        {
            using (TestWindow window = await OpenDuplicates(new FakeTools()))
            {
                DuplicateGroup group = (DuplicateGroup)window.Find<ItemsControl>("DuplicateList").Items[1];
                foreach (DuplicateFile file in group.Files) file.Selected = true;
                await window.Until(() => group.Files.Count(f => f.Selected) == 1, "bir kopya bırakılmadı");
                Check.Contains("En az bir kopya", window.Text("TaskTitle"));
            }
        }
    }
}
