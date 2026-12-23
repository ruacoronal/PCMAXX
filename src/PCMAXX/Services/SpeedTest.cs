using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

namespace PCMAXX
{
    // Kendi geçici dosyasını yazıp okuyarak diskin hızını ölçer. Başka hiçbir dosyaya dokunmaz.
    public static class SpeedTest
    {
        public const long Size = 1024L * 1024 * 1024, Reserve = 4 * Size;
        public const string FileName = "hiz-testi.tmp";
        private const int Block = 8 * 1024 * 1024, Page = 4096;
        private const FileOptions Direct = (FileOptions)0x20000000;    // Windows'un önbelleği araya girmesin

        public static SpeedResult Run(string folder, long size, Action<double> progress, CancellationToken cancel)
        {
            size = Math.Max(Block, size / Block * Block);
            Directory.CreateDirectory(folder);
            CleanUp(folder);
            byte[] memory = new byte[Block + Page];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create()) random.GetBytes(memory);    // Sıkıştıran diskleri yanıltmaz
            GCHandle pin = GCHandle.Alloc(memory, GCHandleType.Pinned);
            try
            {
                // Önbelleksiz erişimde belleğin adresi de sayfa başına denk gelmelidir.
                int start = (int)((Page - pin.AddrOfPinnedObject().ToInt64() % Page) % Page);
                // Dosya kapanınca Windows siler: program öldürülse bile geride kalmaz.
                using (FileStream file = new FileStream(Path.Combine(folder, FileName), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, Direct | FileOptions.WriteThrough | FileOptions.DeleteOnClose))
                {
                    SpeedResult result = new SpeedResult();
                    result.Write = Measure(size, done => progress(0.45 * done), cancel, () => file.Write(memory, start, Block));
                    file.Position = 0;
                    result.Read = Measure(size, done => progress(0.45 + 0.35 * done), cancel, () => file.Read(memory, start, Block));
                    result.Random = ReadPages(file, memory, start, size, progress, cancel);
                    progress(1);
                    return result;
                }
            }
            catch (IOException e) { throw new UserException(Lang.T("Hız testi yapılamadı.") + " " + e.Message); }
            catch (UnauthorizedAccessException e) { throw new UserException(Lang.T("Hız testi yapılamadı.") + " " + e.Message); }
            finally { pin.Free(); }
        }

        private static double Measure(long size, Action<double> progress, CancellationToken cancel, Action step)
        {
            Stopwatch time = Stopwatch.StartNew();
            for (long done = 0; done < size; done += Block)
            {
                cancel.ThrowIfCancellationRequested();
                step();
                progress((double)(done + Block) / size);
            }
            return size / Math.Max(time.Elapsed.TotalSeconds, 0.0001);
        }

        // Rastgele yerlerden 4 KB'lık okumalar: programların açılışına en çok benzeyen yük
        private static double ReadPages(FileStream file, byte[] memory, int start, long size, Action<double> progress, CancellationToken cancel)
        {
            const int most = 20000;
            Random random = new Random(1);
            Stopwatch time = Stopwatch.StartNew();
            int count = 0;
            for (; count < most && time.ElapsedMilliseconds < 3000; count++)
            {
                if (count % 200 == 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    progress(0.8 + 0.2 * Math.Max((double)count / most, time.ElapsedMilliseconds / 3000.0));
                }
                file.Position = (long)(random.NextDouble() * (size / Page - 1)) * Page;
                file.Read(memory, start, Page);
            }
            return count * (double)Page / Math.Max(time.Elapsed.TotalSeconds, 0.0001);
        }

        public static void CleanUp(string folder)
        {
            try { File.Delete(Path.Combine(folder, FileName)); }
            catch (IOException) { }    // Süren bir test
            catch (UnauthorizedAccessException) { }
        }
    }
}
