using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace OkCapoApp
{
    // Accanto a ogni partita misurata si scrive con quale scheda, quale driver, quale Windows e quale grafica e stata giocata.
    // Cosi, quando cambia il driver o Windows, si puo dire se da li in poi si fanno meno FPS.
    public static class Eras
    {
        public class Note { public string Game = "", Card = "", Driver = "", Windows = "", Print = ""; public DateTime When; } // Print = impronta delle voci di grafica che si sanno leggere: vuota = non si sa
        public class Drop_ { public string Game, What, From, To; public double Before, After, Gain, Margin; public int Old, New; public bool Real, Mixed, Driver; public DateTime Since; }
        // La grafica di un gioco all'inizio della partita: alla fine OkCapo potrebbe averla gia cambiata per la prossima.
        public class Dress { public string Level = "", Print = ""; public DateTime Began; public bool Hand; } // Hand = cambiata da qualcun altro mentre si giocava
        static string FilePath { get { return Path.Combine(Store.Dir, "partite-note.txt"); } }
        static readonly object gate = new object(); static readonly CultureInfo In = CultureInfo.InvariantCulture, It = CultureInfo.GetCultureInfo("it-IT");
        internal static Func<string[]> Now = Read; // scheda, driver e Windows di adesso
        static string[] Read()
        {
            string n = "", d = ""; try { var all = Gpu.Cards(); var c = all.FirstOrDefault(x => !x.Integrated) ?? all.FirstOrDefault(); if (c != null) { n = c.Name.Trim(); d = c.Driver.Trim(); } } catch (Exception e) { Store.Log("Driver, non letto: " + e.Message); }
            return new[] { n, d, Convert.ToString(Reg.Get("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber")) + "." + Reg.Int("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", 0).ToString(In) };
        }
        static string Clean(string s) { return new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()); }

        // ---- con quale grafica si gioca ------------------------------------------------
        internal static string Even(string v) { double d; return v != null && double.TryParse(v, NumberStyles.Float, In, out d) ? d.ToString("0.####", In) : (v ?? "").ToLowerInvariant(); } // "0" e "0.000000" sono la stessa cosa
        internal static string PrintOf(string game)
        {
            string s = game == Ladder.Id ? string.Join(";", FiveM.Values().Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2).Select(x => x[0] + "=" + Even(x[1])).ToArray()) : string.Join(";", GameFile.For(game).Select(f => f.Print()).Where(x => x.Length > 0).ToArray()); if (s.Length == 0) return "";
            using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s)), 0, 5).Replace("-", "");
        }
        public static Dress Wear(string game)
        {
            var d = new Dress { Began = DateTime.UtcNow }; try { d.Print = PrintOf(game); string lv = Store.Pref("livello|" + game, ""); if (game == Ladder.Id && Tune.Levels.Contains(lv) && FiveM.Holds(lv)) d.Level = lv; } catch (Exception e) { Store.Log("Grafica della partita, non letta: " + e.Message); } return d;
        }
        // Quando la scrive OkCapo se lo segna: se succede tra la chiusura del gioco e la fine dei conti, non e stata la persona.
        internal static void Wrote(string game) { Store.SetPref("scritta|" + game, DateTime.UtcNow.Ticks.ToString(In)); }
        internal static Dress Played(string game, Dress began)
        {
            var end = Wear(game); if (began == null) return end; long at; if (long.TryParse(Store.Pref("scritta|" + game, ""), out at) && at >= began.Began.Ticks || end.Print == began.Print) return began; return new Dress { Began = began.Began, Print = "cambiata-" + began.Began.Ticks.ToString(In), Hand = true };
        }

        // ---- le note -------------------------------------------------------------------
        public static void Add(FpsResult r, string print)
        {
            try { var n = Now(); lock (gate) { var l = All(); l.Add(new Note { Game = r.Game, When = r.When, Card = n[0], Driver = n[1], Windows = n[2], Print = print }); Store.WriteSafely(FilePath, string.Concat(l.Skip(Math.Max(0, l.Count - 300)).Select(x => string.Join("\t", new[] { Uri.EscapeDataString(x.Game), x.When.ToString("o", In), Clean(x.Card), Clean(x.Driver), Clean(x.Windows), Clean(x.Print) }) + "\r\n").ToArray())); } }
            catch (Exception e) { Store.Log("Nota della partita: " + e.Message); }
        }
        public static List<Note> All()
        {
            var l = new List<Note>(); lock (gate) { if (!File.Exists(FilePath)) return l; foreach (var x in File.ReadAllLines(FilePath, Encoding.UTF8)) { var p = x.Split('\t'); DateTime d; if (p.Length != 6 || !DateTime.TryParse(p[1], In, DateTimeStyles.RoundtripKind, out d)) continue; string g; try { g = Uri.UnescapeDataString(p[0]); } catch (UriFormatException) { continue; } l.Add(new Note { Game = g, When = d, Card = p[2], Driver = p[3], Windows = p[4], Print = p[5] }); } } return l;
        }

        // ---- prima e dopo --------------------------------------------------------------
        class Pair { public FpsResult R; public Note N; public string Era { get { return N.Driver + "\n" + N.Windows; } } }
        // Il cambio piu recente di driver o di Windows, gioco per gioco. Tre partite per parte sono il minimo, tutte con la stessa scheda, la stessa preparazione e la stessa grafica.
        public static List<Drop_> Shifts() { return Shifts(Matches.All(), All()); }
        internal static List<Drop_> Shifts(List<FpsResult> played, List<Note> notes)
        {
            var found = new List<Drop_>(); if (notes.Count < 6) return found; var when = new Dictionary<string, Note>(); foreach (var n in notes) when[n.Game + "|" + n.When.Ticks.ToString(In)] = n;
            foreach (var g in Matches.Fairly(played).GroupBy(r => r.Game))
            {
                Note mine; var l = g.OrderBy(r => r.When).Select(r => new Pair { R = r, N = when.TryGetValue(r.Game + "|" + r.When.Ticks.ToString(In), out mine) ? mine : null }).Where(x => x.N != null && x.N.Driver.Length > 0 && x.N.Windows.Length > 1).ToList(); if (l.Count < 6) continue;
                var end = l[l.Count - 1]; l = l.Where(x => x.R.Boost == end.R.Boost && x.N.Print == end.N.Print && x.N.Card == end.N.Card).ToList(); int cut = l.Count; while (cut > 0 && l[cut - 1].Era == end.Era) cut--; if (cut < 3 || l.Count - cut < 3) continue;
                var old = l[cut - 1]; int start = cut; while (start > 0 && l[start - 1].Era == old.Era) start--; if (cut - start < 3) continue;
                // Le piu recenti da tutte e due le parti: se gli FPS tornano come prima, il calo sparisce.
                var a = l.Skip(Math.Max(start, cut - 10)).Take(cut - Math.Max(start, cut - 10)).ToList(); var b = l.Skip(Math.Max(cut, l.Count - 10)).ToList(); double ma, mb, gain, margin; if (!Matches.Weigh(a.Select(x => x.R.Average).ToList(), b.Select(x => x.R.Average).ToList(), out ma, out mb, out gain, out margin)) continue;
                bool drv = old.N.Driver != end.N.Driver, win = old.N.Windows != end.N.Windows; found.Add(new Drop_ { Game = g.Key, Driver = drv, What = drv && win ? "da quando sono cambiati driver e Windows" : drv ? "da quando è cambiato il driver" : "da quando si è aggiornato Windows", From = drv ? old.N.Driver : old.N.Windows, To = drv ? end.N.Driver : end.N.Windows, Before = ma, After = mb, Gain = gain, Margin = margin, Old = a.Count, New = b.Count, Real = Math.Abs(gain) > margin && Math.Abs(gain) >= 5, Mixed = Matches.Changed(a[a.Count - 1].R.When, b[b.Count - 1].R.When), Since = l[cut].R.When });
            }
            return found;
        }
        static string Title(string id) { try { var g = Game.All().FirstOrDefault(x => x.Id == id); return g == null ? null : g.Title; } catch (Exception) { return null; } }
        internal static Finding Finding_(Drop_ d, string title)
        {
            string much = Math.Round(Math.Abs(d.Gain)).ToString("0", It) + "%", nums = "Prima facevi " + d.Before.ToString("0", It) + " FPS di media, adesso " + d.After.ToString("0", It) + " (" + d.Old + " partite contro " + d.New + ").";
            if (d.Gain > 0) return new Finding { Level = Level.Ok, Title = title + ": più FPS " + d.What, Detail = "Circa il " + much + " in più. " + nums };
            string maybe = d.Mixed ? " Nel mezzo OkCapo ha cambiato anche altre cose, quindi non è detto che sia colpa sua." : " Non è sicuro che sia colpa sua: può dipendere anche dal server, dalla zona dove giochi o da un'altra cosa che hai cambiato.";
            return new Finding { Level = d.Mixed ? Level.Info : Level.Advice, Title = title + ": meno FPS " + d.What, Detail = "Circa il " + much + " in meno. " + nums + maybe };
        }
        // Il controllo: guarda le partite gia misurate, non fa girare niente.
        internal static IEnumerable<Finding> Check(Pc pc)
        {
            var l = Shifts().Where(d => d.Real).Select(d => new { D = d, T = Title(d.Game) }).Where(x => x.T != null).Select(x => { var f = Finding_(x.D, x.T); if (f.Level == Level.Advice && x.D.Driver) { f.Steps = new[] { "Fai altre due o tre partite: se gli FPS tornano come prima, era il server o la zona.", "Se restano più bassi, guarda se è uscito un driver ancora più nuovo.", "Se non basta, dal sito di chi fa la scheda video puoi scaricare la versione che avevi prima (" + x.D.From + ") e installarla sopra a questa." }; var c = pc.Cards.FirstOrDefault(y => !y.Integrated) ?? pc.Cards.FirstOrDefault(); if (c != null && c.Page != null) { f.Link = c.Page; f.LinkText = "Pagina ufficiale"; } } return f; }).ToList();
            if (l.Count == 0) l.Add(new Finding { Level = Level.Ok, Title = "Nessun calo dopo driver o Windows nuovi", Detail = "Quando cambiano, confronto almeno tre partite di prima e tre di dopo dello stesso gioco." }); return l;
        }
        // Per il guardiano: solo un calo vero, e una volta per ogni cambio. Si rifanno i conti solo quando c'e una partita in piu.
        static string counted; static Alert said;
        internal static Alert Alert_()
        {
            string now = (File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath).Ticks.ToString(In) : "") + "|" + DateTime.Now.ToString("yyyyMMdd", In); if (counted == now) return said;
            var d = Shifts().Where(x => x.Real && x.Gain < 0 && !x.Mixed && DateTime.Now - x.Since < TimeSpan.FromDays(45)).OrderBy(x => x.Gain).FirstOrDefault(); string t = d == null ? null : Title(d.Game); said = t == null ? null : Warn(d, t); counted = now; return said;
        }
        internal static Alert Warn(Drop_ d, string title) { return new Alert { Key = "calo-" + d.Since.ToString("yyyyMMdd", In), Text = title + ": " + d.What + " fai circa il " + Math.Round(-d.Gain).ToString("0", In) + "% di FPS in meno. Può essere anche il server o la grafica: apri OkCapo e premi Ricontrolla." }; }
    }

    // "Trova tu la grafica giusta": sei partite a FiveM, tre con Piu FPS e tre con Equilibrato, in ordine tirato a sorte. Alla fine resta quella che va meglio, se si vede.
    // Le voci si scrivono solo a gioco chiuso, sono le stesse che la persona ha nel menu, e la risoluzione non si tocca.
    public static class Ladder
    {
        internal const string Id = "fivem", Key = "prova-grafica", Tell = "prova-grafica-esito", Back = "prima"; internal const int Each = 3; const double Enough = 180, Felt = 4, Doubt = 10;
        // Photo = la grafica com'era prima della prova, voce per voce: anche chi se l'e fatta a mano la ritrova uguale. Placed = com'era appena messa da OkCapo.
        internal const string Photo = "prova-grafica-prima", Placed = "prova-grafica-messa";
        static readonly CultureInfo In = CultureInfo.InvariantCulture, It = CultureInfo.GetCultureInfo("it-IT"); static readonly object gate = new object();
        public class State { public List<string> Order, Done; public int At { get { return Done.Count; } } public string Next { get { return At < Order.Count ? Order[At] : null; } } }
        public static State Now
        {
            get { var p = Store.Pref(Key, "").Split('|'); if (p.Length != 2) return null; var o = p[0].Split(',').ToList(); var d = p[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList(); return o.Count != 2 * Each || o.Count(x => x == "fps") != Each || o.Count(x => x == "medio") != Each || d.Count >= o.Count ? null : new State { Order = o, Done = d }; }
            private set { Store.SetPref(Key, value == null ? null : string.Join(",", value.Order.ToArray()) + "|" + string.Join(",", value.Done.ToArray())); }
        }
        public static bool On { get { return Now != null; } }
        public static string Said { get { return Store.Pref(Tell, ""); } }
        internal static Random Dice = new Random();
        // null = si puo provare. Altrimenti il perche, detto alla persona: meglio non cominciare che non finire mai.
        public static string Why
        {
            get
            {
                if (FiveM.Enhanced) return "Qui FiveM parte con GTA V Enhanced, che tiene la grafica da un'altra parte: non posso provarla.";
                if (FiveM.Locked) return "Il file della grafica di FiveM è in sola lettura. L'hai deciso tu o un altro programma, quindi non lo tocco e non posso provare.";
                if (Store.Pref("misura-fps", "") != "si") return "Prima accendi “Misura gli FPS” in Gioca: senza, non posso confrontare."; if (!Permit.On) return "Prima accendi “Misura ogni partita da sola” in Gioca: senza, non posso confrontare."; return null;
            }
        }
        public static void Start()
        {
            lock (gate)
            {
                if (On) return; var o = new List<string>(); for (int i = 0; i < Each; i++) o.AddRange(Dice.Next(2) == 0 ? new[] { "fps", "medio" } : new[] { "medio", "fps" });
                if (Later.Of(Id) != Back || Store.Pref(Photo, "").Length == 0) Store.SetPref(Photo, Snap()); // la grafica di prima aspetta ancora di tornare: vale quella foto, non i valori della prova
                Store.SetPref(Tell, null); Store.SetPref(Tell + "-avviso", null); Store.SetPref(Placed, null); Now = new State { Order = o, Done = new List<string>() }; Later.Put(Id, o[0]); Store.Log("Prova della grafica di FiveM: cominciata");
            }
        }
        static string Snap() { return Store.Pref("livello|" + Id, "") + "|" + (GameFile.For(Id).Any(f => { var m = f.Undo(); return m != null && m.Touched; }) ? "si" : "no") + "|" + FiveM.Values(); }
        internal static void PutBack()
        {
            var p = Store.Pref(Photo, "").Split('|'); if (p.Length != 3) { MainUi.UndoAll(Id, "FiveM"); return; }
            Stuck.Watch("FiveM", () => { FiveM.Put(p[2]); if (p[1] == "no") foreach (var m in GameFile.For(Id).Select(f => f.Undo()).Where(m => m != null && m.Touched)) m.Restore(); }); Store.SetPref("livello|" + Id, p[0].Length == 0 ? null : p[0]); Store.SetPref("tenuta|" + Id, null); Store.SetPref(Photo, null); Eras.Wrote(Id);
        }
        // Appena scritto un livello: si ricorda com'era, per riconoscere quello che cambia la persona.
        internal static void Put_() { if (On) Store.SetPref(Placed, FiveM.Values()); }
        // Non si riesce a scrivere: la prova si ferma qui, senza riprovare dopo ogni partita.
        internal static void Fail()
        {
            lock (gate) { if (!On) return; Now = null; var p = Store.Pref(Photo, "").Split('|'); if (p.Length == 3 && p[2] == FiveM.Values()) Store.SetPref(Photo, null); else Later.Put(Id, Back); Store.SetPref(Tell, "Ho fermato la prova: non riesco a scrivere la grafica di FiveM."); Store.Log("Prova della grafica di FiveM: fermata, non riesco a scrivere"); }
        }
        // back = rimettere la grafica che c'era. Se la persona sceglie da sola un livello, la prova finisce e vale la sua scelta.
        public static void Stop(bool back) { lock (gate) { bool on = On; if (!back) Store.SetPref(Photo, null); if (!on) return; Now = null; if (back) Later.Put(Id, Back); Store.Log("Prova della grafica di FiveM: fermata"); } }
        static string Say(string text) { Store.SetPref(Tell, text); Store.SetPref(Tell + "-avviso", text); Store.Log("Prova della grafica di FiveM: " + text); return text; }
        static Dictionary<string, string> Book(string values) { var d = new Dictionary<string, string>(); foreach (var x in values.Split(';')) { var p = x.Split('='); if (p.Length == 2) d[p[0]] = p[1]; } return d; }
        // La foto di prima, tranne le voci che la persona ha cambiato durante la prova: quelle restano le sue.
        static void Yours()
        {
            var p = Store.Pref(Photo, "").Split('|'); if (p.Length != 3) return; var was = Book(p[2]); var put = Book(Store.Pref(Placed, "")); var now = Book(FiveM.Values()); string v;
            foreach (var x in now) if (was.ContainsKey(x.Key) && put.TryGetValue(x.Key, out v) && Eras.Even(v) != Eras.Even(x.Value)) was[x.Key] = x.Value; Store.SetPref(Photo, p[0] + "|" + p[1] + "|" + string.Join(";", was.Select(x => x.Key + "=" + x.Value).ToArray()));
        }
        // Dopo ogni partita misurata. d = la grafica con cui si e giocato davvero. La partita conta solo se e quella da provare e se e durata abbastanza.
        internal static string After(FpsResult r, Eras.Dress d)
        {
            lock (gate)
            {
                var s = Now; if (s == null || r.Game != Id) return null; Matches.Aside(r.When); if (FiveM.Enhanced) { Now = null; Later.Put(Id, Back); return Say("Ho fermato la prova: " + Why); }
                if (d.Hand || d.Level != s.Next)
                {
                    // Il livello c'era e le voci no: le ha cambiate la persona. Vale la sua scelta, la prova si ferma.
                    if (Later.Of(Id).Length == 0 && Store.Pref("livello|" + Id, "") == s.Next && Eras.Wear(Id).Level != s.Next) { Now = null; Yours(); Later.Put(Id, Back); return Say("Ho fermato la prova: la grafica è stata cambiata mentre provavo. Rimetto quella di prima e tengo le voci che hai cambiato tu."); }
                    if (Later.Of(Id).Length == 0 && Store.Pref("livello|" + Id, "") != s.Next) Later.Put(Id, s.Next); return null;
                }
                if (r.Seconds < Enough || !Matches.Fairly(r)) return null;
                s.Done.Add(r.When.Ticks.ToString(In)); if (s.At < s.Order.Count) { Now = s; if (s.Next != d.Level) Later.Put(Id, s.Next); return null; }
                Now = null; var all = Matches.All().Where(m => m.Game == Id).ToList(); Func<string, Func<FpsResult, double>, List<double>> take = (lv, f) => s.Done.Where((x, i) => s.Order[i] == lv).Select(x => all.FirstOrDefault(m => m.When.Ticks.ToString(In) == x)).Where(m => m != null).Select(f).ToList();
                string end = Judge(take("medio", m => m.Average), take("fps", m => m.Average), take("medio", m => m.Low), take("fps", m => m.Low)); string text = end.Substring(end.IndexOf('|') + 1), pick = end.Substring(0, end.IndexOf('|')); if (pick.Length > 0) Store.SetPref(Photo, null); Later.Put(Id, pick.Length == 0 ? Back : pick); return Say(text);
            }
        }
        internal static Alert Alert_() { string s = Store.Pref(Tell + "-avviso", ""); return s.Length == 0 ? null : new Alert { Key = "grafica-" + DateTime.Now.ToString("yyyyMMdd", In), Text = "FiveM. " + s }; }
        // "livello|frase". Vuoto = non si puo dire: si rimette la grafica di prima.
        internal static string Judge(List<double> mid, List<double> fast, List<double> midLow, List<double> fastLow)
        {
            double a, b, g, m, la, lb, lg, lm; if (!Matches.Weigh(mid, fast, out a, out b, out g, out m)) return "|Non ho abbastanza partite buone per dirlo. Rimetto la grafica che avevi.";
            bool low = Matches.Weigh(midLow, fastLow, out la, out lb, out lg, out lm); Func<double, string> n = x => x.ToString("0", It); string nums = n(b) + " FPS di media contro " + n(a);
            if (g > m && g >= Felt) return "fps|“Più FPS” sul tuo PC serve: " + nums + ". L'ho scelta."; if (low && lg > lm && lg >= 2 * Felt) return "fps|“Più FPS” sul tuo PC serve nei momenti peggiori: " + n(lb) + " FPS contro " + n(la) + ". L'ho scelta.";
            // "Non serve" si dice solo se un guadagno che si sente e escluso: con partite che ballano non lo e.
            if (g + m > Doubt) return "|Le partite erano troppo diverse tra loro per dirlo (" + nums + "): succede quando si cambia server o zona. Rimetto la grafica che avevi.";
            return "medio|“Più FPS” sul tuo PC non dà un vantaggio che si sente (" + nums + "). Ho scelto “Equilibrato”, che si vede meglio.";
        }
        public static string Where_() { var s = Now; if (s == null) return null; string no = Why; return "Prova in corso: " + (s.At == 0 ? "aspetto la prima partita" : s.At == 1 ? "fatta 1 partita su " + s.Order.Count : "fatte " + s.At + " partite su " + s.Order.Count) + ". La prossima è con “" + Tune.Called(s.Next) + "”. Contano le partite misurate di almeno tre minuti." + (no != null ? " Adesso però è ferma. " + no : Turbo.Auto && Guard.Enabled ? "" : " Apri FiveM da OkCapo: con “Parti da solo” spento le partite aperte da fuori non le vedo."); }
    }

    // Il controllo del mese: una volta ogni trenta giorni il guardiano rifa il controllo da solo, quando nessuno usa il PC. Guarda e basta.
    public static class Month
    {
        internal const string When = "voto-quando", Tell = "mese-esito", Tried = "mese-provato"; static readonly CultureInfo In = CultureInfo.InvariantCulture;
        public static bool On { get { return Store.Pref("controllo-mese", "") != "no"; } set { Store.SetPref("controllo-mese", value ? null : "no"); } }
        static DateTime Date(string key) { DateTime d; return DateTime.TryParseExact(Store.Pref(key, ""), "yyyyMMddHHmm", In, DateTimeStyles.None, out d) ? d : DateTime.MinValue; }
        internal static void Mark(string key, DateTime t) { Store.SetPref(key, t.ToString("yyyyMMddHHmm", In)); }
        internal static bool Due(DateTime now)
        {
            if (!On || Store.Pref("voto", "").Length == 0 && !Pilot.On) return false; var last = Date(When); if (last == DateTime.MinValue || last > now.AddDays(1)) { Mark(When, now); return false; } // chi arriva da una versione vecchia comincia a contare da oggi
            return now - last >= TimeSpan.FromDays(Pilot.On ? 7 : 30) && now - Date(Tried) >= TimeSpan.FromHours(20);
        }
        internal static void Soon() { Mark(When, DateTime.Now.AddDays(-60)); Store.SetPref(Tried, null); } // c'era un gioco aperto, o non ha finito: si rifa appena il PC e libero
        internal static void Rest() { if (DateTime.Now - Date(When) > TimeSpan.FromDays(45)) Mark(When, DateTime.Now); }
        internal static Func<CancellationToken, ScanResult> Scan = t => Scanner.Run(null, t);
        // Se qualcuno torna al PC si ferma subito e riprova un altro giorno.
        internal static bool Turn(Func<bool> calm)
        {
            var now = DateTime.Now; if (!Due(now) || !calm() || !Renew.Free()) return false; Mark(Tried, now); string was = Store.Pref("voto", ""); ScanResult r;
            using (var stop = new CancellationTokenSource()) using (var eye = new Timer(x => { try { if (!calm() || !Renew.Free()) stop.Cancel(); } catch (Exception) { } }, null, 2000, 2000)) { r = Scan(stop.Token); using (var over = new ManualResetEvent(false)) if (eye.Dispose(over)) over.WaitOne(5000); }
            if (r == null) { Store.Log("Controllo del mese: fermato, qualcuno sta usando il PC"); return false; }
            if (Pilot.On) { var o = Pilot.Fix(r, () => calm() && Renew.Free()); if (o.Cut) Mark(When, now.AddDays(-60)); Pilot.Games(); Store.SetPref(Tell, Weekly(r, o)); return true; } Store.SetPref(Tell, Say(r, was)); return true;
        }
        // Con "Pensa a tutto tu" si parla solo se c'e qualcosa da dire: fatta una cosa, serve un si, o c'e un problema.
        internal static string Weekly(ScanResult r, Pilot.Outcome o)
        {
            int bad = r.Findings.Count(f => f.Level == Level.Problem); if (o.Done.Count == 0 && o.Wait == 0 && bad == 0) { Store.Log("Controllo della settimana: tutto a posto"); return null; }
            return "Ho ricontrollato il PC." + Pilot.Say(o) + (bad == 0 ? "" : bad == 1 ? " C'è un problema da guardare: apri OkCapo." : " Ci sono " + bad + " problemi da guardare: apri OkCapo.");
        }
        internal static string Say(ScanResult r, string was)
        {
            int old, bad = r.Findings.Count(f => f.Level == Level.Problem), n = Math.Max(r.Findings.Count(f => f.Level == Level.Advice), r.Plan.Count(x => x.Checked && !x.Done)); string s = "Controllo del mese: voto " + r.Score + " su 100" + (int.TryParse(was, out old) ? old == r.Score ? ", come l'altra volta" : ", l'altra volta era " + old : "") + ".";
            return s + (bad > 0 ? bad == 1 ? " C'è un problema da guardare: apri OkCapo." : " Ci sono " + bad + " problemi da guardare: apri OkCapo." : n > 0 ? n == 1 ? " C'è una cosa da migliorare: apri OkCapo." : " Ci sono " + n + " cose da migliorare: apri OkCapo." : " È tutto a posto.");
        }
        internal static Alert Alert_() { string s = Store.Pref(Tell, ""); return s.Length == 0 ? null : new Alert { Key = "mese-" + Date(When).ToString("yyyyMMdd", In), Text = s }; }
        internal static void Shown(Alert a) { if (a.Key.StartsWith("mese-", StringComparison.Ordinal)) Store.SetPref(Tell, null); if (a.Key.StartsWith("grafica-", StringComparison.Ordinal)) Store.SetPref(Ladder.Tell + "-avviso", null); }
    }

    public partial class MainUi
    {
        // Rimette la grafica che c'era prima di OkCapo. Torna quante voci aveva cambiato qualcun altro dopo.
        internal static int UndoAll(string id, string title)
        {
            int left = 0; Stuck.Watch(title, () => { foreach (var m in Undos(id).Where(m => m.Touched)) left += m.Restore(); }); Store.SetPref("livello|" + id, null); Store.SetPref("tenuta|" + id, null); Eras.Wrote(id); return left;
        }
        // Il riquadro della prova, nella pagina di FiveM.
        void LadderCard(StackPanel right)
        {
            var c = new StackPanel { Margin = Gap(0, 30, 0, 0) }; right.Children.Add(c); var h = H("Trova tu la grafica giusta", 19); h.Margin = Gap(0, 0, 0, 6); c.Children.Add(h); Action<string> say = s => { var t = T(s, 14.5, "Muted", false); t.Margin = Gap(0, 0, 0, 10); c.Children.Add(t); };
            if (Ladder.On) { say(Ladder.Where_()); var no = Btn("Ferma la prova", "Ghost", () => { Ladder.Stop(true); changed = true; Go("dentro"); Say("Prova fermata. Rimetto la grafica che avevi appena FiveM è chiuso.", true); }); no.HorizontalAlignment = HorizontalAlignment.Left; c.Children.Add(no); return; }
            if (Ladder.Said.Length > 0) say(Ladder.Said); say("In sei partite provo “Più FPS” ed “Equilibrato”, in ordine a caso. Cambio io la grafica tra una partita e l'altra, a gioco chiuso. Alla fine scelgo “Più FPS” solo se si vede che serve. Se le partite ballano troppo per dirlo, rimetto la grafica che hai adesso."); string cannot = Ladder.Why; if (cannot != null) { say(cannot); return; }
            var go = Btn(Ladder.Said.Length > 0 ? "Riprova" : "Comincia la prova", "Ghost", () => { Ladder.Start(); changed = true; Go("dentro"); Say("Prova cominciata. Gioca come sempre: al resto penso io.", true); }); go.HorizontalAlignment = HorizontalAlignment.Left; c.Children.Add(go);
        }
    }
}
