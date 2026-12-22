using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace PCMAXX
{
    // Varsayılan uygulamalar. Windows seçimi yalnızca kullanıcıya bırakır: kayıt gizli bir imzayla
    // korunur, bu yüzden program seçimi kendisi yazmaz, uygulamanın Ayarlar sayfasını açar.
    public partial class SystemTools
    {
        private const string DefaultsPage = "ms-settings:defaultapps";
        private const int QueryAppName = 4, QueryProgId = 20, QueryAppId = 21, QueryIcon = 23;    // ASSOCSTR

        private sealed class Registration
        {
            public string Link;
            public Dictionary<string, string> Types;    // ".pdf" ya da "http" -> kayıt kimliği
        }

        public virtual List<DefaultType> ReadDefaults()
        {
            List<Registration> registered = new List<Registration>();
            AddRegistrations(registered, RegistryHive.LocalMachine);
            AddRegistrations(registered, RegistryHive.CurrentUser);
            Dictionary<string, AppChoice> known = new Dictionary<string, AppChoice>();
            return new List<DefaultType>
            {
                Read(registered, known, "http", Lang.T("Web tarayıcısı"), "globe"), Read(registered, known, "mailto", Lang.T("E-posta"), "mail"),
                Read(registered, known, ".pdf", Lang.T("PDF belgeleri"), "pdf"), Read(registered, known, ".jpg", Lang.T("Fotoğraflar"), "image"),
                Read(registered, known, ".mp4", Lang.T("Videolar"), "video"), Read(registered, known, ".mp3", Lang.T("Müzik"), "music"),
                Read(registered, known, ".txt", Lang.T("Metin dosyaları"), "document"), Read(registered, known, ".docx", Lang.T("Word belgeleri"), "document"),
                Read(registered, known, ".xlsx", Lang.T("Excel tabloları"), "table"), Read(registered, known, ".zip", Lang.T("Sıkıştırılmış dosyalar"), "archive")
            };
        }

        private static DefaultType Read(List<Registration> registered, Dictionary<string, AppChoice> known, string id, string name, string icon)
        {
            string current = Query(QueryProgId, id);
            AppChoice now = string.IsNullOrEmpty(current) || current == "Unknown" ? null : Describe(known, current);
            List<AppChoice> choices = new List<AppChoice>();
            foreach (Registration app in registered)
            {
                string type;
                AppChoice found = app.Types.TryGetValue(id, out type) ? Describe(known, type) : null;
                // Aynı uygulama bir tür için birden çok kimlik kullanabilir; bu yüzden adlar karşılaştırılır.
                if (found == null || choices.Any(c => c.Name == found.Name)) continue;
                choices.Add(new AppChoice { Name = found.Name, Icon = found.Icon, IsCurrent = now != null && now.Name == found.Name, Link = Link(app, type) });
            }
            return new DefaultType
            {
                Id = id, Name = name, Icon = Icons.Get(icon), Current = now,
                Choices = choices.OrderByDescending(c => c.IsCurrent).ThenBy(c => c.Name, StringComparer.Create(Lang.Culture, true)).ToList()
            };
        }

        private static void AddRegistrations(List<Registration> apps, RegistryHive hive)
        {
            using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (RegistryKey list = root.OpenSubKey(@"SOFTWARE\RegisteredApplications"))
            {
                if (list == null) return;
                foreach (string name in list.GetValueNames())
                {
                    string path = list.GetValue(name) as string;
                    if (string.IsNullOrEmpty(path)) continue;
                    Registration app = new Registration { Types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) };
                    app.Link = DefaultsPage + (hive == RegistryHive.LocalMachine ? "?registeredAppMachine=" : "?registeredAppUser=") + Uri.EscapeDataString(name);
                    foreach (string kind in new[] { "FileAssociations", "UrlAssociations" })
                        using (RegistryKey types = root.OpenSubKey(path.TrimEnd('\\') + "\\" + kind))
                            if (types != null)
                                foreach (string type in types.GetValueNames()) app.Types[type] = types.GetValue(type) as string ?? "";
                    apps.Add(app);
                }
            }
        }

        // Mağaza uygulamaları Ayarlar'da uygulama kimliğiyle açılır ("Paket!Uygulama").
        private static string Link(Registration app, string progId)
        {
            string id = Query(QueryAppId, progId);
            return id != null && id.Contains("!") ? DefaultsPage + "?registeredAUMID=" + Uri.EscapeDataString(id) : app.Link;
        }

        // Kaldırılmış bir uygulamanın kaydı kalmışsa null
        private static AppChoice Describe(Dictionary<string, AppChoice> known, string progId)
        {
            AppChoice app;
            if (known.TryGetValue(progId, out app)) return app;
            string name = progId == "" ? null : Query(QueryAppName, progId);
            if (!string.IsNullOrWhiteSpace(name)) app = new AppChoice { Name = name.Trim(), Icon = AppIcon(Query(QueryIcon, progId)) };
            return known[progId] = app;
        }

        // "C:\...\app.exe,0" ya da "@{Paket?ms-resource://...}"
        private static ImageSource AppIcon(string reference)
        {
            ImageSource icon = null;
            try
            {
                if (string.IsNullOrEmpty(reference)) return Icons.Get("apps");
                if (reference[0] == '@')
                {
                    StringBuilder path = new StringBuilder(1024);
                    if (NativeMethods.SHLoadIndirectString(reference, path, path.Capacity, IntPtr.Zero) == 0 && File.Exists(path.ToString()))
                    {
                        BitmapImage image = new BitmapImage();
                        image.BeginInit();
                        image.CacheOption = BitmapCacheOption.OnLoad;
                        image.UriSource = new Uri(path.ToString());
                        image.EndInit();
                        image.Freeze();
                        icon = image;
                    }
                }
                else
                {
                    string file = Environment.ExpandEnvironmentVariables(Regex.Replace(reference, @",\s*-?\d+$", "").Trim('"', ' '));
                    if (Path.IsPathRooted(file) && File.Exists(file)) icon = FileIcon(file);
                }
            }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }    // Tanınmayan resim biçimi
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (Win32Exception) { }
            return icon ?? Icons.Get("apps");
        }

        private static string Query(int what, string association)
        {
            uint length = 1024;
            StringBuilder text = new StringBuilder((int)length);
            return NativeMethods.AssocQueryString(0, what, association, null, text, ref length) == 0 ? text.ToString() : null;
        }

        // choice null ise genel sayfa açılır.
        public virtual void OpenDefaults(AppChoice choice)
        {
            try { using (Process.Start(new ProcessStartInfo(choice == null ? DefaultsPage : choice.Link) { UseShellExecute = true })) { } }
            catch (Win32Exception e) { throw new UserException(Lang.T("Windows Ayarları açılamadı.") + " " + e.Message); }
        }
    }
}
