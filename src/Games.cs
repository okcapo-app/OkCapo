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
using System.Web.Script.Serialization;

namespace OkCapoApp
{
    // Un programma che si puo chiudere prima di giocare.
    public class HeavyApp
    {
        public string Title;
        public string[] Names;
        public bool Gentle;   // solo chiusura normale, mai forzata: potrebbe avere lavori aperti
        public Func<bool> Shut; // un programma qualsiasi: sa chiudersi a modo suo
        public string Shop;   // negozio di giochi: non va chiuso se il gioco parte da li
        public bool Whole;    // si chiude tutto intero con il suo comando Esci, e tornano tutte le finestre: solo Chrome, provato dal vivo. Le finestre in incognito e le app di Chrome no
        public bool Single;   // browser che rimette le pagine solo se aveva una finestra: con di piu non si chiude
        public bool Pressed;  // l'ha chiesto la persona adesso, non e una chiusura che parte da sola
        public bool Asking;   // invece di chiudersi ha fatto una domanda: forse si chiudera dopo
        internal Func<int, bool> Only; // le prove scelgono quali processi guardare, e solo quelli
        public static readonly HeavyApp[] Known =
        {
            new HeavyApp { Title = "Discord", Names = new[] { "Discord" } },
            new HeavyApp { Title = "Spotify", Names = new[] { "Spotify" } },
            new HeavyApp { Title = "Steam", Names = new[] { "steam", "steamwebhelper" }, Shop = "Steam" },
            new HeavyApp { Title = "Epic Games", Names = new[] { "EpicGamesLauncher", "EpicWebHelper" }, Shop = "Epic Games" },
            new HeavyApp { Title = "Google Chrome", Names = new[] { "chrome" }, Gentle = true, Whole = true },
            new HeavyApp { Title = "Microsoft Edge", Names = new[] { "msedge" }, Gentle = true, Single = true },
            new HeavyApp { Title = "Firefox", Names = new[] { "firefox" }, Gentle = true },
            new HeavyApp { Title = "Opera", Names = new[] { "opera" }, Gentle = true, Single = true },
            new HeavyApp { Title = "Brave", Names = new[] { "brave" }, Gentle = true, Single = true },
            new HeavyApp { Title = "WhatsApp", Names = new[] { "WhatsApp", "WhatsApp.Root" } },
            new HeavyApp { Title = "Telegram", Names = new[] { "Telegram" } },
            new HeavyApp { Title = "Signal", Names = new[] { "Signal" } },
            new HeavyApp { Title = "Microsoft Teams", Names = new[] { "ms-teams", "Teams" }, Gentle = true },
            new HeavyApp { Title = "Ubisoft Connect", Names = new[] { "upc", "UbisoftConnect", "UplayWebCore" }, Shop = "Ubisoft" },
            new HeavyApp { Title = "EA app", Names = new[] { "EADesktop" }, Shop = "EA" },
            new HeavyApp { Title = "Battle.net", Names = new[] { "Battle.net" }, Shop = "Battle.net" },
            new HeavyApp { Title = "Riot Client", Names = new[] { "RiotClientServices", "Riot Client" }, Shop = "Riot" },
            new HeavyApp { Title = "Adobe Creative Cloud", Names = new[] { "Creative Cloud", "CCXProcess", "Creative Cloud UI Helper" } }
        };
        // Quelli che quasi nessuno vuole tenere aperti mentre gioca: proposti gia scelti.
        public static readonly string[] Default = { "Epic Games", "Riot Client", "Adobe Creative Cloud", "Microsoft Teams" };

        static readonly int here = Process.GetCurrentProcess().SessionId;
        // Solo i programmi di chi sta usando il PC: non quelli di un altro utente rimasto collegato, e non i browser che un altro programma ha aperto per conto suo.
        List<Process> Running()
        {
            var l = Names.SelectMany(n => Process.GetProcessesByName(n)).ToList(); var odd = Only == null && (Whole || Single) ? Door.Strange(new HashSet<int>(l.Select(p => p.Id))) : null;
            foreach (var p in l.ToList()) { bool mine = false; try { mine = p.SessionId == here && (Only != null ? Only(p.Id) : odd == null || !odd.Contains(p.Id)); } catch (Exception) { } if (!mine) { l.Remove(p); p.Dispose(); } } return l;
        }
        public HashSet<int> Pids() { var h = new HashSet<int>(); foreach (var p in Running()) using (p) h.Add(p.Id); return h; }
        public long Memory() { long t = 0; foreach (var p in Running()) using (p) { try { t += p.WorkingSet64; } catch (Exception) { } } return t; }
        public bool IsRunning { get { return Pids().Count > 0; } }
        // I browser tengono pezzi in sottofondo anche a finestre chiuse: per loro conta che non ci siano finestre.
        bool Closed() { var ids = Pids(); return ids.Count == 0 || Gentle && Native.Windows(ids).Count == 0; }

