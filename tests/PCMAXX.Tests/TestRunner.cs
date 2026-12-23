using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace PCMAXX.Tests
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute
    {
        public bool Machine;    // Gerçek bilgisayarı okur, yalnızca --machine ile çalışır
    }

    // NuGet paketi gerektirmeyen küçük test çalıştırıcısı. [Test] ile işaretli, parametresiz
    // yöntemleri tek bir WPF arayüz iş parçacığında sırayla çalıştırır.
    //
    //   PCMAXX.Tests.exe                      bütün testler
    //   PCMAXX.Tests.exe Disk                 adında "Disk" geçenler
    //   PCMAXX.Tests.exe --machine            ayrıca bu bilgisayarı okuyanlar (hiçbir şeyi değiştirmez)
    //   PCMAXX.Tests.exe --culture=en-US      başka bir Windows diliyle (varsayılan: tr-TR)
    //   PCMAXX.Tests.exe --screenshots klasör örnek verilerle ekran görüntüleri (--english: İngilizce)
    public static class TestRunner
    {
        [STAThread]
        public static int Main(string[] arguments)
        {
            string signal = arguments.Where(a => a.StartsWith("--signal=", StringComparison.Ordinal)).Select(a => a.Substring(9)).FirstOrDefault();
            if (signal != null)    // Güncellenmiş programın yerine geçer: açıldığını bildirir ve biraz çalışır
            {
                SelfUpdate.SignalOpened(signal);
                System.Threading.Thread.Sleep(300);
                return 0;
            }
            Console.OutputEncoding = new UTF8Encoding(false);
            // Türkçedeki I/ı ayrımı dile duyarlı karşılaştırma hatalarını ortaya çıkarır.
            string culture = arguments.Where(a => a.StartsWith("--culture=", StringComparison.Ordinal)).Select(a => a.Substring(10)).FirstOrDefault() ?? "tr-TR";
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

            // Arayüz dili testlerde Windows'unkinden bağımsızdır; --english ekran görüntüleri içindir.
            Lang.WindowsIsTurkish = () => true;
            Lang.Use(arguments.Contains("--english") ? LanguageChoice.English : LanguageChoice.Turkish);

            int failures = 0;
            bool finished = false;
            Application application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Program.Protect(application);    // Programın kendi hata yakalaması ve kapanma engeli denensin
            application.DispatcherUnhandledException += (sender, e) =>
            {
                if (Expected != null && e.Handled) { Expected.Add(e.Exception); return; }
                failures++;
                Console.WriteLine("  YAKALANMAYAN HATA " + e.Exception);
                e.Handled = true;
            };
            application.Startup += async delegate
            {
                int option = Array.IndexOf(arguments, "--screenshots");
                try
                {
                    if (option >= 0) await Screenshots.Save(arguments[option + 1]);
                    else failures += await RunAll(arguments.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal)), arguments.Contains("--machine"));
                }
                catch (Exception e)
                {
                    failures++;
                    Console.WriteLine(e);
                }
                finished = true;
                application.Shutdown(failures == 0 ? 0 : 1);
            };
            int code = application.Run();
            return finished ? code : 1;    // Testler bitmeden kapanan program başarılı sayılmasın
        }

        public static List<Exception> Expected;    // Verilirse programın yakaladığı hatalar buraya yazılır, testi düşürmez

        private static async Task<int> RunAll(string filter, bool machine)
        {
            Motion.Enabled = false;
            int passed = 0;
            List<string> failed = new List<string>();
            Stopwatch total = Stopwatch.StartNew();
            foreach (MethodInfo method in Assembly.GetExecutingAssembly().GetTypes().OrderBy(t => t.FullName, StringComparer.Ordinal).SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static)))
            {
                TestAttribute test = (TestAttribute)Attribute.GetCustomAttribute(method, typeof(TestAttribute));
                string name = method.DeclaringType.Name + "." + method.Name;
                if (test == null || (test.Machine && !machine) || (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                Stopwatch time = Stopwatch.StartNew();
                Exception error = null;
                try
                {
                    Task task = method.Invoke(null, null) as Task;
                    if (task != null) await task;
                }
                catch (TargetInvocationException e) { error = e.InnerException; }
                catch (Exception e) { error = e; }
                if (error == null) passed++; else failed.Add(name);
                Console.WriteLine((error == null ? "  geçti   " : "  KALDI   ") + name + "  (" + time.ElapsedMilliseconds + " ms)");
                if (error != null) Console.WriteLine("          " + (error is CheckException ? error.Message + "\n" + Place(error) : error.ToString()).Replace("\n", "\n          "));
            }
            Console.WriteLine();
            Console.WriteLine(passed + " test geçti, " + failed.Count + " kaldı (" + (int)total.Elapsed.TotalSeconds + " sn)");
            foreach (string name in failed) Console.WriteLine("  KALDI " + name);
            return passed == 0 ? 1 : failed.Count;    // Süzgeç hiçbir testle eşleşmediyse de hata sayılır
        }

        private static string Place(Exception error)
        {
            return string.Join("\n", (error.StackTrace ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Contains("PCMAXX.Tests") && !l.Contains("Check.")).Take(2));
        }
    }

    public sealed class CheckException : Exception
    {
        public CheckException(string message) : base(message) { }
    }

    public static class Check
    {
        public static void That(bool condition, string message)
        {
            if (!condition) throw new CheckException(message);
        }

        public static void Equal<T>(T expected, T actual, string what = "")
        {
            if (!Equals(expected, actual)) throw new CheckException((what == "" ? "" : what + ": ") + "beklenen \"" + expected + "\", gelen \"" + actual + "\"");
        }

        public static void Sequence<T>(IEnumerable<T> actual, params T[] expected)
        {
            Equal(string.Join(" | ", expected), string.Join(" | ", actual));
        }

        public static void Contains(string part, string text)
        {
            That(text != null && text.Contains(part), "\"" + part + "\" bulunamadı: \"" + text + "\"");
        }

        public static T Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T e) { return e; }
            throw new CheckException(typeof(T).Name + " bekleniyordu, hata çıkmadı");
        }
    }
}
