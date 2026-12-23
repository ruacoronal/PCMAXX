using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace PCMAXX
{
    public enum DiskState { Healthy, Warning, Failing, Unknown }

    // Bir fiziksel disk. Diskin bildirmediği değerler null kalır.
    public sealed class DiskDetail
    {
        public string Name { get; set; }
        public string Kind = "", Firmware = "", Note = "";
        public long Size;
        public DiskState State = DiskState.Unknown;
        public int? Temperature;                  // °C
        public int? Used;                         // Üreticinin öngördüğü ömrün yüzde kaçı kullanıldı; 100'ü geçebilir
        public long? Hours, Starts, SuddenOffs, Errors, Written, Read;

        public string Detail { get { return string.Join("  ·  ", new[] { Kind, Format.Bytes(Size) }.Where(t => t != "")); } }
        public ImageSource Icon { get { return Icons.Get("storage"); } }
        public ImageSource StateIcon { get { return Icons.Get(State == DiskState.Healthy ? "check" : State == DiskState.Unknown ? "other" : State == DiskState.Warning ? "warning" : "error"); } }

        public string StateText
        {
            get
            {
                return State == DiskState.Healthy ? Lang.T("Sağlıklı") : State == DiskState.Warning ? Lang.T("Uyarı veriyor, yedek alın")
                    : State == DiskState.Failing ? Lang.T("Arızalı, hemen yedek alın") : Lang.T("Durumu bilinmiyor");
            }
        }

        public string NoteText { get { return Note; } }

        public List<InfoField> Fields
        {
            get
            {
                InfoSection fields = new InfoSection("storage", "");
                if (Temperature != null) fields.Add(Lang.T("Sıcaklık"), Temperature + " °C");
                if (Used != null) fields.Add(Lang.T("Kalan ömür"), Lang.T("yaklaşık {0}", Format.Percent(Math.Max(0, 100 - Used.Value))));
                if (Hours != null) fields.Add(Lang.T("Çalışma süresi"), Lang.T("{0} saat", Hours.Value.ToString("N0", Lang.Culture)));
                if (Written != null) fields.Add(Lang.T("Bugüne dek yazılan"), Amount(Written.Value));
                if (Read != null) fields.Add(Lang.T("Bugüne dek okunan"), Amount(Read.Value));
                if (Starts != null) fields.Add(Lang.T("Açılma sayısı"), Starts.Value.ToString("N0", Lang.Culture));
                if (SuddenOffs != null) fields.Add(Lang.T("Ani güç kesilmesi"), SuddenOffs.Value.ToString("N0", Lang.Culture));
                if (Errors != null) fields.Add(Lang.T("Düzeltilemeyen hata"), Errors.Value.ToString("N0", Lang.Culture));
                fields.Add(Lang.T("Aygıt yazılımı"), Firmware);
                return fields.Fields;
            }
        }

        private static string Amount(long bytes) { return bytes == 0 ? "0" : Format.Bytes(bytes); }
    }

    public sealed class SpeedResult
    {
        public double Write, Read, Random;    // Saniyede bayt
    }
}
