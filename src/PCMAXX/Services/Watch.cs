using System;
using System.Collections.Generic;
using System.Linq;

namespace PCMAXX
{
    // Zamanlanmış tarama: seçilen konulara bakar ve gösterilecek bildirimi hazırlar. Yalnızca okur.
    public sealed class Watch
    {
        private readonly Engine engine;
        private readonly SystemTools tools;
        private readonly Platform platform;
        private readonly string path;
        private readonly List<Finding> findings = new List<Finding>();
        private readonly List<string> looked = new List<string>(), failed = new List<string>();
        private readonly HashSet<string> failedTopics = new HashSet<string>();
        private bool searched;

        public Watch(Engine engine, SystemTools tools, Platform platform, string path)
        {
            this.engine = engine;
            this.tools = tools;
            this.platform = platform;
            this.path = path;
        }

        // Gösterilecek bir şey yoksa null döner. maintained: haftalık bakımın sonucu; bakım yapılmadıysa null
        public Notice Run(string maintained = null)
        {
            Settings settings = Settings.Load(path);
            DateTime started = platform.Clock.Now;
            Func<string, bool> wanted = settings.Notices.Contains;

            Inventory inventory = null;
            Action read = delegate
            {
                if (inventory != null) return;
                inventory = engine.ReadInventory(delegate { });
                engine.RecordDrivers(inventory);    // İnternet olmasa da kaydedilir
            };
            if (wanted("Cihaz")) Look("Cihaz", Lang.T("Cihazlar"), delegate { read(); FindProblems(inventory); });
            if (wanted("Disk")) Look("Disk", Lang.T("Disk"), FindDiskTrouble);
            if (wanted("Cokme")) Look("Cokme", Lang.T("Çökmeler"), () => FindCrashes(settings.LastWatch ?? started.AddDays(-1)));
            if (wanted("Surucu")) Look("Surucu", Lang.T("Sürücüler"), delegate { read(); FindDrivers(inventory, settings); });
            if (wanted("Program") && platform.Machine.WingetPath != null) Look("Program", Lang.T("Programlar"), FindApps);
            if (settings.CheckVersion) Look("Surum", "PCMAXX", FindVersion);
            if (maintained != null) Add("Bakim", new Finding { Title = Lang.T("Haftalık bakım yapıldı"), Text = maintained, IconName = "broom", Page = "History" }, started.Ticks.ToString());

            Notice notice = Describe(started);
            List<string> keys = findings.SelectMany(f => f.Keys).ToList();
            bool news = keys.Any(k => !settings.Notified.Contains(k));
            bool silent = settings.NoticeWhen == NoticeMode.Never;
            bool shown = !silent && (settings.NoticeWhen == NoticeMode.Always || news) && !(settings.MutedUntil > started) && (findings.Count > 0 || looked.Count > 0);
            bool told = shown || silent || !news;    // Bildirim kapalıysa geçmişe yazmak yeter
            // Tarama sürerken değişen ayarlar korunur.
            Settings.Change(path, s =>
            {
                if (searched) s.LastScan = started;
                if (told) s.LastWatch = started;
                // Bakılamayan konunun eski kayıtları kalır, yoksa internet gelince aynı şey yeniymiş gibi bildirilirdi.
                List<string> kept = s.Notified.Where(k => failedTopics.Contains(k.Split('|')[0])).ToList();
                if (told)    // Susturulmuşken bulunan yenilik sonra bildirilir
                {
                    s.Notified.Clear();
                    s.Notified.UnionWith(kept.Concat(keys));
                }
                if (told && news) s.Log("schedule", notice.Title, string.Join("  ·  ", findings.Select(f => f.Title)), notice.Urgent);
            });
            return shown ? notice : null;
        }

        private void Look(string topic, string name, Action action)
        {
            try
            {
                action();
                looked.Add(name);
            }
            catch (Exception e)
            {
                failed.Add(name);
                failedTopics.Add(topic);
                Journal.Write("Zamanlanmış tarama, " + name, e is UserException ? null : e);
            }
        }

        private void Add(string topic, Finding finding, params string[] keys)
        {
            finding.Keys = keys.Select(k => topic + "|" + k).ToList();
            findings.Add(finding);
        }

        private static string Names(IEnumerable<string> names)
        {
            List<string> all = names.ToList();
            return string.Join(", ", all.Take(3)) + (all.Count > 3 ? " " + Lang.T("ve {0} tane daha", all.Count - 3) : "");
        }

