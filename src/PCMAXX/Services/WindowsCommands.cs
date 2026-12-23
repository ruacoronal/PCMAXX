using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace PCMAXX
{
    // Windows'un komut satırı araçlarını pencere açmadan çalıştırır.
    public sealed class WindowsCommands : ICommands
    {
        private readonly string memory;                 // Süren değişikliğin yazıldığı dosya; null: yazılmaz
        private readonly Lazy<Func<bool>> earlier;      // Program kapanmadan önce başlatılmış bir değişiklik sürüyor mu
        private volatile Process unfinished;            // Süresinde bitmeyen ve arkada bırakılan komut
        private string unfinishedProgram;

        public LateResult Late
        {
            get
            {
                Process process = unfinished;
                return process != null && process.HasExited ? new LateResult { Program = unfinishedProgram, Code = process.ExitCode } : null;
            }
        }

        public WindowsCommands(string memory = null)
        {
            this.memory = memory;
            earlier = new Lazy<Func<bool>>(ReadMemory);
        }

        public static string DefaultMemory { get { return Path.Combine(Path.GetDirectoryName(Settings.DefaultPath), MemoryName); } }
        public const string MemoryName = "komut.txt";

        public bool StillRunning
        {
            get
            {
                Process process = unfinished;
                return (process != null && !process.HasExited) || earlier.Value();
            }
        }

        // Komut, onu başlatan program kapansa da sürer. Yeniden açılan program üstüne ikincisini başlatmasın
        // diye süreç numarası ve başlama anı yazılır; numara tek başına yetmez, Windows onu yeniden kullanır.
        private void Remember(Process process, string name)
        {
            if (memory == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(memory));
                File.WriteAllText(memory, process.Id + "|" + process.StartTime.ToUniversalTime().Ticks + "|" + name);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (Win32Exception) { }
            catch (InvalidOperationException) { }    // Hemen bitmiş
        }

        private void Forget()
        {
            if (memory == null) return;
            try { File.Delete(memory); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private Func<bool> ReadMemory()
        {
            Func<bool> nothing = () => false;
            try
            {
                if (memory == null || !File.Exists(memory)) return nothing;
                string[] parts = File.ReadAllText(memory).Split('|');
                int id;
                long started;
                if (parts.Length != 3 || !int.TryParse(parts[0], out id) || !long.TryParse(parts[1], out started) || !IsAlive(id, started, parts[2])) return nothing;
                Journal.Write(parts[2] + " önceki açılıştan beri sürüyor");
                return () => IsAlive(id, started, parts[2]);
            }
            catch (IOException) { return nothing; }
            catch (UnauthorizedAccessException) { return nothing; }
        }

        private static bool IsAlive(int id, long started, string name)
        {
            try
            {
                using (Process process = Process.GetProcessById(id))
                {
                    if (!process.ProcessName.Equals(Path.GetFileNameWithoutExtension(name), StringComparison.OrdinalIgnoreCase)) return false;
                    try { return !process.HasExited && process.StartTime.ToUniversalTime().Ticks == started; }
                    catch (Win32Exception) { return true; }    // Yönetici izniyle çalışıyor, ayrıntısı okunamıyor
                }
            }
            catch (ArgumentException) { return false; }    // Bitmiş
            catch (InvalidOperationException) { return false; }
        }

        public int Run(string program, string arguments, TimeSpan limit, out string output)
        {
            return Run(program, arguments, limit, false, false, out output);
        }

        public int Change(string program, string arguments, TimeSpan limit, out string output, bool asUser = false)
        {
            if (StillRunning) throw Unfinished(program);    // İki kurulum üst üste binmesin
            unfinished = null;    // Öncekinin sonucu artık sorulmaz
            int code = Run(program, arguments, limit, true, asUser, out output);
            Forget();
            return code;
        }

        private int Run(string program, string arguments, TimeSpan limit, bool changes, bool asUser, out string output)
        {
            ProcessStartInfo start = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, program),
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Path.IsPathRooted(program) ? Encoding.UTF8 : Encoding.GetEncoding(NativeMethods.GetOEMCP())    // winget UTF-8 yazar
            };
            program = Path.GetFileName(program);
            string command = program + " " + arguments;
            Stopwatch time = Stopwatch.StartNew();
            Process process = asUser ? UserProcess.Start(start.FileName, arguments, Environment.SystemDirectory, true) : Process.Start(start);
            if (process == null) throw new UserException(Lang.T("Kurulum kullanıcı izniyle başlatılamadı. Programı kendi içinden güncelleyin."));
            if (changes) Remember(process, program);
            // Çıktı ayrı okunur: tampon dolunca araç, araç bitmeyince de bu yöntem beklerdi.
            Task<string> reading = asUser ? Task.FromResult("") : process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit((int)limit.TotalMilliseconds))
            {
                Journal.Write(command + " -> " + (int)limit.TotalSeconds + " saniyede bitmedi, " + (changes ? "arkada sürüyor" : "durduruldu"));
                if (changes)    // Yarıda kesilen bir sürücü kurulumu cihazı çalışmaz bırakabilir
                {
                    unfinishedProgram = program;
                    unfinished = process;
                    process.Exited += delegate
                    {
                        Forget();
                        Journal.Write(command + " -> arkada bitti: " + process.ExitCode);
                    };
                    process.EnableRaisingEvents = true;
                    throw Unfinished(program);
                }
                using (process)
                {
                    try { process.Kill(); }
                    catch (InvalidOperationException) { }    // Tam bu sırada bitmiş
                    catch (Win32Exception) { }
                }
                throw new UserException(Lang.T("Windows komutu ({0}) zamanında bitmedi. Bilgisayarı yeniden başlatıp yeniden deneyin.", program));
            }
            using (process)
            {
                output = reading.Wait(5000) ? reading.Result : "";
                Journal.Write(command + " -> " + process.ExitCode + " (" + time.ElapsedMilliseconds + " ms)");
                return process.ExitCode;
            }
        }

        private static CommandStillRunningException Unfinished(string program)
        {
            if (Path.GetFileName(program).Equals("winget.exe", StringComparison.OrdinalIgnoreCase))
                return new CommandStillRunningException(Lang.T("Kurulum hâlâ sürüyor ve yarıda kesilmedi. Bilgisayarı kapatmayın; bitince sonucu burada yazacak."), false);
            return new CommandStillRunningException(Lang.T("Windows komutu ({0}) hâlâ sürüyor ve yarıda kesilmedi. Birkaç dakika bekleyin, sonra bilgisayarı yeniden başlatın.", program));
        }
    }
}
