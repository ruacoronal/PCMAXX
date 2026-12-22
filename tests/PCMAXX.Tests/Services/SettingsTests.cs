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
        public static void A_broken_file_falls_back_to_defaults()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Settings.Load(folder.Write("ayarlar.xml", "<bozuk"));
                Check.That(settings.ScanAtStart && settings.RestorePoint && settings.Accent == "blue", "varsayılanlar");
                settings = Settings.Load(folder.Write("ayarlar.xml", "<Ayarlar><Tema>Mor</Tema><Renk>yok</Renk></Ayarlar>"));
                Check.That(settings.Theme == ThemeChoice.Light && settings.Accent == "blue", "bilinmeyen değerler atılır");
            }
        }
    }
}
