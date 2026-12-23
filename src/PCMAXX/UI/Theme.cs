using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;

namespace PCMAXX
{
    public sealed class Accent
    {
        public string Id;
        public Color Light, Strong, Deep;    // Işık ve yay; üzerine beyaz yazı gelen yüzey; geçişin koyu ucu
    }

    // XAML'deki {DynamicResource ...} renklerini doldurur.
    public static class Theme
    {
        public static readonly Accent[] Accents =
        {
            Make("blue", "#2F6BFF", "#2563EB", "#4F46E5"),
            Make("violet", "#8B5CF6", "#7C3AED", "#5B21B6"),
            Make("teal", "#0EA5B7", "#0E7490", "#155E75"),
            Make("green", "#10B981", "#047857", "#065F46"),
            Make("rose", "#E64980", "#BE185D", "#9D174D"),
            Make("graphite", "#64748B", "#475569", "#334155")
        };

        public static bool Dark { get; private set; }
        public static bool HighContrast { get; private set; }    // Windows'un karşıt renkleri kullanılıyor
        public static Accent Current { get; private set; }
        public static Color Back { get { return Parse(Dark ? "#0E1524" : "#F7F9FE"); } }
        public static Color Groove { get { return Parse(Dark ? "#24FFFFFF" : "#1C1F3F77"); } }

        // ad, açık tema, koyu tema
        private static readonly string[,] Brushes =
        {
            { "Ink", "#0F1B33", "#EAF0FC" }, { "Muted", "#53607A", "#A9B6D0" }, { "Base", "#F7F9FE", "#0E1524" },
            { "CardHover", "#F2FFFFFF", "#26FFFFFF" }, { "Line", "#1A1F3F77", "#1FFFFFFF" }, { "Edge", "#FFFFFF", "#24FFFFFF" },
            { "NoteText", "#9A4B00", "#FFC069" }, { "BadText", "#B4232F", "#FF9AA5" }, { "GoodText", "#04785A", "#5EE0B5" },
            { "Field", "#CCFFFFFF", "#1AFFFFFF" }, { "FieldEdge", "#331F3F77", "#33FFFFFF" }, { "Light", "#0F1B33", "#FFFFFF" },
            { "NavHover", "#80FFFFFF", "#12FFFFFF" }, { "NavOn", "#FFFFFF", "#24FFFFFF" }, { "GrooveFill", "#141F3F77", "#1AFFFFFF" },
            { "BoxEdge", "#7F8CA5", "#8393B3" }, { "Knob", "#53607A", "#C3CDE2" }, { "Scroll", "#4D1F3F77", "#4DFFFFFF" }, { "ScrollHover", "#991F3F77", "#99FFFFFF" },
            { "Surface", "#F5FFFFFF", "#FA1A2438" }, { "UnderFill", "#FFFFFF", "#0E1524" }, { "Veil", "#4D8FA3C7", "#99060A14" }, { "CaptionHover", "#1A0F1B33", "#1FFFFFFF" },
            { "DialOuter", "#66FFFFFF", "#0FFFFFFF" }, { "DialEdge", "#CCFFFFFF", "#24FFFFFF" }, { "DialBase", "#FFFFFF", "#16203A" }
        };

