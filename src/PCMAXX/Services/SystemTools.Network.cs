using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace PCMAXX
{
    // Ağ araçları. İstekler yalnızca kullanıcı testi başlatınca gönderilir.
    public partial class SystemTools
    {
        public const string WebCheck = "http://www.msftconnecttest.com/connecttest.txt";    // Windows'un kendi bağlantı denetimi de bunu kullanır
        private const string WebAnswer = "Microsoft Connect Test", DnsName = "www.microsoft.com";
        private static readonly string[] outside = { "1.1.1.1", "8.8.8.8" };    // Adı çözmeden ulaşılabilen iki sunucu

        // Her adım ayrı bakılır; böylece sorunun nerede olduğu anlaşılır.
        public virtual NetworkResult TestConnection(Action<NetworkStep> onStep, CancellationToken cancel)
        {
            NetworkResult result = new NetworkResult();
            Action<string, StepState, string> add = (name, state, text) =>
            {
                NetworkStep step = new NetworkStep { Name = name, State = state, Text = text };
                result.Steps.Add(step);
                onStep(step);
                cancel.ThrowIfCancellationRequested();
            };

            List<string> gateways = platform.Network.Gateways();
            if (gateways.Count == 0)
            {
                add(Lang.T("Yönlendirici"), StepState.Bad, Lang.T("Bilgisayar hiçbir ağa bağlı değil."));
                result.Summary = Lang.T("Ağ bağlantısı yok. Kabloyu ya da Wi-Fi'ı denetleyin.");
                return result;
            }
            string near = gateways[0];
            double? router = Best(4, () => platform.Network.Ping(near), cancel);
            double? internet = null;
            foreach (string address in outside) internet = internet ?? platform.Network.Connect(address, 443);
            // Kimi yönlendiriciler ping'e yanıt vermez; internet çalışıyorsa yönlendirici de çalışıyordur.
            add(Lang.T("Yönlendirici"), router != null ? StepState.Good : internet != null ? StepState.Unsure : StepState.Bad,
                near + "  ·  " + (router != null ? Milliseconds(router.Value) : internet != null ? Lang.T("ping'e yanıt vermiyor ama bağlantı geçiyor") : Lang.T("yanıt vermiyor")));
            add(Lang.T("İnternet"), internet != null ? StepState.Good : StepState.Bad, internet != null ? Lang.T("Dışarıdaki sunucuya {0} içinde bağlanıldı.", Milliseconds(internet.Value)) : Lang.T("Dışarıdaki sunuculara ulaşılamadı."));

            string server = platform.Network.DnsServers().FirstOrDefault();
            double? dns = server == null ? null : Best(3, () => platform.Network.AskDns(server, DnsName), cancel);
            add("DNS", dns != null ? StepState.Good : StepState.Bad, server == null ? Lang.T("Tanımlı DNS sunucusu yok.") : server + "  ·  " + (dns != null ? Milliseconds(dns.Value) : Lang.T("yanıt vermiyor")));
            bool? web = platform.Network.OpensWeb(WebCheck, WebAnswer);
            add(Lang.T("Web siteleri"), web == true ? StepState.Good : web == false ? StepState.Unsure : StepState.Bad,
                web == true ? Lang.T("Sayfa açıldı.") : web == false ? Lang.T("Beklenen sayfa yerine başkası geldi. Ağ giriş yapmanızı istiyor olabilir.") : Lang.T("Sayfa açılmadı."));

            result.Good = internet != null && dns != null && web == true;
            result.Summary = web == true && dns != null ? Lang.T("Bağlantı çalışıyor.")
                : web == true ? Lang.T("Siteler açılıyor, ama DNS sunucusu doğrudan soruya yanıt vermedi.")
                : web == false ? Lang.T("Ağa bağlısınız, ama önce tarayıcıda giriş yapmanız gerekebilir.")
                : internet != null && dns == null ? Lang.T("İnternet var, DNS yanıt vermiyor. Olası neden DNS sunucusu; başka bir sunucu deneyin.")
                : internet != null ? Lang.T("İnternet var ama sayfa açılmadı. Olası neden vekil sunucu, VPN ya da güvenlik duvarı.")
                : router != null ? Lang.T("Yönlendirici çalışıyor, internet yok. Sorun büyük olasılıkla modemde ya da internet sağlayıcısında.")
                : Lang.T("Yönlendiriciye de internete de ulaşılamıyor. Modemi ve bağlantıyı denetleyin.");
            return result;
        }

        private static double? Best(int times, Func<double?> measure, CancellationToken cancel)
        {
            double? best = null;
            for (int i = 0; i < times; i++)
            {
                cancel.ThrowIfCancellationRequested();
                double? time = measure();
                if (time != null && (best == null || time < best)) best = time;
            }
            return best;
        }

        private static string Milliseconds(double time) { return time < 1 ? Lang.T("1 ms'den az") : Lang.T("{0} ms", Math.Round(time)); }

        // -------------------------------------------- DNS karşılaştırması

        private static readonly string[] dnsNames = { "www.microsoft.com", "www.wikipedia.org", "www.google.com", "www.cloudflare.com", "www.amazon.com" };

        // Şu anki sunucular ile bilinen dört açık sunucu. Ayar değiştirilmez.
        public virtual List<DnsServer> CompareDns(Action<double> progress, CancellationToken cancel)
        {
            List<DnsServer> servers = new List<DnsServer>
            {
                new DnsServer { Name = "Cloudflare", Address = "1.1.1.1" }, new DnsServer { Name = "Google", Address = "8.8.8.8" },
                new DnsServer { Name = "Quad9", Address = "9.9.9.9" }, new DnsServer { Name = "OpenDNS", Address = "208.67.222.222" }
            };
            foreach (string address in platform.Network.DnsServers().Take(2).Reverse())
            {
                DnsServer known = servers.FirstOrDefault(s => s.Address == address);
                if (known == null) servers.Insert(0, known = new DnsServer { Name = Lang.T("Sizin sunucunuz"), Address = address });
                known.Current = true;
            }
            const int rounds = 3;
            int done = 0;
            Dictionary<DnsServer, List<double>> times = servers.ToDictionary(s => s, s => new List<double>());
            foreach (DnsServer server in servers)    // İlk soru ağ yolunu ısıtır, süresi sayılmaz
            {
                cancel.ThrowIfCancellationRequested();
                if (platform.Network.AskDns(server.Address, dnsNames[0]) == null) server.Failed++;
            }
            for (int round = 0; round < rounds; round++)    // Sırayla sorulur; anlık bir yavaşlık tek sunucuya yazılmasın
                foreach (string name in dnsNames)
                    foreach (DnsServer server in servers)
                    {
                        cancel.ThrowIfCancellationRequested();
                        double? time = server.Failed >= 2 && times[server].Count == 0 ? null : platform.Network.AskDns(server.Address, name);    // Hiç yanıt vermeyen beklenmez
                        if (time == null) server.Failed++; else times[server].Add(time.Value);
                        progress((double)++done / (rounds * dnsNames.Length * servers.Count));
                    }
            foreach (DnsServer server in servers.Where(s => times[s].Count > 0)) server.Time = times[server].OrderBy(t => t).ElementAt(times[server].Count / 2);
            double slowest = servers.Max(s => s.Time ?? 0);
            foreach (DnsServer server in servers) server.Share = slowest > 0 && server.Time != null ? Math.Max(0.02, server.Time.Value / slowest) : 0;
            List<DnsServer> sorted = servers.OrderBy(s => s.Time ?? double.MaxValue).ToList();
            if (sorted[0].Time != null) sorted[0].Fastest = true;
            return sorted;
        }

        // ------------------------------------------------- Açık bağlantılar

        // Yalnızca Windows'un bağlantı tablosu okunur, adreslere bir şey sorulmaz.
        public virtual List<ProgramConnections> ReadConnections()
        {
            return platform.Network.Connections().GroupBy(c => c.Process).Select(g => Describe(g.Key, g)).GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => new ProgramConnections { Name = g.Key, Icon = g.First().Icon, Connections = g.SelectMany(p => p.Connections).ToList() })
                .OrderByDescending(p => p.Connections.Count).ThenBy(p => p.Name, StringComparer.Create(Lang.Culture, true)).ToList();
        }

        private static ProgramConnections Describe(int id, IEnumerable<Connection> connections)
        {
            ProgramConnections program = new ProgramConnections { Name = Lang.T("Kapanmış program"), Icon = Icons.Get("component"), Connections = connections.ToList() };
            if (id == 0) return program;    // Program kapanmış, bağlantısı birazdan silinecek
            try
            {
                using (Process process = Process.GetProcessById(id)) program.Name = process.ProcessName;
                string path = ProcessPath(id);
                if (path == null) return program;
                string title = FileVersionInfo.GetVersionInfo(path).FileDescription;
                if (!string.IsNullOrWhiteSpace(title) && title.Length <= 60) program.Name = title.Trim();
                program.Icon = FileIcon(path) ?? program.Icon;
            }
            catch (ArgumentException) { }            // Bu arada kapanmış
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return program;
        }

        private static string ProcessPath(int id)
        {
            const uint queryLimited = 0x1000;
            IntPtr process = NativeMethods.OpenProcess(queryLimited, false, (uint)id);
            if (process == IntPtr.Zero) return null;
            StringBuilder path = new StringBuilder(1024);
            uint size = (uint)path.Capacity;
            bool found = NativeMethods.QueryFullProcessImageName(process, 0, path, ref size);
            NativeMethods.CloseHandle(process);
            return found ? path.ToString() : null;
        }
    }
}