        // Prima si chiede. Dopo sei secondi si chiude a forza solo chi non puo avere lavori aperti e non sta facendo una domanda. Chi si riapre da solo non si insegue.
        public bool Close()
        {
            Asking = false; if (Shut != null) return Shut(); if (Closed()) return true;
            if (Names[0] == "steam")
            {
                var exe = Shops.SteamHomes().Select(h => Path.Combine(h, "steam.exe")).FirstOrDefault(File.Exists);
                if (exe != null) { var all = Door.Born(Pids()); using (Process.Start(exe, "-shutdown")) { } return Wait(15000, all); }
            }
            if (Whole) return Door.Leave(this, out Asking);
            var open = Native.Windows(Pids()); if (Single && open.Count > 1) return false; var was = Door.Born(Pids()); foreach (var w in open) Door.Send(w, 0x10, 0);
            // Sei secondi per finire, a chi e stato chiesto. Chi non ha finestre non ha ricevuto niente: aspettare di piu allungherebbe solo l'attesa prima del gioco.
            if (Wait(open.Count > 0 ? 6000 : 2500, was)) return true;
            var still = Native.Windows(Pids()); Asking = Gentle ? still.Count > 0 : still.Any(w => !open.Contains(w)); // una finestra che prima non c'era e una domanda: la persona deve poter rispondere
            if (Gentle || Asking) return false;
            Door.Kill(was); return Wait(4000, was); // solo quelli di prima: se intanto si e riaperto da solo, il nuovo non si tocca
        }
        // was = quelli che c'erano prima: se sono spariti tutti e chiuso, anche se nel frattempo si e riaperto da solo.
        bool Wait(int ms, Dictionary<int, long> was)
        {
            for (var sw = Stopwatch.StartNew(); sw.ElapsedMilliseconds < ms; Thread.Sleep(250)) if (Door.Left(was) == 0 || Closed()) return true;
            return Door.Left(was) == 0 || Closed();
        }
    }

    // Mette i lavori pesanti in secondo piano senza chiuderli. Tiene nota di ogni processo rallentato,
    // compresi i figli nati dopo (Windows fa ereditare la lentezza), e li rimette normali.
    public static class Precedence
    {
        public static string[] Prefixes = { "blender", "Godot", "UnrealEditor", "HandBrake", "OneDrive", "Dropbox", "GoogleDriveFS", "qbittorrent" };
        static readonly Dictionary<int, DateTime> slowed = new Dictionary<int, DateTime>();
        static bool active;
        static string FilePath { get { return Path.Combine(Store.Dir, "rallentati.txt"); } }
        public static bool Active { get { lock (slowed) return active; } }

        static bool IsTarget(string name) { return Prefixes.Any(x => name.StartsWith(x, StringComparison.OrdinalIgnoreCase)); }
        public static int Count() { int n = 0; foreach (var p in Process.GetProcesses()) using (p) if (IsTarget(p.ProcessName)) n++; return n; }

        public static int Start() { lock (slowed) { if (!active) since = DateTime.Now; active = true; return Sweep(true); } }
        // Da richiamare ogni tanto mentre si gioca. Non fa niente se la precedenza e stata tolta nel frattempo.
        public static int Refresh() { lock (slowed) return active ? Sweep(true) : 0; }

        static int Sweep(bool slowNew)
        {
            int n = 0; var parents = Native.Parents(); var lazy = new Dictionary<int, DateTime>(); var known = new HashSet<int>();
            foreach (var p in Process.GetProcesses())
                using (p)
                    try
                    {
                        if (slowed.ContainsKey(p.Id) && slowed[p.Id] == p.StartTime) continue;
                        if (!IsTarget(p.ProcessName) && p.BasePriority != 6) continue; // cosi il gioco e il suo antitrucchi non si aprono mai, nemmeno per guardare
                        var c = p.PriorityClass;
                        if (slowNew && c == ProcessPriorityClass.Normal && IsTarget(p.ProcessName)) { p.PriorityClass = ProcessPriorityClass.BelowNormal; slowed[p.Id] = p.StartTime; n++; }
                        else if (c == ProcessPriorityClass.BelowNormal) { lazy[p.Id] = p.StartTime; if (IsTarget(p.ProcessName)) known.Add(p.Id); }
                    }
                    catch (Exception) { }
            // Figli (e nipoti) di un processo rallentato, nati dopo di lui: la lentezza l'hanno presa da noi.
            for (bool more = true; more;)
            {
                more = false;
                foreach (var x in lazy.ToList())
                {
                    int parent; DateTime born;
                    if (parents.TryGetValue(x.Key, out parent) && slowed.TryGetValue(parent, out born) && born <= x.Value && x.Value >= since) { slowed[x.Key] = x.Value; lazy.Remove(x.Key); more = true; }
                }
            }
            // Il padre rallentato si e chiuso e il figlio e rimasto: e lento per colpa nostra, quindi va ricordato.
            foreach (var x in lazy) { int parent; if (known.Contains(x.Key) && x.Value >= since && !slowed.ContainsKey(x.Key) && !(parents.TryGetValue(x.Key, out parent) && parents.ContainsKey(parent))) slowed[x.Key] = x.Value; }
            Remember(); return n;
        }
        static DateTime since = DateTime.Now; static string noted; // l'ultimo elenco scritto: se non cambia, il disco non si tocca

