using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PCMAXX.Tests
{
    // İnternet hız testi ve bağlantı onarımı. Hiçbiri ağa çıkmaz, komut çalıştırmaz.
    public static class InternetTests
    {
        private sealed class Tools : SystemTools
        {
            public Tools(FakePlatform fake) : base(fake.Platform) { }
            internal override List<string> PhysicalAdapters() { return new List<string> { @"PCI\WIFI" }; }
        }

        private const string Flush = "ipconfig /flushdns", Renew = "ipconfig /renew", Restart = "pnputil /restart-device \"PCI\\WIFI\"";

        // web: kaçıncı bakıştan sonra düzelir
        private static string Fix(FakePlatform fake, Func<bool> works)
        {
            fake.Network.OnCall = () => fake.Network.Web = works() ? true : (bool?)null;
            fake.Network.Web = null;
            try { return new Tools(fake).FixConnection(delegate { }).Text; }
            catch (UserException e) { return "hata: " + e.Message; }
        }

        [Test]
        public static void Fixing_stops_at_the_first_step_that_helps()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                bool works = true;
                Check.Contains("zaten çalışıyor", Fix(fake, () => works));
                works = false;
                fake.Commands.Expect(Flush, 0, "", () => works = true);
                Check.Contains("DNS önbelleği", Fix(fake, () => works));
                works = false;
                fake.Commands.Expect(Flush).Expect(Renew, 1, "", () => works = true);    // Takılı olmayan bir kart yüzünden hata kodu
                Check.Contains("IP adresi", Fix(fake, () => works));
                works = false;
                fake.Commands.Expect(Flush).Expect(Renew).Expect(Restart, 0, "", () => works = true);
                Check.Contains("Ağ kartı yeniden", Fix(fake, () => works));
                fake.Commands.Done();
            }
        }

        [Test]
        public static void What_could_not_be_fixed_is_explained()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Commands.Expect(Flush).Expect(Renew).Expect(Restart);
                string text = Fix(fake, () => false);
                Check.That(text.StartsWith("hata: ") && text.Contains("Ağı sıfırla"), text);
                fake.Network.Proxy = "10.0.0.1:8080";
                fake.Commands.Expect(Flush).Expect(Renew).Expect(Restart);
                Check.Contains("vekil sunucu açık: 10.0.0.1:8080", Fix(fake, () => false));
                fake.Commands.Expect(Flush).Expect(Renew).Expect(Restart, 3010);
                Check.Contains("yeniden başlayınca", Fix(fake, () => false));
                fake.Commands.Expect(Flush).Hang(Renew);
                Check.Throws<CommandStillRunningException>(() => new Tools(fake).FixConnection(delegate { }));    // Üstüne yenisi başlatılmaz
                fake.Commands.Done();
            }
        }

        [Test]
        public static void A_network_reset_needs_a_restart()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Commands.Expect("netsh winsock reset").Expect("netsh int ip reset", 1);
                Check.That(new Tools(fake).ResetNetwork().Reboot, "yeniden başlatma");
                fake.Commands.Expect("netsh winsock reset", 5);
                Check.Throws<UserException>(() => new Tools(fake).ResetNetwork());
                fake.Commands.Done();
            }
        }

        [Test]
        public static void Internet_speed_is_measured_within_its_limits()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                List<double> progress = new List<double>();
                InternetSpeed speed = new Tools(fake).MeasureInternet((s, done) => progress.Add(done), CancellationToken.None);
                Check.Equal("100", InternetSpeed.Text(speed.Download));
                Check.Equal("20", InternetSpeed.Text(speed.Upload));
                Check.Equal((double?)12, speed.Ping);
                Check.Contains("Çok hızlı", speed.Meaning);
                Check.That(progress.SequenceEqual(progress.OrderBy(p => p)) && progress.Last() == 1, "ilerleme geri gitmez");
                Check.Sequence(fake.Network.Calls.Where(c => !c.StartsWith("bağlan")), "indir 300", "yükle 100");
                fake.Network.InternetTime = null;
                Check.Throws<UserException>(() => new Tools(fake).MeasureInternet(delegate { }, CancellationToken.None));
                fake.Network.InternetTime = 12;
                fake.Network.Down = null;
                Check.Contains("engelliyor", new Tools(fake).MeasureInternet(delegate { }, CancellationToken.None).Meaning);
                CancellationTokenSource cancel = new CancellationTokenSource();
                fake.Network.Calls.Clear();
                fake.Network.OnCall = () => { if (fake.Network.Calls.Last().StartsWith("indir")) cancel.Cancel(); };
                Check.Throws<OperationCanceledException>(() => new Tools(fake).MeasureInternet(delegate { }, cancel.Token));
                Check.That(!fake.Network.Calls.Any(c => c.StartsWith("yükle")), "durdurulunca yükleme başlamaz");
            }
        }

        [Test]
        public static void The_start_of_a_transfer_is_not_counted()
        {
            Func<string, double> rate = text => WindowsNetwork.Rate(text.Split(' ').Where(p => p != "").Select(p => new KeyValuePair<double, long>(double.Parse(p.Split(':')[0], System.Globalization.CultureInfo.InvariantCulture), long.Parse(p.Split(':')[1]))).ToList());
            Check.Equal(0.0, rate(""));
            Check.Equal(1000.0, rate("0.5:100 1:200 2:1200 3:2200"));
            Check.Equal(500.0, rate("0.2:100 0.4:200"), "kısa ölçümde ortalama");
        }
    }
}
