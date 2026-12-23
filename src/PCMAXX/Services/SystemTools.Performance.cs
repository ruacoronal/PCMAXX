using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;

namespace PCMAXX
{
    // Güç modu, disk ve pil
    public partial class SystemTools
    {
        private static readonly Guid SaverMode = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
        private static readonly Guid PerformanceMode = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

        public virtual PerformanceInfo ReadPerformance()
        {
            PerformanceInfo info = new PerformanceInfo { Power = ReadPower(), Startup = ReadStartup(), Battery = ReadBattery() };
            info.Uptime = TimeSpan.FromSeconds((double)Stopwatch.GetTimestamp() / Stopwatch.Frequency);
            info.Disks = ReadDisks(out info.DiskWarning);
            DriveInfo drive = new DriveInfo(Environment.SystemDirectory.Substring(0, 1));
            info.DiskFree = drive.AvailableFreeSpace;
            info.DiskSize = drive.TotalSize;
            return info;
        }

        private static PowerMode ReadPower()
        {
            try
            {
                Guid mode;
                if (NativeMethods.PowerGetActualOverlayScheme(out mode) != 0) return PowerMode.Unsupported;
                return mode == PerformanceMode ? PowerMode.Performance : mode == SaverMode ? PowerMode.Saver : PowerMode.Balanced;
            }
            catch (EntryPointNotFoundException) { return PowerMode.Unsupported; }
        }

        // Windows Ayarları'ndaki "Güç modu" ile aynıdır.
        public virtual void SetPower(PowerMode mode)
        {
            uint error = NativeMethods.PowerSetActiveOverlayScheme(mode == PowerMode.Performance ? PerformanceMode : mode == PowerMode.Saver ? SaverMode : Guid.Empty);
            if (error != 0 || ReadPower() != mode) throw new UserException(Lang.T("Windows güç modunu değiştirmedi. Özel bir güç planı kullanılıyor olabilir."));
        }

        // SSD'de kullanılmayan alanı bildirir (TRIM), sabit diskte birleştirme yapar.
        public virtual void OptimizeDisk()
        {
            string output;
            int code = platform.Commands.Change("defrag.exe", Environment.SystemDirectory.Substring(0, 2) + " /O", Minutes(240), out output);
            if (code != 0) throw new UserException(Lang.T("Windows diski iyileştiremedi (kod {0}).", code));
        }

        // Her disk için bir satır: ad, tür, sağlık
        private static string ReadDisks(out bool warning)
        {
            warning = false;
            try
            {
                List<string> disks = new List<string>();
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(@"\\.\root\Microsoft\Windows\Storage",
                    "SELECT FriendlyName, MediaType, HealthStatus FROM MSFT_PhysicalDisk"))
                using (ManagementObjectCollection found = searcher.Get())
                    foreach (ManagementBaseObject disk in found)
                        using (disk)
                        {
                            int type = Convert.ToInt32(disk["MediaType"] ?? 0, CultureInfo.InvariantCulture);
                            int health = Convert.ToInt32(disk["HealthStatus"] ?? 5, CultureInfo.InvariantCulture);
                            warning |= health == 1 || health == 2;
                            disks.Add((string)disk["FriendlyName"] + (type == 4 ? ", SSD" : type == 3 ? ", " + Lang.T("sabit disk") : "") + ": "
                                + (health == 0 ? Lang.T("sağlıklı") : health == 1 ? Lang.T("uyarı veriyor, yedek alın") : health == 2 ? Lang.T("arızalı, hemen yedek alın") : Lang.T("durumu bilinmiyor")));
                        }
                return string.Join("\n", disks);
            }
            catch (ManagementException) { return ""; }    // Bilgi satırı gösterilmez
            catch (COMException) { return ""; }
        }
    }
}
