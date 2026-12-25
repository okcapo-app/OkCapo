using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace OkCapoApp
{
    // Il giudice messo alla prova con centinaia di partite finte, dove si sa gia la risposta giusta. Gli FPS cambiano come nelle partite vere: scene che durano, non solo caso.
    static class ProvaDuello
    {
        static double Bell(Random r) { return Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()); }
        public class World { public double Gain, LowGain, Scene = 0.10, SceneLong = 45, Slide, Wave, WaveLong = 78, Menu, Lag, Cap, Jump, JumpLong = 4, Catch; public int Length = 2700, Loading, CatchLong; public Func<int, bool> Front = s => true; public bool Usual = true; }
        public class End { public string State; public bool On; public int Seconds, Turns; public Duel Duel; public Trial Trial; }
        // Una partita finta un secondo alla volta. Scene = quanto cambiano le scene; Slide = quanto si appesantisce in tutto; Wave = scena che si ripete; Lag = secondi di fatica dopo ogni cambio.
        static End Play(int seed, World w, string pack)
        {
            var r = new Random(seed); bool on = w.Usual; var fps = new List<double>(); double scene = 0, jump = 0; int next = 0, since = 0; bool menu = false;
            Func<long, long, FpsResult> slice = (a, b) => { var l = fps.Skip((int)a - 1).Take((int)(b - a)).Where(x => x > 0).ToList(); if (l.Sum() < 200) return null; l.Sort(); return new FpsResult { Steady = l[l.Count / 2], Average = l.Average(), Low = l.Average() * 0.6 * (on ? 1 + w.LowGain : 1) * Math.Exp(0.15 * Bell(r)), Seconds = l.Count, Frames = (int)l.Sum() }; };
            var t0 = new DateTime(2026, 12, 25, 6, 0, 0); var tr = new Trial(x => { if (x != on) since = 0; on = x; }, w.Usual, () => fps.Count + 1, slice, 90, seed * 7 + 1); if (pack != null) tr.Unpack(pack, t0, "pc"); int s = 0;
            for (; s < w.Length && !tr.Over; s++, since++)
            {
                if (s >= next) { scene = w.Scene * Bell(r); next = s + Math.Max(5, (int)(-w.SceneLong * Math.Log(1 - r.NextDouble()))); menu = r.NextDouble() < w.Menu; }
                if (w.Jump > 0) { double k = Math.Exp(-1 / w.JumpLong); jump = jump * k + w.Jump * Math.Sqrt(1 - k * k) * Bell(r); }
                double f = 140 * Math.Exp(scene + jump + 0.02 * Bell(r) + w.Wave * Math.Sin(2 * Math.PI * s / w.WaveLong)) * (1 - w.Slide * s / 1800.0) * (on ? 1 + w.Gain : 1) * (since < 5 ? 1 - w.Lag : 1) * (!on && since < w.CatchLong ? 1 - w.Catch : 1); if (menu) f *= 2.2; if (s < w.Loading) f *= 0.5 + 0.5 * r.NextDouble(); if (w.Cap > 0) f = Math.Min(w.Cap, f); bool front = w.Front(s); fps.Add(front ? f : 0); tr.Tick(t0.AddSeconds(s), front);
            }
            tr.Stop(); return new End { State = tr.Result.State, On = on, Seconds = s, Turns = tr.Turns, Duel = tr.Result, Trial = tr };
        }
        static double Share(int n, string state, World w) { return Enumerable.Range(0, n).AsParallel().Count(i => Play(1000 + i, w, null).State == state) / (double)n; }
        static string P(double x) { return Math.Round(x * 100) + "%"; }

        public static void Run(Action<string, bool> check)
        {
            var w = Stopwatch.StartNew(); const int N = 300;
            // ---- modifica finta: quante volte ci casca
            foreach (var x in new[] { new { Say = "partita normale", W = new World() }, new { Say = "partita che si appesantisce del 25%", W = new World { Slide = 0.25 } }, new { Say = "scena che si ripete ogni 78 secondi", W = new World { Wave = 0.12 } }, new { Say = "menu ogni tanto", W = new World { Menu = 0.15 } }, new { Say = "FPS che saltano ogni secondo come su FiveM", W = new World { Jump = 0.3 } }, new { Say = "gli altri programmi recuperano per 10 secondi", W = new World { Catch = 0.10, CatchLong = 10 } } })
            { var all = Enumerable.Range(0, N).AsParallel().Select(i => Play(1000 + i, x.W, null).State).ToList(); double up = all.Count(s => s == "meglio") / (double)N, down = all.Count(s => s == "peggio") / (double)N; check("giudice, modifica finta, " + x.Say + ": sbaglia " + P(up) + " su, " + P(down) + " giu", up <= 0.06 && down <= 0.06); }
            // ---- modifica vera: quante volte la vede. Prima della correzione qui ne vedeva una su quattro.
            double g1 = Share(N, "meglio", new World { Gain = 0.08, LowGain = 0.08 }), g2 = Share(N, "meglio", new World { Gain = 0.08, Slide = 0.25 }), g3 = Share(N, "peggio", new World { Gain = -0.08 });
            check("giudice, +8% vero in una partita normale: lo vede " + P(g1), g1 > 0.75); check("giudice, +8% vero mentre la partita si appesantisce: lo vede " + P(g2), g2 > 0.75); check("giudice, -8% vero: lo vede " + P(g3), g3 > 0.75);
            // Con gli FPS che saltano come su FiveM vero, un +8% si vede poco e un +20% di piu: per questo si dice il margine invece di "non cambia niente".
            var rough = Enumerable.Range(0, N).AsParallel().Select(i => Play(1000 + i, new World { Gain = 0.08, Jump = 0.3 }, null)).ToList(); double r8 = rough.Count(x => x.State == "meglio") / (double)N, r20 = Share(N, "meglio", new World { Gain = 0.20, Jump = 0.3 }), flat = rough.Count(x => x.State == "uguale" || x.State == "peggio") / (double)N, inside = rough.Count(x => x.State != "incerto" || x.Duel.Most >= 0.08) / (double)N;
            check("giudice, FPS che saltano: +8% visto " + P(r8) + ", +20% visto " + P(r20) + ", negato " + P(flat) + ", margine giusto " + P(inside), flat < 0.03 && r20 > r8 && inside > 0.95);
            // Fermandosi appena e sicura, la prova vede quasi sempre piu del vero: alla persona si dice il minimo.
            var won = rough.Where(x => x.State == "meglio").ToList(); double loud = won.Select(x => x.Duel.Gain).OrderBy(x => x).ElementAt(won.Count / 2), honest = won.Count(x => x.Duel.AtLeast <= 8) / (double)won.Count; check("giudice, FPS che saltano: un +8% vero quando si vede sembra +" + P(loud) + ", ma quello che si dice non lo gonfia " + P(honest), honest > 0.6);
            double calm = Share(60, "meglio", new World { Gain = 0.08, Scene = 0, Slide = 0.12 }); check("giudice, +8% vero, nessun rumore e calo del 12%: lo vede " + P(calm), calm > 0.98);
            double small = Share(N, "meglio", new World { Gain = 0.005, Scene = 0.01 }); check("giudice, +0,5% non si sente e non lo vende " + P(small), small < 0.02);
            double cap = Share(100, "meglio", new World { Gain = 0.08, Cap = 100 }); check("giudice, con un limite di FPS non inventa " + P(cap), cap < 0.06);

            // ---- il giudice da solo
            var up8 = Enumerable.Repeat(0.077, 24).ToList(); var worse = Enumerable.Range(0, 24).Select(i => -0.2 + i % 3 * 0.01).ToList();
            check("giudice: media su ma scatti peggiori, alla fine dice no", Duel.Judge(up8, worse).State == "peggio" && Duel.Judge(up8.Take(8).ToList(), worse.Take(8).ToList()).State == "incerto" && Duel.Judge(up8, null).State == "meglio");
            check("giudice: niente dati o dati impossibili, nessun errore", Duel.Judge(null, null).State == "pochi" && Duel.Judge(new[] { double.NaN, 9, -9, double.PositiveInfinity }, new double[0]).State == "pochi" && Duel.Judge(new double[24], new double[24]).State == "uguale");

            // ---- la partita: cosa resta acceso
            var m1 = Play(1, new World { Gain = 0.15, Scene = 0.02 }, null); check("partita: modifica buona, finisce presto e resta accesa (" + m1.State + ", " + m1.Seconds + " s)", m1.State == "meglio" && m1.On && m1.Seconds < 560);
            var m2 = Play(2, new World { Gain = -0.15, Scene = 0.02 }, null); check("partita: modifica cattiva, resta spenta anche se di solito e accesa (" + m2.State + ")", m2.State == "peggio" && !m2.On);
            var m3 = Play(3, new World { Scene = 0.02 }, null); check("partita: modifica inutile, si chiude a 24 coppie e resta com'era (" + m3.State + ", " + m3.Duel.Pairs + " coppie, " + m3.Seconds + " s)", (m3.State == "uguale" || m3.State == "incerto") && m3.On && m3.Duel.Pairs == 24 && m3.Seconds < 1300);
            var m4 = Play(4, new World { Gain = 0.15, Length = 300 }, null); check("partita: chiudo il gioco a meta, torna com'era e le coppie restano (" + m4.Duel.Pairs + ")", m4.State == "pochi" && m4.On && m4.Duel.Pairs >= 3);
            var m5 = Play(5, new World { Gain = 0.15, Scene = 0.02, Front = s => s % 100 < 85 }, null); check("partita: esco ed entro spesso, finisce lo stesso (" + m5.State + ", " + m5.Seconds + " s)", m5.State == "meglio");
            { var r5 = new Trial(b => { }, true, () => 1, (a, b) => null, 240, 1); var t = new DateTime(2026, 12, 25); int s = 0; for (; s < 900 && r5.Turns == 0; s++) r5.Tick(t.AddSeconds(s), s > 30 && s % 60 < 45); check("partita: carico e intanto guardo altro, la prova parte lo stesso e non prima (" + s + " s)", s >= 270 && s < 330); }
            var m6 = Play(6, new World { Front = s => s < 90 }, null); check("partita: esco e non torno, resta com'era", m6.State == "pochi" && m6.On);
            var m7 = Play(7, new World { Length = 80 }, null); check("partita: troppo corta, non cambia mai niente", m7.State == "pochi" && m7.Turns == 0 && m7.On);
            { int sets = 0; bool on = true; var tr = new Trial(x => { on = x; sets++; }, true, () => 1, (a, b) => null, 90, 3); var t = new DateTime(2026, 12, 25); int s = 0; for (; s < 2700 && !tr.Over; s++) tr.Tick(t.AddSeconds(s), true); check("partita: misura ferma o meno di 20 FPS, dopo 6 pezzi smette (" + sets + " cambi, " + s + " s)", tr.Over && tr.GaveUp && on && sets <= 8 && s < 300); }

            // Il tempo massimo conta solo con il gioco davanti: PC pronto da un'ora ma gioco non ancora aperto, o PC addormentato, non vogliono dire che qui non si misura.
            { var good = new FpsResult { Steady = 100, Low = 50, Seconds = 11, Frames = 900 }; var tr = new Trial(x => { }, true, () => 1, (a, b) => good, 90, 1); var t = new DateTime(2026, 12, 25); int s = 0; for (; s < 9000 && !tr.Over; s++) tr.Tick(t.AddSeconds(s < 4400 ? s : s + 7200), s > 4000); check("partita: gioco aperto dopo un'ora e PC che dorme in mezzo, la prova si fa lo stesso (" + tr.Result.State + ", " + tr.Logs.Count + " coppie)", !tr.GaveUp && tr.Logs.Count == Duel.Full); }
            // Con e senza sono lontani piu di 5 volte: non e il freno, e una misura che non va. Prima andava avanti 45 minuti ad accendere e spegnere.
            { bool on = true; var tr = new Trial(x => on = x, true, () => 1, (a, b) => new FpsResult { Steady = on ? 1000 : 100, Low = 50, Seconds = 11, Frames = 900 }, 90, 1); var t = new DateTime(2026, 12, 25); int s = 0; for (; s < 2700 && !tr.Over; s++) tr.Tick(t.AddSeconds(s), true); check("partita: coppie tutte impossibili, smette presto (" + s + " s)", tr.GaveUp && s < 500 && on); }

            // ---- riprendere da dove si era
            var day = new DateTime(2026, 12, 25, 6, 0, 0); string pack = m4.Trial.Pack(day, "pc"); var again = new Trial(x => { }, true, () => 0, (a, b) => null, 90, 1);
            check("coppie salvate e rilette", again.Unpack(pack, day.AddDays(3), "pc") && again.Logs.Count == m4.Duel.Pairs && again.Logs.Zip(m4.Trial.Logs, (a, b) => Math.Abs(a - b)).Max() < 1e-4);
            check("coppie vecchie, di un altro PC, dal futuro o rovinate: si ricomincia", new[] { new { S = pack, D = day.AddDays(31), P = "pc" }, new { S = pack, D = day, P = "altro" }, new { S = pack, D = day.AddDays(-9), P = "pc" }, new { S = "", D = day, P = "pc" }, new { S = "1|20261225|pc|0.1;x|0.1;0.2", D = day, P = "pc" }, new { S = "1|20261225|pc|0.1;0.2|0.1", D = day, P = "pc" }, new { S = "1|20261225|pc|9|9", D = day, P = "pc" }, new { S = "a|b", D = day, P = "pc" } }.All(x => !new Trial(y => { }, true, () => 0, (a, b) => null, 90, 1).Unpack(x.S, x.D, x.P)) && !again.Unpack(null, day, "pc"));
            var more = Play(8, new World { Gain = 0.15, Scene = 0.02 }, pack); check("riprendo: bastano meno coppie nuove (" + more.Seconds + " s contro " + m1.Seconds + ")", more.State == "meglio" && more.Seconds < m1.Seconds);
            Sessions(check, day); Meter(check); check("giudice: tutto in " + w.ElapsedMilliseconds + " ms", w.ElapsedMilliseconds < 30000);
        }
        // La prova da sola dall'inizio alla fine, con appunti veri in una cartella di prova.
        static void Sessions(Action<string, bool> check, DateTime day)
        {
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic; const string id = "prova-finta"; string key = "prova-silenzio|" + id, pairs = "coppie-silenzio|" + id; var pc = Proof.Pc; Proof.Pc = () => "pc";
            Func<DateTime, double, int, bool, int, object[]> match = (when, gain, length, limit, fail) =>
            {
                bool on = true; int sets = 0; var r = new Random(4); var fps = new List<double>(); int s = 0;
                var p = new Proof(id, "Prova finta", () => true, x => { sets++; if (sets == fail) throw new InvalidOperationException("finto"); on = x; }, () => fps.Count + 1, (a, b) => { var l = fps.Skip((int)a - 1).Take((int)(b - a)).OrderBy(x => x).ToList(); return new FpsResult { Steady = l[l.Count / 2], Low = 80, Seconds = l.Count, Frames = 2000 }; }, () => true, () => limit, 90) { Clock = () => when.AddSeconds(s) };
                for (; s < length; s++) { fps.Add(140 * (on ? 1 + gain : 1) * (1 + 0.01 * Bell(r))); if (!p.Step()) break; } bool after = on; p.Leave(); return new object[] { Store.Pref(key, "").Split('|')[0], after, p.Told, p.Mixed, Store.Pref(pairs, "").Length > 0, sets };
            };
            try
            {
                Store.SetPref(key, null); Store.SetPref(pairs, null);
                var a1 = match(day, -0.12, 2000, false, 0); check("da sola: il primo 'peggiora' non basta, lo dice e riprova", (string)a1[0] == "forse-peggio" && !(bool)a1[1] && ((string)a1[2]).Contains("riprovo") && Proof.Due(id, day.AddDays(1)) && !Proof.Hurts(id) && (bool)a1[3]);
                var a2 = match(DateTime.Now, -0.12, 2000, false, 0); check("da sola: confermato, per un mese non si fa", (string)a2[0] == "peggio" && ((string)a2[2]).Contains("per un mese") && Proof.Hurts(id) && !Proof.Due(id, DateTime.Now.AddDays(29)) && Proof.Due(id, DateTime.Now.AddDays(31)) && Proof.Last(id, d => "oggi").Contains("(oggi): qui peggiora, quindi"));
                check("da sola: la riga nella pagina regge appunti rovinati", new[] { null, "meglio", "meglio|20261225", "meglio|20261225|x", "boh|20261225|3", "meglio|2026|3|4", "meglio|20261225|-3" }.All(x => { Store.SetPref(key, x); return Proof.Last(id, d => "") == null; }) && new[] { "meglio", "peggio", "forse-peggio", "uguale", "incerto", "limite" }.All(x => { Store.SetPref(key, x + "|20261225|4"); return Proof.Last(id, d => "oggi") != null; }));
                Store.SetPref(key, "forse-peggio|20261224"); var a3 = match(day, 0, 2000, false, 0); check("da sola: non si conferma, il sospetto sparisce (" + a3[0] + ")", (string)a3[0] == "uguale" || (string)a3[0] == "incerto");
                Store.SetPref(key, null); var a4 = match(day, 0.12, 330, false, 0); check("da sola: partita corta, si tengono le coppie e non si dice niente", (string)a4[0] == "" && (bool)a4[4] && (string)a4[2] == ""); var a5 = match(day.AddDays(1), 0.12, 2000, false, 0); check("da sola: la partita dopo riprende, finisce e pulisce", (string)a5[0] == "meglio" && !(bool)a5[4] && (bool)a5[1]);
                Store.SetPref(key, null); var a6 = match(day, 0, 2000, true, 0); check("da sola: limite di FPS acceso, lo dice e riprova dopo una settimana", (string)a6[0] == "limite" && !Proof.Due(id, day.AddDays(5)) && Proof.Due(id, day.AddDays(8)));
                Store.SetPref(key, null); var a7 = match(day, 0.12, 2000, false, 3); check("da sola: errore a meta, il freno torna acceso e non si scrive niente", (string)a7[0] == "" && (bool)a7[1] && !(bool)a7[4] && (string)a7[2] == "");
                bool bad = new[] { "rovinato", "meglio|xx", "peggio|20991231", "" }.All(x => { Store.SetPref(key, x.Length == 0 ? null : x); return Proof.Due(id, day); }); check("da sola: appunti rovinati o dal futuro, si riprova", bad);
                { bool on = false; int sets = 0; var p = new Proof(id, "x", () => true, x => { on = x; sets++; }, () => 1, (a, b) => null, () => true, null, 0) { Clock = () => day }; Store.SetPref(key, null); p.Step(); p.Step(); p.Leave(); int n = sets; bool last = on; p.Leave(); check("da sola: a partita finita il freno non si riaccende piu", !last && sets == n || last && n == sets && !p.Step()); }
                { bool on = true, still = true; int s = 0; var p = new Proof(id, "x", () => true, x => on = x, () => 1, (a, b) => new FpsResult { Steady = 100, Low = 50, Seconds = 11, Frames = 900 }, () => true, null, 0) { Clock = () => day.AddSeconds(s), Still = () => still }; Store.SetPref(key, null); for (; s < 400 && on; s++) p.Step(); still = false; bool more = p.Step(); p.Leave(); check("da sola: interruttore spento a meta partita, non riaccende niente e non giudica", !on && !more && Store.Pref(key, "") == "" && p.Told == ""); }
                // ---- quello che va storto alla fine o nel mezzo
                Func<Func<bool, double>, Func<bool, double>, DateTime, Proof> whole = (fps, low, when) => { bool on = true; int s = 0; var p = new Proof(id, "x", () => true, x => on = x, () => 1, (a, b) => new FpsResult { Steady = fps(on) + s % 3, Low = low(on) + s % 2, Seconds = 11, Frames = 900 }, () => true, null, 0) { Clock = () => when.AddSeconds(s) }; for (; s < 2700; s++) if (!p.Step()) break; return p; };
                Store.SetPref(key, null); Store.SetPref(pairs, null); whole(on => on ? 106 : 100, on => on ? 40 : 60, day).Leave(); string one = Store.Pref(key, "").Split('|')[0]; whole(on => on ? 106 : 100, on => on ? 40 : 60, day).Leave(); string worse = Proof.Last(id, d => "oggi");
                check("da sola: media su e scatti peggiori, non dice che gli FPS calano (" + worse + ")", one == "forse-peggio" && worse.Contains("qui peggiora") && !worse.Contains("%"));
                { Store.SetPref(key, null); var p = whole(on => on ? 80 : 100, on => 50, day); check("da sola: dopo un 'peggiora' la pagina dice che restano liberi, dopo un 'aiuta' no", p.Free.StartsWith("Ho provato") && whole(on => on ? 120 : 100, on => 50, day.AddDays(40)).Free == ""); Store.SetPref(key, "forse-peggio|20261225|0"); typeof(Proof).GetField("saved", hidden).SetValue(p, false); p.Leave(); check("da sola: se la prima volta non riesce a scrivere tutto, riscrivere non vale come seconda prova", Store.Pref(key, "").StartsWith("forse-peggio|")); }
                { Store.SetPref(key, null); bool on = true; int s = 0; var p = new Proof(id, "x", () => true, x => on = x, () => 1, (a, b) => new FpsResult { Steady = 100, Low = 50, Seconds = 11, Frames = 900 }, () => true, null, 0) { Clock = () => day.AddSeconds(s) }; string before = p.Free; for (; s < 400 && (on || s < 60); s++) p.Step(); check("da sola: mentre prova la pagina dice perche gli altri programmi sono liberi", before == "" && p.Free.StartsWith("Sto provando")); bool fine = true; using (new System.IO.FileStream(System.IO.Path.Combine(Store.Dir, "preferenze.txt"), System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None)) try { p.Leave(); } catch (Exception) { fine = false; } check("da sola: appunti bloccati a fine partita, nessun errore ferma la chiusura (se no il freno resterebbe acceso)", fine); }
                { Store.SetPref(key, null); Store.SetPref(pairs, null); int s = 0; var p = new Proof(id, "x", () => true, x => { }, () => 1, (a, b) => new FpsResult { Steady = 100, Low = 50, Seconds = 11, Frames = 900 }, () => true, null, 0) { Clock = () => day.AddSeconds(s), Still = () => { if (s == 200) throw new System.IO.IOException("finto"); return true; } }; for (; s < 2700; s++) if (!p.Step()) break; p.Leave(); check("da sola: un appunto che per un secondo non si legge non ferma la prova", Store.Pref(key, "").StartsWith("uguale|")); }
                {   // la partita finisce mentre l'ultimo cambio e ancora a meta: quando Leave torna, il cambio deve essere finito, se no si riaccende dopo che il PC e tornato normale
                    Store.SetPref(key, null); int s = 0; bool on = true, done = false; Proof p = null; var inside = new System.Threading.ManualResetEvent(false); var f = typeof(Proof).GetField("trial", hidden);
                    p = new Proof(id, "x", () => true, x => { if (((Trial)f.GetValue(p)).Over) { inside.Set(); System.Threading.Thread.Sleep(300); done = true; } on = x; }, () => 1, (a, b) => new FpsResult { Steady = on ? 120 : 100, Low = 50, Seconds = 11, Frames = 900 }, () => true, null, 0) { Clock = () => day.AddSeconds(s) };
                    var t = new System.Threading.Thread(() => { for (; s < 2700; s++) if (!p.Step()) break; }) { IsBackground = true }; t.Start(); bool reached = inside.WaitOne(8000); p.Leave(); bool closed = done; t.Join(5000); check("da sola: a fine partita aspetta l'ultimo cambio, cosi il freno non si riaccende dopo", reached && closed);
                }
                { string pack = "1|20261225|pc|0.1;0.12;0.09|0.1;0.1;0.1"; Store.SetPref(key, null); Store.SetPref(pairs, pack); match(day.AddDays(5), 0.12, 60, false, 0); bool same = Store.Pref(pairs, "") == pack; match(day.AddDays(5), 0.12, 200, false, 0); check("da sola: le coppie ringiovaniscono solo se se ne aggiungono", same && Store.Pref(pairs, "").StartsWith("1|20261230|")); Store.SetPref(pairs, null); }
                { string y = DateTime.Now.AddDays(-1).ToString("yyyyMMdd"); Store.SetPref(key, "peggio|" + y); bool old = !Proof.Hurts(id) && Proof.Due(id, DateTime.Now); Store.SetPref(key, "niente|" + y); check("da sola: il 'peggio' del giudice di prima, dato con una prova sola, si riprova", old && !Proof.Due(id, DateTime.Now)); }
                { string odd = @"prova-silenzio|mio:c:\giochi\a=b %3d\gioco è.exe"; Store.SetPref(odd, "meglio|20261225|4"); Store.SetPref(key, null); string back = Store.Pref(odd, ""); Store.SetPref(odd, null); check("appunti: un gioco in una cartella con = nel nome si ritrova", back == "meglio|20261225|4" && Store.Pref(odd, "") == ""); }
                check("da sola: le frasi sono chiare", new[] { "meglio", "forse-peggio", "peggio", "uguale", "incerto", "limite" }.All(x => Proof.Say(x, new Duel { Gain = 0.07, Least = -0.04, Most = 0.05 }).Length > 40) && Proof.Say("incerto", new Duel { Least = -0.04, Most = 0.051 }).Contains("6%") && Proof.Say("meglio", new Duel { Gain = 0.12, Least = 0.075 }).Contains("almeno +7%") && Proof.Say("meglio", new Duel { Gain = 0.12, Least = -0.01 }).Contains("non so dire di quanto") && Proof.Say("pochi", new Duel()) == "");
            }
            finally { Store.SetPref(key, null); Store.SetPref(pairs, null); Proof.Pc = pc; }
        }
        // Il taglio dei pezzi dentro la misura vera.
        static void Meter(Action<string, bool> check)
        {
            using (var m = new FpsMeter())
            {
                var feed = typeof(FpsMeter).GetMethod("Feed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(int), typeof(List<int>) }, null); Action<int, int, int> put = (pid, n, us) => feed.Invoke(m, new object[] { pid, Enumerable.Repeat(us, n).ToList() });
                bool empty = m.Mark() == 0 && m.Slice(0, 100) == null; put(7, 1000, 10000); long a = m.Mark(); put(7, 1500, 5000); long b = m.Mark(); put(7, 900, 20000); var s1 = m.Slice(a, b);
                check("misura a pezzi: 200 FPS nel pezzo giusto", empty && s1 != null && Math.Abs(s1.Average - 200) < 0.1 && Math.Abs(s1.Steady - 200) < 0.5 && Math.Abs(s1.Seconds - 7.5) < 0.01);
                put(9, 2000, 4000); long c = m.Mark(); put(9, 2500, 4000); long d = m.Mark(); var s2 = m.Slice(c, d); check("misura a pezzi: il gioco si riapre, si segue quello nuovo e mai a cavallo", s2 != null && Math.Abs(s2.Average - 250) < 0.1 && m.Slice(a, d) == null);
                check("misura a pezzi: segni impossibili, nessun errore", m.Slice(-5, 10) == null && m.Slice(d, c) == null && m.Slice(c, c) == null && m.Slice(c, c + 999999) == null);
            }
            var calm = Enumerable.Repeat(10000, 900).ToList(); double plain = FpsResult.Typical(calm); calm.Insert(450, 900000); check("un solo scatto di quasi un secondo non sposta il secondo tipico", Math.Abs(plain - 100) < 1 && Math.Abs(FpsResult.Typical(calm) - 100) < 2 && FpsResult.Typical(new List<int>()) == 0);
            check("lo 0,1% solo con almeno 10 minuti", FpsResult.From(Enumerable.Repeat(10000, 40000).ToList()).Tiny == 0 && FpsResult.From(Enumerable.Repeat(10000, 70000).ToList()).Tiny > 99);
            var old = Store.Pref("partite-miste", ""); try { var now = DateTime.Now; Store.SetPref("partite-miste", null); var l = Enumerable.Range(0, 8).Select(i => new FpsResult { Average = i < 4 ? 100 + i % 2 : 120 + i % 2, Boost = i >= 4, When = now.AddSeconds(i) }).ToList(); int before = Matches.Compare(l).With; Matches.Mix(l[7].When); check("le partite con la prova dentro non contano nel confronto", before == 4 && Matches.Compare(l).With == 3); } finally { Store.SetPref("partite-miste", old.Length == 0 ? null : old); }
        }
    }
}
