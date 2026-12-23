using System;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace PCMAXX
{
    // PCMAXX'in yeni sürümü. Yalnızca GitHub'daki son sürüm numarası okunur; bilgisayar hakkında bir şey gönderilmez.
    public partial class SystemTools
    {
        public const string ReleasesPage = "https://github.com/ruacoronal/PCMAXX/releases/latest";
        private const string ReleaseAddress = "https://api.github.com/repos/ruacoronal/PCMAXX/releases/latest";

        // Bu programdan yeniyse sürüm numarası, değilse null. Bakılamazsa UserException verir.
        public virtual string FindNewVersion()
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
                    string latest = ParseRelease(reader.ReadToEnd());
                    if (latest == null) throw new UserException(Lang.T("GitHub'dan beklenmeyen bir yanıt geldi."));
                    return CompareVersions(latest, Program.Version) > 0 ? latest : null;
                }
            }
            catch (WebException e) { throw new UserException(Lang.T("Yeni sürüme bakılamadı.") + " " + e.Message); }
            catch (IOException e) { throw new UserException(Lang.T("Yeni sürüme bakılamadı.") + " " + e.Message); }
        }

        internal static string ParseRelease(string json)
        {
            Match match = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?(\\d+(?:\\.\\d+){1,3})\"");
            return match.Success ? match.Groups[1].Value : null;
        }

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
