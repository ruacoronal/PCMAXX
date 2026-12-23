using System;
using System.Windows.Threading;

namespace PCMAXX
{
    // Arka plandaki programın bildirimi ne zaman göstereceğine ve ne zaman kapanacağına karar verir.
    public sealed class NoticeHost
    {
        private static readonly TimeSpan Patience = TimeSpan.FromHours(1), Snooze = TimeSpan.FromHours(1);

        public Func<NoticeWindow> Create;
        public Func<bool> CanShow;          // Tam ekranda oyun ya da film varken ve ekran kilitliyken false
        public Func<bool> CloseWanted;      // Kurulum arka plandaki kopyanın kapanmasını istedi
        public Func<DateTime> Now = () => DateTime.Now;
        public Action<string> Open;         // Seçilen sayfayla programı açar
        public Action Mute;
        public Action Quit;

        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        private NoticeWindow window;        // null: gösterilmeyi bekliyor
        private DateTime due, since;        // Gösterileceği an; o andan beri uygun zaman bekleniyor
        private bool ended;

        public void Start()
        {
            due = since = Now();
            timer.Tick += delegate { Check(); };
            timer.Start();
            Check();
        }

        internal NoticeWindow Shown { get { return window; } }

        internal void Check()
        {
            if (ended) return;
            if (CloseWanted()) { End(); return; }
            if (window != null || Now() < due) return;
            if (!CanShow())
            {
                if (Now() - since > Patience) End();    // Geçmişte zaten yazıyor; eskimiş bir bildirim gösterilmez
                return;
            }
            window = Create();
            window.Closed += delegate { OnClosed(); };
            window.Show();
        }

        private void OnClosed()
        {
            NoticeWindow closed = window;
            window = null;
            if (ended) return;
            if (closed.Answer == NoticeAnswer.Later)
            {
                due = since = Now() + Snooze;
                return;
            }
            if (closed.Answer == NoticeAnswer.Opened) Open(closed.Page);
            else if (closed.Answer == NoticeAnswer.Muted) Mute();
            End();
        }

        private void End()
        {
            if (ended) return;
            ended = true;
            timer.Stop();
            if (window != null) window.Close();
            Quit();
        }
    }
}
