using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PCMAXX
{
    // Kurulu programların yeni sürümleri. Bulma, indirme, sağlama denetimi ve kurma Microsoft'un winget aracınındır.
    public partial class SystemTools
    {
        private static readonly TimeSpan updateSearchLimit = TimeSpan.FromSeconds(120), updateLimit = TimeSpan.FromMinutes(30);

        private string Winget
        {
            get
            {
                // Başka bir hesabın izniyle çalışırken winget o hesabın programlarını listeler ve oraya kurardı.
                if (OtherAccount) throw new UserException(Lang.T("Program başka bir hesapla çalışıyor. Programlarınızı güncellemek için PCMAXX'i kendi hesabınızla açın."));
                string path = platform.Machine.WingetPath;
                if (path == null) throw new UserException(Lang.T("Programları güncellemek için Microsoft'un winget aracı gerekir. Microsoft Store'dan \"Uygulama Yükleyicisi\"ni kurup yeniden deneyin."));
                return path;
            }
        }

        public virtual List<AppUpdate> FindAppUpdates()
        {
            string output;
            int code = platform.Commands.Run(Winget, "upgrade --source winget --disable-interactivity", updateSearchLimit, out output);
            const int notApplicable = unchecked((int)0x8A15002B), nothingFound = unchecked((int)0x8A150014);
            if (code == notApplicable || code == nothingFound) return new List<AppUpdate>();
            if (code != 0) throw new UserException(Lang.T("Program güncellemelerine bakılamadı.") + " " + ExplainWinget(code));
            return ParseUpdates(output);
        }

        // winget'in çıktısı Windows'un dilindedir ve sütunların yeri değişir. Satırlar bu yüzden başlığa göre değil, sondan okunur:
        // ad boşluk içerebilir; kimlik ile iki sürüm içermez.
        internal static List<AppUpdate> ParseUpdates(string output)
        {
            List<AppUpdate> updates = new List<AppUpdate>();
            bool table = false, unread = false;
            foreach (string line in output.Split('\n').Select(l => l.TrimEnd().Split('\r').Last()))    // İlerleme göstergesi aynı satıra yeniden yazar
            {
                if (Regex.IsMatch(line, "^-{10,}$")) { table = true; continue; }
                if (!table) continue;
                Match row = Regex.Match(line, @"^(?<ad>\S.*?)\s+(?<kimlik>[A-Za-z0-9][\w+\-]*(\.[\w+\-]+)+)\s+(?<eski>([<>] )?\S*\d\S*)\s+(?<yeni>\S*\d\S*)$");
                if (!row.Success)
                {
                    // Tablodan sonra "5 yükseltme kullanılabilir" gibi bir cümle ve bazen ikinci bir tablo gelir.
                    if (Regex.Matches(line, @"\s{2,}\S").Count >= 3 || line.Contains("…")) unread = true;    // Kısaltılmış kimlikle doğru program bulunamaz
                    table = false;
                    continue;
                }
                AppUpdate update = new AppUpdate { Name = row.Groups["ad"].Value, Id = row.Groups["kimlik"].Value, Version = row.Groups["eski"].Value, NewVersion = row.Groups["yeni"].Value };
                // winget kendi kendini güncellerken yarıda kalırdı; onu Microsoft Store günceller.
                if (update.Id.Equals("Microsoft.AppInstaller", StringComparison.OrdinalIgnoreCase) || updates.Any(u => u.Id == update.Id && u.Version == update.Version)) continue;
                updates.Add(update);
            }
            if (updates.Count == 0 && unread) throw new UserException(Lang.T("Program güncellemelerine bakılamadı.") + " " + Lang.T("winget'in yanıtı anlaşılamadı."));
            return updates.OrderBy(u => u.Name, StringComparer.Create(Lang.Culture, true)).ToList();
        }

        // Yeniden başlatma gerekiyorsa true döner. Kurulum yarıda kesilmez.
        public virtual bool UpdateApp(AppUpdate update)
        {
            if (!Regex.IsMatch(update.Id, @"^[A-Za-z0-9][\w.+\-]*\z")) throw new UserException(Lang.T("Programın kimliği geçersiz: {0}", update.Id));
            string output;
            int code = platform.Commands.Change(Winget, "upgrade --id " + update.Id + " --exact --source winget --silent --disable-interactivity --accept-package-agreements", updateLimit, out output);
            const int restartToFinish = unchecked((int)0x8A150109);
            if (code == restartToFinish) return true;
            if (code != 0) throw new UserException(ExplainWinget(code));
            return false;
        }

        internal static string ExplainWinget(int code)
        {
            switch (unchecked((uint)code))
            {
                case 0x8A150101:
                case 0x8A150103:
                case 0x8A150111: return Lang.T("Program açık. Kapatıp yeniden deneyin.");
                case 0x8A150102: return Lang.T("Başka bir kurulum sürüyor. Bitince yeniden deneyin.");
                case 0x8A150105: return Lang.T("Diskte yeterli yer yok.");
                case 0x8A150008:
                case 0x8A150107:
                case 0x8A15000F: return Lang.T("İndirilemedi. İnternet bağlantınızı denetleyip yeniden deneyin.");
                case 0x8A150011: return Lang.T("İndirilen dosya beklenenle aynı değil, bu yüzden kurulmadı. Birkaç gün sonra yeniden deneyin.");
                case 0x8A15010A:
                case 0x8A15010B: return Lang.T("Önce bilgisayarı yeniden başlatın, sonra yeniden deneyin.");
                case 0x8A15010C: return Lang.T("Kurulum iptal edildi.");
                case 0x8A15010F: return Lang.T("Kuruluşunuzun ilkeleri bu kurulumu engelliyor.");
                case 0x8A150019: return Lang.T("Yönetici izni gerekiyor. PCMAXX'i yönetici olarak açın.");
                case 0x8A150056: return Lang.T("Bu programın kurulumu yönetici izniyle çalışmıyor. Programı kendi içinden güncelleyin.");
                case 0x8A15002B:
                case 0x8A150010: return Lang.T("Yeni sürüm bu bilgisayara ya da programın kurulma biçimine uymuyor. Programı kendi içinden güncelleyin.");
                case 0x8A150046: return Lang.T("winget'in kaynak koşulları henüz kabul edilmemiş. Terminalde bir kez \"winget upgrade\" yazıp onaylayın.");
                default: return Lang.T("Kurulum hata verdi (kod {0}).", "0x" + unchecked((uint)code).ToString("X8"));
            }
        }
    }
}
