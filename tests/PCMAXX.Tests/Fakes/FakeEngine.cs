using System;
using System.Collections.Generic;
using System.Threading;

namespace PCMAXX.Tests
{
    // Windows Update ve sürücülerin yerine geçer: hiçbir şey kurmaz.
    public sealed class FakeEngine : Engine
    {
        public const string Graphics = "NVIDIA GeForce RTX 4070", Wifi = "Intel(R) Wi-Fi 6E AX211 160MHz", Audio = "Realtek Audio";

        public int Pace = 1;                 // Ekran görüntülerinde işler gerçekteki gibi uzun sürer
        public bool AllGood;                 // Kapalıyken Intel güncellemesi kurulamaz
        public bool Empty;                   // Güncelleme ve sorunlu cihaz yok
        public bool SearchFails, ReadFails, RestoreFails, NeedsReboot, WifiDisabled;
        public bool RestoreStops;            // Yükleme sırasında bir komut takılır
        public bool FirmwareDriver;          // Kurulu sürücüler arasında bir aygıt yazılımı da var
        public Action OnRestore;             // Yedek yüklenirken
        public Action OnSearch;              // Windows Update aranırken
        public Action<UpdateItem> OnInstall; // İndirme başlamadan hemen önce
        public int RestorePoints;
        public string Restored;
        public readonly List<string> Installed = new List<string>();

        public FakeEngine() : base(FakePlatform.WithoutDisk().Platform) { }

        private void Work(int milliseconds)
        {
            Thread.Sleep(milliseconds * Pace);
        }

        public override Inventory ReadInventory(Action<string> onDevice)
        {
            Inventory inventory = new Inventory();
            foreach (string name in new[] { "13th Gen Intel(R) Core(TM) i7-13700H", Graphics, Audio, Wifi, (Lang.IsEnglish ? "USB Root Hub" : "USB Kök Hub"), (Lang.IsEnglish ? "HID-compliant mouse" : "HID Uyumlu Fare") })
            {
                Work(2);
                inventory.DeviceCount++;
                onDevice(name);
            }
            if (ReadFails) throw new UserException("Cihazlar okunamadı.");
            inventory.Drivers.Add(new DriverItem { Name = "INTEL Wi-Fi", Provider = "Intel", Version = "23.1.0.1", Date = new DateTime(2025, 1, 1), Category = "Ağ", DeviceId = "NET", DeviceClass = "Net", Inf = "oem27.inf", Signer = "Microsoft Windows Hardware Compatibility Publisher", HardwareId = "PCI\\VEN_8086&DEV_51F0" });
            inventory.Drivers.Add(new DriverItem { Name = Graphics, Provider = "NVIDIA", Version = "32.0.15.6094", Date = new DateTime(2025, 1, 10), Category = "Ekran kartı", DeviceId = "GPU", Service = "nvlddmkm", DeviceClass = "Display", Inf = "oem11.inf", Signer = "Microsoft Windows Hardware Compatibility Publisher", HardwareId = "PCI\\VEN_10DE&DEV_2786" });
            inventory.Drivers.Add(new DriverItem { Name = Audio, Provider = "Realtek", Version = "6.0.9700.1", Date = new DateTime(2026, 6, 1), Category = "Ses", DeviceId = "AUDIO" });
            inventory.Drivers.Add(new DriverItem { Name = "Disk", Provider = "Microsoft", Version = "10.0", Category = "Depolama", DeviceId = "DISK" });
            if (FirmwareDriver) inventory.Drivers.Add(new DriverItem { Name = "Sistem Aygıt Yazılımı", Provider = "Lenovo", Version = "1.21", Date = new DateTime(2025, 1, 1), Category = "Aygıt yazılımı", DeviceId = "UEFI\\RES_1", DeviceClass = "Firmware", Inf = "oem50.inf" });
            inventory.DeviceByHardwareId["PCI\\VEN_10DE&DEV_2786"] = "GPU";
            inventory.DeviceByHardwareId["HDAUDIO\\REALTEK"] = "AUDIO";
            inventory.DeviceByHardwareId["PCI\\VEN_8086&DEV_51F0"] = "NET";
            if (!Empty) inventory.Problems.Add(new ProblemItem { Name = (Lang.IsEnglish ? "SM Bus Controller" : "SM Bus Denetleyicisi"), Explanation = Lang.T("{0} (Kod {1})", Lang.T("Sürücüsü kurulu değil"), 28), HardwareId = "PCI\\VEN_8086&DEV_51A3", DeviceId = "PCI\\SMBUS", DeviceClass = "", Code = 28 });
            if (WifiDisabled) inventory.Problems.Add(new ProblemItem { Name = "INTEL Wi-Fi", Explanation = "Devre dışı bırakılmış (Kod 22)", HardwareId = "PCI", DeviceId = "NET", Code = 22 });
            return inventory;
        }

        public int Recorded;                 // Zaman çizelgesine yazılan tarama sayısı
        public bool TimelineFails;

        public override void RecordDrivers(Inventory inventory) { Recorded++; }

