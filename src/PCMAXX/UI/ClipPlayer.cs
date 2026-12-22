using System;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PCMAXX
{
    public sealed class ClipPlayer
    {
        private readonly Image target;
        private readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000 / Clips.FramesPerSecond) };
        private readonly Stopwatch clock = new Stopwatch();
        private BitmapSource[] frames;
        private string name;
        private int times;

        public ClipPlayer(Image target)
        {
            this.target = target;
            timer.Tick += delegate { Show(); };
        }

        // times 0 ise durdurulana kadar yineler, değilse o kadar oynayıp ilk karede kalır.
        public async void Play(string clip, int times)
        {
            this.times = times;
            if (name == clip && timer.IsEnabled) return;
            Stop();
            name = clip;
            target.Source = Clips.Still(clip);
            if (!Motion.Enabled) return;
            BitmapSource[] loaded = await Clips.Load(clip);
            if (name != clip || timer.IsEnabled) return;    // Beklerken başka klibe geçildi
            frames = loaded;
            clock.Restart();
            timer.Start();
        }

        public void Stop()
        {
            timer.Stop();
            name = null;
            frames = null;
        }

        private void Show()
        {
            int index = (int)(clock.Elapsed.TotalSeconds * Clips.FramesPerSecond);
            if (times > 0 && index >= times * frames.Length)
            {
                target.Source = frames[0];
                timer.Stop();
                frames = null;
                return;
            }
            if (target.IsVisible) target.Source = frames[index % frames.Length];
        }
    }
}
