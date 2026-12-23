using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    public static class AppUpdatePageTests
    {
        private static async Task<TestWindow> Open(FakeTools tools = null, bool elevated = true)
        {
            tools = tools ?? new FakeTools();
            if (tools.AppUpdatesFail == null && tools.AppUpdates.Count == 0) tools.AppUpdates.AddRange(FakeTools.SampleUpdates());
            TestWindow window = await TestWindow.Ready(null, tools, elevated: elevated);
            Check.That(!tools.Calls.Contains("program ara"), "sekme açılmadan internete sorulmaz");
            window.Select("NavApps");
            window.Select("TabAppUpdates");
            await window.Until(() => window.Text("AppUpdateTitle") != "Yeni sürümler aranıyor" && window.Text("AppUpdateTitle") != "Henüz bakılmadı", "aranmadı");
            return window;
        }

        private static List<AppUpdate> Items(TestWindow window) { return (AppUpdateList)window.Find<ItemsControl>("AppUpdateList").ItemsSource; }
        private static IEnumerable<string> Updated(TestWindow window) { return window.Tools.Calls.Where(c => c.StartsWith("güncelle ")).Select(c => c.Substring(9)); }

        [Test]
        public static async Task Chosen_programs_are_updated_after_a_yes()
        {
            using (TestWindow window = await Open())
            {
                Check.Equal("4 programın yeni sürümü var", window.Text("AppUpdateTitle"));
                Check.Equal("Güncelle (4)", window.Label("AppUpdateButton"));
                Items(window)[1].Selected = false;
                Check.That(window.Find<CheckBox>("AppUpdateAll").IsChecked == null, "bir kısmı seçili");
                window.Answer = question => false;
                window.Click("AppUpdateButton");
                await window.Idle();
                Check.Equal(0, Updated(window).Count(), "vazgeçilince kurulmaz");
                string asked = window.Asked.Single();
                Check.That(asked.Contains("3 program") && asked.Contains("Blender") && !asked.Contains("Firefox") && asked.Contains("lisans koşullarını") && asked.Contains("önce kapatın") && asked.Contains("yeniden başlatır"), asked);
                window.Answer = question => true;
                window.Click("AppUpdateButton");
                await window.Idle();
                Check.Sequence(Updated(window), "BlenderFoundation.Blender", "Microsoft.PowerToys", "VideoLAN.VLC");
                Check.Equal("3 program güncellendi", window.Text("TaskTitle"));
                Check.That(Items(window)[0].State == ItemState.Done && !Items(window)[0].Selectable && Items(window)[1].State == ItemState.Ready, "satırlar");
                Check.Equal("1 programın yeni sürümü var", window.Text("AppUpdateTitle"));
                await window.Until(() => window.Settings.History.Count > 0, "geçmişe yazılmadı");
            }
        }

        [Test]
        public static async Task One_failure_does_not_stop_the_others()
        {
            FakeTools tools = new FakeTools();
            tools.OnUpdateApp = update => { if (update.Id == "Mozilla.Firefox") throw new UserException("Program açık."); return update.Id == "VideoLAN.VLC" ? AppUpdateResult.RestartNeeded : AppUpdateResult.Done; };
            using (TestWindow window = await Open(tools, false))
            {
                window.Click("AppUpdateButton");
                await window.Idle();
                Check.Contains("ayrı izin", window.Asked.Single());
                Check.Equal("3 program güncellendi, 1 güncellenemedi", window.Text("TaskTitle"));
                Check.Contains("Mozilla Firefox (x64): Program açık.", window.Text("TaskText"));
                Check.Contains("yeniden başlatın", window.Text("TaskText"));
                Check.That(window.Find<Image>("TaskIcon").Source == Icons.Get("warning"), "bir kısmı güncellenemediyse yeşil onay gösterilmez");
                Check.Equal("Kurulu programlarınızın yeni sürümleri.", window.Text("AppText"));
                Check.Equal("Program açık.", Items(window)[1].Status);
                Check.That(window.Shows("RestartButton") || window.Shows("RestartPanel"), "yeniden başlatma önerilir");
                tools.OnUpdateApp = update => AppUpdateResult.Done;
                TestWindow.Press(window.Row("AppUpdateList", 1, "RowButton"));    // Tek başına yeniden denenir
                await window.Idle();
                Check.Equal(ItemState.Done, Items(window)[1].State);
            }
        }

        [Test]
        public static async Task Stopping_waits_for_the_running_installer()
        {
            FakeTools tools = new FakeTools();
            System.Threading.ManualResetEventSlim gate = new System.Threading.ManualResetEventSlim(false);
            tools.OnUpdateApp = update => { gate.Wait(20000); return AppUpdateResult.Done; };
            using (TestWindow window = await Open(tools))
            {
                window.Click("AppUpdateButton");
                await window.Until(() => Updated(window).Count() == 1 && window.Shows("AppUpdateStop"), "başlamadı");
                Check.That(!window.Enabled("AppUpdateList") && !window.Enabled("AppRefresh") && !window.Shows("AppUpdateButton") && window.Window.Working, "liste kilitli, iş korunuyor");
                window.Click("AppUpdateStop");
                Check.That(!window.Enabled("AppUpdateStop") && window.Text("TaskText").Contains("bitince durulacak"), "beklediğini söyler");
                gate.Set();
                await window.Idle();
                Check.Equal(1, Updated(window).Count(), "sıradakine geçilmez");
                Check.Contains("İşlem durduruldu", window.Text("TaskText"));
                Check.Sequence(Items(window).Select(u => u.State), ItemState.Done, ItemState.Ready, ItemState.Ready, ItemState.Ready);
            }
        }

        // Süresinde bitmeyen kurulum yarıda kesilmez ve üstüne yenisi başlatılmaz.
        [Test]
        public static async Task A_stuck_installer_ends_the_run()
        {
            FakeTools tools = new FakeTools();
            tools.OnUpdateApp = update => { throw new CommandStillRunningException("hâlâ sürüyor"); };
            using (TestWindow window = await Open(tools))
            {
                window.Click("AppUpdateButton");
                await window.Idle();
                Check.Equal(1, Updated(window).Count());
                Check.Equal("Programlar güncellenemedi", window.Text("TaskTitle"));
                tools.Fake.Commands.StillRunning = true;
                window.Click("AppUpdateButton");
                await window.Idle();
                Check.Equal("Bir kurulum hâlâ sürüyor", window.Text("TaskTitle"));
                Check.Equal(1, Updated(window).Count(), "ikincisi başlamaz");
                tools.Fake.Commands.StillRunning = false;
            }
        }

        [Test]
        public static async Task Refreshing_is_possible_after_a_failed_run()
        {
            FakeTools tools = new FakeTools();
            tools.AppUpdates.AddRange(FakeTools.SampleUpdates());
            tools.OnUpdateApp = update => { throw new UserException("olmadı"); };
            using (TestWindow window = await TestWindow.Ready(null, tools, new Settings(null) { Animations = false, ScanAtStart = false }))    // Taranmamışken genel bakış denetimleri yenilemez
            {
                window.Select("NavApps");
                window.Select("TabAppUpdates");
                await window.Until(() => window.Enabled("AppUpdateButton"), "aranmadı");
                window.Click("AppUpdateButton");
                await window.Idle();
                Check.That(window.Enabled("AppRefresh") && window.Enabled("AppList"), "Yenile açık");
            }
        }

        [Test]
        public static async Task A_failed_search_is_explained_and_can_be_repeated()
        {
            FakeTools tools = new FakeTools { AppUpdatesFail = "winget aracı gerekir." };
            using (TestWindow window = await Open(tools))
            {
                Check.Equal("Yeni sürümlere bakılamadı", window.Text("AppUpdateTitle"));
                Check.Equal("winget aracı gerekir.", window.Text("AppUpdateText"));
                Check.That(!window.Enabled("AppUpdateButton"), "güncellenecek bir şey yok");
                tools.AppUpdatesFail = null;
                window.Click("AppRefresh");
                await window.Until(() => window.Text("AppUpdateTitle") == "winget'in tanıdığı programlar güncel", "yeniden bakılmadı");
            }
        }

        [Test]
        public static async Task The_full_scan_leads_to_program_updates()
        {
            FakeTools tools = new FakeTools();
            tools.AppUpdates.AddRange(FakeTools.SampleUpdates());
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                Check.That(!tools.Calls.Contains("program ara"), "hızlı tarama programlara bakmaz");
                window.Click("FullButton");
                await window.Idle();
                Check.Equal("4 yeni sürüm", window.Text("HomeApps"));
                window.Click("CardApps");
                Check.That(window.Find<RadioButton>("NavApps").IsChecked == true && window.Shows("AppUpdatesTab") && !window.Shows("ProgramsTab"), "sekmesi açılır");
                Check.Equal(1, tools.Calls.Count(c => c == "program ara"), "yeniden aranmaz");
            }
            tools = new FakeTools { AppUpdatesFail = "olmadı" };
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                window.Click("FullButton");
                await window.Idle();
                Check.Equal("Denetlenemedi", window.Text("HomeApps"));    // Taramanın kalanı etkilenmez
                Check.That(window.Text("HomeJunk") != "Denetlenemedi", "öbür konular okundu");
            }
        }

        [Test]
        public static async Task Programs_that_must_be_chosen_are_not_preselected()
        {
            FakeTools tools = new FakeTools();
            tools.AppUpdates.AddRange(FakeTools.SampleUpdates());
            tools.AppUpdates[3].Explicit = true;
            tools.AppUpdates.Incomplete = true;
            using (TestWindow window = await Open(tools))
            {
                Check.Equal("Güncelle (3)", window.Label("AppUpdateButton"));
                Check.That(!Items(window)[3].Selected && Items(window)[3].Status.Contains("ayrıca seçmenizi"), "nedeni yazar");
                Check.Contains("Liste eksik", window.Text("AppUpdateText"));
                Check.That(window.Find<CheckBox>("AppUpdateAll").IsChecked == true, "hepsi seçili sayılır");
                window.Toggle("AppUpdateAll");
                window.Toggle("AppUpdateAll");
                Check.That(Items(window)[0].Selected && !Items(window)[3].Selected, "toplu seçim de dokunmaz");
            }
        }

        [Test]
        public static async Task A_restart_started_by_an_installer_stops_the_queue()
        {
            FakeTools tools = new FakeTools();
            tools.OnUpdateApp = update => update.Id == "Mozilla.Firefox" ? AppUpdateResult.RestartStarted : AppUpdateResult.Done;
            using (TestWindow window = await Open(tools))
            {
                window.Click("AppUpdateButton");
                await window.Idle();
                Check.Sequence(Updated(window), "BlenderFoundation.Blender", "Mozilla.Firefox");
                Check.Contains("yeniden başlatıyor. İşlerinizi hemen kaydedin", window.Text("TaskText"));
                Check.That(window.Shows("RestartPanel"), "yeniden başlatma paneli");
            }
        }

        // Süresini aşan kurulum bitince gerçek sonucu yazılır; bitmeden yeniden başlatma önerilmez.
        [Test]
        public static async Task A_slow_installer_reports_its_real_result()
        {
            foreach (Tuple<int, string, ItemState> end in new[]
            {
                Tuple.Create(0, "Blender güncellendi", ItemState.Done), Tuple.Create(unchecked((int)0x8A150011), "Blender güncellenemedi", ItemState.Failed), Tuple.Create(unchecked((int)0x8A150109), "Blender güncellendi", ItemState.Done)
            })
            {
                FakeTools tools = new FakeTools();
                tools.OnUpdateApp = update => { tools.Fake.Commands.StillRunning = true; throw new CommandStillRunningException("hâlâ sürüyor", false); };
                using (TestWindow window = await Open(tools))
                {
                    window.Window.CommandCheck = TimeSpan.FromMilliseconds(20);
                    window.Click("AppUpdateButton");
                    await window.Idle();
                    Check.That(!window.Shows("RestartPanel") && window.Window.Working, "kurulum sürerken yeniden başlatma önerilmez");
                    Check.That(window.Enabled("AppRefresh"), "başarısız turdan sonra Yenile açık");
                    tools.Fake.Commands.Late = new LateResult { Program = "winget.exe", Code = end.Item1 };
                    tools.Fake.Commands.StillRunning = false;
                    await window.Until(() => window.Text("TaskTitle") == end.Item2, "sonuç yazılmadı: " + window.Text("TaskTitle"));
                    Check.Equal(end.Item3, Items(window)[0].State);
                    Check.Equal(end.Item1 == unchecked((int)0x8A150109), window.Shows("RestartPanel"));
                    Check.That(window.Settings.History[0].Failed == (end.Item3 == ItemState.Failed), "geçmişe gerçek sonuç yazılır");
                }
            }
        }

        [Test]
        public static async Task Unchecked_programs_are_not_called_checked()
        {
            FakeTools tools = new FakeTools { NothingToClean = true, AppUpdatesFail = "winget yok" };
            tools.Junk.Clear();
            tools.ReadPerformance().Startup.Clear();
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { Empty = true }, tools))
            {
                window.Click("FullButton");
                await window.Idle();
                Check.Contains("Programların yeni sürümlerine bakılamadı", window.Text("Detail"));
                tools.AppUpdatesFail = null;
                window.Click("FullButton");
                await window.Idle();
                Check.Contains("Sürücüler, cihazlar, programlar", window.Text("Detail"));
                Check.Equal("Yeni sürüm yok", window.Text("HomeApps"));
            }
        }
    }
}
