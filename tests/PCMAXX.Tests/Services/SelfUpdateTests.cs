using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace PCMAXX.Tests
{
    // PCMAXX'in kendini güncellemesi, bir test klasöründeki örnek dosyalarla
    public static class SelfUpdateTests
    {
        private static string Asset(string name, string url = null, string digest = null, string size = "8000000")
        {
            return "{\"name\":\"" + name + "\",\"size\":" + size + ",\"digest\":" + (digest ?? "\"sha256:" + new string('A', 64) + "\"") + ",\"browser_download_url\":\"" + (url ?? "https://github.com/ruacoronal/PCMAXX/releases/download/v9.0.0/" + name) + "\"}";
        }

        private static Release Parse(params string[] assets) { return SelfUpdate.Parse("{\"tag_name\":\"v9.0.0\",\"assets\":[" + string.Join(",", assets) + "]}"); }

        [Test]
        public static void Only_a_file_with_a_digest_from_the_own_page_is_accepted()
        {
            Release release = Parse(Asset("kaynak.zip"), Asset("PCMAXX-Setup.zip"));
            Check.That(release.CanInstall && release.Url.EndsWith("/PCMAXX-Setup.zip") && release.Sha256 == new string('a', 64) && release.Size == 8000000, "uygun dosya");
            foreach (string bad in new[]
            {
                Asset("PCMAXX.zip", digest: "null"), Asset("PCMAXX.zip", digest: "\"md5:1\""), Asset("PCMAXX.zip", "http://github.com/ruacoronal/PCMAXX/releases/download/a"), Asset("PCMAXX.zip", "https://github.com/baska/PCMAXX/releases/download/a"),
                Asset("PCMAXX.zip", size: "0"), Asset("PCMAXX.zip", size: "999999999999"), Asset("PCMAXX.exe.zip")
            })
            {
                Release refused = Parse(bad);
                Check.That(refused.Version == "9.0.0" && !refused.CanInstall, bad);
            }
        }

        private static byte[] Zip(byte[] content, params string[] names)
        {
            using (MemoryStream memory = new MemoryStream())
            {
                using (ZipArchive archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
                    foreach (string name in names)
                        using (Stream entry = archive.CreateEntry(name).Open()) entry.Write(content, 0, content.Length);
                return memory.ToArray();
            }
        }

        private static Release For(byte[] zip, string version = null)
        {
            using (SHA256 hash = SHA256.Create()) return new Release { Version = version ?? Program.Version, Url = "x", Size = zip.Length, Sha256 = BitConverter.ToString(hash.ComputeHash(zip)).Replace("-", "").ToLowerInvariant() };
        }

        [Test]
        public static void A_checked_file_takes_the_place_of_the_program()
        {
            using (TestFolder folder = new TestFolder())
            {
                string target = folder.Write("PCMAXX.exe", "eski");
                byte[] program = File.ReadAllBytes(Program.Location), zip = Zip(program, "PCMAXX-Setup.exe");
                using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) SelfUpdate.Apply(For(zip), zip, target);    // Çalışan exe de böyle açıktır
                Check.That(File.ReadAllBytes(target).SequenceEqual(program) && File.ReadAllText(target + ".eski") == "eski", "yenisi yerinde, eskisi yanında");
                Check.Equal(2, Directory.GetFiles(folder.Path).Length);
                SelfUpdate.CleanUp(target, 1);
                Check.Equal(1, Directory.GetFiles(folder.Path).Length, "eskisi sonradan silinir");
            }
        }

        [Test]
        public static void Anything_unexpected_leaves_the_program_alone()
        {
            using (TestFolder folder = new TestFolder())
            {
                string target = folder.Write("PCMAXX.exe", "eski");
                byte[] program = File.ReadAllBytes(Program.Location), good = Zip(program, "PCMAXX.exe"), two = Zip(program, "PCMAXX.exe", "baska.dll"), named = Zip(program, @"..\PCMAXX.exe"), text = Zip(new byte[2000], "PCMAXX.exe"), broken = new byte[500];
                byte[] changed = good.ToArray();
                changed[changed.Length / 2] ^= 1;
                foreach (Tuple<Release, byte[]> wrong in new[]
                {
                    Tuple.Create(For(good), changed), Tuple.Create(For(two), two), Tuple.Create(For(named), named), Tuple.Create(For(text), text), Tuple.Create(For(broken), broken), Tuple.Create(For(good, "99.0.0"), good)
                })
                {
                    Check.Contains("kurulmadı", Check.Throws<UserException>(() => SelfUpdate.Apply(wrong.Item1, wrong.Item2, target)).Message);
                    Check.That(File.ReadAllText(target) == "eski" && Directory.GetFiles(folder.Path).Length == 1, "hiçbir şey değişmez, artık kalmaz");
                }
                using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read)) Check.Throws<UserException>(() => SelfUpdate.Apply(For(good), good, target));    // Yeniden adlandırılamıyor
                Check.That(File.ReadAllText(target) == "eski" && Directory.GetFiles(folder.Path).Length == 1, "kilitli dosya");
            }
        }

        // Yer değiştirmenin ortasında bir şey ters giderse program yerinde kalır.
        [Test]
        public static void A_failed_swap_is_undone()
        {
            using (TestFolder folder = new TestFolder())
            {
                string target = folder.Write("PCMAXX.exe", "eski");
                Check.Throws<FileNotFoundException>(() => SelfUpdate.Swap(target, folder.At("yok")));
                Check.Equal("eski", File.ReadAllText(target));
                Check.That(!SelfUpdate.RollBack(target), "dönülecek bir şey yok");
                Check.Equal("eski", File.ReadAllText(target));
            }
        }

        private static Process Start(string file, string arguments)
        {
            return Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = false, CreateNoWindow = true });
        }

        [Test]
        public static void A_version_that_does_not_open_is_replaced_by_the_old_one()
        {
            using (TestFolder folder = new TestFolder())
            {
                string target = folder.At("PCMAXX.exe");
                Action updated = delegate { folder.Write("PCMAXX.exe", "yeni"); folder.Write("PCMAXX.exe.eski", "eski"); };
                updated();
                Check.That(SelfUpdate.HandOver(target, id => Start(typeof(SelfUpdateTests).Assembly.Location, "--signal=" + id), TimeSpan.FromSeconds(20)), "açıldığını bildirdi");
                Check.Equal("yeni", File.ReadAllText(target));
                Check.That(!SelfUpdate.HandOver(target, id => Start("cmd.exe", "/d /c exit 3"), TimeSpan.FromSeconds(20)), "bildirmeden kapandı");
                Check.That(File.ReadAllText(target) == "eski" && Directory.GetFiles(folder.Path).Length == 1, "eskisi geri geldi");
                updated();
                Check.That(!SelfUpdate.HandOver(target, id => { throw new System.ComponentModel.Win32Exception(193); }, TimeSpan.FromSeconds(20)), "hiç başlatılamadı");
                Check.Equal("eski", File.ReadAllText(target));
                updated();
                Check.That(SelfUpdate.HandOver(target, id => Start("ping.exe", "-n 3 127.0.0.1"), TimeSpan.FromMilliseconds(300)), "yavaş açılana dokunulmaz");
                Check.Equal("yeni", File.ReadAllText(target));
                SelfUpdate.SignalOpened("geçersiz");    // Hata vermez
            }
        }
    }
}
