using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace PCMAXX
{
    // Sorun ararken okunan kayıt dosyası. Yalnızca bu bilgisayarda durur; büyüyünce eskisi bir yana alınır.
    public static class Journal
    {
        private const long Limit = 512 * 1024;
        private static readonly object gate = new object();

        public static string Path;    // null: yazılmaz

        public static string OldPath { get { return Path + ".eski"; } }

        public static void Write(string text, Exception error = null)
        {
            if (Path == null) return;
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + text + (error == null ? "" : Environment.NewLine + error) + Environment.NewLine;
            lock (gate)
            {
                try
                {
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                    FileInfo file = new FileInfo(Path);
                    if (file.Exists && file.Length > Limit)
                    {
                        File.Delete(OldPath);
                        File.Move(Path, OldPath);
                    }
                    File.AppendAllText(Path, line, new UTF8Encoding(true));
                }
                catch (IOException) { }    // Kayıt yazılamıyor diye iş durmaz
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
