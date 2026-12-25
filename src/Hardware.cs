using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace OkCapoApp
{
    // Tutto quello che si legge dal PC. Qui non si scrive niente, tranne la frequenza degli schermi.
    // Regola: se una lettura non riesce si lancia un errore o si torna "non so", mai un valore che sembra buono.

    public static class Wmi
    {
        public static List<Dictionary<string, object>> Ask(string scope, string query, int seconds)
        {
            var l = new List<Dictionary<string, object>>(); var limit = TimeSpan.FromSeconds(seconds);
            var s = new ManagementScope(scope, new ConnectionOptions { Timeout = limit });
            using (var q = new ManagementObjectSearcher(s, new ObjectQuery(query), new System.Management.EnumerationOptions { Timeout = limit, ReturnImmediately = true, Rewindable = false }))
            using (var c = q.Get())
                foreach (ManagementBaseObject o in c)
                    using (o) { var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase); foreach (PropertyData p in o.Properties) d[p.Name] = p.Value; l.Add(d); }
            return l;
        }
        public static long Num(this Dictionary<string, object> d, string name) { object v; return d.TryGetValue(name, out v) && v != null ? Convert.ToInt64(v, CultureInfo.InvariantCulture) : -1; }
        public static string Str(this Dictionary<string, object> d, string name) { object v; return d.TryGetValue(name, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture).Trim() : ""; }
    }

    // Le caratteristiche del PC. Le cose lente si leggono solo quando qualcuno le chiede, una volta sola.
    public class Pc
    {
        public static readonly string SystemDrive = Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\');
        public int Build, Ubr, Threads; public string Edition = "", Version = "", Cpu = "";
        public bool Battery, Laptop, KindSure, Virtual, AllInOne, Managed, Remote; public long Ram;
        readonly Lazy<List<Card>> cards = new Lazy<List<Card>>(Gpu.Cards); readonly Lazy<List<Screen>> screens = new Lazy<List<Screen>>(Displays.All);
        readonly Lazy<List<Disk>> disks = new Lazy<List<Disk>>(Disk.All); readonly Lazy<List<Stick>> sticks = new Lazy<List<Stick>>(Stick.All); readonly Lazy<List<Game>> games = new Lazy<List<Game>>(Game.All);
        readonly Lazy<List<StartupItem>> startup = new Lazy<List<StartupItem>>(StartupItem.All); public readonly Dictionary<string, CleanResult> Junk = new Dictionary<string, CleanResult>();
        public List<Card> Cards { get { return cards.Value; } }
        public List<Screen> Screens { get { return screens.Value; } }
        public List<Disk> Disks { get { return disks.Value; } }
        public List<Stick> Sticks { get { return sticks.Value; } }
        public List<StartupItem> Startup { get { return startup.Value; } }
        public List<Game> Games { get { return games.Value; } }
        public bool Win11 { get { return Build >= 22000; } }
        public int RamGb { get { return (int)Math.Round(Ram / 1073741824.0); } }
        // Senza scheda video dedicata e con poca memoria: qui le rifiniture grafiche pesano davvero.
        public bool Weak { get { try { return RamGb > 0 && RamGb <= 8 && Cards.Count > 0 && Cards.All(c => c.Integrated); } catch (Exception) { return false; } } }

        const string Nt = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        [DllImport("kernel32.dll")] static extern bool GetPhysicallyInstalledSystemMemory(out long kb);
        [StructLayout(LayoutKind.Sequential)] struct PowerStatus { public byte Ac, Flag, Percent, Saver; public int Life, Full; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus s);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("powrprof.dll")] static extern int PowerDeterminePlatformRoleEx(int version);
        static readonly int[] Desk = { 3, 4, 5, 6, 7, 13, 15, 16, 24, 35, 36 }, Lap = { 8, 9, 10, 11, 12, 14, 30, 31, 32 };

        public static Pc Light() { return new Pc(); }
        public Pc()
        {
            int.TryParse(Convert.ToString(Reg.Get("HKLM", Nt, "CurrentBuildNumber")), out Build); Ubr = Reg.Int("HKLM", Nt, "UBR", 0);
            Edition = Convert.ToString(Reg.Get("HKLM", Nt, "EditionID")); Version = Convert.ToString(Reg.Get("HKLM", Nt, "DisplayVersion"));
            Cpu = Regex.Replace(Convert.ToString(Reg.Get("HKLM", @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString")), @"\s+|\((R|TM)\)", m => m.Value.Trim().Length == 0 ? " " : "").Trim();
            Threads = Environment.ProcessorCount; long kb; if (GetPhysicallyInstalledSystemMemory(out kb)) Ram = kb * 1024; else { long tot, free; Native.Memory(out tot, out free); Ram = tot; }
            PowerStatus p; Battery = GetSystemPowerStatus(out p) && p.Flag != 255 && (p.Flag & 128) == 0;
            int lap = Battery ? 1 : 0, desk = Battery ? 0 : 1;
            int role = PowerDeterminePlatformRoleEx(2); if (role == 2 || role == 8) lap++; else if (role == 1 || role == 3) desk++; Remote = GetSystemMetrics(0x1000) != 0;
            try
            {
                var e = Wmi.Ask(@"\\.\root\cimv2", "SELECT ChassisTypes FROM Win32_SystemEnclosure", 6).FirstOrDefault(); var t = e == null ? null : e["ChassisTypes"] as ushort[]; int kind = t == null || t.Length == 0 ? 0 : t[0];
                AllInOne = kind == 13; if (Lap.Contains(kind)) lap++; else if (Desk.Contains(kind)) desk++;
                var c = Wmi.Ask(@"\\.\root\cimv2", "SELECT PCSystemType,Model,PartOfDomain FROM Win32_ComputerSystem", 6).FirstOrDefault();
                if (c != null) { long s = c.Num("PCSystemType"); if (s == 2) lap++; else if (s == 1 || s == 3) desk++; Managed = c.Str("PartOfDomain") == "True"; Virtual = Regex.IsMatch(c.Str("Model"), "Virtual|VMware|KVM|QEMU|Parallels", RegexOptions.IgnoreCase); }
            }
            catch (ManagementException) { } catch (COMException) { }
            Laptop = lap > desk; KindSure = Math.Abs(lap - desk) >= 2;
        }
        [StructLayout(LayoutKind.Sequential)] struct BinInfo { public int Size; public long Bytes, Count; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBinW(string root, ref BinInfo i);
        public static long RecycleBin() { var i = new BinInfo(); i.Size = Marshal.SizeOf(typeof(BinInfo)); return SHQueryRecycleBinW(null, ref i) == 0 ? i.Bytes : 0; }
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        public static TimeSpan Uptime { get { return TimeSpan.FromMilliseconds(GetTickCount64()); } }
    }

    // ---- memoria ----------------------------------------------------------------------
    public class Stick
    {
        public long Size; public int Now, Kind, Form, Rated, Said; public string Where = "", Part = ""; // Said = la velocita scritta nella sigla, anche quando non si sa se e promessa
        public string Channel; // controller e canale, oppure null se la scheda madre non lo dice
        static readonly int[] Ddr4 = { 2133, 2400, 2666, 2800, 2933, 3000, 3200, 3333, 3400, 3466, 3600, 3733, 3800, 4000, 4133, 4266, 4400, 4600, 4800, 5000, 5333 };
        static readonly int[] Ddr5 = { 4000, 4800, 5200, 5600, 6000, 6200, 6400, 6600, 6800, 7000, 7200, 7600, 7800, 8000, 8200, 8400, 8800, 9600 };
        public string KindName { get { switch (Kind) { case 24: return "DDR3"; case 26: return "DDR4"; case 34: return "DDR5"; case 27: case 28: case 29: case 30: case 35: return "LPDDR"; } return ""; } }
        public bool Soldered { get { return KindName == "LPDDR"; } }
        public static List<Stick> All()
        {
            return Wmi.Ask(@"\\.\root\cimv2", "SELECT BankLabel,DeviceLocator,Capacity,ConfiguredClockSpeed,SMBIOSMemoryType,FormFactor,PartNumber FROM Win32_PhysicalMemory", 10).Where(d => d.Num("Capacity") > 0).Select(d =>
            {
                var s = new Stick { Size = d.Num("Capacity"), Now = (int)d.Num("ConfiguredClockSpeed"), Kind = (int)d.Num("SMBIOSMemoryType"), Form = (int)d.Num("FormFactor"), Part = d.Str("PartNumber"), Where = d.Str("BankLabel") + " " + d.Str("DeviceLocator") };
                s.Rated = FromPart(s.Part, s.Kind); s.Said = s.Rated > 0 ? s.Rated : Team(s.Part, s.Kind); var c = Regex.Match(s.Where, @"Controller\s*(\d)", RegexOptions.IgnoreCase); var m = Regex.Match(s.Where, @"CHANNEL[\s_-]*([A-H]|\d)(?![A-Za-z])|DIMM[_ ]?([A-D])\d", RegexOptions.IgnoreCase);
                s.Channel = c.Success || m.Success ? (c.Success ? c.Groups[1].Value : "") + "|" + (m.Success ? (m.Groups[1].Value + m.Groups[2].Value).ToUpperInvariant() : "") : null; return s;
            }).ToList();
        }
        // La velocita scritta sulla scatola si ricava solo dai codici delle marche conosciute. Zero = non la so.
        public static int FromPart(string part, int kind)
        {
            part = (part ?? "").Trim().ToUpperInvariant(); string gen = kind == 26 ? "4" : kind == 34 ? "5" : null; if (gen == null) return 0; int team = Team(part, kind); if (team > 0) return OnlyProfile(team, kind) ? team : 0;
            var m = Regex.Match(part, @"^CM[A-Z0-9]{1,3}\d{1,3}G[XS]" + gen + @"M\d[A-Z](\d{4})[CZ]"); if (!m.Success) m = Regex.Match(part, "^F" + gen + @"-(\d{4})[CJ]"); int v = 0; var old = m.Success || gen != "4" ? Match.Empty : Regex.Match(part, @"^(?:HX4|BL\d{1,2}G)(\d{2})C"); // HyperX e Ballistix
            if (m.Success) v = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            else { m = old.Success ? old : Regex.Match(part, "^KF" + gen + @"(\d{2})[CS]"); if (m.Success) { v = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 100; v = v == 2600 ? 2666 : v == 2900 ? 2933 : v == 3700 ? 3733 : v; } }
            return (gen == "4" ? Ddr4 : Ddr5).Contains(v) ? v : 0;
        }
        // TeamGroup: la sigla dice la velocita, ma e la stessa per i banchi normali e per quelli con il profilo.
        internal static int Team(string part, int kind) { var m = Regex.Match((part ?? "").Trim(), @"^(?:TEAMGROUP-)?(?:UD|SD)([45])-(\d{4})$", RegexOptions.IgnoreCase); if (!m.Success || kind != (m.Groups[1].Value == "4" ? 26 : 34)) return 0; int v = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture); return (kind == 26 ? Ddr4 : Ddr5).Contains(v) ? v : 0; }
        // Velocita che esistono solo con XMP o EXPO acceso. La DDR5 a 6400 si vende anche normale, quindi resta fuori.
        internal static bool OnlyProfile(int v, int kind) { return kind == 26 ? v == 3000 || v >= 3600 : kind == 34 && v >= 6000 && v != 6400; }
        // La velocita di partenza, quella con il profilo spento. Alcune schede madri dichiarano la meta esatta. Zero = non e una di quelle.
        internal static int Start(int now, int kind) { foreach (int x in kind == 26 ? new[] { 2133, 2400, 2666 } : kind == 34 ? new[] { 4800, 5200, 5600 } : new int[0]) if (Math.Abs(now - x) <= 12 || Math.Abs(now * 2 - x) <= 12) return x; return 0; }
    }

    // ---- scheda video ------------------------------------------------------------------
    public class Card
    {
        public string Name = "", Vendor = "", Driver = "", Page, Device; public DateTime? Date; public long Memory, Luid; public bool Integrated, Basic;
        public int Months { get { return Date == null ? -1 : (int)((DateTime.Now - Date.Value).TotalDays / 30.4); } }
        public string Say
        {
            get
            {
                if (Basic) return "Usa il driver base di Windows: va installato quello del produttore.";
                string when = Date == null ? "" : " del " + Date.Value.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("it-IT")), s = "Driver " + Driver + when + ".";
                if (Months > 24) return s + " Ha più di due anni: vale la pena guardare se ce n'è uno più recente e stabile.";
                if (Months > 12) return s + " Ha più di un anno. Se i giochi vanno bene non serve cambiarlo.";
                return s + (Date == null ? " La data non si legge." : " È abbastanza recente.");
            }
        }
    }
    public static partial class Gpu
    {
        const string Class = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        public class Load { public int Percent, Temp; }

        public static List<Card> Cards()
        {
            var present = Wmi.Ask(@"\\.\root\cimv2", "SELECT Name,PNPDeviceID FROM Win32_VideoController", 10).Select(d => d.Str("PNPDeviceID")).Where(x => x.Length > 0).ToList();
            var l = new List<Card>(); List<Chip> chips; try { chips = Chips(); } catch (Exception) { chips = new List<Chip>(); }
            foreach (var id in present)
            {
                string match = id.ToLowerInvariant(), link;
                try { link = Convert.ToString(Reg.Get("HKLM", @"SYSTEM\CurrentControlSet\Enum\" + id, "Driver")); } catch (System.Security.SecurityException) { continue; } catch (UnauthorizedAccessException) { continue; }
                int cut = link.LastIndexOf('\\'); if (cut < 0) continue; string key = Class + link.Substring(cut);
                var c = new Card { Device = id, Name = Convert.ToString(Reg.Get("HKLM", key, "DriverDesc")), Driver = Convert.ToString(Reg.Get("HKLM", key, "DriverVersion")) };
                if (l.Any(x => x.Name == c.Name)) continue;
                c.Basic = Convert.ToString(Reg.Get("HKLM", key, "ProviderName")).Equals("Microsoft", StringComparison.OrdinalIgnoreCase);
                if (match.Contains("ven_10de")) { c.Vendor = "NVIDIA"; c.Page = "https://www.nvidia.com/it-it/drivers/"; if (!c.Basic) c.Driver = Nvidia(c.Driver); }
                else if (match.Contains("ven_1002")) { c.Vendor = "AMD"; c.Page = "https://www.amd.com/it/support"; var r = Convert.ToString(Reg.Get("HKLM", key, "RadeonSoftwareVersion")); if (r.Length > 0) c.Driver = r; }
                else if (match.Contains("ven_8086")) { c.Vendor = "Intel"; c.Page = "https://www.intel.it/content/www/it/it/download-center/home.html"; }
                else continue; // schermi virtuali e programmi di controllo remoto
                var raw = Reg.Get("HKLM", key, "DriverDateData") as byte[]; DateTime day;
                if (raw != null && raw.Length == 8) try { c.Date = DateTime.FromFileTimeUtc(BitConverter.ToInt64(raw, 0)); } catch (ArgumentOutOfRangeException) { }
                if (c.Date == null && DateTime.TryParseExact(Convert.ToString(Reg.Get("HKLM", key, "DriverDate")), "M-d-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) c.Date = day;
                object mem = Reg.Get("HKLM", key, "HardwareInformation.qwMemorySize"); if (mem is long) c.Memory = (long)mem;
                var chip = chips.FirstOrDefault(x => x.Name == c.Name); if (chip != null) { c.Integrated = chip.Integrated; c.Luid = chip.Luid; } else c.Integrated = c.Vendor == "Intel" && c.Name.IndexOf("Arc", StringComparison.Ordinal) < 0 || c.Vendor == "AMD" && Regex.IsMatch(c.Name, @"Graphics$") && c.Memory < 3L << 30;
                l.Add(c);
            }
            return l;
        }
        // 32.0.16.1088 -> 610.88
        public static string Nvidia(string v)
        {
            var p = (v ?? "").Split('.'); if (p.Length != 4) return v; var s = p[2] + p[3].PadLeft(4, '0'); return s.Length < 5 ? v : s.Substring(s.Length - 5, 3) + "." + s.Substring(s.Length - 2);
        }

        // Quale scheda e integrata lo dice DXCore (Windows 10 2004 o piu nuovo).
        public class Chip { public string Name; public bool Integrated; public long Luid; }
        [DllImport("dxcore.dll")] static extern int DXCoreCreateAdapterFactory(ref Guid iid, out IntPtr f);
        static T Method<T>(IntPtr o, int i) where T : class { return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), i * IntPtr.Size), typeof(T)) as T; }
        delegate int MakeList(IntPtr self, uint n, ref Guid attr, ref Guid iid, out IntPtr list); delegate uint ListCount(IntPtr self); delegate int ListGet(IntPtr self, uint i, ref Guid iid, out IntPtr a); delegate int Prop(IntPtr self, uint prop, IntPtr size, IntPtr buf);
        public static List<Chip> Chips()
        {
            Guid fac = new Guid("78ee5945-c36e-4b13-a669-005dd11c0f06"), lst = new Guid("526c7776-40e9-459b-b711-f32ad76dfc28"), ada = new Guid("f0db4c7f-fe5a-42a2-bd62-f2a6cf6fc83e"), d11 = new Guid("8c47866b-7583-450d-f0f0-6bada895af4b");
            var l = new List<Chip>(); IntPtr f, li, a; if (DXCoreCreateAdapterFactory(ref fac, out f) != 0) return l;
            try
            {
                if (Method<MakeList>(f, 3)(f, 1, ref d11, ref lst, out li) != 0) return l; var b = Marshal.AllocHGlobal(1024);
                try
                {
                    uint n = Method<ListCount>(li, 4)(li);
                    for (uint i = 0; i < n; i++)
                    {
                        if (Method<ListGet>(li, 3)(li, i, ref ada, out a) != 0) continue;
                        try
                        {
                            var get = Method<Prop>(a, 6); Func<uint, int, bool> read = (p, size) => { for (int z = 0; z < 1024; z++) Marshal.WriteByte(b, z, 0); return get(a, p, new IntPtr(size), b) == 0; };
                            if (!read(11, 1) || Marshal.ReadByte(b) == 0) continue; var c = new Chip();
                            if (read(2, 512)) { var raw = new byte[512]; Marshal.Copy(b, raw, 0, 512); c.Name = Encoding.UTF8.GetString(raw, 0, Math.Max(0, Array.IndexOf(raw, (byte)0))); }
                            if (read(0, 8)) c.Luid = Marshal.ReadInt64(b); if (read(12, 1)) c.Integrated = Marshal.ReadByte(b) != 0; l.Add(c);
                        }
                        finally { Marshal.Release(a); }
                    }
                }
                finally { Marshal.FreeHGlobal(b); Marshal.Release(li); }
            }
            finally { Marshal.Release(f); }
            return l;
        }

        // Temperatura e ventole di qualunque marca, come fa Gestione attivita.
        [StructLayout(LayoutKind.Sequential)] struct Enum2 { public uint N; public IntPtr P; }
        [StructLayout(LayoutKind.Sequential)] struct Query { public uint H, Type; public IntPtr Data; public uint Size; }
        [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref Enum2 e);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref Query q);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint h);
        public class Heat { public long Luid; public double Temp, Max, Warn; public bool SchedulingCan, SchedulingOn, SchedulingKnown; }
        public static List<Heat> Heats()
        {
            var l = new List<Heat>(); var e = new Enum2(); if (D3DKMTEnumAdapters2(ref e) != 0 || e.N == 0) return l;
            e.P = Marshal.AllocHGlobal((int)e.N * 20 + 64); var b = Marshal.AllocHGlobal(256);
            try
            {
                if (D3DKMTEnumAdapters2(ref e) != 0) return l;
                for (int i = 0; i < e.N; i++)
                {
                    uint h = (uint)Marshal.ReadInt32(e.P, i * 20);
                    try
                    {
                        Func<uint, int, bool> ask = (type, size) => { for (int z = 0; z < 256; z++) Marshal.WriteByte(b, z, 0); var q = new Query { H = h, Type = type, Data = b, Size = (uint)size }; return D3DKMTQueryAdapterInfo(ref q) == 0; };
                        if (!ask(62, 64)) continue; // le schede finte non rispondono
                        var x = new Heat { Luid = Marshal.ReadInt64(e.P, i * 20 + 4), Temp = Marshal.ReadInt32(b, 56) / 10.0 };
                        if (ask(63, 40)) { x.Max = Marshal.ReadInt32(b, 28) / 10.0; x.Warn = Marshal.ReadInt32(b, 32) / 10.0; }
                        if (ask(70, 4)) { int v = Marshal.ReadInt32(b); x.SchedulingKnown = true; x.SchedulingCan = (v & 1) != 0; x.SchedulingOn = (v & 2) != 0; }
                        l.Add(x);
                    }
                    finally { D3DKMTCloseAdapter(ref h); }
                }
            }
            finally { Marshal.FreeHGlobal(b); Marshal.FreeHGlobal(e.P); }
            return l;
        }

        // Quanto lavora adesso la scheda video. Con NVIDIA lo dice il suo driver, con le altre i contatori di Windows.
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlInit_v2();
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr h);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetTemperature(IntPtr h, int sensor, out uint t);
        [StructLayout(LayoutKind.Sequential)] struct Use { public uint Gpu, Memory; }
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetUtilizationRates(IntPtr h, out Use u);
        [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong Total, Free, Used; }
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetMemoryInfo(IntPtr h, out Mem m);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr h, out ulong r);
        // Quanto e piena la memoria della scheda video e se sta rallentando per il caldo. -1 = non si sa.
        // Con NVIDIA lo dice il suo driver, con le altre Windows: niente pezzi di AMD o Intel caricati qui dentro.
        public static void Strain(out int full, out int hot)
        {
            full = hot = -1; lock (once) { Ready(); Tight = Held = -1; if (way == 2) { try { Windows(out full, out hot); } catch (Exception) { full = hot = -1; } return; } if (way != 1) return; try { Mem m; if (nvmlDeviceGetMemoryInfo(card, out m) == 0 && m.Total > 0) full = (int)(m.Used * 100 / m.Total); ulong r; if (nvmlDeviceGetCurrentClocksThrottleReasons(card, out r) == 0) { int tight, held; Reasons(r, out hot, out tight, out held); Tight = tight; Held = held; } } catch (EntryPointNotFoundException) { } }
        }
        [StructLayout(LayoutKind.Sequential)] struct Bar1 { public ulong Total, Free, Used; }
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetBAR1MemoryInfo(IntPtr h, out Bar1 m);
        // La finestra della scheda NVIDIA verso il processore, in byte. 0 = non si sa.
        public static long Bar() { lock (once) { Ready(); if (way != 1) return 0; try { Bar1 b; return nvmlDeviceGetBAR1MemoryInfo(card, out b) == 0 && b.Total < 1UL << 40 ? (long)b.Total : 0; } catch (EntryPointNotFoundException) { return 0; } } }
        // Con quale scheda disegna il gioco: 1 = integrata, 0 = dedicata, -1 = non si sa. Conta solo se lavora davvero.
        public static int Side(ICollection<int> game) { long id = Draws(Counters.Engines(), game); var c = id == 0 ? null : Chips().FirstOrDefault(x => x.Luid == id); return c == null ? -1 : c.Integrated ? 1 : 0; }
        // La scheda che fa il grosso del disegno per questi programmi; 0 = nessuna lavora abbastanza.
        internal static long Draws(IEnumerable<KeyValuePair<string, double>> engines, ICollection<int> game)
        {
            var top = engines.Select(e => new { M = Regex.Match(e.Key, @"^pid_(\d+)_luid_0x([0-9A-Fa-f]{8})_0x([0-9A-Fa-f]{8})_.*engtype_3D$", RegexOptions.IgnoreCase), e.Value }).Where(e => e.M.Success && game.Contains(int.Parse(e.M.Groups[1].Value, CultureInfo.InvariantCulture)))
                .GroupBy(e => (long)(ulong.Parse(e.M.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture) << 32 | ulong.Parse(e.M.Groups[3].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture))).Select(g => new { g.Key, Sum = g.Sum(x => x.Value) }).OrderByDescending(g => g.Sum).FirstOrDefault(); return top == null || top.Sum < 15 ? 0 : top.Key;
        }
        public static volatile int Tight = -1; // 1 = la scheda e ferma al suo limite di corrente. Lo dice solo NVIDIA
        // La scheda da guardare: quella vera con piu memoria. Le integrate usano la memoria del PC, e li "piena" non vuol dire niente.
        class Main { public long Luid, Size; } static Main main; static DateTime sought;
        static Main Biggest()
        {
            if (main != null || sought != default(DateTime) && Math.Abs((DateTime.UtcNow - sought).TotalMinutes) < 5) return main; sought = DateTime.UtcNow; var chips = Chips(); var e = new Enum2(); if (D3DKMTEnumAdapters2(ref e) != 0 || e.N == 0) return null; e.P = Marshal.AllocHGlobal((int)e.N * 20 + 64); var b = Marshal.AllocHGlobal(64);
            try
            {
                if (D3DKMTEnumAdapters2(ref e) != 0) return null;
                for (int i = 0; i < e.N; i++)
                {
                    uint h = (uint)Marshal.ReadInt32(e.P, i * 20); long id = Marshal.ReadInt64(e.P, i * 20 + 4);
                    try { for (int z = 0; z < 64; z += 8) Marshal.WriteInt64(b, z, 0); var q = new Query { H = h, Type = 3, Data = b, Size = 24 }; if (!chips.Any(c => c.Luid == id && !c.Integrated) || D3DKMTQueryAdapterInfo(ref q) != 0) continue; long size = Marshal.ReadInt64(b); if (size >= 1L << 30 && (main == null || size > main.Size)) main = new Main { Luid = id, Size = size }; }
                    finally { D3DKMTCloseAdapter(ref h); }
                }
            }
            finally { Marshal.FreeHGlobal(b); Marshal.FreeHGlobal(e.P); }
            return main;
        }
        static void Windows(out int full, out int hot)
        {
            full = hot = -1; var m = Biggest(); if (m == null) return;
            string name = "luid_0x" + ((uint)(m.Luid >> 32)).ToString("X8", CultureInfo.InvariantCulture) + "_0x" + ((uint)m.Luid).ToString("X8", CultureInfo.InvariantCulture) + "_"; var used = Counters.Memory().Where(x => x.Key.StartsWith(name, StringComparison.OrdinalIgnoreCase)).Select(x => x.Value).ToList(); if (used.Count == 0) { main = null; return; } // la scheda ha cambiato numero (driver nuovo, portatile): si ricerca tra poco
            full = (int)Math.Min(100, used.Max() * 100 / m.Size);
            hot = Hot(Heats().FirstOrDefault(x => x.Luid == m.Luid));
        }
        // Il driver dice da che temperatura la scheda comincia a rallentare. Se non lo dice, o dice un numero assurdo, non si sa.
        internal static int Hot(Heat h) { return h == null || h.Warn < 60 || h.Warn > 125 || h.Temp < 15 || h.Temp > 130 ? -1 : h.Temp >= h.Warn ? 1 : 0; }
