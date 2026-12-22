using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Xml.Linq;
using Microsoft.Win32;

namespace PCMAXX
{
    // Kopuk cihazlar ve eski sürücü paketleri
    public partial class SystemTools
    {
        // Windows'un kendi iç kayıtları; bağlı görünmemeleri olağandır.
        private static readonly HashSet<string> HiddenClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Computer", "Processor", "Firmware", "Extension", "SoftwareDevice", "SoftwareComponent",
            "Volume", "VolumeSnapshot", "LegacyDriver", "AudioEndpoint", "PrintQueue"
        };

        // Takılıp çıkarılan, silinince ayar kaybettirmeyen türler seçili gelir.
        private static readonly HashSet<string> SafeClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "USB", "USBDevice", "WPD", "Monitor", "Mouse", "Keyboard", "HIDClass", "DiskDrive", "CDROM", "Media", "Image", "Camera"
        };

        public virtual List<CleanItem> FindCleanable()
        {
            List<CleanItem> items = FindDisconnected();
            items.AddRange(FindOldPackages());
            return items;
        }

        private static List<CleanItem> FindDisconnected()
        {
            List<CleanItem> items = new List<CleanItem>();
            IntPtr set = NativeMethods.SetupDiGetClassDevs(IntPtr.Zero, null, IntPtr.Zero, NativeMethods.AllClasses);
            if (set == new IntPtr(-1)) throw new Win32Exception();
            try
            {
                NativeMethods.DeviceInfo info = new NativeMethods.DeviceInfo();
                info.Size = Marshal.SizeOf(typeof(NativeMethods.DeviceInfo));
                for (uint i = 0; NativeMethods.SetupDiEnumDeviceInfo(set, i, ref info); i++)
                {
                    uint status, problem;
                    if (NativeMethods.CM_Get_DevNode_Status(out status, out problem, info.Instance, 0) != NativeMethods.NoSuchDevice) continue;

                    string deviceClass = Property(set, ref info, 7);
                    if (HiddenClasses.Contains(deviceClass)) continue;
                    StringBuilder id = new StringBuilder(400);
                    if (!NativeMethods.SetupDiGetDeviceInstanceId(set, ref info, id, id.Capacity, IntPtr.Zero)) continue;

                    string name = Property(set, ref info, 12);    // Kolay ad
                    if (name == "") name = Property(set, ref info, 0);
                    string category = DeviceCategory(deviceClass);
                    items.Add(new CleanItem
                    {
                        Id = id.ToString(),
                        Name = name == "" ? Lang.T("Bilinmeyen cihaz") : name,
                        Category = category,
                        Detail = Lang.T(category) + "  ·  " + Lang.T("şu an bağlı değil"),
                        Note = deviceClass.Equals("Bluetooth", StringComparison.OrdinalIgnoreCase) ? Lang.T("Silerseniz yeniden eşleştirmeniz gerekir")
                            : SafeClasses.Contains(deviceClass) ? "" : Lang.T("Hâlâ kullanıyorsanız seçmeyin"),
                        Selected = SafeClasses.Contains(deviceClass)
                    });
                }
            }
            finally { NativeMethods.SetupDiDestroyDeviceInfoList(set); }
            return items.OrderBy(i => !i.Selected).ThenBy(i => i.Name, StringComparer.Create(Lang.Culture, true)).ToList();
        }

        private static string DeviceCategory(string deviceClass)
        {
            switch (deviceClass.ToUpperInvariant())
            {
                case "WPD": return "Taşınabilir cihaz";
                case "CDROM": return "Depolama";
                case "PORTS": return "Bağlantı noktası";
                default: return Format.Category(deviceClass);
            }
        }

        private static string Property(IntPtr set, ref NativeMethods.DeviceInfo info, uint property)
        {
            byte[] buffer = new byte[1024];
            uint type, needed;
            if (!NativeMethods.SetupDiGetDeviceRegistryProperty(set, ref info, property, out type, buffer, buffer.Length, out needed)) return "";
            return Encoding.Unicode.GetString(buffer, 0, (int)needed).TrimEnd('\0').Trim();
        }

        // Aynı sürücünün daha yenisi duruyorsa ve hiçbir cihaz kullanmıyorsa paket eskidir.
        private static List<CleanItem> FindOldPackages()
        {
            string output;
            Shell.Run("pnputil.exe", "/enum-drivers /format xml", out output);
            int start = output.IndexOf("<PnpUtil", StringComparison.Ordinal);
            if (start < 0) return new List<CleanItem>();    // Eski Windows sürümleri bu biçimi bilmez

            HashSet<string> used = PackagesInUse();
            var packages = XElement.Parse(output.Substring(start)).Elements("Driver").Select(d => new
            {
                Id = (string)d.Attribute("DriverName"),
                File = (string)d.Element("OriginalName") ?? "",
                Provider = ((string)d.Element("ProviderName") ?? "").Trim(),
                Class = (string)d.Element("ClassName") ?? "",
                Version = ((string)d.Element("DriverVersion") ?? "").Split(' ')
            }).Where(p => p.Version.Length == 2 && p.Class != "Extension").ToList();

            List<CleanItem> items = new List<CleanItem>();
            foreach (var group in packages.GroupBy(p => (p.File + "|" + p.Provider).ToUpperInvariant()))
            {
                var ordered = group.OrderByDescending(p => PackageDate(p.Version[0])).ThenByDescending(p => PackageVersion(p.Version[1])).ToList();
                foreach (var old in ordered.Skip(1).Where(p => !used.Contains(p.Id)))
                {
                    long size = FileTools.FolderSize(StoreFolder(old.Id));
                    items.Add(new CleanItem
                    {
                        IsPackage = true,
                        Id = old.Id,
                        Name = old.Provider + "  " + old.File,
                        Category = "Eski paket",
                        Detail = Lang.T("Sürüm {0}, yenisi {1}", old.Version[1], ordered[0].Version[1]) + (size > 0 ? "  ·  " + Format.Bytes(size) : ""),
                        Note = "",
                        Size = size,
                        Selected = true
                    });
                }
            }
            return items.OrderByDescending(i => i.Size).ToList();
        }

        private static DateTime PackageDate(string text)
        {
            DateTime date;
            return DateTime.TryParseExact(text, "MM/dd/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out date) ? date : DateTime.MinValue;
        }

        private static Version PackageVersion(string text)
        {
            Version version;
            return Version.TryParse(text, out version) ? version : new Version(0, 0);
        }

        private static HashSet<string> PackagesInUse()
        {
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (RegistryKey classes = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class"))
                foreach (string name in classes.GetSubKeyNames())
                    using (RegistryKey deviceClass = classes.OpenSubKey(name))
                        foreach (string number in deviceClass.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)))
                            using (RegistryKey device = deviceClass.OpenSubKey(number))
                            {
                                string inf = device.GetValue("InfPath") as string;
                                if (inf != null) used.Add(inf);
                            }
            return used;
        }

        private static string StoreFolder(string inf)
        {
            StringBuilder path = new StringBuilder(520);
            int needed;
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF", inf);
            return NativeMethods.SetupGetInfDriverStoreLocation(file, IntPtr.Zero, null, path, path.Capacity, out needed)
                ? Path.GetDirectoryName(path.ToString()) : null;
        }

        // Kaldırılamazsa nedenini anlatan bir UserException verir.
        public virtual void Remove(CleanItem item)
        {
            if (!item.IsPackage)
            {
                uint status, problem;
                uint instance;
                if (NativeMethods.CM_Locate_DevNode(out instance, item.Id, 0) == 0 && NativeMethods.CM_Get_DevNode_Status(out status, out problem, instance, 0) == 0)
                    throw new UserException(Lang.T("Cihaz bu sırada takılmış, dokunulmadı."));
            }
            string output;
            // /force verilmez: paketi kullanan bir cihaz varsa Windows silmeyi reddeder.
            int code = Shell.Run("pnputil.exe", item.IsPackage ? "/delete-driver " + item.Id : "/remove-device \"" + item.Id + "\"", out output);
            if (code != 0 && code != 3010) throw new UserException(Lang.T("Windows izin vermedi (kod {0}).", code));
        }
    }
}
