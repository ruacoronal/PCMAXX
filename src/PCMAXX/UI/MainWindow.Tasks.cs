using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PCMAXX
{
    // Uzun işler, alttaki sonuç şeridi ve onay penceresi
    public sealed partial class MainWindow
    {
        private readonly ClipPlayer dialogPlayer;
        private TaskCompletionSource<bool> dialogResult;
        private bool working;                  // Yarıda kesilmemesi gereken bir iş sürüyor
        private string dialogClip = "warn";    // Confirm penceresinde oynayacak animasyon

        // İşi bitmiş görünen ama arkada süren Windows komutu
        internal TimeSpan CommandWait = TimeSpan.FromMinutes(30);      // Takılıp kalan bir komut bilgisayarı sonsuza dek açık tutmasın
        internal TimeSpan CommandCheck = TimeSpan.FromSeconds(2);
        private DispatcherTimer commandTimer;                          // null: süren komut yok
        private Stopwatch commandTime;
        private string workTitle, commandTitle;
        private bool commandGuarded;                                   // Süre dolmadı, bilgisayar kapanmamalı

        private void InitializeDialogs()
        {
            Confirm = (title, text, okText) => Ask(dialogClip, title, text, okText, true);
            PickFolder = description =>
            {
                using (System.Windows.Forms.FolderBrowserDialog picker = new System.Windows.Forms.FolderBrowserDialog { Description = description })
                    return picker.ShowDialog() == System.Windows.Forms.DialogResult.OK ? picker.SelectedPath : null;
            };
            PickFile = name =>
            {
                SaveFileDialog picker = new SaveFileDialog { FileName = name, Filter = Lang.T("Web sayfası|*.html"), DefaultExt = ".html" };
                return picker.ShowDialog(this) == true ? picker.FileName : null;
            };
            DialogOk.Click += delegate { CloseDialog(true); };
            DialogCancel.Click += delegate { CloseDialog(false); };
        }

        // İşin sonucu: başlık, ayrıntı, yeniden başlatma gerekiyor mu. icon null ise geçmişe yazılmaz.
        private async Task RunTask(string title, string text, string failure, Func<Tuple<string, string, bool>> work, string icon)
        {
            if (busy) return;
            BeginWork(title);
            try { await RunTaskCore(title, text, failure, work, icon); }
            finally { EndWork(); }
        }

        // İş sürerken bilgisayar kendiliğinden uyumaz, Windows'un kapanması da Program.Protect içinde durdurulur.
        // Kapağın kapanması ya da güç düğmesi engellenemez; iş yarıda kalırsa sonraki açılışta söylenir.
        private void BeginWork(string title)
        {
            working = true;
            workTitle = title;
            settings.BeginWork(title);
            tools.KeepAwake(new WindowInteropHelper(this).Handle, title);
        }

        private void EndWork()
        {
            working = false;
            if (tools.CommandRunning)
            {
                if (commandTimer == null) WatchCommand(workTitle, Stopwatch.StartNew(), true);
                else settings.BeginWork(commandTitle);    // Bu arada yapılan başka iş, işareti kendi adıyla değiştirmişti
                Guard();
                return;
            }
            StopWatching();
            settings.EndWork();
            tools.AllowSleep(new WindowInteropHelper(this).Handle);
        }

        // Komut bitene kadar uyku ve kapanma koruması ile "yarıda kaldı" işareti yerinde kalır.
        private void WatchCommand(string title, Stopwatch time, bool guarded)
        {
            commandTitle = title;
            commandTime = time;
            commandGuarded = guarded;
            settings.BeginWork(title);
            commandTimer = new DispatcherTimer { Interval = CommandCheck };
            commandTimer.Tick += delegate { CheckCommand(); };
            commandTimer.Start();
        }

        private void StopWatching()
        {
            if (commandTimer != null) commandTimer.Stop();
            commandTimer = null;
            commandGuarded = false;
        }

        private void Guard()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (commandGuarded) tools.KeepAwake(handle, commandTitle);
            else tools.AllowSleep(handle);
        }

        private void CheckCommand()
        {
            if (!tools.CommandRunning)
            {
                StopWatching();
                if (working) return;    // Süren işin kendi koruması var
                settings.EndWork();
                Guard();
                LateResult late = tools.LateResult;
                if (ShowLateUpdate(late) || busy) return;
                const int restartNeeded = 3010;
                if (late == null) ShowNotice("warning", Lang.T("Süren kurulum bitti"), Lang.T("Sonucu bilinmiyor. Bilgisayarı yeniden başlatıp denetleyin."));
                else if (late.Code == 0 || late.Code == restartNeeded) ShowNotice("check", Lang.T("Süren kurulum bitti"), Lang.T("Tamamlanması için bilgisayarı yeniden başlatın."));
                else ShowNotice("error", Lang.T("Süren kurulum hata verdi"), Lang.T("Windows'un yanıtı: kod {0}.", late.Code) + " " + Lang.T("Bilgisayarı yeniden başlatıp yeniden deneyin."));
            }
            else if (commandGuarded && commandTime.Elapsed > CommandWait)
            {
                Journal.Write("Windows komutu " + CommandWait.TotalMinutes + " dakikadır bitmedi, bilgisayar artık uyuyabilir ve kapanabilir");
                commandGuarded = false;    // İşaret kalır: iş gerçekten bitmedi
                if (!working) Guard();
            }
        }

        // Süren bir kurulumun üstüne yenisi başlatılmaz.
        private bool WaitsForCommand()
        {
            if (!tools.CommandRunning) return false;
            ShowNotice("warning", Lang.T("Bir kurulum hâlâ sürüyor"), Platform.StillRunningText);
            return true;
        }

        private void ShowInterrupted()
        {
            if (commandTimer != null) return;    // Dil değişti: komut önceki pencereden devralındı
            string title = settings.TakeInterrupted();
            if (title != null)
            {
                string text = Lang.T("{0} bitmeden program ya da bilgisayar kapanmış. Bir cihaz çalışmıyorsa detaylı tarama yapın.", title);
                ShowNotice("warning", Lang.T("Son işlem yarıda kaldı"), text);
                AddHistory("warning", Lang.T("Son işlem yarıda kaldı"), text, true);
            }
            if (!WaitsForCommand()) return;
            WatchCommand(title ?? Lang.T("Sürücü güncelleme"), Stopwatch.StartNew(), true);
            Guard();
        }

        // Beklenmeyen bir hatadan sonra program açık kalır. Süren bir kurulum varsa ona dokunulmaz.
        public void ShowFailure(Exception error)
        {
            if (busy && !working)
            {
                scanning = installing = false;
                dial.Rest();
                SetBusy(false, PrimaryAction.Scan);
            }
            ShowNotice("error", Lang.T("Beklenmeyen bir hata oldu"), error.Message + " " + Lang.T("Ayrıntısı Ayarlar sayfasındaki kayıt dosyasında."));
        }

        private async Task RunTaskCore(string title, string text, string failure, Func<Tuple<string, string, bool>> work, string icon)
        {
            PrimaryAction before = primary;
            waitLabel = Lang.T("Bekleyin");
            SetBusy(true, PrimaryAction.None);
            ShowNotice("settings", title, text);
            TaskBar.Visibility = Visibility.Visible;
            TaskBar.IsIndeterminate = true;
            Turn(TaskIcon, true);

            Tuple<string, string, bool> result;
            bool succeeded = true;
            try { result = await Task.Run(work); }
            catch (Exception e)
            {
                if (!(e is UserException)) Journal.Write(title, e);
                result = Tuple.Create(failure, e.Message, e is CommandStillRunningException && ((CommandStillRunningException)e).SuggestRestart);
                succeeded = false;
            }

            TaskBar.IsIndeterminate = false;
            TaskBar.Visibility = Visibility.Collapsed;
            Turn(TaskIcon, false);
            ShowNotice(succeeded ? "check" : "error", result.Item1, result.Item2);
            if (result.Item3) ShowRestart();
            SetBusy(false, before);
            if (icon != null) AddHistory(icon, result.Item1, result.Item2, !succeeded);
        }

        private void ShowNotice(string icon, string title, string text)
        {
            if (TaskPanel.Visibility != Visibility.Visible)
            {
                TaskPanel.Visibility = Visibility.Visible;
                Motion.Enter(TaskPanel);
            }
            if (!busy) TaskBar.Visibility = Visibility.Collapsed;
            TaskIcon.Source = Icons.Get(icon);
            Motion.Pop(TaskIcon);
            TaskTitle.Text = title;
            TaskText.Text = text;
        }

        private Task<bool> Ask(string clip, string title, string text, string okText, bool cancellable)
        {
            CloseDialog(false);
            bool cautious = cancellable && (clip == "clean" || clip == "warn");    // Silen ve riskli işlerde Enter vazgeçer
            dialogResult = new TaskCompletionSource<bool>();
            dialogPlayer.Play(clip, 0);
            // Arkadaki sayfa buzlu cam gibi bulanıklaşır.
            Scene.Effect = new BlurEffect { Radius = 18, KernelType = KernelType.Gaussian };
            DialogTitle.Text = title;
            DialogText.Text = text;
            DialogOk.Content = okText;
            DialogCancel.Visibility = cancellable ? Visibility.Visible : Visibility.Collapsed;
            Dialog.Visibility = Visibility.Visible;
            Motion.Enter(DialogBox);
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { (cautious ? DialogCancel : DialogOk).Focus(); }));
            return dialogResult.Task;
        }

        private void CloseDialog(bool result)
        {
            TaskCompletionSource<bool> pending = dialogResult;
            if (pending == null) return;
            dialogResult = null;
            dialogPlayer.Stop();
            Scene.Effect = null;
            Dialog.Visibility = Visibility.Collapsed;
            pending.SetResult(result);
        }
    }
}
