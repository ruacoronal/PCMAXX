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

namespace PCMAXX
{
    // Kopuk cihazlar ve eski sürücü paketleri
    public partial class SystemTools
    {
        public const int KeepDays = 30;    // Yeni değiştirilmiş bir sürücünün eskisi bu kadar gün kendiliğinden seçilmez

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

        // note: bakılamayan bir şey varsa nedeni, yoksa boş
        public virtual List<CleanItem> FindCleanable(out string note)
        {
            List<CleanItem> packages = FindOldPackages();
            note = packages == null ? Lang.T("Eski sürücü paketlerine bakılamadı: bu Windows sürümü paketleri ayrıntılı listelemiyor. Kopuk cihazlar denetlendi.") : "";
            return FindDisconnected().Concat(packages ?? new List<CleanItem>()).ToList();
        }

        internal virtual List<CleanItem> FindDisconnected()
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
        // Windows bu bilgiyi vermiyorsa null döner: XML çıktısını eski sürümler bilmez.
        internal List<CleanItem> FindOldPackages()
        {
            string output;
            int code = platform.Commands.Run("pnputil.exe", "/enum-drivers /format xml", Minutes(3), out output);
            int start = output.IndexOf("<PnpUtil", StringComparison.Ordinal);
            if (code != 0 || start < 0) return null;

            HashSet<string> used = platform.Machine.PackagesInUse();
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
                DateTime? replaced = AddedToStore(ordered[0].Id);
                bool recent = replaced == null || replaced > platform.Clock.Now.AddDays(-KeepDays);    // Bilinmiyorsa yeni sayılır
                foreach (var old in ordered.Skip(1).Where(p => !used.Contains(p.Id)))
                {
                    long size = FileTools.FolderSize(platform.Machine.StoreFolder(old.Id));
                    items.Add(new CleanItem
                    {
                        IsPackage = true,
                        Recent = recent,
                        Id = old.Id,
                        Name = old.Provider + "  " + old.File,
                        Category = "Eski paket",
                        Detail = Lang.T("Sürüm {0}, yenisi {1}", old.Version[1], ordered[0].Version[1]) + (size > 0 ? "  ·  " + Format.Bytes(size) : ""),
                        Note = replaced == null ? Lang.T("Yenisinin ne zaman kurulduğu bilinmiyor. Sorun çıkarsa geri dönmek için gerekebilir.")
                            : recent ? Lang.T("Yenisi {0} tarihinde kuruldu. Sorun çıkarsa geri dönmek için gerekir.", Format.Date(replaced)) : "",
                        Size = size,
                        Selected = !recent
                    });
                }
            }
            return items.OrderByDescending(i => i.Size).ToList();
        }

        // Paketin bu bilgisayara eklendiği gün; sürücünün kendi tarihi değildir.
        private DateTime? AddedToStore(string inf)
        {
            string folder = platform.Machine.StoreFolder(inf);
            return folder == null || !Directory.Exists(folder) ? (DateTime?)null : Directory.GetCreationTime(folder);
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

        // Kaldırılamazsa nedenini anlatan bir UserException verir. Yeni değiştirilmiş bir paket, backup
        // kapalı olsa da önce yedek klasörüne kopyalanır; kopyalanamazsa silinmez.
        // Yeniden başlatma gerekiyorsa true döner.
        public virtual bool Remove(CleanItem item, bool backup, string backupFolder)
        {
            if (!item.IsPackage && DeviceProblem(item.Id) != null) throw new UserException(Lang.T("Cihaz bu sırada takılmış, dokunulmadı."));
            if (item.IsPackage && (backup || item.Recent)) BackupPackage(item.Id, item.Name + " " + item.Id, backupFolder);
            string output;
            // /force verilmez: paketi kullanan bir cihaz varsa Windows silmeyi reddeder.
            int code = item.IsPackage ? platform.Commands.Change("pnputil.exe", "/delete-driver " + item.Id, Minutes(5), out output) : RunDevice("/remove-device \"" + item.Id + "\"");
            if (code != 0 && code != NeedsReboot) throw new UserException(Lang.T("Windows izin vermedi (kod {0}).", code));
            return code == NeedsReboot;
        }
    }
}
