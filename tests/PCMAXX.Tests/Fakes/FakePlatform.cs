using System;
using System.Collections.Generic;
using System.Linq;

namespace PCMAXX.Tests
{
    // Gerçek Windows'un yerine geçer: komut çalıştırmaz, hizmet durdurmaz, görev kurmaz, beklemez.
    public sealed class FakePlatform : IDisposable
    {
        public readonly FakeCommands Commands = new FakeCommands();
        public readonly FakeServices Services = new FakeServices();
        public readonly FakeTasks Tasks = new FakeTasks();
        public readonly FakeMachine Machine = new FakeMachine();
        public readonly FakeClock Clock = new FakeClock();
        public readonly FakeRecords Records = new FakeRecords();
        public readonly FakeDisks Disks = new FakeDisks();
        public readonly FakeNetwork Network = new FakeNetwork();
        public readonly TestFolder Disk = new TestFolder();
        public readonly Platform Platform;

        public FakePlatform()
        {
            Platform = new Platform
            {
                Commands = Commands, Services = Services, Tasks = Tasks, Machine = Machine, Clock = Clock, Records = Records, Disks = Disks, Network = Network, DriverLog = new DriverLog(Disk.At(DriverLog.FileName)),
                Folders = new Folders
                {
                    Profile = Disk.At("Kullanıcı"), Local = Disk.At(@"Kullanıcı\Local"), Roaming = Disk.At(@"Kullanıcı\Roaming"), Temp = Disk.At(@"Kullanıcı\Temp"),
                    Windows = Disk.At("Windows"), Common = Disk.At("ProgramData"), Programs = Disk.At("Programs"), Programs64 = Disk.At("Programs64"), Drive = Disk.Path + "\\",
                    Users = Disk.At("Kullanıcı"), Personal = new[] { Disk.At(@"Kullanıcı\Documents"), Disk.At(@"Kullanıcı\Desktop"), Disk.At(@"Veri\Belgelerim") }
                }
            };
        }

        // Arayüz testleri diske bakmaz; bırakılan klasör kalmasın
        public static FakePlatform WithoutDisk()
        {
            FakePlatform fake = new FakePlatform();
            fake.Dispose();
            return fake;
        }

        public void Dispose() { Disk.Dispose(); }
    }

    // Yalnızca beklenen komutları, beklenen sırayla kabul eder. Başkası testi düşürür.
    public sealed class FakeCommands : ICommands
    {
        private readonly Queue<Tuple<string, int, string, Action>> expected = new Queue<Tuple<string, int, string, Action>>();
        private string unexpected;

        public FakeCommands Expect(string command, int code = 0, string output = "", Action effect = null)
        {
            expected.Enqueue(Tuple.Create(command, code, output, effect));
            return this;
        }

        public bool StillRunning { get; set; }
        public LateResult Late { get; set; }

        // Sistemi değiştiren komutlar Change ile çalışmalıdır; Run süre dolunca onları yarıda keserdi.
        private static readonly string[] changing = { "/add-driver", "/delete-driver", "/enable-device", "/disable-device", "/restart-device", "/remove-device", "/scan-devices", "/flushdns", "/O", "--accept-package-agreements", "/renew", "reset" };

        public int Run(string program, string arguments, TimeSpan limit, out string output) { return Next(program, arguments, false, out output); }
        public int Change(string program, string arguments, TimeSpan limit, out string output, bool asUser = false) { return Next((asUser ? "kullanıcı: " : "") + program, arguments, true, out output); }

        private int Next(string program, string arguments, bool change, out string output)
        {
            string command = program.Replace(".exe", "") + " " + arguments;
            if (arguments.Split(' ').Any(changing.Contains) != change)
            {
                unexpected = unexpected ?? command + (change ? " (Change ile)" : " (Run ile)");
                throw new CheckException("Yanlış yöntem: " + command);
            }
            if (expected.Count == 0 || expected.Peek().Item1 != command)
            {
                unexpected = unexpected ?? command;    // Kod hatayı yakalasa bile Done testi düşürür
                throw new CheckException("Beklenmeyen komut: " + command);
            }
            Tuple<string, int, string, Action> next = expected.Dequeue();
            if (next.Item4 != null) next.Item4();
            output = next.Item3;
            return next.Item2;
        }

        // Sıradaki komut süresinde bitmez.
        public FakeCommands Hang(string command)
        {
            return Expect(command, 0, "", delegate { StillRunning = true; throw new CommandStillRunningException("hâlâ sürüyor"); });
        }