        private void FindProblems(Inventory inventory)
        {
            const uint disabled = 22;    // Kullanıcının kendi kapattığı cihaz sorun değildir
            List<ProblemItem> problems = inventory.Problems.Where(p => p.Code != disabled).ToList();
            if (problems.Count == 0) return;
            Add("Cihaz", new Finding { Title = Lang.T("{0} cihazda sorun var", problems.Count), Text = Names(problems.Select(p => p.Name)), IconName = "repair", Page = "Problems" }, problems.Select(p => p.DeviceId + " " + p.Code).ToArray());
        }

        private void FindDrivers(Inventory inventory, Settings settings)
        {
            List<UpdateItem> updates = engine.SearchUpdates();
            searched = true;
            Engine.Match(inventory, updates);
            updates = updates.Where(u => u.Recommended && !settings.IsSkipped(u)).ToList();
            if (updates.Count == 0) return;
            Add("Surucu", new Finding { Title = Lang.T("{0} yeni sürücü var", updates.Count), Text = Names(updates.Select(u => u.Name)), IconName = "drivers", Page = "Updates" }, updates.Select(u => u.Key).ToArray());
        }

        private void FindApps()
        {
            AppUpdateList all = tools.FindAppUpdates();
            List<AppUpdate> updates = all.Where(u => !u.Explicit).ToList();
            if (all.Incomplete)
            {
                failed.Add(Lang.T("Programların bir kısmı"));
                failedTopics.Add("Program");
            }
            if (updates.Count == 0) return;
            Add("Program", new Finding { Title = Lang.T("{0} programın yeni sürümü var", updates.Count), Text = Names(updates.Select(u => u.Name)), IconName = "apps", Page = "Apps" }, updates.Select(u => u.Id + " " + u.NewVersion).ToArray());
        }

        private void FindDiskTrouble()
        {
            PerformanceInfo info = tools.ReadPerformance();
            if (info.DiskWarning) Add("Disk", new Finding { Title = Lang.T("Bir disk uyarı veriyor"), Text = Lang.T("Önemli dosyalarınızı hemen yedekleyin."), IconName = "storage", Page = "Disks", Urgent = true }, "ariza");
            if (info.DiskSize > 0 && info.DiskFree < info.DiskSize / 10)
                Add("Disk", new Finding { Title = Lang.T("Disk dolmak üzere"), Text = Lang.T("{0} boş", Format.Bytes(info.DiskFree)), IconName = "disk", Page = "Cleaner" }, "dolu");
        }

        private void FindCrashes(DateTime since)
        {
            bool dumps;
            List<CrashItem> crashes = tools.ReadCrashes(out dumps).Where(c => c.Date > since).ToList();
            if (crashes.Count == 0) return;
            Add("Cokme", new Finding { Title = crashes.Count == 1 ? crashes[0].Title : Lang.T("{0} yeni çökme kaydı", crashes.Count), Text = crashes.Count == 1 ? crashes[0].Detail : Names(crashes.Select(c => c.Title).Distinct()), IconName = "bug", Page = "Crashes" },
                crashes.Select(c => c.Kind + " " + c.Date.Ticks).ToArray());
        }

        private void FindVersion()
        {
            Release release = tools.FindNewVersion();
            if (release != null) Add("Surum", new Finding { Title = Lang.T("PCMAXX {0} çıktı", release.Version), Text = Lang.T("Tek tıkla güncelleyebilirsiniz."), IconName = "install", Page = "Version" }, release.Version);
        }

        private Notice Describe(DateTime started)
        {
            string time = started.ToString("HH:mm", Lang.Culture);
            Notice notice = new Notice
            {
                Header = started.Hour < 5 || started.Hour >= 17 ? Lang.T("Akşam taraması  ·  {0}", time) : started.Hour < 12 ? Lang.T("Sabah taraması  ·  {0}", time) : Lang.T("Öğlen taraması  ·  {0}", time),
                Findings = findings.OrderBy(f => f.Urgent ? 0 : 1).ToList()
            };
            string gaps = failed.Count == 0 ? "" : Lang.T("Bakılamayan: {0}.", string.Join(", ", failed));
            if (findings.Count == 0)
            {
                notice.Title = failed.Count == 0 ? Lang.T("Her şey yolunda") : Lang.T("Baktıklarımda sorun yok");
                notice.Text = (Lang.T("Denetlenenler: {0}.", string.Join(", ", looked)) + " " + gaps).Trim();
                return notice;
            }
            notice.Title = notice.Urgent ? Lang.T("Hemen bakmanız gereken bir şey var") : findings.Count == 1 ? findings[0].Title : Lang.T("{0} konu ilginizi bekliyor", findings.Count);
            notice.Text = gaps;
            notice.Clip = notice.Urgent || findings.Any(f => f.Page == "Problems" || f.Page == "Crashes") ? "warn" : findings.Any(f => f.Page == "Updates" || f.Page == "Apps") ? "updates" : "clean";
            return notice;
        }
    }
}
