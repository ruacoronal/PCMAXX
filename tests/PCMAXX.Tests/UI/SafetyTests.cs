using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace PCMAXX.Tests
{
    // Kullanıcıyı ve bilgisayarı koruyan davranışlar
    public static class SafetyTests
    {
        private static UpdateItem Item(TestWindow window, Func<UpdateItem, bool> which) { return window.Updates.First(which); }

        [Test]
        public static async Task Select_all_leaves_firmware_and_older_drivers_out()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                Check.Equal("3", window.Text("UpdatesCount"));
                Check.Equal((bool?)true, window.Find<CheckBox>("SelectAllCheck").IsChecked, "önerilenler seçili gelir");
                window.Toggle("SelectAllCheck");
                Check.Equal(0, window.Updates.Count(u => u.Selected));
                window.Toggle("SelectAllCheck");
                Check.That(window.Updates.Count(u => u.Selected) == 3 && window.Updates.Where(u => u.Selected).All(u => u.Recommended), "yalnızca önerilenler seçilir");
                Item(window, u => u.IsFirmware).Selected = true;
                Check.Equal((bool?)null, window.Find<CheckBox>("SelectAllCheck").IsChecked);
            }
        }

        [Test]
        public static async Task Risky_updates_are_named_in_the_question()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                Item(window, u => u.IsFirmware).Selected = Item(window, u => u.IsOlder).Selected = true;
                window.Click("UpdateButton");
                await window.Idle();
                Check.Contains("Sistem Aygıt Yazılımı (aygıt yazılımı)", window.Asked[0]);
                Check.Contains("Realtek Audio (daha eski)", window.Asked[0]);
                Check.Contains("bilgisayarı kapatmayın", window.Asked[0]);
                Check.Equal(5, window.Engine.Installed.Count);
            }
        }

        [Test]
        public static async Task Firmware_is_not_updated_on_battery()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Tools.Fake.Machine.OnBattery = true;
                Item(window, u => u.IsFirmware).Selected = true;
                window.Click("UpdateButton");
                await window.Until(() => window.Shows("Dialog"), "uyarı açılmadı");
                Check.Equal("Önce şarja takın", window.Text("DialogTitle"));
                window.Click("DialogOk");
                Check.That(window.Asked.Count == 0 && window.Engine.Installed.Count == 0, "hiçbiri kurulmaz");
                Item(window, u => u.IsFirmware).Selected = false;
                window.Click("UpdateButton");
                await window.Idle();
                Check.Contains("pille", window.Asked[0]);
                Check.Equal(3, window.Engine.Installed.Count);
            }
        }

        [Test]
        public static async Task Firmware_waits_when_the_charger_is_unplugged_meanwhile()
        {
            foreach (string when in new[] { FakeEngine.Graphics, "Sistem Aygıt Yazılımı" })    // Önceki sürücü kurulurken, sonra kendi indirilirken
            {
                FakeEngine engine = new FakeEngine { AllGood = true };
                using (TestWindow window = await TestWindow.Ready(engine))
                {
                    engine.OnInstall = item => window.Tools.Fake.Machine.OnBattery |= item.Name == when;
                    UpdateItem firmware = Item(window, u => u.IsFirmware);
                    firmware.Selected = true;
                    window.Click("UpdateButton");
                    await window.Idle();
                    Check.That(!engine.Installed.Contains(firmware.Name) && engine.Installed.Count == 3, "yalnızca aygıt yazılımı kurulmaz: " + when);
                    Check.Equal(ItemState.Failed, firmware.State);
                    Check.Contains("pile geçtiği", firmware.Status);
                }
            }
        }

        [Test]
        public static async Task Pending_firmware_is_not_started_on_battery()
        {
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, NeedsReboot = true }))
            {
                FakeMachine machine = window.Tools.Fake.Machine;
                int rebooted = 0;
                window.Window.Reboot = () => rebooted++;
                foreach (UpdateItem item in window.Updates) item.Selected = item.IsFirmware;
                window.Click("UpdateButton");
                await window.Idle();
                window.Asked.Clear();

                machine.OnBattery = true;
                window.Click("RestartButton");
                Check.Equal("Önce şarja takın", window.Text("DialogTitle"));
                window.Click("DialogOk");
                Check.That(rebooted == 0 && window.Asked.Count == 0, "pille sorulmaz bile");

                machine.OnBattery = false;
                window.Answer = question => machine.OnBattery = true;    // Soru açıkken fiş çekildi
                window.Click("RestartButton");
                await window.Until(() => window.Shows("Dialog"), "yeniden bakılmadı");
                window.Click("DialogOk");
                Check.Equal(0, rebooted);

                machine.OnBattery = false;
                window.Tools.Fake.Commands.StillRunning = true;
                window.Answer = question => true;
                window.Click("RestartButton");
                Check.Contains("hâlâ sürüyor", window.Asked.Last());
                Check.Equal(1, rebooted, "fişteyken yeniden başlar");
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr first, IntPtr second);

        // Windows'un kapanırken sorduğu soru, yalnızca bu test programının kendi gizli penceresine sorulur.
        internal static bool SessionMayEnd()
        {
            const int queryEndSession = 0x11;
            IntPtr handle = (IntPtr)typeof(Application).GetProperty("ParkingHwnd", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Application.Current);
            return SendMessage(handle, queryEndSession, IntPtr.Zero, IntPtr.Zero) != IntPtr.Zero;
        }

        // Gerçek iletiye izin verilirse WPF test programını kapatır; serbest olması beklenen durumda yalnızca olay tetiklenir.
        internal static bool SessionIsFree()
        {
            const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
            SessionEndingCancelEventArgs question = (SessionEndingCancelEventArgs)Activator.CreateInstance(typeof(SessionEndingCancelEventArgs), hidden, null, new object[] { ReasonSessionEnding.Shutdown }, null);
            typeof(Application).GetMethod("OnSessionEnding", hidden).Invoke(Application.Current, new object[] { question });
            return !question.Cancel;
        }

        internal static bool ComputerFree(TestWindow window) { return SessionIsFree() && window.Tools.Fake.Machine.Awake.Last() == "serbest"; }

        [Test]
        public static async Task Windows_cannot_shut_down_during_an_installation()
        {
            FakeEngine engine = new FakeEngine { AllGood = true };
            using (TestWindow window = await TestWindow.Ready(engine))
            {
                Check.That(!window.Window.Working, "boştayken kapanabilir");
                List<bool> answers = new List<bool>();
                engine.OnInstall = item => window.Window.Dispatcher.Invoke(new Action(delegate { answers.Add(SessionMayEnd()); }));
                window.Click("PrimaryButton");
                await window.Idle();
                Check.Sequence(answers, false, false, false);
                Check.That(!window.Window.Working && engine.Installed.Count == 3, "kurulum tamamlanır, sonra kapanabilir");
            }
            SetupWindow setup = SetupTests.Open(new FakeTools(), false);
            TestWindow.Press(setup.MainButton);
            Check.That(setup.Working && !SessionMayEnd(), "PCMAXX kurulurken de");
            await SetupTests.Until(() => !setup.Working, "kurulmadı");
            setup.Close();
        }

        [Test]
        public static async Task Failed_installs_are_recorded()
        {
            string before = Journal.Path;
            using (TestFolder folder = new TestFolder())
                try
                {
                    Journal.Path = folder.At("kayit.txt");
                    using (TestWindow window = await TestWindow.Ready(new FakeEngine()))
                    {
                        window.Click("PrimaryButton");
                        await window.Idle();
                        HistoryEntry entry = window.Settings.History.Single();
                        Check.That(entry.Failed, "geçmişte hata olarak durur");
                        Check.Contains(FakeEngine.Wifi + ": Kurulamadı.", entry.Detail);
                        Check.Contains("Kurulamadı: " + FakeEngine.Wifi, System.IO.File.ReadAllText(Journal.Path));
                    }
                }
                finally { Journal.Path = before; }
        }

        [Test]
        public static async Task Work_stops_when_windows_hangs()
        {
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, RestoreStops = true }, new FakeTools { Hangs = "oem21.inf" }))
            {
                window.Select("NavCleaner");
                window.Select("TabDevices");
                await window.Until(() => window.Enabled("CleanButton"), "liste okunmadı");
                window.Click("CleanButton");
                await window.Until(() => window.Asked.Count > 0 && !window.Window.Busy && window.Text("TaskText").Contains("hâlâ sürüyor"), "neden yazılmadı");
                Check.Sequence(window.Tools.Calls, "sil USB1");
                Check.Contains("Kalan 1 öğeye", window.Text("TaskText"));
                Check.That(window.Shows("RestartPanel"), "yeniden başlatma istenir");
            }
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, RestoreStops = true }))
            {
                folder.Write("a.inf");
                window.Window.PickFolder = text => folder.Path;
                window.Select("NavBackup");
                window.Click("RestoreButton");
                await window.Until(() => window.Text("TaskText").Contains("takılan.inf"), "neden yazılmadı");
                await window.Idle();
                Check.Contains("7 pakete geçilmedi", window.Text("TaskText"));
                Check.That(window.Text("TaskTitle") == "Yedek yüklenemedi" && window.Shows("RestartPanel"), "yeniden başlatma istenir");
            }
        }

        [Test]
        public static async Task A_device_broken_by_an_update_is_reported()
        {
            FakeTools tools = new FakeTools();
            tools.Fake.Machine.Device("GPU", 0, 43);
            tools.Fake.Machine.Device("NET", 0, 14);
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                window.Click("PrimaryButton");
                await window.Idle();
                Check.Equal(ItemState.Failed, window.Updates[0].State);
                Check.Contains("kod 43", window.Updates[0].Status);
                Check.Contains("yeniden başlatın", window.Updates[1].Status);
                Check.Contains(FakeEngine.Graphics, window.Text("StripText"));
                Check.That(window.Shows("UpdatesPage") && window.Shows("RestartPanel"), "listede kalınır");
                Check.That(window.Settings.History.Single().Failed, "geçmişe yazılır");
            }
        }

        [Test]
        public static async Task A_rolled_back_version_is_not_offered_again()
        {
            FakeEngine engine = new FakeEngine { AllGood = true };
            using (TestWindow window = await TestWindow.Ready(engine))
            {
                window.Select("NavDrivers");
                window.Find<ListBox>("DriverList").SelectedIndex = 1;
                window.Click("DriverRollBack");
                await window.Idle();
                SkippedUpdate skipped = window.Settings.Skipped.Single();
                Check.Equal(FakeEngine.Graphics + " 32.0.15.6094", skipped.Name + " " + skipped.Version);
                await window.Until(() => window.Count("SkippedList") == 1, "ayarlarda görünmedi");
            }
        }

        [Test]
        public static async Task The_computer_stays_awake_only_while_working()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                Check.Equal(0, window.Tools.Fake.Machine.Awake.Count, "tarama uykuyu engellemez");
                window.Click("PrimaryButton");
                await window.Idle();
                Check.Sequence(window.Tools.Fake.Machine.Awake, "uyanık: Sürücü güncelleme", "serbest");
            }
            using (TestWindow window = await TestWindow.Ready(new FakeEngine(), new FakeTools { RepairFails = true }))    // Hata veren işlerden sonra da
            {
                window.Click("PrimaryButton");
                await window.Idle();
                window.Select("NavProblems");
                TestWindow.Press(window.Row("ProblemList", 0, "RowButton"));
                await window.Idle();
                Check.Equal("SM Bus Denetleyicisi onarılamadı", window.Text("TaskTitle"));
                List<string> awake = window.Tools.Fake.Machine.Awake;
                Check.That(awake.Count == 4 && awake[1] == "serbest" && awake[3] == "serbest", "uyku yeniden serbest: " + string.Join(", ", awake));
            }
        }

        [Test]
        public static async Task Interrupted_work_is_mentioned_at_the_next_start()
        {
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Settings.Load(folder.At("ayarlar.xml"));
                settings.Animations = false;
                settings.BeginWork("Yedek yükleniyor");
                using (TestWindow window = await TestWindow.Ready(null, null, settings))
                {
                    Check.Equal("Son işlem yarıda kaldı", window.Text("TaskTitle"));
                    Check.Contains("Yedek yükleniyor", window.Text("TaskText"));
                    Check.Equal(1, settings.History.Count);
                }
            }
        }

        [Test]
        public static async Task An_unexpected_error_does_not_lock_the_window()
        {
            TestRunner.Expected = new List<Exception>();
            try
            {
                using (TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, RestoreFails = true }))
                {
                    Application.Current.MainWindow = window.Window;
                    window.Window.Confirm = (title, text, ok) =>    // İş sürerken, kimsenin beklemediği bir yerde
                    {
                        if (title.StartsWith("Geri yükleme noktası", StringComparison.Ordinal)) throw new InvalidOperationException("deneme");
                        return Task.FromResult(true);
                    };
                    window.Click("PrimaryButton");
                    await window.Until(() => TestRunner.Expected.Count == 1, "hata yakalanmadı");
                    Check.Contains("deneme", window.Text("TaskText"));
                    Check.That(!window.Window.Busy && !window.Window.Working && window.Enabled("QuickButton"), "kullanılabilir kalır");
                    Check.Equal("serbest", window.Tools.Fake.Machine.Awake.Last(), "uyku yeniden serbest");

                    bool? busy = null;
                    window.Engine.RestoreFails = false;
                    window.Engine.OnInstall = item =>    // Süren kurulumun ortasında başka bir yerden gelen hata
                    {
                        if (busy != null) return;
                        window.Window.Dispatcher.BeginInvoke(new Action(delegate { throw new InvalidOperationException("ikinci"); }));
                        window.Window.Dispatcher.Invoke(new Action(delegate { busy = window.Window.Busy && window.Window.Working; }), System.Windows.Threading.DispatcherPriority.Background);
                    };
                    window.Click("QuickButton");
                    await window.Idle();
                    window.Click("PrimaryButton");
                    await window.Idle();
                    Check.That(TestRunner.Expected.Count == 2 && busy == true, "süren kuruluma dokunulmaz");
                    Check.Equal(3, window.Engine.Installed.Count);
                }
            }
            finally { TestRunner.Expected = null; }
        }

        [Test]
        public static async Task Enter_cancels_what_cannot_be_undone()
        {
            using (TestWindow window = await TestWindow.Ready(null, null, null, true, true))
            {
                window.Select("NavCleaner");
                await window.Until(() => window.Enabled("JunkButton"), "artıklar okunmadı");
                window.Click("JunkButton");
                await window.Until(() => FocusManager.GetFocusedElement(window.Window) == window.Find<Button>("DialogCancel"), "silmede Vazgeç odaklanmalı");
                window.Click("DialogCancel");
                window.Click("PrimaryButton");
                await window.Until(() => FocusManager.GetFocusedElement(window.Window) == window.Find<Button>("DialogOk"), "güncellemede onay odaklanmalı");
                window.Click("DialogCancel");
            }
        }

        [Test]
        public static async Task Another_accounts_personal_pages_are_closed()
        {
            FakeTools tools = new FakeTools();
            tools.Fake.Machine.Account = AccountMatch.Other;
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                Check.That(window.Shows("AccountPanel"), "nedeni yazar");
                Check.Contains("başka bir hesapla verildi", window.Text("AccountText"));
                foreach (string name in new[] { "TabLarge", "TabDuplicates", "TabDefaults", "ScheduleChoices", "CardLarge" }) Check.That(!window.Enabled(name), name + " kapalı olmalı");
                window.Click("FullButton");
                await window.Idle();
                Check.Equal(0, window.Count("LargeList"));
            }
        }

        [Test]
        public static async Task Closed_pages_cannot_be_reached_another_way()
        {
            string[] names = { "Büyük dosyaları göster", "Yinelenen dosyaları göster", "Varsayılan uygulamaları göster" };
            using (TestWindow window = await TestWindow.Ready()) Check.Equal(3, Palette(window).Count(names.Contains), "olağan durumda üçü de var");
            FakeTools tools = new FakeTools();
            tools.Fake.Machine.Account = AccountMatch.Unknown;
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                Check.Contains("anlaşılamadı", window.Text("AccountText"));
                List<string> found = Palette(window);
                Check.That(found.Contains("Gereksiz dosyaları göster") && !found.Any(names.Contains), "Ctrl+K listesinde yok");
                foreach (string tab in new[] { "TabLarge", "TabDuplicates", "TabDefaults" }) window.Select(tab);    // Yükleyiciler de kapalı
                TestWindow.Press(window.Find<Button>("LargeRefresh"));
                TestWindow.Press(window.Find<Button>("DuplicateStart"));
                await Task.Delay(300);
                foreach (string list in new[] { "LargeList", "DuplicateList", "DefaultList" }) Check.Equal(0, window.Count(list), list);
            }
        }

        private static List<string> Palette(TestWindow window)
        {
            window.Click("PaletteButton");
            return window.Find<ItemsControl>("PaletteList").Items.Cast<object>().Select(c => (string)c.GetType().GetProperty("Name").GetValue(c)).ToList();
        }

        [Test]
        public static async Task Recent_packages_are_only_removed_on_purpose()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavCleaner");
                window.Select("TabDevices");
                await window.Until(() => window.Enabled("CleanButton"), "liste okunmadı");
                window.Toggle("CleanAllCheck");
                window.Toggle("CleanAllCheck");
                List<CleanItem> packages = (List<CleanItem>)window.Find<ItemsControl>("PackageList").ItemsSource;
                Check.That(!packages.Single(p => p.Recent).Selected, "tümünü seç onu almaz");
                foreach (CleanItem item in packages) item.Selected = item.Recent;
                foreach (CleanItem item in (List<CleanItem>)window.Find<ItemsControl>("DeviceList").ItemsSource) item.Selected = false;
                window.Click("CleanButton");
                await window.Until(() => window.Tools.Calls.Count > 0 && !window.Window.Busy, "silinmedi");
                Check.Contains("yedek klasörüne", window.Asked[0]);
                Check.Sequence(window.Tools.Calls, "yedekle sil oem40.inf");
            }
        }

        [Test]
        public static async Task Unreadable_packages_are_not_called_clean()
        {
            using (TestWindow window = await TestWindow.Ready(null, new FakeTools { NothingToClean = true, CleanNote = "Paketlere bakılamadı." }))
            {
                window.Select("NavCleaner");
                window.Select("TabDevices");
                await window.Until(() => window.Text("CleanEmptyText") == "Paketlere bakılamadı.", "neden yazılmadı");
            }
        }

        [Test]
        public static async Task Backups_can_be_restored_and_deleted()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await TestWindow.Ready(new FakeEngine()))
            {
                folder.Write(@"Realtek\a.inf");
                window.Tools.Backups[1].Path = folder.At("Realtek");
                window.Select("NavBackup");
                await window.Until(() => window.Count("BackupList") == 3, "yedekler okunmadı");
                Check.Contains("2 yedek", window.Text("BackupsText"));
                Check.Equal(Visibility.Collapsed, window.Row("BackupList", 2, "RecycleButton").Visibility, "programın almadığı klasör silinmez");
                TestWindow.Press(window.Row("BackupList", 1, "RowButton"));
                await window.Idle();
                Check.Contains(folder.At("Realtek"), window.Asked[0]);
                Check.Contains("işareti yok", window.Asked[0]);
                Check.Equal(1, window.Engine.RestorePoints, "önce geri yükleme noktası");
                Check.Contains("Realtek", window.Engine.Restored);
                Check.Equal("Yedeğin bir kısmı yüklendi", window.Text("TaskTitle"));
                Check.Contains("bozuk.inf", window.Text("TaskText"));
                TestWindow.Press(window.Row("BackupList", 0, "RecycleButton"));
                await window.Until(() => window.Count("BackupList") == 2, "yedek silinmedi");
                Check.Contains(@"C:\Users\ornek\Yedek\2026-12-20 1412", window.Asked.Last());
                Check.Sequence(window.Tools.Calls, "kutu 2026-12-20 1412");
                BackupMark.Write(folder.At("Realtek"), DateTime.Now);
                TestWindow.Press(window.Row("BackupList", 0, "RowButton"));
                await window.Idle();
                Check.That(!window.Asked.Last().Contains("işareti yok"), "tamamlanmış yedekte uyarı olmaz");
            }
        }

        [Test]
        public static async Task Backups_can_only_be_restored_as_administrator()
        {
            using (TestWindow window = await TestWindow.Ready(elevated: false))
            {
                window.Select("NavBackup");
                await window.Until(() => window.Count("BackupList") == 3, "yedekler okunmadı");
                Check.That(!window.Row("BackupList", 0, "RowButton").IsEnabled && !window.Enabled("RestoreButton"), "yükleme kapalı");
                Check.That(window.Row("BackupList", 0, "ShowButton").IsEnabled, "klasör yine açılabilir");
                TestWindow.Press(window.Row("BackupList", 0, "RowButton"));
                await window.Idle();
                Check.That(window.Asked.Count == 0 && window.Engine.Restored == null, "başka yoldan da yüklenmez");
            }
        }

        [Test]
        public static async Task New_versions_are_only_checked_when_wanted()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                Check.Equal(0, window.Tools.Calls.Count, "varsayılan olarak internete sorulmaz");
                window.Select("NavSettings");
                window.Tools.VersionFails = true;
                window.Click("VersionButton");
                await window.Until(() => window.Text("VersionText").Contains("bakılamadı"), "hata yazılmadı");
                window.Tools.VersionFails = false;
                window.Click("VersionButton");
                await window.Until(() => window.Text("VersionText").Contains("En yeni"), "sonuç yazılmadı");
            }
            using (TestWindow window = await TestWindow.Ready(null, new FakeTools { NewVersion = "99.1", NoFile = true }, new Settings(null) { Animations = false, ScanAtStart = false, CheckVersion = true }))
            {
                await window.Until(() => window.Text("TaskTitle") == "PCMAXX 99.1 çıktı", "bildirilmedi");
                Check.Equal("İndirme sayfasını aç", window.Label("VersionButton"));
            }
        }

        [Test]
        public static async Task Setup_names_the_step_by_version()
        {
            foreach (string[] state in new[] { new[] { "1.0.0", "Güncelle" }, new[] { Program.Version, "Yeniden kur" }, new[] { "99.0.0", "Eski sürüme dön" } })
            {
                SetupWindow window = SetupTests.Open(new FakeTools { Installed = new InstallState { Path = "x", Version = state[0] } }, false);
                Check.Equal(state[1], (string)window.MainButton.Content);
                window.Close();
            }
            using (TestFolder folder = new TestFolder())
            {
                Settings settings = Settings.Load(folder.At(@"PCMAXX\ayarlar.xml"));
                settings.Animations = false;
                settings.Save();
                SetupWindow window = SetupTests.Open(new FakeTools { Installed = new InstallState { Path = "x", Version = "6.0" } }, true, settings);
                Check.That(window.DeleteSettingsCheck.IsVisible && window.DeleteSettingsCheck.IsChecked == false, "ayarlar kendiliğinden silinmez");
                window.DeleteSettingsCheck.IsChecked = true;
                TestWindow.Press(window.MainButton);
                await SetupTests.Until(() => window.TitleText.Text == "PCMAXX kaldırıldı", "kaldırılmadı");
                Check.That(!System.IO.Directory.Exists(folder.At("PCMAXX")), "ayarlar silinir");
                window.Close();
            }
        }

        [Test]
        public static async Task Row_buttons_say_what_they_act_on()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavUpdates");
                Check.Equal("Güncelle: " + FakeEngine.Graphics, AutomationProperties.GetName(window.Row("UpdateList", 0, "RowButton")));
                Check.Equal("Bu sürümü atla: " + FakeEngine.Wifi, AutomationProperties.GetName(window.Row("UpdateList", 1, "SkipButton")));
                window.Select("NavProblems");
                Check.Equal("Onar: SM Bus Denetleyicisi", AutomationProperties.GetName(window.Row("ProblemList", 0, "RowButton")));
            }
        }

        [Test]
        public static void High_contrast_uses_the_windows_colours()
        {
            ResourceDictionary resources = new ResourceDictionary();
            Theme.Apply(resources, new Settings(null));
            int count = resources.Count;
            Theme.ApplyContrast(resources);
            Check.Equal(count, resources.Count, "yalnızca var olan renkler değişir");
            Check.That(resources["Ink"] == SystemColors.WindowTextBrush && resources["Card"] == SystemColors.WindowBrush, "Windows'un renkleri");
        }
    }
}
