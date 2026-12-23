using System;

namespace PCMAXX
{
    // İletisi kullanıcıya olduğu gibi gösterilen, beklenen bir hata
    public class UserException : Exception
    {
        public UserException(string message) : base(message) { }
    }

    // Sistemi değiştiren bir Windows komutu süresinde bitmedi ve arkada sürüyor. Sıradaki işler durmalı,
    // bilgisayar yeniden başlatılmalı.
    public sealed class CommandStillRunningException : UserException
    {
        public CommandStillRunningException(string message) : base(message) { }
    }

    // Kurulu PCMAXX açık; dosyası değiştirilemez ve silinemez.
    public sealed class ProgramOpenException : UserException
    {
        public ProgramOpenException() : base(Lang.T("Kurulu PCMAXX açık. Kapatıp yeniden deneyin.")) { }
    }
}
