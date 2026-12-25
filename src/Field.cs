using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // Sei in partita, nel menu o in un caricamento? Molti giochi lo scrivono da soli in un diario, un file di testo nella cartella della persona. Qui si legge quello: nel gioco non si entra mai.
    // Dal diario si prendono solo gli orari e se la mappa e un menu. Nomi, indirizzi e tutto il resto si saltano: non si tengono, non si salvano e non escono dal PC.
    public class Field
    {
        public const int Menu = 0, Load = 1, Play = 2, Shut = 3;
        class Run { public readonly List<double[]> Steps = new List<double[]>(), Clocks = new List<double[]>(); public DateTime Wrote; public bool Cropped; } // Steps: ora del diario e stato. Clocks: ora del diario e ora vera
        // Cosa si conta alla fine: i pezzi di partita (da, a), quanti secondi all'inizio il gioco sta ancora caricando, e se ci si puo fidare quando di partita non ce n'e.
        public class Cut { public List<double[]> Match = new List<double[]>(); public double First, Warm; public bool Sure; }

        readonly string kind; readonly Func<string> place; readonly DateTime since = DateTime.Now; readonly object gate = new object(); readonly List<Run> runs = new List<Run>();
        string file; long at; byte[] head = new byte[0]; Run run; int map; bool loading, veiled;
        internal static string Away; // le prove leggono diari finti da qui
        const long Most = 64L << 20; const StringComparison O = StringComparison.Ordinal;
        internal Field(string kind, Func<string> place, DateTime? since = null) { this.kind = kind; this.place = place; if (since != null) this.since = since.Value; }

        static string Local { get { return Away != null ? Path.Combine(Away, "Local") : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static string Documents { get { return Away != null ? Path.Combine(Away, "Documenti") : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } }
        // null = di questo gioco non so dirlo. I giochi Riot non si guardano mai.
        public static Field For(Game g, DateTime? since = null)
        {
            if (g == null || g.IsRiot) return null; string t = (g.Title ?? "").Trim();
            if (g.Source == "FiveM") { var dir = Path.Combine(Away != null ? Path.Combine(Local, "FiveM") : Path.GetDirectoryName(FiveM.Exe), "FiveM.app", "logs"); return new Field("fivem", () => Directory.Exists(dir) ? Directory.GetFiles(dir, "CitizenFX_log_*.log").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).LastOrDefault() : null, since); }
            if (t.StartsWith("Rocket League", StringComparison.OrdinalIgnoreCase)) { var f = Path.Combine(Documents, @"My Games\Rocket League\TAGame\Logs\Launch.log"); return new Field("rocket", () => f, since); }
            if (t.StartsWith("Fortnite", StringComparison.OrdinalIgnoreCase)) { var f = Path.Combine(Local, @"FortniteGame\Saved\Logs\FortniteGame.log"); return new Field("fortnite", () => f, since); }
            if (t.StartsWith("Fall Guys", StringComparison.OrdinalIgnoreCase)) { var f = Path.Combine(Away != null ? Away : Path.GetDirectoryName(Local), @"LocalLow\Mediatonic\FallGuys_client\Player.log"); return new Field("fallguys", () => f, since); }
            if (g.Source == "Roblox") { var dir = Path.Combine(Local, @"Roblox\logs"); return new Field("roblox", () => Directory.Exists(dir) ? Directory.GetFiles(dir, "*_Player_*.log").Where(x => x.IndexOf("CrashHandler", O) < 0).OrderBy(x => File.GetLastWriteTimeUtc(x)).LastOrDefault() : null, since); }
            var names = Projects(g.Folder); if (names.Count == 0) return null; var all = names.Select(n => Path.Combine(Local, n, @"Saved\Logs", n + ".log")).ToList(); return new Field("unreal", () => all.FirstOrDefault(File.Exists), since);
        }
        // I giochi fatti con Unreal hanno tutti la stessa forma: Nome\Binaries\Win64, e il diario in Nome\Saved\Logs.
        internal static List<string> Projects(string folder)
        {
            var l = new List<string>(); if (string.IsNullOrEmpty(folder)) return l;
            try
            {
                var m = Regex.Match(folder.TrimEnd((char)92), @"\\([^\\]+)\\Binaries\\Win64(\\|$)", RegexOptions.IgnoreCase); if (m.Success) { l.Add(m.Groups[1].Value); return l; } if (!Directory.Exists(folder)) return l;
                foreach (var d in Directory.GetDirectories(folder).Take(60)) { var n = Path.GetFileName(d); if (n.Equals("Engine", StringComparison.OrdinalIgnoreCase)) continue; if (Directory.Exists(Path.Combine(d, @"Binaries\Win64"))) l.Add(n); }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return l;
        }

        // Il gioco scrive il diario con comodo: di questi non ci si fida mentre si gioca, solo alla fine.
        bool Late { get { return kind == "rocket"; } }
        // Dopo l'entrata in un server di FiveM si scaricano ancora le sue cose e si sceglie il personaggio.
        double Settle { get { return kind == "fivem" ? 20 : kind == "roblox" ? 10 : 5; } }

        // ---- leggere: solo le righe nuove, una volta ogni tanto. Se il gioco sta scrivendo non lo si disturba.
        public void Read() { lock (gate) try { Follow(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (NotSupportedException) { } }
        void Follow()
        {
            var f = place(); if (f == null || !File.Exists(f)) return; var wrote = File.GetLastWriteTime(f); if (run == null && wrote < since.AddSeconds(-2)) return; // un diario vecchio: il gioco non ha ancora cominciato il suo
            using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var h = new byte[64]; int n = s.Read(h, 0, h.Length); bool same = run != null && string.Equals(f, file, StringComparison.OrdinalIgnoreCase) && s.Length >= at && n >= head.Length && head.SequenceEqual(h.Take(head.Length));
                if (!same) { run = new Run(); runs.Add(run); file = f; at = 0; map = Menu; loading = veiled = false; if (s.Length > Most) { at = s.Length - Most; run.Cropped = true; } }
                head = h.Take(n).ToArray(); run.Wrote = wrote; var b = new byte[1 << 20];
                while (at < s.Length)
                {
                    s.Position = at; int got = 0, k; while (got < b.Length && (k = s.Read(b, got, b.Length - got)) > 0) got += k; int last = Array.LastIndexOf(b, (byte)10, Math.Max(0, got - 1), got); if (last < 0) { if (got < b.Length) return; at += got; continue; } // una riga ancora a meta si legge la volta dopo
                    foreach (var line in Encoding.UTF8.GetString(b, 0, last).Split((char)10)) Line(line); at += last + 1;
                }
            }
        }
        void Line(string l) { if (kind == "rocket") Rocket(l); else if (kind == "fivem") Five(l); else if (kind == "fallguys") Guys(l); else if (kind == "roblox") Blocks(l); else Unreal(l); }
        void Put(double t, int state) { var s = run.Steps; if (s.Count == 0 || (int)s[s.Count - 1][1] != state) s.Add(new[] { t, state }); }

        static readonly Regex Menus = new Regex(@"menu|front_?end|start_?screen|title_?screen|log_?in_?screen|splash|lobby|blank_?map|bootstrap|preload|^(entry|empty|title|start|startup|login|start_?map|title_?map|login_?map|empty_?map)$", RegexOptions.IgnoreCase);
        static readonly Regex Between = new Regex(@"transition(_?map|_?level|_p)?$|^loading(_?map|_?level|_?screen)?$", RegexOptions.IgnoreCase);
        // Da "/Game/Maps/Menu_Start.Menu_Start up for play" o "1.2.3.4:7777/Mappa_P?Nome=..." resta solo la mappa, e di lei solo se e un menu.
        internal static int Kind(string text) { int e = text.IndexOfAny(new[] { '?', ' ', '\r' }); if (e >= 0) text = text.Substring(0, e); text = text.Substring(text.LastIndexOf('/') + 1); e = text.IndexOf('.'); if (e >= 0) text = text.Substring(0, e); return Between.IsMatch(text) ? Load : Menus.IsMatch(text) ? Menu : Play; }

        static readonly Regex Stamp = new Regex(@"^\[(\d{4})\.(\d\d)\.(\d\d)-(\d\d)\.(\d\d)\.(\d\d):(\d{3})\]\[[ \d]{1,8}\](.*)$", RegexOptions.Singleline);
        static readonly Regex True = new Regex(@" up for play \([^)]{1,40}\) at (\d{4})\.(\d\d)\.(\d\d)-(\d\d)\.(\d\d)\.(\d\d)");
        static double Clock(Match m, int g) { try { return Drop.Clock(new DateTime(N(m, g), N(m, g + 1), N(m, g + 2), N(m, g + 3), N(m, g + 4), N(m, g + 5))); } catch (ArgumentOutOfRangeException) { return double.NaN; } }
        static int N(Match m, int g) { return int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture); }
        void Tie(double raw, string l) { var m = True.Match(l); if (!m.Success) return; double t = Clock(m, 1); if (!double.IsNaN(t)) run.Clocks.Add(new[] { raw, t }); }

        void Unreal(string l)
        {
            if (l.IndexOf("LoadMap: ", O) < 0 && l.IndexOf("SeamlessTravel to", O) < 0 && l.IndexOf(" up for play (", O) < 0 && l.IndexOf("LogFortLoadingScreen: ", O) < 0 && l.IndexOf("LogExit: ", O) < 0 && l.IndexOf("Log file closed", O) < 0) return;
            var m = Stamp.Match(l); if (!m.Success) return; double t = Clock(m, 1); if (double.IsNaN(t)) return; t += N(m, 7) / 1000.0; var x = m.Groups[8].Value; const string W = "LogWorld: Bringing World ", V = "LogFortLoadingScreen: ";
            if (x.StartsWith("LogLoad: LoadMap: ", O) || x.StartsWith("LogWorld: SeamlessTravel to", O)) loading = true;
            else if (x.StartsWith(W, O)) { var w = x.Substring(W.Length); if (w.StartsWith("/Temp/", O)) return; Tie(t, l); map = Kind(w); loading = false; } // le mappe provvisorie sono pezzi di quella vera
            else if (kind == "fortnite" && x.StartsWith(V + "Showing loading screen when", O)) veiled = true; else if (kind == "fortnite" && x.StartsWith(V + "Hiding loading screen when", O)) veiled = false;
            else if (x.StartsWith("LogExit: Exiting", O) || x.StartsWith("Log file closed", O)) { Put(t, Shut); return; } else return;
            Put(t, loading || veiled ? Load : map);
        }
        static readonly Regex Old = new Regex(@"^\[(\d{4,8}\.\d\d)\] (Log|Exit): (.*)$", RegexOptions.Singleline);
        void Rocket(string l)
        {
            if (l.IndexOf("LoadMap: ", O) < 0 && l.IndexOf("Bringing ", O) < 0 && l.IndexOf("appRequestExit", O) < 0 && l.IndexOf("Exiting", O) < 0 && l.IndexOf("Log file closed", O) < 0) return;
            var m = Old.Match(l); if (!m.Success) return; double t = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); var x = m.Groups[3].Value;
            if (x.StartsWith("LoadMap: ", O)) loading = true; else if (x.StartsWith("Bringing World ", O)) { Tie(t, l); map = Kind(x.Substring(15)); return; } else if (x.StartsWith("Bringing up level for play", O)) loading = false;
            else if (x.StartsWith("appRequestExit", O) || x.StartsWith("Exiting", O) || x.StartsWith("Log file closed", O)) { Put(t, Shut); return; } else return;
            Put(t, loading ? Load : map);
        }
        static readonly Regex Ms = new Regex(@"^\[ *(\d{1,12})\] (.*)$", RegexOptions.Singleline), Began = new Regex(@"--- BEGIN LOGGING AT \w{3} (\w{3}) +(\d{1,2}) (\d\d):(\d\d):(\d\d) (\d{4}) ---"), Host = new Regex(@"HostState transitioning from HS_[A-Z_]+ to (HS_[A-Z_]+)");
        void Five(string l)
        {
            bool first = l.IndexOf("--- BEGIN LOGGING AT ", O) >= 0; if (!first && l.IndexOf("HostState transitioning", O) < 0) return; var m = Ms.Match(l); if (!m.Success) return; double t = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) / 1000;
            if (first)
            {
                var b = Began.Match(l); DateTime d; if (!b.Success || !DateTime.TryParseExact(b.Groups[2].Value + " " + b.Groups[1].Value + " " + b.Groups[6].Value + " " + b.Groups[3].Value + ":" + b.Groups[4].Value + ":" + b.Groups[5].Value, "d MMM yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d)) return;
                run.Clocks.Add(new[] { t, Drop.Clock(d) }); Put(t, Menu); return;
            }
            var h = Host.Match(l); if (h.Success) Put(t, h.Groups[1].Value == "HS_HOSTED" || h.Groups[1].Value == "HS_JOINED" ? Play : Load);
        }

        // Fall Guys scrive l'ora senza il giorno: e quello che finisce non dopo l'ultima riga scritta.
        static readonly Regex Turn = new Regex(@"^(\d\d):(\d\d):(\d\d)\.(\d{3}): \[GameStateMachine\] Replacing FGClient\.\w+ with FGClient\.State(\w+)");
        void Guys(string l)
        {
            if (l.IndexOf("[GameStateMachine] Replacing ", O) < 0) return; var m = Turn.Match(l); if (!m.Success || N(m, 1) > 23) return; var w = run.Wrote.ToUniversalTime(); var d = w.Date.AddSeconds(N(m, 1) * 3600 + N(m, 2) * 60 + N(m, 3) + N(m, 4) / 1000.0); if (d > w.AddMinutes(5)) d = d.AddDays(-1);
            var s = m.Groups[5].Value; Put(Drop.Clock(d), s == "GameInProgress" ? Play : s == "MainMenu" || s == "Matchmaking" || s.Contains("Reward") ? Menu : Load);
        }
        static readonly Regex Iso = new Regex(@"^(\d{4})-(\d\d)-(\d\d)T(\d\d):(\d\d):(\d\d)\.(\d{3})Z,[^ ]{1,60} \[FLog::(?:(?:Output|Network|SingleSurfaceApp)\] (! Joining game|serverId:|leaveUGCGameInternal|Time to disconnect))?");
        void Blocks(string l)
        {
            if (l.IndexOf("[FLog::", O) < 0) return; var m = Iso.Match(l); if (!m.Success) return; double t = Clock(m, 1); if (double.IsNaN(t)) return; var s = m.Groups[8].Value; if (run.Steps.Count == 0) Put(t, Menu); if (s.Length > 0) Put(t + N(m, 7) / 1000.0, s[0] == '!' ? Load : s == "serverId:" ? Play : Menu); // la prima riga e la pagina iniziale
        }

        // ---- dall'ora del diario a quella del PC
        static readonly DateTime Zero = new DateTime(2020, 1, 1);
        double Real(Run r, double raw)
        {
            bool stamps = kind != "rocket" && kind != "fivem"; if (r.Clocks.Count == 0) return stamps ? Drop.Clock(DateTime.SpecifyKind(Zero.AddSeconds(raw), DateTimeKind.Utc).ToLocalTime()) : double.NaN;
            var c = r.Clocks.OrderBy(x => Math.Abs(x[0] - raw)).First(); double d = c[1] - c[0]; if (stamps) return raw + Math.Round(d / 900) * 900; // le stesse ore, in un altro fuso
            if (Late) { var near = r.Clocks.Select(x => x[1] - x[0]).Where(x => Math.Abs(x - d) < 1.5).ToList(); d = (near.Max() + near.Min() + 1) / 2; } return raw + d; // l'ora vera e scritta senza i decimali
        }
        // Tutti i pezzi in ordine: da, a, cosa. L'ultimo resta aperto finche il gioco non si chiude.
        List<double[]> Parts()
        {
            var l = new List<double[]>(); foreach (var r in runs)
            {
                if (r.Wrote < since.AddSeconds(-2)) continue; for (int i = 0; i < r.Steps.Count; i++) { double a = Real(r, r.Steps[i][0]); if (double.IsNaN(a)) break; if (l.Count > 0) { var p = l[l.Count - 1]; if (a < p[0]) a = p[0]; p[1] = a; } l.Add(new[] { a, double.MaxValue, r.Steps[i][1] }); }
            }
            return l;
        }
        internal List<double[]> All { get { lock (gate) return Parts(); } }
        // Adesso: Menu, Load, Play o Shut. -1 = non lo so.
        public int Now { get { if (Late) return -1; lock (gate) { var p = Parts(); return p.Count == 0 ? -1 : (int)p[p.Count - 1][2]; } } }
        // Il gioco e davanti, ma non si sta giocando.
        public bool Idle { get { int n = Now; return n == Menu || n == Load; } }
        // I momenti da non contare gia adesso. Per i diari scritti con comodo, l'ultimo pezzo potrebbe essere gia finito: non si butta.
        public List<double[]> Out() { lock (gate) return Parts().Where(x => x[2] != Play && (x[1] < double.MaxValue || !Late)).ToList(); }
        // Alla fine. null = il diario non c'e o non dice abbastanza: si conta tutto, come prima.
        public Cut End()
        {
            Read(); lock (gate)
            {
                var p = Parts(); if (p.Count == 0 || runs.Any(r => r.Cropped) && p[0][0] > Drop.Clock(since) + 60) return null; var last = p[p.Count - 1];
                if (Late && last[1] == double.MaxValue && last[2] < Play && Drop.Clock(DateTime.Now) - Drop.Clock(run.Wrote) > 60) return null; // si e chiuso di colpo: le ultime righe non le ha scritte
                var c = new Cut { Sure = kind != "unreal", Warm = kind == "fivem" ? 180 : 0 }; c.Match = p.Where(x => x[2] == Play).Select(x => new[] { x[0] + Settle, x[1] }).Where(x => x[1] - x[0] > 3).ToList(); c.First = c.Match.Count == 0 ? 0 : c.Match[0][0] - Settle; return c;
            }
        }
    }

    // Cosa si e lasciato fuori dall'ultima partita misurata: quanti secondi, e in che punti del grafico.
    public class Left
    {
        public double Away; public List<double> Cuts = new List<double>(); static readonly CultureInfo In = CultureInfo.InvariantCulture;
        static string Key(string game) { return "solo-partita|" + game; }
        public static void Save(string game, DateTime when, double away, IEnumerable<double> cuts) { Store.SetPref(Key(game), when.Ticks.ToString(In) + ";" + away.ToString("0", In) + ";" + string.Join(" ", cuts.Take(60).Select(x => x.ToString("0", In)).ToArray())); }
        public static void Forget(string game) { Store.SetPref(Key(game), null); }
        // null = in quella partita ci sono anche menu e caricamenti.
        public static Left Load(FpsResult r)
        {
            if (r == null) return null; var p = Store.Pref(Key(r.Game), "").Split(';'); double a; if (p.Length != 3 || p[0] != r.When.Ticks.ToString(In) || !double.TryParse(p[1], NumberStyles.Float, In, out a)) return null;
            var l = new Left { Away = a }; foreach (var x in p[2].Split(' ')) if (double.TryParse(x, NumberStyles.Float, In, out a) && a > 0) l.Cuts.Add(a); return l;
        }
        static string Time(double s) { double m = Math.Round(s / 60); return s < 60 ? "meno di un minuto" : m == 1 ? "un minuto" : m.ToString("0", In) + " minuti"; }
        // Una frase per la persona. l = null: dentro c'e tutto.
        public static string Say(string game, Left l)
        {
            if (l == null) return "Qui dentro ci sono anche menu e caricamenti: un calo può essere solo un cambio di schermata."; bool five = game == "fivem"; string only = five ? "Solo dentro il server" : "Solo in partita";
            return l.Away < 15 ? only + ": non c'erano menu o caricamenti da togliere." : only + ": ho tolto " + Time(l.Away) + (five ? " di menu e connessione." : " di menu e caricamenti.");
        }
    }
}
