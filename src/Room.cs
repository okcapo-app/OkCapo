using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Threading;

namespace OkCapoApp
{
    // Fa posto al gioco sul processore: i programmi in sottofondo restano su pochi nuclei, il resto e tutto del gioco.
    // Usa i "CPU set" di Windows, che sono un'indicazione e non un blocco. Al gioco non si tocca niente.
    public static class Cores
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetSystemCpuSetInformation(IntPtr info, int len, out int need, IntPtr process, uint flags);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessDefaultCpuSets(IntPtr h, uint[] ids, uint n);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessDefaultCpuSets(IntPtr h, uint[] ids, uint n, out uint need);
        public class One { public uint Id; public int Core, Cache, Speed, Rank; }

        public static List<One> All()
        {
            var l = new List<One>(); int need; GetSystemCpuSetInformation(IntPtr.Zero, 0, out need, IntPtr.Zero, 0); if (need <= 0) return l; var p = Marshal.AllocHGlobal(need);
            try
            {
                if (!GetSystemCpuSetInformation(p, need, out need, IntPtr.Zero, 0)) return l;
                for (int at = 0; at + 24 <= need;)
                {
                    int size = Marshal.ReadInt32(p, at); if (size < 24) break;
                    if (Marshal.ReadInt32(p, at + 4) == 0) l.Add(new One { Id = (uint)Marshal.ReadInt32(p, at + 8), Core = (ushort)Marshal.ReadInt16(p, at + 12) * 1000 + Marshal.ReadByte(p, at + 15), Cache = (ushort)Marshal.ReadInt16(p, at + 12) * 1000 + Marshal.ReadByte(p, at + 16), Speed = Marshal.ReadByte(p, at + 18), Rank = Marshal.ReadByte(p, at + 20) });
                    at += size;
                }
            }
            finally { Marshal.FreeHGlobal(p); }
            return l;
        }
        // I nuclei da lasciare al sottofondo. Con pochi nuclei, o dove Windows sceglie gia da solo le due meta, non si fa niente.
        public static uint[] Corner(List<One> all, string cpu)
        {
            var none = new uint[0]; if (all.Count == 0 || Catalog.TwoHalves.IsMatch(cpu ?? "")) return none; var cores = all.GroupBy(x => x.Core).ToList();
            int slow = all.Min(x => x.Speed); if (all.Any(x => x.Speed != slow)) { var small = all.Where(x => x.Speed == slow).ToList(); return small.Count >= 4 ? small.Select(x => x.Id).ToArray() : none; } // nuclei piccoli: sono fatti per questo
            if (cores.Count < 6) return none; int n = Math.Max(2, cores.Count / 4);
            var side = cores.GroupBy(c => c.First().Cache).OrderBy(g => g.Average(c => c.Average(x => (double)x.Rank))).ThenByDescending(g => g.Key).First(); // la meta meno veloce
            return side.OrderBy(c => c.Average(x => (double)x.Rank)).ThenByDescending(c => c.Key).Take(n).SelectMany(c => c).Select(x => x.Id).ToArray();
        }
        static uint[] corner;
        public static uint[] Mine { get { if (corner == null) try { corner = Corner(All(), Convert.ToString(Reg.Get("HKLM", @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString"))); } catch (Exception) { corner = new uint[0]; } return corner; } }

        public static uint[] Of(int pid)
        {
            var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null; try { uint n; GetProcessDefaultCpuSets(h, null, 0, out n); if (n == 0) return new uint[0]; var ids = new uint[n]; return GetProcessDefaultCpuSets(h, ids, n, out n) ? ids : null; } catch (EntryPointNotFoundException) { return null; } finally { CloseHandle(h); }
        }
        static bool Put(int pid, uint[] ids) { var h = OpenProcess(0x2000, false, pid); if (h == IntPtr.Zero) return false; try { return SetProcessDefaultCpuSets(h, ids, ids == null ? 0 : (uint)ids.Length); } catch (EntryPointNotFoundException) { return false; } finally { CloseHandle(h); } }
        // Solo se nessun altro ha gia scelto per quel programma.
        public static bool Corral(int pid) { if (Mine.Length == 0) return false; var was = Of(pid); return was != null && was.Length == 0 && Put(pid, Mine); }
        public static bool Release(int pid) { var now = Of(pid); return now != null && now.Length > 0 && Mine.Length == now.Length && !now.Except(Mine).Any() && Put(pid, null); }
    }

    // Servizi che possono riposare mentre si gioca. Si fermano soltanto, non si disattivano: anche se il PC si spegne, al riavvio ci sono di nuovo tutti.
    // I server di FiveM possono controllare il PC di chi gioca: guardano se certi servizi sono accesi e se gli antitrucchi girano.
    // Tutto quello che sta qui OkCapo non lo ferma, non lo chiude e non lo mette in silenzio, qualunque cosa scelga la persona.
    public static class Watched
    {
        // I cinque che un server chiede per iscritto; gli altri sono qui per prudenza.
        public static readonly string[] Asked = { "PcaSvc", "DPS", "DiagTrack", "SysMain", "EventLog" };
        static readonly HashSet<string> services = new HashSet<string>(Asked.Concat(new[] { "bam", "dam", "WSearch", "Schedule", "Appinfo", "DusmSvc", "StorSvc", "CDPSvc", "CDPUserSvc", "Dnscache", "PlugPlay", "DcomLaunch", "TrkWks", "CryptSvc", "Winmgmt",
            "WdiServiceHost", "WdiSystemHost", "WinDefend", "WdNisSvc", "MDCoreSvc", "wscsvc", "SecurityHealthService", "SgrmBroker", "mpssvc", "BFE", "UsoSvc", "wuauserv", "BITS", "WerSvc", "vgc", "vgk", "EasyAntiCheat", "EasyAntiCheat_EOS", "EAAntiCheatService", "EABackgroundService", "BEService", "FACEIT", "ESEADriver2", "Rockstar Service" }), StringComparer.OrdinalIgnoreCase);
        static readonly Regex programs = new Regex("^(FiveM|RedM|Cfx|Rockstar|SocialClub|GTA5|GTAV|PlayGTAV|vgc|vgtray|vanguard|EasyAntiCheat|EAC|BEService|BattlEye|FACEIT|ESEA|MsMpEng|NisSrv|MpDefender|SecurityHealth)|anti[ ._-]?cheat", RegexOptions.IgnoreCase);
        public static bool Service(string name) { return services.Contains(Regex.Replace(name ?? "", "_[0-9a-f]{3,}$", "", RegexOptions.IgnoreCase)); }
        public static bool Program(string name) { return programs.IsMatch(name ?? ""); }
        // Quali dei cinque sono spenti adesso, con il nome che si legge in Windows. Guarda e basta.
        public static List<string> Off()
        {
            var l = new List<string>(); foreach (var n in Asked) try { using (var s = new ServiceController(n)) if (s.Status != ServiceControllerStatus.Running && s.Status != ServiceControllerStatus.StartPending) l.Add(s.DisplayName); } catch (InvalidOperationException) { l.Add(n); } return l;
        }
    }

    public static class Naps
    {
        public static readonly Dictionary<string, string> Known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "WMPNetworkSvc", "condivisione della musica" }, { "DoSvc", "scaricamenti di Windows" }, { "MapsBroker", "mappe" }, { "Fax", "fax" }, { "RetailDemo", "demo da negozio" },
            { "AdobeUpdateService", "aggiornamenti Adobe" }, { "AdobeARMservice", "aggiornamenti Acrobat" }, { "gupdate", "aggiornamenti Google" }, { "gupdatem", "aggiornamenti Google" }, { "edgeupdate", "aggiornamenti Edge" }, { "edgeupdatem", "aggiornamenti Edge" }, { "MozillaMaintenance", "aggiornamenti Firefox" }, { "brave", "aggiornamenti Brave" }, { "bravem", "aggiornamenti Brave" }
        };
        // Le prove usano una lista loro.
        public static Func<string, bool> May = n => Known.ContainsKey(n);
        public static List<string> Awake()
        {
            var l = new List<string>(); try { foreach (var s in ServiceController.GetServices()) using (s) if (May(s.ServiceName) && !Watched.Service(s.ServiceName) && s.Status == ServiceControllerStatus.Running) l.Add(s.ServiceName); } catch (System.ComponentModel.Win32Exception) { } return l;
        }
        public static List<string> Rest()
        {
            var l = new List<string>(); foreach (var n in Awake().OrderBy(x => x.Equals("WMPNetworkSvc", StringComparison.OrdinalIgnoreCase) ? 0 : 1)) try { if (Watched.Service(n)) continue; using (var s = new ServiceController(n)) { if (!s.CanStop || s.DependentServices.Any(d => Watched.Service(d.ServiceName)) || s.DependentServices.Any(d => d.Status != ServiceControllerStatus.Stopped)) continue; s.Stop(); l.Add(n); } } catch (Exception) { } // se Windows non vuole, resta acceso
            return l;
        }
        public static void Wake(List<string> names)
        {
            foreach (var n in Enumerable.Reverse(names)) try { using (var s = new ServiceController(n)) { if (s.Status == ServiceControllerStatus.StopPending) s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(8)); if (s.Status == ServiceControllerStatus.Stopped) s.Start(); } } catch (Exception) { }
        }
    }

    // I processi aperti, raccolti per programma: dice chi ne apre tanti e quanto occupano.
    public class Crowd
    {
        public string Title = "", Exe = ""; public List<int> Pids = new List<int>(); public long Ram; public bool System, Own, Game, Busy, Playable; public int Count { get { return Pids.Count; } }
        static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static string NameOf(string path)
        {
            lock (names) { string t; if (names.TryGetValue(path, out t)) return t; t = null; try { var v = FileVersionInfo.GetVersionInfo(path); t = !string.IsNullOrWhiteSpace(v.FileDescription) ? v.FileDescription : v.ProductName; } catch (Exception) { } t = string.IsNullOrWhiteSpace(t) ? Path.GetFileNameWithoutExtension(path) : t.Trim(); if (t.Length > 40) t = t.Substring(0, 39) + "…"; return names[path] = t; }
        }
        static readonly Regex Works = new Regex("^(claude|devenv|code|blender|godot|unreal|unity|photoshop|premiere|afterfx|resolve|vmware|virtualbox)", RegexOptions.IgnoreCase); // dentro possono esserci lavori in corso
        // Pezzi di Windows che non stanno nella cartella di Windows: antivirus, menu Start, Widget.
        static readonly Regex Built = new Regex(@"\\(Windows Defender[^\\]*|Windows Security|WindowsApps\\(MicrosoftWindows|Microsoft\.Windows|Microsoft\.SecHealth)[^\\]*)\\", RegexOptions.IgnoreCase);
        static readonly Regex Tools = new Regex(@"\\(Git|nodejs|Python[^\\]*|PowerShell)\\|\\(bash|python[^\\]*|node|timeout|sleep)\.exe$", RegexOptions.IgnoreCase); // lavori avviati da altri programmi
        public bool Service, Web;
        public static List<Crowd> Now(ICollection<int> game)
        {
            var photo = OkCapoApp.Busy.Photo(); var parents = Native.Parents(); string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\"; var paths = photo.Keys.ToDictionary(k => (int)k, k => k <= 4 ? null : OkCapoApp.Game.PathOf((int)k));
            Func<int, bool> outside = p => { string s; return paths.TryGetValue(p, out s) && s != null && !s.StartsWith(win, StringComparison.OrdinalIgnoreCase) && !Built.IsMatch(s); }; int session; using (var self = Process.GetCurrentProcess()) session = self.SessionId; var shops = new HashSet<string>(HeavyApp.Known.Where(h => h.Shop != null).SelectMany(h => h.Names), StringComparer.OrdinalIgnoreCase); string me = Path.GetFileName(typeof(Crowd).Assembly.Location);
            // Chi ha dentro un gioco aperto, anche solo perche lo ha avviato, o una protezione non si chiude: potrebbe esserci una partita in corso.
            var all = new Dictionary<string, Crowd>(StringComparer.OrdinalIgnoreCase);
            foreach (var x in photo)
            {
                int pid = (int)x.Key, root = outside(pid) ? pid : 0, at = pid; long born = x.Value.Born;
                // si risale a chi lo ha aperto; ci si ferma ai negozi di giochi e a OkCapo, che aprono programmi di altri
                for (int i = 0; i < 16; i++) { int up; if (!parents.TryGetValue(at, out up) || up <= 4 || !photo.ContainsKey(up) || photo[up].Born > born) break; string n = photo[up].Name; if (Regex.IsMatch(n, @"^(explorer|services|svchost|wininit|winlogon|userinit|sihost|OkCapo.*)\.exe$", RegexOptions.IgnoreCase)) break; if (outside(up)) { if (shops.Contains(Path.GetFileNameWithoutExtension(n)) && root != 0 && !string.Equals(Path.GetDirectoryName(paths[up]), Path.GetDirectoryName(paths[root]), StringComparison.OrdinalIgnoreCase) && !shops.Contains(Path.GetFileNameWithoutExtension(photo[root].Name))) break; if (root != 0 && !Tools.IsMatch(paths[up]) && Apart(photo[root].Name, n)) break; root = up; } born = photo[up].Born; at = up; }
                // I pezzi di pagine web sono di chi li ha aperti: quelli della ricerca di Windows sono di Windows, quelli di WhatsApp sono di WhatsApp.
                if (root != 0 && WebPiece(paths[root])) { int up = Opener(root, parents, p => photo.ContainsKey(p) ? photo[p].Name : null, p => photo[p].Born); if (up > 0) root = outside(up) ? up : 0; }
                bool play = game != null && game.Contains(pid); string leaf = root == 0 ? "" : Path.GetFileName(paths[root]); bool tool = !play && root != 0 && Tools.IsMatch(paths[root]); string title = play ? "Il gioco" : root == 0 ? "Windows" : tool ? "Lavori di altri programmi" : Regex.IsMatch(leaf, "^nv", RegexOptions.IgnoreCase) && paths[root].IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 ? "NVIDIA" : NameOf(paths[root]); Crowd c;
                if (!all.TryGetValue(title, out c)) all[title] = c = new Crowd { Title = title, Exe = root == 0 ? "" : paths[root], System = !play && root == 0, Game = play, Own = root != 0 && string.Equals(Path.GetFileName(paths[root]), me, StringComparison.OrdinalIgnoreCase), Busy = root != 0 && (tool || Works.IsMatch(Path.GetFileName(paths[root]))), Service = root != 0 && SessionOf(root) != session, Web = root != 0 && string.Equals(Path.GetFileName(paths[root]), "msedgewebview2.exe", StringComparison.OrdinalIgnoreCase) };
                c.Pids.Add(pid); c.Ram += x.Value.Ram; if (OkCapoApp.Game.Alive(x.Value.Name, paths[pid]) || root != 0 && OkCapoApp.Game.IsHome(paths[root])) c.Playable = true;
            }
            // Anche chi ha aperto il gioco resta fuori: certi giochi si chiudono insieme al programma che li ha avviati.
            var kin = OkCapoApp.Sweep.Family(photo.Keys.Select(k => (int)k).Where(k => k > 4 && (game != null && game.Contains(k) || OkCapoApp.Game.Alive(photo[(uint)k].Name, paths[k]))).ToList(), parents); foreach (var c in all.Values) if (!c.System && c.Pids.Any(kin.Contains)) c.Playable = true;
            return all.Values.OrderByDescending(c => c.Count).ThenByDescending(c => c.Ram).ToList();
        }
        // Un programma conosciuto resta se stesso anche se lo ha aperto un altro: Chrome aperto da un collegamento in Discord e Chrome, non un pezzo di Discord.
        internal static bool Apart(string inside, string opener) { Func<string, HeavyApp> of = x => HeavyApp.Known.FirstOrDefault(h => h.Names.Contains(Path.GetFileNameWithoutExtension(x), StringComparer.OrdinalIgnoreCase)); var a = of(inside); return a != null && a != of(opener); }
        static bool WebPiece(string path) { return path != null && path.EndsWith("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase); }
        // Chi ha aperto un pezzo di pagina web: il primo sopra che non e un altro pezzo, nato prima di lui. 0 = non c'e piu, e allora si lascia com'e.
        internal static int Opener(int pid, Dictionary<int, int> parents, Func<int, string> name, Func<int, long> born)
        {
            int at = pid, up; for (int i = 0; i < 16; i++) { if (!parents.TryGetValue(at, out up) || up <= 4) return 0; string n = name(up); if (n == null || born(up) > born(at)) return 0; if (!WebPiece(n)) return up; at = up; } return 0;
        }
        [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(int pid, out int session);
        static int SessionOf(int pid) { int s; return ProcessIdToSessionId(pid, out s) ? s : -1; }
        // Si puo proporre di chiuderlo? Mai Windows, il gioco, le protezioni, i driver, mouse e cuffie, o dove ci sono lavori in corso.
        public bool Closable { get { return !System && !Own && !Game && !Playable && !Busy && !Service && !Web && !Watched.Program(Title) && !Hush.Keeps(Path.GetFileNameWithoutExtension(Exe)); } }
        // Lo stesso programma puo essere aperto anche da un altro utente rimasto collegato: quello non e di chi sta giocando, e non si tocca.
        static readonly int here = Process.GetCurrentProcess().SessionId; internal static Func<int, bool> Ours = id => SessionOf(id) == here;
        // Prima chiede con gentilezza a tutte le finestre. Chi ne ha e non si chiude resta aperto, forse chiede di salvare.
        // Vicino all'orologio puo esserci una VPN, una copia o un invio: a forza si chiude solo se pressed, cioe se la persona ha scelto proprio questo programma e ha premuto lei il pulsante.
        public static bool Close(string title, bool pressed)
        {
            var c = Now(null).FirstOrDefault(x => x.Title == title); if (c == null) return true; if (!c.Closable) return false; var live = new HashSet<int>(c.Pids.Where(Ours)); if (live.Count == 0) return false; var windows = Native.Windows(live); if (windows.Count == 0 && !pressed) return false; var born = Door.Born(live);
            foreach (var w in windows) Native.AskToClose(w); var clock = Stopwatch.StartNew(); while (windows.Count > 0 && clock.ElapsedMilliseconds < 5000) { Thread.Sleep(250); if (Native.Windows(live).Count == 0) break; } if (Native.Windows(live).Count > 0) return false;
            // Le finestre sono sparite, ma puo darsi che stia ancora salvando: gli si lascia il tempo di uscire da solo.
            if (windows.Count > 0) { clock.Restart(); while (clock.ElapsedMilliseconds < 6000 && Door.Left(born) > 0) Thread.Sleep(250); if (Native.Windows(live).Count > 0) return false; } // si e aperta una domanda: la persona deve poter rispondere
            if (Door.Left(born) == 0) return true; if (!pressed) return false; Door.Kill(born); for (int i = 0; i < 12 && Door.Left(born) > 0; i++) Thread.Sleep(250); return Door.Left(born) == 0;
        }
    }
}
