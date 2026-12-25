using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OkCapoApp
{
    // Il giudice della prova prima/dopo. In partita gli FPS cambiano da soli: un numero solo prima e uno solo dopo non dicono niente.
    // Si va a coppie: due pezzi vicini, uno senza e uno con la modifica, in ordine tirato a sorte. Conta solo la differenza dentro la coppia, cosi la scena che cambia pesa poco.
    public class Duel
    {
        public static readonly int[] Looks = { 8, 12, 16, 24 };        // si giudica solo a questi punti: guardare di continuo farebbe sbagliare di piu
        public const double Chance = 0.012, Small = 0.02, Odd = 0.4, Wild = 1.6; // 4 sguardi all'1,2% = meno di 5 sbagli su 100 in tutto; sotto il 2% non si sente; Odd: oltre il 40% di solito e un menu o un caricamento; Wild: oltre 5 volte lo e di sicuro
        public static int Full { get { return Looks[Looks.Length - 1]; } }

        public string State = "pochi"; // meglio, peggio, uguale, incerto, pochi
        public double Gain, Least, Most; public int Pairs; public bool Drops; // Least e Most = tra quanto e quanto sta la differenza vera; Drops = scatti peggiorati di sicuro

        // logs = per ogni coppia, logaritmo di FPS con / FPS senza. lows = lo stesso sui momenti peggiori: fa solo da freno.
        public static Duel Judge(IList<double> logs, IList<double> lows)
        {
            var r = new Duel(); var d = Clean(logs); int n = r.Pairs = d.Length; if (n < 6) return r;
            double m = d.Average(), half = 2.6 * Math.Sqrt(d.Sum(x => (x - m) * (x - m)) / (n - 1) / n); r.Gain = Math.Exp(m) - 1; r.Least = Math.Exp(m - half) - 1; r.Most = Math.Exp(m + half) - 1;
            var w = (lows ?? new double[0]).Where(x => !double.IsNaN(x) && !double.IsInfinity(x)).ToArray(); r.Drops = w.Length >= 6 && Math.Exp(w.Average()) - 1 <= -0.05 && Luck(w) <= Chance;
            bool sure = Luck(d) <= Chance && Math.Abs(r.Gain) >= Small; r.State = sure ? (m > 0 ? "meglio" : "peggio") : r.Least > -0.03 && r.Most < 0.03 ? "uguale" : "incerto";
            // La media sale ma gli scatti aumentano: non e un miglioramento. Per dirlo servono tutte le coppie, prima si continua a provare.
            if (r.Drops && r.State != "peggio") r.State = logs.Count >= Full ? "peggio" : "incerto"; return r;
        }
        // Via le coppie strane. Dove gli FPS saltano molto di natura il limite si allarga: buttare le coppie normali farebbe sembrare la differenza piu piccola di com'e.
        static double[] Clean(IEnumerable<double> l)
        {
            var d = (l ?? new double[0]).Where(x => !double.IsNaN(x) && Math.Abs(x) <= Wild).ToArray(); if (d.Length == 0) return d; var s = d.Select(x => Math.Abs(x)).OrderBy(x => x).ToArray(); double limit = Math.Max(Odd, 4.5 * s[s.Length / 2]); return d.Where(x => Math.Abs(x) <= limit).ToArray();
        }
        // Se la modifica non facesse niente, il segno di ogni coppia sarebbe solo il sorteggio: si rifa il sorteggio e si conta quante volte esce cosi netta.
        static double Luck(double[] d)
        {
            int n = d.Length, hit = 0; double real = Math.Abs(d.Sum()) - 1e-12;
            if (n <= 14) { for (int m = 0; m < 1 << n; m++) { double s = 0; for (int i = 0; i < n; i++) s += (m >> i & 1) == 1 ? d[i] : -d[i]; if (Math.Abs(s) >= real) hit++; } return hit / (double)(1 << n); }
            var r = new Random(12345); hit = 1; for (int k = 1; k < 10000; k++) { double s = 0; for (int i = 0; i < n; i++) s += r.Next(2) == 1 ? d[i] : -d[i]; if (Math.Abs(s) >= real) hit++; } return hit / 10000.0;
        }
        static string Pct(double g) { return (g >= 0 ? "+" : "-") + Math.Abs(g * 100).ToString("0.#", CultureInfo.GetCultureInfo("it-IT")) + "%"; }
        // Il margine, per il diario e per la persona: quanto puo essere al massimo la differenza che non si e vista.
        public int AtMost { get { return (int)Math.Ceiling(Math.Max(Math.Abs(Least), Math.Abs(Most)) * 100); } }
        public int AtLeast { get { return (int)Math.Floor(Math.Max(0, Least) * 100); } } // quanto guadagna di sicuro, quando aiuta
        public string Numbers { get { return State == "pochi" ? Pairs + " coppie" : Pct(Gain) + " (tra " + Pct(Least) + " e " + Pct(Most) + ", " + Pairs + " coppie" + (Drops ? ", scatti peggiorati" : "") + ")"; } }
    }
}
