using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace PCMAXX.Tests
{
    // Haftalık bakım, bir test klasörüne kurulmuş örnek bilgisayarda
    public static class MaintenanceTests
    {
        private static string Junk(FakePlatform fake) { return fake.Disk.Write(@"Kullanıcı\Temp\eski.tmp", "12345", 30); }

        private static string Save(FakePlatform fake, bool on, params string[] sections)
        {
            string path = fake.Disk.At(@"ayar\ayarlar.xml");
            Settings settings = Settings.Load(path);
            settings.Maintenance = on;
            settings.MaintenanceJunk.Clear();
            settings.MaintenanceJunk.UnionWith(sections);
            settings.Save();
            return path;
        }

        private static bool Run(FakePlatform fake, string path, Func<bool> open = null)
        {
            return new Maintenance(new SystemTools(fake.Platform), fake.Platform, path).Run(open ?? (() => false));
        }

        [Test]
        public static void Maintenance_is_off_and_empty_by_default()
        {
            Settings settings = new Settings(null);
            Check.That(!settings.Maintenance && settings.MaintenanceJunk.Count == 0, "varsayılan kapalı");
        }

        [Test]
        public static void Only_the_chosen_sections_are_cleaned()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string temp = Junk(fake), fresh = fake.Disk.Write(@"Kullanıcı\Temp\yeni.tmp"), report = fake.Disk.Write(@"ProgramData\Microsoft\Windows\WER\ReportQueue\a.wer", "12345", 30);
                string path = Save(fake, true, "Gecici");
                Check.That(Run(fake, path), "çalıştı");
                Check.That(!File.Exists(temp) && File.Exists(fresh) && File.Exists(report), "yalnızca seçilen bölümün eski dosyaları");
                HistoryEntry entry = Settings.Load(path).History.Single();
                Check.That(entry.Title == "Haftalık bakım" && !entry.Failed, "geçmişe yazılır");
                fake.Commands.Done();
                Check.Equal(0, fake.Services.Calls.Count);
            }
        }

        [Test]
        public static void Harmful_sections_can_never_be_chosen()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                const string browser = @"Kullanıcı\Local\Vivaldi\User Data\Default\";
                foreach (string file in new[]
                {
                    browser + @"Cache\a", browser + "History", browser + @"Network\Cookies", @"Kullanıcı\Temp\a.tmp", @"Kullanıcı\Local\CrashDumps\a.dmp", @"Kullanıcı\Local\Microsoft\Windows\INetCache\IE\a.htm",
                    @"Windows\Minidump\a.dmp", @"Windows\SoftwareDistribution\Download\a.cab", @"Kullanıcı\Roaming\Microsoft\Windows\Recent\a.lnk"
                }) fake.Disk.Write(file, "12345", 40);
                SystemTools tools = new SystemTools(fake.Platform);
                string[] found = tools.FindJunk(3).Select(i => i.Name).ToArray(), harmful = { "Vivaldi çerezleri", "Vivaldi geçmişi", "Mavi ekran kayıtları", "Son kullanılan dosyalar listesi", "Güncelleme indirme artıkları" };
                Check.Sequence(harmful.Except(found));    // Elle temizlikte hepsi listelenir
                string[] every = tools.FindJunk(3).Select(i => i.Id).Concat(new[] { "", "Cerez", "GeriDonusum" }).Concat(Settings.SafeJunk).ToArray();
                List<JunkItem> all = tools.FindSafeJunk(3, every);
                Check.Sequence(all.Select(i => i.Name).OrderBy(n => n, StringComparer.Ordinal), "Geçici dosyalar", "Hata raporları", "Vivaldi önbelleği", "Windows internet önbelleği");
                Check.Equal(0, tools.FindSafeJunk(3, harmful.Concat(new[] { "" }).ToArray()).Count, "adıyla da seçilemez");
                string path = Save(fake, true, "Gecici");
                File.WriteAllText(path, File.ReadAllText(path).Replace("<BakimTemizligi>Gecici", "<BakimTemizligi>Gecici Cerez GeriDonusum"));
                Check.Sequence(Settings.Load(path).MaintenanceJunk, "Gecici");
            }
        }

        [Test]
        public static void Maintenance_waits_and_then_gives_up()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string temp = Junk(fake), path = Save(fake, true, "Gecici");
                DateTime start = fake.Clock.Now;
                fake.Machine.OnBattery = true;
                Check.That(!Run(fake, path) && File.Exists(temp), "pilde çalışmaz");
                Check.Equal(TimeSpan.FromHours(1), fake.Clock.Now - start);
                fake.Machine.OnBattery = false;
                fake.Machine.FullScreen = true;
                Check.That(!Run(fake, path) && File.Exists(temp), "tam ekranda çalışmaz");
                fake.Machine.FullScreen = false;
                Check.That(!Run(fake, path, () => true) && File.Exists(temp), "program açıkken çalışmaz");
                fake.Machine.FullScreen = true;
                fake.Clock.OnSleep = () => fake.Machine.FullScreen = false;
                Check.That(Run(fake, path) && !File.Exists(temp), "oyun kapanınca çalışır");
            }
        }

        [Test]
        public static void A_setting_turned_off_while_waiting_wins()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string temp = Junk(fake), path = Save(fake, true, "Gecici");
                fake.Machine.FullScreen = true;
                fake.Clock.OnSleep = () => { fake.Machine.FullScreen = false; Save(fake, false, "Gecici"); };
                Check.That(!Run(fake, path) && File.Exists(temp), "kapatılan bakım çalışmaz");
            }
        }

        // Temizlik sürerken fiş çekilirse ya da oyun açılırsa sıradaki bölüme geçilmez.
        [Test]
        public static void Cleaning_stops_between_sections()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string temp = Junk(fake), report = fake.Disk.Write(@"ProgramData\Microsoft\Windows\WER\ReportQueue\a.wer", "12345", 30), path = Save(fake, true, "Gecici", "HataRaporu");
                int asked = 0;
                Run(fake, path, () => ++asked > 2);    // Başta ve ilk bölümden önce kapalı, sonra açık
                Check.Equal(1, new[] { temp, report }.Count(File.Exists), "yalnızca ilk bölüm temizlendi");
                Check.Equal(1, Settings.Load(path).History.Count, "yapılan kısım yazılır");
            }
        }

        private sealed class BrokenTools : SystemTools
        {
            public BrokenTools(Platform platform) : base(platform) { }
            public override long CleanJunk(JunkItem item)
            {
                if (item.Id == "Gecici") throw new UserException("erişim yok");
                return base.CleanJunk(item);
            }
        }

        [Test]
        public static void One_failure_does_not_stop_the_rest()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Junk(fake);
                string report = fake.Disk.Write(@"ProgramData\Microsoft\Windows\WER\ReportQueue\a.wer", "12345", 30), path = Save(fake, true, "Gecici", "HataRaporu");
                Check.That(new Maintenance(new BrokenTools(fake.Platform), fake.Platform, path).Run(() => false), "biter");
                Check.That(!File.Exists(report), "sıradaki bölüm temizlendi");
                Check.Contains("Temizlenemeyen: Geçici dosyalar", Settings.Load(path).History.Single().Detail);
            }
        }

        [Test]
        public static void The_maintenance_task_never_runs_on_battery()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                SystemTools tools = new SystemTools(fake.Platform);
                tools.SetMaintenance(true, @"C:\PCMAXX.exe");
                Check.Sequence(fake.Tasks.Registered.Keys, SystemTools.MaintenanceName);
                XElement task = XElement.Parse(fake.Tasks.Registered[SystemTools.MaintenanceName]);
                Func<string, string> value = name => task.Descendants().Single(e => e.Name.LocalName == name).Value;
                Check.Equal(Program.MaintenanceArgument, value("Arguments"));
                Check.Equal("true", value("DisallowStartIfOnBatteries"));
                Check.Equal("true", value("StopIfGoingOnBatteries"));
                Check.Equal("LeastPrivilege", value("RunLevel"));
                Check.Equal("7", value("DaysInterval"));
                tools.SetMaintenance(false, "");
                Check.Equal(0, fake.Tasks.Registered.Count);
                fake.Tasks.Fails = true;
                Check.Throws<UserException>(() => tools.SetMaintenance(true, "a"));
            }
        }
    }
}