        public void Done()
        {
            Check.That(unexpected == null, "Beklenmeyen komut: " + unexpected);
            Check.That(expected.Count == 0, "Çalışmayan komut: " + (expected.Count == 0 ? "" : expected.Peek().Item1));
        }
    }

    public sealed class FakeServices : IServices
    {
        public readonly List<string> Calls = new List<string>();
        public readonly HashSet<string> Running = new HashSet<string>();
        public readonly Dictionary<string, string[]> Dependents = new Dictionary<string, string[]>();
        public string WillNotStop, WillNotStart, Missing;

        public readonly List<ServiceEntry> Entries = new List<ServiceEntry>();
        public readonly Dictionary<string, ServiceStart> Memory = new Dictionary<string, ServiceStart>();
        public Action OnSetStart, OnRemember;    // Hata ya da ani kapanma

        public List<ServiceEntry> All() { return Entries; }
        public ServiceStart? Remembered(string name) { return Memory.ContainsKey(name) ? Memory[name] : (ServiceStart?)null; }

        public void SetStart(string name, ServiceStart start)
        {
            if (OnSetStart != null) OnSetStart();
            Calls.Add(name + " " + start);
            Entries.Single(e => e.Name == name).Start = start;
        }

        public void Remember(string name, ServiceStart? start)
        {
            if (OnRemember != null) OnRemember();
            Calls.Add(name + " sakla " + start);
            if (start == null) Memory.Remove(name); else Memory[name] = start.Value;
        }

        public FakeServices Start(params string[] names) { Running.UnionWith(names); return this; }

        public bool IsStopped(string name)
        {
            if (name == Missing) throw new InvalidOperationException(name);
            return !Running.Contains(name);
        }

        public bool IsRunning(string name) { return Running.Contains(name); }

        public List<string> RunningDependents(string name)
        {
            return Dependents.ContainsKey(name) ? Dependents[name].Where(Running.Contains).ToList() : new List<string>();
        }

        public void Stop(string name, TimeSpan limit)
        {
            Calls.Add("dur " + name);
            foreach (string dependent in RunningDependents(name)) Running.Remove(dependent);
            Running.Remove(name);
            if (name == WillNotStop) throw new System.ServiceProcess.TimeoutException();
        }

        public void Start(string name, TimeSpan limit)
        {
            Calls.Add("başla " + name);
            if (name == WillNotStart) throw new InvalidOperationException(name);
            Running.Add(name);
        }
    }

    public sealed class FakeTasks : ITasks
    {
        public readonly Dictionary<string, string> Registered = new Dictionary<string, string>();
        public readonly List<TaskEntry> Entries = new List<TaskEntry>();
        public bool Fails;
        public List<TaskEntry> All() { return Entries; }

        public void SetEnabled(string path, bool enabled)
        {
            if (Fails) throw new UserException("Windows zamanlanmış görevi değiştirmedi.");
            Entries.Single(e => e.Path == path).Enabled = enabled;
        }

        public void Register(string name, string xml) { if (Fails) throw new UserException("Windows zamanlanmış görevi oluşturmadı."); Registered[name] = xml; }
        public void Delete(string name) { Registered.Remove(name); }
    }

    public sealed class FakeMachine : IMachine
    {
        public readonly List<string> Awake = new List<string>();
        public readonly Dictionary<string, Queue<uint?>> Problems = new Dictionary<string, Queue<uint?>>();    // Sırayla okunur, sonuncusu kalır
        public readonly HashSet<string> Used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> Store = new Dictionary<string, string>();

        public FakeMachine() { Build = 26100; }

        public int Build { get; set; }
        public bool RestartPending { get; set; }
        public bool OnBattery { get; set; }
        public bool FullScreen { get; set; }
        public bool CanNotify { get { return !FullScreen; } }
        public bool Elevated { get; set; }
        public string WingetPath { get; set; }
        public AccountMatch Account { get; set; }
        public bool FirmwarePending { get; set; }
        public void SetFirmwarePending() { FirmwarePending = true; }

        public void Device(string id, params uint?[] problems) { Problems[id] = new Queue<uint?>(problems); }

        public uint? DeviceProblem(string deviceId)
        {
            Queue<uint?> states;
            if (deviceId == null || !Problems.TryGetValue(deviceId, out states)) return 0;
            return states.Count > 1 ? states.Dequeue() : states.Peek();
        }