        public override DriverTimeline ReadTimeline()
        {
            if (TimelineFails) throw new UserException("Sürücü geçmişi okunamadı.");
            DriverTimeline timeline = new DriverTimeline();
            if (Recorded == 0) return timeline;
            timeline.Last = DateTime.Now.AddMinutes(-3);
            timeline.Previous = DateTime.Now.AddDays(-7);
            timeline.Changes.Add(new DriverChange { Date = DateTime.Today.AddDays(-2).AddHours(14.2), Exact = true, Latest = true, DeviceId = "GPU", Name = Graphics, Provider = "NVIDIA", Category = "Ekran kartı", Old = "32.0.15.5585", New = "32.0.15.6094" });
            timeline.Changes.Add(new DriverChange { Date = DateTime.Today.AddDays(-3).AddHours(9), Latest = true, DeviceId = "AUDIO", Name = Audio, Provider = "Realtek", Category = "Ses", Old = "6.0.9800.1", New = "6.0.9700.1" });
            timeline.Changes.Add(new DriverChange { Date = new DateTime(2026, 9, 14, 11, 30, 0), Exact = true, DeviceId = "NET", Name = "INTEL Wi-Fi", Provider = "Intel", Category = "Ağ", New = "23.1.0.1" });
            return timeline;
        }

        public override HardwareInfo ReadHardware()
        {
            return new HardwareInfo { System = "Windows 11 Pro (26100)", Processor = "13th Gen Intel Core i7-13700H", Graphics = "NVIDIA GeForce RTX 4070 + Intel Iris Xe Graphics", Memory = "32 GB" };
        }

        public override List<UpdateItem> SearchUpdates()
        {
            Work(20);
            if (OnSearch != null) OnSearch();
            if (SearchFails) throw new UserException(ExplainUpdateError(unchecked((int)0x8024402C)));
            if (Empty) return new List<UpdateItem>();
            return new List<UpdateItem>
            {
                new UpdateItem { Name = Graphics, Category = "Ekran kartı", HardwareId = "pci\\ven_10de&dev_2786", NewVersion = "32.0.15.9718", NewDate = new DateTime(2026, 9, 18), Size = 912345678 },
                new UpdateItem { Name = Wifi, Category = "Ağ", HardwareId = "pci\\ven_8086&dev_51f0", NewVersion = "23.120.0.3", NewDate = new DateTime(2026, 5, 4), Size = 42345678 },
                new UpdateItem { Name = Audio, Category = "Ses", HardwareId = "hdaudio\\realtek", NewVersion = "6.0.9600.1", NewDate = new DateTime(2025, 6, 1), Size = 9345678 },
                new UpdateItem { Name = (Lang.IsEnglish ? "System Firmware" : "Sistem Aygıt Yazılımı"), Category = "Aygıt yazılımı", IsFirmware = true, HardwareId = "uefi\\1", NewVersion = "1.22", NewDate = new DateTime(2026, 2, 1), Size = 19345678 },
                new UpdateItem { Name = (Lang.IsEnglish ? "Canon Printer" : "Canon Yazıcı"), Category = "Yazıcı", HardwareId = "usb\\p", NewVersion = "3.1", NewDate = new DateTime(1968, 7, 18), Size = 18458, LicenseText = "Koşullar" }
            };
        }

        public override string CreateRestorePoint()
        {
            Work(5);
            if (RestoreFails) throw new UserException("Geri yükleme noktası oluşturulamadı.");
            RestorePoints++;
            return Lang.T("Geri yükleme noktası oluşturuldu.");
        }

        public override bool Install(UpdateItem item, Action<ItemState> progress)
        {
            progress(ItemState.Downloading);
            if (OnInstall != null) OnInstall(item);
            Work(5);
            progress(ItemState.Installing);
            Work(8);
            if (!AllGood && item.Name == Wifi) throw new UserException("Kurulamadı. " + ExplainUpdateError(unchecked((int)0x80240016)));
            Installed.Add(item.Name);
            return NeedsReboot;
        }

        public override List<HistoryEntry> ReadHistory()
        {
            return new List<HistoryEntry>
            {
                new HistoryEntry { Date = DateTime.Now.AddDays(-1), IconName = "component", Title = "INTEL Driver Update (10.1.49.12)", Detail = Lang.T("Bu programla kuruldu") },
                new HistoryEntry { Date = new DateTime(2026, 11, 3, 9, 5, 0), IconName = "component", Failed = true, Title = "Realtek - MEDIA - 6.0.9600.1", Detail = Lang.T("Windows Update hata bildirdi") + " (0x80240016)." }
            };
        }

        public override List<HistoryEntry> ReadRestorePoints()
        {
            return new List<HistoryEntry> { new HistoryEntry { Date = DateTime.Now.AddDays(-2), Title = "Nokta" } };
        }

        public override RestoreResult Restore(string folder, Action<int, int> progress)
        {
            progress(1, 2);
            Restored = folder;
            if (OnRestore != null) OnRestore();
            RestoreResult result = new RestoreResult { Installed = 1, Kept = 1, Reboot = NeedsReboot };
            if (!AllGood) result.Failed.Add("bozuk.inf (kod 13).");
            if (RestoreStops)
            {
                result.Failed.Add("takılan.inf: hâlâ sürüyor");
                result.Stopped = result.Reboot = true;
                result.Untried = 7;
            }
            return result;
        }

        public override int Backup(string folder)
        {
            Work(10);
            return 54;
        }
    }
}
