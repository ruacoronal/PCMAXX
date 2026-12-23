using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace PCMAXX
{
    // Bir dosyanın Microsoft'un geçerli imzasını taşıyıp taşımadığı
    public static class Signature
    {
        public static bool IsMicrosoft(string file)
        {
            if (!IsValid(file)) return false;
            try
            {
                using (X509Certificate2 signer = new X509Certificate2(X509Certificate.CreateFromSignedFile(file)))
                    return signer.Subject.Contains("O=Microsoft Corporation,");
            }
            catch (CryptographicException) { return false; }
        }

        // İmza dosyanın içinde olmalı, bozulmamış olmalı ve güvenilen bir köke bağlanmalı.
        private static bool IsValid(string file)
        {
            const uint noInterface = 2, fileChoice = 1, verify = 1, close = 2, cacheOnly = 0x1000;
            Guid action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            NativeMethods.TrustFile target = new NativeMethods.TrustFile { Size = Marshal.SizeOf(typeof(NativeMethods.TrustFile)), Path = file };
            IntPtr memory = Marshal.AllocHGlobal(target.Size);
            try
            {
                Marshal.StructureToPtr(target, memory, false);
                NativeMethods.TrustData data = new NativeMethods.TrustData
                {
                    Size = Marshal.SizeOf(typeof(NativeMethods.TrustData)), Interface = noInterface, Choice = fileChoice, File = memory, State = verify, Flags = cacheOnly
                };
                IntPtr none = new IntPtr(-1);
                int result = NativeMethods.WinVerifyTrust(none, ref action, ref data);
                data.State = close;
                NativeMethods.WinVerifyTrust(none, ref action, ref data);
                return result == 0;
            }
            finally
            {
                Marshal.DestroyStructure(memory, typeof(NativeMethods.TrustFile));
                Marshal.FreeHGlobal(memory);
            }
        }
    }
}
