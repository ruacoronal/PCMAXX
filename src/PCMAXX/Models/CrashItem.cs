using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace PCMAXX
{
    public enum CrashKind { BlueScreen, SuddenOff, Driver, Hardware }

    // Çökme geçmişindeki bir satır
    public sealed class CrashItem
    {
        public CrashKind Kind;
        public DateTime Date;
        public long Code;                          // Mavi ekranın durma kodu; bilinmiyorsa 0
        public string Suspect = "";                // Şüpheli sürücünün Windows'taki adı, "nvlddmkm" gibi
        public string DeviceId;                    // Olayın kendisi cihazı söylüyorsa
        public int Count = 1;                      // Aynı gün yinelenen olaylar tek satırda toplanır

        public string Title { get; set; }
        public string Detail { get; set; }
        public string DeviceName { get; set; }     // İlgili sürücü bulunduysa adı; yoksa boş
        public DriverItem Driver;

        public CrashItem() { DeviceName = ""; Detail = ""; }

        public bool HasDriver { get { return Driver != null; } }
        public string DeviceText { get { return Kind == CrashKind.Driver && DeviceId != null ? Lang.T("Aygıt: {0}", DeviceName) : Lang.T("Olası ilgili aygıt: {0}", DeviceName); } }
        public string Time { get { return Count > 1 ? Lang.T("{0} kez", Count) : Date.ToString("HH:mm", Lang.Culture); } }
        public string Day { get { return new HistoryEntry { Date = Date }.Day; } }
        public ImageSource Icon { get { return Icons.Get(Kind == CrashKind.BlueScreen ? "error" : Kind == CrashKind.SuddenOff ? "battery" : Kind == CrashKind.Driver ? "drivers" : "processor"); } }
    }
}
