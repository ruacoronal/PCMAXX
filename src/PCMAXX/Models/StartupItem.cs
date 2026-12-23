using System.Linq;
using System.Windows.Media;
using Microsoft.Win32;

namespace PCMAXX
{
    public enum StartupKind { Program, Task, Service }

    public sealed class StartupItem
    {
        public StartupKind Kind;
        public string Note { get; set; }           // Ne zaman başladığı ya da neden kapatılamadığı
        public bool Locked;                        // Windows ve güvenlik yazılımı parçaları kapatılamaz
        public bool CanChange { get { return !Locked; } }
        public string File;                        // Çalıştırılan dosya; bilinmiyorsa null ya da boş
        public string Target;                      // Görevin yolu ya da hizmetin adı
        public string Detail { get { return string.Join("  ·  ", new[] { Publisher, Note }.Where(t => !string.IsNullOrEmpty(t))); } }

        public string Name { get; set; }
        public string Publisher { get; set; }
        public ImageSource Icon { get; set; }
        public bool Enabled { get; set; }
        public RegistryHive Hive;
        public string ApprovedKey;                 // StartupApproved altındaki anahtar
        public string ValueName;
    }
}