#if PROVA
        internal static void Way(int w) { lock (once) { way = w; } } // le prove guardano questa scheda come se non fosse NVIDIA
#endif
        static void Ready() { if (way != 0) return; way = 2; try { if (nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out card) == 0) { way = 1; var big = Choose(null); if (big != IntPtr.Zero) card = big; } } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } catch (BadImageFormatException) { } }
        static int way; static IntPtr card; static readonly object once = new object();
        public static Load Now()
        {
            lock (once)
            {
                Ready();
                if (way == 1) { Use u; uint t; if (nvmlDeviceGetUtilizationRates(card, out u) == 0) return new Load { Percent = (int)u.Gpu, Temp = nvmlDeviceGetTemperature(card, 0, out t) == 0 ? (int)t : 0 }; way = 2; }
                if (way == 3) return null;
                try
                {
                    var use = Counters.Engines().GroupBy(d => Regex.Match(d.Key, @"luid_\w+?_\w+?_phys_\d+_eng_\d+").Value).Select(g => g.Sum(d => d.Value)).DefaultIfEmpty(0).Max();
                    // Dopo un aggiornamento del driver la scheda cambia numero: quella ricordata non c'e piu e va cercata di nuovo.
                    var warm = Heats(); Main m = null; try { m = Biggest(); } catch (Exception) { } try { if (m != null && !warm.Any(h => h.Luid == m.Luid)) { var old = m; main = null; m = Biggest(); if (m == null) main = m = old; } } catch (Exception) { } var heat = warm.Where(h => h.Temp > 0 && (m == null || h.Luid == m.Luid)).Select(h => h.Temp).DefaultIfEmpty(0).Max(); return new Load { Percent = (int)Math.Min(100, use), Temp = (int)Math.Round(heat) };
                }
                catch (Exception) { way = 3; return null; }
            }
        }
    }

    // I contatori di Windows sulla scheda video, gli stessi di Gestione attivita. Costano meno di un millesimo di secondo:
    // si leggono mentre si gioca, quindi non devono pesare.
    static class Counters
    {
        [DllImport("pdh.dll", CharSet = CharSet.Unicode), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhOpenQueryW(string source, IntPtr user, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhAddEnglishCounterW(IntPtr q, string path, IntPtr user, out IntPtr c);
        [DllImport("pdh.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhCloseQuery(IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhGetFormattedCounterArrayW(IntPtr c, uint form, ref uint size, out uint count, IntPtr buffer);
        const uint Real = 0x8200, Whole = 0x400; const int Item = 24; static readonly object gate = new object();
        static IntPtr query, engines, memory; static bool broken; static DateTime at; static List<KeyValuePair<string, double>> last = new List<KeyValuePair<string, double>>();
        static bool Open()
        {
            if (query != IntPtr.Zero) return true; if (broken) return false; broken = true; IntPtr q; if (PdhOpenQueryW(null, IntPtr.Zero, out q) != 0) return false;
            if (PdhAddEnglishCounterW(q, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out engines) != 0) { PdhCloseQuery(q); return false; } if (PdhAddEnglishCounterW(q, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out memory) != 0) memory = IntPtr.Zero;
            PdhCollectQueryData(q); at = DateTime.UtcNow; query = q; broken = false; return true;
        }
        // Il lavoro e una media tra due letture: se la precedente e troppo vicina si aspetta un attimo, o si ridanno i numeri di prima.
        public static List<KeyValuePair<string, double>> Engines()
        {
            lock (gate)
            {
                bool first = query == IntPtr.Zero; if (!Open()) throw new InvalidOperationException("contatori"); if (first) System.Threading.Thread.Sleep(300); else if (Math.Abs((DateTime.UtcNow - at).TotalMilliseconds) < 250) return last;
                if (PdhCollectQueryData(query) != 0) return last; at = DateTime.UtcNow; return last = Values(engines, Real);
            }
        }
        public static List<KeyValuePair<string, double>> Memory() { lock (gate) { if (!Open() || memory == IntPtr.Zero) return new List<KeyValuePair<string, double>>(); if (Math.Abs((DateTime.UtcNow - at).TotalSeconds) > 5) { PdhCollectQueryData(query); at = DateTime.UtcNow; } return Values(memory, Whole); } }
        static List<KeyValuePair<string, double>> Values(IntPtr c, uint form)
        {
            // Tra la domanda "quanto spazio serve" e la lettura puo aprirsi un programma: in quel caso si riprova.
            var l = new List<KeyValuePair<string, double>>();
            for (int turn = 0; turn < 3; turn++)
            {
                uint size = 0, n; if (unchecked((uint)PdhGetFormattedCounterArrayW(c, form, ref size, out n, IntPtr.Zero)) != 0x800007D2 || size == 0 || size > 16 << 20) return l; size += 4096; var b = Marshal.AllocHGlobal((int)size);
                try
                {
                    int r = PdhGetFormattedCounterArrayW(c, form, ref size, out n, b); if (unchecked((uint)r) == 0x800007D2) continue; if (r != 0) return l;
                    for (int i = 0; i < n; i++) { int at0 = i * Item; if (Marshal.ReadInt32(b, at0 + 8) > 1) continue; long raw = Marshal.ReadInt64(b, at0 + 16); double v = form == Whole ? raw : BitConverter.Int64BitsToDouble(raw); if (v > 0 && !double.IsNaN(v) && !double.IsInfinity(v)) l.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, at0)) ?? "", v)); }
                    return l;
                }
                finally { Marshal.FreeHGlobal(b); }
            }
            return l;
        }
    }

    // ---- schermi -------------------------------------------------------------------------
    public class Screen
    {
        public string Device = "", Name = "", Path; public string Key { get { return string.IsNullOrEmpty(Path) ? Device : Path; } } public int Width, Height, Hz, Best, MaxWidth, MaxHeight; public long Luid; public int Link; public bool Primary;
        public bool Slow { get { return Best - Hz > 5; } }
        public string LinkName { get { switch (Link) { case 5: return "HDMI"; case 10: return "DisplayPort"; case 4: return "DVI"; case 0: return "VGA"; case 11: case int.MinValue: return "interno"; } return ""; } }
        public bool Internal { get { return Link == 11 || Link == int.MinValue || Link == 6; } }
        public bool Unreal { get { return Link >= 15 && Link <= 17; } }
    }
    public static class Displays
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Device { public int cb; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public int Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Mode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName; public ushort Spec, DriverVersion, Size, Extra; public uint Fields; public int X, Y; public uint Orientation, FixedOutput; public short Color, Duplex, YRes, TT, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public ushort LogPixels; public uint Bits, Width, Height, Flags, Hz, I1, I2, I3, I4, I5, I6, I7, I8;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string dev, uint n, ref Device d, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsExW(string dev, int mode, ref Mode d, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string dev, ref Mode d, IntPtr h, uint flags, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string dev, IntPtr d, IntPtr h, uint flags, IntPtr p);
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint np, out uint nm);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint np, IntPtr paths, ref uint nm, IntPtr modes, IntPtr topo);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(IntPtr p);

        static Mode Blank() { var m = new Mode(); m.Size = (ushort)Marshal.SizeOf(typeof(Mode)); return m; }
        static bool Read(string name, int which, out Mode m) { m = Blank(); return EnumDisplaySettingsExW(name, which, ref m, 0); }
        // Solo i modi che il driver dichiara, alla stessa grandezza e agli stessi colori: mai valori inventati.
        static IEnumerable<Mode> Same(string name, Mode now)
        {
            for (int i = 0; ; i++) { var m = Blank(); if (!EnumDisplaySettingsExW(name, i, ref m, 0)) yield break; if (m.Width == now.Width && m.Height == now.Height && m.Bits == now.Bits && (m.Flags & 2) == 0) yield return m; }
        }
        public static List<Screen> All()
        {
            var l = new List<Screen>(); var links = Links();
            for (uint i = 0; ; i++)
            {
                var d = new Device(); d.cb = Marshal.SizeOf(typeof(Device)); if (!EnumDisplayDevicesW(null, i, ref d, 0)) break; if ((d.Flags & 1) == 0) continue;
                Mode now; if (!Read(d.Name, -1, out now)) continue;
                var s = new Screen { Device = d.Name, Width = (int)now.Width, Height = (int)now.Height, Hz = (int)now.Hz, Primary = (d.Flags & 4) != 0, Link = -1 };
                s.Best = Math.Max(s.Hz, Same(d.Name, now).Select(m => (int)m.Hz).DefaultIfEmpty(0).Max()); if (s.Best - s.Hz <= 1) s.Best = s.Hz;
                for (int k = 0; ; k++) { var m = Blank(); if (!EnumDisplaySettingsExW(d.Name, k, ref m, 0)) break; if ((long)m.Width * m.Height > (long)s.MaxWidth * s.MaxHeight) { s.MaxWidth = (int)m.Width; s.MaxHeight = (int)m.Height; } }
                Screen x; if (links.TryGetValue(d.Name, out x)) { s.Name = x.Name; s.Link = x.Link; s.Luid = x.Luid; s.Path = x.Path; } if (s.Name.Length == 0) s.Name = s.Internal ? "Schermo del portatile" : "Schermo " + (l.Count + 1); l.Add(s);
            }
            if (l.Count == 0) throw new Friendly("Windows non mi dice quali schermi sono collegati."); return l;
        }
        static Dictionary<string, Screen> Links()
        {
            var r = new Dictionary<string, Screen>(); uint np, nm; if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return r;
            IntPtr pp = Marshal.AllocHGlobal((int)np * 72 + 72), pm = Marshal.AllocHGlobal((int)nm * 64 + 64), n = Marshal.AllocHGlobal(420);
            try
            {
                if (QueryDisplayConfig(2, ref np, pp, ref nm, pm, IntPtr.Zero) != 0) return r;
                for (int i = 0; i < np; i++)
                {
                    var p = IntPtr.Add(pp, i * 72); long src = Marshal.ReadInt64(p, 0), tgt = Marshal.ReadInt64(p, 20); int srcId = Marshal.ReadInt32(p, 8), tgtId = Marshal.ReadInt32(p, 28);
                    Func<int, int, long, int, bool> ask = (type, size, luid, id) => { for (int z = 0; z < 420; z++) Marshal.WriteByte(n, z, 0); Marshal.WriteInt32(n, 0, type); Marshal.WriteInt32(n, 4, size); Marshal.WriteInt64(n, 8, luid); Marshal.WriteInt32(n, 16, id); return DisplayConfigGetDeviceInfo(n) == 0; };
                    var s = new Screen { Luid = src, Link = Marshal.ReadInt32(p, 36) }; if (ask(2, 420, tgt, tgtId)) { s.Name = (Marshal.PtrToStringUni(IntPtr.Add(n, 36)) ?? "").Trim(); s.Path = Marshal.PtrToStringUni(IntPtr.Add(n, 164)); } if (ask(1, 84, src, srcId)) r[Marshal.PtrToStringUni(IntPtr.Add(n, 20))] = s;
                }
            }
            finally { Marshal.FreeHGlobal(pp); Marshal.FreeHGlobal(pm); Marshal.FreeHGlobal(n); }
            return r;
        }
        static Mode Find(string name, int hz)
        {
            Mode now; if (!Read(name, -1, out now)) throw new Friendly("Questo schermo non risponde più."); var l = Same(name, now).Where(m => Math.Abs((int)m.Hz - hz) <= 1).OrderBy(m => Math.Abs((int)m.Hz - hz)).ThenBy(m => m.FixedOutput == now.FixedOutput ? 0 : 1).ToList();
            if (l.Count == 0) throw new Friendly("Lo schermo non offre più " + hz + " Hz a questa risoluzione."); var x = l[0]; x.Fields = 0x80000 | 0x100000 | 0x40000 | 0x400000;
            // Cambia solo la frequenza. Molti giocano con l'immagine allargata apposta: risoluzione e modo di riempire lo schermo restano i loro.
            x.Width = now.Width; x.Height = now.Height; if (now.FixedOutput != 0) { x.FixedOutput = now.FixedOutput; x.Fields |= 0x20000000; } return x;
        }
        // Windows scrive 143 o 239 per schermi da 144 e 240: alle persone si dice il numero sulla scatola.
        public static int Nice(int hz) { foreach (var n in new[] { 60, 75, 100, 120, 144, 160, 165, 170, 175, 180, 200, 240, 280, 300, 360, 390, 480, 500, 540 }) if (n - hz == 1) return n; return hz; }
        // Il massimo degli Hz a una certa risoluzione, anche personalizzata. 0 = lo schermo non la elenca.
        public static int BestAt(string name, int width, int height)
        {
            int best = 0; for (int i = 0; ; i++) { var m = Blank(); if (!EnumDisplaySettingsExW(name, i, ref m, 0)) return best; if (m.Width == width && m.Height == height && m.Bits == 32 && (m.Flags & 2) == 0) best = Math.Max(best, (int)m.Hz); }
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Wall { public int Size, A, B, C, D, E, F, G, H; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint how);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m, ref Wall w);
        // Su quale schermo sta una finestra.
        public static string Under(IntPtr window) { var m = window == IntPtr.Zero ? IntPtr.Zero : MonitorFromWindow(window, 0); var w = new Wall { Size = Marshal.SizeOf(typeof(Wall)) }; return m != IntPtr.Zero && GetMonitorInfoW(m, ref w) ? w.Device ?? "" : ""; }
        // Lo schermo dove si gioca: quello visto durante l'ultima partita, altrimenti il principale.
        public static Screen ForGame(List<Screen> all, string game) { string d = Store.Pref("schermo-di|" + game, ""); return all.FirstOrDefault(s => s.Device == d) ?? all.FirstOrDefault(s => s.Primary) ?? all.FirstOrDefault(); }
        internal static bool SameShape(string name, int hz) { Mode now; if (!Read(name, -1, out now)) return false; var x = Find(name, hz); return x.Width == now.Width && x.Height == now.Height && (now.FixedOutput == 0 ? (x.Fields & 0x20000000) == 0 : x.FixedOutput == now.FixedOutput); }
        static void Check(int rc) { if (rc != 0) throw new Friendly(rc == 1 ? "Per cambiare questo schermo Windows vuole un riavvio: non l'ho toccato." : "Lo schermo non ha accettato questa frequenza: è rimasto com'era."); }
        // In prova: non viene salvata, quindi dopo un riavvio torna comunque quella di prima.
