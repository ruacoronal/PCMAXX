using System;
using System.Collections.Generic;
using System.Linq;

namespace PCMAXX
{
    // Haftalık bakımın temizlik bölümü. Sürücü kurmaz, seçilmeyen hiçbir yere dokunmaz.
    public sealed class Maintenance
    {
        private const int Attempts = 12;
        private static readonly TimeSpan Pause = TimeSpan.FromMinutes(5);
        private readonly SystemTools tools;
        private readonly Platform platform;
        private readonly string path;

        public string Result;    // Bildirimde yazacak sonuç; temizlenen bir şey yoksa null

        public Maintenance(SystemTools tools, Platform platform, string path)
        {
            this.tools = tools;
            this.platform = platform;
            this.path = path;
        }

        // Oyun, film ya da pil sırasında en çok bir saat bekler. Bakım yapılmadıysa false döner.
        public bool Run(Func<bool> programOpen)
        {
            for (int attempt = 0; MustWait(programOpen); attempt++)
            {
                if (attempt == Attempts) { Journal.Write("Haftalık bakım atlandı: pil, tam ekran ya da açık PCMAXX"); return false; }
                platform.Clock.Sleep((int)Pause.TotalMilliseconds);
            }
            Settings settings = Settings.Load(path);    // Beklerken değişmiş olabilir
            if (!settings.Maintenance) return false;    // Ayar kapatılmış ama görev silinememiş
            if (settings.MaintenanceJunk.Count > 0) Clean(settings, programOpen);
            return true;
        }

        private bool MustWait(Func<bool> programOpen) { return platform.Machine.OnBattery || platform.Machine.FullScreen || programOpen(); }

        private void Clean(Settings settings, Func<bool> programOpen)
        {
            long freed = 0;
            List<string> failures = new List<string>();
            foreach (JunkItem item in tools.FindSafeJunk(settings.TempDays, settings.MaintenanceJunk).Where(i => i.Selectable))    // Açık tarayıcılar seçilemez
            {
                if (MustWait(programOpen)) break;    // Bu arada oyun açıldı ya da fiş çekildi
                try { freed += tools.CleanJunk(item); }
                catch (Exception e)
                {
                    Journal.Write("Haftalık bakım: " + item.Name, e);
                    failures.Add(item.Name);
                }
            }
            if (freed == 0 && failures.Count == 0) return;
            string text = (freed > 0 ? Lang.T("{0} yer açıldı.", Format.Bytes(freed)) : "") + (failures.Count > 0 ? " " + Lang.T("Temizlenemeyen: {0}", string.Join(", ", failures)) : "");
            Result = text.Trim();
            Settings.Change(path, s => s.Log("broom", Lang.T("Haftalık bakım"), text.Trim(), failures.Count > 0 && freed == 0));
        }
    }
}
