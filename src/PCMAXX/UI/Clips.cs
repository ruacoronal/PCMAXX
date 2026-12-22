using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace PCMAXX
{
    // Hazır 3D modellerden görüntülenmiş animasyonlar. Bir klip: kare sayısı, karelerin
    // uzunlukları, JPEG kareler. Her karenin sol yarısı beyaz üzerindeki renk, sağ yarısı saydamlıktır.
    // Kaynak: Puffy 3D icons, Pablo Stanley (CC0)
    public static class Clips
    {
        public const double FramesPerSecond = 25;
        private static readonly Dictionary<string, WeakReference<BitmapSource[]>> cache = new Dictionary<string, WeakReference<BitmapSource[]>>();
        private static readonly Dictionary<string, BitmapSource> stills = new Dictionary<string, BitmapSource>();

        public static BitmapSource Still(string name)
        {
            BitmapSource image;
            if (!stills.TryGetValue(name, out image)) stills[name] = image = Decode(Read(name, 1)[0]);
            return image;
        }

        public static async Task<BitmapSource[]> Load(string name)
        {
            BitmapSource[] frames;
            WeakReference<BitmapSource[]> known;
            if (cache.TryGetValue(name, out known) && known.TryGetTarget(out frames)) return frames;
            frames = await Task.Run(() => Read(name, int.MaxValue).Select(Decode).ToArray());
            cache[name] = new WeakReference<BitmapSource[]>(frames);
            return frames;
        }

        private static List<byte[]> Read(string name, int limit)
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("clips." + name + ".clip");
            if (stream == null) throw new InvalidOperationException("Programın içinde " + name + " animasyonu yok.");
            using (BinaryReader reader = new BinaryReader(stream))
            {
                int[] lengths = new int[reader.ReadInt32()];
                for (int i = 0; i < lengths.Length; i++) lengths[i] = reader.ReadInt32();
                return lengths.Take(limit).Select(length => reader.ReadBytes(length)).ToList();
            }
        }

        private static BitmapSource Decode(byte[] jpeg)
        {
            // WPF'nin JPEG okuyucusu her karede renk profili yükler ve arayüzü kilitleyebilir; GDI+ yüklemez.
            int size, stride;
            byte[] input;
            using (System.Drawing.Bitmap source = new System.Drawing.Bitmap(new MemoryStream(jpeg)))
            {
                size = source.Height;
                System.Drawing.Imaging.BitmapData data = source.LockBits(new System.Drawing.Rectangle(0, 0, size * 2, size),
                    System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                stride = data.Stride;
                input = new byte[stride * size];
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0, input, 0, input.Length);
                source.UnlockBits(data);
            }
            byte[] output = new byte[size * size * 4];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int from = y * stride + x * 4, to = (y * size + x) * 4;
                    int alpha = input[from + size * 4];
                    if (alpha < 6) continue;    // JPEG gürültüsü
                    for (int c = 0; c < 3; c++)    // Beyazı çıkarınca saydamlıkla çarpılmış renk kalır
                        output[to + c] = (byte)Math.Max(0, Math.Min(alpha, input[from + c] - 255 + alpha));
                    output[to + 3] = (byte)alpha;
                }
            BitmapSource result = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, output, size * 4);
            result.Freeze();
            return result;
        }
    }
}
