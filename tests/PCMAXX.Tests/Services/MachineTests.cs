using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PCMAXX.Tests
{
    // Gerçek Windows'u okur, hiçbir şeyi değiştirmez. Yalnızca --machine ile çalışır; sonuçlar
    // bilgisayara göre değiştiği için sayılar yazdırılır, yalnızca okumanın yapılabildiği denetlenir.
    public static class MachineTests
    {
        private static void Print(string text)
        {
            Console.WriteLine("            " + text);
        }

        [Test(Machine = true)]
        public static async Task Drivers_can_be_read()
        {
            Inventory inventory = await Task.Run(() => new Engine().ReadInventory(delegate { }));
            Print(inventory.Drivers.Count + " sürücü, " + inventory.Problems.Count + " sorunlu cihaz");
            Check.That(inventory.Drivers.Count > 0, "sürücü okunamadı");
        }

        [Test(Machine = true)]
        public static async Task Installed_apps_can_be_read()
        {
            List<InstalledApp> apps = await Task.Run(() => new SystemTools().ReadApps());
            int missing = 0;
            foreach (InstalledApp app in apps)
            {
                Tuple<string, string> command = SystemTools.ParseUninstall(app.Command);
                if (!System.IO.File.Exists(command.Item1)) { missing++; Print("kaldırıcı yok: " + app.Command); }
            }
            Print(apps.Count + " program, " + apps.Count(a => a.Size > 0) + " tanesi boyut bildiriyor, " + missing + " kaldırıcı bulunamadı");
            Check.That(apps.Count > 0 && missing < apps.Count / 2, "programlar okunamadı");
        }

        [Test(Machine = true)]
        public static async Task Default_apps_can_be_read()
        {
            Stopwatch time = Stopwatch.StartNew();
            List<DefaultType> types = await Task.Run(() => new SystemTools().ReadDefaults());
            foreach (DefaultType type in types)
                Print(type.Id + ": " + type.CurrentName + " / " + string.Join(", ", type.Choices.Select(c => (c.IsCurrent ? "*" : "") + c.Name + (c.Icon == Icons.Get("apps") ? " (simgesiz)" : ""))));
            foreach (string link in types.SelectMany(t => t.Choices).Select(c => c.Link).Distinct()) Print(link);
            Print(time.ElapsedMilliseconds + " ms");
            Check.That(types.Any(t => t.Current != null) && types.Any(t => t.Choices.Any(c => c.IsCurrent)), "varsayılanlar okunamadı");
        }

        [Test(Machine = true)]
        public static async Task Performance_and_battery_can_be_read()
        {
            PerformanceInfo info = await Task.Run(() => new SystemTools().ReadPerformance());
            Print("güç " + info.Power + ", açılışta " + info.Startup.Count + ", boş " + Format.Bytes(info.DiskFree));
            Print(info.Battery == null ? "pil yok" : "pil sağlığı " + info.Battery.Health.ToString("P0") + ", doluluk " + info.Battery.Percent);
            Check.That(info.DiskSize > 0, "disk okunamadı");
        }

        [Test(Machine = true)]
        public static async Task The_system_drive_can_be_analyzed()
        {
            string drive = Environment.SystemDirectory.Substring(0, 3);
            DiskAnalyzer analyzer = new DiskAnalyzer();
            Stopwatch time = Stopwatch.StartNew();
            FolderNode root = await Task.Run(() => analyzer.Analyze(drive, CancellationToken.None));
            System.IO.DriveInfo info = new System.IO.DriveInfo(drive);
            Print(Format.Bytes(root.Size) + " bulundu, diskte dolu " + Format.Bytes(info.TotalSize - info.TotalFreeSpace) + ", " + analyzer.Unreadable + " klasör okunamadı, " + time.ElapsedMilliseconds + " ms");
            Check.That(root.Children.Any(c => c.Name.Equals("Windows", StringComparison.OrdinalIgnoreCase)), "Windows klasörü yok");
        }

        [Test(Machine = true)]
        public static async Task Duplicates_can_be_searched()
        {
            Stopwatch time = Stopwatch.StartNew();
            List<DuplicateGroup> groups = await Task.Run(() => new SystemTools().FindDuplicates(delegate { }, CancellationToken.None));
            Print(groups.Count + " grup, " + Format.Bytes(groups.Sum(g => g.Wasted)) + " fazla kopya, " + time.ElapsedMilliseconds + " ms");
        }

        [Test(Machine = true)]
        public static void The_machine_state_can_be_read()
        {
            WindowsMachine machine = new WindowsMachine();
            Print("yapı " + machine.Build + ", yeniden başlatma " + machine.RestartPending + ", pil " + machine.OnBattery + ", hesap " + machine.Account + ", kullanılan paket " + machine.PackagesInUse().Count);
            Check.That(machine.Build >= 10240 && machine.PackagesInUse().Count > 0, "Windows okunamadı");
            Check.That(machine.Account != AccountMatch.Unknown, "oturumu açan hesap okunamadı");
            Check.Equal((uint?)0, machine.DeviceProblem(@"HTREE\ROOT\0"));
            Check.Equal((uint?)null, machine.DeviceProblem(@"USB\YOK\1"));
            WindowsServices services = new WindowsServices();
            Check.That(services.IsRunning("AudioEndpointBuilder") && !services.IsStopped("AudioEndpointBuilder") && services.RunningDependents("AudioEndpointBuilder").Count > 0, "hizmet durumu okunamadı");
        }

        // Görev kurulmaz: Windows'a yalnızca tanımın geçerli olup olmadığı sorulur.
        [Test(Machine = true)]
        public static void Windows_accepts_the_task_definition()
        {
            WindowsTasks tasks = new WindowsTasks();
            tasks.Validate("PCMAXX.Tests", SystemTools.TaskXml(ScanSchedule.Daily, @"C:\Program Files\PCMAXX\PCMAXX.exe", DateTime.Today));
            tasks.Validate("PCMAXX.Tests", SystemTools.TaskXml(ScanSchedule.Weekly, @"C:\Program Files\PCMAXX\PCMAXX.exe", DateTime.Today, true));
            Check.Throws<UserException>(() => tasks.Validate("PCMAXX.Tests", "<Task/>"));
            tasks.Delete("PCMAXX.Tests " + Guid.NewGuid());    // Olmayan görev hata vermez
        }

        [Test(Machine = true)]
        public static async Task System_and_disk_information_can_be_read()
        {
            Stopwatch time = Stopwatch.StartNew();
            List<InfoSection> info = await Task.Run(() => new SystemTools().ReadSystemInfo());
            Print(string.Join(", ", info.Select(s => s.Title + " " + s.Fields.Count)) + ", " + time.ElapsedMilliseconds + " ms");
            Check.That(info.Count(s => s.Fields.All(f => f.Value != "Okunamadı")) >= 7, "sistem bilgisi okunamadı");
            time.Restart();
            foreach (DiskDetail disk in await Task.Run(() => new SystemTools().ReadDiskDetails()))
                Print(disk.Detail + ": " + disk.StateText + ", " + string.Join(", ", disk.Fields.Take(3).Select(f => f.Name + " " + f.Value)) + " " + disk.Note);
            Print("diskler " + time.ElapsedMilliseconds + " ms");
        }

        // Çizelge gerçek sürücülerle, ama testin kendi klasörüne yazılır.
        [Test(Machine = true)]
        public static async Task Crashes_and_driver_changes_can_be_read()
        {
            bool dumps = false;
            Stopwatch time = Stopwatch.StartNew();
            List<CrashItem> crashes = await Task.Run(() => new SystemTools().ReadCrashes(out dumps));
            Print(crashes.Count + " çökme, dökümler " + (dumps ? "okundu" : "okunamadı") + ", " + time.ElapsedMilliseconds + " ms");
            foreach (CrashItem crash in crashes.Take(5)) Print(crash.Date + " " + crash.Title);
            using (TestFolder folder = new TestFolder())
            {
                Engine engine = new Engine(new Platform { DriverLog = new DriverLog(folder.At(DriverLog.FileName)) });
                Inventory inventory = await Task.Run(() => engine.ReadInventory(delegate { }));
                time.Restart();
                engine.RecordDrivers(inventory);
                long first = time.ElapsedMilliseconds;
                time.Restart();
                engine.RecordDrivers(inventory);
                Print("ilk kayıt " + first + " ms, sonraki " + time.ElapsedMilliseconds + " ms, günlükten " + engine.ReadTimeline().Changes.Count + " eski değişiklik");
                foreach (DriverChange change in engine.ReadTimeline().Changes.Take(5)) Print(change.Date + " " + change.Title + ": " + change.Detail);
                Check.That(engine.ReadTimeline().Changes.All(c => !c.Latest), "değişmeyen sürücü değişmiş görünmez");
            }
        }

        [Test(Machine = true)]
        public static async Task Startup_tasks_and_services_can_be_read()
        {
            Stopwatch time = Stopwatch.StartNew();
            List<StartupItem> tasks = await Task.Run(() => new SystemTools().ReadStartupTasks()), services;
            Print("görevler " + time.ElapsedMilliseconds + " ms");
            services = await Task.Run(() => new SystemTools().ReadStartupServices());
            foreach (StartupItem item in tasks.Concat(services)) Print(item.Kind + (item.Enabled ? " " : " (kapalı) ") + (item.Locked ? "[kilitli] " : "") + item.Name + "  -  " + item.Detail);
            Print(time.ElapsedMilliseconds + " ms");
            Check.That(services.Count > 0, "hizmetler okunamadı");
        }

        [Test(Machine = true)]
        public static async Task The_network_can_be_tested()
        {
            SystemTools tools = new SystemTools();
            NetworkResult result = await Task.Run(() => tools.TestConnection(delegate { }, CancellationToken.None));
            Print(string.Join(", ", result.Steps.Select(s => s.Name + " " + s.State)) + ": " + result.Summary);
            Stopwatch time = Stopwatch.StartNew();
            foreach (DnsServer server in await Task.Run(() => tools.CompareDns(delegate { }, CancellationToken.None))) Print(server.Name + " " + server.TimeText);
            Print("karşılaştırma " + time.ElapsedMilliseconds + " ms");
            time.Restart();
            List<ProgramConnections> programs = await Task.Run(() => tools.ReadConnections());
            Print(programs.Count + " program, " + programs.Sum(p => p.Connections.Count) + " bağlantı, " + time.ElapsedMilliseconds + " ms, tam ekran " + new WindowsMachine().FullScreen);
        }

        // Gerçek denetimler; ayarlar ve çizelge testin kendi klasörüne yazılır, bildirim gösterilmez.
        [Test(Machine = true)]
        public static async Task The_scheduled_scan_runs_for_real()
        {
            using (TestFolder folder = new TestFolder())
            {
                Platform platform = new Platform { DriverLog = new DriverLog(folder.At(DriverLog.FileName)) };
                Stopwatch time = Stopwatch.StartNew();
                Notice notice = await Task.Run(() => new Watch(new Engine(platform), new SystemTools(platform), platform, folder.At("ayarlar.xml")).Run());
                Print(notice.Header + ": " + notice.Title + " " + notice.Text + " (" + time.ElapsedMilliseconds + " ms)");
                foreach (Finding finding in notice.Findings) Print(finding.Title + ": " + finding.Text);
                Check.That(!notice.Text.Contains("Bakılamayan"), "denetimlerden biri yapılamadı");
            }
        }

        // Yayındaki sürüm gerçekten indirilir, denetlenir ve testin klasöründeki örnek dosyanın yerine konur. Çalıştırılmaz.
        [Test(Machine = true)]
        public static async Task The_published_version_can_be_installed()
        {
            string json;
            using (System.Net.WebClient client = new System.Net.WebClient())
            {
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                client.Headers["User-Agent"] = "PCMAXX";
                json = await client.DownloadStringTaskAsync("https://api.github.com/repos/ruacoronal/PCMAXX/releases/latest");
            }
            Release release = SelfUpdate.Parse(json);
            Check.That(release != null && release.CanInstall, "yayındaki sürüm indirilebilir değil");
            using (TestFolder folder = new TestFolder())
            {
                string target = folder.Write("PCMAXX.exe", "eski");
                double last = 0;
                Stopwatch time = Stopwatch.StartNew();
                byte[] zip = await Task.Run(() => SelfUpdate.Download(release, value => last = value));
                SelfUpdate.Apply(release, zip, target);
                Print(release.Version + ", " + Format.Bytes(zip.Length) + ", " + time.ElapsedMilliseconds + " ms, dosya sürümü " + FileVersionInfo.GetVersionInfo(target).FileVersion);
                Check.That(last == 1 && System.IO.File.Exists(target + ".eski"), "yer değiştirilmedi");
            }
        }

        [Test(Machine = true)]
        public static async Task Program_updates_can_be_found()
        {
            string path = new WindowsMachine().WingetPath;
            Print(path ?? "winget yok ya da güvenilir değil");
            if (path == null) return;
            Check.That(Signature.IsMicrosoft(path) && !Signature.IsMicrosoft(typeof(SystemTools).Assembly.Location), "imza denetimi");
            Stopwatch time = Stopwatch.StartNew();
            AppUpdateList updates = await Task.Run(() => new SystemTools().FindAppUpdates());
            foreach (AppUpdate update in updates) Print(update.Name + "  " + update.Id + "  " + update.VersionText + (update.Explicit ? "  (ayrıca)" : ""));
            Check.That(!updates.Incomplete, "winget'in tablosu tam okunamadı");
            Print(time.ElapsedMilliseconds + " ms");
        }

        // Kurulu programların hiçbirinin klasörü "kalan" sayılmamalı. Yalnızca okunur.
        [Test(Machine = true)]
        public static async Task Installed_programs_have_no_leftovers()
        {
            SystemTools tools = new SystemTools();
            List<InstalledApp> all = await Task.Run(() => tools.ReadRegisteredApps());
            Print(all.Count + " kayıt, kişisel klasör " + new Folders().Personal.Length);
            Stopwatch time = Stopwatch.StartNew();
            foreach (InstalledApp app in all.Where(a => a.Name != "").Take(60))
            {
                InstalledApp copy = new InstalledApp { Name = app.Name, Publisher = app.Publisher, Folder = app.Folder };    // Kaydı silinmiş gibi, anahtarsız
                List<Leftover> found = await Task.Run(() => tools.FindLeftovers(copy));
                Check.Sequence(found.Select(f => app.Name + ": " + f.Path));
            }
            Print(time.ElapsedMilliseconds + " ms");
        }

        [Test(Machine = true)]
        public static async Task Junk_and_large_files_can_be_found()
        {
            SystemTools tools = new SystemTools();
            List<JunkItem> junk = await Task.Run(() => tools.FindJunk(3));
            List<LargeFile> large = await Task.Run(() => tools.FindLargeFiles());
            string note = "";
            List<CleanItem> old = await Task.Run(() => tools.FindCleanable(out note));
            Check.Equal("", note);
            Print(Format.Bytes(junk.Sum(j => j.Size)) + " artık, " + large.Count + " büyük dosya, " + old.Count + " kopuk cihaz ve eski paket");
        }
    }
}
