using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace PCMAXX
{
    public sealed class WindowsMachine : IMachine
    {
        private readonly Lazy<AccountMatch> account = new Lazy<AccountMatch>(ReadAccount);
        private readonly RegistryHive hive;
        private readonly string firmwareKey;
        private volatile bool firmware;    // Anahtar yazılamazsa program kapanana kadar buradan bilinir

        public WindowsMachine() : this(RegistryHive.LocalMachine, @"SOFTWARE\PCMAXX.AygitYazilimiBekliyor") { }

        internal WindowsMachine(RegistryHive hive, string firmwareKey)
        {
            this.hive = hive;
            this.firmwareKey = firmwareKey;
        }

        // Kullanıcının klasöründeki "winget" kısayolu değil, WindowsApps altındaki asıl dosya: kısayolun yerine başka bir dosya
        // konabilirdi ve PCMAXX onu yönetici izniyle çalıştırırdı.
        public string WingetPath
        {
            get
            {
                string store = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
                return Packages("Microsoft.DesktopAppInstaller_8wekyb3d8bbwe").Select(p => Path.Combine(PackageFolder(p), "winget.exe")).FirstOrDefault(p => IsTrustedWinget(p, store, Signature.IsMicrosoft));
            }
        }

        // Geliştirici Modu açıkken herhangi bir program, aynı aileden daha yüksek sürümlü bir paketi kendi klasöründen kaydedebilir.
        // Yalnızca yöneticinin bile yazamadığı WindowsApps klasöründeki, Microsoft'un imzaladığı dosya kabul edilir.
        internal static bool IsTrustedWinget(string path, string store, Func<string, bool> signed)
        {
            try
            {
                string full = Path.GetFullPath(path);
                if (!full.StartsWith(store.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) return false;
                for (DirectoryInfo part = new FileInfo(full).Directory; part != null && part.FullName.Length > store.TrimEnd('\\').Length; part = part.Parent)
                    if ((part.Attributes & FileAttributes.ReparsePoint) != 0) return false;
                return signed(full);
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public bool Elevated { get { return Program.IsElevated(); } }

        private static string PackageFolder(string name)
        {
            uint length = 0;
            NativeMethods.GetPackagePathByFullName(name, ref length, null);
            StringBuilder folder = new StringBuilder((int)length + 1);
            return length == 0 || NativeMethods.GetPackagePathByFullName(name, ref length, folder) != 0 ? "" : folder.ToString();
        }

        // Yeniden eskiye
        private static List<string> Packages(string family)
        {
            uint count = 0, length = 0;
            NativeMethods.GetPackagesByPackageFamily(family, ref count, null, ref length, IntPtr.Zero);
            if (count == 0) return new List<string>();
            IntPtr[] names = new IntPtr[count];
            IntPtr buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal((int)length * 2);
            try
            {
                if (NativeMethods.GetPackagesByPackageFamily(family, ref count, names, ref length, buffer) != 0) return new List<string>();    // Bu arada değişmiş
                return names.Take((int)count).Select(n => System.Runtime.InteropServices.Marshal.PtrToStringUni(n)).OrderByDescending(PackageVersion).ToList();
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer); }
        }

        // "Microsoft.DesktopAppInstaller_1.30.319.0_x64__8wekyb3d8bbwe"
        private static Version PackageVersion(string name)
        {
            Version version;
            string[] parts = name.Split('_');
            return parts.Length > 1 && Version.TryParse(parts[1], out version) ? version : new Version(0, 0);
        }

        public bool CanNotify
        {
            get
            {
                const int accepts = 5, storeApp = 7;
                int state;
                return NativeMethods.SHQueryUserNotificationState(out state) != 0 || state == accepts || state == storeApp;
            }
        }

        public bool FullScreen
        {
            get
            {
                const int busy = 2, game = 3, presentation = 4;
                int state;
                return NativeMethods.SHQueryUserNotificationState(out state) == 0 && (state == busy || state == game || state == presentation);
            }
        }

        public bool FirmwarePending { get { return firmware || Exists(hive, firmwareKey); } }

        // Geçici (volatile) bir anahtar: program kapansa da durur, bilgisayar yeniden başlayınca Windows onu siler.
        // Windows Update'in RebootRequired anahtarı da böyledir.
        public void SetFirmwarePending()
        {
            firmware = true;
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (root.CreateSubKey(firmwareKey, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryOptions.Volatile)) { }
            }
            catch (Exception e)
            {
                if (!(e is UnauthorizedAccessException || e is System.Security.SecurityException || e is IOException)) throw;
                Journal.Write("Bekleyen aygıt yazılımı kaydedilemedi", e);
            }
        }

        // Environment.OSVersion uyumluluk modunda ve bildirimi olmayan programlarda eski bir sürüm söyler.
        public int Build
        {
            get
            {
                int build;
                string text = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", null) as string;
                return int.TryParse(text, out build) ? build : Environment.OSVersion.Version.Build;
            }
        }

        public AccountMatch Account { get { return account.Value; } }

        public bool RestartPending
        {
            get
            {
                return Exists(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")
                    || Exists(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending");
            }
        }

        private static bool Exists(RegistryHive hive, string path)
        {
            using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (RegistryKey key = root.OpenSubKey(path)) return key != null;
        }

        public bool OnBattery
        {
            get { return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline; }
        }

        public uint? DeviceProblem(string deviceId)
        {
            const uint hasProblem = 0x400;
            uint instance, status, problem;
            if (NativeMethods.CM_Locate_DevNode(out instance, deviceId, 0) != 0
                || NativeMethods.CM_Get_DevNode_Status(out status, out problem, instance, 0) != 0) return null;
            return (status & hasProblem) == 0 ? 0 : problem;
        }

        public HashSet<string> PackagesInUse()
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

        public string StoreFolder(string inf)
        {
            StringBuilder path = new StringBuilder(520);
            int needed;
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF", inf);
            return NativeMethods.SetupGetInfDriverStoreLocation(file, IntPtr.Zero, null, path, path.Capacity, out needed)
                ? Path.GetDirectoryName(path.ToString()) : null;
        }

        // Uyku isteği, onu veren iş parçacığına bağlıdır; ikisi de arayüzden çağrılır.
        public void KeepAwake(IntPtr window, string reason)
        {
            const uint continuous = 0x80000000, systemRequired = 1;
            NativeMethods.SetThreadExecutionState(continuous | systemRequired);
            if (window != IntPtr.Zero) NativeMethods.ShutdownBlockReasonCreate(window, reason);
        }

        public void AllowSleep(IntPtr window)
        {
            const uint continuous = 0x80000000;
            NativeMethods.SetThreadExecutionState(continuous);
            if (window != IntPtr.Zero) NativeMethods.ShutdownBlockReasonDestroy(window);
        }

        // Bu oturumu açan kullanıcı Windows'a sorulur. Masaüstünü çalıştıran programa bakılmaz:
        // o program kapalı olabilir ya da bilgisi okunamayabilir.
        private static AccountMatch ReadAccount()
        {
            const int userName = 5, domainName = 7;
            using (WindowsIdentity current = WindowsIdentity.GetCurrent())
            {
                string user = SessionText(userName);
                AccountMatch match = CompareAccounts(user == "" ? "" : SessionText(domainName) + "\\" + user, current.Name, current.User, FindAccount, SignedInUser);
                if (match == AccountMatch.Other) Journal.Write("Program, oturumu açandan başka bir hesapla çalışıyor");
                if (match == AccountMatch.Unknown) Journal.Write("Oturumu açan hesap anlaşılamadı, başka bir hesap sayılıyor");
                return match;
            }
        }

        // Adlar farklı yazılmış olabilir (AAD, etki alanının kısa ve uzun adı); o zaman kimlik numaraları karşılaştırılır.
        internal static AccountMatch CompareAccounts(string session, string current, SecurityIdentifier currentId, Func<string, SecurityIdentifier> find, Func<SecurityIdentifier> signedIn)
        {
            if (session == "") return AccountMatch.Unknown;
            if (session.Equals(current, StringComparison.OrdinalIgnoreCase)) return AccountMatch.Same;
            SecurityIdentifier id = find(session) ?? signedIn();
            return id == null || currentId == null ? AccountMatch.Unknown : id.Equals(currentId) ? AccountMatch.Same : AccountMatch.Other;
        }

        private static SecurityIdentifier FindAccount(string name)
        {
            try { return (SecurityIdentifier)new NTAccount(name).Translate(typeof(SecurityIdentifier)); }
            catch (IdentityNotMappedException) { return null; }
            catch (SystemException) { return null; }    // Etki alanına ulaşılamıyor
        }

        // Windows adın yalnızca ilk 20 karakterini verir; uzun bir Entra ID adı bu yüzden bulunamaz. Oturum açma
        // ekranı, oturumdaki kullanıcının kimlik numarasını da yazar. Belgelenmemiş olduğu için son çaredir.
        private static SecurityIdentifier SignedInUser()
        {
            int session;
            using (System.Diagnostics.Process process = System.Diagnostics.Process.GetCurrentProcess()) session = process.SessionId;
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\SessionData\" + session))
                {
                    string id = key == null ? null : key.GetValue("LoggedOnUserSID") as string;
                    return string.IsNullOrEmpty(id) ? null : new SecurityIdentifier(id);
                }
            }
            catch (ArgumentException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.Security.SecurityException) { return null; }
        }

        private static string SessionText(int what)
        {
            const int currentSession = -1;
            IntPtr text;
            int size;
            if (!NativeMethods.WTSQuerySessionInformation(IntPtr.Zero, currentSession, what, out text, out size)) return "";
            try { return System.Runtime.InteropServices.Marshal.PtrToStringUni(text) ?? ""; }
            finally { NativeMethods.WTSFreeMemory(text); }
        }
    }
}
