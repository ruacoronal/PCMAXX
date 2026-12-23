using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace PCMAXX
{
    public enum JunkKind { Files, RecycleBin, UpdateCache }

    public sealed class JunkItem : SelectableItem
    {
        public JunkKind Kind;
        public string Id = "";                     // Yalnızca zamanlanmış bakımın temizleyebildiği bölümlerde dolu, bkz. Settings.SafeJunk
        public string Group { get; set; }
        public string Name { get; set; }
        public string Note { get; set; }
        public string IconName;
        public string[] Paths = new string[0];     // Klasör adlarında * kullanılabilir
        public int MinDays;                        // Bundan yeni dosyalara dokunulmaz
        public string Process;                     // Açıkken temizlenmeyecek program
        public string ProcessTitle;
        public long Size;
        public int Count;
        public bool Selectable { get; set; }

        public JunkItem() { Selectable = true; Note = ""; }

        public ImageSource Icon { get { return Icons.Get(IconName); } }
        public string SizeText { get { return Size > 0 ? Format.Bytes(Size) : Lang.T("Boş"); } }
    }
}
