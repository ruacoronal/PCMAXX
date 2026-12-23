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
