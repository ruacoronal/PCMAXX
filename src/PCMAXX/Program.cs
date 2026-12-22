using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;

namespace PCMAXX
{
    public static class Program
    {
        public const string BackgroundArgument = "/arkaplan";    // Pencere açmadan tarar, yeni sürücü varsa bildirir
        public const string SetupArgument = "/kur";             // Kurulum penceresi
        public const string RemoveArgument = "/kaldir";          // Kaldırma penceresi; Windows'un program listesi bununla açar
        public const string PortableArgument = "/kurmadan";      // Adı "Setup" içerse de programın kendisi açılır
        private const string QuietArgument = "/sorma";           // Yönetici izni istemez
        private const string MutexName = @"Local\PCMAXX";

        public static string Location { get { return Assembly.GetExecutingAssembly().Location; } }
        public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        [STAThread]
        public static void Main(string[] arguments)
        {
            if (arguments.Contains(BackgroundArgument)) { ScanInBackground(); return; }

            bool elevated = IsElevated();
            if (!elevated && !arguments.Contains(QuietArgument) && Elevate(arguments)) return;

            bool remove = arguments.Contains(RemoveArgument);
            if (remove || arguments.Contains(SetupArgument) || (IsSetupName(Location) && !arguments.Contains(PortableArgument)))
            {
                Settings saved = Settings.Open();
                Lang.Use(saved.Language);
                new Application().Run(new SetupWindow(new SystemTools(), saved, remove, elevated));
                return;
            }

            bool first = false;
            System.Threading.Mutex running = null;
            try { running = new System.Threading.Mutex(true, MutexName, out first); }
            catch (UnauthorizedAccessException) { }    // Yönetici olarak açılmış bir kopya var
            using (running)
            {
                if (!first) { ShowOther(); return; }
                Settings settings = Settings.Open();
                Lang.Use(settings.Language);
                new Application().Run(new MainWindow(new Engine(), new SystemTools(), new SystemMonitor(), settings, elevated));
            }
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

        // Kullanıcı izin vermezse false döner; program o zaman yalnızca okuyan haliyle açılır.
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

        private static void ScanInBackground()
        {
            int count;
            try
            {
                Settings settings = Settings.Open();
                Lang.Use(settings.Language);
                Engine engine = new Engine();
                Inventory inventory = engine.ReadInventory(delegate { });
                List<UpdateItem> updates = engine.SearchUpdates();
                Engine.Match(inventory, updates);
                count = updates.Count(u => u.Selected && !settings.IsSkipped(u));
                settings.LastScan = DateTime.Now;
                settings.Save();
            }
            catch (Exception) { return; }    // İnternet yoksa sessizce bir sonraki güne kalır
            if (count == 0) return;

            using (System.Drawing.Icon image = System.Drawing.Icon.ExtractAssociatedIcon(Location))
            using (System.Windows.Forms.NotifyIcon icon = new System.Windows.Forms.NotifyIcon { Icon = image, Text = "PCMAXX", Visible = true })
            using (System.Windows.Forms.Timer limit = new System.Windows.Forms.Timer { Interval = 10 * 60 * 1000 })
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
                icon.ShowBalloonTip(10000, Lang.T("{0} yeni sürücü var", count), Lang.T("İncelemek ve kurmak için tıklayın."), System.Windows.Forms.ToolTipIcon.Info);
                System.Windows.Forms.Application.Run();
            }
        }
    }
}
