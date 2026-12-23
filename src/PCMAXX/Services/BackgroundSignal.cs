using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace PCMAXX
{
    // Penceresi olmayan arka plan taramasına "kapan" demenin yolu. Süreç numarası adın parçasıdır:
    // pencereli bir kopyanın böyle bir olayı olmadığı için yanlışlıkla kapatılamaz.
    public sealed class BackgroundSignal : IDisposable
    {
        private readonly EventWaitHandle handle;    // Oluşturulamazsa null; tarama o zaman kendi süresinde kapanır
        private RegisteredWaitHandle waiting;

        public BackgroundSignal(int process)
        {
            // Kurulumu kaldıran, başka bir hesabın yöneticisi de olabilir.
            EventWaitHandleSecurity rights = new EventWaitHandleSecurity();
            rights.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), EventWaitHandleRights.Modify | EventWaitHandleRights.Synchronize, AccessControlType.Allow));
            using (WindowsIdentity current = WindowsIdentity.GetCurrent())
                rights.AddAccessRule(new EventWaitHandleAccessRule(current.User, EventWaitHandleRights.FullControl, AccessControlType.Allow));
            bool created;
            try { handle = new EventWaitHandle(false, EventResetMode.ManualReset, Name(process), out created, rights); }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
            catch (WaitHandleCannotBeOpenedException) { }
        }

        private static string Name(int process) { return @"Global\PCMAXX-Arkaplan-" + process; }

        public bool Wanted { get { return handle != null && handle.WaitOne(0); } }

        // İstenirse action'ı arka plandaki bir iş parçacığında çağırır.
        public void WhenWanted(Action action)
        {
            if (handle != null) waiting = ThreadPool.RegisterWaitForSingleObject(handle, delegate { action(); }, null, Timeout.Infinite, true);
        }

        public void StopWaiting()
        {
            if (waiting != null) waiting.Unregister(null);
            waiting = null;
        }

        // O süreç bir arka plan taraması değilse false döner.
        public static bool Ask(int process)
        {
            try
            {
                EventWaitHandle found;
                if (!EventWaitHandle.TryOpenExisting(Name(process), EventWaitHandleRights.Modify, out found)) return false;
                using (found) return found.Set();
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }

        public void Dispose()
        {
            StopWaiting();
            if (handle != null) handle.Dispose();
        }
    }
}
