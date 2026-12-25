using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OkCapoApp
{
    public enum Level { Waiting, Running, Ok, Info, Advice, Problem, Unknown }

    public class Finding
    {
        public string Check, Area, Title, Detail, Fix, FixText, Link, LinkText; public Level Level; public int Points; public string[] Steps;
        public Finding Do(string fix, string text) { Fix = fix; FixText = text; return this; }
        public Finding How(params string[] steps) { Steps = steps; return this; }
        public Finding Go(string link, string text) { Link = link; LinkText = text; return this; }
    }
    public class Check { public string Id, Area, Title; public Func<Pc, IEnumerable<Finding>> Run; }
    public class PlanItem { public string Title, Why, Check, Key; public bool Checked, Done; public Mod Mod; public CleanTarget Clean; public Action Act; public Game Game;
        // Quello che OkCapo puo fare da sola dopo il controllo: solo cose con la spunta e che si possono annullare. I file cancellati non tornano, quindi si chiedono sempre.
        public bool Alone() { return Checked && !Done && Act == null && Clean == null; }
    }

    public class ScanResult
    {
        public Pc Pc; public List<Finding> Findings; public Level[] States; public string[] Tips; public List<PlanItem> Plan; public int Score, Before = -1, Shown; public double Seconds; public string Word; public DateTime When;
        // Il voto conta solo cose misurate su questo PC che si possono sistemare senza spendere.
        // Gusti, pezzi di fascia bassa e cose non leggibili non tolgono punti.
        public void Rate()
        {
            Score = Math.Max(5, 100 - Findings.Sum(f => f.Points)); int bad = Findings.Count(f => f.Level == Level.Problem), blind = Findings.Count(f => f.Level == Level.Unknown);
            Word = Findings.Any(f => f.Level == Level.Problem && f.Points >= 25) ? "C'è un problema serio" : bad > 0 ? (Score < 75 ? "C'è da mettere mano" : bad == 1 ? "Bene, ma una cosa va sistemata" : "Alcune cose vanno sistemate") : blind >= 5 ? "Voto parziale: " + blind + " cose non si leggono" : Score >= 97 ? "Il tuo PC sta benissimo" : Score >= 85 ? "Il tuo PC sta bene" : Score >= 65 ? "Può andare meglio" : "Ha bisogno di una mano";
        }
    }

    public static partial class Scanner
    {
        public const long JunkLimit = 1L << 30; // sotto un giga di avanzi non vale la pena dirlo
        static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
        static Finding Make(Level l, int points, string title, string detail) { return new Finding { Level = l, Points = points, Title = title, Detail = detail }; }
        static Finding Ok(string t, string d) { return Make(Level.Ok, 0, t, d); }
        static Finding Info(string t, string d) { return Make(Level.Info, 0, t, d); }
        static Finding Advice(int p, string t, string d) { return Make(Level.Advice, p, t, d); }
        static Finding Bad(int p, string t, string d) { return Make(Level.Problem, p, t, d); }
        static Finding Unknown(string t, string d) { return Make(Level.Unknown, 0, t, d); }
        static string Gb(long b) { return b >= 1099511627776L ? (b / 1099511627776.0).ToString("0.#", It) + " TB" : (b / 1073741824.0).ToString("0", It) + " GB"; }
        static string Day(DateTime d) { return d.ToString("d MMMM yyyy", It); }
        static string N(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        static Check C(string area, string id, string title, Func<Pc, IEnumerable<Finding>> run) { return new Check { Id = id, Area = area, Title = title, Run = run }; }
        static Check One(string area, string id, string title, Func<Pc, Finding> run) { return C(area, id, title, pc => new[] { run(pc) }); }

        public static readonly List<Check> Checks = Build();
        static List<Check> Build()
        {
            const string H = "Componenti", W = "Windows", S = "Sicurezza", G = "Salute", R = "Rete", P = "Giochi", D = "Periferiche";
            var l = new List<Check>
            {
                One(H, "processore", "Processore", Processor), One(H, "memoria", "Memoria", Memory), One(H, "velocita-memoria", "Velocità della memoria", MemorySpeed), One(H, "canali", "Banchi di memoria", Channels),
                C(H, "scheda", "Scheda video", Cards), One(H, "slot", "Slot della scheda video", CardSlot), One(H, "finestra-video", "Dialogo tra processore e scheda video", BigWindow), One(H, "freno-processore", "Freni del processore", CpuHeld), One(H, "velocita-vera", "Velocità vera del processore", RealSpeed), One(H, "freno-piano", "Piano energetico del processore", PlanHeld), One(H, "scheda-spenta", "Scheda video spenta", Hidden), One(H, "driver-video", "Driver della scheda video", VideoDriver),
                One(H, "disco-windows", "Disco di Windows", SystemDisk), C(H, "salute-dischi", "Salute dei dischi", DiskHealth), One(H, "spazio", "Spazio libero", Space), One(H, "batteria", "Batteria", BatteryWear), One(H, "portatile", "Corrente e modalità", LaptopReady), One(H, "temperature", "Temperature", Heat), C(H, "dispositivi", "Dispositivi collegati", DeviceTrouble),
                One(W, "versione", "Versione di Windows", WindowsVersion), One(W, "aggiornamenti", "Aggiornamenti", Pending), One(W, "riavvio", "Riavvio in sospeso", RebootPending), One(W, "acceso", "Ultimo riavvio", Uptime), One(W, "trim", "Manutenzione del disco SSD", Trim),
                One(W, "avvio", "Programmi all'avvio", Startup), One(W, "pulizia", "File inutili", Junk), One(W, "pesanti", "Programmi pesanti", HeavyNow), One(W, "paging", "Memoria di riserva", PageFile), C(W, "trucchi", "Trucchi sbagliati", Oddities), One(W, "servizi", "Pezzi di Windows spenti", Services),
                One(S, "antivirus", "Antivirus", Antivirus), One(S, "firewall", "Firewall", Firewall), One(S, "uac", "Conferme di Windows", Uac), One(S, "avvio-protetto", "Avvio protetto", SecureBoot), One(S, "tpm", "Chip di sicurezza", TpmChip), One(S, "integrita", "Integrità della memoria", MemoryIntegrity),
                One(G, "spegnimenti", "Spegnimenti improvvisi", SuddenOff), One(G, "schermate-blu", "Schermate blu", BlueScreens), One(G, "blocchi-video", "Blocchi della scheda video", VideoHangs), C(G, "errori-pezzi", "Errori dei componenti", HardwareErrors), One(G, "errori-disco", "Errori dei dischi", DiskErrors), One(G, "programmi-bloccati", "Programmi che si chiudono da soli", AppCrashes),
                One(R, "collegamento", "Collegamento a internet", Link), One(R, "wifi", "Segnale Wi-Fi", Wifi), One(R, "router", "Risposta del router", Router), One(R, "vpn", "VPN", Vpn),
                One(P, "giochi", "Giochi installati", GamesFound), One(P, "giochi-disco", "Dove stanno i giochi", GameDisks), One(P, "giochi-fermi", "Giochi che non usi", Resting), C(P, "dopo-novita", "FPS dopo driver o Windows nuovi", Eras.Check),
                C(D, "schermi", "Fluidità degli schermi", Screens), One(D, "cavo-schermo", "Cavo dello schermo", ScreenCable), One(D, "tastiera", "Tastiera", KeyboardCheck)
            };
            // Quella di Chrome in sottofondo si propone solo dove serve, in Migliora.
            foreach (var m in Catalog.All().Where(x => x.Id != Fewer.Secret)) { string id = m.Id; l.Add(One(m.Group == "Prestazioni" ? P : m.Group == "Periferiche" ? D : W, "mod-" + id, m.Title, pc => Setting(pc, id))); }
            l.Add(One(D, "mouse", "Mouse", MouseCheck)); // per ultimo: intanto si ascolta quanto va, se la persona lo muove
            return l;
        }

        // Guarda soltanto: nessun controllo cambia qualcosa. Quattro alla volta; chi si blocca viene lasciato indietro.
        public static ScanResult Run(Action<int, Level, string> mark, CancellationToken token)
        {
            var clock = Stopwatch.StartNew(); var pc = new Pc(); int n = Checks.Count, next = -1; var found = new List<Finding>[n]; var states = new Level[n]; var tips = new string[n];
            ThreadStart work = () =>
            {
                for (int i; (i = Interlocked.Increment(ref next)) < n && !token.IsCancellationRequested;)
                {
                    var c = Checks[i]; if (mark != null) mark(i, Level.Running, c.Title); List<Finding> f;
                    try
                    {
                        var t = Task.Factory.StartNew(() => c.Run(pc).ToList(), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                        if (t.Wait(40000, token)) f = t.Result; else { t.ContinueWith(x => { var e = x.Exception; }, TaskContinuationOptions.OnlyOnFaulted); f = new List<Finding> { Unknown(c.Title, "Windows ci metteva troppo a rispondere.") }; }
                    }
                    catch (OperationCanceledException) { return; }
                    catch (AggregateException e) { var x = e.Flatten().InnerException; if (!(x is Friendly)) Store.Log("ERRORE " + c.Id + ": " + x.GetType().Name + ": " + x.Message + " " + x.StackTrace); f = new List<Finding> { Unknown(c.Title, x is Friendly ? x.Message : "Windows non mi ha fatto leggere questa cosa.") }; }
                    if (f.Count == 0) f.Add(Unknown(c.Title, "Nessuna risposta da Windows."));
                    foreach (var x in f) { x.Check = c.Id; x.Area = c.Area; }
                    found[i] = f; states[i] = Worst(f); var top = f.OrderByDescending(x => x.Level == Level.Unknown ? 0 : (int)x.Level).First(); tips[i] = top.Title + (string.IsNullOrEmpty(top.Detail) ? "" : ". " + Short(top.Detail)); if (mark != null) mark(i, states[i], tips[i]);
                }
            };
            var crew = Enumerable.Range(0, 4).Select(i => new Thread(work) { IsBackground = true }).ToList(); foreach (var t in crew) t.Start(); foreach (var t in crew) t.Join();
            if (token.IsCancellationRequested) return null;
            var r = new ScanResult { Pc = pc, Findings = found.SelectMany(x => x).ToList(), States = states, Tips = tips, Seconds = clock.Elapsed.TotalSeconds, When = DateTime.Now }; r.Plan = Plan(r); r.Rate();
            int old; if (int.TryParse(Store.Pref("voto", ""), out old)) r.Before = old; Store.SetPref("voto", r.Score.ToString(CultureInfo.InvariantCulture)); Month.Mark(Month.When, DateTime.Now); Store.Log("Controllo del PC: " + r.Score + " su 100"); return r;
        }
        public static Level Worst(IEnumerable<Finding> f) { var l = f.Where(x => x.Level != Level.Unknown).Select(x => x.Level).ToList(); return l.Count == 0 ? Level.Unknown : l.Max(); }
        static string Short(string s) { int i = s.IndexOf(". ", StringComparison.Ordinal); return i > 0 && i < 140 ? s.Substring(0, i + 1) : s.Length > 150 ? s.Substring(0, 147) + "…" : s; }

        // ---- il piano di "Fai tutto tu" --------------------------------------------------------------
        internal static List<PlanItem> Plan(ScanResult r)
        {
            var l = new List<PlanItem>(); var wants = Profile.Wants;
            foreach (var f in r.Findings.Where(f => f.Fix != null))
            {
                Mod m = null; try { m = Catalog.Find(f.Fix); } catch (Exception) { } if (m == null) continue;
                l.Add(new PlanItem { Title = m.Title, Why = m.Info, Check = f.Check, Mod = m, Checked = f.Fix != PlanBrake.Id && f.Fix != "mouse" && f.Level != Level.Info }); // la mira e un gusto: la spunta la mette la persona
            }
            try
            {
                foreach (var s in r.Pc.Startup.Where(s => s.Starts && s.Locked == null && !s.Guarded && (s.Missing || s.Advice != null) && (s.Hive == "HKCU" || Pilot.On && !r.Pc.Managed)))
                    l.Add(new PlanItem { Title = s.AsMod().Title, Why = s.Missing ? "Il programma non c'è più: è rimasto solo l'avanzo." : s.Advice, Check = null, Mod = s.AsMod(), Checked = (wants.Contains("avvio") || Pilot.On) && !Fewer.Leave(s) && !(Pilot.On && s.Half) }); // con FiveM Steam e Discord restano: alcuni server li vogliono
            }
            catch (Exception) { }
            try
            {
                var five = Profile.Plays.Contains("fivem") && wants.Contains("fps") && !FiveM.IsRunning ? FiveM.Graphics() : null;
                if (five != null && !five.IsOn()) l.Add(new PlanItem { Title = five.Title, Why = five.Info, Mod = five, Checked = false });
            }
            catch (Exception) { }
            // I giochi: quello che si puo preparare senza decidere al posto della persona. Mai con i giochi Riot, e la grafica resta una scelta sua.
            bool calm = r.Pc.Laptop || wants.Contains("silenzio"); var played = Game.Recent().Where(g => !g.IsRiot).Take(5).ToList();
            if (!Pilot.On) try { string wish = Store.Pref("livello|fivem", ""); /* con "Pensa a tutto tu" la grafica la segue Pilot.Games */ if (!Tune.Levels.Contains(wish)) wish = "fps"; /* se la persona ha scelto un altro livello, vale il suo */ foreach (var f in GameFile.For("fivem").Where(f => f.Writes)) { var m = f.At(wish).AsMod(); if (m != null && !m.IsOn() && l.All(x => x.Mod == null || x.Mod.Id != m.Id)) l.Add(new PlanItem { Title = m.Title, Why = m.Info + (FiveM.IsRunning ? " Prima chiudi FiveM." : ""), Mod = m, Checked = !FiveM.IsRunning }); } } catch (Exception) { }
            try { Drs.Together(() => { foreach (var g in played) try { var m = Drs.For(g); if (m != null && !m.IsOn()) l.Add(new PlanItem { Title = m.Title, Why = m.Info, Mod = m, Checked = !calm || Drs.Sheds(m) }); } catch (Exception) { } return 0; }); } catch (Exception) { }
            if (Force.Two) foreach (var g in played) try { var m = Force.Strong(g.Id, g.Title); if (m != null && !m.IsOn()) l.Add(new PlanItem { Title = m.Title, Why = m.Info, Mod = m, Checked = true }); } catch (Exception) { }
            if (!Permit.On && Profile.Gamer) l.Add(new PlanItem { Title = "Misura ogni partita da sola", Why = "Ti dice gli FPS veri e cosa li frena, senza chiedere conferma ogni volta. Dà al tuo utente un permesso di Windows: vale anche per gli altri programmi che apri tu. Si toglie quando vuoi da Mentre giochi.", Act = () => { Permit.Give(); Store.SetPref("misura-fps", "si"); }, Checked = false });
            foreach (var c in CleanTarget.All())
            {
                CleanResult m; if (!r.Pc.Junk.TryGetValue(c.Id, out m) || m.Bytes < (c.Suggested ? 200L : 1024L) * 1048576 || !c.Suggested && !wants.Contains("spazio") || c.BusyWith != null) continue;
                l.Add(new PlanItem { Title = c.Title + ": " + (m.Bytes / 1073741824.0).ToString("0.0", It) + " GB", Why = c.Info, Check = c.Suggested ? "pulizia" : null, Clean = c, Checked = c.Suggested });
            }
            // I giochi fermi: si propongono e basta. A toglierli e Steam, che chiede conferma per ognuno.
            try { foreach (var g in Still(r.Pc).Take(12)) { string id = g.Id.Substring(6); l.Add(new PlanItem { Title = "Togli " + g.Title + ": " + Gb(g.Size), Why = "L'ultima volta l'hai aperto il " + Since(g) + ".", Check = "giochi-fermi", Game = g, Act = () => { using (Process.Start(new ProcessStartInfo("steam://uninstall/" + id) { UseShellExecute = true })) { } }, Checked = false }); } } catch (Exception) { }
            // Quello che la persona ha tolto, o a cui ha detto di no, si propone ancora ma la spunta la mette lei.
            foreach (var x in l.Where(x => x.Mod != null && x.Checked)) { string no = Mod.Minded(x.Mod.Id); if (no.Length == 0) continue; x.Checked = false; x.Why = (no == Mod.Taken ? "L'avevi tolta tu: metti la spunta solo se la rivuoi. " : "L'altra volta hai detto di no: metti la spunta se hai cambiato idea. ") + x.Why; }
            return l;
        }

        // ---- componenti ------------------------------------------------------------------------------
        static Finding Processor(Pc pc) { if (pc.Cpu.Length == 0) return Unknown("Processore", "Windows non mi dice quale processore c'è."); return Ok(pc.Cpu, "Può fare " + pc.Threads + " lavori insieme."); }
        static Finding Memory(Pc pc)
        {
            int gb = pc.RamGb; if (gb <= 0) return Unknown("Memoria", "Windows non mi dice quanta memoria c'è.");
            string d = pc.Sticks.Count > 0 && !pc.Sticks[0].Soldered ? N(pc.Sticks.Count, "banco", "banchi") + (pc.Sticks[0].KindName.Length > 0 ? " " + pc.Sticks[0].KindName : "") + "." : "";
            if (gb >= 15) return Ok(gb + " GB di memoria", (d + (gb < 24 && Profile.Gamer ? " Bastano per quasi tutti i giochi." : " Sono abbastanza.")).Trim());
            if (gb >= 8) return Profile.Gamer ? Advice(0, gb + " GB di memoria sono pochi per i giochi recenti", "Chiudi browser e altri programmi prima di giocare. Se un giorno vuoi spendere qualcosa, passare a 16 GB è la spesa che si sente di più.").Go("pagina:mentre", "Vai a Mentre giochi") : Ok(gb + " GB di memoria", d + " Bastano per l'uso normale.");
            return Advice(0, "Solo " + gb + " GB di memoria", "Tieni aperti pochi programmi alla volta. Aggiungere memoria, se il PC lo permette, è la spesa che si sente di più.");
        }
        internal static Finding MemorySpeed(Pc pc) { return MemorySpeed(pc, pc.Sticks); }
        internal static Finding MemorySpeed(Pc pc, List<Stick> all)
        {
            var s = all.Where(x => x.Now > 0).ToList(); if (s.Count == 0) return Unknown("Velocità della memoria", "La scheda madre non la comunica a Windows.");
            int now = s.Min(x => x.Now), rated = s.All(x => x.Rated > 0) ? s.Min(x => x.Rated) : 0; string kit = rated > 0 ? "La memoria è venduta per " + rated + " e lavora a " + now + "." : "Lavora a " + now + ".";
            if (Bios.BadAt(now)) return Shaky(Bios.Bad(), Stick.Start(now, s[0].Kind) > 0, pc.Laptop); if (rated == 0) return Tamed(kit, now, 0) ?? BoxSays(pc, s, now);
            // Alcune schede madri dichiarano la meta esatta della velocita vera.
            if (now >= rated * 0.93 || now < (s[0].Kind == 34 ? 4000 : 2133) && Math.Abs(now * 2 - rated) <= rated * 0.04) { string t = Bios.LastTest(); return Ok("La memoria va alla sua velocità", kit + (t == null ? "" : " " + t)).Go(Bios.TestLink, "Provala"); }
            var tamed = Tamed(kit, now, rated); if (tamed != null) return tamed;
            if (pc.Laptop || !pc.KindSure || pc.AllInOne) return Info("La memoria va più piano di quanto potrebbe", kit + " Su questo tipo di PC spesso non si può cambiare.");
            if (pc.Cpu != null && pc.Cpu.IndexOf("Intel", StringComparison.Ordinal) >= 0 && s[0].Kind == 26 && now >= 2666) return Info("La memoria va più piano di quanto potrebbe", kit + " Con alcune schede madri è già il massimo permesso.");
            var f = Advice(s.Count > 2 ? 2 : 4, "La memoria va più piano di quanto potrebbe", kit + " Si sblocca con un'opzione del BIOS, il menu che si apre prima di Windows. Nei giochi è una delle cose gratis che si sentono di più." + (s.Count > 2 ? " Con quattro banchi una velocità più bassa può essere normale." : "")).How(Bios.Steps());
            return Safety.Uefi ? f.Go(Bios.Link, "Riavvia nel BIOS") : f;
        }
        static Finding Channels(Pc pc)
        {
            var s = pc.Sticks; if (s.Count == 0) return Unknown("Banchi di memoria", "La scheda madre non li comunica a Windows."); if (s[0].Soldered) return Ok("Memoria saldata", "È fissata sulla scheda: va bene così.");
            if (s.Count == 1 && pc.Cards.Count > 0 && pc.Cards.All(x => x.Integrated)) return Advice(0, "Un solo banco di memoria frena la grafica", "La tua scheda video usa la memoria del PC. Con due banchi uguali la legge molto più in fretta, e nei giochi è la spesa che si sente di più.").How("Prima di comprare controlla che ci sia uno spazio libero: in alcuni portatili la memoria è saldata, o c'è un posto solo. Lo dice la pagina del tuo modello, sul sito di chi l'ha costruito.", "Se c'è posto, prendi un banco uguale al tuo: stessa misura e stessa velocità." + (string.IsNullOrEmpty(s[0].Part) ? "" : " La sigla del tuo è " + s[0].Part.Trim() + "."), "Se non sai aprire il PC fallo fare in un negozio: ci vogliono pochi minuti.");
            if (s.Count == 1) return s[0].KindName == "DDR5" ? Info("Un solo banco di memoria", "Con due banchi uguali i giochi andrebbero un po' meglio. Non è un guasto.") : Advice(0, "Un solo banco di memoria", "Con due banchi uguali il processore legge più in fretta, e nei giochi si sente. Tienilo a mente se un giorno aggiungi memoria.");
            var keys = s.Select(x => x.Channel).ToList(); if (keys.All(k => k != null) && keys.Distinct().Count() > 1) return Ok("I banchi lavorano in coppia", "Sono messi negli spazi giusti.");
            if (keys.All(k => k != null) && keys.Distinct().Count() == 1 && !pc.Laptop) return Advice(0, "I banchi di memoria sembrano messi dallo stesso lato", "Così il processore ne legge uno alla volta, e nei giochi si sente. Il manuale della scheda madre indica i due spazi giusti, di solito il secondo e il quarto. Si spostano a PC spento e staccato dalla corrente.");
            return Info("Non so se i banchi lavorano in coppia", "Windows non lo dice con certezza. Il manuale della scheda madre indica i due spazi giusti, di solito il secondo e il quarto.");
        }
        static IEnumerable<Finding> Cards(Pc pc)
        {
            if (pc.Cards.Count == 0) yield return Unknown("Scheda video", "Windows non mi dice quale scheda video c'è.");
            foreach (var c in pc.Cards) yield return c.Basic ? Bad(12, c.Name + ": manca il driver giusto", "Sta usando quello base di Windows: i giochi andranno malissimo. Va installato quello del produttore.").Go(c.Page, "Pagina ufficiale") : Ok(c.Name, c.Integrated ? "È integrata nel processore." : c.Memory > 0 ? "Ha " + Gb(c.Memory) + " di memoria." : "Scheda video dedicata.");
        }
        // La scheda video montata nello slot sbagliato, o non spinta fino in fondo, va con poche corsie. Sui portatili e normale che siano meno.
        static Finding CardSlot(Pc pc)
        {
            var c = pc.Cards.FirstOrDefault(x => !x.Integrated && !x.Basic); if (c == null) return Info("Nessuna scheda video dedicata", "Qui non c'è uno slot da controllare."); int now, can; PciLink.Read(c.Device, out now, out can); return Lanes(c.Name, now, can, pc.Laptop);
        }
        internal static Finding Lanes(string card, int now, int says, bool laptop)
        {
            int can = PciLink.True(card, says); string j = PciLink.Judge(now, can); if (j.Length == 0) return Unknown("Slot della scheda video", "Windows non me lo dice.");
            string t = "Usa " + now + " corsie su " + can + "."; if (laptop) return Ok("Collegamento della scheda video", t + " Nei portatili lo decide chi li costruisce."); if (j == "pieno") return Ok("La scheda video è nello slot giusto", can < says ? "Usa tutte le sue " + can + " corsie: questo modello è fatto così." : t);
            if (j == "meta") return Info("La scheda video usa metà delle corsie", t + " Nei giochi cambia poco. Se la scheda madre ha uno slot più vicino al processore, quello è il migliore.");
            return Advice(6, "La scheda video è in uno slot lento", t + " Può costare molti FPS e dare scatti.").How(new[] { "A PC spento e staccato dalla corrente, guarda in quale slot è montata.", "Va nello slot lungo più vicino al processore, spinta fino in fondo.", "Se è già lì, toglila e rimettila bene. Se non l'hai mai fatto, fatti aiutare." });
        }
        // Resizable BAR: se il PC lo permette ed e spento, si accende nel BIOS.
        static Finding BigWindow(Pc pc)
        {
            const string name = "Dialogo tra processore e scheda video"; var c = pc.Cards.FirstOrDefault(x => !x.Integrated && !x.Basic); if (c == null || pc.Virtual) return Info("Nessuna scheda video dedicata", "Qui Resizable BAR non serve."); return WindowSays(name, Force.Window(c.Device, c.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0), Force.Fits(pc.Cpu, Force.CpuId, c.Name), pc.Laptop, Safety.Uefi, c.Name, OnlyFive(pc.Games));
        }
        internal static bool OnlyFive(ICollection<Game> l) { return l.Count > 0 && l.All(g => g.Id == "fivem" || (g.Title ?? "").StartsWith("Grand Theft Auto V", StringComparison.OrdinalIgnoreCase)); }
        internal static Finding WindowSays(string name, long size, bool fits, bool laptop, bool uefi, string card, bool onlyFive = false)
        {
            if (size <= 0) return Unknown(name, "Windows non me lo dice."); if (size > 300L << 20) return Ok("Processore e scheda video si parlano al meglio", "Resizable BAR è acceso.");
            if (!fits) return Info("Resizable BAR non è acceso", "Non risulta previsto per questo processore con questa scheda video: va bene così."); if (laptop || !uefi) return Info("Resizable BAR è spento", laptop ? "Nei portatili lo decide chi li costruisce. Di solito cambia poco." : "Per accenderlo il PC dovrebbe avviarsi in modo diverso, e si rischia che non parta più: lascialo così.");
            // Con NVIDIA vale solo per i giochi che il driver riconosce, e GTA V non e nell'elenco pubblicato: nvidia.com/en-us/geforce/news/geforce-rtx-30-series-resizable-bar-support
            if (onlyFive && card.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0) return Info("Resizable BAR è spento", "NVIDIA lo usa solo in alcuni giochi, e GTA V non è fra quelli che ha elencato: se giochi a FiveM non serve entrare nel BIOS per questo.");
            return Advice(card.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0 ? 6 : 2, "Resizable BAR è spento", card.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0 ? "Con le schede Intel Arc conta molto: senza, i giochi vanno più piano." : "Il processore vede la memoria della scheda video un pezzetto alla volta. Accenderlo dà qualche FPS in alcuni giochi, niente in altri.").How("Nel BIOS cerca “Above 4G Decoding” e mettilo su “Enabled”.", "Poi cerca “Re-Size BAR Support” e mettilo su “Auto” o “Enabled”.", "Se non trovi queste voci lascia tutto com'è: forse serve un BIOS più nuovo, e aggiornarlo non vale il rischio solo per questo.", "Se dopo il PC non mostra niente, spegnilo e rimetti le voci come prima.").Go(Bios.Link, "Riavvia nel BIOS");
        }
        // Si misura: un processore sano, con un lavoro solo, supera sempre la sua velocita di base.
        static Finding RealSpeed(Pc pc) { if (pc.Virtual) return Info("Velocità non misurata", "Questo è un PC virtuale."); double real = Force.Ghz(), rated = Force.Rated(); if (Force.Judge(real, rated, pc.Cpu).Length > 0) { Thread.Sleep(1500); real = Math.Max(real, Force.Ghz()); } var said = SpeedSays(real, rated, pc.Cpu, pc.Laptop); string held = said.Level == Level.Advice ? PlanBrake.Why() : null; return held == null ? said : Info(said.Title, "L'ho misurato. Il motivo è quasi certamente nel piano energetico: " + held + ". Guarda la voce “Piano energetico del processore”."); } // prima di dare un allarme si misura due volte
        internal static Finding SpeedSays(double real, double rated, string cpu, bool laptop)
        {
            string j = Force.Judge(real, rated, cpu); if (j == "?") return Unknown("Velocità vera del processore", "Non sono riuscito a misurarla."); string g = real.ToString("0.0", It), b = rated.ToString("0.0", It);
            if (j == "") return Ok("Il processore arriva a " + g + " GHz", "Misurati adesso con un lavoro vero. Di base ne ha " + b + ".");
            string first = laptop ? "Attacca la corrente e nelle impostazioni di Windows scegli “Prestazioni migliori”. Se il portatile ha un tasto o un programma per la modalità, togli “Silenzioso”." : "In Migliora accendi “Massime prestazioni quando è attaccato alla corrente”, poi ricontrolla.";
            return Advice(j == "piano" ? 6 : 5, j == "piano" ? "Il processore va più piano del dovuto" : "Il processore non accelera", "L'ho misurato: fa " + g + " GHz e di base ne ha " + b + ". " + (j == "piano" ? "Di solito è il caldo, la batteria o un limite acceso." : "Quando un gioco lo spinge dovrebbe superarla: l'accelerazione sembra spenta, e nei giochi si sente.")).How(first, "Chiudi i programmi pesanti e rifai il controllo: se stavano lavorando, la misura era falsa.", laptop ? "Se non cambia, pulisci ventole e prese d'aria." : "Se non cambia, nel BIOS cerca “Core Performance Boost” (AMD) o “Turbo Boost” (Intel): deve essere “Auto” o “Enabled”.");
        }
        // Windows annota quando la scheda madre taglia la velocita del processore: calore o alimentazione.
        static Finding CpuHeld(Pc pc)
        {
            double lim = Witness.Limit(); int days = Logs.Read("System", "*[System[Provider[@Name='Microsoft-Windows-Kernel-Processor-Power'] and (EventID=37) and " + Logs.Days(14) + "]]", 400).Select(e => e.When.Date).Distinct().Count();
            if (lim < 0.85) return Advice(5, "Il processore è tenuto a freno adesso", "Windows lo lascia arrivare al " + (lim * 100).ToString("0") + "% della sua velocità." + (pc.Laptop ? " Attacca la corrente e scegli “Prestazioni migliori”." : " Di solito è il caldo o il piano energetico."));
            if (days >= 3) return Advice(4, "Il processore viene rallentato spesso", "È successo in " + days + " giorni delle ultime due settimane. Di solito è il caldo" + (pc.Laptop ? " o un caricatore debole" : "") + ": pulisci ventole e prese d'aria.");
            return days > 0 ? Info("Il processore è stato rallentato", "In " + N(days, "giorno", "giorni") + " delle ultime due settimane. Se succede mentre giochi, controlla il calore.") : Ok("Il processore va a piena velocità", "Nelle ultime due settimane Windows non l'ha mai visto rallentare.");
        }
        static Finding VideoDriver(Pc pc)
        {
            var c = pc.Cards.Where(x => !x.Basic).OrderBy(x => x.Integrated).FirstOrDefault(); if (c == null) return Unknown("Driver della scheda video", "Non riesco a leggerlo."); int days = VideoDays(pc, 30).Count;
            if (days >= 2) return Advice(0, "Il driver video si è bloccato in " + days + " giorni diversi", "È successo nell'ultimo mese. Prova una versione diversa, anche una più vecchia: la più nuova non è sempre la migliore. Ora hai il " + c.Driver + ".").Go(c.Page, "Pagina ufficiale");
            var known = Faults.For(c.Vendor, c.Name, c.Driver, pc.Win11, pc.Build, pc.Ubr, DateTime.Today); if (known != null) return Advice(3, known[0], known[1]).Go(c.Page, "Pagina ufficiale");
            if (c.Months > 24) return Info("Il driver video è vecchio", c.Say + " Per le schede di qualche anno fa può essere l'ultimo che esiste.").Go(c.Page, "Pagina ufficiale"); if (c.Months < 0) return Ok("Driver video " + c.Driver, "La data non è leggibile. Se i giochi vanno bene, tienilo.");
            string hole = Holes.For(c.Vendor, c.Name, c.Driver); if (hole != null) return Advice(2, "Al driver video mancano correzioni di sicurezza", "Hai il " + c.Driver + (c.Date == null ? "" : " del " + Day(c.Date.Value)) + ". " + hole).Go(c.Page, "Pagina ufficiale");
            return c.Months > 12 ? Info("Driver video di più di un anno fa", c.Say) : c.Months > 6 ? Ok("Driver video " + c.Driver, "È di " + c.Months + " mesi fa. Se i giochi vanno bene, tienilo.") : Ok("Driver video recente", c.Say.Replace("È abbastanza recente.", "Se i giochi vanno bene, tienilo."));
        }
        // Portatile con un monitor attaccato: su molti una presa passa dalla scheda integrata e un'altra va diritta a quella potente.
        internal static Finding Outside(Pc pc)
        {
            if (pc.Remote) return Unknown("Cavo dello schermo", "Stai usando il PC da lontano: da qui non si vede."); var ext = pc.Screens.Where(s => !s.Internal && !s.Unreal && s.Luid != 0).ToList(); var inside = pc.Cards.Where(c => c.Integrated && c.Luid != 0).Select(c => c.Luid).ToList();
            var weak = ext.FirstOrDefault(s => inside.Contains(s.Luid)); if (weak == null || pc.Cards.All(c => c.Integrated)) return Ok("Cavo dello schermo", ext.Count == 0 ? "Usi lo schermo del portatile: qui non c'è niente da spostare." : "Il monitor esterno è collegato nel modo migliore.");
            return Info(weak.Name + " passa dalla scheda video integrata", "Su alcuni portatili un'altra presa va diritta alla scheda potente, e i giochi vanno un po' meglio.").How("Guarda se il portatile ha un'altra presa per lo schermo: HDMI, USB-C o DisplayPort.", "Sposta il cavo lì e rifai il controllo.", "Se dopo è uguale, sul tuo portatile è normale: rimettilo dove ti è più comodo.");
        }
        static Finding ScreenCable(Pc pc)
        {
            if (pc.Laptop) return Outside(pc);
            if (!pc.KindSure || pc.AllInOne) return Ok("Cavo dello schermo", "Su questo tipo di PC lo schermo è già collegato nel modo giusto."); if (pc.Remote) return Unknown("Cavo dello schermo", "Stai usando il PC da lontano: da qui non si vede.");
            if (pc.Cards.Count == 0 || pc.Cards.Count > 1 && pc.Cards.Any(c => c.Luid == 0)) return Unknown("Cavo dello schermo", "Windows non mi dice a quale scheda video è collegato."); var inside = pc.Cards.Where(c => c.Integrated && c.Luid != 0).Select(c => c.Luid).ToList(); if (pc.Cards.All(c => c.Integrated) || inside.Count == 0) return Ok("Cavo dello schermo", "C'è una sola scheda video: il cavo è per forza nel posto giusto.");
            var wrong = pc.Screens.Where(s => !s.Internal && !s.Unreal && inside.Contains(s.Luid)).ToList(); if (wrong.Count == 0) return Ok("Cavo dello schermo", "Gli schermi sono collegati alla scheda video, com'è giusto.");
            return Advice(wrong.Any(s => s.Primary) ? 8 : 2, wrong[0].Name + " sembra collegato alla scheda madre", "Così i giochi rischiano di non usare la scheda video. Se non l'hai fatto apposta, sposta il cavo.").How("Spegni il PC.", "Guarda dietro: il cavo dello schermo ora entra vicino alle prese USB.", "Spostalo nelle prese più in basso, messe in orizzontale: sono quelle della scheda video.", "Riaccendi e rifai il controllo.");
        }
        static IEnumerable<Finding> Screens(Pc pc)
        {
            if (pc.Remote) { yield return Unknown("Fluidità degli schermi", "Stai usando il PC da lontano: da qui non si vede."); yield break; }
            foreach (var s in pc.Screens)
            {
                string size = s.Width + "×" + s.Height + (s.LinkName.Length > 0 ? ", " + s.LinkName : "") + ".";
                string now = Displays.Nice(s.Hz) + " Hz", more = s.Name + " va a " + now + ", può arrivare a " + Displays.Nice(s.Best);
                if (!s.Slow) { var ok = Ok(s.Name + " a " + now, "È il massimo che offre a questa risoluzione. " + size); yield return s.Internal || s.Hz < 100 ? ok : ok.How("Queste voci stanno nel menu dello schermo: si apre con i tasti o la levetta sotto o dietro. OkCapo da qui non le può cambiare.", "Tempo di risposta (o Overdrive): scegli il livello veloce. Se dietro alle cose che si muovono vedi un alone chiaro, scendi di uno.", "Bassa latenza, o Low Input Lag: accesa, se c'è.", "Risparmio energetico e contrasto dinamico: spenti. Fanno cambiare la luce da sola mentre giochi."); }
                else if (s.Internal && Juice.State == 1) yield return Info(more, "Adesso il portatile sta risparmiando batteria. Attacca il caricatore e rifai il controllo: se resta così, da qui lo alzi con un tasto.").Go("ms-settings:display", "Apri Schermo");
                else yield return Advice(6, more, "I movimenti diventano più fluidi, si vede subito. La tua risoluzione resta com'è. Prima si prova per 15 secondi: se non va, torna da solo com'era.").Do("schermo|" + s.Key, "Prova");
            }
            var five = FiveMRate(pc.Screens); if (five != null) yield return Advice(5, five[0], five[1]);
        }
        // FiveM a schermo intero ha una sua frequenza, e puo restare a 60 anche su uno schermo veloce. Si dice e basta: la risoluzione non si tocca mai.
        static string[] FiveMRate(List<Screen> all)
        {
            try { int w, h, hz; if (all.Count == 0 || !FiveM.Whole(out w, out h, out hz)) return null; return RateSay(hz, Displays.BestAt(Displays.ForGame(all, "fivem").Device, w, h)); } catch (Exception) { return null; }
        }
        internal static string[] RateSay(int hz, int best)
        {
            if (hz <= 0 || best - hz <= 5) return null; return new[] { "FiveM a schermo intero va a " + Displays.Nice(hz) + " Hz, può arrivare a " + Displays.Nice(best), "Con la risoluzione che usi tu lo schermo ci arriva. Dentro FiveM apri Impostazioni, Grafica, Frequenza di aggiornamento e scegli la più alta. La risoluzione lasciala com'è." };
        }
        static Finding SystemDisk(Pc pc)
        {
            int n = Disk.NumberOf(Pc.SystemDrive); var d = pc.Disks.FirstOrDefault(x => x.Number == n); if (d == null || d.Ssd == null) return Unknown("Disco di Windows", "Non riesco a capire di che tipo è.");
            if (d.Bus == 12 || d.Bus == 13) return Info("Windows è su una memoria lenta", "È saldata sul portatile: è normale su quelli economici."); return d.Ssd.Value ? Ok("Windows è su un disco veloce", d.Name + ", " + Gb(d.Size) + (d.Bus == 17 ? ", NVMe." : ", SSD.")) : Advice(0, "Windows è su un disco lento", "È un disco meccanico. Passare a un SSD è la spesa che fa più differenza: il PC si accende e apre i programmi molto prima.");
        }
        static IEnumerable<Finding> DiskHealth(Pc pc)
        {
            foreach (var d in pc.Disks.Where(x => !x.Usb))
            {
                string save = "Copia subito foto, documenti e salvataggi su un altro disco. Poi fallo guardare o sostituiscilo.";
                if (d.Health == 2 || d.Smart && (d.Critical & 13) != 0) yield return Bad(25, d.Name + " sta per rompersi", "Lo segnala il disco stesso. " + save);
                else if (d.Health == 1) yield return Bad(15, d.Name + " segnala un problema", save);
                else if (d.Smart && d.Used >= 100) yield return Advice(5, d.Name + " è arrivato alla fine della vita prevista", "Può durare ancora, ma tieni una copia delle cose importanti.");
                else if (d.Smart) yield return Ok(d.Name + " non segnala problemi", "Consumato al " + d.Used + "%. Adesso è a " + d.Temp + " °C.");
                else if (d.Health == 0) yield return Ok(d.Name + " non segnala problemi", "Windows non ha ricevuto avvisi da questo disco.");
                else yield return Unknown(d.Name, "Questo disco non dice come sta.");
            }
        }
        static Finding Space(Pc pc)
        {
            var d = new DriveInfo(Pc.SystemDrive); long free = d.AvailableFreeSpace; double part = 100.0 * free / d.TotalSize; string t = Gb(free) + " liberi su " + Gb(d.TotalSize);
            if (free < 5L << 30) return Bad(12, "Il disco di Windows è pieno", t + ". Windows rischia di non aggiornarsi e di bloccarsi.").Go("pagina:pulizia", "Vai a Pulizia");
            if (free < 20L << 30 || part < 10 && free < 50L << 30) return Advice(5, "Il disco di Windows è quasi pieno", t + ".").Go("pagina:pulizia", "Vai a Pulizia"); return Ok("Spazio libero", t + ".");
        }
        static Finding BatteryWear(Pc pc)
        {
            if (!pc.Battery) return pc.Laptop ? Info("Batteria non trovata", "Windows non ne vede nessuna: è tolta, scollegata o non funziona più.") : Ok("Nessuna batteria", "È un PC fisso."); if (!pc.Laptop) return Ok("Batteria", "È un PC fisso con un gruppo di continuità."); var h = Battery.Health(); if (h.Count == 0) return Unknown("Batteria", "Questo portatile non dice quanto è consumata."); int w = h.Min();
            return w >= 100 ? Info("Batteria al 100%", "È nuova, oppure il produttore non comunica il consumo.") : w < 60 ? Advice(0, "La batteria tiene il " + w + "% di quando era nuova", "Dura molto meno. Se ti serve staccata dalla corrente, si può cambiare.") : Ok("Batteria al " + w + "% di quando era nuova", w < 80 ? "Un po' consumata, è normale col tempo." : "In buona forma.");
        }
        // Con due schede si dice quale delle due.
        internal static string Whose(IEnumerable<Card> cards, long luid, int many) { var c = many < 2 ? null : cards.FirstOrDefault(x => x.Luid == luid && luid != 0); return c == null ? "scheda video" : c.Integrated ? "scheda video integrata" : c.Name; }
        static Finding Heat(Pc pc)
        {
            var l = new List<string>(); string hot = null; var all = Gpu.Heats().Where(h => h.Temp >= 15 && h.Temp <= 125).ToList(); foreach (var h in all) { l.Add(Whose(pc.Cards, h.Luid, all.Count) + " " + h.Temp.ToString("0", It) + " °C"); if (h.Max >= 70 && h.Temp >= h.Max - 3) hot = "La scheda video è al limite"; }
            foreach (var d in pc.Disks.Where(d => d.Smart)) { l.Add("disco " + d.Temp + " °C"); if (d.Temp >= 75) hot = hot ?? "Il disco è molto caldo"; }
            if (l.Count == 0) return Unknown("Temperature", "Questo PC non le comunica a Windows."); string t = "Adesso: " + string.Join(", ", l.ToArray()) + ".";
            return hot != null ? Advice(4, hot, t + " Pulisci le prese d'aria dalla polvere e non coprirle. Se succede spesso, fallo vedere.") : Ok("Temperature normali adesso", t + (Guard.Enabled ? " Contano di più mentre giochi: il guardiano controlla anche allora la scheda video." : " Contano di più mentre giochi. Se vuoi, il guardiano (in Impostazioni) può tenere d'occhio la scheda video."));
        }
        static IEnumerable<Finding> DeviceTrouble(Pc pc)
        {
            var l = Devices.Troubles(); int shown = 0;
            foreach (var t in l)
            {
                string name = t.Name.Length > 0 ? t.Name : "un dispositivo senza nome";
                if (new[] { 22, 24, 21, 45, 46, 47, 54 }.Contains(t.Code)) continue; shown++;
                if (new[] { 28, 1, 18 }.Contains(t.Code)) yield return Advice(1, "Manca il driver di: " + name, "Se tutto funziona non è urgente. Di solito Windows ce l'ha tra gli aggiornamenti facoltativi.").How("Premi il pulsante qui sotto: si apre Windows Update.", "Apri Opzioni avanzate, poi Aggiornamenti facoltativi.", "Se alla voce Driver c'è qualcosa per questo pezzo, installalo.", "Se non c'è, il posto giusto è il sito di chi ha fatto il PC o la scheda madre.").Go("ms-settings:windowsupdate-optionalupdates", "Apri Windows Update");
                else if (new[] { 14, 38, 42, 44 }.Contains(t.Code)) yield return Info(name + " aspetta un riavvio", "Riavvia il PC quando ti fa comodo.");
                else if (t.Code == 43 && t.Bus.StartsWith("USB", StringComparison.Ordinal)) yield return Info("Un dispositivo USB non risponde", "Windows non riconosce qualcosa attaccato a una presa USB. Se ti manca un accessorio, staccalo e provane un'altra.");
                else if (new[] { 10, 31, 37, 39, 43 }.Contains(t.Code) && pc.Cards.Any(c => c.Name == t.Name)) yield return Bad(12, name + " non sta funzionando", "Windows l'ha fermata (codice " + t.Code + "). Reinstalla il driver dal sito ufficiale; se non basta, falla controllare.");
                else yield return Info(name + " segnala un problema", "È il codice " + t.Code + " di Windows. Se quel pezzo funziona, puoi lasciar stare.");
            }
            if (shown == 0) yield return Ok("Dispositivi collegati", "Tutti hanno il loro driver e rispondono.");
        }

        // ---- Windows -----------------------------------------------------------------------------------
        class Edition { public int Build; public string Name; public DateTime Home, Work; }
        static readonly List<Edition> Known = new List<Edition>
        {
            new Edition { Build = 22000, Name = "11 21H2", Home = new DateTime(2023, 10, 10), Work = new DateTime(2024, 10, 8) }, new Edition { Build = 22621, Name = "11 22H2", Home = new DateTime(2024, 10, 8), Work = new DateTime(2025, 10, 14) },
            new Edition { Build = 22631, Name = "11 23H2", Home = new DateTime(2025, 11, 11), Work = new DateTime(2026, 11, 10) }, new Edition { Build = 26100, Name = "11 24H2", Home = new DateTime(2026, 10, 13), Work = new DateTime(2027, 10, 12) },
            new Edition { Build = 26200, Name = "11 25H2", Home = new DateTime(2027, 10, 12), Work = new DateTime(2028, 10, 10) }, new Edition { Build = 28000, Name = "11 26H1", Home = new DateTime(2028, 3, 14), Work = new DateTime(2029, 3, 13) }, new Edition { Build = 26300, Name = "11 26H2", Home = new DateTime(2028, 10, 10), Work = new DateTime(2029, 10, 9) }
        };
        // Le versioni a lungo supporto (LTSC) hanno ognuna la sua scadenza.
        static Finding LongTerm(int build, bool iot, string go)
        {
            DateTime end; switch (build)
            {
                case 10240: end = new DateTime(2025, 10, 14); break; case 14393: end = new DateTime(2026, 10, 13); break; case 17763: end = new DateTime(2029, 1, 9); break;
                case 19044: end = iot ? new DateTime(2032, 1, 13) : new DateTime(2027, 1, 12); break; case 26100: end = iot ? new DateTime(2034, 10, 10) : new DateTime(2029, 10, 9); break;
                default: return Info("Windows a lungo supporto", "È una versione che non conosco: non so dirti fino a quando riceve protezioni.");
            }
            if (end < DateTime.Now) return Bad(12, "Questo Windows non riceve più protezioni", "Il suo periodo è finito il " + Day(end) + ". Va sostituito con una versione più nuova."); string t = "Riceve protezioni fino al " + Day(end) + ".";
            return end < DateTime.Now.AddDays(90) ? Advice(3, "Questo Windows sta per scadere", t + " Prepara il passaggio a una versione più nuova.").Go(go, "Apri Windows Update") : Ok("Windows a lungo supporto", t);
        }
        // Da quanti giorni non si installa un aggiornamento di Windows. -1 = non si sa.
        static int DaysWithoutFixes()
        {
            var l = new List<DateTime>(); foreach (var x in Wmi.Ask(@"\\.\root\cimv2", "SELECT InstalledOn FROM Win32_QuickFixEngineering", 12)) { DateTime d; if (DateTime.TryParse(x.Str("InstalledOn"), CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out d) && d.Year > 2015 && d <= DateTime.Now.AddDays(1)) l.Add(d); }
            return l.Count == 0 ? -1 : (int)(DateTime.Now - l.Max()).TotalDays;
        }
        static Finding WindowsVersion(Pc pc)
        {
            string id = pc.Edition; if (pc.Build == 0) return Unknown("Versione di Windows", "Non riesco a leggerla."); const string go = "ms-settings:windowsupdate"; if (Regex.IsMatch(id, "^(IoT)?EnterpriseS(N|K|Eval)?$")) return LongTerm(pc.Build, id.StartsWith("IoT", StringComparison.Ordinal), go);
            bool work = id.IndexOf("Enterprise", StringComparison.Ordinal) >= 0 || id.IndexOf("Education", StringComparison.Ordinal) >= 0 && !id.StartsWith("Professional", StringComparison.Ordinal);
            if (!pc.Win11)
            {
                if (pc.Build < 19045) return Bad(12, "Questa versione di Windows 10 non riceve più protezioni", "Aggiorna Windows prima di tutto il resto.").Go(go, "Apri Windows Update");
                int still = pc.Ubr > 6466 ? DaysWithoutFixes() : -1; if (still > 75) return Advice(6, "Windows 10 è rimasto indietro", "Non installa aggiornamenti da " + still + " giorni, e di solito ne arriva uno al mese. Guarda in Windows Update se c'è un errore.").Go(go, "Apri Windows Update");
                if (pc.Ubr > 6466) return DateTime.Now > new DateTime(2027, 10, 12) ? Bad(12, "Windows 10 non riceve più protezioni", "Il periodo in più è finito a ottobre 2027. Passa a Windows 11, se il PC lo permette.").Go(go, "Apri Windows Update") : Ok("Windows 10 con gli aggiornamenti estesi", "Può ricevere protezioni fino al 12 ottobre 2027. Prima di quella data conviene passare a Windows 11.");
                return Advice(8, "Windows 10: non risultano gli aggiornamenti estesi", "Dal 14 ottobre 2025 le protezioni arrivano solo a chi si iscrive al programma esteso. In Windows Update dovresti trovare l'invito a iscriverti, oppure il passaggio a Windows 11.").Go(go, "Apri Windows Update");
            }
            var k = Known.FirstOrDefault(x => x.Build == pc.Build); if (k == null) return Info("Windows 11, versione " + pc.Version, "È una versione che non conosco, forse più nuova di questa app."); var end = work ? k.Work : k.Home; string name = "Windows " + k.Name;
            if (DateTime.Now > end.AddDays(1)) return Bad(10, name + " non riceve più protezioni", "Per questa edizione gli aggiornamenti di sicurezza sono finiti il " + Day(end) + ". Passare alla versione nuova è gratis.").Go(go, "Apri Windows Update");
            if (Levels.Behind(pc.Build, pc.Ubr)) { string stuck = Levels.Stuck(pc.Build, pc.Ubr); return Advice(6, name + " è rimasto indietro", (stuck == null ? "Manca almeno l'aggiornamento di sicurezza di novembre 2026." : "L'ultimo aggiornamento di sicurezza che ha è di " + stuck + ", e ne esce uno al mese.") + " Se Windows dice che è tutto a posto, premi lo stesso “Controlla aggiornamenti”.").Go(go, "Apri Windows Update").How(Levels.Steps); }
            return end < DateTime.Now.AddDays(90) ? Advice(3, name + " sta per scadere", "Riceve protezioni fino al " + Day(end) + ". Conviene passare alla versione nuova, è gratis.").Go(go, "Apri Windows Update") : Ok(name, "Riceve protezioni fino al " + Day(end) + ".");
        }
        static Finding Pending(Pc pc) { return Waiting(Updates.Read(), pc.Build, pc.Ubr); }
        internal static Finding Waiting(Updates u, int build, int ubr)
        {
            if (u.Level == Level.Ok && Levels.Behind(build, ubr)) return Info("Windows non trova aggiornamenti, ma è indietro", "Dice che non c'è niente da installare, però gli ultimi non li ha. Guarda la voce “Versione di Windows”: lì c'è cosa fare.");
            return Make(u.Level, u.Level == Level.Problem ? 8 : u.Level == Level.Advice ? 4 : 0, u.Title, u.Detail).Go(u.Level == Level.Ok ? null : "pagina:novita", "Vedi quali");
        }
        static Finding RebootPending(Pc pc) { return Updates.RebootWaiting() ? Advice(2, "Windows aspetta un riavvio", "Un aggiornamento si completa solo riavviando. Scegli Riavvia, non Arresta.") : Ok("Nessun riavvio in sospeso", "Gli aggiornamenti installati sono completi."); }
        static Finding Uptime(Pc pc) { var t = Pc.Uptime; int d = (int)t.TotalDays; return d >= 14 ? Advice(1, "Il PC non si riavvia da " + d + " giorni", "Un riavvio ogni tanto risolve lentezze e piccoli blocchi. Usa Riavvia: Arresta a volte non basta.") : Ok("Ultimo riavvio: va bene", d == 0 ? "L'ultimo riavvio è di oggi o di ieri." : "L'ultimo riavvio è di " + N(d, "giorno", "giorni") + " fa."); }
        static Finding Trim(Pc pc)
        {
            if (!pc.Disks.Any(d => d.Ssd == true)) return Ok("Manutenzione del disco SSD", "Non ci sono dischi SSD: non serve."); int v = Reg.Int("HKLM", @"SYSTEM\CurrentControlSet\Control\FileSystem", "DisableDeleteNotification", 0);
            return v == 0 ? Ok("Manutenzione del disco SSD attiva", "Windows tiene il disco veloce da solo.") : Advice(3, "La manutenzione dell'SSD è spenta", "Qualcuno o qualche programma l'ha disattivata: col tempo il disco rallenta. Chiedi a chi ha sistemato il PC di riattivare il TRIM.");
        }
        static Finding Startup(Pc pc)
        {
            var l = pc.Startup.Where(s => s.Starts).ToList(); var can = l.Where(s => s.Locked == null && (s.Advice != null || s.Missing)).ToList(); int strange = l.Count(s => s.Locked == null); if (can.Count == 0 && strange > 0) return Info("Programmi all'avvio", N(strange, "programma che non conosco parte da solo", "programmi che non conosco partono da soli") + ". Se non li riconosci, guardali in Avvio.").Go("pagina:avvio", "Vai ad Avvio"); if (can.Count == 0) return Ok("Programmi all'avvio", l.Count == 0 ? "Non ho trovato programmi che partono da soli." : l.Count == 1 ? "Parte da solo un programma, e serve." : l.Count + " programmi partono da soli, e sono quelli che servono.");
            return (can.Count > 2 ? Advice(2, can.Count + " programmi partono da soli senza bisogno", "Sono: " + string.Join(", ", can.Take(5).Select(s => s.Title).ToArray()) + (can.Count > 5 ? " e altri." : ".") + " Spegnendoli il PC si accende prima.") : Info(N(can.Count, "programma parte da solo", "programmi partono da soli") + " senza bisogno", string.Join(", ", can.Select(s => s.Title).ToArray()) + ". Puoi spegnerli.")).Go("pagina:avvio", "Vai ad Avvio");
        }
        static Finding Junk(Pc pc)
        {
            long sum = 0; foreach (var c in CleanTarget.All()) { var m = c.Measure(); lock (pc.Junk) pc.Junk[c.Id] = m; if (c.Suggested) sum += m.Bytes; }
            return sum > JunkLimit ? Advice(sum > 10L << 30 ? 2 : 1, "Ci sono " + (sum / 1073741824.0).ToString("0.0", It) + " GB di file inutili", "Avanzi di programmi e rapporti di errore vecchi. Foto, video e documenti non c'entrano.").Go("pagina:pulizia", "Vai a Pulizia") : Ok("Pochi file inutili", "Non vale la pena di pulire adesso.");
        }
        static Finding HeavyNow(Pc pc)
        {
            var l = Busy.Now().Where(p => !Regex.IsMatch(p.Name, @"^(System|Registry|Memory Compression|OkCapo.*|dwm\.exe|MsMpEng\.exe|WmiPrvSE\.exe|svchost\.exe|csrss\.exe|audiodg\.exe|explorer\.exe|TiWorker\.exe|TrustedInstaller\.exe|SearchIndexer\.exe|CompatTelRunner\.exe|MpDefenderCoreService\.exe|lsass\.exe|services\.exe|Avast.*|AVG.*|asw.*|avp.*|bdservicehost.*|bdagent.*|ekrn.*|egui.*|mc.*shield.*|McAfee.*|Norton.*|nswscsvc.*|Sophos.*|MBAM.*|Malwarebytes.*|fshoster.*|vgc\.exe|vmmem.*)$", RegexOptions.IgnoreCase) && !((p.Cpu >= 15 || p.Ram >= 3L << 30) && Game.IsHome(Game.PathOf(p.Pid)))).ToList(); var cpu = l.Where(p => p.Cpu >= 15).OrderByDescending(p => p.Cpu).Take(3).ToList(); var ram = l.Where(p => p.Ram >= 3L << 30).OrderByDescending(p => p.Ram).Take(3).ToList();
            Func<string, string> nice = s => s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s.Substring(0, s.Length - 4) : s;
            if (cpu.Count > 0) return Info("Adesso lavora tanto: " + nice(cpu[0].Name), string.Join(", ", cpu.Select(p => nice(p.Name) + " usa il " + p.Cpu.ToString("0", It) + "% del processore").ToArray()) + ". Se lo conosci e non ti serve, chiudilo prima di giocare.").Go("pagina:mentre", "Vai a Mentre giochi");
            if (ram.Count > 0) return Info("Occupa molta memoria: " + nice(ram[0].Name), string.Join(", ", ram.Select(p => nice(p.Name) + " ne usa " + Gb(p.Ram)).ToArray()) + ".").Go("pagina:mentre", "Vai a Mentre giochi"); return Ok("Nessun programma esagera", "Ho guardato chi usa processore e memoria in questo momento.");
        }
        // Prima di ridare a Windows la memoria di riserva serve spazio sul suo disco.
        static bool RoomFor(Pc pc) { try { return new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).AvailableFreeSpace > Math.Max(10L, pc.RamGb) << 30; } catch (Exception) { return false; } }
        static Finding PageFile(Pc pc)
        {
            var c = Wmi.Ask(@"\\.\root\cimv2", "SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem", 8).FirstOrDefault(); if (c == null) return Unknown("Memoria di riserva", "Windows non lo dice."); if (c.Str("AutomaticManagedPagefile") == "True") return Ok("Memoria di riserva", "La gestisce Windows, com'è giusto.");
            var p = Wmi.Ask(@"\\.\root\cimv2", "SELECT AllocatedBaseSize FROM Win32_PageFileUsage", 8); var max = Wmi.Ask(@"\\.\root\cimv2", "SELECT MaximumSize FROM Win32_PageFileSetting", 8); if (p.Count > 0 && (p.Sum(x => x.Num("AllocatedBaseSize")) >= 2048 || max.Any(x => x.Num("MaximumSize") == 0) || max.Sum(x => x.Num("MaximumSize")) >= 2048)) return Info("Memoria di riserva impostata a mano", "Se l'hai scelto tu va bene. Se i giochi si chiudono da soli, rimettila automatica.");
            var steps = new[] { "Premi Start, scrivi “prestazioni” e apri “Modifica l'aspetto e le prestazioni di Windows”.", "Scheda Avanzate, poi Cambia nella parte Memoria virtuale.", "Metti la spunta su “Gestisci automaticamente”, premi OK e riavvia." };
            return (pc.RamGb <= 16 ? Advice(4, "La memoria di riserva è spenta o minuscola", "Quando la memoria finisce, giochi e programmi si chiudono di colpo. Conviene lasciarla gestire a Windows.") : Info("La memoria di riserva è spenta o minuscola", "Con tanta memoria di solito basta. Se qualcosa si chiude da solo, rimettila automatica.")).How(steps).Do(RoomFor(pc) ? Reserve.Id : null, "Rimettila automatica");
        }
        static Finding Services(Pc pc)
        {
            if (FiveM.Installed) { var gone = Watched.Off(); if (gone.Count > 0) return Advice(4, "Servizi spenti che i server FiveM possono controllare", "Sono spenti: " + string.Join(", ", gone.ToArray()) + ". Alcuni server non ti fanno entrare finché non li riaccendi.").How(new[] { "Premi Start, scrivi “servizi” e apri Servizi.", "Fai doppio clic su ognuno e metti Tipo di avvio su Automatico.", "Premi Applica, poi Avvia." }); }
            var names = new Dictionary<string, string> { { "wuauserv", "gli aggiornamenti di Windows" }, { "BITS", "gli scaricamenti di Windows" }, { "SysMain", "il caricamento anticipato dei programmi" }, { "mpssvc", "il firewall" }, { "EventLog", "il registro dei problemi" }, { "Winmgmt", "le informazioni sul PC" } };
            var off = names.Where(x => Reg.Int("HKLM", @"SYSTEM\CurrentControlSet\Services\" + x.Key, "Start", 3) == 4).ToList(); if (off.Count == 0) return Ok("Nessun pezzo importante è spento", "I servizi essenziali di Windows possono partire.");
            bool only = off.All(x => x.Key == "SysMain"); return only ? Info("Il caricamento anticipato dei programmi è spento", "L'ha spento qualcuno o un altro programma. Riaccenderlo aiuta soprattutto con i dischi lenti.") : Advice(off.All(x => x.Key == "wuauserv" || x.Key == "SysMain") ? 0 : 6, "Alcuni pezzi di Windows sono stati spenti", "Non funzionano: " + string.Join(", ", off.Select(x => x.Value).ToArray()) + ". Di solito li spegne un programma di “ottimizzazione”: conviene rimettere tutto com'era con quello.");
        }

        // ---- sicurezza ----------------------------------------------------------------------------------
        static Finding Antivirus(Pc pc)
        {
            int h = Safety.Health(4); var names = new List<string>(); try { names = Safety.Antivirus(); } catch (Exception) { } if (names.Count > 1) names.RemoveAll(n => n.IndexOf("Defender", StringComparison.OrdinalIgnoreCase) >= 0); string who = names.Count > 0 ? string.Join(", ", names.ToArray()) + "." : "";
            if (h == 0) return Ok("Antivirus attivo", names.Count > 1 ? "Windows dice che la protezione è attiva. Installati: " + who : who.Length > 0 ? "Ti protegge " + who : "Windows dice che è tutto a posto."); if (h < 0) return Unknown("Antivirus", "Windows non mi dice come sta."); if (h == 1) return Info("Windows non controlla l'antivirus", who);
            return Bad(h == 3 ? 6 : 15, h == 3 ? "L'antivirus è in pausa" : "L'antivirus ha bisogno di te", "Lo segnala Sicurezza di Windows: aprila e guarda cosa chiede. " + who).Go("windowsdefender:", "Apri Sicurezza");
        }
        static Finding Firewall(Pc pc) { int h = Safety.Health(1); return h == 0 ? Ok("Firewall attivo", "Blocca chi prova a entrare da internet.") : h < 0 || h == 1 ? Unknown("Firewall", "Windows non mi dice come sta.") : Bad(12, "Il firewall è spento o ha un problema", "Chi è nella stessa rete può raggiungere il tuo PC più facilmente. Riaccendilo.").Go("windowsdefender://network", "Apri Sicurezza"); }
        static Finding Uac(Pc pc)
        {
            const string k = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System"; int on = Reg.Int("HKLM", k, "EnableLUA", 1), ask = Reg.Int("HKLM", k, "ConsentPromptBehaviorAdmin", 5); if (on != 0 && ask != 0) return Ok("Windows chiede conferma", "Prima di una modifica importante devi dire Sì.");
            return Bad(on == 0 ? 10 : 6, "Windows non chiede più conferma", "Qualunque programma può cambiare il PC senza dirtelo.").How("Premi Start, scrivi “controllo account” e apri “Modifica le impostazioni di Controllo dell'account utente”.", "Porta la levetta sul secondo gradino dall'alto.", "Premi OK e riavvia.");
        }
        static Finding SecureBoot(Pc pc) { if (!Safety.Uefi) return Info("Avvio protetto non disponibile", "Questo PC si avvia nel modo vecchio, che non lo prevede. Non accenderlo dal BIOS: Windows potrebbe non partire più."); var s = Safety.SecureBoot(); return s == null ? Unknown("Avvio protetto", "Windows non mi dice se è acceso.") : s.Value ? Ok("Avvio protetto acceso", "Impedisce ai virus di partire prima di Windows. Lo chiedono anche alcuni giochi online.") : Info("Avvio protetto spento", "Non è un guasto. Alcuni giochi online, come VALORANT, lo pretendono: si accende dal BIOS, meglio con qualcuno di esperto accanto."); }
        static Finding TpmChip(Pc pc) { int t = Safety.TpmVersion(); return t == 2 ? Ok("Chip di sicurezza presente", "È il TPM 2.0, richiesto da Windows 11 e da alcuni giochi.") : t < 0 ? Unknown("Chip di sicurezza", "Windows non mi dice se c'è.") : Info(t == 1 ? "Chip di sicurezza vecchio" : "Chip di sicurezza assente o spento", "Serve per Windows 11 e per alcuni giochi online. Spesso c'è ma va acceso dal BIOS."); }
        static Finding MemoryIntegrity(Pc pc) { var m = Safety.MemoryIntegrity(); return m == null ? Unknown("Integrità della memoria", "Windows non mi dice se è accesa.") : m.Value ? Ok("Integrità della memoria accesa", "Protegge dai driver pericolosi." + (pc.Win11 ? " Da ottobre 2026 Windows 11 l'accende da solo." : "") + " Può costare qualche FPS dove frena il processore, ma è una protezione vera e alcuni giochi la pretendono.") : Info("Integrità della memoria spenta", "È una protezione in più contro i driver pericolosi. Se vuoi accenderla lo fai tu, da Sicurezza di Windows. OkCapo non la tocca.").Go("windowsdefender://coreisolation", "Apri Sicurezza"); }

        // ---- salute: quello che Windows ha annotato --------------------------------------------------------
        static string Memory1(string log, int days) { var s = Logs.Since(log); return s > DateTime.Now.AddDays(-days) ? " Il registro di Windows parte dal " + Day(s) + "." : ""; }
        static Finding SuddenOff(Pc pc)
        {
            var l = Logs.Read("System", "*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=41) and " + Logs.Days(90) + "]]", 200); Func<Event1, string, string> v = (e, n) => { string x; return e.Named.TryGetValue(n, out x) ? x : ""; };
            l = l.Where(e => v(e, "BugcheckCode") == "0" || v(e, "BugcheckCode") == "").ToList(); int held = l.Count(e => v(e, "LongPowerButtonPressDetected") == "true" || v(e, "PowerButtonTimestamp").Length > 1), n0 = l.Count; string from = Memory1("System", 90);
            if (n0 == 0) return Ok("Nessuno spegnimento improvviso", "Negli ultimi tre mesi il PC si è sempre spento bene." + from); string d = "L'ultima volta il " + Day(l.Max(e => e.When)) + ". Può essere la corrente, il pulsante tenuto premuto o un blocco: Windows non sa dire quale." + (held > 0 ? " In " + N(held, "caso risulta", "casi risulta") + " premuto il pulsante." : "") + from;
            string mem = l.Any(e => e.When > DateTime.Now.AddDays(-30)) ? Blame() : ""; if (mem.Length > 0) return Advice(3, "Il PC si è spento di colpo " + N(n0, "volta", "volte") + " in tre mesi", d + mem).Go(Bios.TestLink, "Prova la memoria");
            return n0 >= 4 && l.Any(e => e.When > DateTime.Now.AddDays(-30)) ? Advice(2, "Il PC si è spento di colpo " + n0 + " volte in tre mesi", d + " Se non sei stato tu, controlla cavo e presa.") : Info("Il PC si è spento di colpo " + N(n0, "volta", "volte") + " in tre mesi", d);
        }
        static Finding BlueScreens(Pc pc)
        {
            var l = Logs.Read("System", "*[System[Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and (EventID=1001) and " + Logs.Days(90) + "]]", 100).Select(e => e.When).ToList(); foreach (var e in Logs.Read("System", "*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=41) and " + Logs.Days(90) + "]]", 200)) { string x; if (e.Named.TryGetValue("BugcheckCode", out x) && x.Length > 0 && x != "0" && !l.Any(d => Math.Abs((d - e.When).TotalMinutes) < 30)) l.Add(e.When); } int month = l.Count(d => d > DateTime.Now.AddDays(-30)); string from = Memory1("System", 90);
            if (l.Count == 0) return Ok("Nessuna schermata di errore", "Negli ultimi tre mesi Windows non ne ha annotate." + from); string t = "L'ultima il " + Day(l.Max()) + "." + from;
            string mem = month > 0 ? Blame() : ""; if (month >= 2 && mem.Length > 0) return Bad(8, month + " schermate blu nell'ultimo mese", t + mem + " Se la prova va bene, pensa a un driver.").Go(Bios.TestLink, "Prova la memoria"); if (month >= 2) return Bad(8, month + " schermate blu nell'ultimo mese", t + " Succede per un driver o per un pezzo difettoso. Pensa a cosa hai installato o cambiato poco prima della prima.").Go("ms-settings:windowsupdate", "Apri Windows Update"); return month == 1 ? Advice(2, "Una schermata blu nell'ultimo mese", t + " Una sola può capitare. Se si ripete, va capita la causa.") : Info("Schermate blu in passato: " + l.Count, t + " Da più di un mese non succede.");
        }
        // I giorni in cui la scheda video si e bloccata, contati una volta sola.
        internal static List<DateTime> VideoDays(Pc pc, int days)
        {
            var l = Logs.Read("System", "*[System[(Provider[@Name='Display'] and EventID=4101 or Provider[@Name='nvlddmkm'] and (EventID=153 or EventID=13 or EventID=14)) and " + Logs.Days(days) + "]]", 300).Select(e => e.When).ToList(); var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "117", "141", "142", "1a8", "1b0", "1b8" };
            foreach (var e in Logs.Read("Application", "*[System[Provider[@Name='Windows Error Reporting'] and (EventID=1001) and " + Logs.Days(days) + "] and EventData[Data='LiveKernelEvent']]", 500).Where(e => e.Data.Count > 5 && codes.Contains(e.Data[5].Trim())).GroupBy(e => e.Data.Count > 19 && e.Data[19].Length > 0 ? e.Data[19] : e.When.Ticks.ToString())) l.Add(e.Min(x => x.When));
            return l.Select(d => d.Date).Distinct().OrderBy(d => d).ToList();
        }
        static string Shorter(string a, string b) { try { return Logs.Since(a) > Logs.Since(b) ? a : b; } catch (Exception) { return b; } } // il registro che ricorda meno
        static Finding VideoHangs(Pc pc)
        {
            var l = VideoDays(pc, 120); int now = l.Count(d => d > DateTime.Now.AddDays(-30)); string from = Memory1(Shorter("System", "Application"), 120); if (l.Count == 0) return Ok("La scheda video non risulta mai bloccata", "Ho guardato quello che Windows ha annotato, fino a quattro mesi fa. Uno schermo nero, però, a volte non lascia tracce." + from);
            string t = "L'ultima volta il " + Day(l.Max()) + "."; if (now >= 2) return Advice(4, "La scheda video si è bloccata in " + now + " giorni diversi", t + " Controlla temperatura e alimentazione, e prova un'altra versione del driver." + from).Go("pagina:novita", "Vedi il driver");
            return now == 1 ? Info("La scheda video si è bloccata una volta nell'ultimo mese", t + from) : Info("In passato la scheda video si è bloccata", "In " + N(l.Count, "giorno", "giorni diversi") + ". " + t + " Da più di un mese non succede." + from);
        }
        static Finding DiskErrors(Pc pc)
        {
            string when = Logs.Days(30); var grave = Logs.Read("System", "*[System[Provider[@Name='disk'] and (EventID=7 or EventID=52 or EventID=154) and " + when + "]]", 100); var file = Logs.Read("System", "*[System[(Provider[@Name='Ntfs'] or Provider[@Name='Microsoft-Windows-Ntfs']) and EventID=55 and " + when + "]]", 100);
            if (grave.Any(e => e.Id == 52)) return Bad(pc.Disks.Any(d => d.Health == 2) ? 0 : 25, "Un disco prevede di rompersi", "Windows l'ha annotato il " + Day(grave.First(e => e.Id == 52).When) + ". Copia subito le cose importanti da un'altra parte.");
            if (grave.Count > 0) return Advice(6, "Un disco ha dato errori di lettura", N(grave.Count, "volta", "volte") + " nell'ultimo mese. Può essere anche una chiavetta o un disco esterno. Per sicurezza tieni una copia delle cose importanti."); if (file.Count > 0) return Advice(4, "Windows ha trovato errori nei file del disco", "Di solito li ripara da solo al riavvio. Riavvia, e se torna fai controllare il disco.");
            var late = Logs.Read("System", "*[System[((Provider[@Name='stornvme'] or Provider[@Name='storahci']) and EventID=129 or Provider[@Name='disk'] and (EventID=11 or EventID=51 or EventID=153)) and " + when + "]]", 100);
            if (late.Count >= 3) return Advice(3, "Un disco ogni tanto non risponde", (late.Count >= 100 ? "Almeno " : "") + late.Count + " volte nell'ultimo mese. Può essere un cavo, una chiavetta o il disco stesso: tieni una copia delle cose importanti."); if (late.Count > 0) return Info("Un disco ha risposto in ritardo", N(late.Count, "volta", "volte") + " nell'ultimo mese, l'ultima il " + Day(late.Max(e => e.When)) + ". Da solo non è un guasto: tieni d'occhio se si ripete.");
            return Ok("Nessun errore dai dischi", "Nell'ultimo mese non risultano problemi." + Memory1("System", 30));
        }
        static Finding AppCrashes(Pc pc)
        {
            var l = Logs.Read("Application", "*[System[Provider[@Name='Application Error'] and (EventID=1000) and " + Logs.Days(30) + "]]", 500).Where(e => e.Data.Count > 0).GroupBy(e => e.Data[0].ToLowerInvariant()).Select(g => new { Name = g.First().Data[0], Count = g.Count() }).Where(x => x.Count >= 3).OrderByDescending(x => x.Count).ToList();
            if (l.Count == 0) return Ok("I programmi non si chiudono da soli", "Nell'ultimo mese nessuno l'ha fatto spesso." + Memory1("Application", 30)); bool guard = Regex.IsMatch(l[0].Name, "^(vgc|vgm|vgtray|EasyAntiCheat|BEService)", RegexOptions.IgnoreCase);
            return Info(l[0].Name + " si è chiuso da solo " + l[0].Count + " volte", "È successo nell'ultimo mese." + (guard ? " È la protezione di un gioco: se dà problemi reinstallala dal gioco, non toglierla." : " Aggiornalo o reinstallalo, se lo usi.") + (l.Count > 1 ? " Anche: " + string.Join(", ", l.Skip(1).Take(3).Select(x => x.Name + " (" + x.Count + ")").ToArray()) + "." : ""));
        }

        // ---- rete -----------------------------------------------------------------------------------------
        static Finding Link(Pc pc)
        {
            var n = Net.Current(); if (n == null) return Info("Nessun collegamento a internet", "Adesso il PC non è collegato."); string sp = Net.Speed(n.Bits);
            if (n.Kind == NetKind.Cable) { if (n.Bits > 0 && n.Bits <= 100000000 && Net.CanGigabit(n)) return Advice(4, "Il cavo di rete va a un decimo della velocità", "La scheda può fare 1 Gbps ma il collegamento è a " + sp + ". Di solito è il cavo rovinato o vecchio: provane uno Cat 5e o migliore."); return Ok("Sei collegato col cavo", "Velocità con il router: " + sp + ". Per giocare è il modo migliore."); }
            if (n.Kind == NetKind.Wifi) return Net.FreeCablePort() && Profile.Gamer ? Info("Sei collegato in Wi-Fi", "Questo PC ha anche la presa di rete. Se puoi tirare un cavo fino al router, i giochi online diventano più stabili.").Go("pagina:rete", "Vai a Rete") : Ok("Sei collegato in Wi-Fi", "Velocità con il router: " + sp + "."); return Ok("Sei collegato", n.KindName + ".");
        }
        static Finding Wifi(Pc pc)
        {
            var n = Net.Current(); var w = n != null && n.Kind == NetKind.Wifi ? WifiInfo.Read() : null; bool away = n == null, needed = away || n.Kind == NetKind.Wifi; Air air; try { air = Air.Look(n == null || n.Kind != NetKind.Wifi); } catch (Exception e) { Store.Log("Wi-Fi non guardato: " + e.Message); air = new Air(); }
            // Prima il guasto vero, se c'e: spiega anche il segnale basso e il collegamento che manca.
            var c = air.Judge(w); var say = Air.Say(c, pc.Laptop, w != null && w.Band == 2 ? air.Better(w.Mhz) : 0); if (say != null && (needed || c == Air.Case.Deaf || c == Air.Case.Broken)) return (needed ? Advice(c == Air.Case.Deaf ? 4 : 3, say[0], say[1]) : Info(say[0], say[1] + " Adesso usi un altro collegamento, quindi non ti toglie niente.")).Go("pagina:rete", "Vai a Rete");
            if (away) return Info("Segnale Wi-Fi", "Adesso il PC non è collegato."); if (n.Kind != NetKind.Wifi) return Ok("Il Wi-Fi non serve adesso", "Il PC usa un altro collegamento."); if (w == null || w.Dbm == 0) return Unknown("Segnale Wi-Fi", "Windows non me lo fa leggere."); string t = w.Say;
            if (w.Dbm < -75) return Advice(3, "Il segnale Wi-Fi è molto debole", t).Go("pagina:rete", "Vai a Rete"); return w.Dbm < -67 ? Advice(2, "Il segnale Wi-Fi è debole", t).Go("pagina:rete", "Vai a Rete") : w.Band == 2 && w.Links < 2 ? Info("Sei sulla rete Wi-Fi più lenta", t + " Se il router ha anche la rete 5 GHz, di solito è più veloce.").Go("pagina:rete", "Vai a Rete") : Ok("Segnale Wi-Fi buono", t);
        }
        static Finding Router(Pc pc)
        {
            var n = Net.Current(); if (n == null) return Info("Router non raggiungibile", "Adesso il PC non è collegato."); if (n.Kind == NetKind.Vpn) return Info("Risposta del router", "Con la VPN accesa la misura non dice niente di utile."); if (n.Gateway == null) return Unknown("Risposta del router", "Non trovo il router.");
            var s = Net.Series(n.Gateway, 12, 60, 128, CancellationToken.None); if (s.Good == 0) return Info("Il router non risponde al saluto", "Molti router sono impostati così: è normale. Per una prova completa usa la pagina Rete.").Go("pagina:rete", "Vai a Rete"); double limit = n.Kind == NetKind.Wifi ? 20 : 8;
            return s.Lost >= 2 || s.Median > limit ? Info("Il router risponde lentamente alla prova", "Ci mette in media " + s.Median.ToString("0.0", It) + " millisecondi" + (s.Lost > 0 ? " e " + s.Lost + " prove su " + s.Sent + " si sono perse" : "") + ". Da solo non vuol dire niente: molti router danno poca importanza a questi segnali. Fai la prova completa.").Go("pagina:rete", "Vai a Rete") : Ok("Il router risponde subito", "Ci mette " + (s.Median < 1 ? "meno di un millisecondo" : s.Median.ToString("0.0", It) + " millisecondi") + ".");
        }
        static Finding Vpn(Pc pc) { var n = Net.Current(); if (n == null) return Info("VPN", "Adesso il PC non è collegato."); if (n.Kind == NetKind.Other) return Info("Internet passa da una scheda virtuale", "Può essere una VPN o un programma per macchine virtuali."); return n.Kind == NetKind.Vpn ? Info("Hai una VPN accesa", "Il traffico fa un giro più lungo. Per giocare prova a spegnerla, se non ti serve per lavoro.") : Ok("Nessuna VPN accesa", "Il traffico va dritto a internet."); }

        // ---- giochi ----------------------------------------------------------------------------------------
        static Finding GamesFound(Pc pc) { var g = pc.Games; return g.Count == 0 ? Ok("Nessun gioco trovato", "Se ne hai uno che non vedo, aggiungilo nella pagina Gioca.") : Ok(g.Count == 1 ? "Un gioco installato" : g.Count + " giochi installati", string.Join(", ", g.Take(6).Select(x => x.Title).ToArray()) + (g.Count > 6 ? " e altri." : ".")); }
        // FiveM tiene li i file dei server: con pochi GB liberi li cancella e li riscarica, e il gioco si ferma.
        internal static string RoomSay(long free) { return free < 0 || free >= 15L << 30 ? null : "Restano " + Math.Max(0, free >> 30) + " GB liberi. FiveM salva lì i file dei server: tienine liberi almeno 15, in Libera spazio trovi cosa togliere."; }
        static string Room_(string folder) { try { return RoomSay(new DriveInfo(folder.Substring(0, 1)).AvailableFreeSpace); } catch (Exception) { return null; } }
        static Finding GameDisks(Pc pc)
        {
            var slow = new List<string>(); bool blind = false; var seen = new Dictionary<string, bool>(); foreach (var g in pc.Games.Where(g => !string.IsNullOrEmpty(g.Folder) && g.Folder.Length > 2 && g.Folder[1] == ':'))
            { string d = g.Folder.Substring(0, 2).ToUpperInvariant(); bool s; if (!seen.TryGetValue(d, out s)) { int n = Disk.NumberOf(d); var x = pc.Disks.FirstOrDefault(y => y.Number == n); seen[d] = s = x != null && x.Ssd == false; if (x == null || x.Ssd == null) blind = true; } if (s) slow.Add(g.Title); }
            if (pc.Games.Count == 0) return Ok("Dove stanno i giochi", "Non ci sono giochi da controllare.");
            // FiveM usa i file di GTA V, che possono stare su un altro disco: conta quello.
            string gta = pc.Games.Any(g => g.Id == "fivem") ? FiveM.Gta : null, tight = pc.Games.Any(g => g.Id == "fivem") ? Room_(Path.GetDirectoryName(FiveM.Exe)) : null;
            if (gta != null) { var x = pc.Disks.FirstOrDefault(y => y.Number == Disk.NumberOf(gta.Substring(0, 2))); if (x != null && x.Ssd == false) return Advice(4, "GTA V sta su un disco lento", "FiveM legge da lì strade e palazzi mentre giochi: su un disco lento compaiono in ritardo e il gioco può scattare. Se hai posto su un SSD, sposta lì GTA V dal programma con cui l'hai installato, poi apri FiveM: se non lo trova ti chiede dov'è."); }
            if (tight != null) return Advice(3, "Poco posto sul disco di FiveM", tight); if (slow.Count == 0 && blind) return Unknown("Dove stanno i giochi", "Di almeno un disco Windows non dice se è veloce o lento."); return slow.Count == 0 ? Ok("I giochi sono su dischi veloci", "Per i caricamenti è la cosa che conta di più.") : Info(N(slow.Count, "gioco è", "giochi sono") + " su un disco lento", string.Join(", ", slow.Take(5).ToArray()) + (slow.Count > 5 ? " e altri" : "") + ". Se hai posto su un SSD, spostarli accorcia i caricamenti.");
        }

        // Una voce del catalogo: proposta solo se per questo PC e per queste risposte ha senso. I gusti non tolgono punti.
        static Finding Setting(Pc pc, string id)
        {
            var m = Catalog.All().First(x => x.Id == id); string no = m.Unfit == null ? null : m.Unfit(pc); if (no != null) return Ok(m.Title, "Su questo PC non si può usare. " + no); if (m.IsOn()) return Ok(m.Title, "È già così.");
            string why = m.Suggest == null ? null : m.Suggest(pc); if (why == null) return Ok(m.Title, id == "energia" && Catalog.AlreadyFast() ? "Usi già un piano sempre al massimo." : "Adesso è spenta. Se vuoi la cambi in Migliora."); // Se Windows non ha mai scritto quel valore non si sa com'e di fabbrica: si propone, ma senza togliere punti.
            bool unset = m.Slots.All(s => s.Get() == null); return Advice(m.Group == "Prestazioni" && !unset ? 2 : 0, m.Title, why).Do(id, "Sistema");
        }
    }
}
