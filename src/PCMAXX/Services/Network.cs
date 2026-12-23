using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace PCMAXX
{
    // Süreler milisaniyedir; null yanıt gelmediğini gösterir. Yalnızca kullanıcı bir testi başlatınca çağrılır.
    public interface INetwork
    {
        List<string> Gateways();
        List<string> DnsServers();
        double? Ping(string address);
        double? Connect(string address, int port);
        double? AskDns(string server, string name);
        bool? OpensWeb(string url, string expected);    // null: yanıt yok, false: başka bir sayfa geldi
        List<Connection> Connections();                 // Bilgisayarın içindekiler hariç
        // Saniyede bayt; hiç veri geçmediyse null. most: en çok bu kadar bayt taşınır. onRate: o ana kadarki hız
        double? Speed(bool upload, long most, TimeSpan limit, Action<double> onRate, CancellationToken cancel);
        string Proxy { get; }                           // Windows'ta açık vekil sunucu; yoksa null
    }

    public sealed class WindowsNetwork : INetwork
    {
        private const int Limit = 2000;

        public List<string> Gateways()
        {
            return Active().SelectMany(p => p.GatewayAddresses).Select(g => g.Address).Where(a => !a.Equals(IPAddress.Any) && !a.Equals(IPAddress.IPv6Any)).OrderBy(a => a.AddressFamily).Select(a => a.ToString()).Distinct().ToList();
        }

        public List<string> DnsServers()
        {
            // fec0:... adresleri Windows'un, sunucu verilmemiş kartlara yazdığı eski yer tutuculardır.
            return Active().SelectMany(p => p.DnsAddresses).Where(a => !a.IsIPv6SiteLocal).OrderBy(a => a.AddressFamily).Select(a => a.ToString()).Distinct().ToList();
        }

        private static IEnumerable<IPInterfaceProperties> Active()
        {
            return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Select(n => n.GetIPProperties()).Where(p => p.GatewayAddresses.Count > 0);
        }

        public double? Ping(string address)
        {
            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply reply = ping.Send(address, Limit);
                    return reply.Status == IPStatus.Success ? reply.RoundtripTime : (double?)null;
                }
            }
            catch (PingException) { return null; }
        }

        public double? Connect(string address, int port)
        {
            IPAddress target = IPAddress.Parse(address);
            try
            {
                using (Socket socket = new Socket(target.AddressFamily, SocketType.Stream, ProtocolType.Tcp))
                {
                    Stopwatch time = Stopwatch.StartNew();
                    IAsyncResult result = socket.BeginConnect(target, port, null, null);
                    if (!result.AsyncWaitHandle.WaitOne(Limit)) return null;
                    socket.EndConnect(result);
                    return time.Elapsed.TotalMilliseconds;
                }
            }
            catch (SocketException) { return null; }
        }

        public double? AskDns(string server, string name)
        {
            IPAddress target = IPAddress.Parse(server);
            byte[] question = DnsQuestion((ushort)Guid.NewGuid().GetHashCode(), name), answer = new byte[1500];
            try
            {
                using (Socket socket = new Socket(target.AddressFamily, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = Limit })
                {
                    socket.Connect(target, 53);    // Başka adresten gelen yanıtlar alınmaz
                    Stopwatch time = Stopwatch.StartNew();
                    socket.Send(question);
                    while (time.ElapsedMilliseconds < Limit)
                        if (IsAnswer(question, answer, socket.Receive(answer))) return time.Elapsed.TotalMilliseconds;
                    return null;
                }
            }
            catch (SocketException) { return null; }
        }

        // RFC 1035: tek soruluk, "A" kaydı isteyen paket
        internal static byte[] DnsQuestion(ushort id, string name)
        {
            List<byte> packet = new List<byte> { (byte)(id >> 8), (byte)id, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
            foreach (string label in name.Split('.'))
            {
                packet.Add((byte)label.Length);
                packet.AddRange(Encoding.ASCII.GetBytes(label));
            }
            packet.AddRange(new byte[] { 0, 0, 1, 0, 1 });
            return packet.ToArray();
        }

        // Aynı sorunun hatasız ve en az bir kayıt içeren yanıtı mı
        internal static bool IsAnswer(byte[] question, byte[] answer, int length)
        {
            return length >= question.Length && answer[0] == question[0] && answer[1] == question[1] && (answer[2] & 0x80) != 0 && (answer[3] & 0x0F) == 0 && (answer[6] << 8 | answer[7]) > 0;
        }

        public bool? OpensWeb(string url, string expected)
        {
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.Timeout = request.ReadWriteTimeout = 3 * Limit;
                request.AllowAutoRedirect = false;    // Otel ve kafe ağları giriş sayfasına yönlendirir
                using (WebResponse response = request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                {
                    char[] text = new char[256];
                    return new string(text, 0, reader.ReadBlock(text, 0, text.Length)).Trim() == expected;
                }
            }
            catch (WebException e) { return e.Response == null ? (bool?)null : false; }
            catch (IOException) { return null; }
        }

        public string Proxy
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                {
                    if (key == null) return null;
                    string server = key.GetValue("ProxyServer") as string, script = key.GetValue("AutoConfigURL") as string;
                    return Equals(key.GetValue("ProxyEnable"), 1) && !string.IsNullOrEmpty(server) ? server : string.IsNullOrEmpty(script) ? null : script;
                }
            }
        }

        // ------------------------------------------------------ Hız ölçümü

        private const string SpeedHost = "https://speed.cloudflare.com/";
        private const int Lines = 4, DownloadPart = 25 * 1000 * 1000, UploadPart = 10 * 1000 * 1000;

        // Tek bağlantı hızlı hatları dolduramaz; dört bağlantı birlikte ölçülür.
        public double? Speed(bool upload, long most, TimeSpan limit, Action<double> onRate, CancellationToken cancel)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            long total = 0;
            List<HttpWebRequest> open = new List<HttpWebRequest>();
            List<KeyValuePair<double, long>> samples = new List<KeyValuePair<double, long>>();
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                Action line = delegate
                {
                    byte[] buffer = new byte[64 * 1024];
                    if (upload) new Random().NextBytes(buffer);
                    for (int failures = 0; failures < 2 && !stop.IsCancellationRequested;)
                    {
                        try { Move(upload, buffer, open, count => Interlocked.Add(ref total, count), stop.Token); }
                        catch (WebException) { failures++; }
                        catch (IOException) { failures++; }
                        catch (InvalidOperationException) { failures++; }    // Tam bu sırada durduruldu
                    }
                };
                Task[] lines = Enumerable.Range(0, Lines).Select(i => Task.Factory.StartNew(line, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
                Stopwatch time = Stopwatch.StartNew();
                try
                {
                    while (time.Elapsed < limit && Interlocked.Read(ref total) < most && !lines.All(l => l.IsCompleted))
                    {
                        cancel.WaitHandle.WaitOne(100);
                        cancel.ThrowIfCancellationRequested();
                        samples.Add(new KeyValuePair<double, long>(time.Elapsed.TotalSeconds, Interlocked.Read(ref total)));
                        onRate(Rate(samples));
                    }
                }
                finally
                {
                    stop.Cancel();
                    lock (open) foreach (HttpWebRequest request in open) request.Abort();    // Süren okuma hemen biter
                    Task.WaitAll(lines, 3000);
                }
            }
            return total == 0 ? (double?)null : Rate(samples);
        }

        private static void Move(bool upload, byte[] buffer, List<HttpWebRequest> open, Action<int> moved, CancellationToken stop)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(SpeedHost + (upload ? "__up" : "__down?bytes=" + DownloadPart));
            request.UserAgent = "PCMAXX";
            request.Timeout = request.ReadWriteTimeout = 10000;
            request.ServicePoint.ConnectionLimit = 2 * Lines;
            lock (open)
            {
                if (stop.IsCancellationRequested) return;
                open.Add(request);
            }
            try
            {
                if (upload)
                {
                    request.Method = "POST";
                    request.ContentType = "application/octet-stream";
                    request.ContentLength = UploadPart;
                    request.AllowWriteStreamBuffering = false;
                    using (Stream body = request.GetRequestStream())
                        for (int left = UploadPart; left > 0; left -= buffer.Length)
                        {
                            int part = Math.Min(left, buffer.Length);
                            body.Write(buffer, 0, part);
                            moved(part);
                        }
                }
                using (WebResponse response = request.GetResponse())
                using (Stream body = response.GetResponseStream())
                    for (int read = body.Read(buffer, 0, buffer.Length); read > 0; read = body.Read(buffer, 0, buffer.Length))
                        if (!upload) moved(read);
            }
            finally { lock (open) open.Remove(request); }
        }

        // İlk saniye bağlantının açılışıdır ve sayılmaz; ölçüm ondan kısaysa ortalaması alınır.
        internal static double Rate(List<KeyValuePair<double, long>> samples)
        {
            const double warmUp = 1;
            if (samples.Count == 0) return 0;
            KeyValuePair<double, long> last = samples[samples.Count - 1], first = samples.LastOrDefault(s => s.Key <= warmUp);
            if (last.Key - first.Key < 0.5) first = new KeyValuePair<double, long>(0, 0);
            return last.Key <= first.Key ? 0 : (last.Value - first.Value) / (last.Key - first.Key);
        }

        public List<Connection> Connections()
        {
            List<Connection> all = new List<Connection>();
            Read(all, 2, 24, 4, 12, 16, 20, 0);      // IPv4: satır uzunluğu, adresin uzunluğu, uzak adres, uzak kapı, süreç, durum
            Read(all, 23, 56, 16, 24, 44, 52, 48);
            return all.Where(c => !IPAddress.IsLoopback(IPAddress.Parse(c.Address))).ToList();
        }

        private static void Read(List<Connection> all, int family, int row, int length, int address, int port, int process, int state)
        {
            const int withProcess = 5, established = 5, tooSmall = 122;
            int size = 0;
            NativeMethods.GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, withProcess, 0);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                size += 4096;    // Arada yeni bağlantı açılabilir
                IntPtr table = Marshal.AllocHGlobal(size);
                try
                {
                    int error = NativeMethods.GetExtendedTcpTable(table, ref size, false, family, withProcess, 0);
                    if (error == tooSmall) continue;
                    if (error != 0) return;
                    int count = Marshal.ReadInt32(table);
                    for (int i = 0; i < count; i++)
                    {
                        IntPtr entry = table + 4 + i * row;
                        if (Marshal.ReadInt32(entry, state) != established) continue;
                        byte[] bytes = new byte[length];
                        Marshal.Copy(entry + address, bytes, 0, length);
                        IPAddress remote = new IPAddress(bytes);
                        if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
                        all.Add(new Connection { Address = remote.ToString(), Port = Marshal.ReadByte(entry, port) << 8 | Marshal.ReadByte(entry, port + 1), Process = Marshal.ReadInt32(entry, process) });
                    }
                    return;
                }
                finally { Marshal.FreeHGlobal(table); }
            }
        }
    }
}
