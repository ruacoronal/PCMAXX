using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PCMAXX
{
    // İnternet hız testi ve bağlantı sorununu çözme
    public partial class SystemTools
    {
        public const long MostDownload = 300L * 1000 * 1000, MostUpload = 100L * 1000 * 1000;
        private static readonly TimeSpan measureLimit = TimeSpan.FromSeconds(9);

        // onChange her yeni değerde çağrılır; ilerleme 0 ile 1 arasındadır.
        public virtual InternetSpeed MeasureInternet(Action<InternetSpeed, double> onChange, CancellationToken cancel)
        {
            InternetSpeed speed = new InternetSpeed();
            speed.Ping = Best(5, () => platform.Network.Connect(outside[0], 443), cancel) ?? Best(3, () => platform.Network.Connect(outside[1], 443), cancel);
            onChange(speed, 0.08);
            if (speed.Ping == null) throw new UserException(Lang.T("İnternete ulaşılamadı. Önce bağlantı testini yapın."));
            DateTime started = platform.Clock.Now;
            Func<double> part = () => Math.Min(1, (platform.Clock.Now - started).TotalSeconds / measureLimit.TotalSeconds);
            speed.Download = platform.Network.Speed(false, MostDownload, measureLimit, rate => { speed.Download = rate; onChange(speed, 0.08 + 0.46 * part()); }, cancel);
            cancel.ThrowIfCancellationRequested();
            started = platform.Clock.Now;
            speed.Upload = platform.Network.Speed(true, MostUpload, measureLimit, rate => { speed.Upload = rate; onChange(speed, 0.54 + 0.46 * part()); }, cancel);
            onChange(speed, 1);
            return speed;
        }

        // ------------------------------------------------- Bağlantıyı çözme

        // En hafif adımdan başlar, her adımdan sonra bağlantıya yeniden bakar ve düzelince durur.
        public virtual Outcome FixConnection(Action<string> onStep)
        {
            RequireDeviceCommands();
            string output;
            onStep(Lang.T("Bağlantıya bakılıyor."));
            if (WebWorks()) return new Outcome(Lang.T("Bağlantı zaten çalışıyor, bir şey değiştirilmedi."));

            onStep(Lang.T("DNS önbelleği boşaltılıyor."));
            platform.Commands.Change("ipconfig.exe", "/flushdns", Minutes(1), out output);
            if (WaitForWeb(4)) return new Outcome(Lang.T("DNS önbelleği boşaltılınca düzeldi."));

            onStep(Lang.T("Yönlendiriciden yeni adres isteniyor."));
            platform.Commands.Change("ipconfig.exe", "/renew", Minutes(3), out output);    // Kablosu takılı olmayan kart yüzünden hata kodu verebilir
            if (WaitForWeb(8)) return new Outcome(Lang.T("IP adresi yenilenince düzeldi."));

            onStep(Lang.T("Ağ kartları yeniden başlatılıyor."));
            int[] codes = PhysicalAdapters().Select(a => RunDevice("/restart-device \"" + a + "\"")).ToArray();
            if (codes.Contains(NeedsReboot)) return new Outcome(Lang.T("Ağ kartı ancak bilgisayar yeniden başlayınca yenilenecek."), true);
            if (WaitForWeb(40)) return new Outcome(Lang.T("Ağ kartı yeniden başlatılınca düzeldi."));

            NetworkResult result = TestConnection(delegate { }, CancellationToken.None);
            if (platform.Network.Proxy != null) throw new UserException(Lang.T("Windows'ta vekil sunucu açık: {0}. Siz ayarlamadıysanız Windows Ayarları, Ağ ve internet, Proxy bölümünden kapatın.", platform.Network.Proxy));
            throw new UserException(result.Summary + " " + Lang.T("Son çare olarak \"Ağı sıfırla\"yı deneyebilirsiniz."));
        }

        private bool WebWorks() { return platform.Network.OpensWeb(WebCheck, WebAnswer) == true; }

        private bool WaitForWeb(int seconds)
        {
            DateTime end = platform.Clock.Now.AddSeconds(seconds);
            while (true)
            {
                if (WebWorks()) return true;
                if (platform.Clock.Now >= end) return false;
                platform.Clock.Sleep(2000);
            }
        }

        // Windows'un ağ bileşenlerini ilk haline döndürür. Elle girilmiş IP adresleri silinebilir.
        public virtual Outcome ResetNetwork()
        {
            string output;
            int sockets = platform.Commands.Change("netsh.exe", "winsock reset", Minutes(2), out output);
            if (sockets != 0) throw new UserException(Lang.T("Windows ağ ayarlarını sıfırlamadı (kod {0}).", sockets));
            platform.Commands.Change("netsh.exe", "int ip reset", Minutes(2), out output);    // Korunan tek bir kayıt yüzünden 1 dönebilir, kalanı yine sıfırlanır
            return new Outcome(Lang.T("Ağ ayarları sıfırlandı."), true);
        }
    }
}
