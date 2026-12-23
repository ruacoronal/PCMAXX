using System;

namespace PCMAXX
{
    // Bilgisayarı okuyan ve değiştiren işlemler. Uzun sürebilirler; arayüz onları arka planda çağırır.
    public partial class SystemTools
    {
        private const int NeedsReboot = 3010;          // pnputil: iş tamam ama yeniden başlatma gerekiyor
        private const int DeviceCommandsBuild = 19041; // pnputil'in cihaz komutları Windows 10 2004 ile geldi
        private readonly Platform platform;

        public SystemTools() : this(new Platform()) { }
        public SystemTools(Platform platform) { this.platform = platform; }

        public bool OnBattery { get { return platform.Machine.OnBattery; } }

        public bool CommandRunning { get { return platform.Commands.StillRunning; } }

        public bool FirmwarePending { get { return platform.Machine.FirmwarePending; } }
        public void SetFirmwarePending() { platform.Machine.SetFirmwarePending(); }

        // Yönetici izni başka bir hesapla verilmişse kişisel klasörler ve ayarlar o hesabınkilerdir.
        // Hesap anlaşılamıyorsa da öyle sayılır: yanlış kişinin dosyaları silinmesin.
        public bool OtherAccount { get { return platform.Machine.Account != AccountMatch.Same; } }
        public bool AccountUnknown { get { return platform.Machine.Account == AccountMatch.Unknown; } }

        // 0: çalışıyor, null: bağlı değil, başka: Aygıt Yöneticisi'ndeki sorun kodu
        public uint? DeviceProblem(string deviceId) { return platform.Machine.DeviceProblem(deviceId); }

        // Cihazın toparlanması birkaç saniye sürebilir; düzelmezse son görülen sorunu döndürür.
        public uint? WaitForDevice(string deviceId)
        {
            uint? problem = null;
            for (int i = 0; i < 6; i++)
            {
                problem = DeviceProblem(deviceId);
                if (problem == 0) return 0;
                platform.Clock.Sleep(700);
            }
            return problem;
        }

        public void KeepAwake(IntPtr window, string reason) { platform.Machine.KeepAwake(window, reason); }
        public void AllowSleep(IntPtr window) { platform.Machine.AllowSleep(window); }

        private static TimeSpan Minutes(int minutes) { return TimeSpan.FromMinutes(minutes); }

        private void RequireDeviceCommands()
        {
            if (platform.Machine.Build < DeviceCommandsBuild)
                throw new UserException(Lang.T("Bu işlem için Windows 10 sürüm 2004 ya da daha yenisi gerekiyor."));
        }

        // pnputil'in bir cihaz komutu
        private int RunDevice(string arguments)
        {
            RequireDeviceCommands();
            string output;
            return platform.Commands.Change("pnputil.exe", arguments, Minutes(5), out output);
        }
    }
}
