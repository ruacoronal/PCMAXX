using System;
using System.IO;
using System.Linq;

namespace PCMAXX.Tests
{
    public static class SettingsTests
    {
        [Test]
        public static void Settings_survive_a_round_trip()
        {
            using (TestFolder folder = new TestFolder())
            {
                string file = folder.At("ayarlar.xml");
                Settings settings = Settings.Load(file);
                settings.Theme = ThemeChoice.Dark;
                settings.Accent = "teal";
                settings.Language = LanguageChoice.English;
                settings.TempDays = 7;
                settings.Schedule = ScanSchedule.Weekly;
                settings.LastScan = new DateTime(2026, 12, 1, 10, 30, 0);
                settings.Skipped.Add(new SkippedUpdate { Key = "A|1", Name = "Sürücü & <ad>", Version = "1" });
                settings.Log("broom", "Temizlendi", "2 GB", false);
                Check.That(settings.Save(), "kaydedilemedi");

                Settings read = Settings.Load(file);
                Check.Equal(ThemeChoice.Dark, read.Theme);
                Check.Equal("teal", read.Accent);
                Check.Equal(LanguageChoice.English, read.Language);
                Check.Equal(7, read.TempDays);
                Check.Equal(ScanSchedule.Weekly, read.Schedule);
                Check.Equal(settings.LastScan, read.LastScan);
                Check.Equal("Sürücü & <ad>", read.Skipped.Single().Name);
                Check.Equal("Temizlendi", read.History.Single().Title);
            }
        }

        [Test]
        public static void History_is_kept_in_english()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Settings.Load(folder.At("ayarlar.xml"));
                settings.Log("broom", "Cleaned", "2 GB", false);
                settings.Save();
                Lang.Use(LanguageChoice.English);
                try { Check.Equal(1, Settings.Load(folder.At("ayarlar.xml")).History.Count); }
                finally { Lang.Use(LanguageChoice.Turkish); }
            }
        }

        [Test]
        public static void A_change_keeps_what_was_saved_meanwhile()
        {
            using (TestFolder folder = new TestFolder())
            {
                string file = folder.At("ayarlar.xml");
                Settings scan = Settings.Load(file);
                FakeEngine engine = new FakeEngine
                {
                    OnSearch = delegate    // Arka plan taraması internete sorarken kullanıcı ayar değiştirir
                    {
                        Settings window = Settings.Load(file);
                        window.Accent = "teal";
                        window.Log("broom", "Temizlendi", "", false);
                        Check.That(window.Save(), "kaydedilemedi");
                    }
                };
                scan.Notices.IntersectWith(new[] { "Surucu" });
                Check.That(scan.Save(), "kaydedilemedi");
                using (FakePlatform fake = new FakePlatform())
                    Check.Equal("3 yeni sürücü var", new Watch(engine, new FakeTools(), fake.Platform, file).Run().Title);
                Settings read = Settings.Load(file);
                Check.That(read.Accent == "teal" && read.History.Count == 2 && read.LastScan > DateTime.Now.AddMinutes(-1), "ikisi de kalır");
                Check.Equal(1, Directory.GetFiles(folder.Path).Length, "kilit dosyası kalmaz");
            }
        }

        [Test]
        public static void A_locked_file_is_never_overwritten()
        {
            using (TestFolder folder = new TestFolder())
            {
                string file = folder.Write("ayarlar.xml", "<Ayarlar><Renk>teal</Renk></Ayarlar>");
                Settings settings;
                using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None)) settings = Settings.Load(file);
                Check.Equal("blue", settings.Accent);
                Check.That(!settings.Save(), "okunamayan dosyanın üstüne yazılmaz");
                Check.Equal("teal", Settings.Load(file).Accent);
            }
        }

        [Test]
        public static void Interrupted_work_is_reported_once()
        {
            using (TestFolder folder = new TestFolder())
            {
                string file = folder.At(@"PCMAXX\ayarlar.xml");
                Settings settings = Settings.Load(file);
                settings.BeginWork("Yedek");
                settings.EndWork();
                Check.Equal(null, Settings.Load(file).TakeInterrupted());
                settings.BeginWork("Yedek yükleniyor");
                Check.Equal("Yedek yükleniyor", Settings.Load(file).TakeInterrupted());
                Check.Equal(null, Settings.Load(file).TakeInterrupted());
            }
        }

        [Test]
        public static void Only_the_programs_own_files_are_deleted()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Settings.Load(folder.At(@"PCMAXX\ayarlar.xml"));
                settings.Save();
                string other = folder.Write(@"PCMAXX\notlarım.txt");
                settings.Delete();
                Check.Sequence(Directory.GetFiles(folder.At("PCMAXX")), other);
                Check.That(!settings.Save() && Directory.GetFiles(folder.At("PCMAXX")).Length == 1, "silinen ayarlar geri gelmez");
                File.Delete(other);
                settings.Delete();
                Check.That(!Directory.Exists(folder.At("PCMAXX")), "boş kalan klasör silinir");
            }
        }

        [Test]
        public static void A_rolled_back_version_is_skipped_for_that_device_only()
        {
            Settings settings = new Settings(null);
            settings.SkipVersion("PCI\\gpu", "Ekran kartı", "2.0");
            settings.SkipVersion("pci\\GPU", "Ekran kartı", "2.0");
            Check.Equal(1, settings.Skipped.Count);
            Check.That(settings.IsSkipped(new UpdateItem { DeviceId = "PCI\\GPU", NewVersion = "2.0" }), "aynı sürüm önerilmez");
            Check.That(!settings.IsSkipped(new UpdateItem { DeviceId = "PCI\\GPU", NewVersion = "2.1" }), "daha yenisi önerilir");
            Check.That(!settings.IsSkipped(new UpdateItem { DeviceId = "PCI\\B", NewVersion = "2.0" }) && !settings.IsSkipped(new UpdateItem { NewVersion = "2.0" }), "başka cihaz etkilenmez");
        }

        [Test]
        public static void A_broken_file_falls_back_to_defaults()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Settings.Load(folder.Write("ayarlar.xml", "<bozuk"));
                Check.That(settings.ScanAtStart && settings.RestorePoint && settings.Accent == "blue", "varsayılanlar");
                Check.Equal("<bozuk", File.ReadAllText(folder.At("ayarlar.xml.bozuk")), "bozuk dosyanın kopyası kalır");
                settings = Settings.Load(folder.Write("ayarlar.xml", "<Ayarlar><Tema>Mor</Tema><Renk>yok</Renk></Ayarlar>"));
                Check.That(settings.Theme == ThemeChoice.Light && settings.Accent == "blue", "bilinmeyen değerler atılır");
            }
        }
    }
}
