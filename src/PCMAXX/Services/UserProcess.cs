using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace PCMAXX
{
    // Yönetici izniyle çalışırken bir programı masaüstünün sahibi olan kullanıcı olarak başlatır.
    public static class UserProcess
    {
        // Masaüstü kullanıcısının izni alınamazsa null döner, program açılamazsa Win32Exception verir.
        public static Process Start(string file, string arguments, string folder, bool hidden)
        {
            const uint queryLimited = 0x1000, duplicate = 0x2, access = 0x18B, suspended = 0x4;    // Birincil belirteç için gereken haklar
            const int impersonation = 2, primary = 1, useShow = 1;
            IntPtr process = IntPtr.Zero, token = IntPtr.Zero, copy = IntPtr.Zero;
            NativeMethods.ProcessInformation created = new NativeMethods.ProcessInformation();
            try
            {
                uint id;
                NativeMethods.GetWindowThreadProcessId(NativeMethods.GetShellWindow(), out id);
                process = id == 0 ? IntPtr.Zero : NativeMethods.OpenProcess(queryLimited, false, id);
                if (process == IntPtr.Zero || !NativeMethods.OpenProcessToken(process, duplicate, out token)
                    || !NativeMethods.DuplicateTokenEx(token, access, IntPtr.Zero, impersonation, primary, out copy)) return null;

                NativeMethods.StartupInfo start = new NativeMethods.StartupInfo { Size = Marshal.SizeOf(typeof(NativeMethods.StartupInfo)), Flags = hidden ? useShow : 0 };    // Show = 0: gizli
                if (!NativeMethods.CreateProcessWithTokenW(copy, 0, file, new StringBuilder("\"" + file + "\" " + arguments), suspended, IntPtr.Zero, folder, ref start, out created)) throw new Win32Exception();
                // Askıda başlar: hemen bitip numarası kaybolmadan önce yakalanır. Handle okunmazsa çıkış kodu sonradan alınamaz.
                Process started = Process.GetProcessById((int)created.ProcessId);
                GC.KeepAlive(started.Handle);
                NativeMethods.ResumeThread(created.Thread);
                return started;
            }
            finally
            {
                foreach (IntPtr handle in new[] { process, token, copy, created.Thread, created.Process }.Where(h => h != IntPtr.Zero)) NativeMethods.CloseHandle(handle);
            }
        }
    }
}
