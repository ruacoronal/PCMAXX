using System.Collections.Generic;
using System.Windows.Media;

namespace PCMAXX
{
    // Disk analizindeki bir klasör ya da dosya
    public sealed class FolderNode
    {
        public string Name { get; set; }
        public string Path;              // Klasöre toplanan küçük dosyalarda null
        public bool IsFolder { get; set; }
        public long Size;                // Alt klasörlerle birlikte
        public FolderNode Parent;
        public readonly List<FolderNode> Children = new List<FolderNode>();

        public bool CanOpen { get { return IsFolder && Children.Count > 0; } }
        public bool HasPath { get { return Path != null; } }
        public string SizeText { get { return Size == 0 ? Lang.T("Boş") : Format.Bytes(Size); } }
        public double Share { get { return Parent == null || Parent.Size == 0 ? 1 : (double)Size / Parent.Size; } }
        public string ShareText { get { return Share < 0.01 ? Lang.T("%1'den az") : Format.Percent((int)(Share * 100 + 0.5)); } }
        public ImageSource Icon { get { return Icons.Get(IsFolder ? "folder" : "document"); } }
    }
}
