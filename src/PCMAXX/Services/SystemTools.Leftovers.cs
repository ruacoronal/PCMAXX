using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PCMAXX
{
    // Program kaldırıldıktan sonra yerinde kalan klasörler. Yalnızca bulunur; taşımayı kullanıcı seçer.
    public partial class SystemTools
    {
        // keep: yedek klasörü gibi, ne olursa olsun önerilmeyecek yerler
        public virtual List<Leftover> FindLeftovers(InstalledApp app, params string[] keep)
        {
            return LeftoverPaths(app, keep).Select(p => new Leftover { Path = p, Size = FileTools.FolderSize(p) }).OrderByDescending(f => f.Size).ToList();
        }

        // Taşımadan hemen önce her şeye yeniden bakılır: bu arada program yeniden kurulmuş, klasör bir bağlantıyla değiştirilmiş olabilir.
        public virtual void RecycleLeftover(InstalledApp app, Leftover folder, params string[] keep)
        {
            if (!LeftoverPaths(app, keep).Contains(folder.Path, StringComparer.OrdinalIgnoreCase))
                throw new UserException(Lang.T("Klasör artık yok ya da bir program kullanıyor, taşınmadı."));
            Recycle(folder.Path);
        }

        private List<string> LeftoverPaths(InstalledApp app, string[] keep)
        {
            List<string> found = new List<string>();
            List<InstalledApp> registered = ReadRegisteredApps();
            if (registered.Count == 0) return found;    // Okunamadıysa klasörü kimin kullandığı bilinemez
            if (app.Key != null && IsInstalled(app)) return found;

            List<string> roots = new List<string> { platform.Folders.Programs64, platform.Folders.Programs, platform.Folders.Common };
            if (!OtherAccount) roots.AddRange(new[] { platform.Folders.Local, platform.Folders.Local + @"\Programs", platform.Folders.Roaming });
            roots = roots.Where(r => !string.IsNullOrEmpty(r)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            // Adı programınkiyle eşleşen klasörler. Benzer adlar bilerek aranmaz; kayıttaki kurulum klasörü de adı uymuyorsa alınmaz,
            // çünkü kullanıcı programı doğrudan "D:\Oyunlar" gibi kendi klasörüne kurmuş olabilir.
            string[] names = FolderNames(app).ToArray(), publishers = PublisherNames(app.Publisher).ToArray();
            List<string> places = new List<string>();
            string own = FullPath(app.Folder);
            // Başka hesapla çalışırken kullanıcının taşınmış klasörleri bilinemez, o zaman yalnızca bilinen yerlere bakılır.
            if (names.Contains(Path.GetFileName(own), StringComparer.OrdinalIgnoreCase) && (!OtherAccount || roots.Any(r => IsInside(own, r)))) places.Add(own);
            foreach (string root in roots)
                foreach (string name in names)
                {
                    places.Add(Path.Combine(root, name));
                    places.AddRange(publishers.Select(p => Path.Combine(root, p, name)));
                }

            foreach (string place in places.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string path = RealFolder(place);
                if (path == null || found.Any(f => IsInside(path, f)) || IsImportant(path, roots, keep) || registered.Any(i => Uses(i, path, roots))) continue;
                found.RemoveAll(f => IsInside(f, path));
                found.Add(path);
            }
            return found;
        }

        // Kayıtlı bir program bu klasörü kullanıyor mu
        private static bool Uses(InstalledApp app, string path, List<string> roots)
        {
            if (FolderNames(app).Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)) return true;    // Aynı adlı başka bir sürüm
            string folder = FullPath(app.Folder);
            if (folder != "" && (IsInside(folder, path) || (IsInside(path, folder) && !roots.Any(r => IsInside(r, folder))))) return true;    // Bozuk kayıtlar "C:\Program Files" diyebilir
            string files = LongNames(Environment.ExpandEnvironmentVariables(app.IconPath + "\n" + app.Command).Replace('/', '\\'));
            return files.IndexOf(path + "\\", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // "C:\PROGRA~1\X\kaldir.exe" -> "C:\Program Files\X\kaldir.exe"
        private static string LongNames(string text)
        {
            return Regex.Replace(text, @"[A-Za-z]:\\[^""<>|*?,;\r\n]*~[^""<>|*?,;\r\n]*", m => FullPath(m.Value) == "" ? m.Value : FullPath(m.Value));
        }

        private static string FullPath(string path)
        {
            path = (path ?? "").Replace('/', '\\');
            if (!Regex.IsMatch(path, @"^[A-Za-z]:\\")) return "";
            try { return Path.GetFullPath(path).TrimEnd('\\'); }
            catch (ArgumentException) { return ""; }
            catch (NotSupportedException) { return ""; }
            catch (PathTooLongException) { return ""; }
        }

        // Adın kendisi, sürüm numarasız hali ve başındaki üretici adı atılmış hali
        internal static IEnumerable<string> FolderNames(InstalledApp app)
        {
            string name = Regex.Replace(app.Name, @"\s*\((x64|x86|64[- ]?bit|32[- ]?bit)[^)]*\)", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Trim();
            string plain = Regex.Replace(name, @"[\s-]+v?\d+(\.\d+)+.*$", "").Trim();
            List<string> names = new List<string> { name, plain };
            foreach (string publisher in PublisherNames(app.Publisher))
                if (plain.StartsWith(publisher + " ", StringComparison.OrdinalIgnoreCase)) names.Add(plain.Substring(publisher.Length + 1).Trim());
            return names.Where(IsTellingName).Distinct(StringComparer.OrdinalIgnoreCase);
        }

        // "Blender Foundation, Inc." -> "Blender Foundation"
        private static IEnumerable<string> PublisherNames(string publisher)
        {
            string name = Regex.Replace(publisher ?? "", @"[,.]?\s+(Inc|LLC|Ltd|GmbH|Corporation|Corp|Co|S\.?A|AB|A\.?Ş|B\.?V)\b.*$", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Trim();
            return new[] { publisher ?? "", name }.Where(IsTellingName).Distinct(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly string[] sharedNames =
        {
            "microsoft", "windows", "common files", "packages", "programs", "temp", "package cache", "windowsapps", "internet explorer", "google", "mozilla", "adobe", "intel", "nvidia", "nvidia corporation",
            "amd", "update", "updater", "setup", "installer", "data", "cache", "java", "tools", "games", "apps", "driver", "drivers", "software", "desktop", "documents", "downloads", "pcmaxx"
        };

        // Birçok programın paylaştığı ya da hiçbir şey anlatmayan adlarla klasör aranmaz.
        private static bool IsTellingName(string name)
        {
            return name.Length >= 3 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !name.EndsWith(".", StringComparison.Ordinal) && !sharedNames.Contains(name.ToLowerInvariant());
        }

        // Önemli klasörler, onları içerenler ve kullanıcının kendi klasörlerinin içi önerilmez.
        private bool IsImportant(string path, List<string> roots, string[] keep)
        {
            Folders folders = platform.Folders;
            string[] own = folders.Personal.Concat(keep).Where(f => !string.IsNullOrEmpty(f)).ToArray();
            if (own.Any(f => IsInside(path, f)) || IsInside(path, folders.Windows)) return true;
            if (roots.Concat(own).Concat(new[] { folders.Profile, folders.Windows, folders.Temp, Program.Location }).Any(f => IsInside(f, path))) return true;
            return IsInside(path, folders.Users) && !roots.Any(r => IsInside(path, r));    // Profil klasörlerinde yalnızca program verisi bölümü
        }

        // Klasör varsa ve yolunun hiçbir parçası bağlantı değilse yolu
        private static string RealFolder(string path)
        {
            try
            {
                if (!Directory.Exists(path)) return null;
                DirectoryInfo folder = new DirectoryInfo(path);
                for (DirectoryInfo part = folder; part != null && part.Parent != null; part = part.Parent)
                    if ((part.Attributes & FileAttributes.ReparsePoint) != 0) return null;
                return folder.FullName.TrimEnd('\\');
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // path, folder'ın kendisi ya da içinde mi
        private static bool IsInside(string path, string folder)
        {
            return (path.TrimEnd('\\') + "\\").StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }
    }
}
