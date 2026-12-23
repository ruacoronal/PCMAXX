using System;
using System.Linq;
using System.Windows.Media;
using Microsoft.Win32;

namespace PCMAXX
{
    // "Programlar ve Özellikler" listesindeki bir program
    public sealed class InstalledApp
    {
        public string Name { get; set; }
        public string Publisher { get; set; }
        public string Version { get; set; }
        public ImageSource Icon { get; set; }
        public long Size;                 // Programın bildirdiği boyut; bilinmiyorsa 0
        public DateTime? Installed;
        public string Command;            // Programın kendi kaldırma komutu
        public string Folder = "";        // Programın bildirdiği kurulum klasörü
        public string IconPath = "";      // Kayıttaki simge yolu

        // Kayıt defterindeki yeri. Kullanıcıya kurulan programların kaydını yönetici olmayan
        // yazılımlar da değiştirebildiği için kaldırma komutları yönetici izniyle çalıştırılmaz.
        public RegistryHive Hive;
        public RegistryView View;
        public string Key;

        public string SizeText { get { return Format.Bytes(Size); } }
        public string Detail
        {
            get { return string.Join("  ·  ", new[] { Publisher, Version, Format.Date(Installed) }.Where(t => !string.IsNullOrEmpty(t))); }
        }
    }
}
