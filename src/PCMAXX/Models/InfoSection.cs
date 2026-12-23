using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace PCMAXX
{
    // Sistem bilgisi sayfasındaki bir kart: "Bellek", "Ekran kartı"...
    public sealed class InfoSection
    {
        public string Title { get; private set; }
        public string IconName;
        public ImageSource Icon { get { return Icons.Get(IconName); } }
        public List<InfoField> Fields { get; private set; }

        public InfoSection(string icon, string title)
        {
            IconName = icon;
            Title = title;
            Fields = new List<InfoField>();
        }

        // Boş değerler gösterilmez.
        public InfoSection Add(string name, string value, bool secret = false)
        {
            if (!string.IsNullOrWhiteSpace(value)) Fields.Add(new InfoField { Name = name, Value = value.Trim(), Secret = secret });
            return this;
        }

        // Seri numaraları istenmedikçe ne ekranda, ne panoda, ne raporda görünür.
        public InfoSection Shown(bool secrets)
        {
            InfoSection copy = new InfoSection(IconName, Title);
            copy.Fields.AddRange(Fields.Select(f => f.Secret && !secrets ? new InfoField { Name = f.Name, Value = Lang.T("Gizli"), Secret = true } : f));
            return copy;
        }
    }

    public sealed class InfoField
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public bool Secret;
    }
}
