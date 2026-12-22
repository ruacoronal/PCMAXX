using System;
using System.IO;

namespace PCMAXX.Tests
{
    public static class AppTests
    {
        private static readonly string System32 = Environment.SystemDirectory;

        private static void Parses(string command, string file, string arguments)
        {
            Tuple<string, string> result = SystemTools.ParseUninstall(command);
            Check.Equal(file.ToLowerInvariant(), result.Item1.ToLowerInvariant(), command);
            Check.Equal(arguments, result.Item2, command);
        }

        [Test]
        public static void Uninstall_commands_are_split_correctly()
        {
            const string id = "{12345678-ABCD-1234-ABCD-1234567890AB}";
            string msi = Path.Combine(System32, "msiexec.exe");
            Parses("MsiExec.exe /X" + id, msi, "/X" + id);
            Parses("MsiExec.exe /I" + id, msi, "/X" + id);
            Parses("\"C:\\Windows\\System32\\msiexec.exe\" /i " + id + " /norestart", msi, "/X" + id);
            Parses("\"C:\\Program Files\\Örnek\\unins000.exe\"", @"C:\Program Files\Örnek\unins000.exe", "");
            Parses("\"C:\\Program Files\\Örnek\\un.exe\" /mode \"tam\"", @"C:\Program Files\Örnek\un.exe", "/mode \"tam\"");
            Parses(@"C:\Program Files (x86)\Oyun\uninst.exe /S", @"C:\Program Files (x86)\Oyun\uninst.exe", "/S");
            Parses(@"rundll32.exe dfshim.dll,ShArpMaintain x", Path.Combine(System32, "rundll32.exe"), "dfshim.dll,ShArpMaintain x");
        }

        [Test]
        public static void Install_dates_are_optional()
        {
            Check.Equal(new DateTime(2025, 3, 9), SystemTools.ParseInstallDate("20250309").Value);
            Check.That(SystemTools.ParseInstallDate("3/9/2025") == null && SystemTools.ParseInstallDate(null) == null, "biçimi bilinmeyen tarih gösterilmez");
        }

        [Test]
        public static void A_missing_uninstaller_is_reported()
        {
            using (TestFolder folder = new TestFolder())
                Check.Contains("bulunamadı", Check.Throws<UserException>(() => new SystemTools().Uninstall(new InstalledApp { Name = "x", Command = "\"" + folder.At("yok.exe") + "\"" })).Message);
        }

        [Test]
        public static void The_programs_own_uninstaller_is_run_and_waited_for()
        {
            using (TestFolder folder = new TestFolder())
            {
                string mark = folder.At("çalıştı.txt");
                // whoami kısa sürer ve hiçbir şeyi değiştirmez; cmd yalnızca testin klasörüne yazar
                new SystemTools().Uninstall(new InstalledApp { Name = "x", Command = "\"" + Path.Combine(System32, "cmd.exe") + "\" /c whoami > \"" + mark + "\"" });
                Check.That(File.Exists(mark), "kaldırıcı bitmeden dönülmez");
            }
        }
    }
}
