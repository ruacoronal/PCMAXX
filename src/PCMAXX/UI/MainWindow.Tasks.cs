using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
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
        private string dialogClip = "warn";    // Confirm penceresinde oynayacak animasyon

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
            catch (Exception e) { result = Tuple.Create(failure, e.Message, false); succeeded = false; }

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
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { DialogOk.Focus(); }));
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
