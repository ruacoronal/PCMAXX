using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace PCMAXX
{
    // PCMAXX-Setup.exe açılınca ya da program Windows'un listesinden kaldırılınca görünür.
    public sealed partial class SetupWindow : Window
    {
        public Func<bool> IsRunning = Program.IsRunning;
        public Action<string, string> Launch = (file, arguments) => { using (Process.Start(file, arguments)) { } };

        internal bool Working { get { return working; } }

        private readonly SystemTools tools;
        private readonly Settings settings;
        private readonly bool removing, elevated;
        private readonly ClipPlayer clip;
        private bool working, done;

        public SetupWindow(SystemTools tools, Settings settings, bool removing, bool elevated)
        {
            this.tools = tools;
            this.settings = settings;
            this.removing = removing;
            this.elevated = elevated;
            InitializeComponent();
            Icons.AddTo(Resources);
            Theme.Apply(Resources, settings);
            Motion.Enabled = settings.Animations && SystemParameters.ClientAreaAnimation;
            BlobA.Color = Theme.Tint(Theme.Current.Light);
            BlobB.Color = Theme.Tint(Theme.Parse("#22D3EE"));
            clip = new ClipPlayer(Picture);

            InstallState before = tools.ReadInstall();
            if (removing)
            {
                TitleText.Text = Lang.T("PCMAXX kaldırılsın mı?");
                BodyText.Text = Lang.T("Program, kısayolları ve otomatik tarama görevi silinir. Sürücü yedekleriniz kalır.");
                MainButton.Content = Lang.T("Kaldır");
                SecondButton.Content = Lang.T("Vazgeç");
                DesktopCheck.Visibility = Visibility.Collapsed;
                DeleteSettingsCheck.Visibility = Visibility.Visible;
                if (tools.OtherAccount)
                {
                    DeleteSettingsCheck.IsEnabled = false;
                    DeleteSettingsCheck.Content = Lang.T("Ayarlarınız kalır: program başka bir hesapla çalışıyor");
                }
            }
            else
            {
                TitleText.Text = Lang.T("Sürücü güncelleme, temizlik ve bakım");
                BodyText.Text = before == null ? Lang.T("Sürüm {0} bu bilgisayara kurulacak.", Program.Version)
                    : SystemTools.CompareVersions(Program.Version, before.Version) < 0 ? Lang.T("Daha yeni bir sürüm kurulu: {0}. Devam ederseniz yerine {1} kurulur.", before.Version, Program.Version)
                    : Lang.T("Kurulu sürüm {0}. Üzerine {1} kurulacak, ayarlarınız kalır.", before.Version, Program.Version);
                MainButton.Content = before == null ? Lang.T("Kur") : MainWindow.InstallLabel(before);
                SecondButton.Content = Lang.T("Kurmadan aç");
                if (before != null) DesktopCheck.IsChecked = before.DesktopShortcut;
                if (!tools.OtherAccount) ShowAutomatic(before == null);    // Başka hesabın görevleri ve ayarları bu kullanıcının işine yaramaz
            }

            MainButton.Click += async delegate { await OnMain(); };
            SecondButton.Click += delegate { if (!done && !removing) Open(Program.Location, Program.PortableArgument); else Close(); };
            CloseButton.Click += delegate { Close(); };
            Closing += (sender, e) => e.Cancel = working;    // Yarım kurulum kalmasın
            Closed += delegate { clip.Stop(); };
        }

        private bool automatic, scheduled, maintained;    // Seçenekler gösterildi; açılırken tarama ve bakım açıktı

        private void ShowAutomatic(bool first)
        {
            automatic = true;
            scheduled = settings.Schedule != ScanSchedule.Off;
            maintained = settings.Maintenance;
            AutoPanel.Visibility = MaintenanceCheck.Visibility = VersionCheck.Visibility = Visibility.Visible;
            VersionCheck.IsChecked = settings.CheckVersion || first;
            Height = Math.Min(810, SystemParameters.WorkArea.Height);
            AutoCheck.IsChecked = scheduled || first;    // İlk kurulumda önerilir, tek tıkla kapatılır
            MaintenanceCheck.IsChecked = maintained;     // Dosya sildiği için kendiliğinden seçilmez
            foreach (ScanTime value in Enum.GetValues(typeof(ScanTime)))
            {
                CheckBox box = (CheckBox)FindName("Time_" + value);
                box.IsChecked = settings.ScanTimes.Contains(value);
                box.Click += delegate { if (Times().Length == 0) box.IsChecked = true; };    // En az bir saat kalmalı
            }
            NotifyCheck.IsChecked = settings.NoticeWhen != NoticeMode.Never;
            foreach (string topic in Settings.NoticeTopics) ((CheckBox)FindName("Notice_" + topic)).IsChecked = settings.Notices.Contains(topic);
            AutoCheck.Click += delegate { AutoChoices.IsEnabled = AutoCheck.IsChecked == true; };
            AutoChoices.IsEnabled = AutoCheck.IsChecked == true;
        }

        private ScanTime[] Times()
        {
            return ((ScanTime[])Enum.GetValues(typeof(ScanTime))).Where(t => ((CheckBox)FindName("Time_" + t)).IsChecked == true).ToArray();
        }

        // Haftalık seçilmiş tarama haftalık kalır.
        private void ReadAutomatic()
        {
            if (!automatic) return;
            settings.Schedule = AutoCheck.IsChecked != true ? ScanSchedule.Off : settings.Schedule == ScanSchedule.Weekly ? ScanSchedule.Weekly : ScanSchedule.Daily;
            settings.ScanTimes = Times();
            if (NotifyCheck.IsChecked != true) settings.NoticeWhen = NoticeMode.Never;
            else if (settings.NoticeWhen == NoticeMode.Never) settings.NoticeWhen = NoticeMode.Always;    // "Yalnızca yenilik" seçimi korunur
            settings.Notices.Clear();
            settings.Notices.UnionWith(Settings.NoticeTopics.Where(t => ((CheckBox)FindName("Notice_" + t)).IsChecked == true));
            settings.CheckVersion = VersionCheck.IsChecked == true;
            settings.Maintenance = MaintenanceCheck.IsChecked == true;
            if (settings.Maintenance && settings.MaintenanceJunk.Count == 0) settings.MaintenanceJunk.Add(Settings.SafeJunk[0]);
        }

        private async Task OnMain()
        {
            if (working) return;
            if (done)
            {
                if (removing) Close();
                else Open(tools.ReadInstall().Path, "");
                return;
            }
            ErrorText.Visibility = Visibility.Collapsed;
            if (!elevated)
            {
                if (Program.Elevate(removing ? Program.RemoveArgument : Program.SetupArgument)) Close();
                else Fail(Lang.T("Yönetici iznini onaylamadınız."));
                return;
            }
            if (removing && IsRunning())
            {
                Fail(Lang.T("PCMAXX açık. Kapatıp yeniden deneyin."));
                return;
            }

            bool desktop = DesktopCheck.IsChecked == true, deleteSettings = DeleteSettingsCheck.IsChecked == true;
            string note = null, error = null;
            if (!removing) ReadAutomatic();
            SetWorking(true);
            try { note = await Task.Run(() => Work(desktop, deleteSettings)); }
            catch (Exception e) { error = e.Message; }
            SetWorking(false);
            if (error != null) { Fail(error); return; }

            done = true;
            clip.Play("good", 1);
            DesktopCheck.Visibility = DeleteSettingsCheck.Visibility = AutoPanel.Visibility = MaintenanceCheck.Visibility = VersionCheck.Visibility = Visibility.Collapsed;
            TitleText.Text = removing ? Lang.T("PCMAXX kaldırıldı") : Lang.T("PCMAXX kuruldu");
            BodyText.Text = deleteSettings ? Lang.T("Ayarlarınız ve geçmişiniz de silindi.") : removing ? Lang.T("Yeniden kurarsanız ayarlarınız yerinde olur.") : note ?? (settings.Schedule == ScanSchedule.Off ? Lang.T("Başlat menüsünden açabilirsiniz.") : Lang.T("Başlat menüsünden açabilirsiniz. Tarama saatlerini Ayarlar'dan değiştirebilirsiniz."));
            MainButton.Content = removing ? Lang.T("Kapat") : Lang.T("PCMAXX'i aç");
            SecondButton.Content = Lang.T("Kapat");
            SecondButton.Visibility = removing ? Visibility.Collapsed : Visibility.Visible;
        }

        private string Work(bool desktop, bool deleteSettings)
        {
            if (!removing)
            {
                string note = tools.InstallProgram(settings, desktop);
                if (!automatic) return note;
                if (scheduled && settings.Schedule == ScanSchedule.Off) tools.SetSchedule(ScanSchedule.Off, Program.Location);
                if (maintained && !settings.Maintenance) tools.SetMaintenance(false, Program.Location);
                return settings.Save() ? note : Lang.T("Program kuruldu ama tarama seçenekleri kaydedilemedi. Ayarlar'dan yeniden seçin.");
            }
            tools.RemoveProgram(settings, deleteSettings);
            return null;
        }

        private void SetWorking(bool value)
        {
            working = value;
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (value) tools.KeepAwake(handle, removing ? Lang.T("PCMAXX kaldırılıyor") : Lang.T("PCMAXX kuruluyor"));
            else tools.AllowSleep(handle);
            Bar.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            MainButton.IsEnabled = SecondButton.IsEnabled = CloseButton.IsEnabled = DesktopCheck.IsEnabled = AutoPanel.IsEnabled = MaintenanceCheck.IsEnabled = VersionCheck.IsEnabled = !value;
            DeleteSettingsCheck.IsEnabled = !value && !tools.OtherAccount;
        }

        private void Fail(string message)
        {
            ErrorText.Text = message;
            ErrorText.Visibility = Visibility.Visible;
        }

        private void Open(string file, string arguments)
        {
            try { Launch(file, arguments); }
            catch (Win32Exception e) { Fail(e.Message); return; }
            Close();
        }
    }
}
