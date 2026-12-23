using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;

namespace PCMAXX
{
    // Tarayıcıda açılan, yazdırılabilen tek dosyalık rapor
    public static class Report
    {
        private static StringBuilder Start(string title, DateTime date)
        {
            StringBuilder html = new StringBuilder("<!DOCTYPE html><html lang=\"" + Lang.Culture.TwoLetterISOLanguageName + "\"><meta charset=\"utf-8\"><title>" + title + "</title><style>"
                + "body{font:14px/1.5 'Segoe UI',sans-serif;color:#0f1b33;max-width:1000px;margin:40px auto;padding:0 20px}h1{font-size:28px;margin:0}"
                + "h2{font-size:18px;margin:32px 0 8px}p{color:#53607a;margin:4px 0}table{width:100%;border-collapse:collapse}"
                + "th,td{text-align:left;padding:7px 10px 7px 0;border-bottom:1px solid #dde4f0;vertical-align:top}th{color:#53607a;font-weight:600}"
                + "@media print{body{margin:0}tr{break-inside:avoid}}</style><h1>" + title + "</h1>");
            return html.Append("<p>").Append(date.ToString("d MMMM yyyy HH:mm", Lang.Culture)).Append("</p>");
        }

        // Gizli alanlar buraya zaten gizlenmiş gelir, bkz. InfoSection.Shown
        public static string System(IEnumerable<InfoSection> sections, DateTime date)
        {
            StringBuilder html = Start(Lang.T("Sistem bilgisi"), date);
            foreach (InfoSection section in sections)
                Table(html, WebUtility.HtmlEncode(section.Title), new[] { Lang.T("Alan"), Lang.T("Bilgi") }, section.Fields.Select(f => new[] { f.Name, f.Value }), false);
            return html.Append("</html>").ToString();
        }

        public static string Html(HardwareInfo hardware, Inventory inventory, IEnumerable<UpdateItem> updates, DateTime date)
        {
            StringBuilder html = Start(Lang.T("Sürücü raporu"), date);
            Table(html, Lang.T("Bilgisayar"), new[] { Lang.T("Parça"), Lang.T("Bilgi") }, new[]
            {
                new[] { Lang.T("Sistem"), hardware.System }, new[] { Lang.T("İşlemci"), hardware.Processor }, new[] { Lang.T("Ekran kartı"), hardware.Graphics }, new[] { Lang.T("Bellek"), hardware.Memory }
            });
            Table(html, Lang.T("Sorunlu cihazlar"), new[] { Lang.T("Cihaz"), Lang.T("Sorun"), Lang.T("Donanım kimliği") }, inventory.Problems.Select(p => new[] { p.Name, p.Explanation, p.HardwareId }));
            Table(html, Lang.T("Bekleyen güncellemeler"), new[] { Lang.T("Sürücü"), Lang.T("Sürüm"), Lang.T("Tarih") }, updates.Where(u => u.Selectable).Select(u => new[] { u.Name, u.VersionText, u.DateText }));
            Table(html, Lang.T("Kurulu sürücüler"), new[] { Lang.T("Cihaz"), Lang.T("Üretici"), Lang.T("Sürüm"), Lang.T("Tarih"), Lang.T("Dosya") },
                inventory.Drivers.Select(d => new[] { d.Name, d.Provider, d.Version, d.DateText, d.Inf }));
            return html.Append("</html>").ToString();
        }

        private static void Table(StringBuilder html, string title, string[] head, IEnumerable<string[]> rows, bool counted = true)
        {
            List<string[]> all = rows.ToList();
            html.Append("<h2>").Append(title).Append(all.Count == 0 || !counted ? "" : " (" + all.Count + ")").Append("</h2>");
            if (all.Count == 0) { html.Append("<p>" + Lang.T("Yok") + "</p>"); return; }
            html.Append("<table><tr>").Append(string.Concat(head.Select(h => "<th>" + h + "</th>"))).Append("</tr>");
            foreach (string[] row in all) html.Append("<tr>").Append(string.Concat(row.Select(c => "<td>" + WebUtility.HtmlEncode(c ?? "") + "</td>"))).Append("</tr>");
            html.Append("</table>");
        }
    }
}
