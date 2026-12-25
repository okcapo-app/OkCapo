using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace OkCapoApp
{
    // La prova da sola: frenare gli altri programmi aiuta davvero questo gioco su questo PC? Gira mentre si gioca e si ricorda com'e andata.
    public class Proof
    {
        readonly string id, title; readonly Func<bool> ready, front, limited; readonly Action<bool> set; readonly Func<long> mark; readonly Func<long, long, FpsResult> slice; readonly int warm;
        readonly ManualResetEvent enough = new ManualResetEvent(false); readonly object gate = new object(); Thread walker; volatile bool left, broken; bool saved; Trial trial; string told = "", was = ""; // was = il verdetto di prima di questa partita
        internal Func<DateTime> Clock = () => DateTime.Now; internal static Func<string> Pc = Machine;
        public Proof(string id, string title, Func<bool> ready, Action<bool> set, Func<long> mark, Func<long, long, FpsResult> slice, Func<bool> front, Func<bool> limited, int warm) { this.id = id; this.title = title; this.ready = ready; this.set = set; this.mark = mark; this.slice = slice; this.front = front; this.limited = limited; this.warm = warm; }
        // Con il freno vero agli altri programmi. FiveM entra nel server piano: si aspetta di piu.
        public static Proof For(Game g, FpsMeter m, Func<ICollection<int>> pids, Func<bool> limited)
        {
            Proof p = null; p = new Proof(g.Id, g.Title, () => Turbo.Mine && Hush.Count > 0, on => { if (on) Hush.Start(p.Pids()); else Hush.Stop(); }, m.Mark, m.Slice, () => p.Pids().Contains(Hush.Front()) && !(m.Field != null && m.Field.Idle), limited, g.Id == "fivem" ? 240 : 90) { Pids = pids, Still = () => Turbo.Mine && Store.Pref("silenzio-giochi", "si") == "si" }; return p;
        }
        public Func<bool> Still = () => true; // falso = nel frattempo qualcuno ha spento tutto o ha tolto l'interruttore: la prova non riaccende niente
        public Func<ICollection<int>> Pids; // cambia se la finestra di OkCapo viene rifatta mentre si gioca
        // Un limite di FPS acceso nasconde qualsiasi guadagno.
        public static bool Capped(FpsMeter m, Brake b) { var r = m.Result(null, 20); if (r == null || b == null) return false; int[] hz; try { hz = Displays.All().Select(x => x.Hz).ToArray(); } catch (Friendly) { hz = new int[0]; } return Brake.Judge(b.Card, r.Average, hz) == "limite"; }

        // ---- quando si fa ----
        static string Day(DateTime d) { return d.ToString("yyyyMMdd", CultureInfo.InvariantCulture); }
        static string Said(string id) { return Store.Pref("prova-silenzio|" + id, ""); }
        // Un mese tra una prova e l'altra. Se non si e riusciti a misurare si riprova dopo una settimana; se sembrava peggio si riprova subito, per esserne sicuri.
        // Il giudice di prima scriveva solo verdetto e giorno, dopo una prova sola: quelli si rifanno.
        internal static bool Due(string id, DateTime now)
        {
            var p = Said(id).Split('|'); DateTime d; if (p.Length < 2 || !DateTime.TryParseExact(p[1], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) || d > now.AddDays(1) || p[0] == "forse-peggio" || p.Length == 2 && p[0] != "niente") return true;
            return (now - d).TotalDays >= (p[0] == "niente" || p[0] == "limite" ? 7 : 30);
        }
        // Qui ha peggiorato due volte: per un mese in questo gioco non si fa.
        public static bool Hurts(string id) { return Said(id).StartsWith("peggio|") && !Due(id, DateTime.Now); }
        static string Machine() { try { var c = Gpu.Cards().FirstOrDefault(x => !x.Integrated) ?? Gpu.Cards().FirstOrDefault(); return (Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "") + "/" + (c == null ? "" : c.Name); } catch (Exception) { return "?"; } }

        // ---- mentre si gioca ----
        public void Start() { walker = new Thread(() => { while (!enough.WaitOne(1000)) if (!Step()) break; }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; walker.Start(); }
        // Un passo al secondo. Falso = finito. Se qualcosa va storto si rimette com'era e per questa partita basta.
        internal bool Step()
        {
            try
            {
                if (trial == null) { if (id == Ladder.Id && Ladder.On || !Due(id, Clock())) return false; /* una prova alla volta */ if (!ready()) return true; was = Said(id).Split('|')[0]; trial = new Trial(Switch, true, mark, slice, warm, Environment.TickCount); trial.Unpack(Store.Pref("coppie-silenzio|" + id, ""), Clock(), Pc()); }
                if (!Allowed()) { broken = true; Undo(); return false; } trial.Tick(Clock(), front()); if (!trial.Over) return true; Save(); return false;
            }
            catch (Exception e) { broken = true; Store.Log("Prova da sola interrotta: " + e.Message); Undo(); return false; }
        }
        // Finita la partita il freno non si riaccende piu, nemmeno se il passo era a meta.
        void Switch(bool on) { lock (gate) { if (on && (left || !Allowed())) return; set(on); } }
        bool Allowed() { try { return Still(); } catch (Exception) { return true; } } // in questo istante gli appunti non si leggono: vale quello di un secondo fa
        void Undo() { if (trial != null) try { trial.Stop(); } catch (Exception e) { Store.Log("Prova da sola: " + e.Message); } }
        // Va chiamata prima di togliere il freno a fine partita. Non da mai errore: dopo di lei si deve sempre arrivare a rimettere tutto normale.
        public void Leave()
        {
            if (left) return; left = true; enough.Set(); if (walker != null && !walker.Join(6000)) Store.Log("Prova da sola: non si è fermata subito."); lock (gate) { } // un cambio gia cominciato finisce qui: dopo nessuno riaccende piu
            Undo(); if (!broken && !saved) Save();
        }
        // Per parte della partita il freno era spento: non e una partita "con il PC preparato".
        public bool Mixed { get { return trial != null && trial.Turns > 0; } }
        public string Told { get { return told; } }
        // Per la pagina, quando nessun programma e frenato per colpa della prova.
        public string Free { get { if (!Mixed) return ""; var d = trial.Result; return d == null ? "Sto provando se frenare gli altri programmi aiuta: in questo momento sono liberi." : d.State == "peggio" ? "Ho provato: in questa partita gli altri programmi restano liberi." : ""; } }

        void Save()
        {
            var t = trial; if (t == null || t.Result == null || saved) return;
            try
            {
                var d = t.Result; string day = Day(Clock()), now = d.State; bool cap = (now == "uguale" || now == "incerto") && limited != null && limited(); if (cap) now = "limite"; if (now == "peggio" && was != "forse-peggio") now = "forse-peggio";
                if (now == "pochi") { if (t.Logs.Count > t.Old) Store.SetPref("coppie-silenzio|" + id, t.Pack(Clock(), Pc())); if (t.GaveUp) Store.SetPref("prova-silenzio|" + id, was == "forse-peggio" ? null : "niente|" + day); }
                else { Store.SetPref("prova-silenzio|" + id, now + "|" + day + "|" + (now == "incerto" ? d.AtMost : now == "meglio" ? d.AtLeast : 0).ToString(CultureInfo.InvariantCulture)); Store.SetPref("coppie-silenzio|" + id, null); }
                saved = true; told = Say(now, d); if (t.Turns > 0) Store.Log("Prova da sola in " + title + ", frenare gli altri programmi: " + now + ", " + d.Numbers);
            }
            catch (Exception e) { Store.Log("Prova da sola non salvata: " + e.Message); } // si riprova a fine partita
        }
        // Quanto aiuta. Si ferma appena ne e sicuro, quindi la media che vede in quel momento e quasi sempre gonfiata: con gli FPS che saltano un +8% vero sembra un +24%. Si dice solo il minimo.
        static string Helps(int n) { return n > 0 ? "qui aiuta, almeno +" + n + "% di FPS." : "qui aiuta, ma non so dire di quanto."; }
        // L'ultima prova finita, per la pagina del gioco. null = mai finita, o appunti che non si capiscono.
        public static string Last(string id, Func<DateTime, string> when)
        {
            var p = Said(id).Split('|'); DateTime d; int n; if (p.Length != 3 || !DateTime.TryParseExact(p[1], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) || !int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out n)) return null; string a = "Ho provato con e senza freno agli altri programmi (" + when(d) + "): ";
            return p[0] == "meglio" ? a + Helps(n) : p[0] == "peggio" ? a + "qui peggiora, quindi per un mese non lo faccio." : p[0] == "forse-peggio" ? a + "sembra che qui peggiori. Alla prossima partita riprovo, per esserne sicuro." : p[0] == "uguale" ? a + "qui non cambia niente che si senta." : p[0] == "incerto" ? a + "se una differenza c'è, è più piccola del " + n + "%." : p[0] == "limite" ? a + "c'era un limite di FPS acceso, quindi la differenza non si può vedere." : null;
        }
        // Com'e andata, in una frase. Se non e finita non si dice niente.
        internal static string Say(string now, Duel d)
        {
            const string a = " Ho provato con e senza freno agli altri programmi: ";
            switch (now)
            {
                case "meglio": return a + Helps(d.AtLeast);
                case "forse-peggio": return a + "sembra che qui peggiori. La prossima volta riprovo, per esserne sicuro.";
                case "peggio": return a + "peggiora anche questa volta, quindi in questo gioco per un mese non lo faccio.";
                case "uguale": return a + "qui non cambia niente che si senta.";
                case "incerto": return a + "se una differenza c'è, è più piccola del " + d.AtMost + "%.";
                case "limite": return a + "c'è un limite di FPS acceso, quindi la differenza non si può vedere.";
            }
            return "";
        }
    }
}
