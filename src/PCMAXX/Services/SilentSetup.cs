using System;

namespace PCMAXX
{
    // Pencere açmadan kurulum ve kaldırma: PCMAXX-Setup.exe /kur /sessiz, PCMAXX.exe /kaldir /sessiz
    // Çıkış kodları Windows Installer'ınkilerle aynıdır; dağıtım araçları bunları tanır.
    public static class SilentSetup
    {
        public const int Done = 0, Failed = 1603, AlreadyRunning = 1618, SettingsNotReachable = 1625, NewerInstalled = 1638, NeedsElevation = 740;

        public static int Run(SystemTools tools, Settings settings, bool remove, bool deleteSettings, bool elevated, bool running)
        {
            if (!elevated) return End(NeedsElevation, "yönetici izni yok");
            if (remove && running) return End(AlreadyRunning, "PCMAXX açık");
            if (remove && deleteSettings && tools.OtherAccount) return End(SettingsNotReachable, "başka bir hesapla çalışıyor, ayarlar silinemez; hiçbir şeye dokunulmadı");
            try
            {
                InstallState state = tools.ReadInstall();
                if (remove)
                {
                    if (state != null) tools.RemoveProgram(settings, deleteSettings);
                    else if (deleteSettings) tools.DeleteSettings(settings);
                    return End(Done, "kaldırıldı");
                }
                if (state != null && SystemTools.CompareVersions(state.Version, Program.Version) > 0) return End(NewerInstalled, "daha yeni sürüm kurulu: " + state.Version);
                tools.InstallProgram(settings, state == null || state.DesktopShortcut);
                return End(Done, "kuruldu");
            }
            catch (ProgramOpenException) { return End(AlreadyRunning, "kurulu PCMAXX açık"); }
            catch (Exception e)
            {
                Journal.Write("Sessiz kurulum", e);
                return Failed;
            }
        }

        private static int End(int code, string text)
        {
            Journal.Write("Sessiz kurulum: " + text + " (" + code + ")");
            return code;
        }
    }
}
