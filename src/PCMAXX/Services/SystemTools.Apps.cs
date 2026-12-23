using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PCMAXX
{
    // Kurulu programlar ve kaldırılmaları
    public partial class SystemTools
    {
        private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        public virtual List<InstalledApp> ReadApps()
        {
            List<InstalledApp> apps = new List<InstalledApp>();
            AddApps(apps, RegistryHive.LocalMachine, RegistryView.Registry64);
            AddApps(apps, RegistryHive.LocalMachine, RegistryView.Registry32);
            if (!OtherAccount) AddApps(apps, RegistryHive.CurrentUser, RegistryView.Registry64);
            return apps.GroupBy(a => a.Name + "|" + a.Version + "|" + a.Command, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        }

        private static void AddApps(List<InstalledApp> apps, RegistryHive hive, RegistryView view)
        {
            using (RegistryKey root = RegistryKey.OpenBaseKey(hive, view))
            using (RegistryKey list = root.OpenSubKey(UninstallKey))
            {
                if (list == null) return;
                foreach (string id in list.GetSubKeyNames())
                    using (RegistryKey key = list.OpenSubKey(id))
                    {
                        InstalledApp app = key == null ? null : Describe(key);
                        if (app == null) continue;
                        app.Hive = hive;
                        app.View = view;
                        app.Key = UninstallKey + "\\" + id;
                        apps.Add(app);
                    }
            }
        }

        // Windows bileşenleri, güncellemeler ve kaldırılamayan programlar gösterilmez.
        private static InstalledApp Describe(RegistryKey key)
        {
            string name = key.GetValue("DisplayName") as string, command = key.GetValue("UninstallString") as string;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(command)) return null;
            if (Equals(key.GetValue("SystemComponent"), 1) || Equals(key.GetValue("NoRemove"), 1) || key.GetValue("ParentKeyName") != null) return null;

            InstalledApp app = new InstalledApp
            {
                Name = name.Trim(),
                Publisher = (key.GetValue("Publisher") as string ?? "").Trim(),
                Version = (key.GetValue("DisplayVersion") as string ?? "").Trim(),
                Command = command,
                Folder = InstallFolder(key),
                Installed = ParseInstallDate(key.GetValue("InstallDate") as string)
            };
            object size = key.GetValue("EstimatedSize");
            if (size is int) app.Size = (long)(uint)(int)size * 1024;

            string icon = (key.GetValue("DisplayIcon") as string ?? "").Trim();
            icon = Environment.ExpandEnvironmentVariables(Regex.Replace(icon, @",\s*-?\d+$", "").Trim('"'));
            try { if (Path.IsPathRooted(icon) && File.Exists(icon)) app.Icon = FileIcon(icon); }
            catch (ArgumentException) { }    // Geçersiz karakterli yol
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (Win32Exception) { }
            if (app.Icon == null) app.Icon = Icons.Get("component");
            return app;
        }

        private static string InstallFolder(RegistryKey key)
        {
            return Environment.ExpandEnvironmentVariables(key.GetValue("InstallLocation") as string ?? "").Trim().Trim('"').TrimEnd('\\');
        }

        // Listede gösterilmeyenler (gizli bileşenler, güncellemeler, öbür hesapların programları) dahil bütün kayıtlar.
        // Bir klasörü kullanan başka program var mı diye bakmak içindir; simgeler yüklenmez.
        public virtual List<InstalledApp> ReadRegisteredApps()
        {
            List<InstalledApp> apps = new List<InstalledApp>();
            AddRegistered(apps, RegistryHive.LocalMachine, RegistryView.Registry64, UninstallKey);
            AddRegistered(apps, RegistryHive.LocalMachine, RegistryView.Registry32, UninstallKey);
            using (RegistryKey users = RegistryKey.OpenBaseKey(RegistryHive.Users, RegistryView.Registry64))
                foreach (string user in users.GetSubKeyNames().Where(u => !u.EndsWith("_Classes", StringComparison.OrdinalIgnoreCase)))
                {
                    try { AddRegistered(apps, RegistryHive.Users, RegistryView.Registry64, user + "\\" + UninstallKey); }
                    catch (System.Security.SecurityException) { }    // Yönetici değilken öbür hesaplar okunamaz
                    catch (UnauthorizedAccessException) { }
                }
            return apps;
        }

        private static void AddRegistered(List<InstalledApp> apps, RegistryHive hive, RegistryView view, string path)
        {
            using (RegistryKey root = RegistryKey.OpenBaseKey(hive, view))
            using (RegistryKey list = root.OpenSubKey(path))
            {
                if (list == null) return;
                foreach (string id in list.GetSubKeyNames())
                    using (RegistryKey key = list.OpenSubKey(id))
                        if (key != null)
                            apps.Add(new InstalledApp
                            {
                                Name = (key.GetValue("DisplayName") as string ?? "").Trim(), Publisher = (key.GetValue("Publisher") as string ?? "").Trim(), Folder = InstallFolder(key),
                                IconPath = key.GetValue("DisplayIcon") as string ?? "", Command = key.GetValue("UninstallString") as string ?? "", Hive = hive, View = view, Key = path + "\\" + id
                            });
            }
        }

        public static DateTime? ParseInstallDate(string text)
        {
            DateTime date;
            return DateTime.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date) ? date : (DateTime?)null;
        }

        // Kaldırma komutunu program ve bağımsız değişkenler olarak ayırır.
        public static Tuple<string, string> ParseUninstall(string command)
        {
            // CultureInvariant: Türkçe Windows'ta I ile i ayrı harflerdir, "/i" ile "/I" eşleşmezdi.
            const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline;
            string text = Environment.ExpandEnvironmentVariables(command).Trim();
            // Kimi MSI kayıtları "onar/değiştir" (/I) der; Windows gibi doğrudan kaldırma istenir.
            Match msi = Regex.Match(text, @"^""?(?:[^""]*\\)?msiexec(?:\.exe)?""?\s+/[IX]\s*(\{[0-9A-F-]{36}\})", options);
            if (msi.Success) return Tuple.Create(Path.Combine(Environment.SystemDirectory, "msiexec.exe"), "/X" + msi.Groups[1].Value);

            Match match = Regex.Match(text, "^\"([^\"]+)\"\\s*(.*)$|^(.+?\\.(?:exe|com))(?:\\s+(.*))?$|^(\\S+)\\s*(.*)$", options);
            int file = match.Groups[1].Success ? 1 : match.Groups[3].Success ? 3 : 5;
            string program = match.Groups[file].Value;
            if (program != "" && !Path.IsPathRooted(program)) program = Path.Combine(Environment.SystemDirectory, program);
            return Tuple.Create(program, match.Groups[file + 1].Value.Trim());
        }

        // Programın kendi kaldırıcısını açar ve kapanmasını bekler. Kimi kaldırıcılar işi başka
        // bir sürece devredip hemen kapanır; sonuç bu yüzden IsInstalled ile anlaşılır.
        public virtual void Uninstall(InstalledApp app)
        {
            Tuple<string, string> command = ParseUninstall(app.Command);
            if (!File.Exists(command.Item1)) throw new UserException(Lang.T("Programın kaldırıcısı bulunamadı: {0}", command.Item1));
            string folder = Path.GetDirectoryName(command.Item1);
            if (app.Hive == RegistryHive.CurrentUser && Program.IsElevated())
            {
                RunAsUser(command.Item1, command.Item2, folder);
                return;
            }
            try
            {
                using (Process process = Process.Start(new ProcessStartInfo(command.Item1, command.Item2) { UseShellExecute = true, WorkingDirectory = folder }))
                    if (process != null) process.WaitForExit();
            }
            catch (Win32Exception e)
            {
                const int cancelled = 1223;
                throw new UserException(e.NativeErrorCode == cancelled ? Lang.T("Yönetici iznini onaylamadınız.") : Lang.T("Kaldırıcı açılamadı.") + " " + e.Message);
            }
        }

        public virtual bool IsInstalled(InstalledApp app)
        {
            using (RegistryKey root = RegistryKey.OpenBaseKey(app.Hive, app.View))
            using (RegistryKey key = root.OpenSubKey(app.Key))
                return key != null;
        }

        // Yönetici izniyle çalışırken bir programı masaüstünün sahibi olan kullanıcı olarak açar.
        private static void RunAsUser(string file, string arguments, string folder)
        {
            const uint queryLimited = 0x1000, duplicate = 0x2, access = 0x18B;    // Birincil belirteç için gereken haklar
            const int impersonation = 2, primary = 1, needsElevation = 740;
            IntPtr process = IntPtr.Zero, token = IntPtr.Zero, copy = IntPtr.Zero;
            try
            {
                uint id;
                NativeMethods.GetWindowThreadProcessId(NativeMethods.GetShellWindow(), out id);
                process = id == 0 ? IntPtr.Zero : NativeMethods.OpenProcess(queryLimited, false, id);
                if (process == IntPtr.Zero || !NativeMethods.OpenProcessToken(process, duplicate, out token)
                    || !NativeMethods.DuplicateTokenEx(token, access, IntPtr.Zero, impersonation, primary, out copy))
                    throw new UserException(Lang.T("Kaldırıcı kullanıcı izniyle açılamadı. Programı Windows Ayarları'ndan kaldırabilirsiniz."));

                NativeMethods.StartupInfo start = new NativeMethods.StartupInfo { Size = Marshal.SizeOf(typeof(NativeMethods.StartupInfo)) };
                NativeMethods.ProcessInformation created;
                if (!NativeMethods.CreateProcessWithTokenW(copy, 0, file, new StringBuilder("\"" + file + "\" " + arguments), 0, IntPtr.Zero, folder, ref start, out created))
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new UserException(error == needsElevation ? Lang.T("Bu kaldırıcı yönetici izni istiyor. Programı Windows Ayarları'ndan kaldırın.")
                        : Lang.T("Kaldırıcı açılamadı.") + " " + new Win32Exception(error).Message);
                }
                NativeMethods.CloseHandle(created.Thread);
                NativeMethods.WaitForSingleObject(created.Process, uint.MaxValue);
                NativeMethods.CloseHandle(created.Process);
            }
            finally
            {
                foreach (IntPtr handle in new[] { process, token, copy }.Where(h => h != IntPtr.Zero)) NativeMethods.CloseHandle(handle);
            }
        }
    }
}
