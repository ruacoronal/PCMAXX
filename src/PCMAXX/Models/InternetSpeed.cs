using System;

namespace PCMAXX
{
    // İnternet hız testinin sonucu; ölçülemeyenler null
    public sealed class InternetSpeed
    {
        public double? Ping, Download, Upload;    // ms, saniyede bayt

        // İnternet sağlayıcılarının yazdığı birimle: saniyede megabit
        public static string Text(double? bytes)
        {
            if (bytes == null) return "-";
            double megabits = bytes.Value * 8 / 1000000;
            return megabits.ToString(megabits < 10 ? "0.0" : "N0", Lang.Culture);
        }

        public string Meaning
        {
            get
            {
                if (Download == null) return Lang.T("Ölçülemedi. Ağınız test sunucusunu engelliyor olabilir.");
                double megabits = Download.Value * 8 / 1000000;
                return megabits >= 100 ? Lang.T("Çok hızlı. Büyük oyunlar ve birkaç 4K yayın aynı anda rahat gider.")
                    : megabits >= 25 ? Lang.T("Hızlı. 4K film ve görüntülü görüşme için yeterli.")
                    : megabits >= 8 ? Lang.T("Orta. HD film için yeterli, 4K takılabilir.")
                    : megabits >= 2 ? Lang.T("Yavaş. Web siteleri açılır, video düşük kalitede oynar.")
                    : Lang.T("Çok yavaş. Modemi yeniden başlatın, sürerse internet sağlayıcınızı arayın.");
            }
        }
    }
}
