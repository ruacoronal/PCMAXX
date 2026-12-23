using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace PCMAXX.Tests
{
    // Zamanlanmış tarama ve hazırladığı bildirim
    public static class WatchTests
    {
        private sealed class Place : IDisposable
        {
            public readonly FakePlatform Fake = new FakePlatform();
            public readonly FakeEngine Engine = new FakeEngine { Empty = true };
            public readonly FakeTools Tools = new FakeTools { NoCrashes = true };
            public string File { get { return Fake.Disk.At(@"ayar\ayarlar.xml"); } }

            public Place(Action<Settings> change = null)
            {
                Fake.Machine.WingetPath = "winget.exe";
                Fake.Clock.Now = new DateTime(2026, 12, 23, 9, 0, 0);
                Tools.ReadPerformance().DiskFree = 400000000000;
                Change(change ?? delegate { });
            }

            public void Change(Action<Settings> change) { Check.That(Settings.Change(File, change), "ayar kaydedilemedi"); }
            public Settings Settings { get { return PCMAXX.Settings.Load(File); } }
            public Notice Run(string maintained = null) { return new Watch(Engine, Tools, Fake.Platform, File).Run(maintained); }
            public Notice At(int hour) { Fake.Clock.Now = Fake.Clock.Now.Date.AddHours(hour); return Run(); }
            public void Dispose() { Fake.Commands.Done(); Fake.Dispose(); }
        }

        [Test]
        public static void Every_chosen_time_sends_a_notice()
        {
            using (Place place = new Place())
            {
                Notice morning = place.Run();
                Check.Equal("Her şey yolunda", morning.Title);
                Check.Equal("Sabah taraması  ·  09:00", morning.Header);
                Check.Contains("Cihazlar, Disk, Çökmeler, Sürücüler, Programlar", morning.Text);
                place.Engine.Empty = false;
                Notice noon = place.At(13);
                Check.Equal("Öğlen taraması  ·  13:00", noon.Header);
                Check.Sequence(noon.Findings.Select(f => f.Title + " " + f.Page), "1 cihazda sorun var Problems", "3 yeni sürücü var Updates");
                Check.Equal("2 konu ilginizi bekliyor", noon.Title);
                Check.That(place.At(19) != null, "aynı konular akşam da bildirilir");
                Check.Equal(1, place.Settings.History.Count, "geçmişe yalnızca yenilik yazılır");
            }
        }

        [Test]
        public static void Only_news_can_be_asked_for()
        {
            using (Place place = new Place(s => s.NoticeWhen = NoticeMode.News))
            {
                Check.That(place.Run() == null, "yenilik yok");
                place.Tools.AppUpdates.AddRange(FakeTools.SampleUpdates());
                Check.Equal("4 programın yeni sürümü var", place.At(13).Title);
                Check.That(place.At(19) == null, "aynı şey yinelenmez");
                place.Tools.AppUpdatesFail = "internet yok";
                Check.That(place.At(20) == null, "bakılamadı");
                place.Tools.AppUpdatesFail = null;
                Check.That(place.At(21) == null, "internet gelince eskisi yeni sayılmaz");
                place.Tools.AppUpdates[0].NewVersion = "9.9";
                Check.That(place.At(22) != null, "daha yeni sürüm yeniliktir");
            }
        }

        [Test]
        public static void Scans_go_on_when_notices_are_off()
        {
            using (Place place = new Place(s => s.NoticeWhen = NoticeMode.Never))
            {
                place.Tools.AppUpdates.AddRange(FakeTools.SampleUpdates());
                Check.That(place.Run() == null, "bildirim gösterilmez");
                Check.Equal("4 programın yeni sürümü var", place.Settings.History.Single().Title);
                Check.That(place.At(13) == null && place.Settings.History.Count == 1 && place.Settings.LastWatch.Value.Hour == 13, "aynı şey yeniden yazılmaz");
            }
        }

        [Test]
        public static void Incomplete_and_separate_programs_are_told_honestly()
        {
            using (Place place = new Place())
            {
                place.Tools.AppUpdates.AddRange(FakeTools.SampleUpdates());
                foreach (AppUpdate update in place.Tools.AppUpdates.Skip(1)) update.Explicit = true;
                place.Tools.AppUpdates.Incomplete = true;
                Notice notice = place.Run();
                Check.Equal("1 programın yeni sürümü var", notice.Title);
                Check.Contains("Bakılamayan: Programların bir kısmı.", notice.Text);
            }
        }

        [Test]
        public static void Muted_news_are_told_the_next_day()
        {
            using (Place place = new Place(s => { s.NoticeWhen = NoticeMode.News; s.MutedUntil = new DateTime(2026, 12, 24); }))
            {
                place.Tools.NoCrashes = false;    // Örnek çökmeler bugünden dört gün öncedir
                place.Change(s => s.LastWatch = DateTime.Today.AddDays(-30));
                Check.That(place.Run() == null, "susturulmuş");
                Check.Equal(DateTime.Today.AddDays(-30), place.Settings.LastWatch.Value, "çökmeler kaybolmaz");
                place.Fake.Clock.Now = new DateTime(2026, 12, 24, 9, 0, 0);
                Notice notice = place.Run();
                Check.Equal("Crashes", notice.Findings.Single().Page);
                Check.Equal(place.Fake.Clock.Now, place.Settings.LastWatch.Value);
                Check.That(place.At(13) == null, "eski çökme yeniden bildirilmez");
            }
        }

        [Test]
        public static void Only_the_chosen_topics_are_checked()
        {
            using (Place place = new Place(s => { s.Notices.Clear(); s.Notices.Add("Disk"); }))
            {
                place.Engine.ReadFails = place.Engine.SearchFails = true;
                place.Tools.AppUpdatesFail = "bakılmamalıydı";
                Check.Equal("Denetlenenler: Disk.", place.Run().Text);
                Check.That(!place.Tools.Calls.Contains("program ara") && !place.Tools.Calls.Contains("sürüm") && place.Engine.Recorded == 0, "başka yere bakılmaz");
                place.Change(s => s.Notices.Clear());
                Check.That(place.Run() == null, "hiçbir şey seçili değilse bildirim de yoktur");
                place.Change(s => s.CheckVersion = true);
                place.Tools.NewVersion = "9.0.0";
                Check.Equal("PCMAXX 9.0.0 çıktı", place.Run().Title);
            }
        }

        [Test]
        public static void A_failing_disk_comes_first_and_stays()
        {
            using (Place place = new Place())
            {
                place.Engine.Empty = false;
                place.Tools.ReadPerformance().DiskWarning = true;
                place.Tools.ReadPerformance().DiskFree = 9000000000;
                Notice notice = place.Run("1,2 GB yer açıldı.");
                Check.That(notice.Urgent && notice.Findings[0].Urgent && notice.Title.StartsWith("Hemen"), "en önemlisi üstte");
                Check.Equal(5, notice.Findings.Count);
                Check.Contains("1,2 GB", notice.Findings.Single(f => f.Page == "History").Text);
            }
        }

        [Test]
        public static void Unchecked_topics_are_never_called_fine()
        {
            using (Place place = new Place())
            {
                place.Engine.SearchFails = true;
                Notice notice = place.Run();
                Check.Equal("Baktıklarımda sorun yok", notice.Title);
                Check.Contains("Bakılamayan: Sürücüler.", notice.Text);
                Check.That(place.Settings.LastScan == null, "yapılamayan tarama yapılmış görünmez");
                place.Engine.ReadFails = true;
                Check.Contains("Bakılamayan: Cihazlar, Sürücüler.", place.Run().Text);
                place.Fake.Machine.WingetPath = null;
                place.Change(s => s.Notices.IntersectWith(new[] { "Surucu", "Cihaz", "Program" }));
                Check.That(place.Run() == null, "hiçbir şeye bakılamadıysa bildirim gösterilmez");
            }
        }

        [Test]
        public static void Drivers_alone_do_not_mention_devices()
        {
            using (Place place = new Place(s => { s.Notices.IntersectWith(new[] { "Surucu" }); s.NoticeWhen = NoticeMode.News; }))
            {
                place.Engine.Empty = false;
                Check.Equal("3 yeni sürücü var", place.Run().Title);
                Check.Equal(1, place.Engine.Recorded);
                place.Engine.ReadFails = true;
                Check.That(place.At(13) == null, "okunamadı");
                place.Engine.ReadFails = false;
                Check.That(place.At(19) == null, "sonra okununca eski sürücüler yeni sayılmaz");
                place.Change(s => s.NoticeWhen = NoticeMode.Always);
                place.Engine.Empty = true;
                Check.Equal("Denetlenenler: Sürücüler.", place.Run().Text);
            }
        }

        [Test]
        public static void A_device_turned_off_by_the_user_is_not_a_problem()
        {
            using (Place place = new Place())
            {
                place.Engine.WifiDisabled = true;
                Check.Equal(0, place.Run().Findings.Count);
            }
        }

        // ------------------------------------------------------------ Ayarlar

        [Test]
        public static void An_old_schedule_is_not_widened_without_asking()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings old = Settings.Load(folder.Write("eski.xml", "<Ayarlar><OtomatikTarama>Daily</OtomatikTarama></Ayarlar>"));
                Check.Sequence(old.ScanTimes, ScanTime.Noon);
                Check.Sequence(old.Notices, "Surucu");
                Check.That(old.NoticeWhen == NoticeMode.News, "yalnızca yenilikler");
                Settings off = Settings.Load(folder.Write("kapali.xml", "<Ayarlar><OtomatikTarama>Off</OtomatikTarama></Ayarlar>"));
                Check.That(off.Notices.Count == Settings.NoticeTopics.Length && off.ScanTimes.Length == 2 && off.Schedule == ScanSchedule.Off, "kapalıysa yeni varsayılanlar");
                string file = folder.At("yeni.xml");
                Settings settings = Settings.Load(file);
                settings.Schedule = ScanSchedule.Daily;
                settings.ScanTimes = new[] { ScanTime.Evening };
                settings.Notices.Clear();
                settings.NoticeWhen = NoticeMode.News;
                settings.MutedUntil = new DateTime(2027, 1, 1);
                settings.Notified.Add("Surucu|<a> & b");
                Check.That(settings.Save(), "kaydedilemedi");
                Settings read = Settings.Load(file);
                Check.That(read.ScanTimes.Single() == ScanTime.Evening && read.Notices.Count == 0 && read.NoticeWhen == NoticeMode.News && read.MutedUntil == new DateTime(2027, 1, 1) && read.Notified.Single() == "Surucu|<a> & b", "hepsi geri okunur");
                File.WriteAllText(file, File.ReadAllText(file).Replace("<TaramaSaatleri>Evening", "<TaramaSaatleri>bozuk"));
                Check.That(Settings.Load(file).ScanTimes.Length > 0, "saatsiz kalmaz");
            }
        }

        [Test]
        public static void One_task_holds_every_chosen_time()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                SystemTools tools = new SystemTools(fake.Platform);
                Func<string> hours = () => string.Join(" ", XElement.Parse(fake.Tasks.Registered[SystemTools.TaskName]).Descendants().Where(e => e.Name.LocalName == "StartBoundary").Select(e => e.Value.Substring(11, 5)));
                tools.SetSchedule(ScanSchedule.Daily, "a.exe", ScanTime.Morning, ScanTime.Noon, ScanTime.Evening);
                Check.Equal("09:00 13:00 19:00", hours());
                tools.SetSchedule(ScanSchedule.Weekly, "a.exe", ScanTime.Morning, ScanTime.Noon);
                Check.Equal("09:00", hours(), "haftalık tarama bir kez");
                tools.SetSchedule(ScanSchedule.Daily, "a.exe");
                Check.Equal("13:00", hours());
            }
        }
    }
}
