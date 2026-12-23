using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;

namespace PCMAXX
{
    // Programın Windows'u okuduğu ve değiştirdiği yerler. Testler bunların sahtesini verir;
    // böylece hiçbir test gerçek bir komut çalıştırmaz, hizmet durdurmaz ya da görev kurmaz.
    public sealed class Platform
    {
        public ICommands Commands = new WindowsCommands(WindowsCommands.DefaultMemory);
        public IServices Services = new WindowsServices();
        public ITasks Tasks = new WindowsTasks();
        public IMachine Machine = new WindowsMachine();
        public IClock Clock = new WindowsClock();
        public IRecords Records = new WindowsRecords();
        public IDisks Disks = new WindowsDisks();
        public INetwork Network = new WindowsNetwork();
        public DriverLog DriverLog = new DriverLog(DriverLog.DefaultPath);
        public Folders Folders = new Folders();

        // pnputil dışındaki yollarla sürücü değiştiren işlerin başında çağrılır; pnputil'inkilere Change bakar.
        public void RequireIdle()
        {
            if (Commands.StillRunning) throw new CommandStillRunningException(StillRunningText);
        }

        public static string StillRunningText { get { return Lang.T("Arka planda başlamış bir kurulum hâlâ sürüyor. Birkaç dakika bekleyin; yarıda kesilirse cihaz ya da program çalışmayabilir."); } }
    }

    public interface ICommands
    {
        // İkisi de System32'deki ya da tam yolu verilen bir programı çalıştırır ve çıkış kodunu döndürür.
        // Run yalnızca okuyan komutlar içindir: süre aşılırsa komut durdurulur, UserException verilir.
        int Run(string program, string arguments, TimeSpan limit, out string output);
        // Change sistemi değiştirenler içindir: süre aşılırsa komut yarıda kesilmez, CommandStillRunningException verilir.
        // asUser: yönetici olarak çalışırken komutu masaüstünün kullanıcısı olarak çalıştırır; çıktısı okunmaz.
        int Change(string program, string arguments, TimeSpan limit, out string output, bool asUser = false);
        bool StillRunning { get; }                  // Süresini aşan ya da program kapanınca geride kalan bir Change sürüyor
        LateResult Late { get; }                    // Süresini aşan son Change'in sonucu; henüz bitmediyse ya da öyle bir şey yoksa null
    }

    public sealed class LateResult
    {
        public string Program;    // "winget.exe"
        public int Code;
    }

    // Hizmet bu bilgisayarda yoksa InvalidOperationException, süre aşılırsa ServiceProcess.TimeoutException verirler.
    public interface IServices
    {
        bool IsStopped(string name);
        bool IsRunning(string name);
        List<string> RunningDependents(string name);
        void Stop(string name, TimeSpan limit);     // Bağımlı hizmetleri de durdurur
        void Start(string name, TimeSpan limit);
        List<ServiceEntry> All();
        void SetStart(string name, ServiceStart start);
        // PCMAXX'in kapattığı hizmetin önceki başlangıç türü. null: kapatmadı
        ServiceStart? Remembered(string name);
        void Remember(string name, ServiceStart? start);
    }

    // Bir programın Windows'a kaydettiği hizmet
    public sealed class ServiceEntry
    {
        public string Name = "", Title = "", Command = "";
        public ServiceStart Start;
    }

    // Delayed: Windows açıldıktan bir süre sonra
    public enum ServiceStart { Automatic, Delayed, Manual, Disabled }

    // Görev Zamanlayıcı
    public interface ITasks
    {
        void Register(string name, string xml);
        void Delete(string name);                   // Görev yoksa bir şey yapmaz
        List<TaskEntry> All();                      // Windows'un kendi görevleri hariç
        void SetEnabled(string path, bool enabled);
    }

    public enum TaskMoment { Other, Boot, Logon, Daily, Weekly }

    public sealed class TaskEntry
    {
        public string Path = "", Name = "", Author = "", Command = "";
        public bool Enabled;
        public TaskMoment Moment;
    }

    // Bu programın hesabı, oturumu açan kullanıcınınki mi
    public enum AccountMatch { Same, Other, Unknown }

    public interface IMachine
    {
        int Build { get; }                          // 19045 gibi
        bool RestartPending { get; }                // Yarım kalmış bir Windows güncellemesi var
        bool OnBattery { get; }
        AccountMatch Account { get; }
        uint? DeviceProblem(string deviceId);       // 0: çalışıyor, null: cihaz bağlı değil
        HashSet<string> PackagesInUse();            // oemXX.inf adları
        string StoreFolder(string inf);             // Bulunamazsa null
        void KeepAwake(IntPtr window, string reason);
        void AllowSleep(IntPtr window);
        bool FirmwarePending { get; }               // PCMAXX'in eklediği aygıt yazılımı yeniden başlatırken yazılacak
        void SetFirmwarePending();                  // Yeniden başlatınca kendiliğinden silinir
        bool Elevated { get; }
        string WingetPath { get; }                  // Microsoft'un program yükleyicisi; kurulu ya da güvenilir değilse null
        bool CanNotify { get; }                     // Oturum açık, ekran kilitli değil ve tam ekranda bir şey yok
        bool FullScreen { get; }                    // Oyun, sunu ya da film ekranın tamamını kaplıyor
    }

    public interface IClock
    {
        DateTime Now { get; }
        void Sleep(int milliseconds);
    }

    public sealed class WindowsClock : IClock
    {
        public DateTime Now { get { return DateTime.Now; } }
        public void Sleep(int milliseconds) { System.Threading.Thread.Sleep(milliseconds); }
    }

    // Temizliğin baktığı klasörler
    public sealed class Folders
    {
        public string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        public string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        public string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        public string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        public string Common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        public string Programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        public string Programs64 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        public string Drive = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        public string Temp = Path.GetTempPath().TrimEnd('\\');
        public string Users = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));    // Bütün hesapların klasörleri
        // Belgeler, Masaüstü gibi klasörlerin gerçek yerleri; kullanıcı onları başka bir diske taşımış olabilir.
        public string[] Personal = PersonalFolders();

        private static string[] PersonalFolders()
        {
            Environment.SpecialFolder[] known =
            {
                Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic,
                Environment.SpecialFolder.Favorites, Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.CommonDocuments, Environment.SpecialFolder.CommonPictures,
                Environment.SpecialFolder.CommonVideos, Environment.SpecialFolder.CommonMusic
            };
            string[] others = { "374DE290-123F-4565-9164-39C4925E467B", "4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4", "A52BBA46-E9E1-435F-B3D9-28DAA648C0F6" };    // İndirilenler, Kayıtlı Oyunlar, OneDrive
            return known.Select(Environment.GetFolderPath).Concat(others.Select(KnownFolder)).Where(f => !string.IsNullOrEmpty(f)).ToArray();
        }

        private static string KnownFolder(string id)
        {
            const uint doNotVerify = 0x4000;
            IntPtr path;
            int error = NativeMethods.SHGetKnownFolderPath(new Guid(id), doNotVerify, IntPtr.Zero, out path);
            try { return error == 0 ? Marshal.PtrToStringUni(path) : ""; }
            finally { Marshal.FreeCoTaskMem(path); }
        }
    }
}
