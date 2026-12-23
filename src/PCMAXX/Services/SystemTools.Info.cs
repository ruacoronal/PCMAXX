using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PCMAXX
{
    // Sistem bilgisi: bilgisayarın parçaları
    public partial class SystemTools
    {
        private const string Cimv2 = @"root\cimv2", MonitorScope = @"root\wmi", StorageScope = @"root\Microsoft\Windows\Storage";

        public virtual List<InfoSection> ReadSystemInfo()
        {
            List<Record> cards = Ask("SELECT Name, PNPDeviceID, AdapterRAM, DriverVersion, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController");
            Record bios = Ask("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate, SerialNumber FROM Win32_BIOS").FirstOrDefault() ?? new Record();
            List<InfoSection> sections = new List<InfoSection> { ReadComputer(bios), ReadWindows(), ReadProcessor(), ReadBoard(), ReadBios(bios), ReadMemory() };
            sections.AddRange(cards.Where(c => c.Text("PNPDeviceID").StartsWith("PCI", StringComparison.OrdinalIgnoreCase)).Select(ReadCard));    // Sanal kartlar hariç
            sections.Add(ReadMonitors(cards));
            InfoSection disks = new InfoSection("storage", Lang.T("Diskler"));
            foreach (Record disk in ReadPhysicalDisks())
            {
                disks.Add(disk.Text("FriendlyName"), string.Join("  ·  ", new[] { DiskType(disk), Format.Bytes(disk.Number("Size")) }.Where(t => t != "")));
                disks.Add(disk.Text("FriendlyName") + ", " + Lang.T("seri numarası"), Known(disk.Text("SerialNumber")), true);
            }
            sections.Add(disks);
            foreach (InfoSection section in sections.Where(s => s.Fields.Count == 0)) section.Add(Lang.T("Bilgi"), Lang.T("Okunamadı"));
            return sections;
        }

        private List<Record> Ask(string query) { return platform.Records.Query(Cimv2, query); }

        // Kimi üreticiler alanları doldurmadan bırakır.
        internal static string Known(string value)
        {
            string text = (value ?? "").Trim();
            string[] empty = { "to be filled by o.e.m.", "default string", "system product name", "system manufacturer", "system serial number", "not applicable", "not specified", "none", "unknown", "o.e.m.", "n/a", "0", "x.x" };
            return empty.Contains(text.ToLowerInvariant()) || Regex.IsMatch(text, "^[0.]+$") ? "" : text;
        }

        private InfoSection ReadComputer(Record bios)
        {
            Record system = Ask("SELECT Manufacturer, Model, PCSystemType FROM Win32_ComputerSystem").FirstOrDefault() ?? new Record();
            long type = system.Number("PCSystemType");
            return new InfoSection("laptop", Lang.T("Bilgisayar")).Add(Lang.T("Üretici"), Known(system.Text("Manufacturer"))).Add(Lang.T("Model"), Known(system.Text("Model")))
                .Add(Lang.T("Tür"), type == 2 ? Lang.T("Taşınabilir") : type == 1 ? Lang.T("Masaüstü") : "").Add(Lang.T("Seri numarası"), Known(bios.Text("SerialNumber")), true);
        }

        private InfoSection ReadWindows()
        {
            Record system = Ask("SELECT Caption, BuildNumber, InstallDate, OSArchitecture FROM Win32_OperatingSystem").FirstOrDefault() ?? new Record();
            const string key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            string build = system.Text("BuildNumber");
            object revision = build == "" ? null : Registry.GetValue(key, "UBR", null);
            return new InfoSection("system", "Windows").Add(Lang.T("Sürüm"), (system.Text("Caption").Replace("Microsoft ", "") + " " + (build == "" ? "" : Registry.GetValue(key, "DisplayVersion", null) as string)).Trim())
                .Add(Lang.T("Yapı"), build + (revision is int ? "." + revision : "")).Add(Lang.T("Mimari"), system.Text("OSArchitecture")).Add(Lang.T("Kurulduğu tarih"), Format.Date(system.Date("InstallDate")));
        }

        private InfoSection ReadProcessor()
        {
            InfoSection section = new InfoSection("processor", Lang.T("İşlemci"));
            foreach (Record processor in Ask("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, L3CacheSize, SocketDesignation FROM Win32_Processor"))
            {
                section.Add(Lang.T("Model"), Regex.Replace(processor.Text("Name"), @"\s+", " "));
                if (processor.Number("NumberOfCores") > 0) section.Add(Lang.T("Çekirdek"), Lang.T("{0} çekirdek, {1} iş parçacığı", processor.Number("NumberOfCores"), processor.Number("NumberOfLogicalProcessors")));
                if (processor.Number("MaxClockSpeed") > 0) section.Add(Lang.T("Temel hız"), (processor.Number("MaxClockSpeed") / 1000.0).ToString("0.0#", Lang.Culture) + " GHz");
                section.Add(Lang.T("L3 önbellek"), Format.Bytes(processor.Number("L3CacheSize") * 1024));
                section.Add(Lang.T("Soket"), Known(processor.Text("SocketDesignation")));
            }
            return section;
        }

        private InfoSection ReadBoard()
        {
            Record board = Ask("SELECT Manufacturer, Product, Version, SerialNumber FROM Win32_BaseBoard").FirstOrDefault() ?? new Record();
            return new InfoSection("component", Lang.T("Anakart")).Add(Lang.T("Üretici"), Known(board.Text("Manufacturer"))).Add(Lang.T("Model"), Known(board.Text("Product")))
                .Add(Lang.T("Sürüm"), Known(board.Text("Version"))).Add(Lang.T("Seri numarası"), Known(board.Text("SerialNumber")), true);
        }

        private static InfoSection ReadBios(Record bios)
        {
            object secure = bios.Text("SMBIOSBIOSVersion") == "" ? null : Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled", null);
            return new InfoSection("firmware", "BIOS").Add(Lang.T("Üretici"), Known(bios.Text("Manufacturer"))).Add(Lang.T("Sürüm"), Known(bios.Text("SMBIOSBIOSVersion")))
                .Add(Lang.T("Tarih"), Format.Date(bios.Date("ReleaseDate"))).Add(Lang.T("Güvenli Önyükleme"), secure is int ? ((int)secure == 1 ? Lang.T("Açık") : Lang.T("Kapalı")) : "");
        }

        private InfoSection ReadMemory()
        {
            InfoSection section = new InfoSection("ram", Lang.T("Bellek"));
            List<Record> modules = Ask("SELECT DeviceLocator, Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType, Manufacturer, PartNumber, SerialNumber FROM Win32_PhysicalMemory");
            if (modules.Count == 0) return section;
            section.Add(Lang.T("Toplam"), Format.Bytes(modules.Sum(m => m.Number("Capacity"))));
            // Use = 3: ana bellek. Anakart lehimli belleği de yuva olarak bildirebilir.
            long slots = Ask("SELECT MemoryDevices, Use FROM Win32_PhysicalMemoryArray").Where(a => a.Number("Use") == 3).Sum(a => a.Number("MemoryDevices"));
            if (slots >= modules.Count)
                section.Add(Lang.T("Yuvalar"), slots == modules.Count ? Lang.T("{0} yuvanın hepsi dolu", slots) : Lang.T("{0} yuvanın {1} tanesi boş", slots, slots - modules.Count));
            foreach (Record module in modules)
            {
                long speed = module.Number("ConfiguredClockSpeed") > 0 ? module.Number("ConfiguredClockSpeed") : module.Number("Speed");
                string place = module.Text("DeviceLocator") == "" ? Lang.T("Modül") : module.Text("DeviceLocator");
                section.Add(place, string.Join("  ·  ", new[]
                {
                    Format.Bytes(module.Number("Capacity")), MemoryType(module.Number("SMBIOSMemoryType")), speed > 0 ? speed + " MT/s" : "", (Known(module.Text("Manufacturer")) + " " + Known(module.Text("PartNumber"))).Trim()
                }.Where(t => t != "")));
                section.Add(place + ", " + Lang.T("seri numarası"), Known(module.Text("SerialNumber")), true);
            }
            return section;
        }

        internal static string MemoryType(long type)
        {
            switch (type)
            {
                case 20: return "DDR";
                case 21: return "DDR2";
                case 24: return "DDR3";
                case 26: return "DDR4";
                case 29: return "LPDDR3";
                case 30: return "LPDDR4";
                case 34: return "DDR5";
                case 35: return "LPDDR5";
                default: return "";
            }
        }

        private static InfoSection ReadCard(Record card)
        {
            // AdapterRAM 32 bitliktir, 4 GB'tan büyük bellekleri olduğundan küçük gösterir.
            long memory = CardMemory(card.Text("PNPDeviceID"));
            if (memory == 0 && card.Number("AdapterRAM") < 4000000000L) memory = card.Number("AdapterRAM");
            return new InfoSection("graphics", Lang.T("Ekran kartı")).Add(Lang.T("Model"), card.Text("Name")).Add(Lang.T("Bellek"), Format.Bytes(memory)).Add(Lang.T("Sürücü sürümü"), card.Text("DriverVersion"));
        }

        private static long CardMemory(string deviceId)
        {
            const string control = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\";
            try
            {
                string driver = Registry.GetValue(control + @"Enum\" + deviceId, "Driver", null) as string;
                object size = driver == null ? null : Registry.GetValue(control + @"Control\Class\" + driver, "HardwareInformation.qwMemorySize", null);
                return size is long ? (long)size : 0;
            }
            catch (System.Security.SecurityException) { return 0; }
            catch (System.IO.IOException) { return 0; }
        }

        private InfoSection ReadMonitors(List<Record> cards)
        {
            InfoSection section = new InfoSection("monitor", Lang.T("Ekranlar"));
            List<Record> sizes = platform.Records.Query(MonitorScope, "SELECT InstanceName, MaxHorizontalImageSize, MaxVerticalImageSize FROM WmiMonitorBasicDisplayParams");
            foreach (Record monitor in platform.Records.Query(MonitorScope, "SELECT InstanceName, UserFriendlyName, ManufacturerName, YearOfManufacture, SerialNumberID FROM WmiMonitorID"))
            {
                Record size = sizes.FirstOrDefault(s => s.Text("InstanceName") == monitor.Text("InstanceName")) ?? new Record();
                double inches = Math.Sqrt(Math.Pow(size.Number("MaxHorizontalImageSize"), 2) + Math.Pow(size.Number("MaxVerticalImageSize"), 2)) / 2.54;
                string name = monitor.Characters("UserFriendlyName");
                if (name == "") name = Lang.T("Ekran ({0})", monitor.Characters("ManufacturerName") == "" ? "?" : monitor.Characters("ManufacturerName"));    // Dizüstülerin kendi ekranı ad bildirmez
                section.Add(name, string.Join("  ·  ", new[]
                {
                    inches > 1 ? Lang.T("yaklaşık {0} inç", inches.ToString("0.#", Lang.Culture)) : "", monitor.Number("YearOfManufacture") > 1990 ? Lang.T("{0} üretimi", monitor.Number("YearOfManufacture").ToString(CultureInfo.InvariantCulture)) : ""
                }.Where(t => t != "")));
                section.Add(name + ", " + Lang.T("seri numarası"), Known(monitor.Characters("SerialNumberID")), true);
            }
            foreach (Record card in cards.Where(c => c.Number("CurrentHorizontalResolution") > 0))
                section.Add(Lang.T("Çözünürlük"), card.Number("CurrentHorizontalResolution") + " × " + card.Number("CurrentVerticalResolution") + (card.Number("CurrentRefreshRate") > 1 ? ", " + card.Number("CurrentRefreshRate") + " Hz" : ""));
            return section;
        }

        // Panoya kopyalanan düz metin
        public static string InfoText(IEnumerable<InfoSection> sections)
        {
            StringBuilder text = new StringBuilder();
            foreach (InfoSection section in sections)
            {
                text.AppendLine(section.Title);
                foreach (InfoField field in section.Fields) text.AppendLine("  " + field.Name + ": " + field.Value);
                text.AppendLine();
            }
            return text.ToString().TrimEnd() + Environment.NewLine;
        }
    }
}
