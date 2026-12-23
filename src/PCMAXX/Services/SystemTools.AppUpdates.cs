using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PCMAXX
{
    // Kurulu programların yeni sürümleri. Bulma, indirme, sağlama denetimi ve kurma Microsoft'un winget aracınındır.
    public partial class SystemTools
    {
        private static readonly TimeSpan updateSearchLimit = TimeSpan.FromSeconds(120), updateLimit = TimeSpan.FromHours(3)    /* indirme de içinde */;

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

        private const string Search = "upgrade --source winget --disable-interactivity";

        public virtual AppUpdateList FindAppUpdates()
        {
            string output;
            int code = platform.Commands.Run(Winget, Search, updateSearchLimit, out output);
            if (HasNone(code)) return new AppUpdateList();
            if (code != 0) throw new UserException(Lang.T("Program güncellemelerine bakılamadı.") + " " + ExplainWinget(code));
            AppUpdateList updates = ParseUpdates(output);
            if (platform.Machine.Elevated && updates.Count > 0) MarkPerUser(updates);
            return updates;
        }

        private static bool HasNone(int code)
        {
            const int notApplicable = unchecked((int)0x8A15002B), nothingFound = unchecked((int)0x8A150014);
            return code == notApplicable || code == nothingFound;
        }

        // Yalnızca kullanıcıya kurulu programların kurulumu onun izniyle çalışmalı: kurulum dosyaları kullanıcının yazabildiği yerlerdedir.
        private void MarkPerUser(AppUpdateList updates)
        {
            string output;
            int code = platform.Commands.Run(Winget, Search + " --scope user", updateSearchLimit, out output);
            if (HasNone(code)) return;
            // Kapsamı söylemeyen eski bir winget: hangisinin kullanıcıya ait olduğu bilinmiyorsa hepsi kullanıcının izniyle güncellenir,
            // yönetici isteyen kurulum izni kendisi sorar.
            List<string> ids = null;
            try { if (code == 0) ids = ParseUpdates(output).Select(u => u.Id).ToList(); }
            catch (UserException) { }
            foreach (AppUpdate update in updates) update.PerUser = ids == null || ids.Contains(update.Id);
        }

        // winget'in çıktısı Windows'un dilindedir ve sütunların yeri değişir. Satırlar bu yüzden başlığa göre değil, sondan okunur:
        // ad boşluk içerebilir; kimlik ile iki sürüm içermez.
        internal static AppUpdateList ParseUpdates(string output)
        {
            AppUpdateList updates = new AppUpdateList();
            string[] lines = output.Split('\n').Select(l => l.TrimEnd().Split('\r').Last()).ToArray();    // İlerleme göstergesi aynı satıra yeniden yazar
            bool table = false, separate = false;
            int read = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (Regex.IsMatch(line, "^-{10,}$"))
                {
                    table = true;
                    read = 0;
                    // Başlığın üstünde bir açıklama varsa bu, "ayrıca belirtilmesi gerekenler" tablosudur.
                    separate = i >= 2 && Regex.IsMatch(lines[i - 2], @"\p{L}{2}");
                    continue;
                }
                if (line.Trim() == "") table = false;
                if (!table || (i + 1 < lines.Length && Regex.IsMatch(lines[i + 1], "^-{10,}$"))) continue;    // Sonraki tablonun başlığı
                Match row = Regex.Match(line, @"^(?<ad>\S.*?)\s+(?<kimlik>[A-Za-z0-9][\w+\-]*(\.[\w+\-]+)+)\s+(?<eski>([<>] )?\S*\d\S*)\s+(?<yeni>\S*\d\S*)$");
                if (!row.Success)
                {
                    // Tablonun altında "5 yükseltme kullanılabilir" yazar: sayı okunan satırlardan çoksa bir kısmı kaçmıştır.
                    Match total = Regex.Match(line, @"^\D{0,40}(\d{1,4})\b");
                    bool sentence = !Regex.IsMatch(line, @"\s{2,}\S") && !line.Contains("…");
                    if (!sentence) updates.Incomplete = true;    // Okunamayan satır atlanır, sonrakiler okunur
                    else if (total.Success) updates.Incomplete |= int.Parse(total.Groups[1].Value) > read;
                    continue;
                }
                read++;
                AppUpdate update = new AppUpdate { Name = row.Groups["ad"].Value, Id = row.Groups["kimlik"].Value, Version = row.Groups["eski"].Value, NewVersion = row.Groups["yeni"].Value, Explicit = separate };
                // winget kendi kendini güncellerken yarıda kalırdı; onu Microsoft Store günceller.
                if (update.Id.Equals("Microsoft.AppInstaller", StringComparison.OrdinalIgnoreCase) || updates.Any(u => u.Id == update.Id && u.Version == update.Version)) continue;
                updates.Add(update);
            }
            if (updates.Count == 0 && updates.Incomplete) throw new UserException(Lang.T("Program güncellemelerine bakılamadı.") + " " + Lang.T("winget'in yanıtı anlaşılamadı."));
            AppUpdateList sorted = new AppUpdateList { Incomplete = updates.Incomplete };
            sorted.AddRange(updates.OrderBy(u => u.Explicit).ThenBy(u => u.Name, StringComparer.Create(Lang.Culture, true)));
            return sorted;
        }

        // Kurulum yarıda kesilmez.
        public virtual AppUpdateResult UpdateApp(AppUpdate update)
        {
            if (!Regex.IsMatch(update.Id, @"^[A-Za-z0-9][\w.+\-]*\z")) throw new UserException(Lang.T("Programın kimliği geçersiz: {0}", update.Id));
            string output;
            bool waiting = platform.Machine.RestartPending;
            int code = platform.Commands.Change(Winget, "upgrade --id " + update.Id + " --exact --source winget --silent --disable-interactivity --accept-package-agreements", updateLimit, out output, platform.Machine.Elevated && update.PerUser);
            AppUpdateResult result = Result(code);
            // Kimi kurulumlar başarı bildirir ama dosyalarını ancak yeniden başlatınca değiştirir.
            return result == AppUpdateResult.Done && !waiting && platform.Machine.RestartPending ? AppUpdateResult.RestartNeeded : result;
        }

        // winget'in çıkış kodu; başarısızsa nedenini söyleyen UserException
        internal static AppUpdateResult Result(int code)
        {
            const int restartToFinish = unchecked((int)0x8A150109), restartStarted = unchecked((int)0x8A15010B);
            if (code == 0) return AppUpdateResult.Done;
            if (code == restartToFinish) return AppUpdateResult.RestartNeeded;
            if (code == restartStarted) return AppUpdateResult.RestartStarted;
            throw new UserException(ExplainWinget(code));
        }

        // Süresini aşıp arkada süren son komutun sonucu
        public LateResult LateResult { get { return platform.Commands.Late; } }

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
                case 0x8A15010A: return Lang.T("Önce bilgisayarı yeniden başlatın, sonra yeniden deneyin.");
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
