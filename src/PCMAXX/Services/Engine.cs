using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PCMAXX
{
    // Sürücülerin okunması, güncellenmesi ve yedeklenmesi.
    // Buradaki yöntemler uzun sürebilir; arayüz onları arka planda çağırır.
    public partial class Engine
    {
        private readonly Platform platform;

        public Engine() : this(new Platform()) { }
        public Engine(Platform platform) { this.platform = platform; }

        // onDevice, okunan her cihazın adıyla çağrılır.
        public virtual Inventory ReadInventory(Action<string> onDevice)
        {
            Inventory inventory = new Inventory();
            Dictionary<string, string> services = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (ManagementBaseObject device in Wmi.Query(
                "SELECT DeviceID, Name, HardwareID, CompatibleID, ConfigManagerErrorCode, PNPClass, Service FROM Win32_PnPEntity"))
            {
                string id = device["DeviceID"] as string;
                if (id == null) continue;
                string deviceName = device["Name"] as string;
                inventory.DeviceCount++;
                services[id] = device["Service"] as string ?? "";
                if (!string.IsNullOrEmpty(deviceName)) onDevice(deviceName);
                string[] hardwareIds = device["HardwareID"] as string[] ?? new string[0];
                string[] compatibleIds = device["CompatibleID"] as string[] ?? new string[0];
                foreach (string hardwareId in hardwareIds.Concat(compatibleIds))
                    if (!inventory.DeviceByHardwareId.ContainsKey(hardwareId))
                        inventory.DeviceByHardwareId[hardwareId] = id;

                uint code = Convert.ToUInt32(device["ConfigManagerErrorCode"] ?? 0u, CultureInfo.InvariantCulture);
                if (code != 0)
                    inventory.Problems.Add(new ProblemItem
                    {
                        Name = deviceName ?? Lang.T("Bilinmeyen cihaz"),
                        Explanation = ExplainProblem(code),
                        HardwareId = hardwareIds.FirstOrDefault() ?? id,
                        DeviceId = id,
                        DeviceClass = device["PNPClass"] as string ?? "",
                        Code = code
                    });
            }

            foreach (ManagementBaseObject driver in Wmi.Query(
                "SELECT DeviceID, DeviceName, DriverProviderName, DriverVersion, DeviceClass, InfName, IsSigned, Signer, HardWareID FROM Win32_PnPSignedDriver"))
            {
                string version = driver["DriverVersion"] as string;
                string name = driver["DeviceName"] as string;
                if (string.IsNullOrEmpty(version) || string.IsNullOrEmpty(name)) continue;
                string service;
                if (!services.TryGetValue(driver["DeviceID"] as string ?? "", out service)) service = "";
                inventory.Drivers.Add(new DriverItem
                {
                    Service = service,
                    Name = name,
                    Provider = driver["DriverProviderName"] as string ?? "",
                    Version = version,
                    Date = ReadDriverDate(driver["DeviceID"] as string ?? ""),
                    Category = Format.Category(driver["DeviceClass"] as string),
                    DeviceId = driver["DeviceID"] as string ?? "",
                    DeviceClass = driver["DeviceClass"] as string ?? "",
                    Inf = driver["InfName"] as string ?? "",
                    Signer = Equals(driver["IsSigned"], true) ? driver["Signer"] as string ?? Lang.T("İmzalı") : "",
                    HardwareId = driver["HardWareID"] as string ?? ""
                });
            }
            inventory.Drivers.Sort((a, b) => string.Compare(a.Name, b.Name, true, Lang.Culture));
            return inventory;
        }

        public virtual HardwareInfo ReadHardware()
        {
            HardwareInfo info = new HardwareInfo();
            foreach (ManagementBaseObject system in Wmi.Query("SELECT Caption, BuildNumber FROM Win32_OperatingSystem"))
                info.System = ((string)system["Caption"] ?? "Windows").Replace("Microsoft ", "").Trim() + " (" + system["BuildNumber"] + ")";
            foreach (ManagementBaseObject processor in Wmi.Query("SELECT Name FROM Win32_Processor"))
                info.Processor = CleanName(processor["Name"] as string);

            List<string> cards = new List<string>();
            foreach (ManagementBaseObject card in Wmi.Query("SELECT Name, PNPDeviceID FROM Win32_VideoController"))
                if (((string)card["PNPDeviceID"] ?? "").StartsWith("PCI", StringComparison.OrdinalIgnoreCase))    // Sanal kartlar hariç
                    cards.Add(CleanName(card["Name"] as string));
            // Harici kart varsa önce o yazılır; Intel kartı çoğunlukla işlemcinin içindekidir.
            if (cards.Count > 0) info.Graphics = string.Join(" + ", cards.OrderBy(c => c.StartsWith("Intel", StringComparison.Ordinal)));

            ulong memory = 0;
            foreach (ManagementBaseObject module in Wmi.Query("SELECT Capacity FROM Win32_PhysicalMemory"))
                memory += Convert.ToUInt64(module["Capacity"] ?? 0UL, CultureInfo.InvariantCulture);
            if (memory > 0) info.Memory = memory / (1024UL * 1024 * 1024) + " GB";
            return info;
        }

        private static string CleanName(string name)
        {
            string clean = Regex.Replace(name ?? "", @"\((R|TM|C)\)|\bCPU\b|@.*$", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return Regex.Replace(clean, @"\s+", " ").Trim();
        }

        // Tarih kayıt defterinden okunur. Win32_PnPSignedDriver.DriverDate, gün/ay
        // sıralı dillerde (Türkçe gibi) günü ve ayı yer değiştirmiş verebiliyor.
        private static DateTime? ReadDriverDate(string deviceId)
        {
            const string control = @"SYSTEM\CurrentControlSet\";
            try
            {
                using (RegistryKey device = Registry.LocalMachine.OpenSubKey(control + @"Enum\" + deviceId))
                {
                    string driver = device == null ? null : device.GetValue("Driver") as string;
                    if (driver == null) return null;
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(control + @"Control\Class\" + driver))
                    {
                        byte[] data = key == null ? null : key.GetValue("DriverDateData") as byte[];
                        if (data == null || data.Length != 8) return null;
                        return DateTime.FromFileTimeUtc(BitConverter.ToInt64(data, 0)).Date;
                    }
                }
            }
            catch (System.Security.SecurityException) { return null; }
            catch (ArgumentOutOfRangeException) { return null; }    // Bozuk tarih değeri
        }

        private static string ExplainProblem(uint code)
        {
            string text;
            switch (code)
            {
                case 1: text = Lang.T("Yapılandırması eksik"); break;
                case 10: text = Lang.T("Başlatılamıyor"); break;
                case 14: text = Lang.T("Bilgisayarın yeniden başlatılmasını bekliyor"); break;
                case 18: text = Lang.T("Sürücüsünün yeniden kurulması gerekiyor"); break;
                case 22: text = Lang.T("Devre dışı bırakılmış"); break;
                case 28: text = Lang.T("Sürücüsü kurulu değil"); break;
                case 31:
                case 39: text = Lang.T("Sürücüsü yüklenemiyor"); break;
                case 43: text = Lang.T("Cihaz hata bildirdi ve durduruldu"); break;
                case 45: text = Lang.T("Şu an bağlı değil"); break;
                case 52: text = Lang.T("Sürücüsünün imzası doğrulanamıyor"); break;
                default: text = Lang.T("Windows bir sorun bildiriyor"); break;
            }
            return Lang.T("{0} (Kod {1})", text, code);
        }
    }
}