        public static int Stop()
        {
            lock (slowed)
            {
                if (active) Sweep(false);
                int n = 0;
                foreach (var x in slowed)
                    try { using (var p = Process.GetProcessById(x.Key)) if (p.StartTime == x.Value && p.PriorityClass == ProcessPriorityClass.BelowNormal) { p.PriorityClass = ProcessPriorityClass.Normal; n++; } } catch (Exception) { }
                slowed.Clear(); active = false; Remember(); return n;
            }
        }
        static void Remember()
        {
            try
            {
                if (slowed.Count == 0) { noted = null; if (File.Exists(FilePath)) File.Delete(FilePath); return; }
                string now = string.Concat(slowed.Select(x => x.Key.ToString(CultureInfo.InvariantCulture) + "\t" + x.Value.Ticks.ToString(CultureInfo.InvariantCulture) + "\r\n").ToArray()); if (now == noted && File.Exists(FilePath)) return; Store.WriteSafely(FilePath, now); noted = now;
            }
            catch (Exception) { }
        }
        // Se OkCapo era stato chiuso di colpo durante una partita, all'avvio sistema quello che era rimasto lento.
        public static int Recover()
        {
            lock (slowed)
            {
                if (active || !File.Exists(FilePath)) return 0;
                foreach (var l in File.ReadAllLines(FilePath)) { var p = l.Split('\t'); int id; long t; if (p.Length == 2 && int.TryParse(p[0], out id) && long.TryParse(p[1], out t) && t > 0 && t <= DateTime.MaxValue.Ticks) slowed[id] = new DateTime(t, DateTimeKind.Local); }
                return Stop();
            }
        }
    }

