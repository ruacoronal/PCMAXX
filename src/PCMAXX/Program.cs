using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace PCMAXX
{
    public static class Program
    {
        public const string BackgroundArgument = "/arkaplan";    // Pencere açmadan tarar, yeni sürücü varsa bildirir
        public const string MaintenanceArgument = "/bakim";     // Pencere açmadan haftalık bakımı yapar
        public const string SetupArgument = "/kur";             // Kurulum penceresi
        public const string RemoveArgument = "/kaldir";          // Kaldırma penceresi; Windows'un program listesi bununla açar
        public const string PortableArgument = "/kurmadan";      // Adı "Setup" içerse de programın kendisi açılır
        public const string SilentArgument = "/sessiz";         // /kur ya da /kaldir ile: pencere açmaz, sonucu çıkış koduyla bildirir
        public const string DeleteSettingsArgument = "/ayarlarisil";    // /kaldir /sessiz ile: ayarları da siler
        public const string PageArgument = "/sayfa:";           // Bildirimden açılınca gösterilecek sayfa
        public const string UpdatedArgument = "/guncellendi:";     // Kendini güncelledikten sonraki ilk açılış; ardından eski sürüme haber verilecek ad
        public const string NotUpdatedArgument = "/guncellenemedi";    // Yeni sürüm açılamadı, eskisi geri geldi
        private const string QuietArgument = "/sorma";           // Yönetici izni istemez
        private const string MutexName = @"Local\PCMAXX";

        public static string Location { get { return Assembly.GetExecutingAssembly().Location; } }
        public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        [STAThread]
        public static int Main(string[] arguments)
        {
            Journal.Path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Settings.DefaultPath), "kayit.txt");
            AppDomain.CurrentDomain.UnhandledException += (sender, e) => Journal.Write("Program kapandı", e.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (sender, e) => { Journal.Write("Arka plandaki bir işte hata", e.Exception); e.SetObserved(); };

            if (arguments.Contains(BackgroundArgument) || arguments.Contains(MaintenanceArgument)) { ScanInBackground(arguments.Contains(MaintenanceArgument)); return 0; }

            bool elevated = IsElevated(), remove = arguments.Contains(RemoveArgument);
            if (IsSilent(arguments)) return RunSilently(arguments, new SystemTools(), Settings.Open(), elevated, IsRunning());
            if (!elevated && !arguments.Contains(QuietArgument) && Elevate(arguments)) return 0;
            Journal.Write("PCMAXX " + Version + " açıldı, Windows " + Environment.OSVersion.Version + (elevated ? ", yönetici" : ""));

            if (remove || arguments.Contains(SetupArgument) || (IsSetupName(Location) && !arguments.Contains(PortableArgument)))
            {
                Settings saved = Settings.Open();
                Lang.Use(saved.Language);
                StartApplication().Run(new SetupWindow(new SystemTools(), saved, remove, elevated));
                return 0;
            }

            string updated = arguments.Where(a => a.StartsWith(UpdatedArgument, StringComparison.Ordinal)).Select(a => a.Substring(UpdatedArgument.Length)).FirstOrDefault();
            bool first = false, handOver = false;
            System.Threading.Mutex running = null;
            // Güncellemeden sonra eski sürümün kilidi bırakması birkaç saniye sürebilir.
            for (int attempt = 0; !first && attempt < (updated == null && !arguments.Contains(NotUpdatedArgument) ? 1 : 40); attempt++)
            {
                if (attempt > 0) Thread.Sleep(250);
                if (running != null) running.Dispose();
                running = null;
                try { running = new System.Threading.Mutex(true, MutexName, out first); }
                catch (UnauthorizedAccessException) { }    // Yönetici olarak açılmış bir kopya var
            }
            using (running)
            {
                if (!first) { ShowOther(); return 0; }
                Settings settings = Settings.Open();
                Lang.Use(settings.Language);
                Platform platform = new Platform();
                MainWindow window = new MainWindow(new Engine(platform), new SystemTools(platform), new SystemMonitor(), settings, elevated)
                {
                    StartPage = AskedPage(arguments), UpdateNews = updated != null ? UpdateNews.Updated : arguments.Contains(NotUpdatedArgument) ? UpdateNews.Failed : UpdateNews.None
                };
                window.ContentRendered += delegate { if (updated != null) SelfUpdate.SignalOpened(updated); };
                window.HandOver = () => handOver = true;
                StartApplication().Run(window);
            }
            if (handOver && !SelfUpdate.HandOver(Location, id => Process.Start(Location, QuietArgument + " " + PortableArgument + " " + UpdatedArgument + id), TimeSpan.FromSeconds(60)))
                using (Process.Start(Location, QuietArgument + " " + PortableArgument + " " + NotUpdatedArgument)) { }
            return 0;
        }

        // Yakalanmayan bir hata ya da Windows'un kapanması süren bir sürücü kurulumunu yarıda bırakmamalı.
        private static Application StartApplication()
        {
            Application application = new Application();
            Protect(application);
            return application;
        }

        internal static void Protect(Application application)
        {
            application.DispatcherUnhandledException += (sender, e) =>
            {
                Journal.Write("Beklenmeyen hata", e.Exception);
                MainWindow window = application.MainWindow as MainWindow;
                if (window == null || !window.IsLoaded) return;    // Açılamayan program sessizce asılı kalmasın
                e.Handled = true;
                window.ShowFailure(e.Exception);
            };
            // Windows kapanırken ya da oturum kapanırken sorar. İptal edilmezse program, süren kurulumla birlikte kapanırdı.
            application.SessionEnding += (sender, e) =>
            {
                if (!application.Windows.OfType<MainWindow>().Any(w => w.Working) && !application.Windows.OfType<SetupWindow>().Any(w => w.Working)) return;
                e.Cancel = true;
                Journal.Write("Windows kapanmak istedi, süren iş bitmediği için durduruldu");
            };
        }

        internal static bool IsSilent(string[] arguments)
        {
            return arguments.Contains(SilentArgument) && (arguments.Contains(RemoveArgument) || arguments.Contains(SetupArgument));
        }

        internal static int RunSilently(string[] arguments, SystemTools tools, Settings settings, bool elevated, bool running)
        {
            return SilentSetup.Run(tools, settings, arguments.Contains(RemoveArgument), arguments.Contains(DeleteSettingsArgument), elevated, running);
        }

        public static bool IsElevated()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        // "PCMAXX-Setup.exe" ya da "PCMAXX-Setup (1).exe" gibi
        public static bool IsSetupName(string path)
        {
            return System.IO.Path.GetFileNameWithoutExtension(path).IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Ana pencere açık mı
        public static bool IsRunning()
        {
            try
            {
                System.Threading.Mutex running;
                if (!System.Threading.Mutex.TryOpenExisting(MutexName, out running)) return false;
                running.Dispose();
                return true;
            }
            catch (UnauthorizedAccessException) { return true; }
        }

        // Kullanıcı izin vermezse false döner; program o zaman sürücü değiştiren işler kapalı açılır.
        public static bool Elevate(params string[] arguments)
        {
            try
            {
                using (Process.Start(new ProcessStartInfo(Location, string.Join(" ", new[] { QuietArgument }.Concat(arguments.Where(a => ownArguments.Contains(a) || AskedPage(new[] { a }) != null)))) { UseShellExecute = true, Verb = "runas" })) { }
                return true;
            }
            catch (Win32Exception) { return false; }
        }

        // Yalnızca bilinen sayfa adları kabul edilir.
        internal static string AskedPage(string[] arguments)
        {
            string found = arguments.FirstOrDefault(a => a.StartsWith(PageArgument, StringComparison.Ordinal));
            return found != null && MainWindow.Pages.Contains(found.Substring(PageArgument.Length)) ? found.Substring(PageArgument.Length) : null;
        }

        private static readonly string[] ownArguments = { SetupArgument, RemoveArgument, PortableArgument };

        private static void ShowOther()
        {
            using (Process current = Process.GetCurrentProcess())
                foreach (Process other in Process.GetProcesses().Where(p => p.ProcessName.StartsWith("PCMAXX", StringComparison.OrdinalIgnoreCase)))
                    using (other)
                    {
                        if (other.Id == current.Id || other.MainWindowHandle == IntPtr.Zero) continue;
                        const int restore = 9;
                        NativeMethods.ShowWindow(other.MainWindowHandle, restore);
                        NativeMethods.SetForegroundWindow(other.MainWindowHandle);
                    }
        }

        private static void ScanInBackground(bool maintenance)
        {
            int id;
            using (Process current = Process.GetCurrentProcess()) id = current.Id;
            using (BackgroundSignal close = new BackgroundSignal(id))
            {
                close.WhenWanted(() => Environment.Exit(0));    // Tarama yalnızca okur, yarıda kesilebilir
                Platform platform = new Platform();
                Notice notice;
                try
                {
                    Lang.Use(Settings.Open().Language);
                    SystemTools tools = new SystemTools(platform);
                    string maintained = null;
                    if (maintenance)
                    {
                        // Dosya silerken yarıda kesilmek zararsızdır: kalanlar bir sonraki haftaya kalır.
                        Maintenance weekly = new Maintenance(tools, platform, Settings.DefaultPath);
                        if (!weekly.Run(IsRunning)) return;
                        maintained = weekly.Result;
                    }
                    notice = new Watch(new Engine(platform), tools, platform, Settings.DefaultPath).Run(maintained);
                }
                catch (Exception e) { Journal.Write("Arka plan taraması", e); return; }
                close.StopWaiting();
                if (notice != null) Show(notice, platform, close);
            }
        }

        private static void Show(Notice notice, Platform platform, BackgroundSignal close)
        {
            Application application = StartApplication();
            application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            NoticeHost host = new NoticeHost
            {
                Create = () => new NoticeWindow(notice, Settings.Load(Settings.DefaultPath)), CanShow = () => platform.Machine.CanNotify, CloseWanted = () => close.Wanted,
                Open = page => { using (Process.Start(Location, PageArgument + page)) { } },
                Mute = () => Settings.Change(Settings.DefaultPath, s => s.MutedUntil = DateTime.Today.AddDays(1)), Quit = application.Shutdown
            };
            application.Startup += delegate { host.Start(); };
            application.Run();
        }
    }
}
