using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using Microsoft.Win32;

namespace PCMAXX
{
    // PCMAXX'i kurar ve kaldırır. Program yönetici izniyle çalıştığı için Program Files'a kurulur:
    // kullanıcı klasöründe olsaydı izni olmayan bir yazılım exe'yi değiştirip bu izni ele geçirebilirdi.
    public sealed class Installer
    {
        private const string Name = "PCMAXX", FileName = Name + ".exe";
        private readonly string folder, menuLink, desktopLink, keys;
        private readonly RegistryHive hive;

        // keys: Uninstall ve App Paths anahtarlarının üstündeki anahtar
        public Installer(string folder, string menu, string desktop, RegistryHive hive, string keys)
        {
            this.folder = folder;
            this.hive = hive;
            this.keys = keys;
            menuLink = Path.Combine(menu, Name + ".lnk");
            desktopLink = Path.Combine(desktop, Name + ".lnk");
        }

        public static Installer ForMachine()
        {
            return new Installer(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion");
        }

        public string Target { get { return Path.Combine(folder, FileName); } }
        private string UninstallKey { get { return keys + @"\Uninstall\" + Name; } }
        private string AppPathKey { get { return keys + @"\App Paths\" + FileName; } }

        // Kurulu değilse null
        public InstallState Read()
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (RegistryKey key = root.OpenSubKey(UninstallKey))
                {
                    if (key == null || !File.Exists(Target)) return null;
                    return new InstallState { Path = Target, Version = key.GetValue("DisplayVersion") as string ?? "", DesktopShortcut = File.Exists(desktopLink) };
                }
            }
            catch (SecurityException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // Kurulu sürümün üzerine de kurar. İlk kurulum yarıda kalırsa yazılanlar geri alınır.
        public void Install(string source, string version, bool desktop)
        {
            bool first = Read() == null;
            try
            {
                Directory.CreateDirectory(folder);
                if (!SamePath(source, Target)) CopyProgram(source);
                WriteShortcut(menuLink);
                SetDesktopShortcut(desktop);
                Register(version);
            }
            catch (Exception e)
            {
                if (first) Undo();
                if (e is IOException || e is UnauthorizedAccessException || e is SecurityException) throw new UserException(Lang.T("PCMAXX kurulamadı.") + " " + e.Message);
                throw;
            }
        }

        public void SetDesktopShortcut(bool wanted)
        {
            if (wanted) WriteShortcut(desktopLink);
            else DeleteFile(desktopLink);
        }

        // Çalışan exe silinemez; o durumda false döner ve dosyayı program kapanırken DeleteLater siler.
        public bool Remove()
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                {
                    root.DeleteSubKeyTree(UninstallKey, false);
                    root.DeleteSubKeyTree(AppPathKey, false);
                }
                DeleteFile(menuLink);
                DeleteFile(desktopLink);
            }
            catch (IOException e) { throw new UserException(Lang.T("PCMAXX kaldırılamadı.") + " " + e.Message); }
            catch (UnauthorizedAccessException e) { throw new UserException(Lang.T("PCMAXX kaldırılamadı.") + " " + e.Message); }
            catch (SecurityException e) { throw new UserException(Lang.T("PCMAXX kaldırılamadı.") + " " + e.Message); }
            try
            {
                DeleteFile(Target);
                if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
                return true;
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }

        // Dosya serbest kalana kadar (en çok bir dakika) saniyede bir dener. Yalnızca programın
        // kendi dosyasını ve boş kaldıysa klasörünü siler.
        public void DeleteLater()
        {
            string command = "/d /c for /l %i in (1,1,60) do @(del /f /q \"" + Target + "\" >nul 2>&1 & if exist \"" + Target
                + "\" (ping -n 2 127.0.0.1 >nul) else (rd \"" + folder + "\" >nul 2>&1 & exit))";
            using (Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), command)
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory
            })) { }
        }

        // Kurulu programın bu süreçten başka bir kopyası, herhangi bir oturumda açık mı
        public bool IsOpen() { return OpenCopies().Count > 0; }

