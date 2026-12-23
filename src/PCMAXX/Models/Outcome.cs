namespace PCMAXX
{
    // Biten bir onarımın kullanıcıya anlatılan sonucu
    public sealed class Outcome
    {
        public readonly string Text;
        public readonly bool Reboot;    // Ancak yeniden başlatınca tamamlanır

        public Outcome(string text, bool reboot = false)
        {
            Text = text;
            Reboot = reboot;
        }
    }
}
