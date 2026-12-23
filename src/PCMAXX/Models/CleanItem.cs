using System.Windows;
using System.Windows.Media;

namespace PCMAXX
{
    // Temizleyicideki bir satır: kopuk cihaz ya da eski sürücü paketi
    public sealed class CleanItem : SelectableItem
    {
        public bool IsPackage;
        public bool Recent;                        // Yakın zamanda ya da bilinmeyen bir tarihte değiştirilmiş paket: geri dönmek için gerekebilir
        public string Id;                          // Cihaz kimliği ya da oemXX.inf
        public string Name { get; set; }
        public string Category { get; set; }
        public string Detail { get; set; }
        public string Note { get; set; }           // Neden seçili gelmediği; yoksa boş
        public long Size;
        public ImageSource Icon { get { return Icons.Get(IsPackage ? "component" : Format.Icon(Category)); } }
    }
}
