using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    // İşi bitmiş görünen ama arkada süren Windows komutu
    public static class CommandWaitTests
    {
        private static Settings Saved(TestFolder folder)
        {
            Settings settings = Settings.Load(folder.At("ayarlar.xml"));
            settings.Animations = false;
            return settings;
        }

        // Yedek yüklenirken bir paket takılır.
        private static async Task<TestWindow> Hung(TestFolder folder, Settings settings)
        {
            TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, RestoreStops = true }, null, settings);
            window.Window.CommandCheck = TimeSpan.FromMilliseconds(20);
            window.Engine.OnRestore = () => window.Tools.Fake.Commands.StillRunning = true;
            folder.Write(@"yedek\a.inf");
            window.Window.PickFolder = text => folder.At("yedek");
            window.Select("NavBackup");
            window.Click("RestoreButton");
            await window.Until(() => window.Text("TaskTitle") == "Yedek yüklenemedi" && !window.Window.Busy, "takılmadı");
            await Task.Delay(100);
            return window;
        }

        [Test]
        public static async Task The_computer_is_protected_until_the_command_ends()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await Hung(folder, Saved(folder)))
            {
                string mark = folder.At("ayarlar.xml.islem");
                Check.That(window.Window.Working && !SafetyTests.SessionMayEnd(), "Windows kapanamaz");
                Check.Equal("uyanık: Yedek yükleniyor", window.Tools.Fake.Machine.Awake.Last(), "uyku kapalı kalır");
                Check.Equal("Yedek yükleniyor", File.ReadAllText(mark), "işaret kalır");

                window.Click("BackupButton");    // Yalnızca okuyan başka bir iş korumayı bozmaz
                await window.Idle();
                Check.That(window.Window.Working && File.ReadAllText(mark) == "Yedek yükleniyor", "başka iş bitince de sürer");
                Check.Equal("uyanık: Yedek yükleniyor", window.Tools.Fake.Machine.Awake.Last());

                window.Tools.Fake.Commands.StillRunning = false;
                await window.Until(() => !window.Window.Working, "koruma kalkmadı");
                Check.That(SafetyTests.ComputerFree(window) && !File.Exists(mark), "bitince her şey serbest");
                Check.Equal("Süren kurulum bitti", window.Text("TaskTitle"));
                Check.That(window.Text("TaskText").Contains("bilinmiyor") && window.Find<Image>("TaskIcon").Source == Icons.Get("warning"), "öğrenilemeyen sonuç başarı sayılmaz");
            }
        }

        [Test]
        public static async Task A_command_that_never_ends_does_not_hold_the_computer_forever()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await Hung(folder, Saved(folder)))
            {
                Check.Equal(30.0, window.Window.CommandWait.TotalMinutes);
                window.Window.CommandWait = TimeSpan.Zero;
                await window.Until(() => !window.Window.Working, "süre dolunca bırakılmadı");
                Check.That(SafetyTests.ComputerFree(window), "uyuyabilir ve kapanabilir");
                Check.That(File.Exists(folder.At("ayarlar.xml.islem")), "iş bitmediği için işaret kalır");
                window.Tools.Fake.Commands.StillRunning = false;
                await window.Until(() => !File.Exists(folder.At("ayarlar.xml.islem")), "sonradan bitince işaret silinir");
            }
        }

        [Test]
        public static async Task Closing_the_program_is_asked_while_a_command_is_running()
        {
            using (TestFolder folder = new TestFolder())
            {
                using (TestWindow window = await Hung(folder, Saved(folder)))
                {
                    bool closed = false;
                    window.Window.Closed += delegate { closed = true; };
                    window.Answer = question => false;
                    window.Window.Close();
                    await Task.Delay(100);
                    Check.That(!closed && window.Window.Working, "vazgeçince açık kalır");
                    Check.Contains("Program kapatılsın mı?|Arka planda başlamış bir kurulum", window.Asked.Last());
                    window.Answer = question => true;
                    window.Window.Close();
                    await window.Until(() => closed, "kapanmadı");
                }
                FakeTools tools = new FakeTools();    // Program yeniden açılır, komut hâlâ sürüyor
                tools.Fake.Commands.StillRunning = true;
                using (TestWindow window = await TestWindow.Ready(null, tools, Saved(folder)))
                {
                    Check.That(window.Window.Working && File.Exists(folder.At("ayarlar.xml.islem")), "koruma yeniden kurulur");
                    Check.Equal("Son işlem yarıda kaldı", window.Settings.History[0].Title);
                    tools.Fake.Commands.StillRunning = false;
                    await window.Until(() => !window.Window.Working, "bitince kalkmadı");
                }
            }
        }

        [Test]
        public static async Task A_new_language_keeps_the_protection()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Saved(folder);
                try
                {
                    using (TestWindow window = await Hung(folder, settings))
                    {
                        window.Select("NavSettings");
                        window.Select("Language_English");
                        await window.Until(() => window.Window.Replacement != null && window.Window.Replacement.IsLoaded, "pencere yenilenmedi");
                        MainWindow next = window.Window.Replacement;
                        await Task.Delay(200);
                        Check.That(next.Working && !window.Window.Working && window.Tools.Fake.Machine.Awake.Last() == "uyanık: Yedek yükleniyor", "yeni pencere sürdürür");
                        Check.That(!settings.History.Any(h => h.Title.Contains("yarıda") || h.Title.Contains("interrupted")), "yarıda kalmış denmez");
                        window.Tools.Fake.Commands.StillRunning = false;
                        await window.Until(() => !next.Working && !next.Busy, "yeni pencere bitişi görmedi");
                        next.Close();
                    }
                }
                finally { Lang.Use(LanguageChoice.Turkish); }
            }
        }

        [Test]
        public static async Task No_second_driver_job_is_started()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await TestWindow.Ready())
            {
                folder.Write("a.inf");
                window.Window.PickFolder = text => folder.Path;
                window.Tools.Fake.Commands.StillRunning = true;
                Action<string> refused = what =>
                {
                    Check.Equal("Bir kurulum hâlâ sürüyor", window.Text("TaskTitle"), what);
                    Check.That(window.Asked.Count == 0 && window.Engine.Installed.Count == 0 && window.Engine.Restored == null && window.Tools.Calls.Count == 0, what + " başlamaz");
                    window.Find<TextBlock>("TaskTitle").Text = "";
                };
                window.Click("PrimaryButton");
                await window.Idle();
                refused("güncelleme");
                window.Select("NavBackup");
                window.Click("RestoreButton");
                await window.Idle();
                refused("yedekten yükleme");
                window.Select("NavDrivers");
                window.Find<ListBox>("DriverList").SelectedIndex = 1;
                foreach (string button in new[] { "DriverRollBack", "DriverRestart" })
                {
                    window.Click(button);
                    await window.Idle();
                    refused(button);
                }
            }
        }

        [Test]
        public static async Task Restarting_on_purpose_is_not_blocked()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await Hung(folder, Saved(folder)))
            {
                bool? free = null;
                window.Window.Reboot = () => free = !window.Window.Working && SafetyTests.SessionIsFree();
                window.Click("RestartButton");
                Check.Contains("hâlâ sürüyor", window.Asked.Last());
                Check.Equal<bool?>(true, free, "kendi yeniden başlatmasını durdurmaz");
            }
        }
    }
}
