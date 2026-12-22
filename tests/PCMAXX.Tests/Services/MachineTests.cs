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
        public static async Task Junk_and_large_files_can_be_found()
        {
            SystemTools tools = new SystemTools();
            List<JunkItem> junk = await Task.Run(() => tools.FindJunk(3));
            List<LargeFile> large = await Task.Run(() => tools.FindLargeFiles());
            List<CleanItem> old = await Task.Run(() => tools.FindCleanable());
            Print(Format.Bytes(junk.Sum(j => j.Size)) + " artık, " + large.Count + " büyük dosya, " + old.Count + " kopuk cihaz ve eski paket");
        }
    }
}
