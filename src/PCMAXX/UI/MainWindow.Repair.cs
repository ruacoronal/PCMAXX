using System;
using System.Threading.Tasks;

namespace PCMAXX
{
    // Sorun giderici sayfası
    public sealed partial class MainWindow
    {
        private void InitializeRepair()
        {
            FixList.ItemsSource = SystemTools.Fixes();
            DeviceManagerButton.Click += delegate { Start("mmc.exe", "devmgmt.msc"); };
            OnRowClick<QuickFix>(FixList, async (fix, button) => await RunFix(fix));
            OnRowClick<ProblemItem>(ProblemList, async (problem, button) =>
            {
                // Microsoft'un sürücü kataloğu, cihazın donanım kimliğiyle aranır.
                if (button.Name == "CatalogButton")
                    Start("..\\explorer.exe", "\"https://www.catalog.update.microsoft.com/Search.aspx?q=" + Uri.EscapeDataString(problem.HardwareId) + "\"");
                else await Repair(problem);
            });
        }

        private async Task RunFix(QuickFix fix)
        {
            dialogClip = "work";
            if (busy || !await Confirm(fix.Name, fix.Text + "\n\n" + fix.Warning, Lang.T("Onar"))) return;
            await RunTask(fix.Name, fix.Text, Lang.T("Onarılamadı"), () =>
            {
                Outcome outcome = tools.RunFix(fix.Id);
                return Tuple.Create(Lang.T("Tamamlandı"), outcome.Text, outcome.Reboot);
            }, "repair");
            if (fix.Id == "scan") await RefreshInventory();
        }

        private async Task Repair(ProblemItem item)
        {
            string text = SystemTools.IsLeftover(item)
                ? Lang.T("Bu kaydın arkasında gerçek bir donanım yok; büyük olasılıkla kaldırılmış bir programdan kalmış. Kaydı kaldırılacak. Onu kullanan program hâlâ kuruluysa o programı yeniden kurmanız gerekebilir.")
                : SystemTools.CanReinstall(item) ? Lang.T("Cihaz yeniden başlatılacak. Düzelmezse Windows'a yeniden tanıtılacak. Bu sırada cihaz kısa süre çalışmaz.")
                : Lang.T("Cihaz yeniden başlatılacak. Bu sırada kısa süre çalışmaz. Cihaz silinmez.");
            dialogClip = "work";
            if (busy || !await Confirm(Lang.T("{0} onarılsın mı?", item.Name), text, Lang.T("Onar"))) return;
            await RunTask(Lang.T("{0} onarılıyor", item.Name), item.Explanation, Lang.T("{0} onarılamadı", item.Name),
                () =>
                {
                    Outcome outcome = tools.Repair(item);
                    return Tuple.Create(outcome.Reboot ? Lang.T("{0} için yeniden başlatın", item.Name) : Lang.T("{0} onarıldı", item.Name), outcome.Text, outcome.Reboot);
                }, "repair");
            await RefreshInventory();
        }

        private void UpdateRepairControls()
        {
            FixList.IsEnabled = ProblemList.IsEnabled = !busy && elevated;
            FixList.ToolTip = ProblemList.ToolTip = ElevationHint;
        }
    }
}
