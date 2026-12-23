using System;

namespace PCMAXX
{
    // İletisi kullanıcıya olduğu gibi gösterilen, beklenen bir hata
    public class UserException : Exception
    {
        public UserException(string message) : base(message) { }
    }

    // Sistemi değiştiren bir Windows komutu süresinde bitmedi ve arkada sürüyor. Sıradaki işler durmalı.
    public sealed class CommandStillRunningException : UserException
    {
        // Takılan sürücü işi yeniden başlatınca çözülür; süren bir program kurulumu ise beklenmelidir.
        public readonly bool SuggestRestart;

        public CommandStillRunningException(string message, bool suggestRestart = true) : base(message) { SuggestRestart = suggestRestart; }
    }

    // Kurulu PCMAXX açık; dosyası değiştirilemez ve silinemez.
    public sealed class ProgramOpenException : UserException
    {
        public ProgramOpenException() : base(Lang.T("Kurulu PCMAXX açık. Kapatıp yeniden deneyin.")) { }
    }
}
