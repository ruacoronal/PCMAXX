using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace PCMAXX.Tests
{
    public static class DiskAnalyzerTests
    {
        [Test]
        public static void Sizes_add_up_through_the_tree()
        {
            using (TestFolder folder = new TestFolder())
            using (TestFolder outside = new TestFolder())
            {
                folder.Write(@"büyük\video.bin", new byte[5 * 1024 * 1024]);
                folder.Write(@"büyük\iç\not.txt", new byte[1000]);
                folder.Write(@"küçük\a.txt", new byte[300]);
                folder.Write("b.txt", new byte[20]);
                folder.Write("c.txt", new byte[30]);
                Directory.CreateDirectory(folder.At("boş"));
                outside.Write("dışarıda", new byte[7000]);
                folder.Link("bağlantı", outside.Path);

                DiskAnalyzer analyzer = new DiskAnalyzer();
                FolderNode root = analyzer.Analyze(folder.Path, CancellationToken.None);

                Check.Equal(5L * 1024 * 1024 + 1350, root.Size);
                Check.Equal(root.Size, analyzer.Bytes);
                Check.Sequence(root.Children.Select(c => c.Name), "büyük", "küçük", "2 küçük dosya", "boş");
                FolderNode big = root.Children[0];
                Check.Sequence(big.Children.Select(c => c.Name), "video.bin", "iç");
                Check.That(big.CanOpen && !big.Children[0].CanOpen && !root.Children[3].CanOpen, "yalnızca dolu klasörler açılır");
                Check.That(!root.Children[2].HasPath, "küçük dosyaların ortak yolu yoktur");
                Check.Equal(folder.At(@"büyük\iç"), big.Children[1].Path);
            }
        }

        [Test]
        public static void Paths_longer_than_260_characters_are_read()
        {
            using (TestFolder folder = new TestFolder())
            {
                string deep = folder.Path;
                for (int i = 0; i < 6; i++) deep += "\\" + new string((char)('a' + i), 50);
                string extended = @"\\?\" + deep;
                CreateLong(extended);
                try { Check.Equal(0, Unreadable(folder.Path)); }
                finally { DeleteLong(folder.Path, extended); }
            }
        }

        private static int Unreadable(string path)
        {
            DiskAnalyzer analyzer = new DiskAnalyzer();
            analyzer.Analyze(path, CancellationToken.None);
            return analyzer.Unreadable;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "CreateDirectoryW")]
        private static extern bool CreateDirectory(string path, IntPtr security);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "RemoveDirectoryW")]
        private static extern bool RemoveDirectory(string path);

        private static void CreateLong(string path)
        {
            for (int end = path.IndexOf("\\aaaa", StringComparison.Ordinal) + 1; end > 0; end = path.IndexOf('\\', end) + 1)
                if (path.IndexOf('\\', end) > 0) CreateDirectory(path.Substring(0, path.IndexOf('\\', end)), IntPtr.Zero);
            Check.That(CreateDirectory(path, IntPtr.Zero), "uzun klasör oluşturulamadı");
        }

        private static void DeleteLong(string root, string path)
        {
            while (path.Length > root.Length + 4)
            {
                RemoveDirectory(path);
                path = path.Substring(0, path.LastIndexOf('\\'));
            }
        }

        [Test]
        public static void Analysis_can_be_cancelled()
        {
            using (TestFolder folder = new TestFolder())
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                cancel.Cancel();
                Check.Throws<OperationCanceledException>(() => new DiskAnalyzer().Analyze(folder.Path, cancel.Token));
                Check.Throws<UserException>(() => new DiskAnalyzer().Analyze(folder.At("yok"), CancellationToken.None));
            }
        }
    }
}
