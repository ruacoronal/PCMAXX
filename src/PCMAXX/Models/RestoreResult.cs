using System.Collections.Generic;

namespace PCMAXX
{
    // Yedekten yüklenen sürücü paketleri
    public sealed class RestoreResult
    {
        public int Installed;     // Bir cihaza kuruldu
        public int Kept;          // Windows'a eklendi ama eldeki sürücü daha iyi ya da cihaz bağlı değil
        public bool Reboot;
        public bool Stopped;      // Bir komut süresinde bitmedi, kalan paketlere geçilmedi
        public int Untried;       // Durunca denenmeden kalanlar
        public readonly List<string> Failed = new List<string>();    // Dosya adı ve nedeni

        public int Added { get { return Installed + Kept; } }
    }
}