    // Un gioco installato: dove sta, come si avvia, come si capisce se e aperto.
    public class Game
    {
        public long Size; // quanto occupa, se il negozio lo scrive
        public string Id, Title, Source, Folder, Launch, Args, Pack, Last = ""; // Last = ultima partita segnata dal negozio, anno-mese-giorno-ora
        public string Family; // solo Xbox: il nome intero del programma dello Store, serve a chiedere la sua copertina
        // Un gioco Riot anche se preso da Epic: il negozio resta Epic, ma non si guarda e non si misura.
        public bool IsRiot { get { return Source == "Riot" || Source == "Epic Games" && Regex.IsMatch((Title ?? "").Replace(" ", ""), "^(VALORANT|LeagueofLegends|TeamfightTactics|LegendsofRuneterra|2XKO)", RegexOptions.IgnoreCase); } }
        // Un gioco di Xbox puo mostrarsi anche con il percorso dei programmi dello Store.
        bool InPack(string path) { return Pack != null && path.IndexOf(@"\WindowsApps\" + Pack + "_", StringComparison.OrdinalIgnoreCase) >= 0; }
        // GTA V aperto da FiveM e FiveM, non la storia normale.
        bool ByFive { get { return Source != "FiveM" && (Title ?? "").StartsWith("Grand Theft Auto V", StringComparison.OrdinalIgnoreCase); } }
        internal Shops.Way Through; // l'ultima volta e partito passando dal programma del suo negozio
        internal static Action<ProcessStartInfo> Open = si => { using (Process.Start(si)) { } };
        public void Start() { var w = Through = Shops.ByEa(this); string go = w == null ? Launch : w.Go; Open(new ProcessStartInfo(go, w == null ? Args ?? "" : "") { UseShellExecute = true, WorkingDirectory = File.Exists(go) ? Path.GetDirectoryName(go) : "" }); }
        public bool IsRunning { get { return Pids().Count > 0; } }
        // Questa finestra e il gioco?
        public bool Owns(int pid, string path)
        {
            if (Source == "FiveM") return PidsOf("fivem").Contains(pid); if (Source == "Roblox") return PidsOf("roblox").Contains(pid); if (Source == "Minecraft") return PidsOf("minecraft").Contains(pid);
            if (ByFive && PidsOf("fivem").Contains(pid)) return false; if (InPack(path)) return true;
            return !string.IsNullOrEmpty(Folder) && path.StartsWith(Native.RealFolder(Folder).TrimEnd((char)92) + (char)92, StringComparison.OrdinalIgnoreCase);
        }
        // I pezzi del gioco aperti adesso. Si legge solo il nome e la cartella: nel gioco non si entra.
        static readonly int Here = Process.GetCurrentProcess().SessionId; // solo i programmi di chi sta usando OkCapo, non quelli di un altro utente rimasto collegato
        public HashSet<int> Pids()
        {
            if (Source == "FiveM") return PidsOf("fivem"); if (Source == "Roblox") return PidsOf("roblox"); if (Source == "Minecraft") return PidsOf("minecraft"); var l = new HashSet<int>(); if (string.IsNullOrEmpty(Folder)) return l;
            var root = Native.RealFolder(Folder).TrimEnd('\\') + "\\"; foreach (var p in Process.GetProcesses()) using (p) { if (p.SessionId != Here) continue; var path = PathOf(p.Id); if (path != null && (path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || InPack(path))) l.Add(p.Id); } if (l.Count > 0 && ByFive) l.ExceptWith(PidsOf("fivem")); return l;
        }
        public static HashSet<int> PidsOf(string kind)
        {
            var l = new HashSet<int>(); var java = new HashSet<int>(); int gta = 0; Func<string, string, bool> starts = (n, x) => n.StartsWith(x, StringComparison.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses()) using (p)
                {
                    if (p.SessionId != Here) continue; string n = p.ProcessName; if (kind == "minecraft" && (n.Equals("javaw", StringComparison.OrdinalIgnoreCase) || n.Equals("java", StringComparison.OrdinalIgnoreCase))) java.Add(p.Id); if (kind == "java" && (n.Equals("javaw", StringComparison.OrdinalIgnoreCase) || n.Equals("java", StringComparison.OrdinalIgnoreCase)) && Native.Windows(new[] { p.Id }).Count > 0) l.Add(p.Id);
                    if (kind == "fivem" && n.Equals("GTA5_Enhanced", StringComparison.OrdinalIgnoreCase)) gta = p.Id;
                    if (kind == "fivem" && starts(n, "FiveM") || kind == "roblox" && starts(n, "RobloxPlayer") || kind == "minecraft" && starts(n, "Minecraft.Windows") || kind == "fortnite" && starts(n, "FortniteClient") || kind == "rocketleague" && starts(n, "RocketLeague") || kind == "cs2" && n.Equals("cs2", StringComparison.OrdinalIgnoreCase)) l.Add(p.Id); // Roblox Studio non e il gioco
                }
            if (gta > 0 && l.Count > 0) { var up = Native.Parents(); int a = gta; for (int i = 0; i < 8 && up.TryGetValue(a, out a) && a > 4; i++) if (l.Contains(a)) { l.Add(gta); FiveM.Met(); break; } } // GTA V Enhanced vale solo se l'ha aperto FiveM: la storia normale e un altro gioco
            foreach (var id in java) if (Native.Windows(new[] { id }).Any(w => Native.TitleOf(w).IndexOf("Minecraft", StringComparison.OrdinalIgnoreCase) >= 0)) l.Add(id); // Java serve anche ad altro: conta il titolo della finestra
            return l;
        }
        [StructLayout(LayoutKind.Sequential)] struct IdInfo { public IntPtr Pid; public ushort Length, Max; public IntPtr Text; }
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int what, ref IdInfo info, int size, IntPtr used);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint QueryDosDeviceW(string name, StringBuilder path, int size);
        static readonly Dictionary<string, string> drives = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static string Letter(string device) { lock (drives) { string d; if (drives.TryGetValue(device, out d)) return d; foreach (var x in Environment.GetLogicalDrives()) { var b = new StringBuilder(1024); if (QueryDosDeviceW(x.TrimEnd((char)92), b, 1024) > 0) drives[b.ToString()] = x.TrimEnd((char)92); } return drives.TryGetValue(device, out d) ? d : null; } }
        // La cartella di un programma aperto, chiesta a Windows senza aprire il programma: gli antitrucchi non hanno niente da vedere.
        public static string PathOf(int pid)
        {
            var i = new IdInfo { Pid = new IntPtr(pid), Max = 2048, Text = Marshal.AllocHGlobal(2048) };
            try
            {
                if (NtQuerySystemInformation(88, ref i, Marshal.SizeOf(typeof(IdInfo)), IntPtr.Zero) != 0 || i.Length == 0) return null; string s = Marshal.PtrToStringUni(i.Text, i.Length / 2);
                var m = Regex.Match(s, @"^(\\Device\\[^\\]+)(\\.*)$"); if (!m.Success) return null; string d = Letter(m.Groups[1].Value); return d == null ? null : d + m.Groups[2].Value;
            }
            finally { Marshal.FreeHGlobal(i.Text); }
        }

        // L'elenco di pochi secondi fa, per chi lo chiede tante volte di fila.
        static List<Game> lately; static int latelyAt;
        public static List<Game> Recent() { var l = lately; if (l == null || unchecked((uint)(Environment.TickCount - latelyAt)) > 10000) { l = All(); latelyAt = Environment.TickCount; lately = l; } return l; }
        public static List<Game> All()
        {
            var l = new List<Game>(); lock (Shops.Skipped) Shops.Skipped.Clear(); Func<string, string> flat = f => string.IsNullOrEmpty(f) ? "" : f.TrimEnd((char)92) + (char)92;
            foreach (var find in new Func<IEnumerable<Game>>[] { Cfx, Shops.Steam, Epic, Riot, Roblox, Craft }) try { l.AddRange(find()); } catch (Exception e) { Shops.Skip("Negozio", find.Method.Name, "non si legge (" + e.GetType().Name + ")"); }
            // Lo stesso gioco preso da Steam o da Epic e spesso segnato anche da chi l'ha fatto: conta il primo.
            foreach (var find in new Func<IEnumerable<Game>>[] { Shops.Xbox, Shops.Ubisoft, Shops.Ea, Shops.Blizzard, Shops.Gog, Shops.Rockstar }) try { foreach (var g in find()) if (!l.Any(x => flat(x.Folder).Length > 0 && (flat(g.Folder).StartsWith(flat(x.Folder), StringComparison.OrdinalIgnoreCase) || flat(x.Folder).StartsWith(flat(g.Folder), StringComparison.OrdinalIgnoreCase)))) l.Add(g); } catch (Exception e) { Shops.Skip("Negozio", find.Method.Name, "non si legge (" + e.GetType().Name + ")"); }
            // Aggiunto a mano quando OkCapo non lo trovava: adesso c'e gia, con la sua copertina.
            try { foreach (var g in Mine()) if (!l.Any(x => (x.Source == "Steam" || x.Id.StartsWith("xbox:")) && flat(x.Folder).Length > 0 && g.Launch.StartsWith(flat(x.Folder), StringComparison.OrdinalIgnoreCase) && string.Equals(Art.MainExe(x.Folder), g.Launch, StringComparison.OrdinalIgnoreCase))) l.Add(g); } catch (Exception) { }
            return l.GroupBy(g => g.Id).Select(g => g.First()).OrderByDescending(g => { var mine = Store.Pref("giocato|" + g.Id, ""); return string.CompareOrdinal(mine, g.Last) >= 0 ? mine : g.Last; }, StringComparer.Ordinal).ThenBy(g => g.Source == "FiveM" ? 0 : 1).ThenBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase).ToList(); // prima quelli giocati da poco
        }
        // Un pezzo di un gioco aperto o di una protezione, riconosciuto dal nome o dalla cartella. Java vale sempre come gioco: puo essere Minecraft che si sta aprendo.
        public static bool Alive(string name, string path)
        {
            name = Regex.Replace(name ?? "", @"\.exe$", "", RegexOptions.IgnoreCase); return Regex.IsMatch(name, @"^(FiveM|RobloxPlayer|Minecraft\.Windows|javaw?$)", RegexOptions.IgnoreCase) || Watched.Program(name) || IsHome(path);
        }
        // Segna che si e giocato adesso. Se il disco e pieno la partita va avanti lo stesso.
        public static void Played(string id) { try { Store.SetPref("giocato|" + id, DateTime.Now.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture)); } catch (Exception) { } }
        // Un programma che sta nella cartella di un gioco conosciuto: non si chiude e non si rallenta, neanche se si sta giocando ad altro.
        static List<string> homes; static DateTime homesAt; static readonly object homesGate = new object();
        public static bool IsHome(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            lock (homesGate)
            {
                if (homes == null || DateTime.Now - homesAt > TimeSpan.FromMinutes(10)) { homes = All().Where(g => !string.IsNullOrEmpty(g.Folder)).SelectMany(g => new[] { g.Folder, Native.RealFolder(g.Folder) }).Where(f => !string.IsNullOrEmpty(f) && f.TrimEnd((char)92).Length > 3).Select(f => f.TrimEnd((char)92) + (char)92).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); homesAt = DateTime.Now; }
                return homes.Any(h => path.StartsWith(h, StringComparison.OrdinalIgnoreCase));
            }
        }
        // L'ultima volta che un gioco ha scritto i suoi file. Vuoto se non si sa.
        static string Wrote(params string[] files)
        {
            var best = DateTime.MinValue; foreach (var f in files) try { var t = File.Exists(f) ? File.GetLastWriteTime(f) : Directory.Exists(f) ? Directory.GetLastWriteTime(f) : DateTime.MinValue; if (t > best && t < DateTime.Now.AddDays(1)) best = t; } catch (Exception) { }
            return best.Year < 2005 ? "" : best.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
        }
        static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        static string[] PrismWorlds() { try { var d = Path.Combine(Roaming, @"PrismLauncher\instances"); return Directory.Exists(d) ? Directory.GetDirectories(d).Take(60).SelectMany(x => new[] { Path.Combine(x, @"minecraft\logs\latest.log"), Path.Combine(x, @".minecraft\logs\latest.log") }).ToArray() : new string[0]; } catch (Exception) { return new string[0]; } }
        static IEnumerable<Game> Cfx() { if (FiveM.Installed) yield return new Game { Last = Wrote(Path.Combine(Roaming, @"CitizenFX\fivem.cfg"), FiveM.SettingsPath, Path.Combine(Path.GetDirectoryName(FiveM.Exe), @"FiveM.app\logs")), Id = "fivem", Title = "FiveM", Source = "FiveM", Folder = Path.GetDirectoryName(FiveM.Exe), Launch = FiveM.Exe }; }
        static IEnumerable<Game> Epic()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); var l = new List<Game>();
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.item"))
                try
                {
                    var j = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(Shops.Shared(f)); Func<string, string> v = k => j.ContainsKey(k) ? Convert.ToString(j[k]) : "";
                    string app = v("AppName"), folder = v("InstallLocation");
                    string main = v("MainGameAppName"); if (main.Length > 0 && main != app || app.StartsWith("UE_") || !Regex.IsMatch(app, @"^[\w\-]+$") || !Directory.Exists(folder)) continue;
                    l.Add(new Game { Id = "epic:" + app, Title = v("DisplayName"), Source = "Epic Games", Folder = folder, Launch = "com.epicgames.launcher://apps/" + app + "?action=launch&silent=true" });
                }
                catch (Exception) { }
            // Da dicembre 2026 il programma di Epic non scrive più quelle schede: si guardano le cartelle dei giochi, che hanno sempre il loro manifesto.
            foreach (var root in Drives().SelectMany(d => new[] { d + @"Program Files\Epic Games", d + "Epic Games", d + "EpicGames" }).Where(Directory.Exists))
                foreach (var f in Directory.GetDirectories(root))
                    try
                    {
                        string name = Path.GetFileName(f); if (name.Equals("Launcher", StringComparison.OrdinalIgnoreCase) || name.StartsWith("UE_") || l.Any(x => string.Equals(x.Folder.TrimEnd((char)92), f, StringComparison.OrdinalIgnoreCase)) || !Directory.Exists(Path.Combine(f, ".egstore")) && !Directory.GetFiles(f, "*.manifest").Any(m => Regex.IsMatch(Path.GetFileName(m), "^[0-9A-F]{32}\\.manifest$", RegexOptions.IgnoreCase))) continue;
                        var k = Named.FirstOrDefault(x => File.Exists(Path.Combine(f, x[2]))); if (k == null && Art.MainExe(f) == null) continue; // cartella ancora vuota: lo sta scaricando
                        string play = k != null ? null : Epico.App(f); // il nome con cui Epic lo avvia: con quello il gioco parte subito, senza si apre solo l'elenco
                        l.Add(k != null ? new Game { Id = "epic:" + k[0], Title = k[1], Source = "Epic Games", Folder = f, Launch = "com.epicgames.launcher://apps/" + k[0] + "?action=launch&silent=true" } : new Game { Id = "epic:cartella-" + Regex.Replace(name.ToLowerInvariant(), @"[^\w\-]", ""), Title = Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " "), Source = "Epic Games", Folder = f, Launch = play == null ? "com.epicgames.launcher://store/library" : "com.epicgames.launcher://apps/" + play + "?action=launch&silent=true" });
                    }
                    catch (Exception) { }
            return l;
        }
        static readonly string[][] Named = { new[] { "Fortnite", "Fortnite", @"FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe" }, new[] { "Sugar", "Rocket League", @"Binaries\Win64\RocketLeague.exe" } };
        static IEnumerable<string> Drives() { return DriveInfo.GetDrives().Where(d => { try { return d.DriveType == DriveType.Fixed && d.IsReady; } catch (Exception) { return false; } }).Select(d => d.RootDirectory.FullName); }
        static IEnumerable<Game> Riot()
        {
            var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games"); var l = new List<Game>();
            var inst = Path.Combine(data, "RiotClientInstalls.json"); if (!File.Exists(inst)) return l;
            var exe = Regex.Match(Shops.Shared(inst), "\"rc_(?:default|live)\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value.Replace('/', '\\'); if (!File.Exists(exe)) return l;
            foreach (var p in new[] { new[] { "valorant", "VALORANT" }, new[] { "league_of_legends", "League of Legends" } })
            {
                var y = Path.Combine(data, @"Metadata\" + p[0] + @".live\" + p[0] + ".live.product_settings.yaml"); if (!File.Exists(y)) continue; string t; try { t = Shops.Shared(y); } catch (Exception) { Shops.Skip("Riot", p[1], "non si legge"); continue; }
                var folder = Regex.Match(t, "product_install_full_path:\\s*\"?([^\"\r\n]+)").Groups[1].Value.Trim().Replace('/', '\\');
                if (Directory.Exists(folder)) l.Add(new Game { Id = "riot:" + p[0], Title = p[1], Source = "Riot", Folder = folder, Launch = exe, Args = "--launch-product=" + p[0] + " --launch-patchline=live" });
            }
            return l;
        }
        static IEnumerable<Game> Roblox()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\Versions");
            if (Directory.Exists(dir) && Directory.GetDirectories(dir).Any(d => File.Exists(Path.Combine(d, "RobloxPlayerBeta.exe")))) yield return new Game { Id = "roblox", Title = "Roblox", Source = "Roblox", Folder = dir, Launch = "roblox:" };
        }
        static IEnumerable<Game> Craft()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Minecraft Launcher\MinecraftLauncher.exe"), prism = Path.Combine(local, @"Programs\PrismLauncher\prismlauncher.exe");
            if (Directory.Exists(Path.Combine(local, @"Packages\Microsoft.4297127D64EC6_8wekyb3d8bbwe"))) yield return new Game { Last = Wrote(Path.Combine(Roaming, @".minecraft\logs\latest.log")), Id = "minecraft", Title = "Minecraft", Source = "Minecraft", Launch = @"shell:AppsFolder\Microsoft.4297127D64EC6_8wekyb3d8bbwe!Minecraft" };
            else if (File.Exists(old)) yield return new Game { Last = Wrote(Path.Combine(Roaming, @".minecraft\logs\latest.log")), Id = "minecraft", Title = "Minecraft", Source = "Minecraft", Launch = old };
            if (File.Exists(prism)) yield return new Game { Last = Wrote(PrismWorlds()), Id = "minecraft:prism", Title = "Minecraft (Prism)", Source = "Minecraft", Launch = prism };
        }
        // I giochi aggiunti a mano con "Aggiungi un gioco".
        static IEnumerable<Game> Mine()
        {
            return Store.Pref("giochi", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Where(File.Exists)
                .Select(x => new Game { Id = "mio:" + x.ToLowerInvariant(), Title = Name(x), Source = OfRiot(x) ? "Riot" : "Aggiunto da te", Folder = Path.GetDirectoryName(x), Launch = x });
        }
        // Un gioco Riot aggiunto a mano resta un gioco Riot: non si guarda e non si misura.
        internal static bool OfRiot(string x)
        {
            if (x.IndexOf(@"\Riot Games\", StringComparison.OrdinalIgnoreCase) >= 0 || Regex.IsMatch(Path.GetFileName(x), "^(VALORANT|LeagueClient|League of Legends|RiotClient|2XKO)", RegexOptions.IgnoreCase)) return true;
            try { return (FileVersionInfo.GetVersionInfo(x).CompanyName ?? "").StartsWith("Riot Games", StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; }
        }
        static string Name(string exe) { var d = FileVersionInfo.GetVersionInfo(exe).FileDescription; return string.IsNullOrWhiteSpace(d) ? Path.GetFileNameWithoutExtension(exe) : d.Trim(); }
        public static void AddMine(string exe)
        {
            lock (homesGate) homes = null;
            if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || exe.IndexOf('|') >= 0 || !File.Exists(exe)) throw new Friendly("Scegli il file .exe del gioco.");
            var l = Store.Pref("giochi", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (!l.Contains(exe, StringComparer.OrdinalIgnoreCase)) l.Add(exe); Store.SetPref("giochi", string.Join("|", l.ToArray()));
        }
        public static void RemoveMine(string exe) { Store.SetPref("giochi", string.Join("|", Store.Pref("giochi", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Where(x => !x.Equals(exe, StringComparison.OrdinalIgnoreCase)).ToArray())); }
    }

    public static partial class FiveM
    {
        public static string SettingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CitizenFX", "gta5_settings.xml");
        public static string Exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveM", "FiveM.exe");
        public static string Crashes { get { return Path.Combine(Path.GetDirectoryName(Exe), "FiveM.app", "crashes"); } }
        public const string Id = "fivem-grafica";
        // La cartella di GTA V che usa FiveM, scritta da FiveM stesso. null = non c'e, o non si legge.
        public static string Gta { get { try { foreach (var l in File.ReadAllLines(Path.Combine(Path.GetDirectoryName(Exe), "FiveM.app", "CitizenFX.ini"))) if (l.StartsWith("IVPath=", StringComparison.OrdinalIgnoreCase)) { string p = l.Substring(7).Trim(); return p.Length > 3 && p[1] == ':' && Directory.Exists(p) ? p : null; } } catch (Exception) { } return null; } }
        // Le mod messe dalla persona: solo quante e quanto pesano, mai i nomi.
        public static int Mods(out long size)
        {
            int n = 0; size = 0; foreach (var d in new[] { "mods", "plugins" }) try { var dir = new DirectoryInfo(Path.Combine(Path.GetDirectoryName(Exe), "FiveM.app", d)); if (dir.Exists) foreach (var f in dir.GetFiles("*", SearchOption.AllDirectories).Take(5000)) { n++; size += f.Length; } } catch (Exception) { } return n;
        }
        // Vero se FiveM e partito con GTA V Enhanced, la versione nuova ancora in prova.
        public static bool Enhanced { get { return Store.Pref("fivem-enhanced", "") == DateTime.Now.ToString("yyyyMM", CultureInfo.InvariantCulture); } }
        internal static void Met() { if (!Enhanced) Store.SetPref("fivem-enhanced", DateTime.Now.ToString("yyyyMM", CultureInfo.InvariantCulture)); }
        static readonly Encoding Bytes = Encoding.GetEncoding(28591); // un byte = un carattere: il resto del file resta identico

        // Le ombre nel menu partono da 1 (Normale): chi ha gia 0 se lo tiene.
        public static readonly Dictionary<string, string> Low = new Dictionary<string, string>
        {
            { "Tessellation", "0" }, { "LodScale", "0" }, { "PedLodBias", "0" }, { "VehicleLodBias", "0" }, { "ShadowQuality", "1" },
            { "ReflectionQuality", "0" }, { "ReflectionMSAA", "0" }, { "SSAO", "0" }, { "AnisotropicFiltering", "0" }, { "MSAA", "0" },
            { "TextureQuality", "0" }, { "ParticleQuality", "0" }, { "WaterQuality", "0" }, { "GrassQuality", "0" }, { "ShaderQuality", "0" },
            { "Shadow_SoftShadows", "0" }, { "UltraShadows_Enabled", "false" }, { "Shadow_ParticleShadows", "false" }, { "Shadow_LongShadows", "false" },
            { "Reflection_MipBlur", "false" }, { "FXAA_Enabled", "false" }, { "TXAA_Enabled", "false" }, { "Lighting_FogVolumes", "false" },
            { "CityDensity", "0" }, { "PedVarietyMultiplier", "0" }, { "VehicleVarietyMultiplier", "0" }, { "PostFX", "0" }, { "DoF", "false" },
            { "HdStreamingInFlight", "false" }, { "MaxLodScale", "0" }, { "MotionBlurStrength", "0" }, { "VSync", "0" }
        };
        public static bool Installed { get { return File.Exists(Exe); } }
        public static bool HasSettings { get { return File.Exists(SettingsPath); } }
        public static bool IsRunning
        {
            get { bool any = false; foreach (var p in Process.GetProcesses()) using (p) if (p.ProcessName.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase)) any = true; return any; }
        }
        static bool Equal(string a, string b)
        {
            double x, y;
            if (double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out x) && double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out y)) return Math.Abs(x - y) < 0.0001;
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        internal static bool Locked { get { try { return (File.GetAttributes(SettingsPath) & FileAttributes.ReadOnly) != 0; } catch (Exception) { return false; } } }
        static string Text() { return Bytes.GetString(File.ReadAllBytes(SettingsPath)); }
        static Regex Finder(string name) { return new Regex("(<" + name + "\\s+value=\")([^\"]*)(\")"); }
        internal static string Read(string name)
        {
            var m = Finder(name).Matches(Text());
            return m.Count == 1 ? m[0].Groups[2].Value : null;
        }
        static void Write(string name, object v)
        {
            if (!(v is string) || !Regex.IsMatch((string)v, @"^[^""<>]{0,200}$")) throw new Friendly("Valore non previsto nelle impostazioni di FiveM.");
            var t = Text(); var m = Finder(name).Matches(t);
            if (m.Count != 1) throw new Friendly("Il file delle impostazioni di FiveM non è come me lo aspetto: non lo tocco.");
            var g = m[0].Groups[2]; Store.WriteSafely(SettingsPath, Bytes.GetBytes(t.Substring(0, g.Index) + v + t.Substring(g.Index + g.Length)));
        }
        // La grafica al minimo e una modifica come le altre: si annota voce per voce e si annulla voce per voce.
        public static Mod Graphics()
        {
            if (!HasSettings) return null;
            var slots = new List<Slot>();
            foreach (var x in Low)
            {
                string name = x.Key, low = x.Value, now = Read(name); if (now == null || !Regex.IsMatch(now, @"^[^""<>]{0,200}$")) continue;
                slots.Add(new Slot { Id = name, On = low == "0" && now.IndexOf('.') >= 0 ? "0.000000" : low, Off = now, Get = () => Read(name), Put = v => Write(name, v), Is = v => v != null && (Equal((string)v, low) || name == "ShadowQuality" && Equal((string)v, "0")), Like = (p, q) => p is string && q is string && Equal((string)p, (string)q) });
            }
            if (slots.Count == 0) return null;
            return new Mod
            {
                Id = Id, Group = "FiveM", Title = "Grafica di FiveM al minimo", Slots = slots.ToArray(),
                Info = "Porta al minimo ombre, riflessi, texture, erba e traffico e spegne il V-Sync. Di solito il gioco è più fluido, ma è più brutto e l'immagine può strapparsi.",
                Before = () => { if (IsRunning) throw new Friendly("Prima chiudi FiveM: mentre è aperto riscrive le sue impostazioni."); if (Locked) throw new Friendly("Il file delle impostazioni di FiveM è bloccato in sola lettura: l'hai deciso tu o un altro programma, quindi non lo tocco."); }
            };
        }
        // FiveM a schermo intero, con la risoluzione e gli Hz scritti nel suo file. In finestra comanda Windows.
        public static bool Whole(out int width, out int height, out int hz)
        {
            width = height = hz = 0; double r; if (!HasSettings || Read("Windowed") != "0" || !int.TryParse(Read("ScreenWidth"), out width) || !int.TryParse(Read("ScreenHeight"), out height)) return false;
            if (!double.TryParse(Read("RefreshRate"), NumberStyles.Float, CultureInfo.InvariantCulture, out r) || r < 20 || r > 1000) return false; hz = (int)Math.Round(r); return true;
        }
        // Solo le texture, un gradino piu giu: serve quando la memoria della scheda video e piena. null = sono gia al minimo, o il file non si legge. Usa le stesse voci di "Grafica di FiveM", cosi si annulla dallo stesso posto.
        public static Mod Lighter()
        {
            const string key = "TextureQuality"; int n; if (!HasSettings || !int.TryParse(Read(key), out n) || n < 1 || n > 5) return null; string want = (n - 1).ToString(CultureInfo.InvariantCulture); var all = Graphics(); if (all == null) return null; var s = all.Slots.FirstOrDefault(x => x.Id == key); if (s == null) return null;
            s.On = want; s.Is = v => { int x; return int.TryParse(v as string, out x) && x < n; }; return new Mod { Id = Id, Group = "FiveM", Title = "Texture di FiveM un gradino più basse", Info = all.Info, Before = all.Before, Slots = new[] { s } };
        }
    }
}