        // Otomatik taramanın penceresi olmayan kopyası on dakika tepside bekler; kullanıcı onu kapatamaz.
        public void CloseBackground()
        {
            foreach (int id in OpenCopies().Where(BackgroundSignal.Ask).ToList())
                try
                {
                    using (Process process = Process.GetProcessById(id))
                        Journal.Write("Arka plan taraması kapatıldı: " + process.WaitForExit(5000));
                }
                catch (ArgumentException) { }    // Kapanmış
                catch (Win32Exception) { }
        }

        private List<int> OpenCopies()
        {
            List<int> open = new List<int>();
            try { Process.EnterDebugMode(); }    // Başka kullanıcının süreçleri ancak böyle okunur
            catch (Win32Exception) { }           // Yönetici değiliz
            try
            {
                using (Process self = Process.GetCurrentProcess())
                    foreach (Process other in Process.GetProcessesByName(Name))
                        using (other)
                            if (other.Id != self.Id && RunsFrom(other.Id, Target)) open.Add(other.Id);
                return open;
            }
            finally
            {
                try { Process.LeaveDebugMode(); }
                catch (Win32Exception) { }
            }
        }

        // Yeri okunamayan bir PCMAXX kurulu olan sayılır.
        private static bool RunsFrom(int id, string file)
        {
            const uint queryLimited = 0x1000;
            const int gone = 87;
            IntPtr process = NativeMethods.OpenProcess(queryLimited, false, (uint)id);
            if (process == IntPtr.Zero) return Marshal.GetLastWin32Error() != gone;    // Bu sırada kapanmış olabilir
            try
            {
                StringBuilder path = new StringBuilder(1024);
                uint size = (uint)path.Capacity;
                return !NativeMethods.QueryFullProcessImageName(process, 0, path, ref size) || SamePath(path.ToString(), file);
            }
            finally { NativeMethods.CloseHandle(process); }
        }

        public static bool SamePath(string first, string second)
        {
            return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);
        }

        // Baytlar okunup yeniden yazılır: File.Copy "internetten indirildi" işaretini de taşır ve
        // Windows kurulu programı her açılışta sorardı.
        private void CopyProgram(string source)
        {
            string fresh = Target + ".yeni";
            try
            {
                using (FileStream from = File.OpenRead(source))
                using (FileStream to = File.Create(fresh))
                    from.CopyTo(to);
                if (!File.Exists(Target)) File.Move(fresh, Target);
                else if (IsInUse(Target)) throw new ProgramOpenException();
                else File.Replace(fresh, Target, null);
            }
            finally { DeleteFile(fresh); }
        }

        // File.Delete, klasör yoksa hata verir.
        private static void DeleteFile(string file)
        {
            if (File.Exists(file)) File.Delete(file);
        }

        private static bool IsInUse(string file)
        {
            try
            {
                using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return false;
            }
            catch (IOException) { return true; }
        }

        private void Register(string version)
        {
            using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            {
                using (RegistryKey key = root.CreateSubKey(UninstallKey))
                {
                    key.SetValue("DisplayName", Name);
                    key.SetValue("DisplayVersion", version);
                    key.SetValue("Publisher", Name);
                    key.SetValue("DisplayIcon", Target);
                    key.SetValue("InstallLocation", folder);
                    key.SetValue("InstallDate", DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                    key.SetValue("EstimatedSize", (int)(new FileInfo(Target).Length / 1024), RegistryValueKind.DWord);
                    key.SetValue("UninstallString", "\"" + Target + "\" " + Program.RemoveArgument);
                    key.SetValue("QuietUninstallString", "\"" + Target + "\" " + Program.RemoveArgument + " " + Program.SilentArgument);
                    key.SetValue("URLInfoAbout", "https://github.com/ruacoronal/PCMAXX");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
                using (RegistryKey key = root.CreateSubKey(AppPathKey)) key.SetValue("", Target);    // Win+R ile "pcmaxx"
            }
        }

        private void WriteShortcut(string link)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(link));
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            dynamic shortcut = shell.CreateShortcut(link);
            shortcut.TargetPath = Target;
            shortcut.WorkingDirectory = folder;
            shortcut.Description = Lang.T("Sürücü güncelleme, temizlik ve bakım");
            shortcut.Save();
        }

        private void Undo()
        {
            try { Remove(); }
            catch (UserException) { }    // Asıl hata bildirilir
        }
    }
}
