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

            bool first = false;
            System.Threading.Mutex running = null;
            try { running = new System.Threading.Mutex(true, MutexName, out first); }
            catch (UnauthorizedAccessException) { }    // Yönetici olarak açılmış bir kopya var
            using (running)
            {
                if (!first) { ShowOther(); return 0; }
                Settings settings = Settings.Open();
                Lang.Use(settings.Language);
                Platform platform = new Platform();
                StartApplication().Run(new MainWindow(new Engine(platform), new SystemTools(platform), new SystemMonitor(), settings, elevated));
            }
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
                using (Process.Start(new ProcessStartInfo(Location, string.Join(" ", new[] { QuietArgument }.Concat(arguments.Where(ownArguments.Contains)))) { UseShellExecute = true, Verb = "runas" })) { }
                return true;
            }
            catch (Win32Exception) { return false; }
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

        internal static int CountUpdates(Engine engine, Settings settings, string path)
        {
            Inventory inventory = engine.ReadInventory(delegate { });
            engine.RecordDrivers(inventory);    // İnternet olmasa da kaydedilir
            List<UpdateItem> updates = engine.SearchUpdates();
            Engine.Match(inventory, updates);
            Settings.Change(path, s => s.LastScan = DateTime.Now);    // Tarama sürerken değişen ayarlar korunur
            return updates.Count(u => u.Recommended && !settings.IsSkipped(u));
        }

        private static void ScanInBackground(bool maintenance)
        {
            int id;
            using (Process current = Process.GetCurrentProcess()) id = current.Id;
            using (BackgroundSignal close = new BackgroundSignal(id))
            {
                close.WhenWanted(() => Environment.Exit(0));    // Tarama yalnızca okur, yarıda kesilebilir
                int count;
                try
                {
                    Settings settings = Settings.Open();
                    Lang.Use(settings.Language);
                    Platform platform = new Platform();
                    if (maintenance)
                    {
                        // Dosya silerken yarıda kesilmek zararsızdır: kalanlar bir sonraki haftaya kalır.
                        if (!new Maintenance(new SystemTools(platform), platform, Settings.DefaultPath).Run(IsRunning)) return;
                    }
                    count = CountUpdates(new Engine(platform), settings, Settings.DefaultPath);
                }
                catch (Exception e) { Journal.Write("Arka plan taraması", e); return; }    // İnternet yoksa sessizce bir sonraki güne kalır
                close.StopWaiting();
                if (count > 0) Notify(count, close);
            }
        }

        private static void Notify(int count, BackgroundSignal close)
        {
            using (System.Drawing.Icon image = System.Drawing.Icon.ExtractAssociatedIcon(Location))
            using (System.Windows.Forms.NotifyIcon icon = new System.Windows.Forms.NotifyIcon { Icon = image, Text = "PCMAXX", Visible = true })
            using (System.Windows.Forms.Timer limit = new System.Windows.Forms.Timer { Interval = 10 * 60 * 1000 })
            using (System.Windows.Forms.Timer wanted = new System.Windows.Forms.Timer { Interval = 500 })
            {
                EventHandler open = delegate
                {
                    using (Process.Start(Location)) { }
                    System.Windows.Forms.Application.ExitThread();
                };
                icon.BalloonTipClicked += open;
                icon.Click += open;
                limit.Tick += delegate { System.Windows.Forms.Application.ExitThread(); };
                limit.Start();
                wanted.Tick += delegate { if (close.Wanted) System.Windows.Forms.Application.ExitThread(); };    // Simge de silinsin
                wanted.Start();
                icon.ShowBalloonTip(10000, Lang.T("{0} yeni sürücü var", count), Lang.T("İncelemek ve kurmak için tıklayın."), System.Windows.Forms.ToolTipIcon.Info);
                System.Windows.Forms.Application.Run();
            }
        }
    }
}
