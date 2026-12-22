using System;
using Microsoft.Win32;

namespace PCMAXX
{
    // PCMAXX'in kendini kurması ve kaldırması
    public partial class SystemTools
    {
        public virtual InstallState ReadInstall() { return Installer.ForMachine().Read(); }
        public virtual void SetDesktopShortcut(bool wanted) { Installer.ForMachine().SetDesktopShortcut(wanted); }

        protected virtual void Install(bool desktop) { Installer.ForMachine().Install(Program.Location, Program.Version, desktop); }

        protected virtual void Remove()
        {
            Installer installer = Installer.ForMachine();
            if (!installer.Remove()) AppDomain.CurrentDomain.ProcessExit += delegate { installer.DeleteLater(); };
        }

        // Kurar ve otomatik tarama görevini kurulu programa bağlar. Görev bağlanamazsa nedenini döndürür.
        public string InstallProgram(Settings settings, bool desktop)
        {
            Install(desktop);
            InstallState state = ReadInstall();
            if (settings.Schedule == ScanSchedule.Off || state == null) return null;
            try { SetSchedule(settings.Schedule, state.Path); }
            catch (UserException) { return Lang.T("Otomatik tarama yeni yere taşınamadı, Ayarlar'dan yeniden seçin."); }
            return null;
        }

        // Ayarlar, geçmiş ve sürücü yedekleri yerinde kalır.
        public void RemoveProgram(Settings settings)
        {
            SetSchedule(ScanSchedule.Off, Program.Location);
            settings.Schedule = ScanSchedule.Off;
            settings.Save();
            Remove();
        }

        public static bool IsSelf(InstalledApp app)
        {
            return app.Hive == RegistryHive.LocalMachine && string.Equals(app.Key, UninstallKey + @"\PCMAXX", StringComparison.OrdinalIgnoreCase);
        }
    }
}
