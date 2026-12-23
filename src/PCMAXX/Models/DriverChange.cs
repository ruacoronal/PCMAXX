using System;
using System.Windows.Media;

namespace PCMAXX
{
    // Zaman çizelgesindeki bir satır: bir cihazın sürücüsü bir sürümden diğerine geçti
    public sealed class DriverChange
    {
        public DateTime Date;
        public bool Exact;                         // Tarih Windows'un kaydından; değilse taramanın fark ettiği an
        public bool Latest;                        // Son taramada bulundu
        public string DeviceId = "", Name = "", Provider = "", OldProvider = "", Category = "Diğer";
        public string Old = "";                    // Boş: cihaz ilk kez görüldü
        public string New = "";

        // "NVIDIA" ile "NVIDIA Corporation", "INTEL" ile "Intel(R) Corporation" aynıdır.
        private static string Maker(string provider) { return provider.Replace("(R)", "").Split(' ')[0]; }
        private bool ProviderChanged { get { return OldProvider != "" && Provider != "" && !string.Equals(Maker(OldProvider), Maker(Provider), StringComparison.OrdinalIgnoreCase); } }

        public bool Older
        {
            get
            {
                Version before, after;    // Başka üreticilerin sürüm numaraları karşılaştırılamaz
                return !ProviderChanged && Version.TryParse(Old, out before) && Version.TryParse(New, out after) && after < before;
            }
        }

        public string Title { get { return Name; } }
        public string Detail
        {
            get
            {
                string text = Old == "" ? Lang.T("Yeni cihaz, sürüm {0}", New) : ProviderChanged ? Lang.T("{0} sürücüsünün yerine geldi, sürüm {1}", OldProvider, New) : Older ? Lang.T("{0} sürümünden eski sürüme dönüldü: {1}", Old, New) : Lang.T("{0} sürümünden {1} sürümüne geçti", Old, New);
                return text + (Provider == "" ? "" : "  ·  " + Provider) + (Exact ? "" : "  ·  " + Lang.T("taramada fark edildi"));
            }
        }
        public string Time { get { return Date.ToString("HH:mm", Lang.Culture); } }
        public string Day { get { return (Latest ? Lang.T("Son iki tarama arasında") + "  ·  " : "") + new HistoryEntry { Date = Date }.Day; } }
        public ImageSource Icon { get { return Icons.Get(Format.Icon(Category)); } }
    }

    public sealed class DriverTimeline
    {
        public DateTime? Last, Previous;           // Son iki taramanın zamanı
        public readonly System.Collections.Generic.List<DriverChange> Changes = new System.Collections.Generic.List<DriverChange>();    // Yeniden eskiye
    }
}
