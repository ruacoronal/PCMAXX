using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace PCMAXX.Tests
{
    public static class CommandTests
    {
        private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

        [Test]
        public static void Exit_code_and_output_are_returned()
        {
            string output;
            Check.Equal(7, new WindowsCommands().Run("cmd.exe", "/c echo merhaba & exit 7", Long, out output));
            Check.Contains("merhaba", output);
        }

        [Test]
        public static void A_hanging_command_is_stopped()
        {
            string output;
            Stopwatch time = Stopwatch.StartNew();
            WindowsCommands commands = new WindowsCommands();
            UserException error = Check.Throws<UserException>(() => commands.Run("ping.exe", "-n 30 127.0.0.1", TimeSpan.FromMilliseconds(400), out output));
            Check.Contains("ping.exe", error.Message);
            Check.That(time.Elapsed.TotalSeconds < 10, "beklemeye devam etti");
            Check.That(!(error is CommandStillRunningException) && !commands.StillRunning, "okuyan komut arkada bırakılmaz");
        }

        // Program kapanınca komut sürer; yeniden açılan program (burada ikinci nesne) onu tanımalı.
        [Test]
        public static async Task A_command_left_running_is_remembered_by_the_next_start()
        {
            using (TestFolder folder = new TestFolder())
            {
                string output, memory = folder.At(@"PCMAXX\komut.txt");
                WindowsCommands before = new WindowsCommands(memory);
                Check.Equal(0, before.Change("cmd.exe", "/d /c exit 0", Long, out output));
                Check.That(!File.Exists(memory), "biten komut hatırlanmaz");
                Check.Throws<CommandStillRunningException>(() => before.Change("cmd.exe", "/d /c ping -n 4 127.0.0.1 >nul", TimeSpan.FromMilliseconds(200), out output));

                WindowsCommands after = new WindowsCommands(memory);
                Check.That(after.StillRunning, "önceki açılışın komutu sürüyor");
                Check.Throws<CommandStillRunningException>(() => after.Change("cmd.exe", "/d /c exit 0", Long, out output));

                string[] parts = File.ReadAllText(memory).Split('|');
                string reused = folder.Write("yeniden.txt", parts[0] + "|" + (long.Parse(parts[1]) - 1) + "|" + parts[2]);
                Check.That(!new WindowsCommands(reused).StillRunning, "aynı numarayı almış başka bir süreç sayılmaz");
                Check.That(!new WindowsCommands(folder.Write("bozuk.txt", "abc")).StillRunning, "bozuk dosya");

                for (int i = 0; i < 100 && (after.StillRunning || File.Exists(memory)); i++) await Task.Delay(100);
                Check.That(!after.StillRunning && !File.Exists(memory), "bitince unutulur");
                Check.Equal(4, after.Change("cmd.exe", "/d /c exit 4", Long, out output));
            }
        }

        [Test]
        public static void No_driver_work_starts_while_a_command_is_running()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Commands.StillRunning = true;
                Check.Throws<CommandStillRunningException>(() => new Engine(fake.Platform).Install(new UpdateItem(), delegate { }));
                Check.Throws<CommandStillRunningException>(() => new SystemTools(fake.Platform).RollBack(new DriverItem { DeviceId = @"PCMAXX\OLMAYAN_CIHAZ" }));
                fake.Commands.Done();
            }
        }

        [Test]
        public static async Task A_changing_command_is_never_cut_short()
        {
            using (TestFolder folder = new TestFolder())
            {
                string output, proof = folder.At("bitti.txt");
                WindowsCommands commands = new WindowsCommands();
                Check.Throws<CommandStillRunningException>(() => commands.Change("cmd.exe", "/d /c ping -n 3 127.0.0.1 >nul & echo tamam> \"" + proof + "\"", TimeSpan.FromMilliseconds(200), out output));
                Check.That(commands.StillRunning && !File.Exists(proof), "komut arkada sürer");
                Check.Throws<CommandStillRunningException>(() => commands.Change("cmd.exe", "/d /c exit 0", Long, out output));    // Üstüne ikincisi başlamaz
                for (int i = 0; i < 100 && commands.StillRunning; i++) await Task.Delay(100);
                Check.That(!commands.StillRunning && File.Exists(proof), "yarıda kesilmeden biter");
                Check.That(commands.Late.Program == "cmd.exe" && commands.Late.Code == 0, "gerçek sonucu sonradan öğrenilir");
                Check.Equal(4, commands.Change("cmd.exe", "/d /c exit 4", Long, out output), "sonra yenisi çalışır");
                Check.That(commands.Late == null, "eski sonuç yenisinin sanılmaz");
            }
        }

        [Test]
        public static void The_journal_records_commands_and_starts_over_when_full()
        {
            string before = Journal.Path;
            using (TestFolder folder = new TestFolder())
                try
                {
                    Journal.Path = folder.At(@"alt\kayit.txt");
                    string output;
                    new WindowsCommands().Run("cmd.exe", "/c exit 3", Long, out output);
                    Check.Contains("cmd.exe /c exit 3 -> 3", File.ReadAllText(Journal.Path));
                    Journal.Write(new string('x', 600 * 1024));
                    Journal.Write("yeni dosya", new InvalidOperationException("neden"));
                    Check.Contains("neden", File.ReadAllText(Journal.Path));
                    Check.That(new FileInfo(Journal.Path).Length < 1024 && new FileInfo(Journal.OldPath).Length > 600 * 1024, "eskisi yana alınır");
                }
                finally { Journal.Path = before; }
        }
    }
}
