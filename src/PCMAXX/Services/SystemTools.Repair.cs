using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Threading;

namespace PCMAXX
{
    // Sorunlu cihazlar ve hızlı onarımlar
    public partial class SystemTools
    {
        // Silinip yeniden algılatılması güvenli olmayan türler
        private static readonly HashSet<string> NeverRemove = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Computer", "Processor", "Firmware", "DiskDrive", "SCSIAdapter", "HDC", "Volume", "Display"
        };

        // Sürücüsüz ve donanımı olmayan bir kayıt: kök numaralandırıcı altındadır, genelde kaldırılmış bir programdan kalır.
        public static bool IsLeftover(ProblemItem item)
        {
            return item.Code == 28 && item.DeviceId.StartsWith(@"ROOT\", StringComparison.OrdinalIgnoreCase);
        }

        // Onarmayı dener; sonucu anlatan metni döndürür, düzelmezse UserException verir.
        public virtual string Repair(ProblemItem item)
        {
            string output;
            string id = "\"" + item.DeviceId + "\"";
            if (IsLeftover(item))
            {
                int code = Shell.Run("pnputil.exe", "/remove-device " + id, out output);
                if (code != 0 && code != 3010) throw new UserException(Lang.T("Windows kaydı kaldırmadı (kod {0}).", code));
                return Lang.T("Donanımı olmayan kayıt kaldırıldı.");
            }
            if (item.Code == 14) throw new UserException(Lang.T("Bu cihaz için bilgisayarı yeniden başlatmanız yeterli."));

            Shell.Run("pnputil.exe", (item.Code == 22 ? "/enable-device " : "/restart-device ") + id, out output);
            if (Healthy(item.DeviceId)) return Lang.T("Cihaz artık çalışıyor.");

            Shell.Run("pnputil.exe", "/scan-devices", out output);
            if (Healthy(item.DeviceId)) return Lang.T("Cihaz artık çalışıyor.");

            if (!NeverRemove.Contains(item.DeviceClass) && item.Code != 28 && !item.DeviceId.StartsWith(@"ROOT\", StringComparison.OrdinalIgnoreCase))
            {
                Shell.Run("pnputil.exe", "/remove-device " + id, out output);
                Shell.Run("pnputil.exe", "/scan-devices", out output);
                if (Healthy(item.DeviceId)) return Lang.T("Cihaz yeniden kuruldu ve artık çalışıyor.");
            }
            throw new UserException(item.Code == 28
                ? Lang.T("Windows bu cihaz için sürücü bulamadı. Üreticinin sitesindeki sürücüyü kurun.")
                : Lang.T("Yeniden başlatma ve yeniden algılama yetmedi. Bilgisayarı kapatıp açın; sürerse üreticinin sürücüsünü kurun."));
        }

        private static bool Healthy(string deviceId)
        {
            const uint hasProblem = 0x400;
            for (int i = 0; i < 6; i++)    // Cihazın toparlanması birkaç saniye sürebilir
            {
                uint instance, status, problem;
                if (NativeMethods.CM_Locate_DevNode(out instance, deviceId, 0) == 0
                    && NativeMethods.CM_Get_DevNode_Status(out status, out problem, instance, 0) == 0 && (status & hasProblem) == 0) return true;
                System.Threading.Thread.Sleep(700);
            }
            return false;
        }

        public static QuickFix[] Fixes()
        {
            return new[]
            {
                new QuickFix { Id = "sound", IconName = "sound", Name = Lang.T("Ses gelmiyor"), Text = Lang.T("Windows ses hizmetlerini yeniden başlatır."),
                    Warning = Lang.T("Çalan sesler birkaç saniye kesilir.") },
                new QuickFix { Id = "network", IconName = "network", Name = Lang.T("İnternet sorunlu"), Text = Lang.T("DNS önbelleğini boşaltır, ağ kartlarını yeniden başlatır."),
                    Warning = Lang.T("Bağlantınız birkaç saniye kesilir, süren indirmeler durabilir.") },
                new QuickFix { Id = "bluetooth", IconName = "bluetooth", Name = Lang.T("Bluetooth bağlanmıyor"), Text = Lang.T("Bluetooth hizmetini yeniden başlatır."),
                    Warning = Lang.T("Bağlı kulaklık, fare ve klavyeler kısa süre kopar.") },
                new QuickFix { Id = "printer", IconName = "printer", Name = Lang.T("Yazıcı takıldı"), Text = Lang.T("Yazdırma kuyruğunu temizler ve yeniden başlatır."),
                    Warning = Lang.T("Bekleyen bütün yazdırma işleri silinir.") },
                new QuickFix { Id = "update", IconName = "component", Name = Lang.T("Güncelleme inmiyor"), Text = Lang.T("Windows Update hizmetlerini yeniden başlatır, yarım indirmeleri siler."),
                    Warning = Lang.T("Yarım kalan güncellemeler baştan indirilir.") },
                new QuickFix { Id = "scan", IconName = "usb", Name = Lang.T("Cihaz görünmüyor"), Text = Lang.T("Windows'a bütün donanımı yeniden aratır."),
                    Warning = Lang.T("Bu işlem hiçbir cihazı kaldırmaz.") }
            };
        }

        public virtual string RunFix(string id)
        {
            string output;
            switch (id)
            {
                case "sound":
                    RestartServices("AudioEndpointBuilder", "Audiosrv");
                    return Lang.T("Ses hizmetleri yeniden başlatıldı.");
                case "bluetooth":
                    RestartServices("bthserv");
                    return Lang.T("Bluetooth hizmeti yeniden başlatıldı.");
                case "network":
                    Shell.Run("ipconfig.exe", "/flushdns", out output);
                    int restarted = 0;
                    foreach (string adapter in PhysicalAdapters())
                        if (Shell.Run("pnputil.exe", "/restart-device \"" + adapter + "\"", out output) == 0) restarted++;
                    return Lang.T("DNS önbelleği boşaltıldı, {0} ağ kartı yeniden başlatıldı.", restarted);
                case "printer":
                    int jobs = 0;
                    WithStopped(new[] { "Spooler" }, delegate { jobs = FileTools.DeleteFiles(Path.Combine(Environment.SystemDirectory, @"spool\PRINTERS"), DateTime.MaxValue).Item1; });
                    return jobs == 0 ? Lang.T("Kuyruk zaten boştu, yazdırma hizmeti yeniden başlatıldı.") : Lang.T("Yazdırma kuyruğu temizlendi.");
                case "update":
                    long freed = 0;
                    string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"SoftwareDistribution\Download");
                    WithStopped(new[] { "wuauserv", "bits" }, delegate { freed = FileTools.DeleteFiles(cache, DateTime.MaxValue).Item2; });
                    return Lang.T("Windows Update hizmetleri yeniden başlatıldı.") + (freed > 0 ? " " + Lang.T("{0} yarım indirme silindi.", Format.Bytes(freed)) : "");
                case "scan":
                    if (Shell.Run("pnputil.exe", "/scan-devices", out output) != 0) throw new UserException(Lang.T("Donanım taraması başlatılamadı."));
                    return Lang.T("Donanım yeniden tarandı.");
                default: throw new ArgumentException(id);
            }
        }

        private static IEnumerable<string> PhysicalAdapters()
        {
            return Wmi.Query("SELECT PNPDeviceID FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE AND NetEnabled = TRUE")
                .Select(a => a["PNPDeviceID"] as string ?? "")
                .Where(a => a.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase) || a.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private static void RestartServices(params string[] names)
        {
            WithStopped(names, delegate { });
        }

        // Hizmetleri durdurur, işi yapar ve iş hata verse de hizmetleri yeniden başlatır.
        private static void WithStopped(string[] names, Action work)
        {
            TimeSpan wait = TimeSpan.FromSeconds(40);
            List<string> stopped = new List<string>();
            try
            {
                foreach (string name in names)
                    using (ServiceController service = new ServiceController(name))
                    {
                        if (service.Status == ServiceControllerStatus.Stopped) { stopped.Add(name); continue; }
                        foreach (ServiceController dependent in service.DependentServices)
                            using (dependent)
                                if (dependent.Status == ServiceControllerStatus.Running) stopped.Add(dependent.ServiceName);
                        service.Stop();    // Bağımlı hizmetleri de durdurur
                        stopped.Add(name);
                        service.WaitForStatus(ServiceControllerStatus.Stopped, wait);
                    }
                work();
            }
            catch (System.ServiceProcess.TimeoutException) { throw new UserException(Lang.T("Hizmet zamanında durmadı. Bilgisayarı yeniden başlatmayı deneyin.")); }
            catch (InvalidOperationException) { throw new UserException(Lang.T("Windows hizmeti durdurulamadı ya da bu bilgisayarda yok.")); }
            finally
            {
                foreach (string name in Enumerable.Reverse(stopped).Distinct())
                    try
                    {
                        using (ServiceController service = new ServiceController(name))
                        {
                            service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(5));
                            service.Start();
                            service.WaitForStatus(ServiceControllerStatus.Running, wait);
                        }
                    }
                    catch (InvalidOperationException) { }    // Bu sırada kendiliğinden başlamış ya da kapalı bir hizmet
                    catch (System.ServiceProcess.TimeoutException) { }
            }
            foreach (string name in names)
                using (ServiceController service = new ServiceController(name))
                    if (service.Status != ServiceControllerStatus.Running)
                        throw new UserException(Lang.T("Windows hizmeti ({0}) yeniden başlamadı. Devre dışı bırakılmış olabilir.", name));
        }
    }
}
