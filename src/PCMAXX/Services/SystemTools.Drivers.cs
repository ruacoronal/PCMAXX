using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

namespace PCMAXX
{
    // Tek bir sürücüyle yapılan işlemler
    public partial class SystemTools
    {
        // Kapatılırsa ya da silinirse bilgisayarın kullanılamaz hale gelebileceği türler
        private static readonly HashSet<string> Essential = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Computer", "Processor", "Firmware", "DiskDrive", "SCSIAdapter", "HDC", "Volume", "Display",
            "Keyboard", "Mouse", "HIDClass", "USB", "SecurityDevices", "Battery"
        };

        public static bool CanDisable(DriverItem driver) { return !Essential.Contains(driver.DeviceClass); }
        public static bool HasPackage(DriverItem driver) { return driver.Inf.StartsWith("oem", StringComparison.OrdinalIgnoreCase); }

        // Aygıt Yöneticisi'ndeki "Sürücüyü geri al". Yeniden başlatma gerekiyorsa true döner.
        public virtual bool RollBack(DriverItem driver)
        {
            const int nothingToRestore = 259;
            const uint withoutWindows = 1;
            platform.RequireIdle();
            IntPtr set = NativeMethods.SetupDiCreateDeviceInfoList(IntPtr.Zero, IntPtr.Zero);
            if (set == new IntPtr(-1)) throw new Win32Exception();
            try
            {
                NativeMethods.DeviceInfo info = new NativeMethods.DeviceInfo();
                info.Size = Marshal.SizeOf(typeof(NativeMethods.DeviceInfo));
                if (!NativeMethods.SetupDiOpenDeviceInfo(set, driver.DeviceId, IntPtr.Zero, 0, ref info)) throw new UserException(Lang.T("Cihaz artık bağlı değil."));
                bool reboot;
                if (!NativeMethods.DiRollbackDriver(set, ref info, IntPtr.Zero, withoutWindows, out reboot))
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new UserException(error == nothingToRestore ? Lang.T("Windows bu cihaz için önceki bir sürücü saklamamış.")
                        : Lang.T("Windows sürücüyü geri almadı (0x{0}).", error.ToString("X", CultureInfo.InvariantCulture)));
                }
                return reboot;
            }
            finally { NativeMethods.SetupDiDestroyDeviceInfoList(set); }
        }

        public virtual bool SetEnabled(DriverItem driver, bool enabled)
        {
            int code = RunDevice((enabled ? "/enable-device \"" : "/disable-device \"") + driver.DeviceId + "\"");
            if (code != 0 && code != NeedsReboot) throw new UserException(Lang.T("Windows izin vermedi (kod {0}).", code));
            return code == NeedsReboot;
        }

        public virtual void RestartDevice(DriverItem driver)
        {
            int code = RunDevice("/restart-device \"" + driver.DeviceId + "\"");
            if (code == NeedsReboot) throw new UserException(Lang.T("Cihaz kullanımda. Bunun yerine bilgisayarı yeniden başlatın."));
            if (code != 0) throw new UserException(Lang.T("Windows cihazı yeniden başlatmadı (kod {0}).", code));
        }

        // Kurulu sürücü paketini kopyalar ve klasörünü döndürür.
        public virtual string BackupPackage(string inf, string name, string parent)
        {
            string safe = new string(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c).ToArray()).Trim(' ', '.');
            string folder = Path.Combine(parent, platform.Clock.Now.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture) + " " + safe);
            Directory.CreateDirectory(folder);
            BackupMark.Clear(folder);
            string output;
            int code = platform.Commands.Run("pnputil.exe", "/export-driver " + inf + " \"" + folder + "\"", Minutes(15), out output);
            if (code != 0) throw new UserException(Lang.T("Sürücü yedeklenemedi (kod {0}).", code));
            if (!Directory.EnumerateFiles(folder, "*.inf", SearchOption.AllDirectories).Any()) throw new UserException(Lang.T("Windows sürücüyü kopyalamadı, yedek klasörü boş."));
            BackupMark.Write(folder, platform.Clock.Now);
            return folder;
        }
    }
}
