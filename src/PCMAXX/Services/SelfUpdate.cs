using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace PCMAXX
{
    // PCMAXX'in kendini güncellemesi. Yeni dosya bellekte denetlenir, çalışan exe'nin yanına yazılır ve yerleri değiştirilir:
    // Windows çalışan bir exe'yi sildirmez ama yeniden adlandırır. Yeni sürüm açılamazsa eskisi geri gelir.
    public static class SelfUpdate
    {
        private const string Files = "https://github.com/ruacoronal/PCMAXX/releases/download/";
        private const long Largest = 100L * 1024 * 1024;
        private const string FreshEnd = ".indirilen", OldEnd = ".eski", BrokenEnd = ".bozuk";

        // GitHub'ın yanıtı; sürüm numarası okunamazsa null
        internal static Release Parse(string json)
        {
            XElement root;
            try
            {
                using (XmlDictionaryReader reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max)) root = XElement.Load(reader);
            }
            catch (XmlException) { return null; }
            catch (InvalidOperationException) { return null; }    // Boş yanıt
            Match tag = Regex.Match((string)root.Element("tag_name") ?? "", @"^v?(\d+(?:\.\d+){1,3})$");
            if (!tag.Success) return null;
            Release release = new Release { Version = tag.Groups[1].Value };
            XElement assets = root.Element("assets");
            foreach (XElement asset in assets == null ? Enumerable.Empty<XElement>() : assets.Elements())
            {
                string name = (string)asset.Element("name") ?? "", url = (string)asset.Element("browser_download_url") ?? "", digest = ((string)asset.Element("digest") ?? "").ToLowerInvariant();
                long size;
                // Özeti bildirilmeyen ya da başka bir yerden indirilen dosya kabul edilmez.
                if ((name != "PCMAXX.zip" && name != "PCMAXX-Setup.zip") || !url.StartsWith(Files, StringComparison.Ordinal) || !Regex.IsMatch(digest, "^sha256:[0-9a-f]{64}$")
                    || !long.TryParse((string)asset.Element("size"), out size) || size <= 0 || size > Largest) continue;
                release.Url = url;
                release.Sha256 = digest.Substring(7);
                release.Size = size;
                break;
            }
            return release;
        }

        public static byte[] Download(Release release, Action<double> progress)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(release.Url);
                request.UserAgent = "PCMAXX";
                request.Timeout = request.ReadWriteTimeout = 30000;
                using (WebResponse response = request.GetResponse())
                using (Stream body = response.GetResponseStream())
                {
                    if (response.ResponseUri.Scheme != Uri.UriSchemeHttps) throw new UserException(Lang.T("Güncelleme güvenli olmayan bir adrese yönlendirildi, indirilmedi."));
                    byte[] data = new byte[release.Size];
                    int done = 0;
                    for (int read = 1; read > 0 && done < data.Length; done += read)
                    {
                        read = body.Read(data, done, Math.Min(64 * 1024, data.Length - done));
                        progress((double)(done + read) / data.Length);
                    }
                    if (done < data.Length || body.ReadByte() != -1) throw new UserException(Lang.T("Güncelleme eksik indi. Yeniden deneyin."));
                    return data;
                }
            }
            catch (WebException e) { throw new UserException(Lang.T("Güncelleme indirilemedi.") + " " + e.Message); }
            catch (IOException e) { throw new UserException(Lang.T("Güncelleme indirilemedi.") + " " + e.Message); }
        }

        // Zip'i denetler, içindeki programı target'ın yanına çıkarır ve yerlerini değiştirir.
        public static void Apply(Release release, byte[] zip, string target)
        {
            string fresh = target + FreshEnd;
            try
            {
                Delete(fresh);
                Extract(release, zip, fresh);
                Swap(target, fresh);
            }
            catch (UnauthorizedAccessException) { throw new UserException(Lang.T("PCMAXX'in klasörüne yazılamıyor. Programı yönetici olarak açıp yeniden deneyin.")); }
            catch (IOException e) { throw new UserException(Lang.T("Güncelleme kurulamadı.") + " " + e.Message); }
            finally { TryDelete(fresh); }
        }

        private static void Extract(Release release, byte[] zip, string fresh)
        {
            string wrong = Lang.T("İndirilen dosya GitHub'ın bildirdiğiyle aynı değil, bu yüzden kurulmadı.");
            using (SHA256 hash = SHA256.Create())
                if (string.Concat(hash.ComputeHash(zip).Select(b => b.ToString("x2"))) != release.Sha256) throw new UserException(wrong);
            try
            {
                using (ZipArchive archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
                {
                    ZipArchiveEntry program = archive.Entries.Count == 1 ? archive.Entries[0] : null;    // Zip'te yalnızca program vardır
                    if (program == null || (program.FullName != "PCMAXX.exe" && program.FullName != "PCMAXX-Setup.exe") || program.Length > Largest) throw new UserException(wrong);
                    using (Stream from = program.Open())
                    using (FileStream to = new FileStream(fresh, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        from.CopyTo(to);
                        to.Flush(true);    // Yer değiştirmeden sonra elektrik kesilirse dosya boş kalmasın
                    }
                }
            }
            catch (InvalidDataException) { throw new UserException(wrong); }
            FileVersionInfo version = FileVersionInfo.GetVersionInfo(fresh);
            if (version.ProductName != "PCMAXX" || SystemTools.CompareVersions(version.FileVersion, release.Version) != 0) throw new UserException(wrong);
        }

        internal static void Swap(string target, string fresh)
        {
            string old = target + OldEnd;
            Delete(old);
            File.Move(target, old);
            try { File.Move(fresh, target); }
            catch (Exception)
            {
                File.Move(old, target);    // Program yerinde kalmalı
                throw;
            }
        }

        // Yeni sürüm açılamadı: eskisi yerine konur. Eskisi yoksa false döner.
        internal static bool RollBack(string target)
        {
            string old = target + OldEnd;
            if (!File.Exists(old)) return false;
            Delete(target + BrokenEnd);
            if (File.Exists(target)) File.Move(target, target + BrokenEnd);
            File.Move(old, target);
            TryDelete(target + BrokenEnd);
            return true;
        }

        // Önceki güncellemeden kalanlar. Eski sürüm kapanana kadar silinemez; olmazsa bir sonraki açılışta silinir.
        public static void CleanUp(string target, int attempts)
        {
            string[] rest = { target + OldEnd, target + FreshEnd, target + BrokenEnd };
            for (int i = 0; i < attempts && rest.Any(File.Exists); i++)
            {
                if (i > 0) Thread.Sleep(500);
                foreach (string file in rest) TryDelete(file);
            }
        }

        // Yeni sürümü başlatır ve açıldığını bildirmesini bekler. Bildirmeden kapanırsa eskisine döner ve false verir.
        // Yeni sürümün penceresi, bu program ana kilidi bıraktıktan sonra açılabilir.
        public static bool HandOver(string target, Func<string, Process> start, TimeSpan patience)
        {
            string id = Guid.NewGuid().ToString("N");
            using (EventWaitHandle opened = new EventWaitHandle(false, EventResetMode.ManualReset, SignalName(id)))
            {
                try
                {
                    using (Process next = start(id))
                    {
                        Stopwatch time = Stopwatch.StartNew();
                        while (time.Elapsed < patience)
                        {
                            if (opened.WaitOne(200)) return true;
                            if (next.HasExited) break;
                        }
                        if (opened.WaitOne(0) || !next.HasExited) return true;    // Yavaş bir bilgisayarda hâlâ açılıyor; altından dosyası çekilmez
                        Journal.Write("Yeni sürüm açılamadı, çıkış kodu " + next.ExitCode);
                    }
                }
                catch (System.ComponentModel.Win32Exception e) { Journal.Write("Yeni sürüm başlatılamadı", e); }
            }
            try { RollBack(target); }
            catch (IOException e) { Journal.Write("Eski sürüme dönülemedi", e); }
            catch (UnauthorizedAccessException e) { Journal.Write("Eski sürüme dönülemedi", e); }
            return false;
        }

        // Yeni sürüm penceresi açılınca eskisine haber verir.
        public static void SignalOpened(string id)
        {
            Guid valid;
            EventWaitHandle opened;
            if (Guid.TryParseExact(id, "N", out valid) && EventWaitHandle.TryOpenExisting(SignalName(id), out opened)) using (opened) opened.Set();
        }

        private static string SignalName(string id) { return @"Local\PCMAXX-Guncelleme-" + id; }

        private static void Delete(string file) { if (File.Exists(file)) File.Delete(file); }

        private static void TryDelete(string file)
        {
            try { Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
