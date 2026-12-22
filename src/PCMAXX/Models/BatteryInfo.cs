namespace PCMAXX
{
    public sealed class BatteryInfo
    {
        public int Percent = -1;         // Şu anki doluluk; bilinmiyorsa -1
        public bool PluggedIn;
        public long Design, Full;        // Yeniyken ve şimdi alabildiği, mWh
        public int Cycles;               // Bildirmeyen pillerde 0

        // 0 ile 1 arasında; bilinmiyorsa -1. Yeni piller tasarım değerini biraz aşabilir.
        public double Health { get { return Design <= 0 || Full <= 0 ? -1 : Full >= Design ? 1 : (double)Full / Design; } }
    }
}
