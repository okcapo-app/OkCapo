using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Interop;

namespace OkCapoApp
{
    // Quante volte al secondo il mouse parla al PC. Si contano i suoi messaggi mentre la persona lo muove: niente driver, niente impostazioni toccate.
    public class MouseMeter : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size);
        readonly HwndSource source; readonly List<long> at = new List<long>(); bool closed;
        // Durante il controllo del PC si ascolta e basta: se la persona muove il mouse, si impara quanto va. Muovendolo piano il numero viene basso: per questo da qui si puo solo salire, mai dare la colpa.
        static MouseMeter ear; public static void Listen(Window w) { Hush_(); try { ear = new MouseMeter(w); } catch (Friendly) { } } public static void Hush_() { var e = ear; ear = null; if (e != null) e.Dispose(); }
        public static int Learn() { var e = ear; int hz = e == null ? 0 : e.Rate(); return Better(hz, Saved); }
        internal static int Better(int heard, int had) { if (heard >= 900 && heard > had && new[] { 1000, 2000, 4000, 8000 }.Contains(heard)) { Saved = heard; return heard; } return had; }
        public MouseMeter(Window w)
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(w).Handle); if (source == null) throw new Friendly("La finestra non è pronta: riprova.");
            if (!RegisterRawInputDevices(new[] { new Device { Page = 1, Usage = 2, Target = source.Handle } }, 1, (uint)Marshal.SizeOf(typeof(Device)))) throw new Friendly("Windows non mi lascia ascoltare il mouse.");
            source.AddHook(Hook);
        }
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) { if (msg == 0xFF) lock (at) if (at.Count < 200000) at.Add(Stopwatch.GetTimestamp()); return IntPtr.Zero; }
        public int Heard { get { lock (at) return at.Count; } }
        // Il mezzo secondo con piu messaggi: chi muove il mouse si ferma e riparte, e le pause non contano.
        public int Rate() { long[] t; lock (at) t = at.ToArray(); return Best(t, Stopwatch.Frequency); }
        public static int Best(IList<long> t, long perSecond)
        {
            int best = 0; long half = perSecond / 2; for (int a = 0, b = 0; b < t.Count; b++) { while (t[b] - t[a] > half) a++; best = Math.Max(best, b - a + 1); }
            int rate = best * 2; if (rate < 60) return 0; foreach (var x in new[] { 125, 250, 500, 1000, 2000, 4000, 8000 }) if (Math.Abs(rate - x) <= x * 0.18) return x; return rate;
        }
        public void Dispose() { if (closed) return; closed = true; source.RemoveHook(Hook); RegisterRawInputDevices(new[] { new Device { Page = 1, Usage = 2, Flags = 1 } }, 1, (uint)Marshal.SizeOf(typeof(Device))); }
        // Il giudizio sul mouse. Sopra i 2000 giri FiveM puo perdere quasi tutti gli FPS mentre si gira la visuale: difetto aperto, github.com/citizenfx/fivem/issues/4357, ricontrollato il 25/12/2026.
        public static string[] Say(int hz, bool five)
        {
            if (hz == 0) return new[] { "Quante volte al secondo parla al PC?", "Premi Prova e muovi il mouse in fretta per cinque secondi, senza uscire dalla finestra." };
            if (hz > 2300 && five) return new[] { hz + " volte al secondo: per FiveM può essere troppo", "Con i mouse così veloci alcuni giocatori perdono moltissimi FPS mentre girano la visuale. Nel programma del mouse crea un profilo a 1000 Hz solo per FiveM e prova. Negli altri giochi puoi lasciarlo così." };
            if (hz >= 900) return new[] { hz + " volte al secondo: va benissimo", "Aggiunge mezzo millesimo o meno. Non c'è niente da cambiare." };
            return new[] { hz + " volte al secondo: si può migliorare", "Aggiunge circa " + (500.0 / hz).ToString("0.0", CultureInfo.GetCultureInfo("it-IT")) + " millesimi. Se il tuo mouse lo permette, nel suo programma metti 1000 Hz. Se è senza fili, usa il suo ricevitore e non il Bluetooth." };
        }
        public static int Saved { get { int v; return int.TryParse(Store.Pref("mouse-giri", ""), out v) && v > 0 ? v : 0; } set { Store.SetPref("mouse-giri", value > 0 ? value.ToString(CultureInfo.InvariantCulture) : null); } }
    }

    // Le impostazioni del driver NVIDIA che aggiungono ritardo o fermano gli FPS. Si leggono e basta, con le funzioni pubblicate da NVIDIA (github.com/NVIDIA/nvapi).
    public class Nv
    {
        public bool Vsync, ForGame, Lowest, NoCache, Queued; public int Dlss; // Queued = bassa latenza accesa per questo gioco o per tutti, da chiunque tranne NVIDIA di fabbrica
        // Altri freni messi a mano nel pannello. Si dicono solo se il valore e proprio quello, mai per "nessun valore".
        public List<string[]> Extra()
        {
            var l = new List<string[]>(); if (Lowest) l.Add(new[] { "La scheda video è impostata per consumare il minimo", "Può frenare i giochi. Pannello di controllo NVIDIA, Gestisci impostazioni 3D, Modalità gestione alimentazione: scegli “Normale”." });
            if (NoCache) l.Add(new[] { "La memoria degli shader è spenta", "Il gioco può scattare di più ogni volta che vede una zona nuova. Pannello di controllo NVIDIA, Gestisci impostazioni 3D, Dimensioni cache shader: scegli l'impostazione predefinita." });
            if (Dlss == 12 || Dlss == 13) l.Add(new[] { "DLSS è forzato su un modello pesante", "I modelli L e M danno un'immagine migliore ma chiedono di più, soprattutto alle schede RTX 20 e 30. Se ti mancano FPS, nell'app NVIDIA rimetti la voce DLSS su “Consigliato”." }); return l;
        }
        public int Cap; // V-Sync forzato dal pannello, limite di FPS del pannello
        const uint VsyncId = 0x00A879CF, ForceOn = 0x47814940, CapId = 0x10835002;
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern IntPtr Query(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Plain();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Make(out IntPtr s);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int One(IntPtr s);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Two(IntPtr s, out IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int App(IntPtr s, IntPtr name, out IntPtr p, IntPtr app);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Get(IntPtr s, IntPtr p, uint id, IntPtr setting);
        static T F<T>(uint id) where T : class { var p = Query(id); if (p == IntPtr.Zero) throw new EntryPointNotFoundException(); return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T; }
        static void Zero(IntPtr p, int n) { for (int i = 0; i < n; i += 4) Marshal.WriteInt32(p, i, 0); }
        // null = scheda non NVIDIA, oppure il driver non risponde come previsto: allora non si dice niente.
        public static Nv Read(IEnumerable<string> programs)
        {
            IntPtr s = IntPtr.Zero, big = IntPtr.Zero, name = IntPtr.Zero; One bye = null;
            try
            {
                if (F<Plain>(0x0150E828)() != 0) return null; if (F<Make>(0x0694D52E)(out s) != 0) { s = IntPtr.Zero; return null; } bye = F<One>(0xDAD9CFF8); if (F<One>(0x375DBD6B)(s) != 0) return null;
                IntPtr all; if (F<Two>(0xDA8466A0)(s, out all) != 0) return null; big = Marshal.AllocHGlobal(24576); name = Marshal.AllocHGlobal(4096); var profiles = new List<IntPtr>(); var find = F<App>(0xEEE566B2);
                foreach (var x in programs ?? new string[0])
                {
                    if (x.Length > 200) continue; Zero(name, 4096); var c = x.ToCharArray(); Marshal.Copy(c, 0, name, c.Length); IntPtr p; Zero(big, 24576); Marshal.WriteInt32(big, 0x13008); // prima versione della scheda di un programma: 12296 byte
                    if (find(s, name, out p, big) == 0 && p != IntPtr.Zero && !profiles.Contains(p)) profiles.Add(p);
                }
                var get = F<Get>(0x73BF8338); Func<uint, uint?> read = id => { foreach (var p in profiles.Concat(new[] { all })) { Zero(big, 24576); Marshal.WriteInt32(big, 0x13020); if (get(s, p, id, big) == 0 && Marshal.ReadInt32(big, 4100) == unchecked((int)id)) return unchecked((uint)Marshal.ReadInt32(big, 8220)); } return null; };
                var n = new Nv { ForGame = profiles.Count > 0, Vsync = read(VsyncId) == ForceOn }; var cap = read(CapId); if (cap != null && cap.Value > 0 && cap.Value <= 1023) n.Cap = (int)cap.Value; n.Lowest = read(0x1057EB71) == 4; n.NoCache = read(0x00198FFF) == 0; var ai = read(0x10E41DF3); n.Dlss = ai == null || ai.Value > 20 ? 0 : (int)ai.Value; n.Queued = read(Drs.Queue) == 1 && Marshal.ReadInt32(big, 4112) == 0; return n;
            }
            catch (DllNotFoundException) { return null; } catch (EntryPointNotFoundException) { return null; } catch (BadImageFormatException) { return null; }
            finally { if (s != IntPtr.Zero && bye != null) bye(s); if (big != IntPtr.Zero) Marshal.FreeHGlobal(big); if (name != IntPtr.Zero) Marshal.FreeHGlobal(name); }
        }
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ByName([MarshalAs(UnmanagedType.LPStr)] string name, out uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Ask(uint id, IntPtr info);
        // G-SYNC su questo schermo: acceso, spento, oppure null se il driver non lo dice. I codici sono quelli pubblicati da NVIDIA (NvAPI_Disp_GetVRRInfo).
        public static bool? Gsync(string device)
        {
            IntPtr b = IntPtr.Zero; uint id;
            try
            {
                if (string.IsNullOrEmpty(device) || F<Plain>(0x0150E828)() != 0 || F<ByName>(0xAE457190)(device, out id) != 0) return null; b = Marshal.AllocHGlobal(24); Zero(b, 24); Marshal.WriteInt32(b, 24 | 1 << 16);
                if (F<Ask>(0xDF8FDA57)(id, b) != 0) return null; return (Marshal.ReadInt32(b, 4) & 5) != 0; // 1 = attivo adesso, 4 = acceso nel pannello
            }
            catch (DllNotFoundException) { return null; } catch (EntryPointNotFoundException) { return null; } catch (BadImageFormatException) { return null; } finally { if (b != IntPtr.Zero) Marshal.FreeHGlobal(b); }
        }
        // Il V-Sync del pannello NVIDIA non e sempre un errore: con G-SYNC molti lo tengono acceso apposta.
        public static string[] SyncSay(bool? gsync)
        {
            if (gsync == true) return new[] { "V-Sync del pannello NVIDIA acceso, insieme a G-SYNC", "Insieme possono andare bene: l'immagine non si strappa. Tieni gli FPS un po' sotto gli Hz dello schermo. Se vuoi il ritardo più basso possibile, spegnilo." };
            return new[] { "Il pannello NVIDIA forza il V-Sync", (gsync == null ? "Se usi G-SYNC può andare bene così. Se non lo usi, riportalo" : "Aggiunge ritardo in tutti i giochi. Riportalo") + " su “Usa impostazione applicazione 3D”: Pannello di controllo NVIDIA, Gestisci impostazioni 3D, Sincronizzazione verticale." };
        }
        // I programmi del gioco, solo per nome: servono a trovare la sua scheda nel driver.
        public static List<string> Programs(Game g)
        {
            var l = new List<string>(); if (g == null) return l; if (g.Source == "FiveM") return (Drs.Own("fivem") ?? new List<string>()).Concat(new[] { "FiveM.exe" }).ToList();
            try { if (!string.IsNullOrEmpty(g.Folder) && Directory.Exists(g.Folder)) foreach (var d in new[] { g.Folder }.Concat(Directory.GetDirectories(g.Folder).Take(40)).Concat(Directory.GetDirectories(g.Folder).Take(40).Select(x => Path.Combine(x, @"Binaries\Win64")).Where(Directory.Exists))) l.AddRange(Directory.GetFiles(d, "*.exe").Select(Path.GetFileName)); } catch (Exception) { }
            return l.Distinct(StringComparer.OrdinalIgnoreCase).Take(60).ToList();
        }
    }

    // Quanto passa, all'incirca, da quando muovi il mouse a quando l'immagine cambia. E un conto fatto con numeri veri di questo PC, non una misura:
    // per misurarlo davvero serve uno strumento sullo schermo. Restano fuori monitor, gioco e internet.
    public class Lag
    {
        public double Mouse, Game, Queue, Sync, Screen; public bool KnowsMouse; public double Total { get { return Mouse + Game + Queue + Sync + Screen; } }
        public static Lag Of(int mouse, double fps, string state, bool vsync, int hz)
        {
            if (fps <= 0 || hz <= 0) return null; double frame = 1000 / fps;
            return new Lag { KnowsMouse = mouse > 0, Mouse = 500.0 / (mouse > 0 ? mouse : 500), Game = frame * 1.5, Queue = state == "scheda" ? frame : 0, Sync = vsync ? 1000.0 / hz : 0, Screen = 500.0 / hz }; // in media si aspetta mezza immagine, poi una per disegnarla
        }
        // Di quanti millesimi scende se si sistema una cosa sola.
        public static double Gain(Lag a, Lag b) { return a == null || b == null ? 0 : a.Total - b.Total; }
    }

    // L'andamento degli FPS durante una partita: pochi numeri, solo dell'ultima, per disegnare la linea.
    public class Trail
    {
        public double Seconds, Worst, WorstAt; public List<double> Fps = new List<double>(); public List<Drop> Drops = new List<Drop>();
        public List<double> Cuts = new List<double>(); // i secondi in cui c'era un menu o un caricamento, tolti
        const int Points = 150;
        public static Trail From(IList<double[]> seconds, double warm = Drop.Warm) // ogni voce: durata in secondi, immagini
        {
            var t = new Trail { Seconds = seconds.Sum(x => x[0]) }; if (t.Seconds < 60) return null; double step = Math.Max(1, t.Seconds / Points), time = 0, frames = 0;
            double at = 0; t.Worst = double.MaxValue; foreach (var x in seconds) { if (x[0] > 0.2 && x[1] / x[0] < t.Worst) { t.Worst = x[1] / x[0]; t.WorstAt = at + x[0] / 2; } at += x[0]; } // il secondo peggiore resta vero anche se la linea è una media
            foreach (var x in seconds) { time += x[0]; frames += x[1]; if (time >= step) { t.Fps.Add(frames / time); time = frames = 0; } }
            if (t.Fps.Count < 10) return null; t.Drops = Drop.Find(seconds, warm); return t;
        }
        public void Save(string game) { Store.SetPref("andamento|" + game, Seconds.ToString("0", CultureInfo.InvariantCulture) + ";" + string.Join(" ", Fps.Select(x => x.ToString("0", CultureInfo.InvariantCulture)).ToArray()) + ";" + Worst.ToString("0", CultureInfo.InvariantCulture) + " " + WorstAt.ToString("0", CultureInfo.InvariantCulture)); }
        public static void Forget(string game) { Store.SetPref("andamento|" + game, null); Store.SetPref("cali|" + game, null); }
        public static Trail Load(string game)
        {
            var p = Store.Pref("andamento|" + game, "").Split(';'); double s, v; if (p.Length != 3 || !double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out s)) return null;
            var t = new Trail { Seconds = s }; foreach (var x in p[1].Split(' ')) if (double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0 && v < 5000) t.Fps.Add(v); var w = p[2].Split((char)32); double b; if (w.Length != 2 || !double.TryParse(w[0], NumberStyles.Float, CultureInfo.InvariantCulture, out v) || !double.TryParse(w[1], NumberStyles.Float, CultureInfo.InvariantCulture, out b)) return null; t.Worst = v; t.WorstAt = b; return t.Fps.Count < 10 || s < 60 ? null : t;
        }
    }

    // Chiude i programmi scelti anche quando il gioco lo apre la persona, e se vuole li riapre alla fine. Parte spento: lo accende chi vuole.
    public static class Sweep
    {
        public static bool On { get { return Store.Pref("chiudi-sempre", "") == "si"; } set { Store.SetPref("chiudi-sempre", value ? "si" : null); } }
        public static bool Again { get { return Store.Pref("riapri", "") == "si"; } set { Store.SetPref("riapri", value ? "si" : null); } }
        public static string[] Picked { get { var raw = Store.Pref("chiudi", null); return raw == null ? HeavyApp.Default : raw.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries); } }
        // Con FiveM, Steam e Discord restano aperti: alcuni server li vogliono per riconoscerti. Il negozio da cui parte il gioco non si chiude mai.
        // Un negozio con un suo gioco aperto serve a quel gioco.
        static HashSet<string> Needed()
        {
            var l = new HashSet<string>(); var paths = new List<string>(); foreach (var p in Process.GetProcesses()) using (p) { var s = Game.PathOf(p.Id); if (s != null) paths.Add(s); }
            foreach (var g in Game.All()) if (!l.Contains(g.Source) && !string.IsNullOrEmpty(g.Folder)) { var root = Native.RealFolder(g.Folder).TrimEnd((char)92) + (char)92; if (paths.Any(s => s.StartsWith(root, StringComparison.OrdinalIgnoreCase))) l.Add(g.Source); } return l;
        }
        // Un gioco EA o Ubisoft preso su Steam o Epic apre lo stesso il programma della sua casa: chiuderlo un attimo prima lo fa partire male. Si guardano solo i nomi dei file, in cima alla sua cartella.
        internal static bool Leans(Game g, string shop)
        {
            if (g == null || shop != "EA" && shop != "Ubisoft" || string.IsNullOrEmpty(g.Folder)) return false;
            try
            {
                if (!Directory.Exists(g.Folder)) return false; if (shop == "EA" && File.Exists(Path.Combine(g.Folder, @"__Installer\installerdata.xml"))) return true;
                var mark = shop == "EA" ? new Regex(@"^EAAntiCheat|^EALink|^activation(64|\.x\d\d\.dll)", RegexOptions.IgnoreCase) : new Regex(@"^(uplay_install\.manifest|(upc|uplay)_r\d.*\.dll)$", RegexOptions.IgnoreCase); return new DirectoryInfo(g.Folder).EnumerateFileSystemInfos().Any(x => mark.IsMatch(x.Name));
            }
            catch (Exception) { return true; } // non si vede: meglio lasciarlo aperto
        }
        public static bool Spare(string title, string shop, Game g) { return g != null && (shop != null && (shop == g.Source || shop == "Riot" && g.IsRiot || Leans(g, shop)) || g.Source == "FiveM" && (title == "Steam" || title == "Discord")); }
        public static List<HeavyApp> For(Game g)
        {
            var picked = Picked; var others = picked.Where(t => t.StartsWith("altro:")).Select(t => t.Substring(6)).ToList(); if (others.Count > 0) { var live = new HashSet<string>(Crowd.Now(null).Where(c => c.Closable).Select(c => c.Title)); others = others.Where(live.Contains).ToList(); }
            var known = HeavyApp.Known.Where(a => picked.Contains(a.Title) && !Spare(a.Title, a.Shop, g) && a.IsRunning && Shown(a)).ToList(); if (known.Any(a => a.Shop != null)) { var busy = Needed(); known.RemoveAll(a => a.Shop != null && busy.Contains(a.Shop)); }
            var game = g == null ? null : g.Pids(); if (game != null && game.Count > 0) { var kin = Family(game, Native.Parents()); known.RemoveAll(a => a.Shop != null || a.Pids().Any(kin.Contains)); } // a gioco gia aperto restano aperti i negozi e chi lo ha avviato
            return known.Concat(others.Select(Other)).ToList();
        }
        static HeavyApp Other(string title) { var a = new HeavyApp { Title = title, Names = new string[0] }; a.Shut = () => Crowd.Close(title, a.Pressed); return a; }
        static string FilePath { get { return Path.Combine(Store.Dir, "da-riaprire.txt"); } }
        // Dove sta il programma, per poterlo riaprire. Solo quelli conosciuti, con un file vero, e mai i negozi.
        static List<string> Home(HeavyApp a)
        {
            var l = new List<string>(); if (a.Shop != null || a.Names.Length == 0) return l;
            foreach (var id in a.Pids()) { var path = Game.PathOf(id); if (path != null && path.EndsWith("\\" + a.Names[0] + ".exe", StringComparison.OrdinalIgnoreCase) && path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0 && !l.Contains(path, StringComparer.OrdinalIgnoreCase) && File.Exists(path)) l.Add(path); } return l;
        }
        // Se non si riesce a sapere cosa sta succedendo, si chiudono solo questi: non suonano, non telefonano e non hanno lavori della persona.
        static readonly string[] harmless = { "Epic Games", "Riot Client", "Adobe Creative Cloud" };
        // Le prove mettono qui letture finte: chi suona (vero = microfono), chi e un gioco, FiveM aperto, l'elenco dei processi e la pausa fra uno sguardo e l'altro.
        internal static Func<bool, HashSet<int>> Ears = Sound.Sure; internal static Func<string, string, bool> Plays = Game.Alive; internal static Func<bool> Five = () => Game.PidsOf("fivem").Count > 0; internal static Func<Dictionary<long, Busy.One>> Look = Busy.Photo; internal static int Pause = 2000;
        // Chi si puo chiudere adesso senza fare danni. why = chi resta aperto e perche, a parole semplici (titolo, motivo). Nel dubbio resta aperto. asked = l'ha premuto la persona.
        public static List<HeavyApp> Safe(List<HeavyApp> apps, bool asked, Dictionary<string, string> why)
        {
            var l = new List<HeavyApp>(apps); if (l.Count == 0) return l; foreach (var a in l) a.Pressed = asked;
            Action<Func<HeavyApp, bool>, string> stay = (who, text) => { foreach (var a in l.Where(who).ToList()) { l.Remove(a); if (why != null) why[a.Title] = text; } };
            var body = Serving(l, stay); if (body == null) return l;
            stay(a => Door.Asks(body[a]), "ti sta chiedendo una cosa"); stay(a => a.Whole && !Door.Google(a.Pids()), "non è il Chrome di Google, e le pagine potrebbero non tornare"); stay(a => a.Single && Native.Windows(a.Pids()).Count > 1, "ha più finestre aperte, e potrebbero non tornare tutte"); stay(a => (a.Whole || a.Single) && Native.Windows(a.Pids()).Any(Door.Lone), "ha un'app aperta in una finestra sua, e non tornerebbe"); stay(a => Native.Windows(body[a]).Any(h => Door.Aside(h)), "è aperto sul secondo schermo");
            if (!asked) stay(a => a.Names.Length == 0 && Native.Windows(body[a]).Count == 0, "è acceso senza finestre, e può servire"); // una VPN, una copia, un invio
            try { var hard = Writing(l, body); stay(hard.Contains, "sta scaricando o copiando"); } catch (Exception e) { Store.Log("Non riesco a vedere chi sta scaricando: " + e.Message); stay(a => !harmless.Contains(a.Title), "non riesco a capire cosa sta facendo"); }
            return l;
        }
        // Chi serve proprio adesso: a un gioco, a una chiamata, alla musica. Torna ogni programma con i suoi pezzi, o null se i processi non si leggono.
        static Dictionary<HeavyApp, HashSet<int>> Serving(List<HeavyApp> l, Action<Func<HeavyApp, bool>, string> stay)
        {
            Dictionary<HeavyApp, HashSet<int>> body;
            try
            {
                var photo = Look(); var up = Native.Parents(); body = Bodies(l, photo, up);
                var game = Family(photo.Where(x => x.Key > 4 && Plays(x.Value.Name, Game.PathOf((int)x.Key))).Select(x => (int)x.Key).ToList(), up); stay(a => body[a].Overlaps(game), "ha un gioco aperto");
                if (l.Any(a => a.Shop != null)) { var busy = Needed(); stay(a => a.Shop != null && busy.Contains(a.Shop), "ha un gioco aperto"); } if (Five()) stay(a => a.Title == "Steam" || a.Title == "Discord", "serve a FiveM");
            }
            catch (Exception e) { Store.Log("Non riesco a guardare chi si può chiudere: " + e.Message); stay(a => !harmless.Contains(a.Title), "non riesco a capire cosa sta facendo"); return null; }
            // Tutte e due le direzioni: chi ascolta con il microfono muto e in chiamata lo stesso.
            HashSet<int> talk = Ears(true), play = Ears(false); if (talk != null) stay(a => body[a].Overlaps(talk), "sta suonando o è in chiamata"); if (play != null) stay(a => body[a].Overlaps(play), "sta suonando o è in chiamata");
            if (talk == null || play == null) stay(a => !harmless.Contains(a.Title), "non riesco a sentire se sta suonando"); return body;
        }
        // Un secondo sguardo subito prima di chiudere: dal primo puo essere passato un minuto, e intanto puo essere arrivata una chiamata o essersi aperto il gioco.
        static bool Still(HeavyApp a) { var l = new List<HeavyApp> { a }; Serving(l, (who, text) => { if (l.Count > 0 && who(a)) { l.Clear(); Store.Log(a.Title + " resta aperto: nel frattempo " + text); } }); return l.Count > 0; }
        // Chi resta aperto e perche, in una frase.
        public static string Told(Dictionary<string, string> why) { return why.Count == 0 ? "" : (why.Count == 1 ? "Resta aperto: " : "Restano aperti: ") + string.Join("; ", why.Select(x => x.Key + ", " + x.Value).ToArray()) + "."; }
        // Ogni programma con tutti i suoi pezzi, anche quelli con un altro nome: le pagine e l'audio di WhatsApp e Teams escono da programmi figli. Se un figlio e un altro programma conosciuto, non e un pezzo suo.
        static Dictionary<HeavyApp, HashSet<int>> Bodies(List<HeavyApp> apps, Dictionary<long, Busy.One> photo, Dictionary<int, int> up)
        {
            var d = new Dictionary<HeavyApp, HashSet<int>>(); var kids = up.ToLookup(x => x.Value, x => x.Key); var crowd = apps.Any(a => a.Names.Length == 0) ? Crowd.Now(null) : null; var others = new HashSet<string>(HeavyApp.Known.SelectMany(a => a.Names).Select(n => n + ".exe"), StringComparer.OrdinalIgnoreCase);
            foreach (var a in apps)
            {
                if (a.Names.Length == 0) { d[a] = new HashSet<int>(crowd.Where(c => c.Title == a.Title).SelectMany(c => c.Pids)); continue; } var all = a.Pids(); var todo = new Queue<int>(all);
                while (todo.Count > 0) { int at = todo.Dequeue(); Busy.One dad, kid; if (!photo.TryGetValue(at, out dad)) continue; foreach (int k in kids[at]) if (photo.TryGetValue(k, out kid) && kid.Born >= dad.Born && !others.Contains(kid.Name) && all.Add(k)) todo.Enqueue(k); } d[a] = all;
            }
            return d;
        }
        // Chi scrive piu di un mega al secondo in tre sguardi di fila sta scaricando, copiando o mandando qualcosa. Si guardano solo le scritture: Discord, anche fermo, legge di continuo.
        static HashSet<HeavyApp> Writing(List<HeavyApp> apps, Dictionary<HeavyApp, HashSet<int>> body)
        {
            var hot = new HashSet<HeavyApp>(apps); if (hot.Count == 0) return hot; var clock = Stopwatch.StartNew(); var old = Look();
            for (int i = 0; i < 3 && hot.Count > 0; i++)
            {
                Thread.Sleep(Pause); var now = Look(); double limit = 1048576 * clock.Elapsed.TotalSeconds; clock.Restart();
                hot.RemoveWhere(a => body[a].Sum(id => { Busy.One x, y; return !now.TryGetValue(id, out x) ? 0 : !old.TryGetValue(id, out y) || y.Born != x.Born ? 0 : Math.Max(0, x.Write - y.Write); }) <= limit); old = now;
            }
            return hot;
        }
        // Questi programmi e quelli che li hanno aperti.
        public static HashSet<int> Family(IEnumerable<int> ids, Dictionary<int, int> parents) { var l = new HashSet<int>(ids); foreach (var id in l.ToList()) { int up = id; for (int i = 0; i < 12 && parents.TryGetValue(up, out up) && up > 4; i++) l.Add(up); } return l; }
        // I browser restano in sottofondo anche senza finestre: per loro contano le finestre.
        public static bool Shown(HeavyApp a) { return !a.Gentle || a.Names.Length == 0 || Native.Windows(a.Pids()).Count > 0; }
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int what);
        public static List<string> Close(IEnumerable<HeavyApp> apps, bool remember)
        {
            // Si segna prima di chiudere, programma per programma: se manca la corrente a meta si sa cosa riaprire, e se non si riesce a segnarlo non si chiude. Chi ha fatto una domanda resta segnato, perche la persona puo dirgli di si dopo.
            var done = new List<string>(); foreach (var a in apps) try { if (!Shown(a) || !Still(a)) continue; var home = remember ? Home(a) : new List<string>(); Mark(home, true); if (a.Close()) done.Add(a.Title); else if (!a.Asking) Mark(home, false); } catch (Exception e) { Store.Log("Non si è chiuso " + a.Title + ": " + e.Message); } return done;
        }
        // Aggiunge al foglio dei programmi da riaprire, o toglie chi alla fine e rimasto aperto.
        static void Mark(List<string> home, bool on)
        {
            if (home.Count == 0) return; var l = Due ? File.ReadAllLines(FilePath).ToList() : new List<string>(); if (on) l.AddRange(home); else foreach (var h in home) { int i = l.LastIndexOf(h); if (i >= 0) l.RemoveAt(i); }
            if (l.Count == 0) File.Delete(FilePath); else Store.WriteSafely(FilePath, string.Join("\r\n", l.ToArray()) + "\r\n");
        }
        // C'e qualcosa da riaprire alla fine?
        public static bool Due { get { return File.Exists(FilePath); } }
        // Si ricomincia da capo. Un browser chiuso e mai riaperto resta segnato a parte, per poter rimettere le sue pagine.
        public static void Fresh() { try { if (!Due) return; Keep(File.ReadAllLines(FilePath)); File.Delete(FilePath); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        // Riapre solo cio che ha chiuso OkCapo in questa partita, una volta sola.
        public static int Reopen()
        {
            string[] l = null; if (!Due) return 0; for (int i = 0; l == null; i++) try { l = File.ReadAllLines(FilePath); } catch (Exception e) { if (i >= 20) { Store.Log("Elenco da riaprire non letto: " + e.Message); return 0; } Thread.Sleep(50); } // un antivirus puo tenerlo per un attimo
            bool leaving = Leaving(); try { if (Again && leaving) Keep(l); File.Delete(FilePath); } catch (IOException) { } catch (UnauthorizedAccessException) { } return !Again || leaving ? 0 : Open(l); // se il PC si sta spegnendo non si riapre niente. Un foglio che non si cancella non impedisce di riaprire
        }
        internal static Func<bool> Leaving = () => GetSystemMetrics(0x2000) != 0;
        // Solo programmi conosciuti, che adesso non sono gia aperti. Dal foglio arriva il percorso: le parole con cui si aprono stanno in Door.
        // Un browser che a fine partita sta ancora chiedendo "Vuoi uscire?" resta segnato: se la persona dice di si dopo, le pagine si possono rimettere.
        static int Open(IEnumerable<string> paths)
        {
            int n = 0; var go = new List<string[]>(); foreach (var x in paths.Take(12)) try { var app = HeavyApp.Known.FirstOrDefault(a => a.Shop == null && a.Names.Contains(Path.GetFileNameWithoutExtension(x), StringComparer.OrdinalIgnoreCase)); if (app == null) continue; if (app.IsRunning && Shown(app)) { if (Door.Pages(x) && Door.Asks(app.Pids())) Keep(new[] { x }); continue; } var way = Door.Way(x).Concat(new[] { x }).ToArray(); if (File.Exists(way[0]) && !go.Any(w => w[0].Equals(way[0], StringComparison.OrdinalIgnoreCase))) go.Add(way); } catch (Exception e) { Store.Log("Non si è riaperto " + x + ": " + e.Message); }
            foreach (var w in go) try { Door.Run(w[0], w[1]); n++; } catch (Exception e) { Store.Log("Non si è riaperto " + w[0] + ": " + e.Message); try { Keep(new[] { w[2] }); } catch (Exception) { } } return n; // un browser che non parte resta segnato: le sue pagine si possono ancora rimettere
        }
        // ---- il PC si e spento a meta partita: le pagine del browser sono ancora li, finche nessuno lo apre
        static string PagesPath { get { return Path.Combine(Store.Dir, "pagine-di-prima.txt"); } }
        static void Keep(IEnumerable<string> l) { var p = (File.Exists(PagesPath) ? File.ReadAllLines(PagesPath) : new string[0]).Concat(l).Where(Door.Pages).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(); if (p.Length > 0) Store.WriteSafely(PagesPath, string.Join("\r\n", p) + "\r\n"); }
        // I browser che possono ancora rimettere le pagine di prima, per nome. Vuoto quando la persona li ha aperti da sola: allora il segno si toglie.
        public static List<string> Lost()
        {
            var none = new List<string>();
            try
            {
                if (!Due && !File.Exists(PagesPath) || Turbo.Mine || Turbo.Elsewhere) return none; if (Due && File.GetLastWriteTime(FilePath) < Round.Entered()) Fresh(); // scritto prima di entrare in Windows: quella partita non puo essere ancora aperta
                // Dopo tre giorni non sono piu le pagine di prima: la persona ha gia fatto da se.
                if (!File.Exists(PagesPath)) return none; if (File.GetLastWriteTime(PagesPath) < DateTime.Now.AddDays(-3)) { File.Delete(PagesPath); return none; } var l = File.ReadAllLines(PagesPath).Where(x => Door.Pages(x) && File.Exists(x)).Select(x => HeavyApp.Known.First(a => a.Names.Contains(Path.GetFileNameWithoutExtension(x), StringComparer.OrdinalIgnoreCase))).Distinct().ToList(); if (!l.Any(a => Door.Asks(a.Pids()))) { l.RemoveAll(a => a.IsRunning && Shown(a)); if (l.Count == 0) File.Delete(PagesPath); return l.Select(a => a.Title).ToList(); } return none;
            }
            catch (Exception e) { Store.Log("Pagine di prima non lette: " + e.Message); return none; }
        }
        // Il pulsante "Riapri le pagine di prima".
        public static int Restore() { try { if (!File.Exists(PagesPath)) return 0; var l = File.ReadAllLines(PagesPath); File.Delete(PagesPath); return Open(l.Where(Door.Pages)); } catch (IOException) { return 0; } catch (UnauthorizedAccessException) { return 0; } }
    }
}
