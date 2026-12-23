using System;

namespace PCMAXX.Tests
{
    // Sürüm karşılaştırma ve pencere açmayan kurulum
    public static class VersionTests
    {
        [Test]
        public static void Versions_are_compared_as_numbers()
        {
            Check.That(SystemTools.CompareVersions("6.10.0", "6.9.9") > 0, "10, 9'dan yenidir");
            Check.Equal(0, SystemTools.CompareVersions("6.2", "6.2.0.0"));
            Check.That(SystemTools.CompareVersions("okunamadı", "1.0") < 0 && SystemTools.CompareVersions(null, "1.0") < 0, "okunamayan en eskidir");
        }

        [Test]
        public static void The_release_number_is_read()
        {
            Check.Equal("6.3.0", SelfUpdate.Parse("{\"url\":\"x\",\"tag_name\": \"v6.3.0\",\"name\":\"PCMAXX\"}").Version);
            foreach (string bad in new[] { "{\"message\":\"API rate limit exceeded\"}", "{\"tag_name\":\"son\"}", "<html>", "" }) Check.That(SelfUpdate.Parse(bad) == null, bad);
        }

        private static int Run(FakeTools tools, string arguments, bool elevated = true, bool running = false, Settings settings = null)
        {
            string[] parts = arguments.Split(' ');
            Check.That(Program.IsSilent(parts), "sessiz sayılmadı: " + arguments);
            return Program.RunSilently(parts, tools, settings ?? new Settings(null), elevated, running);
        }

        private const string Install = "/kur /sessiz", Remove = "/kaldir /sessiz", RemoveAll = "/kaldir /sessiz /ayarlarisil";

        private static FakeTools Installed(string version = "1.0") { return new FakeTools { Installed = new InstallState { Path = "x", Version = version } }; }

        // Sayılar README'de yazar, dağıtım araçları onlara bakar; bu yüzden burada da açık yazılır.
        [Test]
        public static void Silent_setup_answers_with_exit_codes()
        {
            FakeTools tools = new FakeTools();
            Check.Equal(740, Run(tools, Install, false));
            Check.Equal(740, Run(tools, Remove, false));
            Check.Equal(0, tools.Calls.Count, "izin yoksa hiçbir şey yapılmaz");
            Check.Equal(0, Run(tools, Install));
            Check.Equal(1618, Run(tools, Remove, true, true));
            Check.Equal(0, Run(tools, Remove));
            Check.Equal(0, Run(tools, Remove), "zaten kaldırılmış");
            tools.InstallFails = true;
            Check.Equal(1603, Run(tools, Install));
            Check.Sequence(tools.Calls, "kur True", "zamanla Off", "bakım False", "pcmaxx kaldır");
            Check.That(!Program.IsSilent(new[] { "/sessiz" }) && !Program.IsSilent(new[] { "/kaldir" }), "tek başına yetmez");
        }

        [Test]
        public static void Silent_setup_does_not_downgrade()
        {
            FakeTools tools = Installed("99.0");
            Check.Equal(1638, Run(tools, Install));
            Check.Equal(0, tools.Calls.Count);
        }

        [Test]
        public static void A_copy_open_in_another_session_stops_silent_setup()
        {
            FakeTools tools = Installed();
            tools.ProgramOpen = true;
            Check.Equal(1618, Run(tools, Install));
            Check.Equal(1618, Run(tools, Remove));
            Check.Equal(0, tools.Calls.Count, "görev bile silinmez");
        }

        [Test]
        public static void The_background_scan_does_not_stop_silent_setup()
        {
            FakeTools tools = Installed();
            tools.BackgroundOpen = true;
            Check.Equal(0, Run(tools, Install));
            tools.BackgroundOpen = true;
            Check.Equal(0, Run(tools, Remove));
            Check.Sequence(tools.Calls, "kur False", "zamanla Off", "bakım False", "pcmaxx kaldır");
        }

        [Test]
        public static void Silent_removal_deletes_only_the_users_own_settings()
        {
            using (TestFolder folder = new TestFolder())
            {
                string file = folder.At(@"PCMAXX\ayarlar.xml");
                Func<Settings> saved = delegate { Settings settings = Settings.Load(file); settings.Save(); return settings; };

                FakeTools tools = Installed();
                foreach (AccountMatch account in new[] { AccountMatch.Other, AccountMatch.Unknown })
                {
                    tools.Fake.Machine.Account = account;
                    Check.Equal(1625, Run(tools, RemoveAll, settings: saved()));
                }
                Check.That(tools.Calls.Count == 0 && System.IO.File.Exists(file), "başka hesapta hiçbir şeye dokunulmaz");

                System.IO.File.Delete(file);
                Check.Equal(0, Run(tools, Remove, settings: Settings.Load(file)));
                Check.That(!System.IO.File.Exists(file), "izni veren hesapta ayar dosyası oluşmaz");

                tools = new FakeTools();    // Kurulu değil ama ayarları duruyor
                Check.Equal(0, Run(tools, RemoveAll, settings: saved()));
                Check.That(!System.IO.Directory.Exists(folder.At("PCMAXX")), "istenen ayarlar silinir");
                Check.Sequence(tools.Calls, "zamanla Off", "bakım False");
            }
        }
    }
}
