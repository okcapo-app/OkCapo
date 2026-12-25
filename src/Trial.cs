using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OkCapoApp
{
    // Prova una modifica mentre si gioca, da sola: la accende e la spegne a pezzi, misura, e alla fine decide il giudice.
    // Va bene solo per cose che si accendono e spengono in un istante e che non toccano il gioco. Non va bene per calore, ventole e corrente: li l'effetto arriva piano.
    public class Trial
    {
        public const int Again = 10, Piece = 10, Settle = 10, Longest = 2700, Bad = 6; // Settle: secondi buttati dopo ogni cambio; Longest: secondi in tutto con il gioco davanti; Bad: pezzi rovinati, senza una coppia buona in mezzo, prima di smettere
        readonly Action<bool> set; readonly bool usual; readonly Func<long> mark; readonly Func<long, long, FpsResult> slice; readonly Random coin; readonly int warm;
        public readonly List<double> Logs = new List<double>(), Lows = new List<double>(); public int Turns { get; private set; } // Turns = quante volte ha cambiato: se e zero la partita e una partita normale
        FpsResult half; bool on, waiting = true, fresh, settling, first = true; int ruined; long from; double played; DateTime since = DateTime.MinValue, began, last = DateTime.MinValue, seen = DateTime.MinValue;
        public int Old { get; private set; } // coppie arrivate dalla partita di prima
        public Duel Result { get; private set; } public bool Over { get; private set; } public bool GaveUp { get; private set; } // GaveUp = qui non si riesce a misurare
        // usual = com'e di solito, e come si lascia se la prova non finisce. warm = secondi di gioco prima di cominciare.
        public Trial(Action<bool> set, bool usual, Func<long> mark, Func<long, long, FpsResult> slice, int warm, int seed) { this.set = set; this.usual = usual; this.mark = mark; this.slice = slice; this.warm = warm; coin = new Random(seed); }
        // Si chiama ogni secondo. front = il gioco e davanti adesso.
        public void Tick(DateTime now, bool front)
        {
            // Il tempo passa solo con il gioco davanti: il PC pronto prima di aprire il gioco, o addormentato, non vuol dire che qui non si misura.
            if (Over) return; if (front && now > last) played += Math.Min(5, (now - last).TotalSeconds); last = now; if (played > Longest) { GaveUp = true; Finish(); return; }
            if (!front) { since = DateTime.MinValue; half = null; if (!waiting) { waiting = true; set(usual); } return; } // la coppia a meta si butta: i due pezzi devono essere vicini
            if (since == DateTime.MinValue || now < since) since = now; if (seen == DateTime.MinValue || now < seen) seen = now;
            // La prima attesa conta da quando il gioco e comparso: il caricamento va avanti anche se intanto si guarda un'altra finestra.
            if (waiting) { if ((now - since).TotalSeconds < Again || first && (now - seen).TotalSeconds < warm) return; waiting = first = false; Turn(); return; }
            if (fresh) { fresh = false; settling = true; began = now; return; } // il tempo parte quando il cambio e finito davvero
            double gone = (now - began).TotalSeconds; if (gone < 0 || gone > 60) { Spoiled(); return; } // orologio saltato, o PC addormentato
            if (settling) { if (gone >= Settle) { settling = false; began = now; from = mark(); } return; }
            if (gone < Piece) return;
            var r = slice(from, mark()); if (r == null || r.Seconds < gone * 0.7 || r.Steady <= 0 || r.Low <= 0) { Spoiled(); return; }
            if (half == null) { half = r; on = !on; Go(); return; }
            var with = on ? r : half; var without = on ? half : r; half = null; double g = Math.Log(with.Steady / without.Steady); if (Math.Abs(g) <= Duel.Wild) { ruined = 0; Logs.Add(g); Lows.Add(Math.Log(with.Low / without.Low)); }
            else if (++ruined >= Bad) { GaveUp = true; Finish(); return; }
            if (Duel.Looks.Contains(Logs.Count)) { var d = Duel.Judge(Logs, Lows); if (d.State == "meglio" || d.State == "peggio" || Logs.Count >= Duel.Full) { Finish(); return; } } else if (Logs.Count > Duel.Full) { Finish(); return; }
            Turn();
        }
        // Un pezzo rovinato rovina la coppia: si rifa. Troppi di fila vuol dire che qui non si riesce a misurare.
        void Spoiled() { half = null; if (++ruined >= Bad) { GaveUp = true; Finish(); } else Turn(); }
        void Turn() { on = coin.Next(2) == 1; Go(); }
        void Go() { fresh = true; Turns++; set(on); }
        void Finish() { Over = true; var d = Duel.Judge(Logs, Lows); if (Logs.Count < Duel.Full && d.State != "meglio" && d.State != "peggio" || Logs.Count < Duel.Full && !Duel.Looks.Contains(Logs.Count)) d = new Duel { Pairs = Logs.Count }; Result = d; set(d.State != "peggio" && (d.State == "meglio" || usual)); }
        // La partita e finita prima della prova: si rimette tutto com'era. Le coppie gia fatte restano buone per la prossima volta.
        public void Stop() { if (Over) return; Over = true; Result = new Duel { Pairs = Logs.Count }; set(usual); }

        // Le coppie di una prova interrotta. Ogni coppia confronta solo se stessa, quindi si possono sommare partite diverse.
        public string Pack(DateTime day, string pc) { return "1|" + day.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "|" + Uri.EscapeDataString(pc ?? "") + "|" + Row(Logs) + "|" + Row(Lows); }
        static string Row(List<double> l) { return string.Join(";", l.Select(x => x.ToString("0.#####", CultureInfo.InvariantCulture)).ToArray()); }
        // Appunti rovinati, vecchi di un mese o di un altro PC: si ricomincia da capo.
        public bool Unpack(string s, DateTime now, string pc)
        {
            var p = (s ?? "").Split('|'); DateTime d; if (p.Length != 5 || p[0] != "1" || p[2] != Uri.EscapeDataString(pc ?? "") || !DateTime.TryParseExact(p[1], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) || d > now.AddDays(1) || (now - d).TotalDays >= 30) return false;
            var a = Read(p[3]); var b = Read(p[4]); if (a == null || b == null || a.Count != b.Count || a.Count == 0 || a.Count >= Duel.Full || a.Any(x => Math.Abs(x) > Duel.Wild)) return false; Logs.Clear(); Lows.Clear(); Logs.AddRange(a); Lows.AddRange(b); Old = a.Count; return true;
        }
        static List<double> Read(string s) { var l = new List<double>(); foreach (var x in s.Split(';')) { double v; if (!double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || double.IsNaN(v) || double.IsInfinity(v)) return null; l.Add(v); } return l; }
    }
}
