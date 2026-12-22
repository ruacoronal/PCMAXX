using System;

namespace PCMAXX
{
    // Kullanıcıya olduğu gibi gösterilebilecek hata.
    public sealed class UserException : Exception
    {
        public UserException(string message) : base(message) { }
    }
}
