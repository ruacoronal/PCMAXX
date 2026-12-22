using System.Linq;
using System.Threading.Tasks;

namespace PCMAXX.Tests
{
    public static class ScanTests
    {
        [Test]
        public static async Task Quick_scan_only_looks_at_drivers()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                Check.Equal("5 güncelleme var", window.Text("Headline"));
                Check.Equal("Güncelle", window.Text("DialLabel"));
                Check.Equal("3 sürücü", window.Text("DialNote"));
                Check.Equal("1 sorunlu cihaz", window.Text("HomeProblems"));
                Check.Equal("Detaylı taramada bakılır", window.Text("HomeJunk"));
                Check.Equal(0, window.Tools.JunkDays, "gereksiz dosyalara bakılmaz");
            }
        }

        [Test]
        public static async Task Full_scan_covers_every_topic()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Click("FullButton");
                await window.Idle();
                Check.Equal("4 konuda öneri var", window.Text("Headline"));
                Check.Contains("temizlenebilir", window.Text("HomeJunk"));
                Check.Contains("temizlenebilir", window.Text("HomeClean"));
                Check.Contains("2 dosya", window.Text("HomeLarge"));
                Check.Equal("Açılışta 3 program", window.Text("HomePerformance"));
                Check.Contains("Son tarama bugün", window.Text("LastScanText"));
            }
        }

        [Test]
        public static async Task Cards_open_their_pages()
        {
            using (TestWindow window = await TestWindow.Ready())
                foreach (string[] card in new[] { new[] { "CardUpdates", "UpdatesPage" }, new[] { "CardProblems", "ProblemsPage" }, new[] { "CardJunk", "JunkTab" },
                    new[] { "CardClean", "DeviceTab" }, new[] { "CardLarge", "LargeTab" }, new[] { "CardPerformance", "PerformancePage" } })
                {
                    window.Select("NavHome");
                    window.Click(card[0]);
                    Check.That(window.Shows(card[1]) && !window.Shows("HomePage"), card[0] + " " + card[1] + " sayfasını açmadı");
                }
        }

        // Kadran, her iş bitince sıradaki konuya geçer.
        [Test]
        public static async Task The_dial_leads_through_the_remaining_work()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Click("FullButton");
                await window.Idle();
                foreach (UpdateItem update in window.Updates) update.Selected = true;
                window.Click("PrimaryButton");
                await window.Idle();

                window.Select("NavHome");
                Check.Equal("Sorun giderici", window.Text("DialNote"));
                window.Click("PrimaryButton");
                TestWindow.Press(window.Row("ProblemList", 0, "RowButton"));
                await window.Idle();
                await window.Until(() => window.Shows("ProblemsEmpty"), "sorun listesi yenilenmedi");

                window.Select("NavHome");
                Check.Equal("Gereksiz dosyalar", window.Text("DialNote"));
                window.Click("PrimaryButton");
                window.Click("JunkButton");
                await window.Until(() => window.Text("DialNote") == "Eski sürücüler", "temizlikten sonra ilerlemedi");

                window.Tools.NothingToClean = true;
                window.Click("PrimaryButton");
                window.Click("CleanRefresh");
                await window.Until(() => window.Text("Headline") == "Bilgisayarınız iyi durumda", "iş bitince iyi durum gösterilmedi");
                Check.Equal("Tara", window.Text("DialLabel"));
            }
        }

        [Test]
        public static async Task A_failing_disk_comes_first()
        {
            FakeTools tools = new FakeTools();
            tools.ReadPerformance().DiskWarning = true;
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                window.Click("FullButton");
                await window.Idle();
                Check.Equal("Performans", window.Text("DialNote"));
                Check.Contains("yedekleyin", window.Text("Detail"));
            }
        }

        [Test]
        public static async Task A_stopped_scan_leaves_no_results()
        {
            using (TestWindow window = new TestWindow(new FakeEngine { Empty = true, Pace = 20 }))
            {
                await Task.Delay(100);
                Check.Equal("Durdur", window.Text("DialLabel"));
                window.Click("PrimaryButton");
                await window.Idle();
                Check.Equal("Tarama durduruldu", window.Text("Headline"));
                await Task.Delay(700);    // Geç gelen yanıt yok sayılır
                Check.Equal("Tarama durduruldu", window.Text("Headline"));
                window.Click("PrimaryButton");
                await window.Idle();
                Check.Equal("Sürücüleriniz güncel", window.Text("Headline"));
            }
        }

        [Test]
        public static async Task Failures_are_explained()
        {
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { SearchFails = true }))
            {
                Check.Equal("Güncellemeler denetlenemedi", window.Text("Headline"));
                Check.Contains("internet", window.Text("Detail"));
                window.Engine.SearchFails = false;
                window.Engine.ReadFails = window.Engine.Empty = true;
                window.Click("PrimaryButton");
                await window.Idle();
                Check.Equal("Kurulu sürücüler okunamadı", window.Text("Headline"));
            }
        }

        [Test]
        public static async Task Scanning_at_start_can_be_turned_off()
        {
            using (TestWindow window = await TestWindow.Ready(null, null, new Settings(null) { ScanAtStart = false, Animations = false }))
            {
                Check.Equal("Taramaya hazır", window.Text("Headline"));
                Check.That(window.Updates == null, "liste boş kalır");
            }
        }

        [Test]
        public static async Task Changes_need_administrator_rights()
        {
            using (TestWindow window = await TestWindow.Ready(null, null, null, false))
            {
                Check.That(window.Shows("ElevatePanel"), "yönetici olarak açma önerilir");
                foreach (string name in new[] { "PrimaryButton", "UpdateButton", "CleanButton", "FixList", "DiskButton", "RestoreButton" })
                    Check.That(!window.Enabled(name), name + " kapalı olmalı");
                Check.That(!window.Updates.Any(u => u.CanInstall), "satır düğmeleri kapalı olmalı");
                Check.That(window.Enabled("BackupButton") && window.Enabled("DuplicateStart"), "yalnızca okuyanlar açık kalır");
            }
        }
    }
}
