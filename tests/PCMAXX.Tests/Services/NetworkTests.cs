using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PCMAXX.Tests
{
    // Ağ testleri; hiçbiri ağa çıkmaz
    public static class NetworkTests
    {
        private static NetworkResult Test(FakeNetwork network)
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Platform.Network = network;
                return new SystemTools(fake.Platform).TestConnection(delegate { }, CancellationToken.None);
            }
        }

        private static void Expect(FakeNetwork network, string states, string summary)
        {
            NetworkResult result = Test(network);
            Check.Equal(states, string.Concat(result.Steps.Select(s => s.State.ToString()[0])), summary);
            Check.Contains(summary, result.Summary);
        }

        [Test]
        public static void The_broken_part_is_found()
        {
            Expect(new FakeNetwork(), "GGGG", "Bağlantı çalışıyor");
            Expect(new FakeNetwork { Routers = new List<string>() }, "B", "Ağ bağlantısı yok");
            Expect(new FakeNetwork { RouterTime = null }, "UGGG", "Bağlantı çalışıyor");
            Expect(new FakeNetwork { InternetTime = null, Dns = s => null, Web = null }, "GBBB", "internet sağlayıcısında");
            Expect(new FakeNetwork { RouterTime = null, InternetTime = null, Dns = s => null, Web = null }, "BBBB", "Modemi ve bağlantıyı");
            Expect(new FakeNetwork { Dns = s => null, Web = null }, "GGBB", "DNS yanıt vermiyor");
            Expect(new FakeNetwork { Web = false }, "GGGU", "giriş yapmanız");
            Expect(new FakeNetwork { Web = null }, "GGGB", "vekil sunucu");
            Expect(new FakeNetwork { Dns = s => null }, "GGBG", "Siteler açılıyor");
            Expect(new FakeNetwork { Servers = new List<string>(), Web = null }, "GGBB", "DNS yanıt vermiyor");
        }

        [Test]
        public static void The_connection_test_can_be_stopped()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                CancellationTokenSource cancel = new CancellationTokenSource();
                fake.Network.OnCall = () => { if (fake.Network.Calls.Count == 2) cancel.Cancel(); };
                Check.Throws<OperationCanceledException>(() => new SystemTools(fake.Platform).TestConnection(delegate { }, cancel.Token));
                Check.Equal(2, fake.Network.Calls.Count, "iptalden sonra istek gönderilmez");
            }
        }

        [Test]
        public static void Dns_servers_are_ranked_by_their_median()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                int asked = 0;
                fake.Network.Servers = new List<string> { "192.168.1.1", "8.8.8.8" };
                fake.Network.Dns = server => server == "1.1.1.1" ? (asked++ % 5 == 1 ? 900 : 9) : server == "8.8.8.8" ? 20 : server == "9.9.9.9" ? (double?)null : 40;
                double last = 0;
                List<DnsServer> servers = new SystemTools(fake.Platform).CompareDns(v => last = v, CancellationToken.None);
                Check.Sequence(servers.Select(s => s.Address), "1.1.1.1", "8.8.8.8", "192.168.1.1", "208.67.222.222", "9.9.9.9");
                Check.That(servers[0].Fastest && servers.Count(s => s.Fastest) == 1 && servers[1].Current && servers[2].Current && !servers[0].Current, "işaretler");
                Check.Equal("Yanıt yok", servers[4].TimeText);
                Check.Equal(2, fake.Network.Calls.Count(c => c == "dns 9.9.9.9"), "yanıt vermeyen sunucu iki sorudan sonra beklenmez");
                Check.That(Math.Abs(last - 1) < 0.001, "ilerleme biter");
                fake.Network.Dns = server => null;
                Check.That(!new SystemTools(fake.Platform).CompareDns(delegate { }, CancellationToken.None)[0].Fastest, "hiç yanıt yoksa birinci de yoktur");
            }
        }

        [Test]
        public static void Dns_packets_follow_the_standard()
        {
            byte[] question = WindowsNetwork.DnsQuestion(0x1234, "www.a.org");
            Check.Equal("12-34-01-00-00-01-00-00-00-00-00-00-03-77-77-77-01-61-03-6F-72-67-00-00-01-00-01", BitConverter.ToString(question));
            byte[] answer = new byte[100];
            question.CopyTo(answer, 0);
            answer[2] = 0x81; answer[7] = 1;
            Check.That(WindowsNetwork.IsAnswer(question, answer, 60), "yanıt");
            Check.That(!WindowsNetwork.IsAnswer(question, answer, 10), "kısa paket");
            answer[3] = 3;
            Check.That(!WindowsNetwork.IsAnswer(question, answer, 60), "olmayan ad");
            answer[3] = 0; answer[7] = 0;
            Check.That(!WindowsNetwork.IsAnswer(question, answer, 60), "boş yanıt");
            answer[7] = 1; answer[0] = 9;
            Check.That(!WindowsNetwork.IsAnswer(question, answer, 60), "başka sorunun yanıtı");
        }

        [Test]
        public static void Connections_are_grouped_by_program()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                int own = System.Diagnostics.Process.GetCurrentProcess().Id;
                foreach (string address in new[] { "203.0.113.1", "203.0.113.2", "203.0.113.1", "2001:db8::1" }) fake.Network.Open.Add(new Connection { Address = address, Port = 443, Process = own });
                fake.Network.Open.Add(new Connection { Address = "203.0.113.9", Port = 80, Process = 0 });
                List<ProgramConnections> programs = new SystemTools(fake.Platform).ReadConnections();
                Check.Equal(2, programs.Count);
                Check.Equal("4 bağlantı", programs[0].CountText);
                Check.Equal("203.0.113.1:443, 203.0.113.2:443, [2001:db8::1]:443", programs[0].Detail);
                Check.Equal("Kapanmış program", programs[1].Name);
                Check.Equal(0, fake.Network.Calls.Count, "adreslere bir şey sorulmaz");
            }
        }
    }
}
