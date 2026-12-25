using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace OkCapoApp
{
    // "Pensa a tutto tu": un solo si, e da li OkCapo fa da sola tutto quello che si puo annullare.
    // Mai da sola: cancellare file, togliere giochi, toccare FiveM aperto, antitrucchi, servizi controllati dai server, risoluzione, BIOS.
    public static class Pilot
    {
        const string Key = "pilota", LevelKey = "pilota-grafica", Queue = "pilota-attesa", DidKey = "pilota-fatte", Was = "pilota-prima|", GameKey = "pilota-gioco|", GamesAt = "pilota-giochi-quando"; internal const string Mine = "mia", MeterKey = "misura";
        static readonly CultureInfo In = CultureInfo.InvariantCulture;
        // Vuoto = mai chiesto, "si", "no" = la persona vuole decidere volta per volta.
        public static string Wish { get { return Store.Pref(Key, ""); } }
        public static bool On { get { return Wish == "si"; } }
        // Il livello scelto per i giochi: fps, medio, bello, oppure "mia" = la grafica non si tocca.
        public static string Level_ { get { string s = Store.Pref(LevelKey, "fps"); return s == Mine || Tune.Levels.Contains(s) ? s : "fps"; } }
        static string[] Lines(string key) { return Store.Pref(key, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries); }
        static void Keep(string key, IEnumerable<string> l) { var a = l.ToArray(); Store.SetPref(key, a.Length == 0 ? null : string.Join("\n", a)); }

        // ---- accendere e spegnere ----------------------------------------------------------------
        // Gli interruttori che il si accende. Si ricorda com'erano: chi ci ripensa li ritrova cosi.
        static readonly string[] Switches = { "sistema-da-solo", "chiudi-sempre", "riapri", "chiudi", "chiudi-chiesto", "misura-fps", "silenzio-giochi", "controllo-mese", "gioco-da-solo", "versione-avviso", "versione-da-sola", "foto" };
        const string MeterAsk = "pilota-misura", UseKey = "pilota-uso", GuardWas = Was + "guardiano";
        internal static Action GuardOn = () => { if (!Guard.Enabled) Guard.TurnOn(); }, GuardOff = () => { if (Guard.Enabled) Guard.Disable(); };
        // Il PC di una scuola o di un'azienda: da sola si guarda e basta.
        internal static bool Firm { get { return Store.Pref("pilota-azienda", "") == "si"; } set { if (value != Firm) Store.SetPref("pilota-azienda", value ? "si" : null); } }
        // Torna null, oppure la cosa da dire se il guardiano non si e acceso.
        public static string TurnOn(string level)
        {
            string use = Profile.Gamer ? "gioco" : "altro", old = Store.Pref(LevelKey, ""); if (On) { if (old == level && Store.Pref(UseKey, "") == use) return null; Back(); } // ha rifatto le domande e ha cambiato risposta: si riparte da com'era prima
            Store.SetPref(LevelKey, level); Store.SetPref(UseKey, use); Store.SetPref(MeterAsk, null); if (old.Length > 0 && old != level) Restyle(); var had = Switches.ToDictionary(k => k, k => Store.Pref(k, null)); string problem = null, guard = Guard.Wish;
            MainUi.After = "si"; Store.SetPref("controllo-mese", null);
            // La misura si accende solo insieme al suo permesso: senza, Windows chiederebbe la conferma a ogni partita.
            if (Profile.Gamer) { problem = Fewer.Accept(new string[0], new string[0], true); if (Permit.On) Store.SetPref("misura-fps", "si"); Store.SetPref("silenzio-giochi", "si"); }
            else try { GuardOn(); } catch (Exception e) { Store.Log("Guardiano non acceso: " + e.Message); problem = "Non sono riuscita ad accendermi col PC: riprova da Impostazioni."; }
            // Le due cose che vanno su internet: chi aveva gia detto di no resta com'e.
            if (Latest.Wish.Length == 0) Latest.Wish = "si"; if (Latest.Wish == "si" && Latest.Alone.Length == 0) Latest.Alone = "si"; if (Profile.Gamer && Foto.Wish != "no") Foto.Wish = "si";
            foreach (var k in Switches) Store.SetPref(Was + k, (had[k] == null ? "-" : "=" + had[k]) + "\t" + (Store.Pref(k, null) ?? "\0")); if (guard == "no") Store.SetPref(GuardWas, "no");
            Store.SetPref(Key, "si"); Month.Soon(); Store.Log("Acceso: pensa a tutto tu"); return problem; // il primo controllo vale solo quando e finito davvero
        }
        // Gli interruttori tornano com'erano, tranne quelli che la persona ha toccato dopo.
        static void Back()
        {
            foreach (var k in Switches)
            {
                var p = Store.Pref(Was + k, "").Split('\t'); Store.SetPref(Was + k, null); if (p.Length != 2 || (Store.Pref(k, null) ?? "\0") != p[1]) continue; Store.SetPref(k, p[0] == "-" ? null : p[0].Substring(1));
            }
        }
        // Ha cambiato la grafica che vuole: i giochi impostati da qui si rifanno. Quelli dove ha scelto lei un altro livello no.
        static void Restyle()
        {
            var ids = Started().ToList(); try { ids.AddRange(Games_().Select(g => g.Id)); } catch (Exception e) { Store.Log("Grafica da sola: " + e.Message); }
            foreach (var id in ids.Distinct()) { string put = Store.Pref(GameKey + id, ""), now = Store.Pref("livello|" + id, ""); if (put.Length == 0) continue; if (Later.Of(id) == put) Later.Drop(id); if (now.Length > 0 && now != put) continue; Store.SetPref(GameKey + id, null); if (Level_ != Mine) Store.SetPref("livello|" + id, null); }
        }
        // Le modifiche gia fatte restano: si annullano da Cronologia. Un interruttore che la persona ha toccato dopo resta come l'ha messo lei.
        public static void TurnOff()
        {
            bool was = On; Store.SetPref(Key, "no"); Store.SetPref(Queue, null); Store.SetPref(MeterAsk, null); if (!was) return;
            // Chi l'aveva spento apposta, lo ritrova spento.
            bool off = Store.Pref(GuardWas, "") == "no"; Store.SetPref(GuardWas, null); if (off) try { GuardOff(); } catch (Exception e) { Store.Log("Guardiano non spento: " + e.Message); }
            Back(); Month.Rest(); foreach (var g in Started()) if (Later.Of(g).Length > 0) Later.Drop(g); Store.Log("Spento: pensa a tutto tu");
        }

        // ---- cosa puo fare da sola ---------------------------------------------------------------
        // L'epoca di una modifica: se dopo e cambiato il driver o la versione grande di Windows, a toglierla sono stati loro e si puo rimettere.
        internal static string Era(string id) { try { var n = Eras.Now(); return id.StartsWith("nvidia|", StringComparison.Ordinal) ? n[1] : n[2].Split('.')[0]; } catch (Exception) { return ""; } }
        // Una cosa gia messa da OkCapo e poi tolta da qualcuno non si rimette da sola: sarebbe un tira e molla con la persona.
        internal static bool May(PlanItem x)
        {
            if (x.Mod == null || !x.Alone() || x.Mod.Id == "registrazione") return false; /* chi registra gli ultimi minuti l'ha acceso apposta: di base e spento */ var old = Lines(DidKey).Select(l => l.Split('\t')).LastOrDefault(p => p.Length == 2 && p[0] == x.Mod.Id); if (old == null) return !x.Mod.Touched; string era = Era(x.Mod.Id); return era.Length > 0 && old[1].Length > 0 && old[1] != era;
        }
        // Una modifica messa da OkCapo e ritrovata spenta, con lo stesso driver e lo stesso Windows, l'ha tolta qualcuno: si segna subito, cosi un driver nuovo non la fa tornare.
        internal static void Notice()
        {
            if (!On) return; string win = Era(""), card = Era("nvidia|"); var l = Lines(DidKey).Select(x => x.Split('\t')).Where(p => p.Length == 2 && p[1].Length > 0 && Mod.Minded(p[0]).Length == 0).ToList();
            Action<string> look = id => { try { var m = Finder(id); if (m != null && !m.IsOn()) Mod.Mind(id, Mod.Taken); } catch (Exception) { } }; Func<string, bool> green = id => id.StartsWith("nvidia|", StringComparison.Ordinal);
            foreach (var p in l.Where(p => !green(p[0]) && p[1] == win)) look(p[0]); var cards = l.Where(p => green(p[0]) && p[1] == card).ToList(); if (cards.Count > 0) try { Drs.Together(() => { foreach (var p in cards) look(p[0]); return 0; }); } catch (Exception) { }
        }
        internal static void Mark(IEnumerable<Mod> done) { if (!On) return; var ids = done.Select(m => m.Id).ToList(); if (ids.Count == 0) return; Keep(DidKey, Lines(DidKey).Where(l => !ids.Contains(l.Split('\t')[0])).Concat(ids.Select(i => i + "\t" + Era(i))).Reverse().Take(200).Reverse()); }
        public static HashSet<string> Did { get { return new HashSet<string>(Lines(DidKey).Select(l => l.Split('\t')[0])); } }
        static bool Screen(Mod m) { return m.Id.StartsWith("schermo|", StringComparison.Ordinal); } // lo schermo vuole la conferma a occhio: mai senza nessuno davanti

        public class Outcome { public List<string> Done = new List<string>(); public int Wait; public bool Cut; } // Cut = qualcuno e tornato al PC: si riprova
        internal static Func<List<Mod>, Mod.Report> Many = l => Mod.Many(l, false, null); internal static Func<string, Mod> Finder = Catalog.Find;
        // Dopo il controllo fatto dal guardiano, con nessuno davanti: si fa tutto quello che non chiede la conferma di Windows. Il resto aspetta un clic.
        internal static Outcome Fix(ScanResult r, Func<bool> calm)
        {
            var o = new Outcome(); if (!On || r == null) return o; Firm = r.Pc != null && r.Pc.Managed; if (Firm) return o; Notice(); var all = r.Plan.Where(x => May(x) && !MainUi.Already(x)).ToList(); var mine = all.Where(x => !x.Mod.Admin && !Screen(x.Mod)).ToList();
            o.Cut = mine.Count > 0 && !calm(); if (mine.Count > 0 && !o.Cut)
            {
                var rep = Many(mine.Select(x => x.Mod).ToList()); foreach (var x in mine.Where(x => rep.Done.Contains(x.Mod.Title))) x.Done = true; Mark(mine.Where(x => x.Done).Select(x => x.Mod)); o.Done.AddRange(mine.Where(x => x.Done).Select(x => x.Title)); foreach (var x in rep.Failed) Store.Log("Da sola non riuscita: " + x);
            }
            var wait = all.Where(x => !x.Done && (x.Mod.Admin || Screen(x.Mod))).Select(x => x.Mod.Id).Distinct().ToList(); Keep(Queue, wait); o.Wait = wait.Count; return o;
        }
        // Le modifiche pronte che aspettano la persona. Quelle fatte nel frattempo, o che non ci sono piu, spariscono.
        public static List<PlanItem> Waiting()
        {
            var l = new List<PlanItem>(); if (!On) return l; foreach (var id in Lines(Queue)) try { var m = Finder(id); if (m != null && !m.IsOn() && Mod.Minded(id).Length == 0) l.Add(new PlanItem { Title = m.Title, Why = m.Info, Mod = m, Checked = true }); } catch (Exception) { } if (l.Count == 0) Store.SetPref(Queue, null); if (Store.Pref(MeterAsk, "") == "attesa" && !Permit.On && Profile.Gamer) l.Add(Gauge()); return l;
        }
        internal static void Clear() { Store.SetPref(Queue, null); }
        // Alla prima conferma negata si mette in attesa: resta il pulsante, e non si chiede piu da soli. Alla seconda vale come un no.
        internal static void Hold(IEnumerable<string> ids) { Keep(Queue, Lines(Queue).Concat(ids).Distinct()); }
        internal static bool Held(PlanItem x) { return x.Mod != null && Lines(Queue).Contains(x.Mod.Id); }

        // ---- la grafica dei giochi ---------------------------------------------------------------
        internal static Func<List<Game>> Games_ = Game.All; internal static Func<string, string, List<Mod>> Voices = MainUi.Mods; internal static Action<string, string> Put = Later.Put;
        static IEnumerable<string> Started() { return Lines(GamesKey); } const string GamesKey = "pilota-giochi";
        // Una volta sola per ogni gioco, anche quelli installati dopo. Chi ha gia scelto un livello, o ha detto "lo faccio io", non si tocca.
        internal static List<string> Games()
        {
            var l = new List<string>(); if (!On || Firm || !Profile.Gamer || Level_ == Mine) return l; string lv = Level_;
            foreach (var g in Games_()) try
            {
                string id = g.Id; if (g.IsRiot || GameFile.WayOf(id) == "consiglia" || GameFile.Consent(id) == "no" || Store.Pref(GameKey + id, "").Length > 0 || Store.Pref("livello|" + id, "").Length > 0 || Later.Of(id).Length > 0 || id == Ladder.Id && Ladder.On) continue;
                bool asked = GameFile.Consent(id).Length == 0 && GameFile.WayOf(id) == "chiede"; if (asked) GameFile.SetConsent(id, true); var v = Voices(id, lv); if (v.Count == 0) { if (asked) Store.SetPref("imposto-io|" + id, null); continue; } // mai aperto: si riprova un altro giorno
                Store.SetPref(GameKey + id, lv); if (v.Any(m => Mod.Minded(m.Id).Length > 0) || v.All(m => m.IsOn())) continue; Put(id, lv); Keep(GamesKey, Started().Concat(new[] { id }).Distinct()); l.Add(g.Title);
            }
            catch (Exception e) { Store.Log("Grafica da sola: " + e.GetType().Name + ": " + e.Message); }
            return l;
        }
        // Il guardiano ci pensa una volta al giorno.
        internal static void Daily(DateTime now) { if (!On) return; string today = now.ToString("yyyyMMdd", In); if (Store.Pref(GamesAt, "") == today) return; Store.SetPref(GamesAt, today); Notice(); Games(); }

        // ---- la misura senza conferma: un permesso di Windows, chiesto una volta sola --------------
        public static PlanItem Meter() { return !On || Permit.On || !Profile.Gamer || Store.Pref(MeterAsk, "").Length > 0 ? null : Gauge(); }
        static PlanItem Gauge() { return new PlanItem { Title = "Misura ogni partita da sola", Key = MeterKey, Act = Permit.Give, Checked = true }; }
        // said = la persona ha detto di no: la prima volta resta il pulsante. Se invece non funziona su questo PC, non si riprova piu.
        internal static void NoMeter(bool said) { Store.SetPref(MeterAsk, said && Store.Pref(MeterAsk, "").Length == 0 ? "attesa" : "no"); }
        // Il permesso c'e: si accende la misura. L'ha accesa il si, quindi spegnendo torna com'era.
        internal static void Metered() { Store.SetPref("misura-fps", "si"); Store.SetPref(MeterAsk, null); var p = Store.Pref(Was + "misura-fps", "").Split('\t'); if (On && p.Length == 2) Store.SetPref(Was + "misura-fps", p[0] + "\tsi"); }

        // Quello che dice l'avviso della settimana.
        internal static string Say(Outcome o)
        {
            string s = o.Done.Count == 0 ? "" : o.Done.Count == 1 ? " Ho sistemato da sola: " + o.Done[0] + "." : " Ho sistemato da sola " + o.Done.Count + " cose."; return s + (o.Wait == 0 ? "" : o.Wait == 1 ? " Per un'altra serve la tua conferma: apri OkCapo." : " Per altre " + o.Wait + " serve la tua conferma: apri OkCapo.");
        }
    }

    public partial class MainUi
    {
        // Quello che il si accende, detto prima. Le stesse righe al primo avvio e a chi ha gia OkCapo.
        void PilotSays(Panel p)
        {
            var l = new List<string[]> { new[] { "\uE8FB", "Adesso", "Controllo il PC e sistemo le impostazioni che si possono annullare. Windows ti chiede una conferma: premi Sì. Programmi come WhatsApp e Spotify non partono più col PC: finché non li apri, non ti arrivano i loro messaggi." } };
            if (Profile.Gamer) l.Add(new[] { "\uE7FC", "Quando giochi", "Metto in silenzio gli altri programmi, chiudo quelli che non servono e alla fine li riapro, tranne i negozi di giochi e le app dello Store. Misuro gli FPS: serve un permesso di Windows che vale anche per gli altri programmi che apri tu." });
            l.Add(new[] { "\uE787", "Ogni settimana", "Mi accendo col PC, senza finestra. Quando non lo usi ricontrollo tutto e sistemo da sola." });
            l.Add(new[] { "\uE774", "Da internet", "Prendo da GitHub le versioni nuove di OkCapo" + (Profile.Gamer ? ", e dai negozi ufficiali le foto dei giochi" : "") + ". Chi mi manda i file vede il tuo indirizzo internet, come ogni sito." });
            l.Add(new[] { "\uE72E", "Mai da sola", "Non cancello file, non tolgo giochi e non tocco FiveM aperto, antitrucchi, antivirus e risoluzione." });
            foreach (var x in l) { var g = new Grid { Margin = Gap(0, 0, 0, 13) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var ic = Icon(x[0], 20, "Now"); ic.HorizontalAlignment = HorizontalAlignment.Left; ic.VerticalAlignment = VerticalAlignment.Top; ic.Margin = Gap(0, 3, 0, 0); g.Children.Add(ic); var s = new StackPanel(); s.Children.Add(T(x[1], 16, "Text", true)); s.Children.Add(T(x[2], 14.5, "OnBand", false)); Grid.SetColumn(s, 1); g.Children.Add(s); p.Children.Add(g); }
        }
        static readonly Tuple<string, string>[] Looks = { Tuple.Create("fps", "Più FPS"), Tuple.Create("medio", "Equilibrata"), Tuple.Create("bello", "Più bella"), Tuple.Create(Pilot.Mine, "Lascia la mia") };
        // Quattro pulsanti, uno solo acceso. Torna la scelta.
        Func<string> PilotLook(Panel p)
        {
            var l = T("La grafica dei giochi che so impostare", 15, "Text", true); l.Margin = Gap(0, 6, 0, 8); p.Children.Add(l); var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; p.Children.Add(new Border { BorderBrush = B("Line"), BorderThickness = Gap(1, 1, 1, 1), CornerRadius = new CornerRadius(4), Child = row, HorizontalAlignment = HorizontalAlignment.Left, Width = 420, Margin = Gap(0, 0, 0, 14) }); var all = new List<RadioButton>(); string pick = Pilot.Level_;
            foreach (var o in Looks) { var b = new RadioButton { Style = S("Segment"), GroupName = "pilota", Tag = o.Item1, Content = o.Item2, IsChecked = o.Item1 == pick }; AutomationProperties.SetName(b, "Grafica: " + o.Item2); all.Add(b); row.Children.Add(b); }
            return () => all.Where(b => b.IsChecked == true).Select(b => (string)b.Tag).FirstOrDefault() ?? "fps";
        }
        // Il primo avvio: una domanda, poi questa pagina.
        void PilotStep()
        {
            var p = WelcomeStep("Passo 2 di 2", "Ci penso io?", null); var said = new StackPanel { Margin = Gap(0, 20, 0, 0) }; p.Children.Add(said); PilotSays(said); var look = Profile.Gamer ? PilotLook(said) : () => Pilot.Mine;
            var yes = Btn("Sì, pensa a tutto tu", "Big", async () =>
            {
                string lv = look(); Profile.Wants = new HashSet<string>(Profile.Wants.Where(x => Profile.Gamer || x != "fps" && x != "comandi").Concat(Profile.Gamer ? new[] { "fps", "comandi", "avvio", "pubblicita" } : new[] { "avvio", "pubblicita" })); // quello che aveva gia scelto resta
                string problem = await Task.Run(() => { if (Profile.Gamer && Profile.Plays.Count == 0) Profile.Plays = new HashSet<string>(Game.All().Select(g => g.Id)); return Pilot.TurnOn(lv); });
                Guard.Wish = "vuole"; Profile.Finished = true; Store.Log("Profilo pronto"); StartCounting(); Inside(true); if (problem != null) Say(problem, false);
            });
            yes.IsDefault = true; var row = Side(yes, Btn("Scelgo io", "BigGhost", () => { Pilot.TurnOff(); Questions(1); }), Btn("Indietro", "Plain", () => Questions(0))); row.Margin = Gap(0, 18, 0, 0); p.Children.Add(row);
        }
        // A chi ha gia OkCapo si chiede una volta sola, quando apre la finestra.
        async Task MayPilot()
        {
            if (Pilot.Wish.Length > 0 || !Profile.Finished || asking != null || playing || ending || scanning || working || Turbo.Elsewhere) return; await PilotAsk();
        }
        async Task<bool> PilotAsk()
        {
            var p = new StackPanel { Width = 500 }; PilotSays(p); var look = Profile.Gamer ? PilotLook(p) : () => Pilot.Mine; p.Children.Add(T("Si spegne in Impostazioni. Quello che cambio si annulla in Cronologia.", 13.5, "Muted", false));
            if (!await Ask("Da oggi ci penso io?", p, "Sì, pensa a tutto tu", false, "No, lascia com'è")) { Pilot.TurnOff(); return false; }
            string lv = look(), problem = await Task.Run(() => Pilot.TurnOn(lv)); changed = true; if (problem != null) Say(problem, false); if (playing || ending || Turbo.Elsewhere) { if (problem == null) Say("Va bene. Comincio quando hai finito di giocare.", true); return true; } if (scanning) return true; var go = StartScan(); return true;
        }
        // Dopo il controllo con la finestra aperta: tutto insieme, con una sola conferma di Windows.
        async Task<List<PlanItem>> PilotList(ScanResult r)
        {
            return await Task.Run(() => { Pilot.Firm = r.Pc.Managed; if (Pilot.Firm) return new List<PlanItem>(); Pilot.Notice(); var l = r.Plan.Where(x => Pilot.May(x) && !Pilot.Held(x) && !Already(x)).ToList(); var m = Pilot.Meter(); if (m != null) l.Insert(0, m); return l; });
        }
        // Il riquadro in cima a "Il tuo PC".
        async void PilotCard(Panel top, int v)
        {
            try
            {
                if (!Pilot.On) return; var w = await Task.Run(() => new { Wait = Pilot.Waiting(), Did = Store.All().Select(k => k.Id).Distinct().Count(Pilot.Did.Contains) }); if (v != visit) return; var c = Card(top, "Ci penso io");
                bool firm = last != null && last.Pc.Managed, awake = Guard.Enabled, week = awake && Month.On && !firm; string how = firm ? "Questo PC lo gestisce una scuola o un'azienda: qui guardo soltanto, da sola non cambio niente." : !awake ? "Per ricontrollare ogni settimana devo accendermi col PC: si sceglie in Impostazioni." : !Month.On ? "Il controllo della settimana è spento: si accende in Impostazioni." : "Ricontrollo ogni settimana, quando non usi il PC.";
                Row(c, w.Did == 0 ? week ? "Sono accesa e controllo da sola" : "Pensa a tutto tu è acceso" : w.Did == 1 ? "Una cosa sistemata da sola" : w.Did + " cose sistemate da sola", how, Btn("Cosa ho fatto", "Ghost", () => Go("cronologia"))); WaitRow(c, w.Wait);
            }
            catch (Exception e) { Plain(e); }
        }
        void WaitRow(StackPanel c, List<PlanItem> wait)
        {
            if (wait.Count == 0) return; bool eyes = wait.Any(x => x.Mod != null && x.Mod.Id.StartsWith("schermo|")), win = wait.Any(x => x.Mod == null || x.Mod.Admin); string need = eyes && win ? ". Servono il Sì di Windows e la tua conferma sullo schermo." : eyes ? ". Devi guardare lo schermo e dirmi se si vede bene." : ". Manca solo il Sì di Windows."; Row(c, wait.Count == 1 ? "Una modifica pronta" : wait.Count + " modifiche pronte", string.Join(", ", wait.Take(4).Select(x => x.Title).ToArray()) + (wait.Count > 4 ? " e altre" : "") + need, Btn(wait.Count == 1 ? "Falla adesso" : "Falle adesso", "Primary", async () => { if (Busy()) return; await DoWait(wait); if (Here == "pc" || Here == "gioca") Go(Here); }));
        }
        // Le modifiche in attesa. Qui un altro no vale per sempre.
        async Task DoWait(List<PlanItem> wait)
        {
            await DoPlan(wait); if (denied) foreach (var x in wait.Where(x => !x.Done && x.Mod != null)) Mod.Mind(x.Mod.Id, Mod.Refused); if (wait.Any(x => x.Key == Pilot.MeterKey && !x.Done)) Pilot.NoMeter(false); Pilot.Clear();
        }
        // In "Gioca" si vede solo se c'e qualcosa che aspetta.
        async void PilotBand(Panel body, int v)
        {
            var box = new StackPanel(); body.Children.Add(box); try { if (!Pilot.On) return; var w = await Task.Run(() => Pilot.Waiting()); if (v == visit && w.Count > 0) WaitRow(Card(box, null), w); } catch (Exception e) { Plain(e); }
        }
    }
}