        public static void Apply(ResourceDictionary resources, Settings settings)
        {
            HighContrast = SystemParameters.HighContrast;
            Dark = HighContrast ? IsDark(SystemColors.WindowColor) : settings.Theme == ThemeChoice.Dark || (settings.Theme == ThemeChoice.Windows && WindowsIsDark());
            Current = Accents.First(a => a.Id == settings.Accent);

            for (int i = 0; i < Brushes.GetLength(0); i++)
                resources[Brushes[i, 0]] = Frozen(new SolidColorBrush(Parse(Brushes[i, Dark ? 2 : 1])));
            resources["Card"] = Gradient(Dark ? "#1FFFFFFF" : "#D9FFFFFF", Dark ? "#0FFFFFFF" : "#99FFFFFF", new Point(0, 1));
            resources["Tile"] = Gradient(Dark ? "#EEF3FF" : "#FFFFFF", Dark ? "#C4D3FA" : "#DCE7FF", new Point(1, 1));
            resources["DialInner"] = Gradient(Dark ? "#26324F" : "#FFFFFF", Dark ? "#18223A" : "#99EAF1FF", new Point(0.6, 1));
            resources["Blue"] = Frozen(new SolidColorBrush(Current.Strong));
            resources["AccentText"] = Frozen(new SolidColorBrush(Dark ? Mix(Current.Light, Colors.White, 0.4) : Current.Strong));
            resources["AccentSoft"] = Frozen(new SolidColorBrush(Color.FromArgb((byte)(Dark ? 0x40 : 0x1F), Current.Light.R, Current.Light.G, Current.Light.B)));
            resources["BlueFill"] = Frozen(new LinearGradientBrush(Current.Strong, Current.Deep, new Point(0, 0), new Point(1, 1)));
            resources["OnBlue"] = System.Windows.Media.Brushes.White;    // Ana rengin üstündeki yazı
            Color clear = Back;
            clear.A = 0;    // Saydam beyaz kullanılsa koyu temada geçişler grileşirdi
            resources["Clear"] = clear;
            resources["Shadow"] = Frozen(new DropShadowEffect { Color = Dark ? Colors.Black : Parse("#1F3F77"), Opacity = Dark ? 0.45 : 0.16, BlurRadius = 28, ShadowDepth = 8, Direction = 270 });
            if (HighContrast) ApplyContrast(resources);
        }

        // Karşıtlık temasında cam ve geçiş yerine kullanıcının Windows'ta seçtiği düz renkler kullanılır.
        internal static void ApplyContrast(ResourceDictionary resources)
        {
            foreach (string name in new[] { "Ink", "Muted", "NoteText", "BadText", "GoodText", "Light", "Line", "Edge", "FieldEdge", "BoxEdge", "Knob", "Scroll", "DialEdge" }) resources[name] = SystemColors.WindowTextBrush;
            foreach (string name in new[] { "Base", "Card", "CardHover", "Field", "Surface", "UnderFill", "DialOuter", "DialBase", "DialInner", "Veil", "GrooveFill", "Tile" }) resources[name] = SystemColors.WindowBrush;
            foreach (string name in new[] { "Blue", "BlueFill", "AccentText", "ScrollHover" }) resources[name] = SystemColors.HotTrackBrush;
            foreach (string name in new[] { "NavHover", "NavOn", "AccentSoft", "CaptionHover" })
            {
                Color color = SystemColors.HotTrackColor;
                resources[name] = Frozen(new SolidColorBrush(Color.FromArgb(0x40, color.R, color.G, color.B)));
            }
            resources["OnBlue"] = SystemColors.WindowBrush;
        }

        private static bool IsDark(Color color) { return color.R * 0.3 + color.G * 0.6 + color.B * 0.1 < 128; }

        // Camın ardındaki renk: ana rengin zemine yedirilmiş hali
        public static Color Tint(Color color)
        {
            return Mix(color, Back, Dark ? 0.66 : 0.7);
        }

        public static Color Parse(string value) { return (Color)ColorConverter.ConvertFromString(value); }

        private static bool WindowsIsDark()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return key != null && Equals(key.GetValue("AppsUseLightTheme"), 0);
        }

        private static Color Mix(Color from, Color to, double amount)
        {
            return Color.FromRgb((byte)(from.R + (to.R - from.R) * amount), (byte)(from.G + (to.G - from.G) * amount), (byte)(from.B + (to.B - from.B) * amount));
        }

        private static Accent Make(string id, string light, string strong, string deep)
        {
            return new Accent { Id = id, Light = Parse(light), Strong = Parse(strong), Deep = Parse(deep) };
        }

        private static Brush Gradient(string from, string to, Point end)
        {
            return Frozen(new LinearGradientBrush(Parse(from), Parse(to), new Point(0, 0), end));
        }

        private static T Frozen<T>(T value) where T : Freezable
        {
            value.Freeze();
            return value;
        }
    }
}
