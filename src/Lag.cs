using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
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
        public MouseMeter(Window w)
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(w).Handle); if (source == null) throw new Friendly("La finestra non è pronta: riprova.");
            if (!RegisterRawInputDevices(new[] { new Device { Page = 1, Usage = 2, Target = source.Handle } }, 1, (uint)Marshal.SizeOf(typeof(Device)))) throw new Friendly("Windows non mi lascia ascoltare il mouse.");
            source.AddHook(Hook);
        }
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) { if (msg == 0xFF && at.Count < 200000) at.Add(Stopwatch.GetTimestamp()); return IntPtr.Zero; }
        public int Heard { get { return at.Count; } }
        // Il mezzo secondo con piu messaggi: chi muove il mouse si ferma e riparte, e le pause non contano.
        public int Rate() { return Best(at, Stopwatch.Frequency); }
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
        public bool Vsync, ForGame, Lowest, NoCache; public int Dlss;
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
                var n = new Nv { ForGame = profiles.Count > 0, Vsync = read(VsyncId) == ForceOn }; var cap = read(CapId); if (cap != null && cap.Value > 0 && cap.Value <= 1023) n.Cap = (int)cap.Value; n.Lowest = read(0x1057EB71) == 4; n.NoCache = read(0x00198FFF) == 0; var ai = read(0x10E41DF3); n.Dlss = ai == null || ai.Value > 20 ? 0 : (int)ai.Value; return n;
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
        const int Points = 150;
        public static Trail From(IList<double[]> seconds) // ogni voce: durata in secondi, immagini
        {
            var t = new Trail { Seconds = seconds.Sum(x => x[0]) }; if (t.Seconds < 60) return null; double step = Math.Max(1, t.Seconds / Points), time = 0, frames = 0;
            double at = 0; t.Worst = double.MaxValue; foreach (var x in seconds) { if (x[0] > 0.2 && x[1] / x[0] < t.Worst) { t.Worst = x[1] / x[0]; t.WorstAt = at + x[0] / 2; } at += x[0]; } // il secondo peggiore resta vero anche se la linea è una media
            foreach (var x in seconds) { time += x[0]; frames += x[1]; if (time >= step) { t.Fps.Add(frames / time); time = frames = 0; } }
            if (t.Fps.Count < 10) return null; t.Drops = Drop.Find(seconds); return t;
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
        public static bool Spare(string title, string shop, Game g) { return g != null && (shop != null && shop == g.Source || g.Source == "FiveM" && (title == "Steam" || title == "Discord")); }
        public static List<HeavyApp> For(Game g)
        {
            var picked = Picked; var others = picked.Where(t => t.StartsWith("altro:")).Select(t => t.Substring(6)).ToList(); if (others.Count > 0) { var live = new HashSet<string>(Crowd.Now(null).Where(c => c.Closable).Select(c => c.Title)); others = others.Where(live.Contains).ToList(); }
            var known = HeavyApp.Known.Where(a => picked.Contains(a.Title) && !Spare(a.Title, a.Shop, g) && a.IsRunning && Shown(a)).ToList(); if (known.Any(a => a.Shop != null)) { var busy = Needed(); known.RemoveAll(a => a.Shop != null && busy.Contains(a.Shop)); }
            var game = g == null ? null : g.Pids(); if (game != null && game.Count > 0) { var kin = Family(game, Native.Parents()); known.RemoveAll(a => a.Shop != null || a.Pids().Any(kin.Contains)); } // a gioco gia aperto restano aperti i negozi e chi lo ha avviato
            return known.Concat(others.Select(t => new HeavyApp { Title = t, Names = new string[0], Shut = () => Crowd.Close(t) })).ToList();
        }
        static string FilePath { get { return Path.Combine(Store.Dir, "da-riaprire.txt"); } }
        // Dove sta il programma, per poterlo riaprire. Solo quelli conosciuti, con un file vero, e mai i negozi.
        static string Home(HeavyApp a)
        {
            if (a.Shop != null || a.Names.Length == 0) return null;
            foreach (var p in Process.GetProcessesByName(a.Names[0])) using (p) { var path = Game.PathOf(p.Id); if (path != null && path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0 && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(path)) return path; } return null;
        }
        // Quando chiude da solo, senza che la persona guardi, lascia stare chi sta suonando o e in chiamata. Se non si puo sapere, non chiude niente.
        // asked = la persona ha premuto Gioca: allora resta aperto solo chi usa il microfono. L'audio di Teams e WhatsApp esce da un programma figlio: si risale a chi lo ha aperto.
        public static List<HeavyApp> Quiet(List<HeavyApp> apps, bool asked)
        {
            if (apps.Count == 0) return apps; var loud = Sound.Active(asked); if (loud == null) return asked ? apps : new List<HeavyApp>(); loud = Family(loud, Native.Parents()); var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var id in loud) try { using (var p = Process.GetProcessById(id)) names.Add(p.ProcessName); } catch (Exception) { }
            return apps.Where(a => !(a.Names.Length > 0 ? a.Names.Any(names.Contains) : Crowd.Now(null).Any(c => c.Title == a.Title && c.Pids.Any(loud.Contains)))).ToList();
        }
        // Questi programmi e quelli che li hanno aperti.
        public static HashSet<int> Family(IEnumerable<int> ids, Dictionary<int, int> parents) { var l = new HashSet<int>(ids); foreach (var id in l.ToList()) { int up = id; for (int i = 0; i < 12 && parents.TryGetValue(up, out up) && up > 4; i++) l.Add(up); } return l; }
        // I browser restano in sottofondo anche senza finestre: per loro contano le finestre.
        public static bool Shown(HeavyApp a) { return !a.Gentle || a.Names.Length == 0 || Native.Windows(a.Pids()).Count > 0; }
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int what);
        public static List<string> Close(IEnumerable<HeavyApp> apps, bool remember)
        {
            var done = new List<string>(); var back = new List<string>(); foreach (var a in apps) try { if (!Shown(a)) continue; var home = remember ? Home(a) : null; if (!a.Close()) continue; done.Add(a.Title); if (home != null) back.Add(home); } catch (Exception e) { Store.Log("Non si è chiuso " + a.Title + ": " + e.Message); }
            if (back.Count > 0) try { File.AppendAllLines(FilePath, back, new UTF8Encoding(false)); } catch (IOException) { } return done;
        }
        public static void Fresh() { try { File.Delete(FilePath); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        // Riapre solo cio che ha chiuso OkCapo in questa partita, una volta sola.
        public static int Reopen()
        {
            string[] l; try { if (!File.Exists(FilePath)) return 0; l = File.ReadAllLines(FilePath); File.Delete(FilePath); } catch (IOException) { return 0; } if (!Again || GetSystemMetrics(0x2000) != 0) return 0; int n = 0; // se il PC si sta spegnendo non si riapre niente
            foreach (var x in l.Take(12)) try { if (!File.Exists(x)) continue; var app = HeavyApp.Known.FirstOrDefault(a => a.Shop == null && a.Names.Contains(Path.GetFileNameWithoutExtension(x), StringComparer.OrdinalIgnoreCase)); if (app == null || app.IsRunning && Shown(app)) continue; using (Process.Start(new ProcessStartInfo(x) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(x) })) { } n++; } catch (Exception e) { Store.Log("Non si è riaperto " + x + ": " + e.Message); }
            return n;
        }
    }
}