#if PROVA
        public static Action<string> Finto; // nelle prove gli schermi veri non si toccano
#endif
        public static void Try(string name, int hz)
        {
#if PROVA
            if (Finto != null) { Finto("PROVA " + hz); return; }
#endif
            var m = Find(name, hz); Check(ChangeDisplaySettingsExW(name, ref m, IntPtr.Zero, 2, IntPtr.Zero)); Check(ChangeDisplaySettingsExW(name, ref m, IntPtr.Zero, 0, IntPtr.Zero));
        }
        public static void Revert(string name) {
#if PROVA
            if (Finto != null) { Finto("COM'ERA"); return; }
#endif
            ChangeDisplaySettingsExW(name, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero); }
        static int Saved(string name) { Mode m; if (!Read(name, -2, out m)) throw new Friendly("Questo schermo non risponde più."); return (int)m.Hz; }
        static void Save(string name, int hz) {
#if PROVA
            if (Finto != null) { Finto("SALVA " + hz); return; }
#endif
            var m = Find(name, hz); Check(ChangeDisplaySettingsExW(name, ref m, IntPtr.Zero, 2, IntPtr.Zero)); Check(ChangeDisplaySettingsExW(name, ref m, IntPtr.Zero, 1, IntPtr.Zero)); }

        public static Mod AsMod(Screen s)
        {
            int best = s.Best, now = s.Hz; string name = s.Device;
            return new Mod
            {
                Id = "schermo|" + s.Key, Group = "Schermo", Title = s.Name + " a " + best + " Hz", Info = "Lo schermo mostra più immagini al secondo: i movimenti sono più fluidi. Prima si prova per 15 secondi.",
                Slots = new[] { new Slot { Id = "hz", On = best, Off = now, Get = () => { int v = Saved(name); return Math.Abs(v - best) <= 1 ? best : v; }, Put = v => { if (!(v is int)) throw new Friendly("Frequenza non valida."); Save(name, (int)v); }, Is = v => v is int && Math.Abs((int)v - best) <= 1, Like = (a, b) => a is int && b is int && Math.Abs((int)a - (int)b) <= 1 } }
            };
        }
    }

    // ---- dischi ----------------------------------------------------------------------------
    public class Disk
    {
        public int Number, Bus, Health = 5; public string Name = ""; public bool? Ssd; public long Size;
        public bool Smart; public int Critical, Temp, Spare, SpareMin, Used; public double MediaErrors;
        public bool Usb { get { return Bus == 7; } }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFileW(string n, uint acc, uint share, IntPtr sa, uint disp, uint fl, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(IntPtr h, uint code, byte[] i, int il, byte[] o, int ol, out int ret, IntPtr ov);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        static T Open<T>(string path, Func<IntPtr, T> work, T none) { var h = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == new IntPtr(-1)) return none; try { return work(h); } finally { CloseHandle(h); } }

        public static List<Disk> All()
        {
            var l = Wmi.Ask(@"\\.\root\Microsoft\Windows\Storage", "SELECT DeviceId,FriendlyName,MediaType,BusType,HealthStatus,Size FROM MSFT_PhysicalDisk", 12).Select(d =>
            {
                var x = new Disk { Name = d.Str("FriendlyName"), Bus = (int)d.Num("BusType"), Health = (int)d.Num("HealthStatus"), Size = d.Num("Size") }; int.TryParse(d.Str("DeviceId"), out x.Number);
                long m = d.Num("MediaType"); if (m == 3) x.Ssd = false; else if (m == 4 || m == 5) x.Ssd = true; return x;
            }).ToList();
            foreach (var x in l) { var d = x; Open("\\\\.\\PhysicalDrive" + d.Number, h => { Look(d, h); return 0; }, 0); }
            if (l.Count == 0) throw new Friendly("Windows non mi dice quali dischi ci sono."); return l;
        }
        static void Look(Disk d, IntPtr h)
        {
            int n; var q = new byte[12]; var o = new byte[12]; q[0] = 7;
            if (d.Ssd == null && DeviceIoControl(h, 0x2D1400, q, 12, o, 12, out n, IntPtr.Zero) && n >= 9) d.Ssd = o[8] == 0;
            // Il registro di salute degli NVMe si legge anche senza permessi speciali.
            if (d.Bus != 17) return; var a = new byte[560]; var r = new byte[560]; a[0] = 50; a[8] = 3; a[12] = 2; a[16] = 2; a[24] = 40; BitConverter.GetBytes(512).CopyTo(a, 28);
            if (!DeviceIoControl(h, 0x2D1400, a, a.Length, r, r.Length, out n, IntPtr.Zero) || n < 48 + 176) return; int k = BitConverter.ToUInt16(r, 49) - 273; if (k < -40 || k > 130) return;
            d.Smart = true; d.Critical = r[48]; d.Temp = k; d.Spare = r[51]; d.SpareMin = r[52]; d.Used = r[53]; d.MediaErrors = BitConverter.ToUInt64(r, 48 + 160);
        }
        // Su quale disco sta una lettera ("C:"). -1 = non si capisce.
        public static int NumberOf(string letter)
        {
            return Open("\\\\.\\" + letter, h => { int n; var o = new byte[256]; return DeviceIoControl(h, 0x560000, null, 0, o, 256, out n, IntPtr.Zero) && BitConverter.ToInt32(o, 0) == 1 ? BitConverter.ToInt32(o, 8) : -1; }, -1);
        }
    }

    // ---- batteria (solo portatili) ------------------------------------------------------------
    public static class Battery
    {
        [StructLayout(LayoutKind.Sequential)] struct Iface { public int cb; public Guid g; public int flags; public IntPtr r; }
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SetupDiGetClassDevsW(ref Guid g, IntPtr e, IntPtr w, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr h, IntPtr d, ref Guid g, uint i, ref Iface x);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr h, ref Iface x, IntPtr detail, int size, out int need, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFileW(string n, uint acc, uint share, IntPtr sa, uint disp, uint fl, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(IntPtr h, uint code, byte[] i, int il, byte[] o, int ol, out int ret, IntPtr ov);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        // Quanto tiene ancora rispetto a quando era nuova, in percento. Una voce per batteria leggibile.
        public static List<int> Health()
        {
            var l = new List<int>(); var g = new Guid("72631e54-78A4-11d0-bcf7-00aa00b7b32a"); var set = SetupDiGetClassDevsW(ref g, IntPtr.Zero, IntPtr.Zero, 0x12); if (set == new IntPtr(-1)) return l;
            try
            {
                for (uint i = 0; i < 8; i++)
                {
                    var x = new Iface(); x.cb = Marshal.SizeOf(typeof(Iface)); if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref x)) break;
                    int need; SetupDiGetDeviceInterfaceDetailW(set, ref x, IntPtr.Zero, 0, out need, IntPtr.Zero); if (need <= 8) continue; var d = Marshal.AllocHGlobal(need); string path = null;
                    try { Marshal.WriteInt32(d, 8); if (SetupDiGetDeviceInterfaceDetailW(set, ref x, d, need, out need, IntPtr.Zero)) path = Marshal.PtrToStringUni(IntPtr.Add(d, 4)); } finally { Marshal.FreeHGlobal(d); }
                    if (path == null) continue; var h = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == new IntPtr(-1)) continue;
                    try
                    {
                        int n; var tag = new byte[4]; if (!DeviceIoControl(h, 0x294040, new byte[4], 4, tag, 4, out n, IntPtr.Zero)) continue; var q = new byte[12]; tag.CopyTo(q, 0); var o = new byte[36];
                        if (!DeviceIoControl(h, 0x294044, q, 12, o, 36, out n, IntPtr.Zero) || n < 36) continue; uint caps = BitConverter.ToUInt32(o, 0); long design = BitConverter.ToUInt32(o, 12), full = BitConverter.ToUInt32(o, 16);
                        if ((caps & 0x80000000) == 0 || (caps & 0x60000000) != 0 || design <= 0 || full <= 0 || full == 0xFFFFFFFF) continue; l.Add((int)Math.Min(100, Math.Round(100.0 * full / design)));
                    }
                    finally { CloseHandle(h); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return l;
        }
    }

    // ---- registri di Windows -----------------------------------------------------------------
    public class Event1 { public DateTime When; public int Id; public string Source; public List<string> Data = new List<string>(); public Dictionary<string, string> Named = new Dictionary<string, string>(); }
    public static class Logs
    {
        public static string Days(int d) { return "TimeCreated[timediff(@SystemTime) <= " + (d * 86400000L).ToString(CultureInfo.InvariantCulture) + "]"; }
        public static List<Event1> Read(string log, string filter, int max)
        {
            var l = new List<Event1>(); var q = new EventLogQuery(log, PathType.LogName, filter) { ReverseDirection = true };
            using (var r = new EventLogReader(q))
                for (var e = r.ReadEvent(); e != null && l.Count < max; e = r.ReadEvent())
                    using (e)
                    {
                        var x = new Event1 { When = e.TimeCreated ?? DateTime.MinValue, Id = e.Id, Source = e.ProviderName }; var d = new XmlDocument { XmlResolver = null }; d.LoadXml(Regex.Replace(e.ToXml(), @"[\x00-\x08\x0B\x0C\x0E-\x1F\uFFFE\uFFFF]", " ")); // un carattere non ammesso non deve far perdere tutto il registro
                        foreach (XmlNode n in d.GetElementsByTagName("Data")) { x.Data.Add(n.InnerText); var a = n.Attributes == null ? null : n.Attributes["Name"]; if (a != null) x.Named[a.Value] = n.InnerText; } l.Add(x);
                    }
            return l;
        }
        // Da quando il registro ha memoria: "nessun problema" vale solo da questa data in poi.
        public static DateTime Since(string log) { using (var r = new EventLogReader(new EventLogQuery(log, PathType.LogName, "*"))) using (var e = r.ReadEvent()) return e == null || e.TimeCreated == null ? DateTime.Now : e.TimeCreated.Value; }
    }

    // ---- dispositivi, sicurezza, avvio protetto --------------------------------------------------
    public static class Devices
    {
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out uint len, string filter, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, char[] buf, uint len, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint dn, string id, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint dn, uint flags);
        public class Trouble { public string Name, Bus; public int Code; }
        public static List<Trouble> Troubles()
        {
            uint len; if (CM_Get_Device_ID_List_SizeW(out len, null, 0x100) != 0) throw new Friendly("Windows non mi dà l'elenco dei dispositivi."); var b = new char[len]; if (CM_Get_Device_ID_ListW(null, b, len, 0x100) != 0) throw new Friendly("Windows non mi dà l'elenco dei dispositivi.");
            var l = new List<Trouble>();
            foreach (var id in new string(b).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                uint dn, st, pr; if (CM_Locate_DevNodeW(out dn, id, 0) != 0 || CM_Get_DevNode_Status(out st, out pr, dn, 0) != 0 || (st & 0x400) == 0) continue; string name = "";
                try { var w = Wmi.Ask(@"\\.\root\cimv2", "SELECT Name FROM Win32_PnPEntity WHERE DeviceID='" + id.Replace("\\", "\\\\").Replace("'", "\\'") + "'", 6).FirstOrDefault(); if (w != null) name = w.Str("Name"); } catch (ManagementException) { }
                l.Add(new Trouble { Name = name, Code = (int)pr, Bus = id.Split('\\')[0].ToUpperInvariant() + (id.ToUpperInvariant().Contains("VID_0000") ? "?" : "") });
            }
            return l;
        }
    }
    public static class Safety
    {
        [DllImport("wscapi.dll")] static extern int WscGetSecurityProviderHealth(uint providers, out int health);
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, byte[] buf, int len, out int ret);
        [StructLayout(LayoutKind.Sequential)] struct Tpm { public uint Struct, Version, Iface, Rev; }
        [DllImport("tbs.dll")] static extern uint Tbsi_GetDeviceInfo(uint size, out Tpm i);
        [DllImport("kernel32.dll")] static extern bool GetFirmwareType(out uint t);
        // 0 a posto, 1 non controllato da Windows, 2 da sistemare, 3 in pausa; -1 non si sa.
        public static int Health(uint what) { int h; return WscGetSecurityProviderHealth(what, out h) == 0 ? h : -1; }
        public static List<string> Antivirus()
        {
            return Wmi.Ask(@"\\.\root\SecurityCenter2", "SELECT displayName,pathToSignedProductExe,pathToSignedReportingExe FROM AntiVirusProduct", 8)
                .Where(d => new[] { d.Str("pathToSignedProductExe"), d.Str("pathToSignedReportingExe") }.Any(p => p.StartsWith("windowsdefender:", StringComparison.OrdinalIgnoreCase) || p.Length > 3 && File.Exists(Environment.ExpandEnvironmentVariables(p).Trim('"'))))
                .Select(d => d.Str("displayName")).Where(n => n.Length > 0).Distinct().ToList();
        }
        // null = non si riesce a leggere.
        public static bool? SecureBoot() { var b = new byte[2]; int n; if (NtQuerySystemInformation(145, b, 2, out n) != 0) return null; int r = Reg.Int("HKLM", @"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled", -1); if (r >= 0 && (r == 1) != (b[0] != 0)) return null; return b[0] != 0; }
        public static bool Uefi { get { uint t; return GetFirmwareType(out t) && t == 2; } }
        // 2 = TPM 2.0, 1 = vecchio, 0 = assente o spento, -1 = non si sa.
        public static int TpmVersion() { try { Tpm t; uint rc = Tbsi_GetDeviceInfo(16, out t); return rc == 0 ? (t.Version == 2 ? 2 : 1) : rc == 0x8028400F ? 0 : -1; } catch (DllNotFoundException) { return -1; } catch (EntryPointNotFoundException) { return -1; } }
        public static bool? MemoryIntegrity() { var b = new byte[8]; b[0] = 8; int n; return NtQuerySystemInformation(103, b, 8, out n) == 0 ? (bool?)((BitConverter.ToInt32(b, 4) & 0x400) != 0) : null; }
    }

    // ---- chi sta usando il PC adesso ----------------------------------------------------------------
    public static class Busy
    {
        public class Program { public string Name; public double Cpu; public long Ram; public int Pid; }
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buf, int len, out int ret);
        internal class One { public string Name; public long Time, Ram, Born, Read, Write, Faults; }
        internal static Dictionary<long, One> Photo()
        {
            int size = 1 << 20, need, st; var p = Marshal.AllocHGlobal(size); var d = new Dictionary<long, One>();
            try
            {
                while ((st = NtQuerySystemInformation(5, p, size, out need)) == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(p); p = IntPtr.Zero; size = need + 131072; p = Marshal.AllocHGlobal(size); }
                if (st != 0) throw new Friendly("Windows non mi dà l'elenco dei programmi aperti.");
                for (long off = 0; ;)
                {
                    var e = new IntPtr(p.ToInt64() + off); int next = Marshal.ReadInt32(e, 0); var name = Marshal.ReadIntPtr(e, 64);
                    d[Marshal.ReadInt64(e, 80)] = new One { Faults = (uint)Marshal.ReadInt32(e, 16), Read = Marshal.ReadInt64(e, 232), Write = Marshal.ReadInt64(e, 240), Ram = Marshal.ReadInt64(e, 8), Born = Marshal.ReadInt64(e, 32), Time = Marshal.ReadInt64(e, 40) + Marshal.ReadInt64(e, 48), Name = name == IntPtr.Zero ? "" : Marshal.PtrToStringUni(name, (ushort)Marshal.ReadInt16(e, 56) / 2) };
                    if (next == 0) break; off += next;
                }
            }
            finally { if (p != IntPtr.Zero) Marshal.FreeHGlobal(p); }
            if (!d.ContainsKey(System.Diagnostics.Process.GetCurrentProcess().Id)) throw new Friendly("L'elenco dei programmi aperti non è leggibile su questa versione di Windows."); return d;
        }
        // Due foto a un secondo e mezzo di distanza. I pezzi dello stesso programma si sommano.
        public static List<Program> Now()
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); var a = Photo(); double t0 = w.Elapsed.TotalMilliseconds; Thread.Sleep(1500); var b = Photo(); double span = (w.Elapsed.TotalMilliseconds - t0) * 10000.0 * Environment.ProcessorCount; int me = System.Diagnostics.Process.GetCurrentProcess().Id;
            return b.Where(x => x.Key != 0 && x.Key != 4 && x.Key != me && x.Value.Name.Length > 0).GroupBy(x => x.Value.Name.ToLowerInvariant()).Select(g => new Program
            {
                Name = g.First().Value.Name, Pid = (int)g.OrderByDescending(x => x.Value.Ram).First().Key, Ram = g.Sum(x => x.Value.Ram), Cpu = g.Sum(x => { One o; return a.TryGetValue(x.Key, out o) && o.Born == x.Value.Born ? Math.Max(0, x.Value.Time - o.Time) * 100.0 / span : 0; })
            }).ToList();
        }
    }
}
