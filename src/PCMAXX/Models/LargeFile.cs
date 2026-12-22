using System.IO;
using System.Windows;
using System.Windows.Media;

namespace PCMAXX
{
    public sealed class LargeFile
    {
        public string Path { get; set; }
        public string Name { get { return System.IO.Path.GetFileName(Path); } }
        public string Detail { get; set; }
        public string SizeText { get { return Format.Bytes(Size); } }
        public ImageSource Icon { get { return Icons.Get("document"); } }
        public long Size;
    }
}
