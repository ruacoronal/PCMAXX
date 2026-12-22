using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace PCMAXX
{
    // Bir diskin ya da klasörün içindekileri boyutlarıyla ağaca döker. Yalnızca okur.
    public sealed class DiskAnalyzer
    {
        private const long ShownFile = 4L * 1024 * 1024;    // Daha küçükleri tek satırda toplanır
        private readonly Queue<FolderNode> waiting = new Queue<FolderNode>();
        private int working;
        private long bytes;
        private int unreadable;
        private volatile string current = "";

        // Tarama sürerken başka iş parçacığından okunabilir.
        public long Bytes { get { return Interlocked.Read(ref bytes); } }
        public int Unreadable { get { return unreadable; } }    // İzin olmadığı için girilemeyen klasör sayısı
        public string Current { get { return current; } }

        public FolderNode Analyze(string path, CancellationToken cancel)
        {
            if (!Directory.Exists(path)) throw new UserException(Lang.T("Klasör bulunamadı: {0}", path));
            FolderNode root = new FolderNode { Name = path, Path = path, IsFolder = true };
            waiting.Enqueue(root);
            Task[] workers = Enumerable.Range(0, Math.Max(2, Math.Min(8, Environment.ProcessorCount)))
                .Select(i => Task.Factory.StartNew(() => Work(cancel), TaskCreationOptions.LongRunning)).ToArray();
            Task.WaitAll(workers);
            cancel.ThrowIfCancellationRequested();
            Sum(root);
            return root;
        }

        private void Work(CancellationToken cancel)
        {
            while (true)
            {
                FolderNode folder;
                lock (waiting)
                {
                    // Kuyruk boş olsa da çalışan biri yeni klasör ekleyebilir.
                    while (waiting.Count == 0 && working > 0 && !cancel.IsCancellationRequested) Monitor.Wait(waiting, 200);
                    if (waiting.Count == 0 || cancel.IsCancellationRequested) { Monitor.PulseAll(waiting); return; }
                    folder = waiting.Dequeue();
                    working++;
                }
                try { Read(folder); }
                finally
                {
                    lock (waiting)
                    {
                        working--;
                        foreach (FolderNode child in folder.Children) if (child.IsFolder) waiting.Enqueue(child);
                        Monitor.PulseAll(waiting);
                    }
                }
            }
        }

        private void Read(FolderNode folder)
        {
            const int basic = 1, largeFetch = 2;
            const uint link = 0xA000000C, onlyInCloud = 0x441000;    // Offline, RecallOnOpen, RecallOnDataAccess
            current = folder.Path;
            NativeMethods.FindData entry;
            IntPtr search = NativeMethods.FindFirstFileEx(Extended(folder.Path) + "\\*", basic, out entry, 0, IntPtr.Zero, largeFetch);
            if (search == new IntPtr(-1)) { Interlocked.Increment(ref unreadable); return; }
            long small = 0;
            int smallCount = 0;
            try
            {
                do
                {
                    if (entry.Name == "." || entry.Name == "..") continue;
                    bool reparse = (entry.Attributes & (uint)FileAttributes.ReparsePoint) != 0;
                    if ((entry.Attributes & (uint)FileAttributes.Directory) != 0)
                    {
                        // Bağlantının gösterdiği klasör başka yerde zaten sayılır.
                        if (!reparse) folder.Children.Add(Child(folder, entry.Name, true, 0));
                        continue;
                    }
                    if ((reparse && entry.Reserved0 == link) || (entry.Attributes & onlyInCloud) != 0) continue;
                    long size = ((long)entry.SizeHigh << 32) | entry.SizeLow;
                    Interlocked.Add(ref bytes, size);
                    if (size >= ShownFile) folder.Children.Add(Child(folder, entry.Name, false, size));
                    else { small += size; smallCount++; }
                }
                while (NativeMethods.FindNextFile(search, out entry));
            }
            finally { NativeMethods.FindClose(search); }
            if (small > 0) folder.Children.Add(new FolderNode { Name = Lang.T("{0} küçük dosya", smallCount), Size = small, Parent = folder });
        }

        private static FolderNode Child(FolderNode parent, string name, bool folder, long size)
        {
            return new FolderNode { Name = name, Path = Path.Combine(parent.Path, name), IsFolder = folder, Size = size, Parent = parent };
        }

        // 260 karakterden uzun yollar da açılsın diye
        private static string Extended(string path)
        {
            path = path.TrimEnd('\\');
            return path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path.Substring(2) : @"\\?\" + path;
        }

        private static long Sum(FolderNode folder)
        {
            foreach (FolderNode child in folder.Children) if (child.IsFolder) Sum(child);
            folder.Children.Sort((a, b) => b.Size.CompareTo(a.Size));
            return folder.Size = folder.Children.Sum(c => c.Size);
        }
    }
}
