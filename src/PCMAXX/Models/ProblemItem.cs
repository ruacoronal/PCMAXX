using System.Windows.Media;

namespace PCMAXX
{
    public sealed class ProblemItem
    {
        public string Name { get; set; }
        public ImageSource Icon { get { return Icons.Get("warning"); } }
        public string Explanation { get; set; }
        public string HardwareId { get; set; }
        public string DeviceId;
        public string DeviceClass = "";
        public uint Code;
    }
}
