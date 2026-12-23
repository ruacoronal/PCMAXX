using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCMAXX.Tests
{
    // Sürücü zaman çizelgesi
    public static class DriverLogTests
    {
        private static readonly DateTime start = new DateTime(2026, 12, 1, 10, 0, 0);

        private static Inventory Of(params string[] drivers)    // "kimlik sürüm"
        {
            Inventory inventory = new Inventory();
            foreach (string driver in drivers) inventory.Drivers.Add(new DriverItem { DeviceId = driver.Split(' ')[0], Name = driver.Split(' ')[0] + " aygıtı", Version = driver.Split(' ')[1], Provider = "Üretici" });
            return inventory;
        }

        private static void Scan(FakePlatform fake, int day, params string[] drivers)
        {
            fake.Clock.Now = start.AddDays(day);
            new Engine(fake.Platform).RecordDrivers(Of(drivers));
        }

        private static string[] Changes(FakePlatform fake)
        {
            return new Engine(fake.Platform).ReadTimeline().Changes.Select(c => c.DeviceId + " " + c.Old + ">" + c.New + (c.Latest ? " son" : "")).ToArray();
        }

        [Test]
        public static void Two_scans_are_compared()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Check.That(new Engine(fake.Platform).ReadTimeline().Last == null, "başta boştur");
                Scan(fake, 0, "A 1.0", "B 2.0");
                Check.Equal(0, Changes(fake).Length, "ilk taramada her cihaz yeni sayılmaz");
                Scan(fake, 1, "A 1.1", "C 5.0");    // B çıkarıldı
                Check.Sequence(Changes(fake), "A 1.0>1.1 son", "C >5.0 son");
                Scan(fake, 2, "A 1.0", "B 2.0", "C 5.0");
                Check.Sequence(Changes(fake), "A 1.1>1.0 son", "A 1.0>1.1", "C >5.0");
                DriverTimeline timeline = new Engine(fake.Platform).ReadTimeline();
                Check.That(timeline.Changes[0].Older && timeline.Previous == start.AddDays(1) && timeline.Last == start.AddDays(2), "geri dönüş ve tarihler");
                Scan(fake, 3, "A 1.0", "B 2.0", "C 5.0");
                Check.That(Changes(fake).All(c => !c.EndsWith("son")), "değişiklik yoksa son tarama boştur");
            }
        }

        [Test]
        public static void Windows_dates_are_preferred()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                const string log = "Microsoft-Windows-Kernel-PnP/Configuration";
                fake.Records.Log(log, "", 400, start.AddDays(-30), "DeviceInstanceId", "A", "DriverVersion", "0.8");
                fake.Records.Log(log, "", 400, start.AddDays(-9), "DeviceInstanceId", "a", "DriverVersion", "1.0");
                fake.Records.Log(log, "", 400, start.AddDays(-8), "DeviceInstanceId", "A", "DriverVersion", "1.0");
                fake.Records.Log(log, "", 400, start.AddDays(-8.5), "DeviceInstanceId", "A", "DriverVersion", "");    // Sanal bağdaştırıcılar arada sürümsüz yazılır
                Scan(fake, 0, "A 1.0");
                Check.Sequence(Changes(fake), "A 0.8>1.0");
            }
        }

        [Test]
        public static void The_exact_day_comes_from_windows()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Scan(fake, 0, "A 1.0", "B 1.0");
                fake.Records.Log("Microsoft-Windows-Kernel-PnP/Configuration", "", 400, start.AddDays(2.5), "DeviceInstanceId", "A", "DriverVersion", "1.1");
                Scan(fake, 7, "A 1.1", "B 1.1");
                List<DriverChange> changes = new Engine(fake.Platform).ReadTimeline().Changes;
                Check.That(changes.Single(c => c.DeviceId == "A").Exact && changes.Single(c => c.DeviceId == "A").Date == start.AddDays(2.5), "Windows'un yazdığı an");
                Check.That(!changes.Single(c => c.DeviceId == "B").Exact && changes.Single(c => c.DeviceId == "B").Date == start.AddDays(7), "yoksa taramanın anı");
                fake.Records.LogsFail = true;
                Scan(fake, 8, "A 1.2", "B 1.1");
                Check.That(Changes(fake).Contains("A 1.1>1.2 son"), "günlük okunamasa da kaydedilir");
            }
        }

        [Test]
        public static void Windows_own_drivers_do_not_hide_real_changes()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Action<int, string, string> scan = (day, provider, versions) =>
                {
                    fake.Clock.Now = start.AddDays(day);
                    Inventory inventory = Of(versions.Split('|'));
                    foreach (DriverItem driver in inventory.Drivers) driver.Provider = provider;
                    new Engine(fake.Platform).RecordDrivers(inventory);
                };
                scan(0, "NVIDIA", "GPU 32.0.1.1");
                scan(1, "Microsoft", "GPU 10.0.26100.1|USB 10.0.26100.1");
                Check.Sequence(Changes(fake), "GPU 32.0.1.1>10.0.26100.1 son");
                DriverChange change = new Engine(fake.Platform).ReadTimeline().Changes[0];
                Check.That(!change.Older && change.Detail.Contains("NVIDIA sürücüsünün yerine geldi"), "başka üreticinin sürümü eski sayılmaz");
                scan(2, "Microsoft", "GPU 10.0.26200.1|USB 10.0.26200.1");
                Check.Sequence(Changes(fake), "GPU 32.0.1.1>10.0.26100.1");
            }
        }

        [Test]
        public static void The_windows_log_is_read_only_when_needed()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Scan(fake, 0, "A 1.0");
                fake.Records.Reads = 0;
                Scan(fake, 1, "A 1.0");
                Check.Equal(0, fake.Records.Reads, "değişiklik yoksa");
                Inventory unknown = Of("B 1.0");
                unknown.Drivers[0].Version = null;
                new Engine(fake.Platform).RecordDrivers(unknown);
                new Engine(fake.Platform).RecordDrivers(unknown);
                Check.That(!Changes(fake).Any(c => c.StartsWith("B")), "sürümü olmayan sürücü her taramada değişmiş sayılmaz");
            }
        }

        [Test]
        public static void An_unreadable_list_does_not_change_the_history()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Scan(fake, 0, "A 1.0");
                Scan(fake, 1);
                Check.Equal((DateTime?)start, new Engine(fake.Platform).ReadTimeline().Last);
            }
        }

        // Yazarken elektrik kesilirse yarım kalan yalnızca ".yeni" dosyasıdır.
        [Test]
        public static void A_sudden_shutdown_keeps_the_history()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string file = fake.Disk.At(DriverLog.FileName);
                Scan(fake, 0, "A 1.0");
                Scan(fake, 1, "A 1.1");
                File.WriteAllText(file + ".yeni", "<Suruculer><Suru");
                Check.Sequence(Changes(fake), "A 1.0>1.1 son");
                Scan(fake, 2, "A 1.2");
                Check.Sequence(Changes(fake), "A 1.1>1.2 son", "A 1.0>1.1");
                Check.That(!File.Exists(file + ".yeni"), "yarım dosya kalmaz");
            }
        }

        [Test]
        public static void Damaged_and_locked_files_are_not_overwritten_blindly()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string file = fake.Disk.At(DriverLog.FileName);
                Scan(fake, 0, "A 1.0");
                string good = File.ReadAllText(file);
                using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None)) Scan(fake, 1, "A 1.1");
                Check.Equal(good, File.ReadAllText(file), "okunamayan dosyaya yazılmaz");
                File.WriteAllText(file, "<Suruculer><bozuk");
                Scan(fake, 2, "A 1.1");
                Check.Equal("<Suruculer><bozuk", File.ReadAllText(file + ".bozuk"), "kopyası kalır");
                Check.That(new Engine(fake.Platform).ReadTimeline().Last == start.AddDays(2), "yeniden başlar");
            }
        }

        [Test]
        public static void The_history_does_not_grow_forever()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Scan(fake, 0, Enumerable.Range(0, 300).Select(i => "D" + i + " 1.0").ToArray());
                Scan(fake, 1, Enumerable.Range(0, 300).Select(i => "D" + i + " 1.1").ToArray());
                Scan(fake, 2, Enumerable.Range(0, 300).Select(i => "D" + i + " 1.2").ToArray());
                string[] changes = Changes(fake);
                Check.That(changes.Length == 500 && changes.Count(c => c.EndsWith("son")) == 300, "en yeniler kalır");
            }
        }

        [Test]
        public static void Deleting_the_settings_deletes_the_history()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Settings.Load(folder.At(@"PCMAXX\ayarlar.xml"));
                settings.Save();
                foreach (string name in new[] { DriverLog.FileName, DriverLog.FileName + ".bozuk", DriverLog.FileName + ".yeni", SpeedTest.FileName }) folder.Write(@"PCMAXX\" + name);
                settings.Delete();
                Check.That(!Directory.Exists(folder.At("PCMAXX")), "geride dosya kalmaz");
            }
        }
    }
}
