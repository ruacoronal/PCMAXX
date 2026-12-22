using System;
using System.IO;
using System.Linq;

namespace PCMAXX.Tests
{
    // Dosya silen kod: yalnızca testin geçici klasöründe çalışır.
    public static class FileToolsTests
    {
        [Test]
        public static void Only_old_and_unlocked_files_inside_the_folder_are_deleted()
        {
            using (TestFolder folder = new TestFolder())
            using (TestFolder outside = new TestFolder())
            {
                folder.Write("eski.tmp", "12345", 10);
                folder.Write(@"alt\eski2.tmp", "12345", 10);
                string locked = folder.Write("açık.tmp", "12345", 10), fresh = folder.Write("yeni.tmp"), extracted = folder.Write("yeni çıkarılmış.tmp");
                File.SetLastWriteTime(extracted, DateTime.Now.AddDays(-10));
                string other = outside.Write("dışarıda.txt", "12345", 10);
                folder.Link("bağlantı", outside.Path);

                Tuple<int, long> result;
                using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
                    result = FileTools.DeleteFiles(folder.Path, DateTime.Now.AddDays(-3));

                Check.Equal(2, result.Item1, "silinen dosya");
                Check.Equal(10L, result.Item2, "silinen bayt");
                Check.That(File.Exists(locked) && File.Exists(fresh) && File.Exists(extracted), "kullanımdaki ve yeni dosyalar kalır");
                Check.That(File.Exists(other), "bağlantının gösterdiği klasöre dokunulmaz");
            }
        }

        [Test]
        public static void Browser_cache_is_cleaned_without_touching_passwords_or_links()
        {
            using (TestFolder folder = new TestFolder())
            using (TestFolder outside = new TestFolder())
            {
                folder.Write(@"Default\Cache\a\1");
                folder.Write(@"Default\Cache\2");
                folder.Write(@"Profile 1\Cache\3");
                string passwords = folder.Write(@"Profile 1\Login Data"), cookies = folder.Write(@"Profile 1\Network\Cookies");
                string other = outside.Write(@"Cache\4");
                folder.Link("Profile 2", outside.Path);

                long freed = new SystemTools().CleanJunk(new JunkItem { Name = "önbellek", Paths = new[] { folder.At(@"*\Cache") } });

                Check.Equal(15L, freed);
                Check.That(File.Exists(passwords) && File.Exists(cookies) && File.Exists(other), "yalnızca önbellek silinir");
            }
        }

        [Test]
        public static void Files_of_a_running_program_are_not_cleaned()
        {
            using (TestFolder folder = new TestFolder())
            {
                string file = folder.Write("önbellek");
                string self = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
                Check.Throws<UserException>(() => new SystemTools().CleanJunk(new JunkItem { Name = "x", Process = self, ProcessTitle = "Bu test", Paths = new[] { folder.Path } }));
                Check.That(File.Exists(file), "dosya kalır");
            }
        }

        [Test]
        public static void Large_file_search_does_not_follow_links()
        {
            using (TestFolder folder = new TestFolder())
            using (TestFolder outside = new TestFolder())
            {
                folder.Write("küçük", "1");
                folder.Write(@"alt\büyük", "123456789");
                outside.Write("dışarıda", "123456789");
                folder.Link("bağlantı", outside.Path);
                Check.Sequence(SystemTools.FindLargeFiles(folder.Path, 5).Select(f => f.Name), "büyük");
            }
        }
    }
}
