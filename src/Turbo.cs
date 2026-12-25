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
        public static HashSet<int> Active(bool talking) { return Ask(talking, false); }
        // Per chiudere un programma bisogna esserne sicuri: se anche un solo dispositivo non si lascia leggere, chi suona li non si vede, ed e come non sapere niente. Si riprova una volta, perche a volte stanno solo staccando le cuffie.
        public static HashSet<int> Sure(bool talking) { return Ask(talking, true); }
        static HashSet<int> Ask(bool talking, bool sure)
        {
            HashSet<int> found = null; var t = new Thread(() => { int flow = talking ? 1 : 2; try { found = Read(flow, sure); } catch (Exception) { } if (found == null && sure) try { found = Read(flow, true); } catch (Exception) { } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.MTA); t.Start(); return t.Join(4000) ? found : null;
        }
        static HashSet<int> Read(int flow, bool sure)
        {
            var l = new HashSet<int>(); var e = (IEnumerator)new Enumerator(); ICollection all; if (e.Endpoints(flow, 1, out all) != 0) return null; int n; all.Count(out n); var id = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
            for (int i = 0; i < n; i++)
            {
                IDevice d; object o; ISessions s; int k; if (all.Item(i, out d) != 0 || d.Activate(ref id, 23, IntPtr.Zero, out o) != 0 || ((IManager)o).Sessions(out s) != 0 || s.Count(out k) != 0) { if (sure) return null; continue; }
                for (int j = 0; j < k; j++) { IControl c; int state, pid; if (s.Get(j, out c) != 0 || c.State(out state) != 0) { if (sure) return null; continue; } if (state == 1 && c.Pid(out pid) >= 0 && pid > 0) l.Add(pid); }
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
            // chi fa passare il gioco da un'altra strada (VPN, ExitLag e simili) sta sulla linea della partita; ffmpeg spesso e il pezzo che registra
            "parsec|sunshine|moonlight|teamviewer|anydesk|rustdesk|exitlag|noping|gearup|mudfish|wtfast|outfox|pingzapper|battleping|lagofast|haste|leigod|wireguard|nordlynx|mullvad|surfshark|mudrun|hsscp|hotspotshield|csc_ui|cyberghost|windscribe|tunnelbear|pia-|hamachi|zerotier|tailscale|radmin|warp-|cloudflare|forti|globalprotect|pangp|zscaler|softether|ffmpeg)|vpn", RegexOptions.IgnoreCase);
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
        public static bool Start(ICollection<int> game, bool quiet) { if (!Hold()) return false; Precedence.Start(); if (quiet) Hush.Start(game); Air.Begin(); return true; }
        public static void Refresh(ICollection<int> game) { if (!Mine) return; Precedence.Refresh(); Hush.Refresh(game); }
        public static void Stop() { Air.End(); try { Precedence.Stop(); } finally { try { Hush.Stop(); } finally { Leave(); } } }
        public static void Recover() { Later.Wake(); if (Mine || !Take()) return; try { Precedence.Recover(); Hush.Recover(); } finally { Leave(); } } // se il guardiano sta seguendo una partita non si tocca niente
    }

    // Il guardiano: ogni dieci secondi guarda quale finestra e davanti. Se e un gioco che conosce prepara il PC, e alla fine rimette tutto com'era.
    public class AutoPlay
    {
        internal static Func<bool> Measuring = () => FpsMeter.Busy; // vale su tutto il PC: nelle prove si finge
        public Func<List<Game>> Games = Game.All; public Game Now { get; private set; }
        List<Game> known; DateTime knownAt; int missed, lastFront; bool swept; Session session; Round round; DateTime began; public string News; // com'e andata, da dire alla persona
        // Torna una frase quando qualcosa cambia, altrimenti null.
        public string Step()
        {
            if (Now != null)
            {
                var pids = Now.Pids(); if (pids.Count > 0) missed = 0; else missed++;
                if (missed >= 3 || !Turbo.Auto) { string t = Now.Title, which = Now.Id, how = null, put = null; bool over = missed >= 3; var s = session; session = null; var ride = round; round = null; if (s != null) try { how = s.End(); if (how != null) Gate.Keep(Now.Id); } catch (Exception e) { Store.Log("Misura non salvata: " + e.Message); } if (Now.Id == "fivem") try { Drs.Follow(Drs.For(Now)); } catch (Exception) { } int back = 0; try { back = Stop(); } catch (Exception e) { Store.Log("ERRORE guardiano: " + e.Message); } if (back > 0) Store.Log("Riaperti alla fine della partita: " + back); string fell = null; if (ride != null) try { var card = ride.End(); if (card != null) fell = card.Short; } catch (Exception e) { Store.Log("Pagella non riuscita: " + e.Message); } if (how != null || fell != null) News = fell == null ? t + ": " + how : fell + (how == null ? "" : " " + how); if (over) try { put = Later.Ended(which, began); } catch (Exception e) { Store.Log("Impostazioni dopo la partita: " + e.Message); } if (put != null) News = News == null ? put : News + " " + put; return "Partita finita: " + t + ". Tutto è tornato normale."; } Turbo.Refresh(pids); Force.Watch(Now, pids); if (session != null) session.Look(pids); if (round != null) round.Look(); return null;
            }
            Later.Wake(); if (!Turbo.Auto || Turbo.Elsewhere || Round.Busy || Measuring()) return null; int front = Hush.Front(); if (front <= 4 || front == lastFront) return null; // la stessa finestra di prima non e un gioco nuovo
            if (known == null || DateTime.Now - knownAt > TimeSpan.FromMinutes(20)) { known = Games(); knownAt = DateTime.Now; }
            var path = Game.PathOf(front); var g = path == null ? null : known.FirstOrDefault(x => x.Owns(front, path)); lastFront = front; if (g == null) return null;
            var all = g.Pids(); all.Add(front); if (!Turbo.Start(all, Store.Pref("silenzio-giochi", "si") == "si" && !Proof.Hurts(g.Id))) return null; Now = g; missed = 0; began = DateTime.UtcNow; Game.Played(g.Id); session = Session.Begin(g, all); round = Round.Begin(g); string shut = ""; swept = Fewer.Begin(); if (Sweep.On) { var why = new Dictionary<string, string>(); var gone = Fewer.Close(Fewer.Safe(Fewer.For(g).Where(a => a.Shop == null).ToList(), false, why), Sweep.Again); swept |= gone.Count > 0 || Fewer.Due; if (why.Count > 0) Store.Log(Fewer.Staying(why)); if (gone.Count > 0) shut = "Ho chiuso " + string.Join(", ", gone.ToArray()) + ". "; } return shut + (session != null ? "Misuro la partita. " : "") + "Ho preparato il PC per " + g.Title + ": " + (Hush.Count == 1 ? "un programma" : Hush.Count + " programmi") + " in silenzio." + (Juice.State == 1 ? " Sei a batteria: attacca il caricatore, o gli FPS scendono." : "");
        }
        // Torna quanti programmi ha riaperto.
        public int Stop() { var s = session; session = null; if (s != null) try { if (s.End() != null && Now != null) Gate.Keep(Now.Id); } catch (Exception e) { Store.Log("Misura non salvata: " + e.Message); } if (round != null) { round.Dispose(); round = null; } Now = null; lastFront = 0; missed = 0; if (Turbo.Mine) Turbo.Stop(); if (!swept && !Fewer.Waiting) return 0; swept = false; return Fewer.Back(false); }
    }

    // Cosa frena il gioco: la scheda video, il processore o un limite di FPS.
    public class Brake
    {
        internal static Brake Latest; public Brake() { Latest = this; Gpu.Anew(); } // la partita che si sta guardando: una alla volta
        readonly List<int> card = new List<int>(), heat = new List<int>(), full = new List<int>(), hot = new List<int>(), tight = new List<int>(), held = new List<int>(), low = new List<int>(), pace = new List<int>(); int moved = -1, looks; bool aside; int[] rates;
        internal static Func<int> Tuned = Gpu.Tuned; // le prove ne mettono uno finto
        public void Look()
        {
            int j = Juice.State; var s = Sight.Read(); lock (card) { if (seen.Count < 20000) seen.Add(new Glance { At = Drop.Clock(DateTime.Now), Juice = j, Sight = s }); Add(j, s); } if (s == null) return;
            if (looks++ % 20 == 0 && !s.Aside) { int m = Tuned(); lock (card) moved = Math.Max(moved, m); } // ogni tanto: qualcuno la sta regolando?
        }
        struct Glance { public double At; public int Juice; public Sight Sight; }
        readonly List<Glance> seen = new List<Glance>();
        // Alla fine si guarda solo cosa succedeva in partita: nei menu la scheda video lavora in un altro modo.
        public void Only(List<double[]> spans)
        {
            lock (card) { var l = seen.Where(x => spans.Any(w => x.At >= w[0] && x.At <= w[1])).ToList(); if (l.Count(x => x.Sight != null) < 5) return; foreach (var x in new[] { card, heat, full, hot, tight, held, low }) x.Clear(); foreach (var x in l) Add(x.Juice, x.Sight); }
        }
        void Add(int j, Sight s)
        {
            low.Add(j); if (s == null) return;
            { card.Add(s.Percent); if (s.Temp > 0) heat.Add(s.Temp); if (s.Full >= 0) full.Add(s.Full); if (s.Hot >= 0) hot.Add(s.Hot); if (s.Tight >= 0) tight.Add(s.Tight); if (s.Held >= 0) held.Add(s.Held); aside |= s.Aside; }
        }
        static int Part(List<int> l) { return l.Count < 5 ? -1 : (int)Math.Round(l.Average() * 100); } // per quanto tempo, su cento; -1 = visto troppo poco
        public int Tight { get { lock (card) return Math.Max(0, Part(tight)); } } // ferma al suo limite di corrente
        // Basta averlo visto una volta: un freno che arriva da fuori non e mai normale.
        public Gate Seen { get { lock (card) return new Gate { Power = Part(tight), Held = held.Count == 0 ? -1 : Math.Max(held.Max(), Part(held)), Hot = Part(hot), Moved = moved, Heat = heat.Count == 0 ? 0 : heat.Max(), Aside = aside }; } }
        // ---- adesso, non su tutta la partita: l'ultimo minuto
        public void Beat(int fps) { if (fps <= 0) return; if (rates == null) try { rates = Displays.All().Select(x => x.Hz).ToArray(); } catch (Exception) { rates = new int[0]; } lock (card) pace.Add(fps); }
        static int Recent(List<int> l) { var t = l.Skip(Math.Max(0, l.Count - 10)).OrderBy(x => x).ToList(); return t[t.Count / 2]; }
        // Titolo e spiegazione per la pagina aperta durante la partita.
        public string[] Live()
        {
            string bad = Bad(10); if (bad.Length > 0) return new[] { bad == "corrente" ? Juice.Title(1) : bad == "risparmio" ? Juice.Title(2) : TroubleTitle(bad), TroubleAdvice(bad) }; int use, fps; bool still;
            lock (card)
            {
                if (card.Count < 5 || pace.Count < 5) return low.Count < 15 ? new[] { "Cosa frena il gioco", "Lo guardo mentre giochi: ci vuole circa un minuto." } : new[] { Title(""), card.Count < 5 ? "La scheda video non mi dice quanto lavora." : "Non riesco a leggere gli FPS di questo gioco." };
                use = Recent(card); fps = Recent(pace); still = pace.Skip(Math.Max(0, pace.Count - 10)).Count(x => Math.Abs(x - fps) <= Math.Max(1, fps * 0.015)) >= Math.Min(10, pace.Count) * 0.7;
            }
            string s = Judge(use, fps, rates ?? new int[0]); if (s == "limite" && !still) s = use < 85 ? "processore" : "misto"; // un limite tiene gli FPS fermi: se ballano, il numero tondo e un caso
            return new[] { Title(s), s == "limite" ? "Il gioco resta fermo a " + fps + " FPS, e la scheda video lavora solo al " + use + "%." : s == "processore" ? "La scheda video aspetta: nell'ultimo minuto lavorava al " + use + "%." : "Nell'ultimo minuto la scheda video lavorava al " + use + "%." };
        }
        // I guai che si riconoscono da soli: scheda che rallenta per il caldo o perche glielo chiede l'alimentatore, memoria video piena. Contano solo se durano.
        internal const int Warm = 80; // sotto questi gradi una scheda che frena non lo fa per il caldo: sui portatili puo essere solo la corrente divisa con il processore
        public string Trouble { get { return Bad(int.MaxValue); } }
        // last = quanti sguardi contare, partendo dall'ultimo: tutta la partita, oppure solo adesso.
        string Bad(int last)
        {
            Func<List<int>, List<int>> end = l => l.Skip(Math.Max(0, l.Count - last)).ToList();
            lock (card)
            {
                var power = end(low); if (power.Count >= 5 && power.Count(x => x == 1) > power.Count / 2) return "corrente"; if (power.Count >= 5 && power.Count(x => x == 2) > power.Count / 2) return "risparmio";
                var burn = end(hot); var deg = end(heat); if (burn.Count >= 5 && burn.Average() > 0.3 && (deg.Count == 0 || deg.Max() >= Warm)) return "caldo"; var stop = end(held); if (stop.Count >= 5 && stop.Average() > 0.3) return "alimentatore";
                var room = end(full); return room.Count >= 5 && room.OrderBy(x => x).ElementAt(room.Count / 2) >= 95 ? "memoria" : "";
            }
        }
        public static string TroubleTitle(string t) { return t == "corrente" ? "Hai giocato a batteria" : t == "risparmio" ? "Il risparmio energia era acceso" : t == "caldo" ? "La scheda video rallenta per il caldo" : t == "alimentatore" ? "Qualcosa fa rallentare la scheda video" : t == "freno-processore" ? "Il processore era tenuto a freno" : t == "ram" ? "La memoria del PC era quasi finita" : "La memoria della scheda video è piena"; }
        public static string TroubleAdvice(string t) { return t == "corrente" ? Juice.Why(1) : t == "alimentatore" ? "L'ordine non viene dalla scheda: di solito viene dall'alimentatore, o dal cavo che le porta corrente. Su un fisso, a PC spento e staccato dalla presa, controlla che i suoi cavi siano infilati fino in fondo. Su un portatile usa il suo caricatore originale. Se continua, fallo guardare a un tecnico." : t == "risparmio" ? Juice.Why(2) : t == "freno-processore" ? "Windows gli ha tolto velocità mentre giocavi. Di solito è il caldo; sui portatili anche la batteria o un caricatore debole. Pulisci ventole e prese d'aria, e gioca con la corrente attaccata." : t == "ram" ? "Quando finisce, Windows usa il disco e il gioco scatta. Chiudi il browser e i programmi che ne occupano di più prima di giocare." : t == "caldo" ? "Si frena da sola per proteggersi. Togli la polvere da ventole e prese d'aria e lascia spazio attorno al PC: è il modo più sicuro di recuperare FPS." : "Quando è piena il gioco va a scatti. Nel gioco abbassa le texture di un livello: spesso è l'unica cosa che serve."; }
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
                case "processore": return "La scheda video aspetta. Aiutano: chiudere i programmi pesanti, la memoria alla sua velocità e, nel gioco, meno distanza visiva, folla e traffico.";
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
        // Low... = lo stesso conto sui momenti peggiori. From e To: la prima e l'ultima partita contate. Mixed = nel mezzo OkCapo ha cambiato anche altro.
        public class Verdict { public int With, Without; public double Gain, Margin, LowGain, LowMargin, Before, After, LowBefore, LowAfter; public bool Known, Real, LowKnown, LowReal, Mixed; public DateTime From, To; }
        // before = senza preparare, after = con il PC preparato. Torna falso se i numeri non bastano.
        internal static bool Weigh(List<double> a, List<double> b, out double ma, out double mb, out double gain, out double margin)
        {
            ma = mb = gain = margin = 0; if (a.Count < 3 || b.Count < 3 || a.Concat(b).Any(x => x <= 0 || double.IsNaN(x) || double.IsInfinity(x))) return false; ma = a.Average(); mb = b.Average(); Func<List<double>, double, double> var2 = (l, m) => l.Sum(x => (x - m) * (x - m)) / (l.Count - 1);
            int free = a.Count + b.Count - 2; double[] t = { 2.776, 2.571, 2.447, 2.365, 2.306, 2.262, 2.228, 2.201, 2.179, 2.160, 2.145 }; double k = t[Math.Min(t.Length - 1, free - 4)], pooled = ((a.Count - 1) * var2(a, ma) + (b.Count - 1) * var2(b, mb)) / free;
            gain = (mb - ma) / ma * 100; margin = Math.Max(2, k * Math.Sqrt(pooled * (1.0 / a.Count + 1.0 / b.Count)) / ma * 100); return true;
        }
        // Prima della 4.4 il guardiano preparava il PC anche con "Gioca senza preparare": quelle partite non sono un confronto onesto e non si contano.
        static DateTime Fair { get { DateTime d; return DateTime.TryParseExact(Store.Pref("senza-dal", ""), "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue; } }
        // Partite con dentro una prova da sola: per un pezzo il freno era spento, quindi non dicono quanto aiuta preparare il PC.
        public static void Mix(DateTime when) { try { var l = Store.Pref("partite-miste", "").Split('|').Where(x => x.Length > 0).ToList(); l.Add(when.Ticks.ToString(CultureInfo.InvariantCulture)); Store.SetPref("partite-miste", string.Join("|", l.Skip(Math.Max(0, l.Count - 40)).ToArray())); } catch (Exception e) { Store.Log("Partita mista: " + e.Message); } }
        static HashSet<string> Mixed { get { return new HashSet<string>(Store.Pref("partite-miste", "").Split('|')); } }
        // Da quando, per questo gioco, si contano solo i momenti in partita. Le partite di prima hanno dentro anche i menu: non si mettono a confronto con quelle nuove.
        public static DateTime Pure(string game) { DateTime d; return DateTime.TryParseExact(Store.Pref("solo-partita-dal|" + game, ""), "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue; }
        public static void Purely(FpsResult r, bool pure)
        {
            bool had = Pure(r.Game) != DateTime.MinValue; if (pure && !had) Store.SetPref("solo-partita-dal|" + r.Game, r.When.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)); else if (!pure && had) Mix(r.When);
        }
        public static void Honest() { try { if (Store.Pref("senza-dal", "") == "") Store.SetPref("senza-dal", All().Any(m => !m.Boost) ? DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) : "0"); } catch (Exception e) { Store.Log("Confronto: " + e.Message); } }
        // Partite buone per un confronto: con una media vera, senza prove dentro e, dove si sa, contate solo in partita.
        internal static bool Fairly(FpsResult r) { return Fairly(new[] { r }).Count == 1; }
        internal static List<FpsResult> Fairly(IEnumerable<FpsResult> all) { var mixed = Mixed; return all.GroupBy(r => r.Game).SelectMany(g => { var from = Pure(g.Key); return g.Where(r => Whole(r) && r.When >= from && !mixed.Contains(r.When.Ticks.ToString(CultureInfo.InvariantCulture))); }).ToList(); }
        // Le partite della prova della grafica di FiveM: li cambia la grafica, quindi non dicono quanto aiuta preparare il PC.
        const string Other = "partite-grafica";
        internal static void Aside(DateTime when) { try { var l = Store.Pref(Other, "").Split('|').Where(x => x.Length > 0).ToList(); l.Add(when.Ticks.ToString(CultureInfo.InvariantCulture)); Store.SetPref(Other, string.Join("|", l.Skip(Math.Max(0, l.Count - 60)).ToArray())); } catch (Exception e) { Store.Log("Partita della prova: " + e.Message); } }
        // Una partita senza una media vera non si conta, nemmeno nel numero che si dice alla persona.
        static bool Whole(FpsResult x) { return x.Average > 0 && !double.IsInfinity(x.Average); }
        // Le modifiche che non spostano gli FPS: se cambiano nel mezzo, il confronto vale lo stesso.
        static readonly HashSet<string> Harmless = new HashSet<string> { "suggerimenti", "trasparenza", "animazioni", "tasti", "mouse" };
        internal static bool Changed(DateTime from, DateTime to) { try { return Store.All().Any(k => k.When > from && k.When < to && !Harmless.Contains(k.Id)); } catch (Exception e) { Store.Log("Confronto: " + e.Message); return false; } }
        public static Verdict Compare(IEnumerable<FpsResult> all)
        {
            var mixed = Mixed; mixed.UnionWith(Store.Pref(Other, "").Split('|')); all = all.Where(x => !mixed.Contains(x.When.Ticks.ToString(CultureInfo.InvariantCulture))).ToList(); all = all.GroupBy(x => x.Game).SelectMany(g => { var from = Pure(g.Key); return g.Where(x => x.When >= from); }).OrderBy(x => x.When).ToList(); var since = Fair; var a = all.Where(x => !x.Boost && x.When >= since && Whole(x)).ToList(); var b = all.Where(x => x.Boost && Whole(x)).ToList(); if (a.Count > 8) a = a.Skip(a.Count - 8).ToList(); if (b.Count > 8) b = b.Skip(b.Count - 8).ToList();
            var v = new Verdict { With = b.Count, Without = a.Count }; v.Known = Weigh(a.Select(x => x.Average).ToList(), b.Select(x => x.Average).ToList(), out v.Before, out v.After, out v.Gain, out v.Margin); if (!v.Known) return v;
            v.Real = Math.Abs(v.Gain) > v.Margin; v.From = a.Concat(b).Min(x => x.When); v.To = a.Concat(b).Max(x => x.When); v.Mixed = Changed(v.From, v.To);
            v.LowKnown = Weigh(a.Select(x => x.Low).ToList(), b.Select(x => x.Low).ToList(), out v.LowBefore, out v.LowAfter, out v.LowGain, out v.LowMargin); v.LowReal = v.LowKnown && Math.Abs(v.LowGain) > v.LowMargin; return v;
        }
    }
}
