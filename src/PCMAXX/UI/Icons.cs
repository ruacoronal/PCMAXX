using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PCMAXX
{
    // Assets/Icons klasöründeki PNG'ler exe'nin içine "icons.<ad>.png" olarak gömülür.
    // Kaynak: Microsoft Fluent UI System Icons (MIT), bkz. Assets/Icons/LICENSE.txt
    public static class Icons
    {
        private const string Prefix = "icons.";
        private static readonly Dictionary<string, ImageSource> cache = new Dictionary<string, ImageSource>();

        public static ImageSource Get(string name)
        {
            ImageSource image;
            if (cache.TryGetValue(name, out image)) return image;
            using (Stream stream = Open(name + ".png"))
            {
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                cache[name] = image = bitmap;
            }
            return image;
        }

        public static bool Exists(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceInfo(Prefix + name + ".png") != null;
        }

        public static string License() { return Paragraphs(Open("LICENSE.txt")); }
        public static string FontLicense() { return Paragraphs(Assembly.GetExecutingAssembly().GetManifestResourceStream("fonts.OFL.txt")); }

        private static string Paragraphs(Stream text)
        {
            // Dosyadaki satır sonları pencerenin genişliğine uymaz; yalnızca paragraflar korunur.
            using (StreamReader reader = new StreamReader(text))
                return string.Join("\n\n", Regex.Split(reader.ReadToEnd().Trim(), @"\r?\n\s*\n").Select(p => Regex.Replace(p, @"\s+", " ").Trim()));
        }

        // XAML'deki {DynamicResource Icon.<ad>} başvurularını doldurur.
        public static void AddTo(ResourceDictionary resources)
        {
            foreach (string resource in Assembly.GetExecutingAssembly().GetManifestResourceNames())
                if (resource.StartsWith(Prefix, StringComparison.Ordinal) && resource.EndsWith(".png", StringComparison.Ordinal))
                {
                    string name = resource.Substring(Prefix.Length, resource.Length - Prefix.Length - 4);
                    resources["Icon." + name] = Get(name);
                }
        }

        private static Stream Open(string file)
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefix + file);
            if (stream == null) throw new InvalidOperationException("Programın içinde " + file + " yok.");
            return stream;
        }
    }
}