        public HashSet<string> PackagesInUse() { return Used; }
        public string StoreFolder(string inf) { return Store.ContainsKey(inf) ? Store[inf] : null; }
        public void KeepAwake(IntPtr window, string reason) { Awake.Add("uyanık: " + reason); }
        public void AllowSleep(IntPtr window) { Awake.Add("serbest"); }
    }

    public sealed class FakeClock : IClock
    {
        public FakeClock() { Now = DateTime.Now; }
        public DateTime Now { get; set; }
        public Action OnSleep;
        public void Sleep(int milliseconds) { Now = Now.AddMilliseconds(milliseconds); if (OnSleep != null) OnSleep(); }
    }

    // Sorguya sınıf adıyla, günlüğe adıyla yanıt verir. Bilinmeyen sorgu boş döner, gerçekte olduğu gibi.
    public sealed class FakeRecords : IRecords
    {
        public readonly Dictionary<string, List<Record>> Classes = new Dictionary<string, List<Record>>();
        public readonly Dictionary<string, List<LoggedEvent>> Logs = new Dictionary<string, List<LoggedEvent>>();
        public bool LogsFail;
        public int Reads;                  // Okunan günlük sayısı

        // Alanlar: "Ad", değer, "Ad", değer...
        public void Add(string name, params object[] fields)
        {
            Record record = new Record();
            for (int i = 0; i < fields.Length; i += 2) record[(string)fields[i]] = fields[i + 1];
            if (!Classes.ContainsKey(name)) Classes[name] = new List<Record>();
            Classes[name].Add(record);
        }

        public void Log(string log, string provider, int id, DateTime time, params string[] fields)
        {
            LoggedEvent item = new LoggedEvent { Provider = provider, Id = id, Time = time };
            for (int i = 0; i < fields.Length; i += 2) item.Data[fields[i]] = fields[i + 1];
            if (!Logs.ContainsKey(log)) Logs[log] = new List<LoggedEvent>();
            Logs[log].Add(item);
        }

        public List<Record> Query(string scope, string query)
        {
            string name = query.Substring(query.IndexOf(" FROM ", StringComparison.Ordinal) + 6).Split(' ')[0];
            return Classes.ContainsKey(name) ? Classes[name] : new List<Record>();
        }

        public List<LoggedEvent> Events(string log, string filter, int most)
        {
            Reads++;
            if (LogsFail) throw new UserException("Windows olay günlüğü okunamadı.");
            return Logs.ContainsKey(log) ? Logs[log].OrderByDescending(e => e.Time).Take(most).ToList() : new List<LoggedEvent>();
        }
    }

    public sealed class FakeDisks : IDisks
    {
        public readonly Dictionary<int, byte[]> Health = new Dictionary<int, byte[]>();
        public long Free = 100L << 30;
        public byte[] NvmeHealth(int disk) { return Health.ContainsKey(disk) ? Health[disk] : null; }
        public long FreeSpace(string folder) { return Free; }
    }

    // Ağa çıkmaz; her isteği Calls'a yazar.
    public sealed class FakeNetwork : INetwork
    {
        public readonly List<string> Calls = new List<string>();
        public List<string> Routers = new List<string> { "192.168.1.1" }, Servers = new List<string> { "192.168.1.1" };
        public double? RouterTime = 2, InternetTime = 12;
        public Func<string, double?> Dns = server => 10;
        public bool? Web = true;
        public Action OnCall;
        public List<Connection> Open = new List<Connection>();

        private void Log(string call) { Calls.Add(call); if (OnCall != null) OnCall(); }
        public List<string> Gateways() { return Routers; }
        public List<string> DnsServers() { return Servers; }
        public double? Ping(string address) { Log("ping " + address); return RouterTime; }
        public double? Connect(string address, int port) { Log("bağlan " + address + ":" + port); return InternetTime; }
        public double? AskDns(string server, string name) { Log("dns " + server); return Dns(server); }
        public bool? OpensWeb(string url, string expected) { Log("web " + url); return Web; }
        public List<Connection> Connections() { return Open; }
        public string Proxy { get; set; }
        public double? Down = 12500000, Up = 2500000;

        public double? Speed(bool upload, long most, TimeSpan limit, Action<double> onRate, System.Threading.CancellationToken cancel)
        {
            Log((upload ? "yükle " : "indir ") + most / 1000000);
            cancel.ThrowIfCancellationRequested();
            double? rate = upload ? Up : Down;
            if (rate != null) onRate(rate.Value / 2);
            return rate;
        }
    }
}
