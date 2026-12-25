using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace OkCapoApp
{
    // La pagella di una partita: quello che si sa a gioco chiuso. Gli FPS stanno nel loro diario e si ritrovano dall'ora.
    public class MatchCard
    {
        static readonly CultureInfo In = CultureInfo.InvariantCulture; static readonly object gate = new object();
        public string Game = "", Title = ""; public DateTime From, To; public NetStory Net; public Crash Crash; public int Heat, Calm; public double Weight = -1; public int Drain; public string Line = ""; public bool Checked; // Checked = le chiusure si sono potute leggere
        internal const int Hot = 90; // le schede dei portatili lavorano normali fino a 87: sotto i 90 non si allarma nessuno
        public double Minutes { get { return (To - From).TotalMinutes; } }
        static string FilePath { get { return Path.Combine(Store.Dir, "pagelle.txt"); } }
        static string Day(DateTime d) { return d.ToString("yyyyMMddHHmmss", In); }
        string Row { get { return string.Join("\t", new[] { Uri.EscapeDataString(Game), Uri.EscapeDataString(Title), Day(From), Day(To), Heat.ToString(In), Calm.ToString(In), Checked ? "si" : "no", Net == null ? "" : Net.Text, Crash == null ? "" : Crash.Text, Weight < 0 ? "" : Weight.ToString("0.00", In), Drain.ToString(In), Uri.EscapeDataString(Line) }); } }
        static MatchCard Parse(string s)
        {
            var p = s.Split('\t'); DateTime a, b; int h, c, dr; double w; if (p.Length < 9 || p.Length > 12 || !DateTime.TryParseExact(p[2], "yyyyMMddHHmmss", In, DateTimeStyles.None, out a) || !DateTime.TryParseExact(p[3], "yyyyMMddHHmmss", In, DateTimeStyles.None, out b) || !int.TryParse(p[4], out h) || !int.TryParse(p[5], out c) || b.Year > 2200) return null;
            return new MatchCard { Game = Uri.UnescapeDataString(p[0]), Title = Uri.UnescapeDataString(p[1]), From = a, To = b, Heat = h, Calm = c, Checked = p[6] == "si", Net = NetStory.Parse(p[7]), Crash = Crash.Parse(p[8]), Weight = p.Length > 9 && double.TryParse(p[9], NumberStyles.Float, In, out w) && w >= 0 && w <= 100 ? w : -1, Drain = p.Length > 10 && int.TryParse(p[10], out dr) && dr > 0 && dr <= 100 ? dr : 0, Line = p.Length > 11 ? Uri.UnescapeDataString(p[11]) : "" };
        }
        public static List<MatchCard> All() { lock (gate) { try { return File.Exists(FilePath) ? File.ReadAllLines(FilePath, Encoding.UTF8).Select(Parse).Where(t => t != null).ToList() : new List<MatchCard>(); } catch (IOException) { return new List<MatchCard>(); } } }
        // Se il file e occupato si aspetta: riscriverlo senza averlo letto cancellerebbe le pagelle di prima.
        static List<MatchCard> Read() { for (int i = 0; ; i++) try { return File.Exists(FilePath) ? File.ReadAllLines(FilePath, Encoding.UTF8).Select(Parse).Where(t => t != null).ToList() : new List<MatchCard>(); } catch (IOException) { if (i >= 20) throw; Thread.Sleep(50); } }
        public void Save() { lock (gate) { var l = Read(); l.Add(this); Store.WriteSafely(FilePath, string.Concat(l.Skip(Math.Max(0, l.Count - 200)).Select(t => t.Row + "\r\n").ToArray())); } }
        // La misura di questa partita, se c'e: quella salvata mentre la partita finiva.
        public FpsResult Fps(IEnumerable<FpsResult> past) { return past.LastOrDefault(m => m.Game == Game && m.When >= From && m.When <= To.AddMinutes(3)); }
        // Questa chiusura appartiene gia a questa partita?
        internal bool Told(Crash c) { return c.When <= To || Crash != null && Math.Abs((c.When - Crash.When).TotalSeconds) <= 5; }
        // Una riga per la nuvoletta. null = non c'e niente da dire.
        public string Short { get { if (Crash != null) return Crash.Title(Title) + ". Aprimi: ti dico cosa si sa."; return Net != null && Net.Loud ? Net.Title + "." : null; } }
    }

    // Segue una partita dall'inizio alla fine, per la finestra o per il guardiano: mai tutti e due insieme.
    public sealed class Round : IDisposable
    {
        static readonly CultureInfo In = CultureInfo.InvariantCulture; static string Name { get { return Store.Shared("OkCapoPartita"); } }
        readonly Game game; DateTime from = DateTime.Now, seen = DateTime.Now; readonly EventWaitHandle mine; volatile Wire wire; DateTime noted; int heat, calm; bool over;
        Round(Game g, EventWaitHandle m) { game = g; mine = m; }
        // Quanto processore ha usato OkCapo stesso, in percentuale su tutto il PC.
        readonly TimeSpan spent = Spent(); readonly DateTime began = DateTime.UtcNow;
        static TimeSpan Spent() { try { using (var p = System.Diagnostics.Process.GetCurrentProcess()) return p.TotalProcessorTime; } catch (Exception) { return TimeSpan.Zero; } }
        double Own() { double t = (DateTime.UtcNow - began).TotalMilliseconds; return t < 60000 || spent == TimeSpan.Zero ? -1 : Math.Max(0, Math.Min(100, (Spent() - spent).TotalMilliseconds * 100 / t / Environment.ProcessorCount)); }
        static string FilePath { get { return Path.Combine(Store.Dir, "partita-aperta.txt"); } }
        // Uno solo alla volta, fra finestra e guardiano. null = lo sta gia facendo l'altro.
        internal static bool Busy { get { EventWaitHandle e; if (!EventWaitHandle.TryOpenExisting(Name, out e)) return false; e.Dispose(); return true; } } // qualcuno sta ancora finendo i conti di una partita
        static EventWaitHandle Take() { bool made; var e = new EventWaitHandle(false, EventResetMode.ManualReset, Name, out made); if (made) return e; e.Dispose(); return null; }
        public static Round Begin(Game g)
        {
            if (g == null || g.IsRiot) return null; var e = Take(); if (e == null) return null;
            var r = new Round(g, e); try { r.Follow(); r.Note(); } catch (Exception x) { Store.Log("Partita, non la seguo: " + x.Message); } return r;
        }
        // Ogni minuto lascia scritto che la partita e aperta e quanto scalda la scheda video: se il PC si spegne di colpo, alla riaccensione si sa cosa stava succedendo.
        void Awake() { var now = DateTime.Now; var gap = now - seen; seen = now; if (gap.TotalMinutes > 2) from = from.Add(gap); } // fra due sguardi passano pochi secondi: se sono minuti, il PC dormiva e non si giocava
        int spots; // qualche tentativo, poi basta: serve solo a sapere su quale schermo si gioca
        void Spot() { if (spots >= 12) return; spots++; try { if (!game.Pids().Contains(Hush.Front())) return; var d = Displays.Under(Hush.Window); if (d.Length == 0) return; spots = 12; if (Store.Pref("schermo-di|" + game.Id, "") != d) Store.SetPref("schermo-di|" + game.Id, d); } catch (Exception) { } }
        // La carica del portatile e la memoria usata dal gioco. La memoria la dice Windows nel suo elenco dei processi: il gioco non viene aperto.
        int charge = -1, level = -1; bool plugged = true; long ram; readonly HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // i programmi del gioco visti in partita: non sono "qualcuno che usava la linea"
        void Weigh() { try { int now = Juice.Charge(); if (now >= 0) { if (charge < 0) charge = now; level = now; if (Juice.State == 1) plugged = false; } } catch (Exception) { } try { long sum = 0; foreach (var id in game.Pids()) try { using (var p = System.Diagnostics.Process.GetProcessById(id)) { sum += p.WorkingSet64; names.Add(p.ProcessName + ".exe"); } } catch (ArgumentException) { } ram = Math.Max(ram, sum >> 20); } catch (Exception) { } }
        public void Look() { if (over) return; Awake(); Spot(); Follow(); if ((DateTime.Now - noted).TotalSeconds < 60) return; try { calm = Math.Max(calm, Hush.Count); var g = Gpu.Now(); if (g != null && g.Temp > 0 && g.Temp < 130) heat = Math.Max(heat, g.Temp); Weigh(); Note(); if (over) Clear(); } catch (Exception) { noted = DateTime.Now; } }
        // Chi spegne "Guarda anche la rete" mentre gioca deve vederla smettere subito, e chi la accende vederla partire.
        void Follow() { try { bool want = Wire.Wanted(game); if (wire != null && !want) { wire.Dispose(); wire = null; } else if (wire == null && want) { var w = new Wire(); wire = w; w.Start(); if (over) w.Dispose(); } } catch (Exception e) { Store.Log("Rete, non la seguo: " + e.Message); } }
        internal bool Watching { get { return wire != null; } }
        void Note() { noted = DateTime.Now; Store.WriteSafely(FilePath, string.Join("\t", new[] { Uri.EscapeDataString(game.Id), Uri.EscapeDataString(game.Title), from.ToString("yyyyMMddHHmmss", In), noted.ToString("yyyyMMddHHmmss", In), heat.ToString(In), calm.ToString(In) })); }
        static void Clear() { try { File.Delete(FilePath); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        // Fine partita: si guarda se il gioco si e chiuso da solo e com'e andata la rete. Lontano dalla finestra: ci mette qualche istante.
        public MatchCard End()
        {
            if (over) return null; over = true; Awake();
            try
            {
                var t = new MatchCard { Game = game.Id, Title = game.Title, From = from, To = DateTime.Now, Heat = heat, Calm = calm, Weight = Own(), Drain = plugged && Juice.Weak(charge, level) ? charge - level : 0 }; if (ram > 0) Store.SetPref("ram-di|" + game.Id, ram.ToString(In)); if (wire != null) t.Net = wire.End(); if (t.Net != null && t.Net.Bad) t.Line = Eaters.During(from, DateTime.Now, n => names.Contains(n) || Eaters.Named(n, game.Title) || game.Source == "FiveM" && n.StartsWith("fivem", StringComparison.OrdinalIgnoreCase) || game.Launch != null && game.Launch.EndsWith("\\" + n, StringComparison.OrdinalIgnoreCase)); if (names.Count == 0 && game.Source != "FiveM") t.Line = ""; // gioco mai visto da vicino: meglio tacere che accusare lui
                // Una chiusura gia raccontata nella pagella di prima non si racconta due volte, se il gioco e stato riaperto subito.
                try { var before = MatchCard.All().LastOrDefault(c => c.Game == game.Id); var l = Crash.Between(game, from.AddSeconds(-30), t.To).Where(c => before == null || !before.Told(c)).ToList(); t.Crash = l.LastOrDefault(c => c.Kind != "avvio") ?? (t.Minutes < 5 ? l.LastOrDefault() : null); t.Checked = l.Count == 0 || t.Crash != null; } catch (Exception e) { Store.Log("Chiusure non lette: " + e.Message); }
                if (t.Minutes < 1 && t.Crash == null) return null; try { t.Save(); } catch (Exception e) { Store.Log("Pagella non salvata: " + e.Message); } if (t.Crash != null) Store.Log(t.Crash.Title(t.Title) + ": " + t.Crash.Kind + ", " + t.Crash.Module + " " + t.Crash.Code); return t;
            }
            finally { Dispose(); }
        }
        bool gone; public void Dispose() { over = true; if (gone) return; gone = true; if (wire != null) wire.Dispose(); Clear(); mine.Dispose(); }

        // All'accensione. Se c'e scritta una partita aperta che nessuno sta seguendo, OkCapo non ha potuto finire il suo lavoro: o si e chiusa lei, o si e spento il PC.
        // Torna la pagella solo se il PC si e spento di colpo. dead e boot si cambiano nelle prove.
        public static MatchCard Recover() { DateTime boot = DateTime.Now - Pc.Uptime, inside = Entered(); return Recover(inside > boot ? inside : boot, Crash.Dead); }
        // L'ora in cui la persona e entrata in Windows. Con l'avvio rapido "Arresta" non azzera il contatore del PC, ma questa cambia.
        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)] static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int what, out IntPtr data, out int size);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
        internal static DateTime Entered()
        {
            try { IntPtr p; int n; if (!WTSQuerySessionInformationW(IntPtr.Zero, -1, 24, out p, out n)) return DateTime.MinValue; try { long t = n >= 216 ? Marshal.ReadInt64(p, 200) : 0; return t > 0 ? DateTime.FromFileTimeUtc(t).ToLocalTime() : DateTime.MinValue; } finally { WTSFreeMemory(p); } } catch (Exception) { return DateTime.MinValue; }
        }
        internal static Func<string, bool> opened = id => { var g = Game.All().FirstOrDefault(x => x.Id == id); return g != null && g.IsRunning; };
        internal static MatchCard Recover(DateTime boot, Func<DateTime, Crash> dead) { if (!File.Exists(FilePath) || Turbo.Mine || Turbo.Elsewhere) return null; var e = Take(); if (e == null) return null; try { return Reopen(boot, dead); } finally { e.Dispose(); } }
        static MatchCard Reopen(DateTime boot, Func<DateTime, Crash> dead)
        {
            string[] p; try { p = File.ReadAllText(FilePath, Encoding.UTF8).Split('\t'); } catch (IOException) { return null; }
            DateTime a, last; int h, c; if (p.Length != 6 || !DateTime.TryParseExact(p[2], "yyyyMMddHHmmss", In, DateTimeStyles.None, out a) || !DateTime.TryParseExact(p[3], "yyyyMMddHHmmss", In, DateTimeStyles.None, out last) || !int.TryParse(p[4], out h) || !int.TryParse(p[5], out c)) { Clear(); return null; }
            // Il PC non si e mai spento: si e chiusa solo OkCapo. Dopo mezz'ora i programmi chiusi non si riaprono piu: la persona ha gia fatto da se.
            // Se il gioco e ancora aperto non si riapre niente: la persona sta giocando.
            if (last >= boot) { Clear(); int n = 0; bool still = true; try { still = opened(Uri.UnescapeDataString(p[0])); } catch (Exception) { } if (still || (DateTime.Now - last).TotalMinutes >= 30) Sweep.Fresh(); else n = Sweep.Reopen(); Store.Log("OkCapo si era chiusa durante una partita: rimesso tutto normale. Programmi riaperti: " + n); return null; }
            Crash x; try { x = dead(last); } catch (Exception e) { Store.Log("Spegnimento non letto: " + e.Message); x = null; } Clear(); Sweep.Fresh(); if (x == null) return null; // spento o riavviato normalmente
            var t = new MatchCard { Game = Uri.UnescapeDataString(p[0]), Title = Uri.UnescapeDataString(p[1]), From = a, To = last, Heat = h, Calm = c, Checked = true, Crash = x }; t.Save(); Store.Log("Il PC si è fermato durante una partita: " + t.Title + ", " + x.Kind + (h > 0 ? ", scheda video al massimo a " + h + " gradi" : "")); return t;
        }
        public static string Back(MatchCard t) { return t == null ? null : (t.Crash.Kind == "blu" ? "Mentre giocavi a " + t.Title + " Windows si è fermato con una schermata blu." : "Mentre giocavi a " + t.Title + " il PC si è spento di colpo.") + " OkCapo non ha lasciato niente in sospeso. Nella pagella del gioco trovi cosa guardare." + (t.Heat >= MatchCard.Hot ? " La scheda video era arrivata a " + t.Heat + " gradi: è tanto." : ""); }
    }

    public partial class MainUi
    {
        Round round; MatchCard told; // la partita seguita dalla finestra, e com'e andata l'ultima
        // Come e andata, in poche righe: prima quello che non andava.
        void Report(Panel p, MatchCard t, List<FpsResult> past, List<Crash> old)
        {
            var good = new List<Action<Panel>>(); var bad = new List<Action<Panel>>(); var fps = t.Fps(past);
            if (t.Crash != null) { int n = Math.Max(1, old.Count(c => c.Why == t.Crash.Why)); string more = t.Crash.Whole && t.Heat > 0 ? " In quella partita la scheda video era arrivata a " + t.Heat + " gradi" + (t.Heat >= MatchCard.Hot ? ": è tanto." : ".") : ""; bad.Add(c => Row(c, Icon("\uE7BA", 18, "Warn"), t.Crash.Title(t.Title), t.Crash.Why + more + " " + t.Crash.Then(n), null)); }
            else if (t.Checked) good.Add(c => Row(c, Icon("\uE73E", 18, "Good"), "Nessuna chiusura improvvisa nei registri", (t.Game == "fivem" ? "Né Windows né FiveM ne hanno scritte" : "Windows non ne ha scritte") + " durante la partita.", null));
            if (fps != null)
            {
                var jerk = StutterReport.Load(t.Game); bool rough = fps.Low < fps.Average * 0.5 || jerk != null && jerk.All.Count > Math.Max(2, jerk.Minutes); var before = past.Where(m => m.Game == t.Game && m.When < fps.When && m.Boost == fps.Boost && m.Seconds >= 240 && m.When >= Matches.Pure(t.Game)).ToList(); before = before.Skip(Math.Max(0, before.Count - 5)).ToList();
                string than = ""; if (before.Count >= 2) { double was = before.Average(m => m.Average), diff = fps.Average - was; than = Math.Abs(diff) < was * 0.07 ? " Come le ultime volte." : diff > 0 ? " Sono " + diff.ToString("0", It) + " più delle ultime volte." : " Sono " + (-diff).ToString("0", It) + " meno delle ultime volte: può dipendere anche dal server o dalla zona."; }
                string title = rough ? "FPS poco regolari" : "FPS regolari", info = fps.Average.ToString("0", It) + " di media, " + fps.Low.ToString("0", It) + " nei momenti peggiori." + than; (rough ? bad : good).Add(c => Row(c, rough ? Icon("\uE7BA", 18, "Warn") : Icon("\uE73E", 18, "Good"), title, info, null));
                if (!string.IsNullOrEmpty(fps.Trouble)) bad.Add(c => Row(c, Icon("\uE7BA", 18, "Warn"), Brake.TroubleTitle(fps.Trouble), Brake.TroubleAdvice(fps.Trouble), Cure(fps.Trouble, t.Game)));
            }
            if (t.Line.Length > 0) bad.Add(c => Row(c, Icon("\uE7BA", 18, "Warn"), "Forse qualcuno usava la linea insieme a te", "Mentre giocavi, o nell'ora prima, hanno usato internet: " + t.Line + ". Windows non segna il minuto preciso. Se stavano scaricando, la prossima volta mettili in pausa prima di giocare. Chi scarica da un altro PC o telefono, da qui non lo vedo.", null));
            if (t.Drain > 0) bad.Add(c => Row(c, Icon("\uE7BA", 18, "Warn"), Juice.Title(3), "Batteria scesa del " + t.Drain + "%. " + Juice.Why(3), null));
            if (t.Heat >= MatchCard.Hot && (fps == null || fps.Trouble != "caldo")) bad.Add(c => Row(c, Icon("\uE7BA", 18, "Warn"), "La scheda video ha toccato " + t.Heat + " gradi", "È alto. Togli la polvere da ventole e prese d'aria e lascia spazio attorno al PC.", null));
            if (t.Net != null) { var n = t.Net; (n.Bad ? bad : good).Add(c => Row(c, n.Bad ? Icon("\uE7BA", 18, "Warn") : n.State == "bene" ? Icon("\uE73E", 18, "Good") : Icon("\uE946", 18, "Muted"), n.Title, (n.Detail + " " + n.Then).Trim(), null)); }
            var card = Card(p, "La pagella"); int min = (int)Math.Max(1, Math.Round(t.Minutes)); string did = When(t.From).Up() + ", " + (min == 1 ? "un minuto" : min + " minuti") + " di gioco." + (t.Heat > 0 && t.Heat < MatchCard.Hot ? " Scheda video al massimo a " + t.Heat + " gradi." : "") + (t.Calm > 0 ? " " + (t.Calm == 1 ? "Un programma è rimasto" : t.Calm + " programmi sono rimasti") + " in silenzio." : "") + (t.Weight < 0 ? "" : t.Weight < 0.1 ? " OkCapo ha usato meno dello 0,1% del processore." : " OkCapo ha usato il " + t.Weight.ToString("0.0", CultureInfo.GetCultureInfo("it-IT")) + "% del processore.");
            var sum = Row(card, bad.Count == 0 ? "Niente da segnalare" : bad.Count == 1 ? "Una cosa da guardare" : bad.Count + " cose da guardare", did, null); sum.Title.FontSize = 20; foreach (var x in bad.Concat(good)) x(card);
            if (t.Net == null && !Wire.On) WireRow(card);
        }
        void WireRow(Panel card)
        {
            Row(card, "Guarda anche la rete", "Quando il gioco scatta o ti butta fuori, ti dico se era il PC, casa tua o la linea. Ogni due secondi, solo mentre giochi, mando un segnale piccolissimo al tuo router e uno a internet: a Cloudflare, e a Google se il primo non risponde bene. Come ogni sito vedono il tuo indirizzo internet, nient'altro.",
                Toggle("Guarda anche la rete", Wire.On, on => { Wire.On = on; return null; }, () => Wire.On, on => on ? "Quando giochi guardo anche la rete." : "Non guardo più la rete, nemmeno nella partita aperta."));
        }
        // Le ultime volte che questo gioco si e chiuso da solo, anche prima di avere OkCapo.
        void Shuts(Panel p, Game g, List<Crash> old, MatchCard shown)
        {
            var l = old.Where(c => shown == null || shown.Crash == null || Math.Abs((c.When - shown.Crash.When).TotalSeconds) > 90).OrderByDescending(c => c.When).ToList(); if (l.Count == 0) return; var c1 = Card(p, "Quando si è chiuso da solo"); Row(c1, (shown != null && shown.Crash != null ? "Altre volte" : "Volte") + " negli ultimi due mesi: " + l.Count, "Lo leggo da quello che " + (g.Source == "FiveM" ? "scrivono Windows e FiveM." : "scrive Windows."), null);
            foreach (var x in l.Take(4)) Row(c1, Icon("\uE946", 18, "Muted"), x.Title(g.Title), x.Why, null); var top = l.GroupBy(c => c.Why).OrderByDescending(k => k.Count()).First(); if (l.Count > 4) Row(c1, l.Count == 5 ? "E un'altra" : "E altre " + (l.Count - 4), "", null); if (top.Count() >= 2) Row(c1, "Il motivo più frequente", top.First().Why + " " + top.First().Then(top.Count()), null);
        }
        static List<Crash> OldShuts(Game g) { try { var l = Crash.Between(g, DateTime.Now.AddDays(-60), DateTime.Now); l.AddRange(MatchCard.All().Where(t => g != null && t.Game == g.Id && t.Crash != null && t.Crash.Whole && t.Crash.When > DateTime.Now.AddDays(-60)).Select(t => t.Crash)); return l; } catch (Exception e) { Plain(e); return new List<Crash>(); } }
        // Una chiusura delle ultime ventiquattro ore, finche non la si guarda.
        static Crash Fresh_(string id) { var t = MatchCard.All().LastOrDefault(x => x.Game == id); return t != null && t.Crash != null && t.To > DateTime.Now.AddHours(-24) && Store.Pref("vista|" + id, "") != t.Crash.Text ? t.Crash : null; }
    }
}
