using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace PCMAXX
{
    // Windows ile birlikte açılan programlar
    public partial class SystemTools
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        private static List<StartupItem> ReadStartup()
        {
            List<StartupItem> items = new List<StartupItem>();
            AddRunKey(items, RegistryHive.CurrentUser, RunKey, "Run");
            AddRunKey(items, RegistryHive.LocalMachine, RunKey, "Run");
            AddRunKey(items, RegistryHive.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32");
            AddFolder(items, RegistryHive.CurrentUser, Environment.SpecialFolder.Startup);
            AddFolder(items, RegistryHive.LocalMachine, Environment.SpecialFolder.CommonStartup);
            return items.OrderBy(i => i.Name, StringComparer.Create(Lang.Culture, true)).ToList();
        }

        private static void AddRunKey(List<StartupItem> items, RegistryHive hive, string path, string approved)
        {
            using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (RegistryKey key = root.OpenSubKey(path))
            {
                if (key == null) return;
                foreach (string name in key.GetValueNames())
                {
                    string command = key.GetValue(name) as string;
                    // Windows Güvenliği simgesi kapatılacaklar arasında gösterilmez.
                    if (string.IsNullOrEmpty(command) || name == "SecurityHealth") continue;
                    items.Add(Describe(hive, approved, name, ProgramPath(command), name));
                }
            }
        }

        private static void AddFolder(List<StartupItem> items, RegistryHive hive, Environment.SpecialFolder folder)
        {
            string path = Environment.GetFolderPath(folder);
            if (path == "" || !Directory.Exists(path)) return;
            foreach (string file in Directory.GetFiles(path).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                items.Add(Describe(hive, "StartupFolder", Path.GetFileName(file), file, Path.GetFileNameWithoutExtension(file)));
        }

        private static StartupItem Describe(RegistryHive hive, string approved, string valueName, string file, string fallback)
        {
            StartupItem item = new StartupItem { Hive = hive, ApprovedKey = ApprovedKey + approved, ValueName = valueName, Name = fallback, Publisher = "", Enabled = true };
            using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (RegistryKey key = root.OpenSubKey(item.ApprovedKey))
            {
                byte[] state = key == null ? null : key.GetValue(valueName) as byte[];
                if (state != null && state.Length > 0) item.Enabled = state[0] % 2 == 0;    // Tek sayı: kapalı
            }
            try
            {
                if (file != null && File.Exists(file))
                {
                    FileVersionInfo version = FileVersionInfo.GetVersionInfo(file);
                    // rundll32 gibi aracıların açıklaması programı anlatmaz; çok uzun olanlar da ad değil tanıtım cümlesidir
                    bool host = file.StartsWith(Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase);
                    string name = string.IsNullOrWhiteSpace(version.ProductName) ? version.FileDescription : version.ProductName;
                    if (!host && !string.IsNullOrWhiteSpace(name) && name.Length <= 36) item.Name = name.Trim();
                    item.Publisher = host ? "" : (version.CompanyName ?? "").Trim();
                    item.Icon = FileIcon(file);
                }
                else item.Publisher = Lang.T("Dosyası bulunamadı");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (item.Icon == null) item.Icon = Icons.Get("component");
            return item;
        }

        private static string ProgramPath(string command)
        {
            Match match = Regex.Match(Environment.ExpandEnvironmentVariables(command).Trim(), "^\"([^\"]+)\"|^(.+?\\.exe)(?=\\s|$)|^(\\S+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            string path = match.Groups[1].Success ? match.Groups[1].Value : match.Value;
            if (path != "" && !Path.IsPathRooted(path)) path = Path.Combine(Environment.SystemDirectory, path);
            return path;
        }

        private static ImageSource FileIcon(string file)
        {
            try
            {
                using (System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(file))
                {
                    BitmapSource image = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    image.Freeze();
                    return image;
                }
            }
            catch (ArgumentException) { return null; }    // Ağ yolundaki dosyalar
        }

        // Görev Yöneticisi'nin kullandığı kaydı yazar; programın kendi ayarı silinmez.
        public virtual void SetStartup(StartupItem item, bool enabled)
        {
            byte[] state = new byte[12];
            state[0] = (byte)(enabled ? 2 : 3);
            if (!enabled) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(state, 4);
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(item.Hive, RegistryView.Registry64))
                using (RegistryKey key = root.CreateSubKey(item.ApprovedKey))
                    key.SetValue(item.ValueName, state, RegistryValueKind.Binary);
            }
            catch (UnauthorizedAccessException) { throw new UserException(Lang.T("Bu programı değiştirmek için yönetici izni gerekiyor.")); }
            item.Enabled = enabled;
        }
    }
}
