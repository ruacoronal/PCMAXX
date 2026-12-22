using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace PCMAXX
{
    // İçeriği bire bir aynı olan dosyaları bulur: önce boyut, sonra dosyanın başı, en son bütün içerik karşılaştırılır.
    public static class DuplicateFinder
    {
        private const int HeadSize = 64 * 1024;
        private const FileAttributes Skipped = FileAttributes.System | FileAttributes.Offline | FileAttributes.ReparsePoint | (FileAttributes)0x440000;    // Buluttaki kopyalar

        public static List<DuplicateGroup> Find(string root, long least, Action<string> progress, CancellationToken cancel)
        {
            // Programların veri klasörlerindeki kopyalar bilerek oradadır.
            List<FileInfo> files = FileTools.Files(root, d => !d.Name.StartsWith(".", StringComparison.Ordinal)
                    && !d.Name.Equals("AppData", StringComparison.OrdinalIgnoreCase) && !d.Name.Equals("node_modules", StringComparison.OrdinalIgnoreCase))
                .TakeWhile(f => !cancel.IsCancellationRequested)
                .Where(f => f.Length >= least && (f.Attributes & Skipped) == 0).ToList();

            List<DuplicateGroup> groups = new List<DuplicateGroup>();
            foreach (IGrouping<long, FileInfo> sameSize in files.GroupBy(f => f.Length).Where(g => g.Count() > 1).OrderByDescending(g => g.Key))
                foreach (List<FileInfo> sameHead in Split(Distinct(sameSize), HeadSize, progress, cancel))
                    foreach (List<FileInfo> same in sameSize.Key <= HeadSize ? new[] { sameHead } : Split(sameHead, long.MaxValue, progress, cancel))
                        groups.Add(new DuplicateGroup(sameSize.Key, same.Select(f => new DuplicateFile { Path = f.FullName, Modified = f.LastWriteTimeUtc })));
            cancel.ThrowIfCancellationRequested();
            return groups.OrderByDescending(g => g.Wasted).ToList();
        }

        // Dosyaları ilk "limit" baytının özetine göre ayırır; tek kalanlar düşer.
        private static IEnumerable<List<FileInfo>> Split(IEnumerable<FileInfo> files, long limit, Action<string> progress, CancellationToken cancel)
        {
            Dictionary<string, List<FileInfo>> found = new Dictionary<string, List<FileInfo>>();
            foreach (FileInfo file in files)
            {
                cancel.ThrowIfCancellationRequested();
                progress(file.FullName);
                string hash = Hash(file.FullName, limit, cancel);
                if (hash == null) continue;
                if (!found.ContainsKey(hash)) found[hash] = new List<FileInfo>();
                found[hash].Add(file);
            }
            return found.Values.Where(f => f.Count > 1);
        }

        // Okunamayan dosyada null döner.
        private static string Hash(string path, long limit, CancellationToken cancel)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1, FileOptions.SequentialScan))
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] buffer = new byte[(int)Math.Min(limit, 1024 * 1024)];
                    int read;
                    while (limit > 0 && (read = stream.Read(buffer, 0, (int)Math.Min(limit, buffer.Length))) > 0)
                    {
                        cancel.ThrowIfCancellationRequested();
                        sha.TransformBlock(buffer, 0, read, null, 0);
                        limit -= read;
                    }
                    sha.TransformFinalBlock(buffer, 0, 0);
                    return Convert.ToBase64String(sha.Hash);
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // Aynı dosyanın iki adı (sabit bağlantı) kopya değildir, silmek yer açmaz.
        private static IEnumerable<FileInfo> Distinct(IEnumerable<FileInfo> files)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (FileInfo file in files)
            {
                string id = null;
                try
                {
                    using (FileStream stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        NativeMethods.FileInformation info;
                        if (NativeMethods.GetFileInformationByHandle(stream.SafeFileHandle, out info)) id = info.Volume + "|" + info.IndexHigh + "|" + info.IndexLow;
                    }
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                if (id == null || seen.Add(id)) yield return file;
            }
        }

        // Taramadan bu yana değişmiş dosyalara dokunulmaz ve her gruptan en az bir kopya kalır.
        public static void Check(DuplicateGroup group)
        {
            if (!group.Files.Any(f => !f.Selected && Unchanged(f, group.Size)))
                throw new UserException(Lang.T("{0}: yerinde kalacak bir kopya bulunamadı, hiçbiri taşınmadı.", group.Name));
            DuplicateFile changed = group.Files.FirstOrDefault(f => f.Selected && !Unchanged(f, group.Size));
            if (changed != null) throw new UserException(Lang.T("{0}: taramadan sonra değişmiş, yeniden arayın.", changed.Path));
        }

        private static bool Unchanged(DuplicateFile file, long size)
        {
            FileInfo info = new FileInfo(file.Path);
            return info.Exists && info.Length == size && info.LastWriteTimeUtc == file.Modified;
        }
    }
}
