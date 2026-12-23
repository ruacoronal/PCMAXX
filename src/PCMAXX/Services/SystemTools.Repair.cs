using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCMAXX
{
    // Sorunlu cihazlar ve hızlı onarımlar
    public partial class SystemTools
    {
        // Sürücüsüz ve donanımı olmayan bir kayıt: kök numaralandırıcı altındadır, genelde kaldırılmış bir programdan kalır.
        public static bool IsLeftover(ProblemItem item)
        {
            return item.Code == 28 && item.DeviceId.StartsWith(@"ROOT\", StringComparison.OrdinalIgnoreCase);
        }

        // Silinip yeniden algılatılması güvenli mi. Sürücüsü olmayan ve sanal cihazlarda işe yaramaz.
        public static bool CanReinstall(ProblemItem item)
        {
            return !Essential.Contains(item.DeviceClass) && item.Code != 28 && !item.DeviceId.StartsWith(@"ROOT\", StringComparison.OrdinalIgnoreCase);
        }

        // Onarmayı dener; düzelmezse nedenini anlatan bir UserException verir.
        public virtual Outcome Repair(ProblemItem item)
        {
            RequireDeviceCommands();
            string id = "\"" + item.DeviceId + "\"";
            if (IsLeftover(item))
            {
                int removed = RunDevice("/remove-device " + id);
                if (removed != 0 && removed != NeedsReboot) throw new UserException(Lang.T("Windows kaydı kaldırmadı (kod {0}).", removed));
                return new Outcome(Lang.T("Donanımı olmayan kayıt kaldırıldı."), removed == NeedsReboot);
            }
            if (item.Code == 14) throw new UserException(Lang.T("Bu cihaz için bilgisayarı yeniden başlatmanız yeterli."));

            Outcome afterRestart = new Outcome(Lang.T("Onarım ancak yeniden başlatınca tamamlanır."), true);
            int code = RunDevice((item.Code == 22 ? "/enable-device " : "/restart-device ") + id);
            if (code == NeedsReboot) return afterRestart;
            if (WaitForDevice(item.DeviceId) == 0) return new Outcome(Lang.T("Cihaz artık çalışıyor."));

            int scan = RunDevice("/scan-devices");
            if (scan == 0 && WaitForDevice(item.DeviceId) == 0) return new Outcome(Lang.T("Cihaz artık çalışıyor."));

            if (scan == 0 && CanReinstall(item))    // Yeniden taranamayan bir cihaz silinmez, geri gelmezdi
            {
                code = RunDevice("/remove-device " + id);
                if (code == NeedsReboot) return afterRestart;
                if (code == 0)
                {
                    if (RunDevice("/scan-devices") != 0) return new Outcome(Lang.T("Cihaz kaldırıldı. Windows onu yeniden başlatınca kuracak."), true);
                    if (WaitForDevice(item.DeviceId) == 0) return new Outcome(Lang.T("Cihaz yeniden kuruldu ve artık çalışıyor."));
                }
            }
            string advice = item.Code == 28 ? Lang.T("Windows bu cihaz için sürücü bulamadı. Üreticinin sitesindeki sürücüyü kurun.")
                : Lang.T("Yeniden başlatma ve yeniden algılama yetmedi. Bilgisayarı kapatıp açın; sürerse üreticinin sürücüsünü kurun.");
            throw new UserException(advice + (code == 0 ? "" : " " + Lang.T("Windows'un yanıtı: kod {0}.", code)));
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

        public virtual Outcome RunFix(string id)
        {
            string output;
            switch (id)
            {
                case "sound":
                    RestartServices("AudioEndpointBuilder", "Audiosrv");
                    return new Outcome(Lang.T("Ses hizmetleri yeniden başlatıldı."));
                case "bluetooth":
                    RestartServices("bthserv");
                    return new Outcome(Lang.T("Bluetooth hizmeti yeniden başlatıldı."));
                case "network":
                    RequireDeviceCommands();
                    if (platform.Commands.Change("ipconfig.exe", "/flushdns", Minutes(1), out output) != 0) throw new UserException(Lang.T("DNS önbelleği boşaltılamadı."));
                    List<string> adapters = PhysicalAdapters();
                    int[] codes = adapters.Select(a => RunDevice("/restart-device \"" + a + "\"")).ToArray();
                    int restarted = codes.Count(c => c == 0 || c == NeedsReboot);
                    if (adapters.Count > 0 && restarted == 0) throw new UserException(Lang.T("DNS önbelleği boşaltıldı ama ağ kartları yeniden başlatılamadı (kod {0}).", codes[0]));
                    return new Outcome(Lang.T("DNS önbelleği boşaltıldı, {0} ağ kartı yeniden başlatıldı.", restarted), codes.Contains(NeedsReboot));
                case "printer":
                    int jobs = 0;
                    WithStopped(new[] { "Spooler" }, delegate { jobs = FileTools.DeleteFiles(Path.Combine(platform.Folders.Windows, @"System32\spool\PRINTERS"), DateTime.MaxValue).Item1; });
                    return new Outcome(jobs == 0 ? Lang.T("Kuyruk zaten boştu, yazdırma hizmeti yeniden başlatıldı.") : Lang.T("Yazdırma kuyruğu temizlendi."));
                case "update":
                    long freed = CleanUpdateCache(() => FileTools.DeleteFiles(UpdateCache, DateTime.MaxValue).Item2);
                    return new Outcome(Lang.T("Windows Update hizmetleri yeniden başlatıldı.") + (freed > 0 ? " " + Lang.T("{0} yarım indirme silindi.", Format.Bytes(freed)) : ""));
                case "scan":
                    if (RunDevice("/scan-devices") != 0) throw new UserException(Lang.T("Donanım taraması başlatılamadı."));
                    return new Outcome(Lang.T("Donanım yeniden tarandı."));
                default: throw new ArgumentException(id);
            }
        }

        private string UpdateCache { get { return Path.Combine(platform.Folders.Windows, @"SoftwareDistribution\Download"); } }

        // İndirme klasörü, hizmetler dururken ve bekleyen bir kurulum yokken silinir;
        // yoksa yeniden başlatınca kurulacak güncelleme dosyasız kalırdı.
        private long CleanUpdateCache(Func<long> delete)
        {
            if (platform.Machine.RestartPending) throw new UserException(Lang.T("Yarım kalan bir Windows güncellemesi var, önce bilgisayarı yeniden başlatın."));
            long freed = 0;
            WithStopped(new[] { "wuauserv", "bits" }, delegate { freed = delete(); });
            return freed;
        }

        internal virtual List<string> PhysicalAdapters()
        {
            return Wmi.Query("SELECT PNPDeviceID FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE AND NetEnabled = TRUE")
                .Select(a => a["PNPDeviceID"] as string ?? "")
                .Where(a => a.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase) || a.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private void RestartServices(params string[] names)
        {
            WithStopped(names, delegate { });
        }

        // Hizmetleri durdurur, işi yapar ve iş hata verse de hizmetleri yeniden başlatır.
        private void WithStopped(string[] names, Action work)
        {
            IServices services = platform.Services;
            TimeSpan wait = TimeSpan.FromSeconds(40);
            List<string> stopped = new List<string>();
            try
            {
                foreach (string name in names)
                {
                    if (!services.IsStopped(name))
                    {
                        stopped.AddRange(services.RunningDependents(name));
                        stopped.Add(name);    // Durması uzun sürüp hata verse de yeniden başlatılır
                        services.Stop(name, wait);
                    }
                    else stopped.Add(name);
                }
                work();
            }
            catch (System.ServiceProcess.TimeoutException) { throw new UserException(Lang.T("Hizmet zamanında durmadı. Bilgisayarı yeniden başlatmayı deneyin.")); }
            catch (InvalidOperationException) { throw new UserException(Lang.T("Windows hizmeti durdurulamadı ya da bu bilgisayarda yok.")); }
            finally
            {
                foreach (string name in Enumerable.Reverse(stopped).Distinct())    // Bağımlılar en son başlar
                    try { services.Start(name, wait); }
                    catch (InvalidOperationException) { }    // Bu sırada kendiliğinden başlamış ya da kapalı bir hizmet
                    catch (System.ServiceProcess.TimeoutException) { }
            }
            foreach (string name in names)
                if (!services.IsRunning(name)) throw new UserException(Lang.T("Windows hizmeti ({0}) yeniden başlamadı. Devre dışı bırakılmış olabilir.", name));
        }
    }
}
