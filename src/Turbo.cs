using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace OkCapoApp
{
    // La "modalita efficienza" di Windows, la stessa di Gestione attivita: il programma resta aperto e funziona,
    // ma lascia al gioco i momenti di velocita del processore.
    public static class Efficiency
    {
        [StructLayout(LayoutKind.Sequential)] struct Throttle { public uint Version, Control, State; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessInformation(IntPtr h, int cls, ref Throttle t, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessInformation(IntPtr h, int cls, ref Throttle t, int size);
        const int Power = 4; const uint Speed = 1;
        // null = non si puo leggere, per esempio perche e un programma di sistema.
        public static bool? IsOn(int pid)
        {
            var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null;
            try { var t = new Throttle { Version = 1 }; if (!GetProcessInformation(h, Power, ref t, 12)) return null; return (t.Control & Speed) != 0 && (t.State & Speed) != 0; } catch (EntryPointNotFoundException) { return null; } finally { CloseHandle(h); }
        }
        public static bool Set(int pid, bool on)
        {
            var h = OpenProcess(0x0200, false, pid); if (h == IntPtr.Zero) return false;
            try { var t = new Throttle { Version = 1, Control = on ? Speed : 0, State = on ? Speed : 0 }; return SetProcessInformation(h, Power, ref t, 12); } catch (EntryPointNotFoundException) { return false; } finally { CloseHandle(h); }
        }
    }

    // Chi sta suonando o usando il microfono adesso: la voce degli amici e la musica non si toccano.
    public static class Sound
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnumerator { [PreserveSig] int Endpoints(int flow, int state, out ICollection all); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICollection { [PreserveSig] int Count(out int n); [PreserveSig] int Item(int i, out IDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IManager { [PreserveSig] int A(); [PreserveSig] int B(); [PreserveSig] int Sessions(out ISessions s); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessions { [PreserveSig] int Count(out int n); [PreserveSig] int Get(int i, out IControl c); }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IControl { [PreserveSig] int State(out int s); [PreserveSig] int A(); [PreserveSig] int B(); [PreserveSig] int C(); [PreserveSig] int D(); [PreserveSig] int E(); [PreserveSig] int F(); [PreserveSig] int G(); [PreserveSig] int H(); [PreserveSig] int I(); [PreserveSig] int J(); [PreserveSig] int Pid(out int pid); }
        // null = non si riesce a sapere: allora non si rallenta nessuno.
        public static HashSet<int> Active() { return Active(false); }
        // talking = solo chi usa il microfono, cioe chi e in chiamata.
        public static HashSet<int> Active(bool talking)
        {
            HashSet<int> found = null; var t = new Thread(() => { try { found = Read(talking ? 1 : 2); } catch (Exception) { } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.MTA); t.Start(); return t.Join(4000) ? found : null;
        }
        static HashSet<int> Read(int flow)
        {
            var l = new HashSet<int>(); var e = (IEnumerator)new Enumerator(); ICollection all; if (e.Endpoints(flow, 1, out all) != 0) return null; int n; all.Count(out n); var id = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
            for (int i = 0; i < n; i++)
            {
                IDevice d; object o; ISessions s; int k; if (all.Item(i, out d) != 0 || d.Activate(ref id, 23, IntPtr.Zero, out o) != 0 || ((IManager)o).Sessions(out s) != 0 || s.Count(out k) != 0) continue;
                for (int j = 0; j < k; j++) { IControl c; int state, pid; if (s.Get(j, out c) == 0 && c.State(out state) == 0 && state == 1 && c.Pid(out pid) >= 0 && pid > 0) l.Add(pid); }
            }
            return l;
        }
    }

    // Mentre si gioca, i programmi in sottofondo passano in modalita efficienza. Non si chiude niente e alla fine tutto torna com'era.
    // Il gioco, chi l'ha avviato, i programmi che stanno suonando, quelli di mouse, cuffie, scheda video e antitrucchi non si toccano mai.
    public static class Hush
    {
        static readonly Regex Keep = new Regex("^(OkCapo|obs|streamlabs|tiktok|overwolf|outplayed|krisp|voicemod|discord|twitch|kick|prism|vtube|touchportal|streamdeck|elgato|medal|xsplit|action|nv|amd|radeon|rtss|msiafterburner|fancontrol|icue|corsair|razer|rz|lghub|lcore|logi|steelseries|wooting|hyperx|ngenuity|asus|armoury|rog|msi|gigabyte|alienware|lenovo|omen|" +
            "voicemeeter|vban|vbcable|equalizer|sonar|nahimic|realtek|rtk|dolby|dts|ds4|rewasd|joytokey|x360ce|autohotkey|vr|oculus|virtualdesktop|vgc|vgtray|vanguard|easyanticheat|beservice|battleye|faceit|esea|msmpeng|mpcmd|defender|securityhealth|smartscreen|gameinput|avast|avg|bdagent|mcafee|norton|kaspersky|avp|eset|egui|malwarebytes|mbam|sophos|" +
            "parsec|sunshine|moonlight|teamviewer|anydesk|rustdesk)", RegexOptions.IgnoreCase);
        static readonly Dictionary<int, DateTime> eased = new Dictionary<int, DateTime>(), refused = new Dictionary<int, DateTime>(); static bool active; // refused = Windows non li lascia zittire: non si riprova, e il disco resta fermo
        static string FilePath { get { return Path.Combine(Store.Dir, "efficienza.txt"); } }
        public static int Count { get { lock (eased) return eased.Count; } }
        public static Func<string, bool> May = n => true; // le prove lo restringono ai programmi finti
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        public static IntPtr Window { get { return GetForegroundWindow(); } }
        static int Ahead() { int pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); return pid; }
        public static Func<int> Front = Ahead; // la finestra davanti; le prove ne mettono una finta

        public static bool Keeps(string name) { return Keep.IsMatch(name ?? "") || Watched.Program(name); }
        // Chi si puo mettere in silenzio adesso. Tutto quello che non si capisce resta com'e.
        public static List<Process> Targets(ICollection<int> game) { return Targets(game, Sound.Active()); }
        static List<Process> Targets(ICollection<int> game, ICollection<int> loud)
        {
            var l = new List<Process>(); if (loud == null) return l; var all = Process.GetProcesses(); int session; using (var me = Process.GetCurrentProcess()) session = me.SessionId;
            var parents = Native.Parents(); var stay = new HashSet<int>(game); foreach (var g in game) { int up = g; for (int i = 0; i < 12 && parents.TryGetValue(up, out up) && up > 4; i++) stay.Add(up); } // chi ha avviato il gioco
            var family = new HashSet<int>(game); for (bool more = true; more;) { more = false; foreach (var x in parents) if (family.Contains(x.Value)) more |= family.Add(x.Key); } stay.UnionWith(family); // e chi e nato dal gioco
            stay.Add(Front()); var names = new HashSet<string>(all.Where(p => loud.Contains(p.Id) || stay.Contains(p.Id)).Select(p => p.ProcessName), StringComparer.OrdinalIgnoreCase);
            foreach (var h in HeavyApp.Known.Where(h => h.Shop != null)) foreach (var n in h.Names) names.Add(n); // i negozi: un gioco avviato da loro prenderebbe la stessa lentezza
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
            foreach (var p in all)
            {
                bool ok = false; try { if (p.Id > 4 && p.SessionId == session && !stay.Contains(p.Id) && !names.Contains(p.ProcessName) && !Keeps(p.ProcessName) && May(p.ProcessName)) { var path = Game.PathOf(p.Id); ok = path != null && !path.StartsWith(win, StringComparison.OrdinalIgnoreCase) && !Game.Alive(p.ProcessName, path) && Efficiency.IsOn(p.Id) == false; } } catch (Exception) { }
                if (ok) l.Add(p); else p.Dispose();
            }
            return l;
        }
        public static int Start(ICollection<int> game) { lock (eased) { active = true; return Sweep(game); } }
        public static int Refresh(ICollection<int> game) { lock (eased) return active ? Sweep(game) : 0; }
        static int Sweep(ICollection<int> game)
        {
            // Prima si scrive chi si sta per zittire, poi lo si zittisce: se il PC si spegne in mezzo, alla riaccensione si sa chi rimettere normale.
            int n = 0; var loud = Sound.Active(); var now = Targets(game, loud); var fresh = new List<Process>(); foreach (var p in now) try { var born = p.StartTime; DateTime no; if (refused.TryGetValue(p.Id, out no) && no == born) continue; eased[p.Id] = born; fresh.Add(p); } catch (Exception) { } if (fresh.Count > 0) Remember();
            foreach (var p in fresh) { bool ok = false; try { ok = Efficiency.Set(p.Id, true); if (ok) { n++; Cores.Corral(p.Id); } } catch (Exception) { } if (!ok) { refused[p.Id] = eased[p.Id]; eased.Remove(p.Id); } } foreach (var p in now) p.Dispose();
            // Chi nel frattempo ha cominciato a suonare o e passato davanti torna normale subito.
            int front = Front(); if (loud != null) foreach (var id in eased.Keys.Where(k => loud.Contains(k) || k == front).ToList()) Free(id);
            Remember(); return n;
        }
        static bool Free(int id)
        {
            DateTime born; if (!eased.TryGetValue(id, out born)) return false; eased.Remove(id);
            try { using (var p = Process.GetProcessById(id)) { if (p.StartTime != born) return false; Cores.Release(id); return Efficiency.IsOn(id) == true && Efficiency.Set(id, false); } } catch (Exception) { return false; }
        }
        public static int Stop() { lock (eased) { int n = 0; foreach (var id in eased.Keys.ToList()) if (Free(id)) n++; active = false; Remember(); return n; } }
        static string noted; // l'ultimo elenco scritto: se non cambia, il disco non si tocca
        static void Remember()
        {
            try { if (eased.Count == 0) { noted = null; if (File.Exists(FilePath)) File.Delete(FilePath); return; } string now = string.Concat(eased.Select(x => x.Key.ToString(CultureInfo.InvariantCulture) + "\t" + x.Value.Ticks.ToString(CultureInfo.InvariantCulture) + "\r\n").ToArray()); if (now == noted && File.Exists(FilePath)) return; Store.WriteSafely(FilePath, now); noted = now; } catch (Exception) { }
        }
        // Dopo una chiusura improvvisa: rimette normali quelli rimasti in silenzio.
        public static int Recover()
        {
            lock (eased)
            {
                if (active || !File.Exists(FilePath)) return 0;
                foreach (var l in File.ReadAllLines(FilePath)) { var p = l.Split('\t'); int id; long t; if (p.Length == 2 && int.TryParse(p[0], out id) && long.TryParse(p[1], out t) && t > 0 && t <= DateTime.MaxValue.Ticks) eased[id] = new DateTime(t, DateTimeKind.Local); } return Stop();
            }
        }
    }

    // Una partita sola alla volta: o la segue la finestra di OkCapo, o il guardiano.
    public static class Turbo
    {
        internal static string Name { get { return Store.Shared("OkCapoInGioco"); } } static EventWaitHandle mine; static readonly object gate = new object();
        public static bool Mine { get { lock (gate) return mine != null; } }
        public static bool Elsewhere { get { lock (gate) { if (mine != null) return false; EventWaitHandle e; if (!EventWaitHandle.TryOpenExisting(Name, out e)) return false; e.Dispose(); return true; } } }
        static bool Take() { lock (gate) { if (mine != null) return true; bool made; var e = new EventWaitHandle(false, EventResetMode.ManualReset, Name, out made); if (!made) { e.Dispose(); return false; } mine = e; return true; } }
        static void Leave() { lock (gate) if (mine != null) { mine.Dispose(); mine = null; } }

        public static bool Auto { get { return Store.Pref("gioco-da-solo", "") == "si"; } set { Store.SetPref("gioco-da-solo", value ? "si" : "no"); if (!value) Sweep.On = false; } }
        public static bool AutoUnset { get { return Store.Pref("gioco-da-solo", "") == ""; } } // mai scelto: di base si accende
        // Prende il posto. Chi l'aveva prima puo essere caduto a meta partita: allora prima si rimette normale quello che aveva lasciato lento.
        public static bool Hold()
        {
            bool had = Mine; if (!Take()) return false; if (had) return true;
            try { Precedence.Recover(); } catch (Exception e) { Store.Log("Recupero prima della partita: " + e.Message); } try { Hush.Recover(); } catch (Exception e) { Store.Log("Recupero prima della partita: " + e.Message); } return true;
        }
        public static bool Start(ICollection<int> game, bool quiet) { if (!Hold()) return false; Precedence.Start(); if (quiet) Hush.Start(game); return true; }
        public static void Refresh(ICollection<int> game) { if (!Mine) return; Precedence.Refresh(); Hush.Refresh(game); }
        public static void Stop() { try { Precedence.Stop(); } finally { try { Hush.Stop(); } finally { Leave(); } } }
        public static void Recover() { if (Mine || !Take()) return; try { Precedence.Recover(); Hush.Recover(); } finally { Leave(); } } // se il guardiano sta seguendo una partita non si tocca niente
    }

    // Il guardiano: ogni dieci secondi guarda quale finestra e davanti. Se e un gioco che conosce prepara il PC, e alla fine rimette tutto com'era.
    public class AutoPlay
    {
        public Func<List<Game>> Games = Game.All; public Game Now { get; private set; }
        List<Game> known; DateTime knownAt; int missed, lastFront; bool swept; Session session; Round round; public string News; // com'e andata, da dire alla persona
        // Torna una frase quando qualcosa cambia, altrimenti null.
        public string Step()
        {
            if (Now != null)
            {
                var pids = Now.Pids(); if (pids.Count > 0) missed = 0; else missed++;
                if (missed >= 3 || !Turbo.Auto) { string t = Now.Title, how = null; var s = session; session = null; var ride = round; round = null; if (s != null) try { how = s.End(); } catch (Exception e) { Store.Log("Misura non salvata: " + e.Message); } if (Now.Id == "fivem") try { Drs.Follow(Drs.For(Now)); } catch (Exception) { } int back = 0; try { back = Stop(); } catch (Exception e) { Store.Log("ERRORE guardiano: " + e.Message); } if (back > 0) Store.Log("Riaperti alla fine della partita: " + back); string fell = null; if (ride != null) try { var card = ride.End(); if (card != null) fell = card.Short; } catch (Exception e) { Store.Log("Pagella non riuscita: " + e.Message); } if (how != null || fell != null) News = fell == null ? t + ": " + how : fell + (how == null ? "" : " " + how); return "Partita finita: " + t + ". Tutto è tornato normale."; } Turbo.Refresh(pids); Force.Watch(Now, pids); if (session != null) session.Look(pids); if (round != null) round.Look(); return null;
            }
            if (!Turbo.Auto || Turbo.Elsewhere || Round.Busy || FpsMeter.Busy) return null; int front = Hush.Front(); if (front <= 4 || front == lastFront) return null; // la stessa finestra di prima non e un gioco nuovo
            if (known == null || DateTime.Now - knownAt > TimeSpan.FromMinutes(20)) { known = Games(); knownAt = DateTime.Now; }
            var path = Game.PathOf(front); var g = path == null ? null : known.FirstOrDefault(x => x.Owns(front, path)); lastFront = front; if (g == null) return null;
            var all = g.Pids(); all.Add(front); if (!Turbo.Start(all, Store.Pref("silenzio-giochi", "si") == "si")) return null; Now = g; missed = 0; Game.Played(g.Id); session = Session.Begin(g, all); round = Round.Begin(g); string shut = ""; if (Sweep.On) { Sweep.Fresh(); var gone = Sweep.Close(Sweep.Quiet(Sweep.For(g).Where(a => a.Shop == null).ToList(), false), Sweep.Again); swept = gone.Count > 0; if (swept) shut = "Ho chiuso " + string.Join(", ", gone.ToArray()) + ". "; } return shut + (session != null ? "Misuro la partita. " : "") + "Ho preparato il PC per " + g.Title + ": " + (Hush.Count == 1 ? "un programma" : Hush.Count + " programmi") + " in silenzio." + (Juice.State == 1 ? " Sei a batteria: attacca il caricatore, o gli FPS scendono." : "");
        }
        // Torna quanti programmi ha riaperto.
        public int Stop() { var s = session; session = null; if (s != null) try { s.End(); } catch (Exception e) { Store.Log("Misura non salvata: " + e.Message); } if (round != null) { round.Dispose(); round = null; } Now = null; lastFront = 0; missed = 0; if (Turbo.Mine) Turbo.Stop(); if (!swept) return 0; swept = false; return Sweep.Reopen(); }
    }

    // Cosa frena il gioco: la scheda video, il processore o un limite di FPS.
    public class Brake
    {
        readonly List<int> card = new List<int>(), heat = new List<int>(), full = new List<int>(), hot = new List<int>(), tight = new List<int>(), low = new List<int>();
        public void Look() { int j = Juice.State; lock (card) low.Add(j); var g = Gpu.Now(); if (g == null) return; lock (card) { card.Add(g.Percent); if (g.Temp > 0) heat.Add(g.Temp); } int m, h; Gpu.Strain(out m, out h); lock (card) { if (m >= 0) full.Add(m); if (h >= 0) hot.Add(h); if (Gpu.Tight >= 0) tight.Add(Gpu.Tight); } }
        public int Tight { get { lock (card) return tight.Count < 5 ? 0 : (int)Math.Round(tight.Average() * 100); } } // per quanto tempo, su cento, era ferma al limite di corrente
        // Due guai che si riconoscono da soli: memoria video piena e scheda che rallenta per il caldo. Contano solo se durano.
        internal const int Warm = 80; // sotto questi gradi una scheda che frena non lo fa per il caldo: sui portatili puo essere solo la corrente divisa con il processore
        public string Trouble { get { lock (card) { if (low.Count >= 5 && low.Count(x => x == 1) > low.Count / 2) return "corrente"; if (low.Count >= 5 && low.Count(x => x == 2) > low.Count / 2) return "risparmio"; if (hot.Count >= 5 && hot.Average() > 0.3 && (heat.Count == 0 || heat.Max() >= Warm)) return "caldo"; return full.Count >= 5 && full.OrderBy(x => x).ElementAt(full.Count / 2) >= 95 ? "memoria" : ""; } } }
        public static string TroubleTitle(string t) { return t == "corrente" ? "Hai giocato a batteria" : t == "risparmio" ? "Il risparmio energia era acceso" : t == "caldo" ? "La scheda video rallenta per il caldo" : t == "freno-processore" ? "Il processore era tenuto a freno" : t == "ram" ? "La memoria del PC era quasi finita" : "La memoria della scheda video è piena"; }
        public static string TroubleAdvice(string t) { return t == "corrente" ? Juice.Why(1) : t == "risparmio" ? Juice.Why(2) : t == "freno-processore" ? "Windows gli ha tolto velocità mentre giocavi. Di solito è il caldo; sui portatili anche la batteria o un caricatore debole. Pulisci ventole e prese d'aria, e gioca con la corrente attaccata." : t == "ram" ? "Quando finisce, Windows usa il disco e il gioco scatta. Chiudi il browser e i programmi che ne occupano di più prima di giocare." : t == "caldo" ? "Si frena da sola per proteggersi. Togli la polvere da ventole e prese d'aria e lascia spazio attorno al PC: è il modo più sicuro di recuperare FPS." : "Quando è piena il gioco va a scatti. Nel gioco abbassa le texture di un livello: spesso è l'unica cosa che serve."; }
        public int Card { get { lock (card) return card.Count == 0 ? -1 : card.OrderBy(x => x).ElementAt(card.Count / 2); } }
        public int Heat { get { lock (card) return heat.Count == 0 ? 0 : heat.Max(); } }
        public static readonly int[] Caps = { 30, 60, 75, 90, 100, 120, 144, 165, 180, 200, 240, 250, 280, 300, 360 };
        // Un limite si riconosce perche la media sta ferma su un numero tondo, o su quello dello schermo, mentre la scheda video riposa.
        public static string Judge(int card, double fps, IEnumerable<int> screens)
        {
            if (card < 0 || fps <= 0) return ""; if (card >= 93) return "scheda";
            if (card < 90 && screens.Concat(Caps).Any(c => Math.Abs(fps - c) <= Math.Max(1, c * 0.012) || c >= 100 && Math.Abs(fps - (c - (double)c * c / 3600)) <= 1.2)) return "limite";
            return card < 85 ? "processore" : "misto";
        }
        public static string Title(string s) { switch (s) { case "scheda": return "A frenare è la scheda video"; case "processore": return "A frenare è il processore"; case "limite": return "C'è un limite di FPS acceso"; case "misto": return "Processore e scheda video lavorano alla pari"; } return "Non so cosa frena il gioco"; }
        public static string Advice(string s)
        {
            switch (s)
            {
                case "scheda": return "Sta lavorando al massimo. Nel gioco accendi DLSS o FSR su Qualità, poi abbassa ombre, riflessi ed effetti. Chiudere programmi qui serve poco.";
                case "processore": return "La scheda video aspetta. Aiutano: chiudere i programmi pesanti, la memoria alla sua velocità e, nel gioco, meno distanza visiva, folla e traffico. Abbassare la risoluzione non serve.";
                case "limite": return "Il PC può dare di più ma il gioco è fermato: guarda V-Sync e limite di FPS nel gioco. Se il numero è quello del tuo schermo va già bene così.";
                case "misto": return "Il PC è ben usato. Per salire ancora abbassa ombre ed effetti e chiudi quello che non ti serve.";
            }
            return "Servono almeno due minuti di gioco per capirlo.";
        }
    }

    // Il diario delle partite misurate, gioco per gioco.
    public static class Matches
    {
        static string FilePath { get { return Path.Combine(Store.Dir, "partite.txt"); } }
        static readonly object gate = new object();
        static string N(double d) { return d.ToString("0.###", CultureInfo.InvariantCulture); }
        public static void Add(FpsResult r)
        {
            lock (gate) { var l = All(); l.Add(r); Store.WriteSafely(FilePath, string.Concat(l.Skip(Math.Max(0, l.Count - 300)).Select(x => string.Join("\t", new[] { Uri.EscapeDataString(x.Game), x.When.ToString("o", CultureInfo.InvariantCulture), N(x.Average), N(x.Low), N(x.Seconds), x.State, x.Boost ? "si" : "no", x.Card.ToString(CultureInfo.InvariantCulture), x.Trouble }) + "\r\n").ToArray())); }
        }
        public static List<FpsResult> All()
        {
            var l = new List<FpsResult>(); lock (gate) { if (!File.Exists(FilePath)) return l;
                foreach (var x in File.ReadAllLines(FilePath)) { var p = x.Split('\t'); double a, b, s; DateTime d; int c; var c0 = CultureInfo.InvariantCulture; if (p.Length != 9 || !double.TryParse(p[2], NumberStyles.Float, c0, out a) || !double.TryParse(p[3], NumberStyles.Float, c0, out b) || !double.TryParse(p[4], NumberStyles.Float, c0, out s) || !DateTime.TryParse(p[1], c0, DateTimeStyles.RoundtripKind, out d) || !int.TryParse(p[7], out c)) continue; l.Add(new FpsResult { Game = Uri.UnescapeDataString(p[0]), When = d, Average = a, Low = b, Seconds = s, State = p[5], Boost = p[6] == "si", Card = c, Trouble = p[8] }); } }
            return l;
        }
        // Il guadagno conta solo se supera l'oscillazione normale tra una partita e l'altra. Tre partite per parte sono il minimo.
        public class Verdict { public int With, Without; public double Gain, Margin; public bool Known, Real; }
        // Prima della 4.4 il guardiano preparava il PC anche con "Gioca senza preparare": quelle partite non sono un confronto onesto e non si contano.
        static DateTime Fair { get { DateTime d; return DateTime.TryParseExact(Store.Pref("senza-dal", ""), "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue; } }
        public static void Honest() { try { if (Store.Pref("senza-dal", "") == "") Store.SetPref("senza-dal", All().Any(m => !m.Boost) ? DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) : "0"); } catch (Exception e) { Store.Log("Confronto: " + e.Message); } }
        public static Verdict Compare(IEnumerable<FpsResult> all)
        {
            var since = Fair; var a = all.Where(x => !x.Boost && x.When >= since).Select(x => x.Average).ToList(); var b = all.Where(x => x.Boost).Select(x => x.Average).ToList(); if (a.Count > 8) a = a.Skip(a.Count - 8).ToList(); if (b.Count > 8) b = b.Skip(b.Count - 8).ToList();
            var v = new Verdict { With = b.Count, Without = a.Count }; if (a.Count < 3 || b.Count < 3) return v; double ma = a.Average(), mb = b.Average(); Func<List<double>, double, double> var2 = (l, m) => l.Sum(x => (x - m) * (x - m)) / (l.Count - 1);
            int free = a.Count + b.Count - 2; double[] t = { 2.776, 2.571, 2.447, 2.365, 2.306, 2.262, 2.228, 2.201, 2.179, 2.160, 2.145 }; double k = t[Math.Min(t.Length - 1, free - 4)], pooled = ((a.Count - 1) * var2(a, ma) + (b.Count - 1) * var2(b, mb)) / free;
            v.Known = true; v.Gain = (mb - ma) / ma * 100; v.Margin = Math.Max(2, k * Math.Sqrt(pooled * (1.0 / a.Count + 1.0 / b.Count)) / ma * 100); v.Real = Math.Abs(v.Gain) > v.Margin; return v;
        }
    }
}
