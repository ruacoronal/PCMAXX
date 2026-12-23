using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PCMAXX
{
    // Sürücü paketinin tanım dosyası
    public static class InfFile
    {
        // Windows'un aygıt yazılımı sınıfı; numarası bütün bilgisayarlarda aynıdır.
        private static readonly Regex firmware = new Regex(
            @"^[ \t]*Class(Guid)?[ \t]*=[ \t]*""?[ \t]*(Firmware|\{f2e7dd72-6468-4e36-b6f1-6488f42c1b52\})[ \t]*""?[ \t]*(;.*)?$", RegexOptions.IgnoreCase | RegexOptions.Multiline);

        // Okunamayan dosya aygıt yazılımı sayılır: pille yüklenmemesi, yanılmanın daha zararsız yönüdür.
        public static bool IsFirmware(string file)
        {
            try
            {
                using (StreamReader reader = new StreamReader(file, Encoding.Default, true))
                    return firmware.IsMatch(reader.ReadToEnd().Replace("\0", "").Replace("\r", ""));    // İşaretsiz UTF-16'da harflerin arası sıfırdır
            }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }
    }
}
