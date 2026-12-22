using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace PCMAXX.Tests
{
    public static class DuplicateFinderTests
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateHardLinkW")]
        private static extern bool CreateHardLink(string path, string existing, IntPtr security);

        private static List<DuplicateGroup> Find(TestFolder folder, long least = 1)
        {
            return DuplicateFinder.Find(folder.Path, least, delegate { }, CancellationToken.None);
        }

        private static byte[] Data(int size, int last)
        {
            byte[] data = new byte[size];
            data[size - 1] = (byte)last;
            return data;
        }

        [Test]
        public static void Only_identical_files_are_grouped()
        {
            using (TestFolder folder = new TestFolder())
            {
                // Aynı boyda ve başları aynı, yalnızca son baytları farklı dosyalar
                folder.Write("kopya.bin", Data(200000, 1));
                folder.Write(@"alt\özgün.bin", Data(200000, 1), 30);
                folder.Write("başka.bin", Data(200000, 2));
                folder.Write("a.txt", "aynı");
                folder.Write("b.txt", "aynı");
                folder.Write(@"AppData\c.txt", "aynı");
                folder.Write("tek.txt", "yalnız");

                List<DuplicateGroup> groups = Find(folder);

                Check.Equal(2, groups.Count);
                Check.Sequence(groups[0].Files.Select(f => f.Name), "özgün.bin", "kopya.bin");
                Check.Equal(200000L, groups[0].Wasted);
                Check.Equal(2, groups[1].Files.Count, "AppData atlanır");
                Check.Equal(1, Find(folder, 1000).Count, "alt sınır");
            }
        }

        [Test]
        public static void Two_names_of_the_same_file_are_not_copies()
        {
            using (TestFolder folder = new TestFolder())
            {
                string file = folder.Write("bir.txt");
                Check.That(CreateHardLink(folder.At("iki.txt"), file, IntPtr.Zero), "sabit bağlantı oluşturulamadı");
                Check.Equal(0, Find(folder).Count);
            }
        }

        [Test]
        public static void One_copy_always_stays()
        {
            using (TestFolder folder = new TestFolder())
            {
                folder.Write("bir.txt", "12345", 5);
                folder.Write("iki.txt");
                FakeTools tools = new FakeTools();
                DuplicateGroup group = Find(folder)[0];

                foreach (DuplicateFile file in group.Files) file.Selected = true;
                Check.Throws<UserException>(() => tools.RecycleCopies(group));

                group.SelectCopies();
                File.Delete(folder.At("bir.txt"));    // Kalacak kopya bu arada silinmiş
                Check.Throws<UserException>(() => tools.RecycleCopies(group));
                Check.Equal(0, tools.Calls.Count, "hiçbir dosya taşınmaz");
            }
        }

        [Test]
        public static void Files_changed_after_the_search_are_left_alone()
        {
            using (TestFolder folder = new TestFolder())
            {
                folder.Write("bir.txt", "12345", 5);
                string second = folder.Write("iki.txt");
                FakeTools tools = new FakeTools();
                DuplicateGroup group = Find(folder)[0];
                group.SelectCopies();

                File.WriteAllText(second, "54321");
                File.SetLastWriteTime(second, DateTime.Now.AddMinutes(5));
                Check.Contains("değişmiş", Check.Throws<UserException>(() => tools.RecycleCopies(group)).Message);

                DuplicateGroup fresh = new DuplicateGroup(5, new[] { "bir.txt", "iki.txt" }.Select(n => new DuplicateFile { Path = folder.At(n), Modified = File.GetLastWriteTimeUtc(folder.At(n)) }));
                fresh.SelectCopies();
                Check.Equal(5L, tools.RecycleCopies(fresh));
                Check.Sequence(tools.Calls, "kutu iki.txt");
            }
        }
    }
}
