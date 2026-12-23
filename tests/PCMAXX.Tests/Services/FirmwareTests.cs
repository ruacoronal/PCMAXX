using System;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace PCMAXX.Tests
{
    // Yedekten gelen aygıt yazılımı
    public static class FirmwareTests
    {
        private const string Firmware = "[Version]\r\nSignature=\"$WINDOWS NT$\"\r\nClass=Firmware\r\n", Sound = "[Version]\r\nClass = MEDIA\r\n";

        [Test]
        public static void Firmware_packages_are_recognized()
        {
            using (TestFolder folder = new TestFolder())
            {
                Func<string, Encoding, bool> check = (text, encoding) =>
                {
                    File.WriteAllText(folder.At("a.inf"), text, encoding);
                    return InfFile.IsFirmware(folder.At("a.inf"));
                };
                Check.That(check(Firmware, Encoding.Default) && check(Firmware, Encoding.Unicode) && check(Firmware, new UnicodeEncoding(false, false)), "her kodlamada");
                Check.That(check("[version]\n  CLASS  =  \"firmware\"   ; açıklama\n", Encoding.UTF8), "başka yazılışlar");
                Check.That(check("[Version]\r\nClass=%Sinif%\r\nClassGuid={F2E7DD72-6468-4E36-B6F1-6488F42C1B52}\r\n", Encoding.Default), "sınıf numarası");
                Check.That(!check(Sound + "; Class=Firmware\r\nClassDesc=Firmware\r\nx=Class=Firmware\r\n", Encoding.Default), "yalnızca sınıfın kendisi sayılır");
                Check.That(InfFile.IsFirmware(folder.At("yok.inf")), "okunamayan dosyada temkinli davranılır");
            }
        }

        [Test]
        public static void Restored_firmware_needs_power_and_a_restart()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                File.WriteAllText(fake.Disk.Write(@"yedek\bios.inf"), Firmware);
                File.WriteAllText(fake.Disk.Write(@"yedek\ses.inf"), Sound);
                string bios = "pnputil /add-driver \"" + fake.Disk.At(@"yedek\bios.inf") + "\" /install", ses = "pnputil /add-driver \"" + fake.Disk.At(@"yedek\ses.inf") + "\" /install";
                Engine engine = new Engine(fake.Platform);

                fake.Machine.OnBattery = true;
                fake.Commands.Expect(ses);
                RestoreResult result = engine.Restore(fake.Disk.At("yedek"), delegate { });
                fake.Commands.Done();    // bios.inf hiç denenmez
                Check.That(result.Installed == 1 && !result.Reboot && !fake.Machine.FirmwarePending, "öbür paketler yüklenir");
                Check.Contains("bios.inf: Bilgisayar pile", result.Failed.Single());

                fake.Machine.OnBattery = false;
                fake.Commands.Expect(bios, 259).Expect(ses);
                Check.That(!engine.Restore(fake.Disk.At("yedek"), delegate { }).Reboot && !fake.Machine.FirmwarePending, "kurulmadıysa bekleyen de yoktur");

                fake.Commands.Expect(bios, 0, "").Expect(ses, 0, "", () => Check.That(fake.Machine.FirmwarePending, "sıradaki pakete geçmeden kaydedilir"));
                Check.That(engine.Restore(fake.Disk.At("yedek"), delegate { }).Reboot, "yeniden başlatırken yazılacak");

                fake.Machine.FirmwarePending = false;
                fake.Commands.Hang(bios);
                Check.That(engine.Restore(fake.Disk.At("yedek"), delegate { }).Stopped && fake.Machine.FirmwarePending, "takılan paket eklenmiş olabilir");
                fake.Commands.Done();
            }
        }

        // Kullanıcı kayıt defterindeki geçici bir anahtarda denenir.
        [Test]
        public static void Pending_firmware_is_remembered_until_the_restart()
        {
            string key = @"SOFTWARE\PCMAXX.Tests." + Guid.NewGuid().ToString("N");
            try
            {
                WindowsMachine machine = new WindowsMachine(RegistryHive.CurrentUser, key);
                Check.That(!machine.FirmwarePending, "henüz yok");
                machine.SetFirmwarePending();
                machine.SetFirmwarePending();
                Check.That(machine.FirmwarePending && new WindowsMachine(RegistryHive.CurrentUser, key).FirmwarePending, "program kapanıp açılınca da bilinir");
                // Windows, yeniden başlatınca silinecek bir anahtarın altında kalıcı anahtara izin vermez.
                using (RegistryKey pending = Registry.CurrentUser.OpenSubKey(key, true))
                    Check.Throws<IOException>(() => pending.CreateSubKey("kalıcı").Dispose());
            }
            finally { Registry.CurrentUser.DeleteSubKeyTree(key, false); }
        }
    }
}
