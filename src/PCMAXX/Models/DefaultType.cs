using System.Collections.Generic;
using System.Windows.Media;

namespace PCMAXX
{
    // Bir dosya ya da bağlantı türü ve onu açan uygulama. Selected: seçenekleri gösteriliyor.
    public sealed class DefaultType : SelectableItem
    {
        public string Id { get; set; }                  // ".pdf" ya da "http"
        public string Name { get; set; }
        public ImageSource Icon { get; set; }
        public AppChoice Current { get; set; }          // null: seçilmemiş
        public List<AppChoice> Choices { get; set; }

        public bool IsFile { get { return Id.StartsWith(".", System.StringComparison.Ordinal); } }
        public string CurrentName { get { return Current == null ? Lang.T("Seçilmemiş") : Current.Name; } }
        public ImageSource CurrentIcon { get { return Current == null ? null : Current.Icon; } }
        public bool CanChange { get { return Choices.Exists(c => !c.IsCurrent); } }
    }

    // Bir türü açabilen uygulama
    public sealed class AppChoice
    {
        public string Name { get; set; }
        public ImageSource Icon { get; set; }
        public bool IsCurrent { get; set; }
        public string Link;                             // Uygulamanın Windows Ayarları'ndaki sayfası
    }
}
