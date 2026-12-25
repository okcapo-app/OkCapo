using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OkCapoApp
{
    // "Abbassa i processi": un gesto solo. Dice quanti sono, chiude i programmi che non servono mentre si gioca e riconta solo quelli che ha chiuso lui.
    // Chi si puo chiudere adesso lo decide Sweep.Safe. Qui non si forza niente: nel dubbio un programma resta aperto.
    public static class Fewer
    {
        public const string Chrome = "Google Chrome", Secret = "chrome-sottofondo";
        // Questi si chiudono da soli, in quest'ordine. Gli altri solo dopo il si della persona, e Chrome per ultimo. Tutto il resto non si propone mai.
        internal static readonly string[] Green = { "Epic Games", "Riot Client", "Ubisoft Connect", "EA app", "Battle.net", "Adobe Creative Cloud", "Spotify" };
        internal static readonly string[] Yellow = { "WhatsApp", "Telegram", "Signal", "Microsoft Teams", "Discord", "Steam", Chrome };
        const string AskedKey = "chiudi-chiesto", ShutKey = "abbassati", PagesKey = "pagine-di-prima";
        static readonly CultureInfo In = CultureInfo.InvariantCulture, It = CultureInfo.GetCultureInfo("it-IT");

        // ---- punti che le prove sostituiscono: con dati finti non si guarda e non si chiude nessun programma vero
        internal static Func<Game, List<Crowd>> Crowds = g => Crowd.Now(g == null ? null : g.Pids());
        internal static Func<Dictionary<int, long>> Births = () => OkCapoApp.Busy.Photo().ToDictionary(x => (int)x.Key, x => x.Value.Born);
        internal static Func<List<HeavyApp>> Open = () => HeavyApp.Known.Where(a => a.IsRunning && Sweep.Shown(a)).ToList();
        internal static Func<HeavyApp, HashSet<int>> PidsOf = a => a.Pids();
        static readonly int Here = Process.GetCurrentProcess().SessionId; // solo i programmi di chi sta usando il PC, non quelli di un altro utente rimasto collegato
        // Hanno lo stesso nome ma non sono suoi: di un altro utente, o un browser aperto da un altro programma per conto suo. Non si contano.
        internal static Func<HeavyApp, HashSet<int>> Alien = a => { var l = new HashSet<int>(); var far = new HashSet<int>(); foreach (var n in a.Names) foreach (var p in Process.GetProcessesByName(n)) using (p) try { (p.SessionId == Here ? l : far).Add(p.Id); } catch (Exception) { } l.ExceptWith(a.Pids()); l.UnionWith(far); return l; };
        internal static Func<Game, List<HeavyApp>> Pick = g => Sweep.For(g);
        internal static Func<List<HeavyApp>, bool, Dictionary<string, string>, List<HeavyApp>> Safe = (l, asked, why) => Sweep.Safe(l, asked, why);
        internal static Func<HeavyApp, bool, bool> Shut = (a, back) => Sweep.Close(new[] { a }, back).Count > 0;
        internal static Func<int> Reopen = () => Sweep.Reopen();
        internal static Func<long> Free = () => { long all, free; Native.Memory(out all, out free); return free; };
        internal static Action<int> Wait = ms => Thread.Sleep(ms);
        internal static Func<DateTime> Boot = () => Raised.Start;
        internal static Func<Game, Game> Live = Running;
        internal static Func<bool> Following = () => Turbo.Elsewhere; // il guardiano sta seguendo una partita
        internal static Func<bool> HasFive = () => FiveM.Installed;
        internal static Func<List<StartupItem>> Boots = () => StartupItem.All();
        internal static Func<List<Mod>, Action<string>, Mod.Report> Halt = (l, now) => Mod.Many(l, false, now);
        internal static Func<string, int> Many = n => { int c = 0; foreach (var p in Process.GetProcessesByName(n)) using (p) try { if (p.SessionId == Here) c++; } catch (Exception) { } return c; };
        internal static Func<bool> Guarded = () => Guard.Enabled;
        // Chrome della persona e aperto? Quello di un altro utente, o usato di nascosto da un altro programma, non conta.
        static HeavyApp ChromeApp { get { return HeavyApp.Known.First(x => x.Title == Chrome); } }
        static bool ChromeOn { get { return PidsOf(ChromeApp).Count > 0; } }
        internal static Action GuardOn = () => { if (!Guard.Enabled) Guard.TurnOn(); };
        internal static Action<string> OpenPages = exe => { var w = Door.Way(exe); Door.Run(w[0], w[1]); }; // le parole giuste, anche con piu profili, le sa Door
        internal static Func<string> ChromeExe = FindChrome;

        // Un programma aperto, con dentro anche i pezzi che ha aperto lui.
        // Returns = OkCapo sa riaprirlo alla fine: i negozi di giochi e le app dello Store no.
        public class One
        {
            public string Title = "", Exe = ""; public HeavyApp App; public HashSet<int> Pids = new HashSet<int>(); public long Ram; public bool Green, Picked; public string Why; public int Count { get { return Pids.Count; } }
            public bool Returns { get { return App != null && App.Shop == null && App.Names.Length > 0 && Exe.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0; } }
        }
        // Quello che si vede prima di premere. All = tutti i processi. Checked = si e gia guardato chi serve adesso.
        public class Scene
        {
            public int All, Windows, Mine, Game; public List<One> Can = new List<One>(), Stay = new List<One>(); public List<Crowd> Crowd; public Game For; public bool Live, Asked, Checked, Guard, Auto; public DateTime When; // Guard = OkCapo resta acceso vicino all'orologio. Auto = li chiude anche quando il gioco si apre dalla sua icona
            public int Closable { get { return Can.Sum(x => x.Count); } }
        }
        // Com'e andata. Gone conta solo i processi che c'erano prima di chiudere e non ci sono piu: il totale balla da solo. Hand = quelli che riapre la persona. Blind = chiusi, ma l'elenco non si e piu riletto.
        public class Outcome
        {
            public int Before, After, Gone; public long Freed; public bool Blind, Played; public DateTime When = DateTime.Now; public List<string> Shut = new List<string>(), Stuck = new List<string>(), Back = new List<string>(), Hand = new List<string>(); public Dictionary<string, string> Why = new Dictionary<string, string>();
            public string Main { get { return Shut.Count == 0 ? (Stuck.Count > 0 ? "Non ho chiuso niente." : "Adesso non c'è niente da chiudere.") : Blind ? "Ho chiuso " + Names(Shut) + ", ma non riesco a ricontare i processi." : Gone == 0 ? "Ho chiuso " + Names(Shut) + ", ma " + (Shut.Count == 1 ? "i suoi" : "i loro") + " pezzi sono ancora aperti in sottofondo." : (Gone == 1 ? "Ne ho chiuso 1" : "Ne ho chiusi " + Gone) + (Weight.Length > 0 ? " e ho liberato " + Weight : "") + "."; } }
            public string Weight { get { return Freed < 50L << 20 ? "" : Freed >= 1L << 30 ? (Freed / 1073741824.0).ToString("0.0", It) + " GB" : (Freed >> 20) + " MB"; } }
            // Una riga per ogni cosa da sapere: chi resta e perche, chi non si e chiuso, chi e tornato.
            public List<string> Notes
            {
                get
                {
                    var l = new List<string>(); if (Why.Count > 0) l.Add(Staying(Why)); foreach (var x in Stuck) l.Add(x + " non si è chiuso: forse ti sta chiedendo qualcosa. L'ho lasciato aperto.");
                    foreach (var x in Back) l.Add(x + " si è riaperto da solo" + (Chats.Contains(x) ? ": succede quando arriva un messaggio." : ". Non insisto.")); return l;
                }
            }
            public string Text { get { return string.Join(" ", new[] { Main }.Concat(Notes).ToArray()); } }
        }
        static readonly string[] Chats = { "WhatsApp" }; // solo lui si riapre per un messaggio: lo sveglia Windows
        public static string Staying(Dictionary<string, string> why) { return (why.Count == 1 ? "Resta aperto: " : "Restano aperti: ") + string.Join("; ", why.Select(x => x.Key + ", " + x.Value).ToArray()) + "."; }
        internal static string Names(IList<string> l) { return l.Count < 2 ? string.Concat(l.ToArray()) : string.Join(", ", l.Take(l.Count - 1).ToArray()) + " e " + l[l.Count - 1]; }

        // La domanda si fa una volta sola. Chi aveva gia scelto cosa chiudere tiene le sue scelte.
        public static bool Asked { get { return Store.Pref(AskedKey, "") == "si"; } }
        public static bool Own { get { return Store.Pref("chiudi", null) != null; } }
        internal static Outcome Last; // l'ultima volta che si e premuto, finche OkCapo resta aperta
        // Il risultato da mostrare. Quando i programmi si sono riaperti, magari ci ha pensato il guardiano, quei numeri non sono piu veri e non si mostrano piu.
        public static Outcome Shown() { var r = Last; if (r != null && r.Shut.Count > 0 && Time(ShutKey) == DateTime.MinValue) Last = r = null; return r; }

        // Premuto di nuovo senza piu niente da chiudere: resta il risultato di prima, che e ancora vero. Chi non so riaprire si ricorda lo stesso.
        public static void Keep(Outcome r) { var old = Shown(); if (old != null && old.Shut.Count > 0) { if (r.Shut.Count == 0) return; foreach (var x in old.Hand) if (!r.Hand.Contains(x)) r.Hand.Add(x); } Last = r; }
        // Il gioco aperto adesso tra quelli che contano qui, o niente. FiveM viene prima: con lui Discord e Steam non si chiudono.
        static Game Running(Game chosen)
        {
            try { if (chosen == null || chosen.Source != "FiveM") { if (HasFive() && Game.PidsOf("fivem").Count > 0) return Five; if (chosen == null) return null; } return chosen.IsRunning ? chosen : null; } catch (Exception e) { Store.Log("Gioco aperto non letto: " + e.Message); return chosen; }
        }
        static Game Five { get { return new Game { Id = "fivem", Title = "FiveM", Source = "FiveM", Folder = FiveM.Installed ? Path.GetDirectoryName(FiveM.Exe) : null }; } }
        // Per quale gioco si prepara il PC. Senza un gioco scelto, se c'e FiveM vale FiveM.
        internal static Game Toward(Game chosen, out bool live) { var on = Live(chosen); live = on != null || Following(); return on ?? chosen ?? (HasFive() ? Five : null); }

        static bool Needs(HeavyApp a, Game g, out string why)
        {
            why = null; if (g == null) return false; if (Sweep.Spare(a.Title, a.Shop, g) || g.IsRiot && a.Shop == "Riot") why = "serve a " + g.Title; return why != null;
        }
        // I processi di un programma, presi dal conteggio per avere anche i figli: WhatsApp da solo ne apre sette.
        static One Of(HeavyApp a, List<Crowd> all)
        {
            var o = new One { Title = a.Title, App = a, Green = Green.Contains(a.Title) }; var own = PidsOf(a); var alien = a.Names.Length == 0 ? new HashSet<int>() : Alien(a);
            foreach (var c in all) if (!c.System && !c.Own && !c.Game)
                {
                    // Dentro un altro programma, per esempio quello che lo ha aperto, si prendono solo i pezzi suoi: se no si conterebbero due volte.
                    bool his = a.Names.Length == 0 ? c.Title == a.Title : a.Names.Contains(Path.GetFileNameWithoutExtension(c.Exe), StringComparer.OrdinalIgnoreCase); var l = c.Pids.Where(p => his ? !alien.Contains(p) : own.Contains(p)).ToList(); if (l.Count == 0) continue;
                    o.Pids.UnionWith(l); o.Ram += c.Ram * l.Count / c.Pids.Count; if (his && (o.Exe.Length == 0 || l.Any(own.Contains))) o.Exe = c.Exe;
                }
            return o;
        }
        // Un programma scelto a mano dalla persona. Qui si guarda soltanto: chi lo chiude davvero e Sweep.
        static HeavyApp Other(string title) { return new HeavyApp { Title = title, Names = new string[0], Shut = () => false }; }

        // Uno sguardo veloce: quanti sono, di chi, e quanti se ne possono chiudere. Non chiude e non cambia niente.
        public static Scene See(Game g, bool live)
        {
            var all = Crowds(g); bool asked = Asked, own = Own, guard = Guarded(); var picked = new HashSet<string>(Sweep.Picked);
            var s = new Scene { For = g, Live = live, Asked = asked, Guard = guard, Auto = asked && Sweep.On && Turbo.Auto && guard, When = DateTime.Now, Crowd = all, All = all.Sum(c => c.Count), Windows = all.Where(c => c.System).Sum(c => c.Count), Game = all.Where(c => c.Game).Sum(c => c.Count), Mine = all.Where(c => !c.System && !c.Game && !c.Own).Sum(c => c.Count) };
            foreach (var a in Open())
            {
                bool green = Green.Contains(a.Title), known = green || Yellow.Contains(a.Title), mine = picked.Contains(a.Title) && (asked || own); if (!known && !mine) continue; string why;
                var o = Of(a, all); if (o.Count == 0) continue; o.Picked = own ? picked.Contains(a.Title) : true;
                if (Needs(a, g, out why)) { o.Why = why; s.Stay.Add(o); continue; } if (a.Shop != null && all.Any(c => c.Playable && c.Pids.Any(o.Pids.Contains))) { o.Why = "ha un suo gioco aperto"; s.Stay.Add(o); continue; } if (a.Shop != null && live) { o.Why = "a gioco aperto i negozi non li tocco"; s.Stay.Add(o); continue; }
                // Con la domanda gia fatta contano le scelte. Con un gioco aperto non si chiede: solo quelli sicuri e quelli gia scelti.
                if (asked ? mine : live ? own ? mine : green : true) s.Can.Add(o); else { o.Why = live && !asked ? "te lo chiedo a gioco chiuso" : "non l'hai scelto"; s.Stay.Add(o); }
            }
            // Uno scelto a mano tempo fa puo essere diventato uno di quelli conosciuti: si conta una volta sola.
            if (asked || own) foreach (var c in all.Where(c => c.Closable && picked.Contains("altro:" + c.Title) && !s.Can.Concat(s.Stay).Any(o => o.Title == c.Title || o.Pids.Overlaps(c.Pids))).ToList()) s.Can.Add(new One { Title = c.Title, App = Other(c.Title), Pids = new HashSet<int>(c.Pids), Ram = c.Ram, Picked = true });
            s.Can = Order(s.Can, x => x.Title); return s;
        }
        // Chi serve proprio adesso: suona, parla, scarica. Ci vuole qualche secondo. Chi serve passa tra quelli che restano, con il motivo.
        public static Scene Check(Scene s)
        {
            var why = new Dictionary<string, string>(); var ok = s.Can.Count == 0 ? new List<HeavyApp>() : Safe(s.Can.Select(x => x.App).ToList(), true, why);
            // Elenchi nuovi, non quelli di prima: la pagina intanto li sta leggendo.
            var no = s.Can.Where(x => !ok.Contains(x.App)).ToList(); foreach (var o in no) { string w; o.Why = why.TryGetValue(o.Title, out w) ? w : "adesso serve"; } s.Stay = no.Concat(s.Stay).ToList(); s.Can = s.Can.Except(no).ToList(); s.Checked = true; s.When = DateTime.Now; return s;
        }
        static List<T> Order<T>(IEnumerable<T> l, Func<T, string> title) { return l.OrderBy(x => { string t = title(x); int i = Array.IndexOf(Green, t); return i >= 0 ? i : t == Chrome ? 1000 : 100 + (Array.IndexOf(Yellow, t) & 63); }).ToList(); }

        // Il si della persona. yes e no = i programmi con e senza la spunta. always = dalla prossima partita fa da solo.
        public static string Accept(IEnumerable<string> yes, IEnumerable<string> no, bool always)
        {
            // Riaprire lo promette la domanda: si accende anche senza "sempre". Chi aveva gia le sue scelte tiene anche questa.
            bool own = Own; var l = own ? Sweep.Picked.ToList() : Green.ToList(); foreach (var x in yes) if (!l.Contains(x)) l.Add(x); foreach (var x in no) l.Remove(x); Store.SetPref("chiudi", string.Join("|", l.ToArray()) + "|"); Store.SetPref(AskedKey, "si"); if (always || !own) Sweep.Again = true; if (!always) return null;
            if (!Turbo.Auto) Turbo.Auto = true; Sweep.On = true;
            try { GuardOn(); return null; } catch (Exception e) { Store.Log("Guardiano non acceso: " + e.Message); return "Quando apri il gioco dalla sua icona non riesco a farlo da solo: usa il pulsante Gioca."; }
        }

        // Chi si chiude per questo gioco, secondo le scelte della persona. Lo usa anche il pulsante Gioca. Uno per nome, anche se e scritto due volte.
        public static List<HeavyApp> For(Game g) { string w; return Order(Pick(g).Where(a => !Needs(a, g, out w)).GroupBy(a => a.Title).Select(x => x.First()), a => a.Title); }
        // Prima della domanda, a gioco aperto, solo quelli sicuri. A gioco aperto i negozi non si toccano mai, anche se la partita la segue il guardiano.
        static List<HeavyApp> Choose(Game g, bool live) { bool free = Asked || Own; var l = free ? For(g) : Open().Where(a => Green.Contains(a.Title)); return l.Where(a => a.Shop == null || free && !live).ToList(); }
        static void Mark(bool on) { try { Store.SetPref(ShutKey, on ? DateTime.Now.Ticks.ToString(In) : null); } catch (Exception e) { Store.Log("Elenco dei chiusi non salvato: " + e.Message); } }
        // Guarda chi serve, chiude, aspetta cinque secondi e riconta quelli che ha chiuso. Va lanciato lontano dalla finestra.
        public static Outcome Run(Game g, Action<string> now)
        {
            var r = new Outcome(); now("Guardo chi ti serve adesso: audio, chiamate, scaricamenti"); bool live = Live(g) != null || Following(); foreach (var a in Open()) { string w; if ((Green.Contains(a.Title) || Yellow.Contains(a.Title)) && Needs(a, g, out w)) r.Why[a.Title] = w; }
            var apps = Choose(g, live).Where(a => !r.Why.ContainsKey(a.Title)).ToList(); var ok = apps.Count == 0 ? apps : Order(Safe(apps, true, r.Why), a => a.Title); if (ok.Count == 0) { r.Before = r.After = Births().Count; return r; }
            var all = Crowds(g); var born = Births(); r.Before = born.Count; long free = Free(); var marks = new Dictionary<string, Dictionary<int, long>>(); foreach (var a in ok) { var o = Of(a, all); marks[a.Title] = o.Pids.Where(born.ContainsKey).ToDictionary(p => p, p => born[p]); if (!o.Returns) r.Hand.Add(a.Title); }
            // Un foglio rimasto da una partita di giorni fa non c'entra: se no a fine partita si aprirebbero programmi che nessuno ha chiuso adesso. Il segno si mette prima di chiudere: se intanto parte un gioco, il guardiano sa che l'elenco serve.
            if (!Waiting && !Following() && !Turbo.Mine) Sweep.Fresh(); Mark(true);
            foreach (var a in ok)
            {
                now("Chiudo " + a.Title); bool done = false; try { done = Close(a, true); } catch (Exception e) { Store.Log("Non si è chiuso " + a.Title + ": " + e.Message); }
                // Se nel frattempo l'ha chiuso la persona non e merito nostro, e non e nemmeno rimasto aperto.
                if (!done) { if (a.Names.Length == 0 || Open().Any(x => x.Title == a.Title)) r.Stuck.Add(a.Title); continue; } r.Shut.Add(a.Title); Mark(true);
            }
            r.Hand.RemoveAll(t => !r.Shut.Contains(t)); if (r.Shut.Count == 0) { if (!Due) Mark(false); } else { now("Riconto"); Wait(5000); }
            Dictionary<int, long> end; try { end = Births(); } catch (Exception e) { Store.Log("Processi non ricontati: " + e.Message); r.After = r.Before; r.Blind = true; return r; } r.After = end.Count; long b;
            var was = new Dictionary<int, long>(); foreach (var t in r.Shut) foreach (var x in marks[t]) was[x.Key] = x.Value; r.Gone = was.Count(x => !end.TryGetValue(x.Key, out b) || b != x.Value);
            // Tornato da solo: e di nuovo aperto, con un numero che prima non c'era. I browser hanno pezzi che vanno e vengono: per loro non si dice.
            foreach (var a in ok.Where(a => r.Shut.Contains(a.Title) && !a.Gentle && a.Names.Length > 0)) { var m = marks[a.Title]; if (PidsOf(a).Any(p => !m.ContainsKey(p) || end.TryGetValue(p, out b) && b != m[p])) r.Back.Add(a.Title); }
            r.Freed = Math.Max(0, Free() - free); if (r.Shut.Count > 0) Store.Log("Abbassa i processi: chiusi " + string.Join(", ", r.Shut.ToArray()) + ", processi in meno " + r.Gone + ", memoria " + (r.Freed >> 20) + " MB"); return r;
        }

        // ---- chiudere e riaprire: lo usano anche Gioca e il guardiano
        // Le pagine di Chrome si segnano prima di chiuderlo: se il PC si spegne a meta si possono riaprire.
        internal static bool Close(HeavyApp a, bool back)
        {
            bool pages = back && a.Title == Chrome; if (pages) try { Store.SetPref(PagesKey, DateTime.Now.Ticks.ToString(In)); } catch (Exception) { }
            bool done = Shut(a, back); if (pages && !done) try { Store.SetPref(PagesKey, null); } catch (Exception) { } return done;
        }
        public static List<string> Close(IEnumerable<HeavyApp> apps, bool back) { return apps.Where(a => Close(a, back)).Select(a => a.Title).ToList(); }
        static string ListPath { get { return Path.Combine(Store.Dir, "da-riaprire.txt"); } }
        static DateTime Time(string key) { long t; return long.TryParse(Store.Pref(key, ""), NumberStyles.None, In, out t) && t > 0 && t < DateTime.MaxValue.Ticks ? new DateTime(t) : DateTime.MinValue; }
        internal static bool Due { get { return File.Exists(ListPath); } } // c'e qualcosa da riaprire: anche chi ha fatto una domanda e si chiude dopo
        // Il pulsante ha chiuso qualcosa e non e ancora stato riaperto. Dopo un riavvio, o dopo mezza giornata, non vale piu.
        public static bool Waiting { get { var t = Time(ShutKey); return t > DateTime.MinValue && t <= DateTime.Now.AddMinutes(1) && DateTime.Now - t < TimeSpan.FromHours(12) && t >= Boot() && File.Exists(ListPath); } }
        // Il pulsante sta chiudendo proprio adesso, magari dalla finestra mentre chi lo chiede e il guardiano.
        static bool Just { get { var t = Time(ShutKey); var d = DateTime.Now - t; return d >= TimeSpan.Zero && d < TimeSpan.FromMinutes(1) && t >= Boot(); } }
        // Comincia una partita. true = c'e gia qualcosa chiuso dal pulsante: alla fine si riapre anche quello. Se la partita la segue gia il guardiano, il suo elenco non si tocca.
        public static bool Begin() { if (Waiting || Just) return true; if (Following()) return false; Sweep.Fresh(); Mark(false); return false; }
        // Riapre quello che OkCapo ha chiuso. hand = l'ha chiesto la persona. Quello che ha chiuso il pulsante torna sempre, anche a chi di solito non vuole: e quello che il pulsante promette.
        public static int Back(bool hand)
        {
            bool force = !Sweep.Again && (hand || Waiting); if (force) Sweep.Again = true; int n; try { n = Reopen(); } finally { if (force) Sweep.Again = false; } Mark(false); if (n > 0 && ChromeOn) Store.SetPref(PagesKey, null); if (n > 0 && hand) Store.Log("Riaperti con il pulsante: " + n); return n;
        }
        // Le pagine di Chrome rimaste chiuse, per esempio perche il PC si e spento a meta partita. Appena Chrome e aperto non serve piu.
        public static bool Pages
        {
            get
            {
                var t = Time(PagesKey); if (t == DateTime.MinValue) return false; bool old = t > DateTime.Now.AddMinutes(1) || DateTime.Now - t > TimeSpan.FromDays(3);
                if (Waiting || Following()) return false; if (old || ChromeOn) { try { Store.SetPref(PagesKey, null); } catch (Exception) { } return false; } return true;
            }
        }
        public static void PagesBack() { var exe = ChromeExe(); if (exe == null) throw new Friendly("Non trovo Chrome. Aprilo tu e premi insieme Ctrl, Maiusc e T: tornano le pagine di prima."); OpenPages(exe); Store.SetPref(PagesKey, null); }
        // Chrome si cerca dove lo mette lui: il percorso non si prende mai da un file che si puo cambiare.
        static string FindChrome()
        {
            var l = new List<string>(); foreach (var h in new[] { "HKLM", "HKCU" }) try { l.Add(Convert.ToString(Reg.Get(h, @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe", ""))); } catch (Exception) { }
            foreach (var f in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }) l.Add(Path.Combine(Environment.GetFolderPath(f), @"Google\Chrome\Application\chrome.exe"));
            return l.Select(x => x.Trim('"', ' ')).FirstOrDefault(x => x.EndsWith(@"\Google\Chrome\Application\chrome.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(x));
        }

        // ---- quelli che ripartono con Windows e non servono
        static readonly Regex Asks = new Regex(@"Discord|\bSteam", RegexOptions.IgnoreCase);
        internal static bool ForFive(StartupItem x) { return Asks.IsMatch(x.Title + " " + x.Id); } // con FiveM alcuni server li vogliono aperti: non si scelgono da soli
        // Questo con FiveM si lascia stare: si vede nell'elenco, senza la spunta.
        internal static bool Leave(StartupItem x) { return HasFive() && !x.Missing && ForFive(x); }
        // Un avanzo con il nome di una protezione, dell'audio o delle password non si propone: magari si sta solo aggiornando.
        internal static List<StartupItem> Starters() { return Boots().Where(x => x.Locked == null && x.Starts && (x.Advice != null || x.Missing) && !(x.Missing && StartupItem.Keep.IsMatch(x.Id + " " + x.Title))).ToList(); }

        // ---- Chrome acceso di nascosto: si propone di spegnerlo solo se succede davvero, per un minuto di fila
        const string ChromeRules = @"SOFTWARE\Policies\Google\Chrome", ChromeRule = "BackgroundModeEnabled"; internal static bool Hidden; static DateTime? alone; static DateTime seen; static int peeked; static bool peeking;
        // Ogni dieci secondi, a finestra aperta: legge solo quanti sono e se hanno finestre.
        public static void Peek()
        {
            int t = Environment.TickCount; if (Hidden || peeking || unchecked((uint)(t - peeked)) < 10000) return; peeked = t; peeking = true;
            Task.Run(() => { try { bool on = ChromeOn; Peek(on, on && ChromeWindows(), DateTime.Now); } catch (Exception) { } finally { peeking = false; } });
        }
        internal static Func<bool> ChromeWindows = () => Native.Windows(ChromeApp.Pids()).Count > 0;
        internal static void Peek(bool open, bool windows, DateTime at) { bool gap = at - seen > TimeSpan.FromSeconds(40); seen = at; if (!open || windows) { alone = null; return; } if (alone == null || gap) alone = at; if (at - alone.Value >= TimeSpan.FromSeconds(60)) Hidden = true; }
        // Regole di Chrome messe da un'azienda o da un altro programma: allora decide chi le ha messe. Se non si leggono, vale lo stesso.
        static bool Foreign(Mod m)
        {
            try { bool ours = m.Touched; foreach (var h in new[] { "HKLM", "HKCU" }) { if (Reg.SubKeys(h, ChromeRules).Length > 0) return true; if (Reg.Names(h, ChromeRules).Any(n => !(ours && h == "HKLM" && n.Equals(ChromeRule, StringComparison.OrdinalIgnoreCase)))) return true; } return false; } catch (Exception) { return true; }
        }
        internal static Mod ChromeMod()
        {
            var m = new Mod { Id = Secret, Group = "Meno processi", Title = "Chrome chiuso davvero", Info = "Quando chiudi Chrome si chiude davvero, e non resta acceso di nascosto. A Chrome chiuso non ti arrivano più gli avvisi delle sue estensioni.", Beware = "In Chrome comparirà “gestito dalla tua organizzazione”: è normale e sparisce se annulli." };
            m.Slots = new[] { Slot.Reg("HKLM", ChromeRules, ChromeRule, 0, 1, false) }; m.Unfit = pc => pc.Managed || Foreign(m) ? "Le regole di Chrome le decide chi gestisce questo PC." : null; m.Suggest = pc => Hidden ? "Chrome è rimasto aperto senza finestre per più di un minuto." : null; return m;
        }
        // La voce si vede solo dove serve, o se l'hai gia accesa: in tutti gli altri PC non compare.
        internal static bool Shows(Mod m, Pc pc) { return m.Id != Secret || m.Touched || Hidden && m.Unfit(pc) == null; }
        // Dopo averla accesa Chrome, senza finestre, deve sparire. Se resta si rimette com'era e si dice.
        internal static string Proven(Mod m)
        {
            Hidden = false; alone = null; for (int i = 0; i < 30; i++) { if (!ChromeOn) return null; if (ChromeWindows()) return null; Wait(1000); }
            try { m.Restore(); } catch (Exception e) { Store.Log("Chrome in sottofondo non rimesso: " + e.Message); return "Chrome è rimasto aperto lo stesso, quindi non serve. Annullala da Cronologia."; } return "Chrome è rimasto aperto lo stesso: non serviva, e ho rimesso com'era.";
        }

        // ---- le cose che si spengono solo nella loro pagina, e solo se sono davvero aperte
        internal class Tip { public string Id, Title, Info, Button, Target, Watch; }
        internal static Func<string> NvidiaApp = () => { try { var x = Convert.ToString(Reg.Get("HKLM", @"SOFTWARE\NVIDIA Corporation\Global\NvApp", "FullPath")).Trim('"', ' '); return Path.GetFileName(x).Equals("NVIDIA App.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(x) ? x : null; } catch (Exception) { return null; } };
        internal static Func<bool> NoPhone = () => Reg.Int("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Mobility", "HasPreviouslyPaired", 1) == 0; // se Windows non lo dice non si propone
        internal static Func<bool> Eleven = () => Native.Build >= 22000; // su Windows 10 c'e un interruttore al posto di “Mai”
        internal static List<Tip> Tips()
        {
            var l = new List<Tip>(); Func<int, string> n = c => c == 1 ? "1 processo" : c + " processi"; Func<string, string> page = app => "ms-settings:appsfeatures-app?" + app; string how = "Nella pagina che apro cerca “in background” e " + (Eleven() ? "scegli “Mai”." : "spegni l'interruttore.");
            if (Many("WhatsApp") + Many("WhatsApp.Root") > 0) l.Add(new Tip { Id = "whatsapp", Title = "WhatsApp si riapre da solo", Info = how + " Attento: a WhatsApp chiuso non ti arrivano più i messaggi sul PC.", Button = "Apri la pagina", Target = page("5319275A.WhatsAppDesktop_cv1g1gvanyjgm") });
            if (Many("PhoneExperienceHost") > 0 && NoPhone()) l.Add(new Tip { Id = "telefono", Title = "Collegamento al telefono è aperto", Info = "Non hai mai collegato un telefono a questo PC. " + how, Button = "Apri la pagina", Target = page("Microsoft.YourPhone_8wekyb3d8bbwe") });
            int nv = Many("NVIDIA Overlay"); if (nv > 0) { var app = NvidiaApp(); l.Add(new Tip { Id = "nvidia", Title = "Riquadro NVIDIA, quello di Alt+Z: " + n(nv), Info = "Se non registri le partite e non usi Alt+Z puoi spegnerlo: nell'app NVIDIA apri Impostazioni, Funzionalità, e spegni Overlay. Poi riconto da solo.", Button = app == null ? null : "Apri l'app NVIDIA", Target = app, Watch = "NVIDIA Overlay" }); } return l;
        }
    }
}
