using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace PCMAXX.Tests
{
    // Sistem bilgisi, disk sağlığı ve hız testi
    public static class InfoTests
    {
        private static string Value(List<InfoSection> sections, string title, string name)
        {
            InfoField field = sections.Single(s => s.Title == title).Fields.FirstOrDefault(f => f.Name == name);
            return field == null ? null : field.Value;
        }

        [Test]
        public static void The_parts_of_the_computer_are_described()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                FakeRecords r = fake.Records;
                r.Add("Win32_ComputerSystem", "Manufacturer", "LENOVO", "Model", "System Product Name", "PCSystemType", (ushort)2);
                r.Add("Win32_BIOS", "Manufacturer", "AMI", "SMBIOSBIOSVersion", "1.22", "ReleaseDate", "20250507000000.000000+000", "SerialNumber", "PF4GIZLI");
                r.Add("Win32_Processor", "Name", "Intel(R)   Core(TM) i7", "NumberOfCores", 14u, "NumberOfLogicalProcessors", 20u, "MaxClockSpeed", 2400u, "L3CacheSize", 24576u);
                r.Add("Win32_BaseBoard", "Manufacturer", "To Be Filled By O.E.M.", "Product", "B650", "SerialNumber", "0000");
                r.Add("Win32_PhysicalMemory", "DeviceLocator", "DIMM 0", "Capacity", 17179869184UL, "ConfiguredClockSpeed", 5200u, "SMBIOSMemoryType", 34u, "SerialNumber", "9C0FGIZLI");
                r.Add("Win32_PhysicalMemoryArray", "MemoryDevices", (ushort)4, "Use", (ushort)3);
                r.Add("Win32_PhysicalMemoryArray", "MemoryDevices", (ushort)1, "Use", (ushort)5);    // Anakartın kendi belleği
                r.Add("Win32_VideoController", "Name", "RTX 4070", "PNPDeviceID", @"PCI\YOK", "AdapterRAM", 4293918720u, "CurrentHorizontalResolution", 1920u, "CurrentVerticalResolution", 1080u, "CurrentRefreshRate", 144u);
                r.Add("Win32_VideoController", "Name", "Sanal Kart", "PNPDeviceID", @"ROOT\DISPLAY");
                r.Add("WmiMonitorID", "InstanceName", "M1", "ManufacturerName", new ushort[] { 66, 79, 69, 0, 0 }, "YearOfManufacture", (ushort)2023);
                r.Add("WmiMonitorBasicDisplayParams", "InstanceName", "M1", "MaxHorizontalImageSize", (byte)34, "MaxVerticalImageSize", (byte)19);
                r.Add("MSFT_PhysicalDisk", "DeviceId", "0", "FriendlyName", "Samsung", "MediaType", (ushort)4, "BusType", (ushort)17, "Size", 1000204886016UL, "SerialNumber", "S6GIZLI");
                List<InfoSection> info = new SystemTools(fake.Platform).ReadSystemInfo();
                Check.Equal(null, Value(info, "Bilgisayar", "Model"), "üreticinin doldurmadığı alan gösterilmez");
                Check.Equal("Taşınabilir", Value(info, "Bilgisayar", "Tür"));
                Check.Equal("Intel(R) Core(TM) i7", Value(info, "İşlemci", "Model"));
                Check.Equal("14 çekirdek, 20 iş parçacığı", Value(info, "İşlemci", "Çekirdek"));
                Check.Equal(null, Value(info, "Anakart", "Seri numarası"));
                Check.Equal("4 yuvanın 3 tanesi boş", Value(info, "Bellek", "Yuvalar"));
                Check.Contains("DDR5  ·  5200 MT/s", Value(info, "Bellek", "DIMM 0"));
                Check.Equal(null, Value(info, "Ekran kartı", "Bellek"), "4 GB'ta takılan sayı gösterilmez");
                Check.Equal("yaklaşık 15,3 inç  ·  2023 üretimi", Value(info, "Ekranlar", "Ekran (BOE)"));
                Check.Contains("1920 × 1080, 144 Hz", Value(info, "Ekranlar", "Çözünürlük"));
                Check.Equal(1, info.Count(s => s.Title == "Ekran kartı"));

                string hidden = SystemTools.InfoText(info.Select(s => s.Shown(false))) + Report.System(info.Select(s => s.Shown(false)), DateTime.Now);
                Check.That(!hidden.Contains("GIZLI") && hidden.Contains("Gizli"), "seri numaraları istenmeden yazılmaz");
                string open = SystemTools.InfoText(info.Select(s => s.Shown(true)));
                Check.That(open.Contains("PF4GIZLI") && open.Contains("9C0FGIZLI") && open.Contains("S6GIZLI"), "istenirse yazılır");
            }
        }

        [Test]
        public static void Unreadable_parts_are_said_to_be_unreadable()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                List<InfoSection> info = new SystemTools(fake.Platform).ReadSystemInfo();
                Check.Equal("Okunamadı", Value(info, "İşlemci", "Bilgi"));
                Check.That(info.All(s => s.Fields.Count > 0), "boş kart kalmaz");
            }
        }

        [Test]
        public static void Report_text_cannot_inject_markup()
        {
            string html = Report.System(new[] { new InfoSection("disk", "Disk").Add("Ad", "<script>x</script>") }, DateTime.Now);
            Check.That(!html.Contains("<script>"), "değerler kaçırılır");
        }

        // ---------------------------------------------------------- Diskler

        internal static byte[] Health(byte warning = 0, int celsius = 41, byte used = 3, ulong hours = 3248)
        {
            byte[] log = new byte[512];
            log[0] = warning;
            BitConverter.GetBytes((ushort)(celsius + 273)).CopyTo(log, 1);
            log[3] = 100; log[4] = 10; log[5] = used;
            BitConverter.GetBytes(1000UL).CopyTo(log, 48);
            BitConverter.GetBytes(hours).CopyTo(log, 128);
            BitConverter.GetBytes(22UL).CopyTo(log, 144);
            return log;
        }

        private static DiskDetail Read(FakePlatform fake, byte[] health)
        {
            fake.Records.Classes.Clear();
            fake.Records.Add("MSFT_PhysicalDisk", "DeviceId", "0", "FriendlyName", "Samsung", "MediaType", (ushort)4, "BusType", (ushort)17, "Size", 1000UL, "HealthStatus", (ushort)0);
            fake.Disks.Health.Clear();
            if (health != null) fake.Disks.Health[0] = health;
            return new SystemTools(fake.Platform).ReadDiskDetails().Single();
        }

        [Test]
        public static void Nvme_health_is_read_from_the_log()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                DiskDetail disk = Read(fake, Health());
                Check.Equal(DiskState.Healthy, disk.State);
                Check.Equal((int?)41, disk.Temperature);
                Check.Equal((long?)3248, disk.Hours);
                Check.Equal((long?)512000000, disk.Written);
                Check.Contains("%97", disk.Fields.Single(f => f.Name == "Kalan ömür").Value);
                Check.Equal(DiskState.Healthy, Read(fake, Health(0x02, 82)).State);
                Check.Contains("ısındığını", Read(fake, Health(0x02, 82)).Note);
                Check.Equal(DiskState.Warning, Read(fake, Health(0x01)).State);
                Check.Equal(DiskState.Failing, Read(fake, Health(0x04)).State);
                Check.Equal(DiskState.Failing, Read(fake, Health(0x08)).State);
                DiskDetail worn = Read(fake, Health(used: 130, hours: ulong.MaxValue));
                Check.Contains("%0", worn.Fields.Single(f => f.Name == "Kalan ömür").Value);
                Check.Equal((long?)long.MaxValue, worn.Hours);
                Check.Equal((int?)null, Read(fake, Health(celsius: -273)).Temperature);
            }
        }

        [Test]
        public static void Other_disks_use_the_windows_counters()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Check.Contains("okunamadı", Read(fake, null).Note);
                fake.Records.Add("MSFT_StorageReliabilityCounter", "DeviceId", "0", "Temperature", (byte)38, "Wear", (byte)7, "ReadErrorsUncorrected", 2UL);
                DiskDetail disk = new SystemTools(fake.Platform).ReadDiskDetails().Single();
                Check.That(disk.Temperature == 38 && disk.Used == 7 && disk.Errors == 2 && disk.Hours == null && disk.Note == "", "yalnızca bildirilenler gösterilir");
            }
        }

        // -------------------------------------------------------- Hız testi

        private const long Small = 16 * 1024 * 1024;

        [Test]
        public static void The_speed_test_removes_its_file()
        {
            using (TestFolder folder = new TestFolder())
            {
                string kept = folder.Write("ayarlar.xml");
                folder.Write(SpeedTest.FileName, "elektrik kesilince kalan");
                double last = 0;
                SpeedResult result = SpeedTest.Run(folder.Path, Small, v => { Check.That(v >= last && v <= 1, "ilerleme geri gitmez"); last = v; }, CancellationToken.None);
                Check.That(result.Write > 0 && result.Read > 0 && result.Random > 0 && last == 1, "ölçüldü");
                Check.Sequence(Directory.GetFiles(folder.Path), kept);
            }
        }

        [Test]
        public static void A_cancelled_speed_test_leaves_nothing()
        {
            using (TestFolder folder = new TestFolder())
            {
                double last = 0;
                foreach (double when in new[] { 0.2, 0.6, 0.8 })
                {
                    CancellationTokenSource cancel = new CancellationTokenSource();
                    Check.Throws<OperationCanceledException>(() => SpeedTest.Run(folder.Path, Small, v => { last = v; if (v >= when) cancel.Cancel(); }, cancel.Token));
                    Check.That(last < when + 0.25, "bir sonraki adımda durur: " + last);
                    Check.Equal(0, Directory.GetFiles(folder.Path).Length);
                }
            }
        }

        [Test]
        public static void The_speed_test_needs_free_space()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Disks.Free = SpeedTest.Size + SpeedTest.Reserve - 1;
                Check.Contains("5 GB", Check.Throws<UserException>(() => new SystemTools(fake.Platform).TestSpeed(delegate { }, CancellationToken.None)).Message);
                Check.That(!Directory.Exists(fake.Disk.At(@"Kullanıcı\Local\PCMAXX")), "hiçbir şey yazılmaz");
                fake.Disk.Write(@"Kullanıcı\Local\PCMAXX\" + SpeedTest.FileName);
                new SystemTools(fake.Platform).ReadDiskDetails();
                Check.Equal(0, Directory.GetFiles(fake.Disk.At(@"Kullanıcı\Local\PCMAXX")).Length, "ani kapanmadan kalan dosya sayfa açılınca silinir");
            }
        }
    }
}
