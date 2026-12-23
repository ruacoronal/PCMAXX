using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace PCMAXX
{
    // PCMAXX'in kendini kurması ve kaldırması
    public partial class SystemTools
    {
        public virtual InstallState ReadInstall() { return Installer.ForMachine().Read(); }
        public virtual void SetDesktopShortcut(bool wanted) { Installer.ForMachine().SetDesktopShortcut(wanted); }

        // Kurulu program başka bir pencerede ya da başka bir kullanıcının oturumunda açık mı
        public virtual bool IsProgramOpen() { return Installer.ForMachine().IsOpen(); }

        // Yalnızca arka plan taraması; pencereli kopyaya dokunulmaz.
        protected virtual void CloseBackground() { Installer.ForMachine().CloseBackground(); }

        protected virtual void Install(bool desktop) { Installer.ForMachine().Install(Program.Location, Program.Version, desktop); }

        protected virtual void Remove()
        {
            Installer installer = Installer.ForMachine();
            if (!installer.Remove()) AppDomain.CurrentDomain.ProcessExit += delegate { installer.DeleteLater(); };
        }

        // Kurar ve otomatik tarama görevini kurulu programa bağlar. Görev bağlanamazsa nedenini döndürür.
        public string InstallProgram(Settings settings, bool desktop)
        {
            CloseBackground();
            Install(desktop);
            InstallState state = ReadInstall();
            if (state == null) return null;
            List<string> failures = new List<string>();    // Birinin taşınamaması öbürünü engellemez
            try { if (settings.Schedule != ScanSchedule.Off) SetSchedule(settings.Schedule, state.Path, settings.ScanTimes); }
            catch (UserException) { failures.Add(Lang.T("Otomatik tarama yeni yere taşınamadı, Ayarlar'dan yeniden seçin.")); }
            try { if (settings.Maintenance) SetMaintenance(true, state.Path); }
            catch (UserException) { failures.Add(Lang.T("Haftalık bakım yeni yere taşınamadı, Ayarlar'dan yeniden açın.")); }
            return failures.Count == 0 ? null : string.Join(" ", failures);
        }

        // Sürücü yedekleri her durumda yerinde kalır. Engel varsa hiçbir şeye dokunulmadan hata verilir.
        public void RemoveProgram(Settings settings, bool deleteSettings)
        {
            if (deleteSettings) RequireOwnSettings();
            CloseBackground();
            if (IsProgramOpen()) throw new ProgramOpenException();
            SetSchedule(ScanSchedule.Off, Program.Location);
            SetMaintenance(false, Program.Location);
            settings.Schedule = ScanSchedule.Off;
            settings.Maintenance = false;
            if (!OtherAccount) settings.Save();    // Yoksa izni veren hesapta boş yere ayar dosyası oluşurdu
            Remove();
            if (deleteSettings) settings.Delete();
        }

        // Kurulmadan kullanılmış programın geride bıraktıkları: otomatik tarama görevi, ayarlar ve kayıt
        public void DeleteSettings(Settings settings)
        {
            RequireOwnSettings();
            SetSchedule(ScanSchedule.Off, Program.Location);
            SetMaintenance(false, Program.Location);
            settings.Delete();
        }

        private void RequireOwnSettings()
        {
            if (OtherAccount) throw new UserException(Lang.T("Ayarlar silinemez: program başka bir hesapla çalışıyor, sizin ayarlarınıza ulaşamıyor."));
        }

        public static bool IsSelf(InstalledApp app)
        {
            return app.Hive == RegistryHive.LocalMachine && string.Equals(app.Key, UninstallKey + @"\PCMAXX", StringComparison.OrdinalIgnoreCase);
        }
    }
}
