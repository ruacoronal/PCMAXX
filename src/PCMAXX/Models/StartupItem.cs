using System.Windows.Media;
using Microsoft.Win32;

namespace PCMAXX
{
    public sealed class StartupItem
    {
        public string Name { get; set; }
        public string Publisher { get; set; }
        public ImageSource Icon { get; set; }
        public bool Enabled { get; set; }
        public RegistryHive Hive;
        public string ApprovedKey;                 // StartupApproved altındaki anahtar
        public string ValueName;
    }
}
