namespace PCMAXX
{
    // GitHub'daki bir PCMAXX sürümü
    public sealed class Release
    {
        public string Version;
        public string Url;       // İndirilecek zip; güvenle indirilebilecek bir dosya yoksa null
        public string Sha256;    // Zip'in GitHub'ın bildirdiği özeti, küçük harfle
        public long Size;

        public bool CanInstall { get { return Url != null; } }
    }
}
