using System;
using System.Windows.Media;

namespace PCMAXX
{
    public sealed class DriverItem
    {
        public string Name { get; set; }
        public string Provider { get; set; }
        public string Version { get; set; }
        public DateTime? Date { get; set; }
        public string Category { get; set; }
        public string CategoryText { get { return Lang.T(Category); } }
        public string DeviceId;
        public string DeviceClass = "", Inf = "", Signer = "", HardwareId = "";
        public string Service = "";                // Sürücü dosyasının Windows'taki adı, "nvlddmkm" gibi

        public bool IsFirmware
        {
            get { return string.Equals(DeviceClass, "Firmware", StringComparison.OrdinalIgnoreCase) || (DeviceId ?? "").StartsWith(@"UEFI\", StringComparison.OrdinalIgnoreCase); }
        }

        public string DateText { get { return Format.Date(Date); } }
        public ImageSource Icon { get { return Icons.Get(Format.Icon(Category)); } }
    }
}
