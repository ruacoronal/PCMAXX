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
        public virtual List<Leftover> FindLeftovers(InstalledApp app, List<InstalledApp> installed)
        {
            List<string> roots = new List<string> { platform.Folders.Programs64, platform.Folders.Programs, platform.Folders.Common };
            if (!OtherAccount) roots.AddRange(new[] { platform.Folders.Local, platform.Folders.Local + @"\Programs", platform.Folders.Roaming });
            roots = roots.Where(r => !string.IsNullOrEmpty(r)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            // Kayıttaki kurulum klasörü ile adı programınkiyle tam aynı olan klasörler. Benzer adlar bilerek aranmaz.
            List<string> places = new List<string>();
            if (IsOwnFolder(app.Folder, roots)) places.Add(app.Folder);
            string[] names = FolderNames(app).ToArray(), publishers = PublisherNames(app.Publisher).ToArray();
            foreach (string root in roots)
                foreach (string name in names)
                {
                    places.Add(Path.Combine(root, name));
                    places.AddRange(publishers.Select(p => Path.Combine(root, p, name)));
                }

            List<Leftover> found = new List<Leftover>();
            foreach (string place in places.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string path = RealFolder(place);
                if (path == null || found.Any(f => IsInside(path, f.Path))) continue;
                if (installed.Any(i => i != app && i.Folder != "" && (IsInside(i.Folder, path) || IsInside(path, i.Folder)))) continue;    // Başka bir program kullanıyor
                if (installed.Any(i => i != app && FolderNames(i).Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))) continue;    // Aynı adlı başka bir sürüm kurulu
                found.RemoveAll(f => IsInside(f.Path, path));
                found.Add(new Leftover { Path = path, Size = FileTools.FolderSize(path) });
            }
            return found.OrderByDescending(f => f.Size).ToList();
        }

        // Geri Dönüşüm Kutusu'na taşımadan hemen önce yeniden bakılır: bu arada yerine bağlantı konmuş olabilir.
        public virtual void RecycleLeftover(Leftover folder)
        {
            if (RealFolder(folder.Path) == null) throw new UserException(Lang.T("Klasör artık yok ya da bir bağlantı."));
            Recycle(folder.Path);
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

        // Kayıt bozuk olabilir ("C:\" ya da "C:\Program Files"): önemli klasörler ve onları içerenler kabul edilmez.
        private bool IsOwnFolder(string folder, List<string> roots)
        {
            if (string.IsNullOrEmpty(folder) || folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Regex.IsMatch(folder, @"^[A-Za-z]:\\")) return false;
            string path;
            try { path = Path.GetFullPath(folder).TrimEnd('\\'); }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
            if (path.Length < 4 || IsInside(path, platform.Folders.Windows) || !IsTellingName(Path.GetFileName(path))) return false;
            string profile = platform.Folders.Profile;
            IEnumerable<string> important = roots.Concat(new[] { profile, platform.Folders.Windows, platform.Folders.Temp, Program.Location }).Concat(
                new[] { "Desktop", "Documents", "Downloads", "Pictures", "Videos", "Music", "OneDrive" }.Select(n => Path.Combine(profile, n)));
            if (important.Any(i => IsInside(i, path))) return false;
            // Kullanıcının kendi klasörlerinin içi, program verisi klasörleri dışında, programa ait sayılmaz.
            return !IsInside(path, profile) || roots.Any(r => IsInside(path, r));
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
