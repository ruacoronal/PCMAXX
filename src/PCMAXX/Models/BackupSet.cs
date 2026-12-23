using System;
using System.Windows;
using System.Windows.Media;

namespace PCMAXX
{
    public enum BackupState
    {
        Complete,      // PCMAXX bitirmiş ve işaretlemiş
        Unverified,    // Adı PCMAXX'in verdiği gibi ama işareti yok: 6.3.0'dan önce alınmış ya da yarıda kalmış
        Foreign        // Sürücü paketi içeren başka bir klasör
    }

    // Yedek klasöründeki bir sürücü yedeği
    public sealed class BackupSet
    {
        public string Path;
        public string Name { get; set; }
        public DateTime Date;
        public int Packages;
        public long Size;
        public BackupState State;

        public string Detail { get { return Format.Date(Date) + "  ·  " + Lang.T("{0} paket", Packages) + "  ·  " + Format.Bytes(Size); } }
        public string Note
        {
            get
            {
                return State == BackupState.Unverified ? Lang.T("Tamamlandığı doğrulanamıyor: eski bir sürümle alınmış ya da yarıda kalmış olabilir.")
                    : State == BackupState.Foreign ? Lang.T("PCMAXX yedeği gibi görünmüyor, içinde sürücü paketleri var.") : "";
            }
        }
        public Visibility DeleteVisibility { get { return State == BackupState.Foreign ? Visibility.Collapsed : Visibility.Visible; } }    // Programın almadığı klasör silinmez
        public ImageSource Icon { get { return Icons.Get("backup"); } }
    }
}
