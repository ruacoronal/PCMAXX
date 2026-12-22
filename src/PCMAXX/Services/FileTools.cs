using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCMAXX
{
    // Dosya arama ve silme. Bağlantı klasörleri hiçbir zaman izlenmez.
    public static class FileTools
    {
        // Klasörün dışına çıkmamak için bağlantı (junction, symlink) klasörlerine girilmez.
        public static IEnumerable<FileInfo> Files(string folder, Func<DirectoryInfo, bool> enter = null)
        {
            Stack<DirectoryInfo> pending = new Stack<DirectoryInfo>();
            pending.Push(new DirectoryInfo(folder));
            while (pending.Count > 0)
            {
                FileSystemInfo[] entries;
                try { entries = pending.Pop().GetFileSystemInfos(); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                foreach (FileSystemInfo entry in entries)
                {
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    DirectoryInfo directory = entry as DirectoryInfo;
                    if (directory == null) yield return (FileInfo)entry;
                    else if (enter == null || enter(directory)) pending.Push(directory);
                }
            }
        }

        // before'dan eski dosyaları siler; kullanımdaki dosyalar kalır. Klasörler yerinde bırakılır.
        public static Tuple<int, long> DeleteFiles(string folder, DateTime before)
        {
            return DeleteFiles(Files(folder), before);
        }

        public static Tuple<int, long> DeleteFiles(IEnumerable<FileInfo> files, DateTime before)
        {
            int count = 0;
            long size = 0;
            foreach (FileInfo file in files)
            {
                try
                {
                    // Eski tarihli ama yeni çıkarılmış dosyalar oluşturulma zamanından anlaşılır.
                    if (file.LastWriteTime >= before || file.CreationTime >= before) continue;
                    long length = file.Length;
                    file.Delete();
                    count++;
                    size += length;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return Tuple.Create(count, size);
        }

        public static long FolderSize(string folder)
        {
            return folder == null ? 0 : Files(folder).Sum(f => f.Length);
        }

        public static bool OldEnough(FileInfo file, int days)
        {
            DateTime before = DateTime.Now.AddDays(-days);
            return days == 0 || (file.LastWriteTime < before && file.CreationTime < before);
        }

        // * içeren bir yolu var olan yollara çevirir. Bağlantı klasörleri izlenmez;
        // yoksa bir bağlantı, silmeyi başka bir klasöre yönlendirebilirdi.
        public static IEnumerable<string> Expand(string pattern)
        {
            string[] parts = pattern.Split('\\');
            List<string> found = new List<string> { parts[0] + "\\" };
            foreach (string part in parts.Skip(1).Where(p => p != ""))
            {
                List<string> next = new List<string>();
                foreach (string parent in found)
                {
                    try
                    {
                        if (part.Contains("*")) next.AddRange(Directory.Exists(parent) ? Directory.GetFileSystemEntries(parent, part) : new string[0]);
                        else next.Add(Path.Combine(parent, part));
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                found = next.Where(IsPlain).ToList();
            }
            return found;
        }

        private static bool IsPlain(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0; }
            catch (IOException) { return false; }    // Yok
            catch (UnauthorizedAccessException) { return false; }
        }

        public static IEnumerable<FileInfo> FilesAt(string path)
        {
            return Directory.Exists(path) ? Files(path) : new[] { new FileInfo(path) };
        }
    }
}
