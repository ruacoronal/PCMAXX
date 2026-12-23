using System;
using System.Security.Principal;

namespace PCMAXX.Tests
{
    // Programın hesabı, oturumu açan kullanıcınınki mi
    public static class AccountTests
    {
        private static readonly SecurityIdentifier mine = new SecurityIdentifier("S-1-5-21-1-2-3-1001"), other = new SecurityIdentifier("S-1-5-21-1-2-3-1002");

        private static AccountMatch Compare(string session, SecurityIdentifier found, SecurityIdentifier current, SecurityIdentifier signedIn = null)
        {
            return WindowsMachine.CompareAccounts(session, @"PC\ayse", current, name => found, () => signedIn);
        }

        [Test]
        public static void An_unreadable_account_is_never_taken_for_the_same()
        {
            Check.Equal(AccountMatch.Same, Compare(@"pc\AYSE", null, mine), "ad aynıysa kimliği aranmaz");
            Check.Equal(AccountMatch.Same, Compare(@"ETKI\ayse", mine, mine), "başka yazılmış aynı hesap");
            Check.Equal(AccountMatch.Other, Compare(@"PC\ali", other, mine));
            Check.Equal(AccountMatch.Unknown, Compare("", null, mine), "oturumda kullanıcı yok");
            Check.Equal(AccountMatch.Unknown, Compare(@"PC\ali", null, mine), "hesap bulunamadı");
            Check.Equal(AccountMatch.Same, Compare(@"AzureAD\uzunbirkullaniciadi", null, mine, mine), "20 karakterde kesilmiş ad, kimliğiyle tanınır");
            Check.Equal(AccountMatch.Other, Compare(@"AzureAD\uzunbirkullaniciadi", null, mine, other), "kimliği başka");
            Check.Equal(AccountMatch.Unknown, Compare(@"PC\ali", other, null), "kendi kimliği okunamadı");
        }

        [Test]
        public static void An_unknown_account_counts_as_another_one()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                SystemTools tools = new SystemTools(fake.Platform);
                Check.That(!tools.OtherAccount && !tools.AccountUnknown, "aynı hesap");
                fake.Machine.Account = AccountMatch.Other;
                Check.That(tools.OtherAccount && !tools.AccountUnknown, "başka hesap");
                fake.Machine.Account = AccountMatch.Unknown;
                Check.That(tools.OtherAccount && tools.AccountUnknown, "bilinmiyor");
            }
        }
    }
}
