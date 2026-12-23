using System;
using System.Diagnostics;
using System.IO;

namespace PCMAXX.Tests
{
    // Testin kendi geçici klasörü; iş bitince silinir. Dosya silen kodlar yalnızca burada denenir.
    public sealed class TestFolder : IDisposable
    {
        public readonly string Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PCMAXX.Tests", Guid.NewGuid().ToString("N"));

        public TestFolder()
        {
            Directory.CreateDirectory(Path);
        }

        public string At(string relative)
        {
            return System.IO.Path.Combine(Path, relative);
        }

        public string Write(string relative, string text = "12345", int daysOld = 0)
        {
            return Write(relative, System.Text.Encoding.UTF8.GetBytes(text), daysOld);
        }

        public string Write(string relative, byte[] data, int daysOld = 0)
        {
            string file = At(relative);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            File.WriteAllBytes(file, data);
            if (daysOld > 0)
            {
                DateTime date = DateTime.Now.AddDays(-daysOld);
                File.SetCreationTime(file, date);
                File.SetLastWriteTime(file, date);
            }
            return file;
        }

        // Yönetici izni gerektirmeyen klasör bağlantısı (junction)
        public void Link(string relative, string target)
        {
            using (Process process = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + At(relative) + "\" \"" + target + "\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                process.WaitForExit();
            Check.That(Directory.Exists(At(relative)), "bağlantı oluşturulamadı");
        }

        public void Dispose()
        {
            for (int attempt = 0; ; attempt++)
            {
                try { Delete(new DirectoryInfo(Path)); return; }
                catch (DirectoryNotFoundException) { return; }
                catch (IOException) { if (attempt == 20) throw; }    // Virüs tarayıcısı yeni yazılmış bir dosyaya bakıyor olabilir
                catch (UnauthorizedAccessException) { if (attempt == 20) throw; }
                System.Threading.Thread.Sleep(150);
            }
        }

        // Bağlantının kendisini siler, gösterdiği klasörün içine girmez.
        private static void Delete(DirectoryInfo folder)
        {
            foreach (DirectoryInfo child in folder.GetDirectories())
                if ((child.Attributes & FileAttributes.ReparsePoint) != 0) child.Delete(); else Delete(child);
            folder.Delete(true);
        }
    }
}
