using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace PCMAXX
{
    // Windows Güvenlik Merkezi'ne kayıtlı güvenlik yazılımları. Ad listesinde olmayan ürünler böyle tanınır.
    public sealed class SecurityProducts
    {
        private readonly List<string> names = new List<string>(), folders = new List<string>(), companies = new List<string>();

        public void Add(string name, string file)
        {
            if (name.Length > 3) names.Add(name);
            string path = Environment.ExpandEnvironmentVariables(file).Trim('"');
            if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || path.Length < 4 || path[1] != ':') return;    // Defender "windowsdefender://" yazar
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows), folder = Path.GetDirectoryName(path);
            if (folder == null || folder.StartsWith(windows, StringComparison.OrdinalIgnoreCase)) return;
            folders.Add(folder.TrimEnd('\\') + "\\");
            try
            {
                string company = File.Exists(path) ? (FileVersionInfo.GetVersionInfo(path).CompanyName ?? "").Trim() : "";
                if (company != "" && company.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) < 0) companies.Add(company);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Adı, klasörü ya da yayıncısı kayıtlı bir ürününki mi
        public bool Owns(string text, string file, string company)
        {
            return names.Any(n => text.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)
                || folders.Any(f => (file ?? "").StartsWith(f, StringComparison.OrdinalIgnoreCase))
                || companies.Any(c => string.Equals(c, company, StringComparison.OrdinalIgnoreCase));
        }
    }

    public partial class SystemTools
    {
        private SecurityProducts ReadSecurityProducts()
        {
            SecurityProducts products = new SecurityProducts();
            foreach (string kind in new[] { "AntiVirusProduct", "FirewallProduct", "AntiSpywareProduct" })
                foreach (Record product in platform.Records.Query(@"root\SecurityCenter2", "SELECT displayName, pathToSignedProductExe, pathToSignedReportingExe FROM " + kind))
                {
                    products.Add(product.Text("displayName"), product.Text("pathToSignedProductExe"));
                    products.Add("", product.Text("pathToSignedReportingExe"));
                }
            return products;
        }
    }
}
