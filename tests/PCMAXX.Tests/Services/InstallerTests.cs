using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace PCMAXX.Tests
{
    // Gerçek kurucu, geçici bir klasörde ve kullanıcı kayıt defterindeki geçici bir anahtarda çalışır.
    public static class InstallerTests
    {
        private sealed class Place : IDisposable
        {
            public readonly TestFolder Folder = new TestFolder();
            public readonly string Keys = @"SOFTWARE\PCMAXX.Tests." + Guid.NewGuid().ToString("N");
            public readonly Installer Installer;

            public Place() { Installer = new Installer(Folder.At("Program"), Folder.At("Menü"), Folder.At("Masaüstü"), RegistryHive.CurrentUser, Keys); }

            public object Value(string key, string name)
            {
                using (RegistryKey found = Registry.CurrentUser.OpenSubKey(Keys + "\\" + key)) return found == null ? null : found.GetValue(name);
            }

            public int Files { get { return Directory.GetFiles(Folder.Path, "*", SearchOption.AllDirectories).Length; } }

            public void Dispose()
            {
                Registry.CurrentUser.DeleteSubKeyTree(Keys, false);
                Folder.Dispose();
            }
        }

        private static bool Command(string line)
        {
            using (Process process = Process.Start(new ProcessStartInfo("cmd.exe", "/d /c " + line) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
            {
                process.WaitForExit();
                return process.ExitCode == 0;
            }
        }

        private static bool IsMarked(string file) { return Command("more < \"" + file + ":Zone.Identifier\""); }

        [Test]
        public static void Installing_and_removing_leaves_nothing_behind()
        {
            using (Place place = new Place())
            {
                string source = place.Folder.Write("indirilen.exe", new byte[4096]);
                Check.That(Command("echo ZoneId=3>\"" + source + ":Zone.Identifier\"") && IsMarked(source), "internet işareti konur");
                Check.That(place.Installer.Read() == null, "henüz kurulu değil");

                place.Installer.Install(source, "1.2.3", true);
                InstallState state = place.Installer.Read();
                Check.That(state.Version == "1.2.3" && state.DesktopShortcut && File.Exists(state.Path), "kuruldu");
                Check.That(!IsMarked(state.Path), "internet işareti kurulu dosyaya geçmez");
                Check.That(File.Exists(place.Folder.At(@"Menü\PCMAXX.lnk")) && File.Exists(place.Folder.At(@"Masaüstü\PCMAXX.lnk")), "kısayollar");
                Check.Equal<object>("\"" + state.Path + "\" /kaldir", place.Value(@"Uninstall\PCMAXX", "UninstallString"));
                string[] quiet = ((string)place.Value(@"Uninstall\PCMAXX", "QuietUninstallString")).Split(new[] { "\" " }, StringSplitOptions.None);
                Check.Equal("\"" + state.Path, quiet[0]);
                FakeTools tools = new FakeTools { Installed = state };
                Check.That(Program.IsSilent(quiet[1].Split(' ')), "Windows'un sessiz kaldırması pencere açmaz");
                Check.Equal(0, Program.RunSilently(quiet[1].Split(' '), tools, new Settings(null), true, false));
                Check.Sequence(tools.Calls, "zamanla Off", "bakım False", "pcmaxx kaldır");
                Check.Equal<object>(4, place.Value(@"Uninstall\PCMAXX", "EstimatedSize"));
                Check.Equal<object>(state.Path, place.Value(@"App Paths\PCMAXX.exe", ""));

                place.Installer.Install(source, "1.3.0", false);
                Check.That(place.Installer.Read().Version == "1.3.0" && !place.Installer.Read().DesktopShortcut, "üzerine kurulur");

                Check.That(place.Installer.Remove(), "hemen silinir");
                Check.That(place.Installer.Read() == null && place.Value(@"App Paths\PCMAXX.exe", "") == null, "kayıtlar silinir");
                Check.Equal(1, place.Files, "yalnızca indirilen dosya kalır");
                Check.That(!Directory.Exists(place.Folder.At("Program")), "klasör silinir");
            }
        }

        [Test]
        public static void A_failed_first_install_is_undone()
        {
            using (Place place = new Place())
            {
                Check.Contains("kurulamadı", Check.Throws<UserException>(() => place.Installer.Install(place.Folder.At("yok.exe"), "1.0.0", true)).Message);
                Check.Equal(0, place.Files);
                Check.That(!Directory.Exists(place.Folder.At("Program")), "klasör kalmaz");
            }
        }

        [Test]
        public static async Task A_running_program_is_kept_until_it_closes()
        {
            using (Place place = new Place())
            {
                string source = Path.Combine(Environment.SystemDirectory, "ping.exe");
                place.Installer.Install(source, "1.0.0", false);
                string target = place.Installer.Target;
                Check.That(!place.Installer.IsOpen(), "henüz açık değil");
                using (Process running = Process.Start(new ProcessStartInfo(target, "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                {
                    try
                    {
                        Check.That(place.Installer.IsOpen(), "açık kopya görülür");
                        Check.Contains("açık", Check.Throws<ProgramOpenException>(() => place.Installer.Install(source, "2.0.0", false)).Message);
                        Check.Equal("1.0.0", place.Installer.Read().Version);
                        Check.Equal(1, Directory.GetFiles(Path.GetDirectoryName(target)).Length, "yarım dosya kalmaz");

                        Check.That(!place.Installer.Remove(), "çalışan dosya silinemez");
                        File.WriteAllText(place.Folder.At(@"Program\kullanicinin.txt"), "");
                        place.Installer.DeleteLater();
                        await Task.Delay(300);
                        Check.That(File.Exists(target), "program kapanana kadar durur");
                    }
                    finally { running.Kill(); }
                }
                for (int i = 0; i < 100 && File.Exists(target); i++) await Task.Delay(100);
                Check.That(!File.Exists(target), "kapanınca silinir");
                await Task.Delay(500);
                Check.That(File.Exists(place.Folder.At(@"Program\kullanicinin.txt")), "başka dosyaya dokunulmaz");
            }
        }

        // Taramanın yerine geçen ping, kendi olayı istenince kapatılır; olayı olmayan kopya pencerelidir.
        [Test]
        public static async Task Only_the_background_scan_is_closed()
        {
            using (Place place = new Place())
            {
                place.Installer.Install(Path.Combine(Environment.SystemDirectory, "ping.exe"), "1.0.0", false);
                using (Process running = Process.Start(new ProcessStartInfo(place.Installer.Target, "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                {
                    try
                    {
                        place.Installer.CloseBackground();
                        Check.That(!running.HasExited && place.Installer.IsOpen(), "pencereli kopyaya dokunulmaz");
                        using (BackgroundSignal signal = new BackgroundSignal(running.Id))
                        {
                            Check.That(!signal.Wanted, "istenmeden kapanmaz");
                            signal.WhenWanted(() => running.Kill());
                            place.Installer.CloseBackground();
                            Check.That(signal.Wanted && running.HasExited && !place.Installer.IsOpen(), "kapanması beklenir");
                        }
                        Check.That(!BackgroundSignal.Ask(running.Id), "biten taramanın olayı kalmaz");
                    }
                    finally { if (!running.HasExited) running.Kill(); }
                }
                for (int i = 0; i < 50 && !place.Installer.Remove(); i++) await Task.Delay(100);
            }
        }

        [Test]
        public static void The_file_name_opens_the_setup_window()
        {
            Check.That(Program.IsSetupName(@"C:\İndirilenler\PCMAXX-Setup (1).exe") && Program.IsSetupName("PCMAXX-SETUP.EXE"), "kurulum adları");
            Check.That(!Program.IsSetupName(@"C:\Setup\PCMAXX.exe"), "klasörün adı sayılmaz");
        }
    }
}
