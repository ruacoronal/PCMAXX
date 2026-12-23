using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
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

        private List<StartupItem> ReadStartup()
        {
            List<StartupItem> items = new List<StartupItem>();
            SecurityProducts products = ReadSecurityProducts();
            bool personal = !OtherAccount;    // Başka hesabın başlangıç programları bu kullanıcıyı ilgilendirmez
            if (personal) AddRunKey(items, RegistryHive.CurrentUser, RunKey, "Run");
            AddRunKey(items, RegistryHive.LocalMachine, RunKey, "Run");
            AddRunKey(items, RegistryHive.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32");
            if (personal) AddFolder(items, RegistryHive.CurrentUser, Environment.SpecialFolder.Startup);
            AddFolder(items, RegistryHive.LocalMachine, Environment.SpecialFolder.CommonStartup);
            foreach (StartupItem item in items.Where(i => products.Owns(i.Name + " " + i.Publisher, i.File, i.Publisher))) Lock(item);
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
                    items.Add(Describe(hive, approved, name, ProgramPath(command), name));    // Bağımsız değişkenler gösterilmez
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
            StartupItem item = new StartupItem { Hive = hive, ApprovedKey = ApprovedKey + approved, ValueName = valueName, Name = fallback, Publisher = "", Enabled = true, File = file };
            using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (RegistryKey key = root.OpenSubKey(item.ApprovedKey))
            {
                byte[] state = key == null ? null : key.GetValue(valueName) as byte[];
                if (state != null && state.Length > 0) item.Enabled = state[0] % 2 == 0;    // Tek sayı: kapalı
            }
            // rundll32 gibi aracıların açıklaması programı anlatmaz
            bool host = file != null && file.StartsWith(Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase);
            string company = Dress(item, file, !host);
            if (host && company != null) item.Publisher = "";
            if (IsSecurity(item.Name + " " + company)) Lock(item);
            return item;
        }

        // Simgeyi, yayıncıyı ve istenirse adı dosyadan alır. Yayıncıyı döndürür; dosya okunamadıysa null.
        private static string Dress(StartupItem item, string file, bool rename)
        {
            string company = null;
            try
            {
                if (file != null && File.Exists(file))
                {
                    FileVersionInfo version = FileVersionInfo.GetVersionInfo(file);
                    string name = string.IsNullOrWhiteSpace(version.ProductName) ? version.FileDescription : version.ProductName;
                    if (rename && !string.IsNullOrWhiteSpace(name) && name.Length <= 36) item.Name = name.Trim();    // Çok uzun olan ad değil tanıtım cümlesidir
                    item.Publisher = company = string.IsNullOrWhiteSpace(version.CompanyName) ? SignerName(file) : version.CompanyName.Trim();
                    item.Icon = FileIcon(file);
                }
                else item.Publisher = Lang.T("Dosyası bulunamadı");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }    // Geçersiz karakterli yol
            if (item.Icon == null) item.Icon = Icons.Get("component");
            return company;
        }

        // Yayıncısını yazmayan dosyanın imzasındaki kuruluş adı; imza yoksa boş. Yalnızca ad okunur, imza doğrulanmaz.
        private static string SignerName(string file)
        {
            try
            {
                using (X509Certificate2 signer = new X509Certificate2(X509Certificate.CreateFromSignedFile(file)))
                {
                    string name = signer.GetNameInfo(X509NameType.SimpleName, false) ?? "";
                    return name.IndexOf("Hardware Compatibility", StringComparison.OrdinalIgnoreCase) >= 0 ? "" : name.Trim();    // Microsoft'un başkaları için attığı imza
                }
            }
            catch (System.Security.Cryptography.CryptographicException) { return ""; }
        }

        // Güvenlik yazılımları yayıncısından ve adından tanınır.
        private static readonly string[] security =
        {
            "kaspersky", "eset", "bitdefender", "avast", "avg", "avira", "mcafee", "trellix", "norton", "symantec", "gen digital", "trend micro", "sophos", "malwarebytes", "f-secure", "withsecure",
            "panda security", "watchguard", "crowdstrike", "sentinelone", "webroot", "comodo", "g data", "doctor web", "dr.web", "check point", "zonealarm", "fortinet", "cylance", "carbon black",
            "quick heal", "seqrite", "totalav", "total av", "ahnlab", "huorong", "cisco secure endpoint", "cisco amp", "immunet", "bullguard", "intego", "trustport", "nano security", "microworld", "escan",
            "clamwin", "clamav", "spybot", "superantispyware", "hitmanpro", "surfright", "ikarus", "arcabit", "zillya", "max secure", "heimdal", "deep instinct", "elastic endpoint", "trend micro apex",
            "palo alto", "cybereason", "360 total security", "qihoo", "k7 computing", "vipre", "emsisoft", "adaware", "defender", "securityhealth", "firewall", "antivirus", "anti-virus", "antimalware"
        };

        internal static bool IsSecurity(string text)
        {
            string name = " " + Regex.Replace(text.ToLowerInvariant(), @"[,;()/\\_]", " ") + " ";
            return security.Any(s => name.Contains(" " + s) && (s.Length > 4 || name.Contains(" " + s + " ")));    // "avg" başka bir sözcüğün parçası olabilir
        }

        private static void Lock(StartupItem item, string note = null)
        {
            item.Locked = true;
            item.Note = note ?? Lang.T("Güvenlik yazılımı, korunuyor");
        }

        private static string ProgramPath(string command)
        {
            Match match = Regex.Match(Environment.ExpandEnvironmentVariables(command).Trim(), "^\"([^\"]+)\"|^(.+?\\.exe)(?=\\s|$)|^(\\S+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            string path = match.Groups[1].Success ? match.Groups[1].Value : match.Value;
            if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return "";    // Bozuk bir kayıt bütün listeyi düşürmesin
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
            if (item.Locked) throw new UserException(Lang.T("Bu öğe korunuyor, PCMAXX onu değiştirmez."));
            if (item.Kind == StartupKind.Task) SetTask(item, enabled);
            else if (item.Kind == StartupKind.Service) SetService(item, enabled);
            else SetProgram(item, enabled);
        }

        private static void SetProgram(StartupItem item, bool enabled)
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
