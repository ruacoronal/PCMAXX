using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Markup;

namespace PCMAXX
{
    public enum LanguageChoice { Windows, Turkish, English }

    // Arayüz dili. Metinlerin kaynağı Türkçedir ve kodda durur, çevirileri Languages/en.po dosyasındadır.
    // Çevirisi olmayan metin Türkçe kalır; testler eksik çeviriyi hata sayar.
    public static class Lang
    {
        private static readonly Dictionary<string, string> english = Load("languages.en.po");
        private static readonly Formatter formatter = new Formatter();

        // Windows'un görüntü dili Türkçeyse Türkçe, başka bir dilse İngilizce
        internal static Func<bool> WindowsIsTurkish = () => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";

        public static bool IsEnglish { get; private set; }
        public static CultureInfo Culture { get; private set; }

        static Lang() { Use(LanguageChoice.Windows); }

        // Dil değiştiyse true döner.
        public static bool Use(LanguageChoice choice)
        {
            bool before = IsEnglish;
            IsEnglish = choice == LanguageChoice.English || (choice == LanguageChoice.Windows && !WindowsIsTurkish());
            // İngilizce Windows'ta kullanıcının kendi ülkesinin sayı ve tarih biçimi korunur.
            Culture = !IsEnglish ? CultureInfo.GetCultureInfo("tr-TR")
                : CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "en" ? CultureInfo.CurrentCulture : CultureInfo.GetCultureInfo("en-US");
            return IsEnglish != before;
        }

        public static string T(string text)
        {
            string translated;
            return IsEnglish && text != null && english.TryGetValue(text, out translated) ? translated : text;
        }

        // {0} gibi yerlere değer koyar. {0:driver|drivers} sayı 1 ise ilkini, değilse ikincisini yazar.
        public static string T(string text, params object[] values)
        {
            return string.Format(formatter, T(text), values);
        }

        // gettext biçiminin kullanılan kısmı: msgid, msgstr ve # ile başlayan açıklamalar
        internal static Dictionary<string, string> Parse(TextReader reader)
        {
            Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.Ordinal);
            StringBuilder key = new StringBuilder(), value = new StringBuilder(), current = key;
            for (string line = reader.ReadLine(); ; line = reader.ReadLine())
            {
                bool starts = line == null || line.StartsWith("msgid ", StringComparison.Ordinal);
                if (starts)
                {
                    if (key.Length > 0 && value.Length > 0) found.Add(key.ToString(), value.ToString());
                    if (line == null) return found;
                    key.Clear();
                    value.Clear();
                    current = key;
                }
                else if (line.StartsWith("msgstr ", StringComparison.Ordinal)) current = value;
                int first = line.IndexOf('"'), last = line.LastIndexOf('"');
                if (!line.StartsWith("#", StringComparison.Ordinal) && last > first) Unescape(line.Substring(first + 1, last - first - 1), current);
            }
        }

        private static void Unescape(string text, StringBuilder target)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '\\' || i + 1 == text.Length) { target.Append(text[i]); continue; }
                i++;
                target.Append(text[i] == 'n' ? '\n' : text[i]);
            }
        }

        private static Dictionary<string, string> Load(string resource)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                return Parse(reader);
        }

        private sealed class Formatter : IFormatProvider, ICustomFormatter
        {
            public object GetFormat(Type type) { return type == typeof(ICustomFormatter) ? this : null; }

            public string Format(string format, object value, IFormatProvider provider)
            {
                int split = format == null ? -1 : format.IndexOf('|');
                if (split >= 0) return Convert.ToInt64(value, CultureInfo.InvariantCulture) == 1 ? format.Substring(0, split) : format.Substring(split + 1);
                IFormattable formattable = value as IFormattable;
                return formattable != null ? formattable.ToString(format, Culture) : value == null ? "" : value.ToString();
            }
        }
    }

    // XAML'de: Text="{l:T 'Ayarlar'}"
    [MarkupExtensionReturnType(typeof(string))]
    public sealed class TExtension : MarkupExtension
    {
        private readonly string text;

        public TExtension(string text) { this.text = text; }

        public override object ProvideValue(IServiceProvider services) { return Lang.T(text); }
    }
}
