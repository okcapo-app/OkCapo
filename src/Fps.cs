using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace OkCapoApp
{
    // Conta le immagini che un gioco manda allo schermo, leggendo gli eventi di Windows (come fa PresentMon di Intel).
    // Non entra nel gioco e non tocca i suoi file. Windows lo permette solo a un amministratore.
    public class FrameTrace : IDisposable
    {
        const string OkName = "OkCapo FPS"; readonly string Name; readonly Guid Id;
        internal static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9"), D3d9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9"), Kernel = new Guid("802EC45A-1E99-4B83-9920-87C98277BA9D");
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Props
        {
            public uint BufferSize, ProviderId; public ulong Context; public long Stamp; public Guid Id; public uint Clock, Flags; // WNODE_HEADER
            public uint KB, Min, Max, MaxFile, Mode, Flush, Enable; public int Age; public uint Buffers, Free, Lost, Written, LogLost, RealLost; public IntPtr Thread; public uint LogAt, NameAt;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Log; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Session;
        }
        [StructLayout(LayoutKind.Explicit, Size = 448)]
        struct LogFile { [FieldOffset(8)] public IntPtr Logger; [FieldOffset(28)] public uint Mode; [FieldOffset(424)] public IntPtr Callback; }
        [StructLayout(LayoutKind.Sequential)] struct Filter { public ulong Ptr; public uint Size, Type; }
        [StructLayout(LayoutKind.Sequential)] struct Enabling { public uint Version, Property, Control; public Guid Source; public IntPtr Filters; public uint Count; }
        delegate void OnEvent(IntPtr record);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int StartTraceW(out ulong h, string name, ref Props p);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int ControlTraceW(ulong h, string name, ref Props p, uint what);
        [DllImport("advapi32.dll")] static extern int EnableTraceEx2(ulong h, ref Guid provider, uint what, byte level, ulong any, ulong all, uint timeout, ref Enabling e);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ulong OpenTraceW(ref LogFile f);
        [DllImport("advapi32.dll")] static extern int ProcessTrace(ulong[] h, uint n, IntPtr from, IntPtr to);
        [DllImport("advapi32.dll")] static extern int CloseTrace(ulong h);

        // Un conto separato per ogni programma e per ogni sua finestra.
        class Flow { public long Last; public readonly List<int> Gaps = new List<int>(); public readonly List<long[]> Long = new List<long[]>(); }
        public const int Pause = 50000; // da 50 millesimi in su una pausa si vede: e un possibile scatto
        public readonly Dictionary<int, long[][]> Pauses = new Dictionary<int, long[][]>(); // dell'ultima Take: momento e durata
        readonly Dictionary<Tuple<int, long>, Flow> api = new Dictionary<Tuple<int, long>, Flow>(), kernel = new Dictionary<Tuple<int, long>, Flow>(); readonly OnEvent keep; readonly Thread reader; readonly IntPtr named; ulong session, trace; bool closed;
        static readonly double Tick = 1e6 / Stopwatch.Frequency;
        public long Events; // quanti ne sono arrivati, anche non utili: serve a capire se la lettura funziona

        internal static readonly Guid Session = new Guid("6F0C5A7E-3B1D-4E52-9A84-0C1A9D2E7B31"); // la misura di OkCapo ha un nome fisso: il permesso stretto vale solo per lei
        Props Fresh() { return new Props { Id = Id, BufferSize = (uint)Marshal.SizeOf(typeof(Props)), Flags = 0x20000, Clock = 1, KB = 64, Min = 16, Max = 64, Mode = 0x100, Flush = 1, LogAt = 120, NameAt = 376 }; }
        public FrameTrace() : this(OkName, Session) { }
        internal FrameTrace(string name, Guid id)
        {
            Name = name; Id = id; var p = Fresh(); ControlTraceW(0, Name, ref p, 1); // una lettura rimasta aperta da una chiusura di colpo
            p = Fresh(); int e = StartTraceW(out session, Name, ref p); if (e != 0) throw new Win32Exception(e);
            try
            {
                Enable(Dxgi, 2, 42, 55); Enable(D3d9, 2, 1); Enable(Kernel, Environment.OSVersion.Version.Build >= 22000 ? 0x8000000UL : 1UL, 184); // le parole chiave di PresentMon (Intel, licenza MIT)
                keep = Read; named = Marshal.StringToHGlobalUni(Name); var f = new LogFile { Logger = named, Mode = 0x100 | 0x1000 | 0x10000000, Callback = Marshal.GetFunctionPointerForDelegate(keep) };
                trace = OpenTraceW(ref f); if (trace == ulong.MaxValue) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            catch (Exception) { p = Fresh(); ControlTraceW(session, null, ref p, 1); throw; }
            reader = new Thread(() => ProcessTrace(new[] { trace }, 1, IntPtr.Zero, IntPtr.Zero)) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; reader.Start();
        }
        // Solo gli eventi che servono: cosi la misura non pesa sul gioco.
        void Enable(Guid provider, ulong keyword, params ushort[] ids)
        {
            int size = 4 + 2 * ids.Length; var f = Marshal.AllocHGlobal(Math.Max(size, 16)); var d = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteByte(f, 0, 1); Marshal.WriteByte(f, 1, 0); Marshal.WriteInt16(f, 2, (short)ids.Length); for (int i = 0; i < ids.Length; i++) Marshal.WriteInt16(f, 4 + 2 * i, (short)ids[i]);
                Marshal.StructureToPtr(new Filter { Ptr = (ulong)f.ToInt64(), Size = (uint)size, Type = 0x80000200 }, d, false); var x = new Enabling { Version = 2, Filters = d, Count = 1 };
                int e = EnableTraceEx2(session, ref provider, 1, 5, keyword, 0, 0, ref x); if (e != 0) throw new Win32Exception(e);
            }
            finally { Marshal.FreeHGlobal(f); Marshal.FreeHGlobal(d); }
        }
        void Read(IntPtr r)
        {
            try
            {
                Events++; int pid = Marshal.ReadInt32(r, 12); long at = Marshal.ReadInt64(r, 16); int first = Marshal.ReadInt32(r, 24); var where = first == unchecked((int)0x802EC45A) ? kernel : first == unchecked((int)0xCA11C036) || first == 0x783ACA0A ? api : null; if (where == null || pid <= 4) return;
                long window = 0; if (where == api && Marshal.ReadInt16(r, 86) >= 12)
                {
                    var data = Marshal.ReadIntPtr(r, 96); bool small = (Marshal.ReadInt16(r, 4) & 0x20) != 0; window = small ? Marshal.ReadInt32(data) : Marshal.ReadInt64(data); if (first != 0x783ACA0A && (Marshal.ReadInt32(data, small ? 4 : 8) & 1) != 0) return; // solo una prova del gioco, niente immagine
                }
                var key = Tuple.Create(pid, window); lock (api) { Flow f; if (!where.TryGetValue(key, out f)) where[key] = f = new Flow(); if (f.Last > 0 && at > f.Last) { double us = (at - f.Last) * Tick; if (us < 5e6) f.Gaps.Add((int)us); if (us >= Pause && us < 5e6) f.Long.Add(new[] { at, (long)us }); } f.Last = at; }
            }
            catch (Exception) { }
        }
        // I tempi arrivati dall'ultima volta, programma per programma. Chi usa DirectX si conta li; Vulkan e OpenGL si vedono solo dal lato di Windows.
        public Dictionary<int, int[]> Take()
        {
            lock (api)
            {
                Pauses.Clear(); var direct = new HashSet<int>(api.Keys.Select(k => k.Item1)); var d = new Dictionary<int, int[]>(); // di ogni programma conta la finestra che manda piu immagini
                foreach (var g in kernel.Where(x => !direct.Contains(x.Key.Item1)).Concat(api).Where(x => x.Value.Gaps.Count > 0).GroupBy(x => x.Key.Item1)) { var top = g.OrderByDescending(x => x.Value.Gaps.Count).First().Value; d[g.Key] = top.Gaps.ToArray(); if (top.Long.Count > 0) Pauses[g.Key] = top.Long.ToArray(); }
                foreach (var x in kernel.Values.Concat(api.Values)) { x.Gaps.Clear(); x.Long.Clear(); } return d;
            }
        }
        public void Dispose()
        {
            if (closed) return; closed = true; var p = Fresh(); ControlTraceW(session, null, ref p, 1); CloseTrace(trace); if (reader != null) reader.Join(3000); if (named != IntPtr.Zero && (reader == null || !reader.IsAlive)) Marshal.FreeHGlobal(named); GC.KeepAlive(keep);
        }

        // ---- la parte da amministratore: legge, scrive solo numeri nel canale di OkCapo e finisce quando OkCapo lo chiude ----
        public static bool GoodPipe(string n) { return n != null && Regex.IsMatch(n, "^okcapo-fps-[0-9a-f]{32}$"); }
        public static int Serve(string pipe, bool count, bool rest)
        {
            if (!GoodPipe(pipe)) return 87;
            using (var c = new NamedPipeClientStream(".", pipe, PipeDirection.Out, PipeOptions.None, TokenImpersonationLevel.Anonymous))
            {
                try { c.Connect(8000); } catch (TimeoutException) { return 1460; }
                using (var w = new StreamWriter(c, new UTF8Encoding(false), 1 << 16))
                {
                    FrameTrace t = null; try { if (count) t = new FrameTrace(); } catch (Win32Exception e) { try { w.WriteLine("errore\t" + e.NativeErrorCode.ToString(CultureInfo.InvariantCulture)); w.Flush(); } catch (IOException) { } return e.NativeErrorCode; }
                    using (t)
                    {
                        var end = DateTime.UtcNow.AddHours(12); var asleep = new List<string>();
                        try { w.WriteLine("pronto"); w.Flush(); if (rest) { asleep = Naps.Rest(); w.WriteLine("pausa\t" + asleep.Count.ToString(CultureInfo.InvariantCulture)); w.Flush(); } while (DateTime.UtcNow < end) { Thread.Sleep(1000); if (t != null) { foreach (var x in t.Take()) w.WriteLine(x.Key.ToString(CultureInfo.InvariantCulture) + "\t" + string.Join(",", x.Value.Select(v => v.ToString(CultureInfo.InvariantCulture)).ToArray())); foreach (var x in t.Pauses) foreach (var y in x.Value) w.WriteLine("scatto\t" + x.Key.ToString(CultureInfo.InvariantCulture) + "\t" + y[0].ToString(CultureInfo.InvariantCulture) + "\t" + y[1].ToString(CultureInfo.InvariantCulture)); } w.WriteLine("."); w.Flush(); } }
                        catch (IOException) { } catch (ObjectDisposedException) { } // OkCapo ha chiuso il canale: si finisce qui
                        finally { Naps.Wake(asleep); }
                    }
                }
                return 0;
            }
        }
    }

    // Il risultato di una partita misurata.
    public class FpsResult
    {
        // Steady = FPS del secondo tipico, solo nella misura a pezzi. Tiny = la velocita dello 0,1% piu lento, solo con almeno 10 minuti e 30.000 immagini.
        public double Average, Low, Seconds, Steady, Tiny; public int Frames; public DateTime When; public string Game = "", State = "", Trouble = ""; public bool Boost; public int Card = -1;
        // Media = immagini diviso tempo. Momenti peggiori = la velocita dell'1% di immagini piu lente.
        public static FpsResult From(List<int> gaps)
        {
            if (gaps == null || gaps.Count < 200) return null; double all = gaps.Sum(x => (double)x); if (all <= 0) return null; var worst = gaps.OrderByDescending(x => x).Take(Math.Max(1, gaps.Count / 100)).Average(x => (double)x);
            return new FpsResult { Frames = gaps.Count, Seconds = all / 1e6, Average = gaps.Count * 1e6 / all, Low = 1e6 / worst, When = DateTime.Now, Tiny = gaps.Count >= 30000 && all >= 600e6 ? 1e6 / gaps.OrderByDescending(x => x).Take(gaps.Count / 1000).Average(x => (double)x) : 0 };
        }
        // Gli FPS del secondo tipico: un singolo scatto o un attimo di menu non lo spostano.
        public static double Typical(List<int> gaps) { var l = new List<double>(); double t = 0; int n = 0; foreach (var x in gaps) { t += x; n++; if (t >= 1e6) { l.Add(n * 1e6 / t); t = 0; n = 0; } } if (l.Count == 0) return 0; l.Sort(); return l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2; }
    }

    // Il lato di OkCapo: apre il canale, chiede una volta il permesso e raccoglie i numeri finche si gioca.
    public class FpsMeter : IDisposable
    {
        readonly NamedPipeServerStream pipe; readonly string name = "okcapo-fps-" + Guid.NewGuid().ToString("N"); readonly Dictionary<int, List<int>> got = new Dictionary<int, List<int>>(); readonly Dictionary<int, int> now = new Dictionary<int, int>(); volatile bool closed; Process helper;
        public string Wrong { get; private set; } public bool Ready { get; private set; }
        public bool Quiet; FrameTrace own; Thread pump; EventWaitHandle sign; const string Sign = @"Local\OkCapoMisura"; // Quiet = mai chiedere conferme
        public static bool Busy { get { EventWaitHandle e; if (!EventWaitHandle.TryOpenExisting(Sign, out e)) return false; e.Dispose(); return true; } } // una misura alla volta su tutto il PC
        public bool Counts = true, Rests; public int Resting { get; private set; } // conta gli FPS; mette in pausa i servizi, e quanti
        public Func<int, bool> Only; // conta solo il gioco, e solo mentre e davanti: menu di Windows e pause non falsano la media
        internal Eras.Dress Dress; // la grafica del gioco quando la misura e cominciata
        public Field Field; // sa quando si e in partita e quando nel menu, se il gioco lo scrive
        public List<double[]> Within; // i pezzi di partita da contare, da e a. null = tutto
        bool In(double at) { return Within == null || Within.Any(w => at - 1.5 >= w[0] && at <= w[1]); } // at = quando sono arrivate le immagini dell'ultimo secondo
        int Top { get { return got.OrderByDescending(x => x.Value.Count).First().Key; } }
        // Tutti i secondi visti con il gioco davanti, menu compresi.
        public double Total { get { lock (got) { List<double[]> l; return got.Count > 0 && line.TryGetValue(Top, out l) ? l.Sum(x => x[0]) : 0; } } }
        public FpsMeter() { var who = new PipeSecurity(); using (var me = WindowsIdentity.GetCurrent()) who.AddAccessRule(new PipeAccessRule(me.User, PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow)); who.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, System.Security.AccessControl.AccessControlType.Allow)); pipe = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, who); }
        public void Start()
        {
            if (Counts) { bool made; var e = new EventWaitHandle(false, EventResetMode.ManualReset, Sign, out made); if (!made) { e.Dispose(); throw new Friendly("OkCapo sta già misurando questa partita."); } sign = e; }
            if (Counts && !Rests && Permit.On && Alone()) return; if (Quiet) throw new Friendly("Il permesso non funziona più.");
            helper = Elevated.Begin("gioco " + name + " " + (Counts && Rests ? "fps+pausa" : Rests ? "pausa" : "fps")); var wait = pipe.BeginWaitForConnection(null, null); if (!wait.AsyncWaitHandle.WaitOne(20000)) { Dispose(); throw new Friendly("La misura degli FPS non è partita."); } pipe.EndWaitForConnection(wait);
            var t = new Thread(Listen) { IsBackground = true }; t.Start(); for (int i = 0; i < 100 && !Ready && Wrong == null; i++) Thread.Sleep(50); if (Wrong != null) { Dispose(); throw new Friendly(Wrong); }
        }
        // Con il permesso stretto si misura da qui, senza la parte da amministratore.
        bool Alone()
        {
            try { own = new FrameTrace(); } catch (Win32Exception e) { Store.Log("Misura senza conferma non riuscita, codice " + e.NativeErrorCode); return false; }
            Ready = true; pump = new Thread(() => { while (!closed) { Thread.Sleep(1000); try { foreach (var x in own.Take()) Feed(x.Key, x.Value.ToList()); foreach (var x in own.Pauses) foreach (var y in x.Value) Hitch(x.Key, y[0], y[1]); } catch (Exception) { } } }) { IsBackground = true }; pump.Start(); return true;
        }
        readonly Dictionary<int, List<double[]>> line = new Dictionary<int, List<double[]>>(); // secondo per secondo, per disegnare la partita
        // La linea della partita, senza i primi secondi di caricamento.
        public Trail Path(double skip)
        {
            lock (got)
            {
                if (got.Count == 0) return null; List<double[]> l; if (!line.TryGetValue(Top, out l)) return null; double t = 0; int i = 0; while (i < l.Count && t < skip) t += l[i++][0]; if (Within == null) return Trail.From(l.Skip(i).ToList());
                // Solo la partita: i pezzi si attaccano uno all'altro, e resta segnato dove.
                var keep = new List<double[]>(); var cuts = new List<double>(); double time = 0; bool gap = false; foreach (var x in l) { if (!In(x[2])) { gap = true; continue; } if (gap && time > 0) cuts.Add(time); gap = false; keep.Add(x); time += x[0]; } var p = Trail.From(keep, Warm); if (p != null) p.Cuts = cuts; return p;
            }
        }
        public double Warm = Drop.Warm; // per quanti secondi, all'inizio, il gioco sta ancora caricando
        void Feed(int pid, List<int> n)
        {
            var only = Only; if (only != null && !only(pid)) { lock (got) now.Remove(pid); return; }
            Feed(pid, n, DateTime.Now);
        }
        // Ogni secondo sa da che punto cominciano le sue immagini: cosi alla fine si possono togliere i menu.
        internal void Feed(int pid, List<int> n, DateTime at)
        {
            lock (got) { List<int> all; if (!got.TryGetValue(pid, out all)) got[pid] = all = new List<int>(); if (all.Count == 0) born[pid] = at; int from = -1; if (all.Count < 6000000) { from = all.Count; all.AddRange(n); } now[pid] = n.Count; fed[pid] = Environment.TickCount; List<double[]> t; if (!line.TryGetValue(pid, out t)) line[pid] = t = new List<double[]>(); if (t.Count < 60000 && n.Count > 0) t.Add(new[] { n.Sum(x => (double)x) / 1e6, n.Count, Drop.Clock(at), from }); }
        }
        void Listen()
        {
            try
            {
                using (var r = new StreamReader(pipe, new UTF8Encoding(false), false, 1 << 16))
                    for (string l; !closed && (l = r.ReadLine()) != null;)
                    {
                        if (l == "pronto") { Ready = true; continue; } if (l == ".") continue; var p = l.Split('\t'); int pid; if (p.Length == 4 && p[0] == "scatto") { Hitch(p); continue; } if (p.Length != 2) continue;
                        if (p[0] == "pausa") { int k; if (int.TryParse(p[1], out k)) Resting = k; continue; } if (p[0] == "errore") { Wrong = "Windows non mi lascia misurare gli FPS (codice " + p[1] + ")."; continue; } if (!int.TryParse(p[0], out pid)) continue;
                        var n = new List<int>(); foreach (var x in p[1].Split(',')) { int v; if (int.TryParse(x, out v) && v > 0) n.Add(v); }
                        Feed(pid, n);
                    }
            }
            catch (Exception) { }
        }
        readonly Dictionary<int, List<Stutter>> pauses = new Dictionary<int, List<Stutter>>(); readonly Dictionary<int, DateTime> born = new Dictionary<int, DateTime>();
        // Il momento arriva nell'orologio preciso di Windows, uguale per tutti i programmi: qui diventa un'ora.
        void Hitch(string[] p)
        {
            int pid; long at, us; if (int.TryParse(p[1], out pid) && long.TryParse(p[2], out at) && long.TryParse(p[3], out us)) Hitch(pid, at, us);
        }
        void Hitch(int pid, long at, long us)
        {
            var only = Only; if (only != null && !only(pid)) return; Hitch(pid, DateTime.Now.AddSeconds((at - Stopwatch.GetTimestamp()) / (double)Stopwatch.Frequency), (int)(us / 1000));
        }
        internal void Hitch(int pid, DateTime when, int ms) { lock (got) { List<Stutter> l; if (!pauses.TryGetValue(pid, out l)) pauses[pid] = l = new List<Stutter>(); if (l.Count < 20000) l.Add(new Stutter { When = when, Ms = ms }); } }
        bool Inside(Stutter x) { double to = Drop.Clock(x.When); return Within == null || Within.Any(w => to - x.Ms / 1000.0 >= w[0] && to <= w[1]); }
        // Le pause lunghe del programma che ha mandato piu immagini, e da quando si conta.
        public List<Stutter> Pauses(out DateTime first)
        {
            lock (got) { first = DateTime.Now; if (got.Count == 0) return new List<Stutter>(); int pid = got.OrderByDescending(x => x.Value.Count).First().Key; born.TryGetValue(pid, out first); List<Stutter> l; return pauses.TryGetValue(pid, out l) ? l.Where(Inside).Select(x => new Stutter { When = x.When, Ms = x.Ms }).ToList() : new List<Stutter>(); }
        }
        public int Hitches { get { lock (got) { if (got.Count == 0) return 0; int pid = got.OrderByDescending(x => x.Value.Count).First().Key, n = 0; List<Stutter> l; if (!pauses.TryGetValue(pid, out l)) return 0; var last = DateTime.MinValue; var f = Field; var away = f == null ? new List<double[]>() : f.Out(); foreach (var x in l) { double to = Drop.Clock(x.When); if (away.Any(w => to >= w[0] && to - x.Ms / 1000.0 <= w[1] + 5)) continue; if ((x.When - last).TotalMilliseconds > x.Ms + 1000) n++; last = x.When; } return n; } } }
        // Gli FPS dell'ultimo secondo.
        public int Now(ICollection<int> pids) { lock (got) return now.Where(x => pids.Contains(x.Key)).Select(x => x.Value).DefaultIfEmpty(0).Max(); }
        public void Reset() { lock (got) got.Clear(); }
        public Dictionary<int, int> Pids() { lock (got) return got.ToDictionary(x => x.Key, x => x.Value.Count); }
        // Un segno nel conto, e la misura tra due segni: serve alla prova prima/dopo.
        // Guarda il programma che manda immagini adesso, non quello che ne ha mandate di piu: se il gioco si riapre si segue quello nuovo. Nel segno c'e anche quale programma era.
        public long Mark() { lock (got) { int pid = 0, best = -1; foreach (var x in now) { int at; if (fed.TryGetValue(x.Key, out at) && unchecked(Environment.TickCount - at) < 3500 && x.Value > best) { best = x.Value; pid = x.Key; } } return best < 0 ? 0 : (long)pid << 32 | (uint)got[pid].Count; } }
        readonly Dictionary<int, int> fed = new Dictionary<int, int>();
        public FpsResult Slice(long from, long to) { int pid = (int)(from >> 32), a = (int)(from & 0xffffffff), b = (int)(to & 0xffffffff); lock (got) { List<int> l; if (from <= 0 || (int)(to >> 32) != pid || a < 0 || b <= a || !got.TryGetValue(pid, out l) || b > l.Count) return null; var g = l.GetRange(a, b - a); var r = FpsResult.From(g); if (r != null) r.Steady = FpsResult.Typical(g); return r; } }
        // Conta il programma del gioco che ha mandato piu immagini. I primi secondi sono caricamento: si buttano.
        public FpsResult Result(ICollection<int> pids, double skip)
        {
            lock (got)
            {
                var most = got.Where(x => pids == null || pids.Contains(x.Key)).OrderByDescending(x => x.Value.Count).FirstOrDefault(); var best = most.Value; if (best == null) return null;
                if (Within != null) { var some = new List<int>(); List<double[]> l; if (line.TryGetValue(most.Key, out l)) foreach (var x in l) if (x[3] >= 0 && In(x[2])) some.AddRange(best.GetRange((int)x[3], (int)x[1])); return FpsResult.From(some); }
                double t = 0; int i = 0; while (i < best.Count && t < skip * 1e6) t += best[i++]; return FpsResult.From(best.Skip(i).ToList());
            }
        }
        public void Dispose() { closed = true; if (pump != null) { pump.Join(2500); pump = null; } if (own != null) { own.Dispose(); own = null; } if (sign != null) { sign.Dispose(); sign = null; } try { pipe.Dispose(); } catch (Exception) { } if (helper != null) { try { helper.WaitForExit(4000); } catch (Exception) { } helper.Dispose(); helper = null; } }
    }
}
