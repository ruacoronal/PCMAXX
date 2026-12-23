using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace PCMAXX
{
    public sealed partial class MainWindow : Window
    {
        public Func<string, string, string, Task<bool>> Confirm;    // başlık, metin, onay düğmesi
        public Func<string, string> PickFolder;                     // açıklama -> seçilen klasör
        public Func<string, string> PickFile;                       // önerilen ad -> seçilen yol
        public bool Busy { get { return busy; } }
        internal bool Working { get { return working || commandGuarded; } }    // Bilgisayar kapatılmamalı

        internal Action Reboot;
        internal string StartPage;    // Bildirimden açıldıysa istenen sayfa

        private readonly Engine engine;
        private readonly SystemTools tools;
        private readonly SystemMonitor monitor;
        private readonly Settings settings;
        private readonly bool elevated;
        private readonly Dial dial;
        private readonly Dictionary<RadioButton, FrameworkElement> pages;
        private Inventory inventory = new Inventory();
        private HardwareInfo hardwareInfo = new HardwareInfo();
        private bool busy;
        private bool rebootNeeded, closeAnyway;

        public MainWindow(Engine engine, SystemTools tools, SystemMonitor monitor, Settings settings, bool elevated)
        {
            this.engine = engine;
            this.tools = tools;
            this.monitor = monitor;
            this.settings = settings;
            this.elevated = elevated;
            InitializeComponent();
            Height = Math.Min(Height, SystemParameters.WorkArea.Height);
            Width = Math.Min(Width, SystemParameters.WorkArea.Width);
            TaskbarItemInfo = new TaskbarItemInfo();
            Icons.AddTo(Resources);
            Theme.Apply(Resources, settings);
            dial = new Dial(this);
            stripClip = new ClipPlayer(StripIcon);
            dialogPlayer = new ClipPlayer(DialogIcon);
            junkClip = new ClipPlayer(JunkIcon);
            diskClip = new ClipPlayer(DiskEmptyIcon);
            ApplyMotion();
            dial.Repaint();

            pages = new Dictionary<RadioButton, FrameworkElement>
            {
                { NavHome, HomePage }, { NavUpdates, UpdatesPage }, { NavDrivers, DriversPage }, { NavBackup, BackupPage },
                { NavProblems, ProblemsPage }, { NavCleaner, CleanerPage }, { NavApps, AppsPage }, { NavDisk, DiskPage },
                { NavPerformance, PerformancePage }, { NavSystem, SystemPage }, { NavNetwork, NetworkPage }, { NavHistory, HistoryPage }, { NavSettings, SettingsPage }
            };
            foreach (RadioButton nav in pages.Keys)
            {
                RadioButton target = nav;
                nav.Checked += delegate { ShowPage(target); target.BringIntoView(); };
                Motion.GrowOnHover(nav, (FrameworkElement)((Panel)nav.Content).Children[0], 1.18);
            }

            InitializeFrame();
            InitializeDialogs();
            InitializeHome();
            InitializeUpdates();
            InitializeDrivers();
            InitializeBackup();
            InitializeRepair();
            InitializeCleaner();
            InitializeDuplicates();
            InitializeApps();
            InitializeDefaults();
            InitializeDisk();
            InitializePerformance();
            InitializeAppUpdates();
            InitializeSystem();
            InitializeNetwork();
            InitializeHistory();
            InitializeSettings();
            InitializeSetup();
            InitializePalette();

            Loaded += async delegate
            {
                Task hardware = ShowHardware();
                ShowInterrupted();
                if (tools.FirmwarePending && !rebootNeeded) ShowRestart();    // Program kapanıp açılmış, bilgisayar yeniden başlatılmamış
                if (settings.CheckVersion) CheckVersion(false);
                // Bildirimden gelindiyse taramayla genel bakışa dönülmez; güncelleme listesi ise ancak taramayla dolar.
                if (StartPage != null && StartPage != "Home" && StartPage != "Updates") { ShowIdle(); OpenPage(StartPage); }
                else if (settings.ScanAtStart || StartPage != null)
                {
                    await Scan(false);
                    if (StartPage == "Updates") OpenPage(StartPage);
                }
                else ShowIdle();
                await hardware;
            };
            Closing += KeepOpenWhileBusy;
            Closed += delegate
            {
                if (diskCancel != null) diskCancel.Cancel();
                if (duplicateCancel != null) duplicateCancel.Cancel();
                if (speedCancel != null) speedCancel.Cancel();
                if (networkCancel != null) networkCancel.Cancel();
                StopWatching();    // Komut sürüyorsa işareti kalır; sonraki açılış kaldığı yerden bekler
            };
            UpdateControls();
        }

        // Başlık çubuğu ve kenar çubuğundaki düğmeler
        private void InitializeFrame()
        {
            MinimizeButton.Click += delegate { WindowState = WindowState.Minimized; };
            CloseButton.Click += delegate { Close(); };
            MaximizeButton.Click += delegate { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
            StateChanged += delegate
            {
                bool maximized = WindowState == WindowState.Maximized;
                // Kaplanmış pencere ekranın dışına taşar; taşan kısım kadar içeri alınır.
                Root.Margin = new Thickness(maximized ? 7 : 0);
                MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
            };
            RestartButton.Click += async delegate { await Restart(); };
            ElevatePanel.Visibility = elevated ? Visibility.Collapsed : Visibility.Visible;
            Reboot = () => Start("shutdown.exe", "/r /t 5");
            AccountPanel.Visibility = tools.OtherAccount ? Visibility.Visible : Visibility.Collapsed;
            if (tools.AccountUnknown) AccountText.Text = Lang.T("Oturumu açan hesap anlaşılamadı. Yanlış kişinin dosyalarına dokunmamak için kişisel dosyalara ve ayarlara bakan yerler kapalı.");
            ElevateButton.Click += delegate { if (!busy && Program.Elevate()) Close(); };
        }

        // Adı koddan kurulan öğeler için
        private T Find<T>(string name) where T : class
        {
            T element = FindName(name) as T;
            if (element == null) throw new InvalidOperationException("MainWindow.xaml içinde " + name + " yok.");
            return element;
        }

        private void ShowPage(RadioButton nav)
        {
            foreach (KeyValuePair<RadioButton, FrameworkElement> page in pages)
                page.Value.Visibility = page.Key == nav ? Visibility.Visible : Visibility.Collapsed;
            Motion.Enter(pages[nav]);
            if (!busy) TaskPanel.Visibility = Visibility.Collapsed;
            if (nav == NavUpdates) EnterRows(UpdateList);
            if (nav == NavProblems) EnterRows(ProblemList);
        }

        // Satırları sırayla belirginleştirir. Satırlar yerleşimden sonra oluşur.
        private void EnterRows(ItemsControl list)
        {
            if (!Motion.Enabled) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                for (int i = 0; i < list.Items.Count; i++)
                {
                    UIElement row = list.ItemContainerGenerator.ContainerFromIndex(i) as UIElement;
                    if (row != null) Motion.Enter(row, 40 * Math.Min(i, 10));
                }
            }));
        }

        private void Show(string title, string text)
        {
            if (Headline.Text != title) Motion.Enter(HomeTexts);
            Headline.Text = title;
            Detail.Text = text;
        }

        private static void Turn(FrameworkElement icon, bool on)
        {
            RotateTransform turn = icon.RenderTransform as RotateTransform;
            if (turn == null || turn.IsFrozen) icon.RenderTransform = turn = new RotateTransform();
            if (on) Motion.Loop(turn, RotateTransform.AngleProperty, 0, 360, 2, false);
            else Motion.Stop(turn, RotateTransform.AngleProperty);
        }

        private async Task ShowHardware()
        {
            HardwareInfo info;
            try { info = await Task.Run(() => engine.ReadHardware()); }
            catch (Exception) { info = new HardwareInfo(); }    // Kartlarda "Okunamadı" yazar
            hardwareInfo = info;
            SetHardware("HardwareSystem", info.System);
            SetHardware("HardwareProcessor", info.Processor);
            SetHardware("HardwareGraphics", info.Graphics);
            SetHardware("HardwareMemory", info.Memory);
        }

        private void SetHardware(string name, string value)
        {
            TextBlock text = Find<TextBlock>(name);
            text.Text = value;
            text.ToolTip = value;
            Motion.Enter(text);
        }

        // "bugün 14:30" gibi
        private static string Ago(DateTime date)
        {
            int days = (DateTime.Today - date.Date).Days;
            string time = date.ToString("HH:mm", Lang.Culture);
            return days <= 0 ? Lang.T("bugün {0}", time) : days == 1 ? Lang.T("dün {0}", time) : date.ToString("d MMMM", Lang.Culture);
        }

        private static bool Contains(string value, string text)
        {
            return Format.Contains(value, text);
        }

        // Listedeki satır düğmelerinin tıklanmasını satırın verisiyle iletir.
        private static void OnRowClick<T>(ItemsControl list, Action<T, Button> action) where T : class
        {
            list.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((sender, e) =>
            {
                Button button = e.OriginalSource as Button;
                T item = button == null ? null : button.DataContext as T;
                if (item != null) action(item, button);
            }));
        }

        private void ShowRestart()
        {
            rebootNeeded = true;
            RestartPanel.Visibility = Visibility.Visible;
            Motion.Enter(RestartPanel);
        }

        private async Task Restart()
        {
            if (busy || await LacksPower()) return;
            bool running = tools.CommandRunning;
            dialogClip = running ? "warn" : "work";
            string text = (running ? Platform.StillRunningText + "\n\n" : "") + Lang.T("Açık işlerinizi kaydedin.");
            if (!await Confirm(Lang.T("Bilgisayar yeniden başlatılsın mı?"), text, Lang.T("Yeniden başlat"))) return;
            if (await LacksPower()) return;    // Fiş, soru açıkken çekilmiş olabilir
            if (commandGuarded)    // Uyarıyı okuyup yine de istedi; koruma kendi isteğini durdurmasın
            {
                commandGuarded = false;
                Guard();
            }
            Reboot();
        }

        // Aygıt yazılımı yeniden başlatırken yazılır; pil o sırada biterse bilgisayar bir daha açılmayabilir.
        private async Task<bool> LacksPower()
        {
            if (!tools.FirmwarePending || !tools.OnBattery) return false;
            await AskForPower(Lang.T("Aygıt yazılımı yeniden başlatırken kurulacak. Pil biterse bilgisayar bir daha açılmayabilir."));
            return true;
        }

        private void Start(string file, string arguments)
        {
            try { using (Process.Start(Path.GetFullPath(Path.Combine(Environment.SystemDirectory, file)), arguments)) { } }
            catch (Win32Exception e)
            {
                NavHome.IsChecked = true;
                Show(Lang.T("Açılamadı"), e.Message);
            }
        }

        private void SetBusy(bool value, PrimaryAction next)
        {
            busy = value;
            primary = next;
            TaskbarItemInfo.ProgressState = value ? TaskbarItemProgressState.Indeterminate : TaskbarItemProgressState.None;
            UpdateControls();
        }

        // Düğmelerin ve yazıların o anki duruma uyması için her değişiklikten sonra çağrılır.
        private void UpdateControls()
        {
            int recommended = Recommended, chosen = updates.Count(u => u.Selectable && u.Recommended && u.Selected);
            int selected = updates.Count(u => u.Selectable && u.Selected);

            ChoosePrimary();    // Seçim listeden değiştikçe ana düğmenin işi de değişir

            string note = showPercent ? Format.Percent((int)Math.Round(dial.Gauge.Value * 100))
                : primary == PrimaryAction.Update ? Lang.T("{0} sürücü", selected)
                : primary == PrimaryAction.OpenList ? Lang.T("Seçili sürücü yok")
                : primary == PrimaryAction.Open ? nextStep.Title
                : primary == PrimaryAction.Scan ? Lang.T("Hızlı tarama") : dialNote;
            dial.SetText(PrimaryLabel(), note, primary != PrimaryAction.None);
            PrimaryButton.IsHitTestVisible = PrimaryButton.Focusable = primary != PrimaryAction.None;
            PrimaryButton.IsEnabled = primary == PrimaryAction.Update ? elevated : primary != PrimaryAction.Stop || !stopRequested;
            PrimaryButton.ToolTip = primary == PrimaryAction.Update ? ElevationHint : null;
            StripStop.IsEnabled = !stopRequested;

            foreach (UpdateItem item in updates) item.CanInstall = !busy && elevated && item.Selectable;

            UpdateList.IsHitTestVisible = !busy;
            SelectAllCheck.Visibility = updates.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            SelectAllCheck.IsEnabled = !busy && (recommended > 0 || selected > 0);
            SelectAllCheck.IsChecked = selected == 0 ? false : selected == chosen && chosen == recommended ? true : (bool?)null;
            UpdateButton.Content = selected == 0 ? Lang.T("Seçilenleri güncelle") : Lang.T("Seçilen {0} sürücüyü güncelle", selected);
            UpdateButton.IsEnabled = !busy && elevated && selected > 0;
            UpdateButton.ToolTip = ElevationHint;
            RestorePointCheck.IsEnabled = !busy;
            LanguageChoices.IsEnabled = ResetButton.IsEnabled = !busy;    // İkisi de pencereyi yenileyebilir
            RestartPanel.IsEnabled = !busy && rebootNeeded;
            UpdatePageControls();
        }

        private void UpdatePageControls()
        {
            UpdateBackupControls();
            UpdateRepairControls();
            UpdateCleanerControls();
            UpdateDuplicateControls();
            UpdateDriverControls();
            UpdateAppControls();
            UpdateSetupControls();
            UpdateAccountControls();
            UpdateDiskControls();
            UpdatePerformanceControls();
            UpdateSystemControls();
            UpdateNetworkControls();
            UpdateSelfControls();
            UpdateMaintenanceControls();
            UpdateHome();
        }

        // Yönetici izni başka bir hesapla verildiyse kişisel dosyalara ve ayarlara bakan yerler kapanır:
        // o hesabın dosyalarını gösterir, kullanıcınınkileri göstermezlerdi.
        private void UpdateAccountControls()
        {
            if (!tools.OtherAccount) return;
            string hint = tools.AccountUnknown ? Lang.T("Oturumu açan hesap anlaşılamadığı için kapalı.") : Lang.T("Yönetici izni başka bir hesapla verildiği için kapalı.");
            foreach (FrameworkElement part in new FrameworkElement[] { TabLarge, TabDuplicates, TabDefaults, ScheduleChoices, NoticeChoices, MaintenanceSwitch, MaintenanceChoices, CardLarge })
            {
                part.IsEnabled = false;
                part.ToolTip = hint;
                ToolTipService.SetShowOnDisabled(part, true);
            }
        }

        // Yönetici olmadan kapalı kalan düğmelerin açıklaması
        private string ElevationHint
        {
            get { return elevated ? null : Lang.T("Bu işlem için programı yönetici olarak açın."); }
        }

        private async void KeepOpenWhileBusy(object sender, CancelEventArgs e)
        {
            // Tarama yarıda kesilebilir; kurulum, yedek ve yükleme kesilmemeli.
            if (!busy || scanning)
            {
                if (!commandGuarded || closeAnyway) return;
                e.Cancel = true;
                dialogClip = "warn";
                if (!await Confirm(Lang.T("Program kapatılsın mı?"), Platform.StillRunningText + "\n\n" + Lang.T("Program kapanırsa bilgisayarın uyuması ve kapanması engellenmez."), Lang.T("Kapat"))) return;
                closeAnyway = true;
                await Dispatcher.BeginInvoke(new Action(Close));    // Kapanma sorusu sürerken Close çağrılamaz
                return;
            }
            e.Cancel = true;
            await Ask("work", Lang.T("İşlem sürüyor"), Lang.T("Sürücüler zarar görmesin diye program iş bitmeden kapatılamaz."), Lang.T("Tamam"), false);
        }
    }
}
