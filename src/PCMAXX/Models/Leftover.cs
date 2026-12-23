using System.Windows.Media;

namespace PCMAXX
{
    // Kaldırılan programdan kalmış olabilecek bir klasör
    public sealed class Leftover : SelectableItem
    {
        public string Path { get; set; }
        public long Size;
        public string Name { get { return Path; } }
        public string SizeText { get { return Size > 0 ? Format.Bytes(Size) : Lang.T("Boş"); } }
        public ImageSource Icon { get { return Icons.Get("folder"); } }
    }
}
