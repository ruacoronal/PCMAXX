using System;
using System.IO;
using System.Net;

namespace PCMAXX
{
    // PCMAXX'in yeni sürümü. GitHub'daki son sürüm okunur; bilgisayar hakkında bir şey gönderilmez.
    public partial class SystemTools
    {
        public const string ReleasesPage = "https://github.com/ruacoronal/PCMAXX/releases/latest";
        private const string ReleaseAddress = "https://api.github.com/repos/ruacoronal/PCMAXX/releases/latest";

        // Bu programdan yeni bir sürüm varsa o, yoksa null. Bakılamazsa UserException verir.
        public virtual Release FindNewVersion()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(ReleaseAddress);
                request.UserAgent = "PCMAXX";
                request.Timeout = request.ReadWriteTimeout = 10000;
                using (WebResponse response = request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                {
                    Release latest = SelfUpdate.Parse(reader.ReadToEnd());
                    if (latest == null) throw new UserException(Lang.T("GitHub'dan beklenmeyen bir yanıt geldi."));
                    return CompareVersions(latest.Version, Program.Version) > 0 ? latest : null;
                }
            }
            catch (WebException e) { throw new UserException(Lang.T("Yeni sürüme bakılamadı.") + " " + e.Message); }
            catch (IOException e) { throw new UserException(Lang.T("Yeni sürüme bakılamadı.") + " " + e.Message); }
        }

        // Yeni sürümü indirir ve çalışan programın yerine koyar. Program yeniden açılınca yeni sürüm gelir.
        public virtual void InstallNewVersion(Release release, Action<double> progress)
        {
            SelfUpdate.Apply(release, SelfUpdate.Download(release, progress), Program.Location);
        }

        // Güncellenen program kurulu olansa Windows'un listesindeki sürüm numarası da yenilenir.
        public virtual void FinishUpdate()
        {
            InstallState state = ReadInstall();
            if (state != null && Installer.SamePath(state.Path, Program.Location) && platform.Machine.Elevated) Install(state.DesktopShortcut);
        }

        public virtual void CleanAfterUpdate(int attempts) { SelfUpdate.CleanUp(Program.Location, attempts); }

        // İlki yeniyse artı, eskiyse eksi, aynıysa 0. "6.2" ile "6.2.0" aynıdır; okunamayan sürüm en eski sayılır.
        public static int CompareVersions(string first, string second)
        {
            return Normal(first).CompareTo(Normal(second));
        }

        private static Version Normal(string text)
        {
            Version version;
            if (!Version.TryParse(text, out version)) return new Version(0, 0, 0, 0);
            return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
        }
    }
}
