using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace PCMAXX
{
    // Tamamlanan yedeğin klasörüne konan işaret dosyası. Yarıda kalan bir yedekte bulunmaz.
    public static class BackupMark
    {
        public const string FileName = "pcmaxx-yedek.txt";

        // Aynı klasöre yeniden yedek alınırsa eski işaret yarım kalan yenisini tamam göstermesin.
        public static void Clear(string folder)
        {
            string file = Path.Combine(folder, FileName);
            if (File.Exists(file)) File.Delete(file);
        }

        public static void Write(string folder, DateTime now)
        {
            File.WriteAllText(Path.Combine(folder, FileName), "PCMAXX " + Program.Version + ", " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + Environment.NewLine);
        }

        // İşaret 6.3.0 ile geldi. Daha eski yedekler, programın verdiği klasör adından tanınır.
        public static BackupState Read(string folder)
        {
            if (File.Exists(Path.Combine(folder, FileName))) return BackupState.Complete;
            return Regex.IsMatch(Path.GetFileName(folder.TrimEnd('\\')), @"^((Surucu-Yedegi|Driver-Backup)-\d{4}-\d\d-\d\d-\d{4}|\d{4}-\d\d-\d\d \d{4} .+)$") ? BackupState.Unverified : BackupState.Foreign;
        }
    }
}
