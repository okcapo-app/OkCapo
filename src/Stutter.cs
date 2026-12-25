using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace OkCapoApp
{
    // Uno scatto: per un attimo il gioco non ha mandato immagini. Cause = chi lavorava in quel momento, per quello che si vede da fuori.
    public class Stutter { public DateTime When; public int Ms; public string Cause = "gioco"; }

    // Il testimone: una volta al secondo guarda chi usa processore, disco e memoria. Non entra nel gioco: legge l'elenco di Windows, come Gestione attivita.
    public class Witness : IDisposable
    {
        public class Shot { public DateTime At; public double Span = 1; public Dictionary<string, double> Cpu = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase); public long GameRead, Faults, Free, OtherIo; public double Wait, Pages; public string Other = ""; public bool Front = true; public double Limit = 1; }
        readonly List<Shot> shots = new List<Shot>(); Thread t; volatile bool closed; long total;
        public Func<ICollection<int>> Game = () => new int[0]; public Func<int> Front = () => Hush.Front();
        [StructLayout(LayoutKind.Sequential)] struct Core { public uint Number, Max, Now, Limit, MaxIdle, Idle; }
        [DllImport("powrprof.dll")] static extern int CallNtPowerInformation(int level, IntPtr i, int il, [Out] Core[] o, int ol);
        // Quanto Windows lascia correre il processore: 1 = tutto. Meno vuol dire calore, batteria o un limite del piano energetico.
        public static double Limit() { try { var c = new Core[Environment.ProcessorCount]; if (CallNtPowerInformation(11, IntPtr.Zero, 0, c, c.Length * 24) != 0) return 1; double max = c.Sum(x => (double)x.Max), lim = c.Sum(x => (double)x.Limit); return max <= 0 || lim <= 0 ? 1 : Math.Min(1, lim / max); } catch (Exception) { return 1; } }

        public void Start() { t = new Thread(Look) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; t.Start(); }
        void Look()
        {
            Dictionary<long, Busy.One> a = null; long at = 0; int me = Process.GetCurrentProcess().Id;
            using (var pulse = new Pulse()) while (!closed)
            {
                try { long now = Stopwatch.GetTimestamp(); var b = Busy.Photo(); if (a != null) { var s = Compare(a, b, (now - at) / (double)Stopwatch.Frequency, Game(), me, Front()); if (s != null) pulse.Read(s); Add(s); } a = b; at = now; } catch (Exception) { a = null; }
                for (int i = 0; i < 10 && !closed; i++) Thread.Sleep(100);
            }
        }
        public void Add(Shot s) { if (s == null) return; lock (shots) { shots.Add(s); if (shots.Count > 15000) shots.RemoveRange(0, 1000); } }
        internal static Shot Compare(Dictionary<long, Busy.One> a, Dictionary<long, Busy.One> b, double span, ICollection<int> game, int me, int front)
        {
            if (span <= 0.05) return null; long tot, free; Native.Memory(out tot, out free); var s = new Shot { At = DateTime.Now, Span = span, Free = free, Front = game.Count == 0 || game.Contains(front), Limit = Limit() }; var io = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var x in b)
            {
                Busy.One old; if (x.Key == 0 || !a.TryGetValue(x.Key, out old) || old.Born != x.Value.Born) old = new Busy.One { Time = 0 }; if (x.Key == 0) continue; int pid = (int)x.Key;
                long read = Math.Max(0, x.Value.Read - old.Read), write = Math.Max(0, x.Value.Write - old.Write);
                if (game.Contains(pid)) { s.GameRead += read; s.Faults += Math.Max(0, x.Value.Faults - old.Faults); continue; }
                if (pid == me) continue; string n = Name(pid, x.Value.Name); double c = (x.Value.Time - old.Time) / (span * 1e7 * Environment.ProcessorCount) * 100; if (c >= 1) { double v; s.Cpu.TryGetValue(n, out v); s.Cpu[n] = Math.Min(100, v + c); }
                if (read + write > 1 << 20) { long k; io.TryGetValue(n, out k); io[n] = k + read + write; }
            }
            if (io.Count > 0) { var top = io.OrderByDescending(x => x.Value).First(); s.Other = top.Key; s.OtherIo = top.Value; } return s;
        }
        // Un nome che si capisce: i pezzi di Windows insieme, l'antivirus per quello che e.
        public static string Name(int pid, string exe)
        {
            string n = Regex.Replace(exe ?? "", @"\.exe$", "", RegexOptions.IgnoreCase); if (Regex.IsMatch(n, "^(MsMpEng|MpDefenderCoreService|NisSrv|MpCmdRun)$", RegexOptions.IgnoreCase)) return "l'antivirus";
            if (pid == 4 || n.Length == 0 || Regex.IsMatch(n, "^(System|Registry|Memory Compression|Secure System|svchost|dwm|csrss|lsass|services|explorer|SearchIndexer|SearchHost|WmiPrvSE|audiodg|conhost|RuntimeBroker|TiWorker|TrustedInstaller|CompatTelRunner|taskhostw|sihost|spoolsv|winlogon|wininit|smss|fontdrvhost|ctfmon|StartMenuExperienceHost|ShellExperienceHost)$", RegexOptions.IgnoreCase)) return "Windows"; return n;
        }
        static double Middle(IEnumerable<double> l) { var x = l.OrderBy(v => v).ToList(); return x.Count == 0 ? 0 : x[x.Count / 2]; }
        // Quanto e probabile vederlo almeno "seen" volte su "n" solo per caso.
        static double Luck(int n, int seen, double p) { double sum = 0, one = Math.Pow(1 - p, n); for (int k = 0; k < seen; k++) { sum += one; one *= (n - k) / (k + 1.0) * p / Math.Max(1e-9, 1 - p); } return Math.Max(0, 1 - sum); }
        // Che cosa succedeva in ogni secondo: chi si e svegliato, se il gioco caricava, se un altro occupava il disco. Il numero dice quanto forte.
        List<Dictionary<string, double>> Signs(List<Shot> all)
        {
            double least = Math.Max(5, 80.0 / Environment.ProcessorCount), read = Math.Max(12 << 20, Middle(all.Select(s => (double)s.GameRead)) * 2);
            return all.Select((s, i) =>
            {
                // Svegliarsi si misura sui secondi vicini: chi lavora sempre, o da un po', non e una sorpresa per il gioco.
                var d = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase); foreach (var x in s.Cpu) if (x.Value >= least) { double c, usual = Middle(Enumerable.Range(i - 15, 31).Where(k => k >= 0 && k < all.Count).Select(k => all[k].Cpu.TryGetValue(x.Key, out c) ? c : 0)); if (x.Value >= usual * 1.8 + 2) d["programma:" + x.Key] = 1000 + x.Value - usual; }
                if (s.GameRead >= read) d["carica"] = 500; if (s.OtherIo >= 80L << 20) d["disco:" + s.Other] = 100; return d;
            }).ToList();
        }
        // Chi c'era durante ogni scatto. Esserci non basta: si da la colpa solo a chi lavora molto piu spesso durante gli scatti che nei momenti normali.
        // Cause = null vuol dire che il gioco non era davanti, quindi non era uno scatto vero.
        public void Judge(List<Stutter> list)
        {
            List<Shot> all; lock (shots) all = shots.ToList(); foreach (var x in list) x.Cause = "gioco"; if (all.Count == 0 || list.Count == 0) return; if (total == 0) { long f; Native.Memory(out total, out f); }
            var signs = Signs(all); var near = new List<int>[list.Count]; var calm = Enumerable.Repeat(true, all.Count).ToArray();
            for (int i = 0; i < list.Count; i++)
            {
                DateTime end = list[i].When, from = end.AddMilliseconds(-list[i].Ms - 300), to = end.AddMilliseconds(300); near[i] = new List<int>();
                for (int k = 0; k < all.Count; k++) { DateTime b = all[k].At, a = b.AddSeconds(-all[k].Span); if (b >= from && a <= to) near[i].Add(k); if (b >= from.AddSeconds(-2) && a <= to.AddSeconds(2)) calm[k] = false; if (!all[k].Front && b > from.AddSeconds(-2.5) && a <= to) list[i].Cause = null; }
            }
            var quiet = Enumerable.Range(0, all.Count).Where(k => calm[k] && all[k].Front).ToList(); if (quiet.Count < 10) quiet = Enumerable.Range(0, all.Count).ToList(); var real = Enumerable.Range(0, list.Count).Where(i => list[i].Cause != null && near[i].Count > 0).ToList(); if (real.Count == 0) return;
            double width = real.Average(i => near[i].Count); var guilty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in real.SelectMany(i => near[i]).SelectMany(k => signs[k].Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList())
            {
                // chance = quanto spesso ci sarebbe comunque, per caso. Con pochi momenti tranquilli da guardare si resta prudenti.
                double chance = 1 - Math.Pow(1 - (quiet.Count(k => signs[k].ContainsKey(n)) + 1) / (double)(quiet.Count + 2), width); int seen = real.Count(i => near[i].Any(k => signs[k].ContainsKey(n)));
                if (Luck(real.Count, seen, chance) <= (n == "carica" ? 0.1 : 0.005)) guilty.Add(n);
            }
            foreach (int i in real)
            {
                if (near[i].Min(k => all[k].Free) < Math.Max(500L << 20, total / 25) && near[i].Max(k => all[k].Faults) >= 200) { list[i].Cause = "memoria"; continue; }
                var top = near[i].SelectMany(k => signs[k]).Where(x => guilty.Contains(x.Key)).OrderByDescending(x => x.Value).Select(x => x.Key).FirstOrDefault(); if (top != null) list[i].Cause = top;
            }
        }
        // Un calo solo: cosa c'era di diverso dal solito in quei secondi. E un indizio, non una prova: chi lo mostra scrive "probabile".
        public void Explain(List<Drop> list, double warm = Drop.Warm)
        {
            List<Shot> all; lock (shots) all = shots.ToList(); foreach (var d in list) d.Cause = d.At < warm ? "inizio" : "gioco"; if (all.Count < 20) { foreach (var d in list) d.Cause = ""; return; } if (total == 0) { long f; Native.Memory(out total, out f); }
            var signs = Signs(all); double slow = Math.Max(0.05, Middle(all.Select(s => s.Wait)) * 3), least = Math.Max(500L << 20, total / 25), usual = Middle(all.Select(s => s.Limit));
            foreach (var d in list)
            {
                DateTime from = d.When.AddSeconds(-d.Span - 1.2), to = d.When.AddSeconds(0.3); var near = Enumerable.Range(0, all.Count).Where(k => all[k].At >= from && all[k].At.AddSeconds(-all[k].Span) <= to).ToList(); if (near.Count == 0) { d.Cause = ""; continue; }
                if (all.Any(s => !s.Front && s.At >= from.AddSeconds(-3) && s.At.AddSeconds(-s.Span) <= to)) { d.Cause = "fuori"; continue; }
                var here = near.Select(k => all[k]).ToList(); double free = here.Min(s => (double)s.Free); if (free < least && (here.Max(s => s.Pages) >= 300 || here.Max(s => s.Faults) >= 200)) { d.Cause = "memoria"; d.Much = free / 1048576; continue; }
                double lim = here.Min(s => s.Limit); if (lim < 0.85 && lim < usual - 0.05) { d.Cause = "freno"; d.Much = lim * 100; continue; }
                var top = near.SelectMany(k => signs[k].Where(x => x.Key.StartsWith("programma:")).Select(x => new { x.Key, Cpu = all[k].Cpu[x.Key.Substring(10)] })).OrderByDescending(x => x.Cpu).FirstOrDefault(); if (top != null) { d.Cause = top.Key; d.Much = top.Cpu; continue; }
                var disk = near.SelectMany(k => signs[k]).Where(x => x.Key.StartsWith("disco:")).Select(x => x.Key).FirstOrDefault(); if (disk != null) { d.Cause = disk; continue; }
                if (here.Max(s => s.Wait) >= slow) { d.Cause = "lento"; continue; } if (d.Cause == "gioco" && near.Any(k => signs[k].ContainsKey("carica"))) d.Cause = "carica";
            }
        }
        // Guai che durano: processore tenuto a freno, memoria del PC finita. Come per la scheda video, contano solo se durano.
        public string Trouble { get { lock (shots) { var l = shots.Where(s => s.Front).ToList(); if (l.Count < 30) return ""; if (l.Count(s => s.Limit < 0.85) > l.Count * 0.3) return "freno-processore"; if (total == 0) { long f; Native.Memory(out total, out f); } return l.Select(s => s.Free).OrderBy(x => x).ElementAt(l.Count / 2) < Math.Max(500L << 20, total / 25) ? "ram" : ""; } } }
        public int Count { get { lock (shots) return shots.Count; } }
        public void Dispose() { closed = true; }
    }

    // Il riassunto degli scatti di una partita.
    public class StutterReport
    {
        public double Minutes; public int Early; public List<Stutter> All = new List<Stutter>();
        public const int Warm = 180; // i primi tre minuti sono caricamenti: si contano a parte
        // big = quando e finita e quanto e durata ogni pausa lunga. usualMs = il tempo normale tra due immagini.
        // warm = 0 quando si sa gia dov'e la partita: li non ci sono caricamenti da togliere.
        public static StutterReport From(IEnumerable<Stutter> big, DateTime first, double seconds, double usualMs, Action<List<Stutter>> judge, double warm = Warm)
        {
            var r = new StutterReport { Minutes = seconds / 60 }; double least = Math.Max(50, usualMs * 4); Stutter last = null; bool lng = warm > 0 && seconds > warm * 1.5;
            foreach (var x in big.Where(b => b.Ms >= least && b.When > first.AddSeconds(20)).OrderBy(b => b.When))
            {
                if (last != null && (x.When - last.When).TotalMilliseconds < x.Ms + 1000) { if (x.Ms > last.Ms) { last.Ms = x.Ms; last.When = x.When; } continue; } // una raffica conta uno
                if (lng && x.When < first.AddSeconds(warm)) { r.Early++; last = null; continue; } last = new Stutter { When = x.When, Ms = x.Ms }; r.All.Add(last);
            }
            if (lng) r.Minutes -= warm / 60; judge(r.All); r.All.RemoveAll(x => x.Cause == null); return r;
        }
        public List<KeyValuePair<string, int>> Causes { get { return All.GroupBy(x => x.Cause).Select(g => new KeyValuePair<string, int>(g.Key, g.Count())).OrderByDescending(x => x.Value).ToList(); } }
        static string Who(string c) { return c.Substring(c.IndexOf(':') + 1); }
        public static string Say(string c)
        {
            if (c.StartsWith("programma:")) return "mentre lavorava " + Who(c); if (c.StartsWith("disco:")) return "mentre " + Who(c) + " usava tanto il disco"; if (c == "memoria") return "con la memoria del PC finita"; if (c == "carica") return "mentre il gioco caricava dal disco"; return "senza un colpevole chiaro";
        }
        public string Title { get { string t = Math.Max(1, Math.Round(Minutes)).ToString("0", CultureInfo.InvariantCulture); t = t == "1" ? "un minuto" : t + " minuti"; return All.Count == 0 ? "Nessuno scatto forte in " + t : All.Count == 1 ? "Uno scatto in " + t : All.Count + " scatti in " + t; } }
        public string Detail
        {
            get
            {
                string early = Early == 0 ? "" : (Early == 1 ? " Un altro è" : " Altri " + Early + " sono") + " nei primi minuti, quando il gioco carica: lì è normale."; if (All.Count == 0) return "Il gioco non si è mai fermato in modo visibile." + early; var top = All.OrderByDescending(x => x.Ms).First();
                string t = string.Join(", ", Causes.Take(4).Select(c => c.Value + " " + Say(c.Key)).ToArray()); return t.Substring(0, 1).ToUpperInvariant() + t.Substring(1) + ". Il più lungo alle " + top.When.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + ", " + (top.Ms >= 1000 ? (top.Ms / 1000.0).ToString("0.0", CultureInfo.GetCultureInfo("it-IT")) + " secondi." : top.Ms + " millesimi di secondo.") + early;
            }
        }
        // Il consiglio per la causa piu frequente. Se non c'e un colpevole lo si dice, senza inventarlo.
        public string[] Advice
        {
            get
            {
                if (All.Count == 0) return null; var c = Causes[0].Key; bool sure = Causes[0].Value * 2 >= All.Count; string maybe = sure ? "" : " Le cause però sono miste.";
                if (c == "programma:l'antivirus" || c == "disco:l'antivirus") return new[] { "Spesso c'era l'antivirus", "Non spegnerlo. Lascialo finire prima di giocare, e non scaricare o installare niente mentre giochi." + maybe };
                if (c == "programma:Windows") return new[] { "Spesso lavorava Windows", "Può essere un aggiornamento o un driver. Lascialo finire e riavvia il PC prima di giocare." + maybe };
                if (c == "disco:Windows") return new[] { "Windows occupava il disco", "Può essere un aggiornamento. Lascialo finire e riavvia il PC prima di giocare." + maybe };
                bool named = c.StartsWith("programma:") || c.StartsWith("disco:"); if (named && Hush.Keeps(Who(c))) return new[] { "Spesso lavorava " + Who(c), "Non chiuderlo: serve al PC o al gioco. Se succede sempre, guarda se c'è un suo aggiornamento." + maybe };
                if (named && Drop.Shop(Who(c))) return new[] { "Spesso lavorava " + Who(c), "Guarda se stava scaricando o aggiornando qualcosa, e mettilo in pausa mentre giochi." + maybe };
                if (c.StartsWith("programma:")) return new[] { "Prova a chiudere " + Who(c), "Si è messo a lavorare proprio quando il gioco scattava. Chiudilo prima della prossima partita e guarda se gli scatti calano." + maybe };
                if (c.StartsWith("disco:")) return new[] { Who(c) + " occupava il disco", "Fermalo mentre giochi: scaricamenti, copie e aggiornamenti fanno aspettare il gioco." + maybe };
                if (c == "memoria") return new[] { "La memoria del PC era finita", "Windows usava il disco al suo posto, che è molto più lento. Chiudi i programmi che ne occupano di più, soprattutto il browser." + maybe };
                if (c == "carica") return new[] { "Il gioco caricava dal disco", "Succede quando arrivi in zone nuove. Aiutano un disco SSD, texture più basse e non svuotare la cache del gioco." + maybe };
                return new[] { "Nessun altro programma li spiega", "Di solito sono il gioco o il server, soprattutto se è pieno. Prova un altro server e confronta. Può aiutare un limite di FPS poco sotto la tua media: il gioco diventa più regolare." + maybe };
            }
        }
        static string Clean(string s) { return Regex.Replace(s ?? "", "[\t\r\n]", " "); }
        public void Save(string game)
        {
            var c = CultureInfo.InvariantCulture; Store.SetPref("scatti|" + game, DateTime.Now.ToString("o", c) + "\t" + Minutes.ToString("0.##", c) + "\t" + Early.ToString(c) + string.Concat(All.OrderByDescending(x => x.Ms).Take(200).Select(x => "\n" + x.When.ToString("o", c) + "\t" + x.Ms.ToString(c) + "\t" + Clean(x.Cause)).ToArray()));
        }
        public static StutterReport Load(string game)
        {
            try
            {
                var c = CultureInfo.InvariantCulture; var raw = Store.Pref("scatti|" + game, ""); if (raw.Length == 0) return null; var l = raw.Split('\n'); var h = l[0].Split('\t'); var r = new StutterReport { Minutes = double.Parse(h[1], c), Early = int.Parse(h[2], c) };
                foreach (var x in l.Skip(1)) { var p = x.Split('\t'); if (p.Length == 3) r.All.Add(new Stutter { When = DateTime.Parse(p[0], c, DateTimeStyles.RoundtripKind), Ms = int.Parse(p[1], c), Cause = p[2] }); } return r;
            }
            catch (Exception) { return null; }
        }
    }

    // A quante corsie va la scheda video nel suo slot: lo dice Windows, con qualunque marca.
    public static class PciLink
    {
        [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Id; public uint Pid; }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint node, ref Key key, out uint type, byte[] buf, ref int size, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_First_Log_Conf(out IntPtr conf, uint node, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Free_Log_Conf_Handle(IntPtr conf);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Next_Res_Des(out IntPtr next, IntPtr now, uint kind, out uint found, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Free_Res_Des_Handle(IntPtr d);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Res_Des_Data(IntPtr d, byte[] buf, uint size, uint flags);
        // La finestra di memoria piu grande assegnata a questo dispositivo, in byte: gli stessi numeri di Gestione dispositivi, Risorse. 0 = non si sa.
        // Oltre i 4 GB Windows la tiene in un elenco a parte (tipo 7): si guardano tutti e due.
        public static long Widest(string device)
        {
            uint node; IntPtr conf; long best = 0; if (string.IsNullOrEmpty(device) || CM_Locate_DevNodeW(out node, device, 0) != 0 || CM_Get_First_Log_Conf(out conf, node, 2) != 0) return 0;
            try
            {
                foreach (uint kind in new uint[] { 1, 7 })
                {
                    IntPtr at = conf, next; uint found; int turn = 0;
                    while (turn++ < 32 && CM_Get_Next_Res_Des(out next, at, kind, out found, 0) == 0)
                    {
                        if (at != conf) CM_Free_Res_Des_Handle(at); at = next; var b = new byte[512]; if (CM_Get_Res_Des_Data(at, b, 512, 0) != 0) continue; ulong from = BitConverter.ToUInt64(b, 8), to = BitConverter.ToUInt64(b, 16); if (to > from && to - from < 1UL << 40) best = Math.Max(best, (long)(to - from + 1));
                    }
                    if (at != conf) CM_Free_Res_Des_Handle(at);
                }
            }
            finally { CM_Free_Log_Conf_Handle(conf); }
            return best < 200L << 20 ? 0 : best; // sotto i 200 MB non e la memoria della scheda: meglio dire che non si sa
        }
        static int Ask(uint node, uint pid) { var k = new Key { Id = new Guid("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62"), Pid = pid }; uint type; var b = new byte[16]; int size = 16; return CM_Get_DevNode_PropertyW(node, ref k, out type, b, ref size, 0) == 0 && size >= 4 ? BitConverter.ToInt32(b, 0) : 0; }
        // now = corsie usate, can = corsie che la scheda sa usare. 0 = non si sa.
        public static void Read(string device, out int now, out int can) { now = can = 0; uint n; if (string.IsNullOrEmpty(device) || CM_Locate_DevNodeW(out n, device, 0) != 0) return; now = Ask(n, 10); can = Ask(n, 12); }
        // Schede da PC fisso che di fabbrica hanno meno corsie: il chip ne dichiara 16, ma sul circuito ce ne sono 8 o 4. Li non c'e niente da spostare.
        const string Eight = @"RTX\s*(3050|4060|5050|5060)(\s*Ti)?\b|RX\s*(5500|6600|6650|7600)(\s*XT)?\b|Arc\b.*\b(A310|A380|B570|B580)\b", Four = @"RX\s*(6400|6500\s*XT)\b";
        // Quante ne ha davvero: 0 = come dice Windows.
        internal static int Born(string card) { string c = (card ?? "").Replace("(TM)", ""); return Regex.IsMatch(c, Four, RegexOptions.IgnoreCase) ? 4 : Regex.IsMatch(c, Eight, RegexOptions.IgnoreCase) ? 8 : 0; }
        internal static int True(string card, int can) { int b = Born(card); return b > 0 && can > b ? b : can; }
        public static string Judge(int now, int can) { return now <= 0 || can <= 0 ? "" : now * 4 <= can && now <= 4 ? "lento" : now * 2 <= can ? "meta" : "pieno"; }
    }
}
