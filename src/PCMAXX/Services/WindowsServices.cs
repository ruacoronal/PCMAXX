using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ServiceProcess;
using Microsoft.Win32;

namespace PCMAXX
{
    public sealed class WindowsServices : IServices
    {
        private const string ServiceKey = @"SYSTEM\CurrentControlSet\Services\", DefaultMemory = @"SOFTWARE\PCMAXX.KapatilanHizmetler";
        private readonly RegistryHive hive;
        private readonly string memory;
        internal Action<RegistryKey> Flush = key => key.Flush();

        public WindowsServices() : this(RegistryHive.LocalMachine, DefaultMemory) { }
        internal WindowsServices(RegistryHive hive, string memory) { this.hive = hive; this.memory = memory; }

        public List<ServiceEntry> All()
        {
            List<ServiceEntry> services = new List<ServiceEntry>();
            foreach (ServiceController service in ServiceController.GetServices())
                using (service)
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(ServiceKey + service.ServiceName))
                {
                    object start = key == null ? null : key.GetValue("Start");
                    if (!(start is int)) continue;
                    services.Add(new ServiceEntry
                    {
                        Name = service.ServiceName, Title = service.DisplayName, Command = key.GetValue("ImagePath") as string ?? "",
                        Start = (int)start == 2 ? (Equals(key.GetValue("DelayedAutostart"), 1) ? ServiceStart.Delayed : ServiceStart.Automatic) : (int)start == 3 ? ServiceStart.Manual : ServiceStart.Disabled
                    });
                }
            return services;
        }

        // Çalışan hizmet durdurulmaz; yalnızca bir sonraki açılışta ne olacağı değişir.
        public void SetStart(string name, ServiceStart start)
        {
            const uint connect = 1, change = 2, keep = 0xFFFFFFFF, delayedStart = 3;
            uint type = start == ServiceStart.Manual ? 3u : start == ServiceStart.Disabled ? 4u : 2u;
            IntPtr manager = NativeMethods.OpenSCManager(null, null, connect), service = IntPtr.Zero;
            try
            {
                if (manager == IntPtr.Zero) throw new Win32Exception();
                service = NativeMethods.OpenService(manager, name, change);
                if (service == IntPtr.Zero || !NativeMethods.ChangeServiceConfig(service, keep, type, keep, null, null, IntPtr.Zero, null, null, null, null)) throw new Win32Exception();
                int delayed = start == ServiceStart.Delayed ? 1 : 0;
                if (type == 2 && !NativeMethods.ChangeServiceConfig2(service, delayedStart, ref delayed)) throw new Win32Exception();
            }
            catch (Win32Exception e)
            {
                Journal.Write("Hizmet değiştirilemedi: " + name, e);
                throw new UserException(Lang.T("Windows bu hizmeti değiştirmedi.") + " " + e.Message);
            }
            finally
            {
                if (service != IntPtr.Zero) NativeMethods.CloseServiceHandle(service);
                if (manager != IntPtr.Zero) NativeMethods.CloseServiceHandle(manager);
            }
        }

        public ServiceStart? Remembered(string name)
        {
            using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (RegistryKey key = root.OpenSubKey(memory))
            {
                ServiceStart start;
                string text = key == null ? null : key.GetValue(name) as string;
                return Enum.TryParse(text, out start) && Enum.IsDefined(typeof(ServiceStart), start) ? start : (ServiceStart?)null;
            }
        }

        public void Remember(string name, ServiceStart? start)
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                {
                    bool empty;
                    using (RegistryKey key = root.CreateSubKey(memory))
                    {
                        if (start == null) key.DeleteValue(name, false);
                        else
                        {
                            key.SetValue(name, start.Value.ToString());
                            Flush(key);    // Windows kaydı saniyeler sonra diske yazar; hizmet değişip elektrik kesilirse eski türü kaybolurdu
                        }
                        empty = key.ValueCount == 0;
                    }
                    if (empty) root.DeleteSubKey(memory, false);
                }
            }
            catch (UnauthorizedAccessException) { throw new UserException(Lang.T("Bu işlem için programı yönetici olarak açın.")); }
        }

        public bool IsStopped(string name) { return Status(name) == ServiceControllerStatus.Stopped; }
        public bool IsRunning(string name) { return Status(name) == ServiceControllerStatus.Running; }

        public List<string> RunningDependents(string name)
        {
            using (ServiceController service = new ServiceController(name))
            {
                List<string> names = new List<string>();
                foreach (ServiceController dependent in service.DependentServices)
                    using (dependent)
                        if (dependent.Status == ServiceControllerStatus.Running) names.Add(dependent.ServiceName);
                return names;
            }
        }

        public void Stop(string name, TimeSpan limit)
        {
            using (ServiceController service = new ServiceController(name))
            {
                service.Stop();
                service.WaitForStatus(ServiceControllerStatus.Stopped, limit);
            }
        }

        public void Start(string name, TimeSpan limit)
        {
            using (ServiceController service = new ServiceController(name))
            {
                service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(5));
                service.Start();
                service.WaitForStatus(ServiceControllerStatus.Running, limit);
            }
        }

        private static ServiceControllerStatus Status(string name)
        {
            using (ServiceController service = new ServiceController(name)) return service.Status;
        }
    }
}
