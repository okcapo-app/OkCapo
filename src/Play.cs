using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace OkCapoApp
{
    // La pagina "Gioca": prepara il PC, segue la partita e dice com'e andata.
    public partial class MainUi
    {
        string gameId; bool playing, boosted, gameSeen, swept; int missed; Game current; DateTime began; DispatcherTimer watch, live; bool watching;
        Proof proof; FpsMeter meter; Brake brake; Witness witness; HashSet<int> gamePids = new HashSet<int>(); TextBlock liveText; int procBefore;
        static bool Measure { get { return Store.Pref("misura-fps", "") == "si"; } set { Store.SetPref("misura-fps", value ? "si" : null); } }
        // Ferma i servizi che non servono mentre si gioca. Se si misurano gia gli FPS il permesso e lo stesso, quindi parte acceso.
        static bool Napping { get { var x = Store.Pref("pausa-servizi", ""); return x == "si" || x == "" && Measure && !Permit.On; } set { Store.SetPref("pausa-servizi", value ? "si" : "no"); } }
        TextBlock thiefTitle, thiefInfo, brakeTitle, brakeInfo; int looks; bool guarded; List<string> thieves = new List<string>();
        static bool Quieter { get { return Store.Pref("silenzio-giochi", "si") == "si"; } set { Store.SetPref("silenzio-giochi", value ? "si" : "no"); } }
        // I controlli che cambiano davvero i giochi.
        static readonly string[] Levers = { "velocita-memoria", "canali", "slot", "finestra-video", "freno-processore", "velocita-vera", "schermi", "cavo-schermo", "driver-video", "temperature", "pesanti", "avvio", "giochi-disco", "mod-energia", "mod-finestra", "mod-modalita-gioco", "mod-registrazione" };

        // "Mentre giochi": quali programmi si chiudono, chi resta in silenzio, cosa si misura.
        async void Ready()
        {
            int v = visit; var p = NewPage("Mentre giochi", "Meno processi e meno programmi che disturbano il gioco. Quando esci tutto torna com'era.");
            var games = await Load(() => Game.All()); var open = await Load(() => HeavyApp.Known.Select(a => new { App = a, Mem = a.Memory() }).Where(x => x.Mem > 0).OrderByDescending(x => x.Mem).ToList()); if (v != visit) return;
            var game0 = games.FirstOrDefault(g => g.Id == gameId); var chosen = picks = new HashSet<string>(Sweep.Picked); var look = LowerPanel(p, v, game0);
            if (!playing && !Turbo.Elsewhere && game0 != null) { var just = Btn("Prepara il PC senza avviare il gioco", "Ghost", () => Prepare(game0, null, false, true)); just.HorizontalAlignment = HorizontalAlignment.Left; just.Margin = Gap(0, 0, 0, 30); p.Children.Add(just); }
            var many = Card(p, "Processi aperti"); var sum = Row(many, "Li guardo…", "Cerco quale programma ne apre di più.", null);
            var card = Card(p, "Programmi aperti da chiudere"); var lines = new Dictionary<HeavyApp, Line>();
            Row(card, "Chiudili anche se apro il gioco da solo", "Quando OkCapo si accorge del gioco chiude i programmi scelti qui sotto. Resta aperto chi sta suonando, è in chiamata, sta scaricando o è sul secondo schermo. Restano aperti anche i negozi di giochi e, con FiveM, Discord: alcuni server lo vogliono.",
                Toggle("Chiudili anche se apro il gioco da solo", Sweep.On && Turbo.Auto && Guard.Enabled, on => { if (!on) { Sweep.On = false; return null; } if (!Turbo.Auto) Turbo.Auto = true; if (!Guard.Enabled) Guard.Enable(); Sweep.On = true; return null; }, () => Sweep.On && Turbo.Auto && Guard.Enabled, on => on ? "Dalla prossima partita li chiudo da solo." : "Li chiudo solo quando avvii il gioco da OkCapo."));
            Row(card, "Riaprili quando esco", "Finita la partita riapro i programmi che ho chiuso io. I negozi di giochi e le app dello Store no.", Toggle("Riaprili quando esco", Sweep.Again, on => { Sweep.Again = on; return null; }, () => Sweep.Again, on => on ? "Alla fine della partita li riapro." : "Restano chiusi."));
            foreach (var o in open)
            {
                var app = o.App; if (Sweep.Spare(app.Title, app.Shop, game0)) { Row(card, app.Title, app.Shop == game0.Source ? "Serve a " + game0.Title + ": resta aperto." : "Resta aperto: alcuni server di FiveM lo vogliono per riconoscerti.", null); continue; }
                lines[app] = Row(card, app.Title, "Occupa circa " + Size(o.Mem) + " di memoria." + (app.Whole ? " Lo chiudo tutto intero: se stai scrivendo qualcosa, prima finisci. Con “Riaprili quando esco” tornano le stesse pagine, tranne quelle in incognito. Se cancella i dati quando lo chiudi, dovrai rientrare nei siti." : app.Single ? " Lo chiudo solo se ha una finestra sola. Salva prima quello che stai scrivendo, anche nelle pagine web. Le finestre in incognito poi non tornano." : app.Gentle ? " Chiudo tutte le sue finestre: salva prima quello che stai scrivendo, anche nelle pagine web." : " Se non si chiude da solo lo chiudo io: prima finisci chiamate, invii e scaricamenti."), Toggle("Chiudi " + app.Title, chosen.Contains(app.Title), on =>
                {
                    lock (chosen) { if (on) chosen.Add(app.Title); else chosen.Remove(app.Title); Store.SetPref("chiudi", string.Join("|", chosen.ToArray()) + "|"); } return null;
                }, () => { lock (chosen) return chosen.Contains(app.Title); }, on => app.Title + (on ? " verrà chiuso." : " resta aperto.")));
            }
            if (open.Count == 0) Row(card, Icon("\uE73E", 18, "Good"), "Niente da chiudere", "Nessuno dei programmi pesanti che conosco è aperto.", null); AtWork(v, card, lines); Count(v, many, sum, chosen, look);
            var mode = Card(p, "Mentre giochi");
            Row(mode, "Gli altri programmi in silenzio", "Restano aperti ma lasciano al gioco la velocità del processore. Non tocco chi sta suonando, le voci degli amici e i programmi di mouse e cuffie. Quando esci tornano normali.",
                Toggle("Gli altri programmi in silenzio", Quieter, on => { Quieter = on; return null; }, () => Quieter, on => on ? "Mentre giochi gli altri programmi stanno in silenzio." : "Gli altri programmi restano alla velocità normale."));
            Row(mode, "Parti da solo", "Il guardiano si accorge quando apri un gioco e prepara il PC anche se OkCapo è chiuso. Mette in silenzio il resto e non chiude niente, a meno che tu non lo scelga qui sopra.",
                Toggle("Parti da solo", Turbo.Auto && Guard.Enabled, on => { Turbo.Auto = on; if (on) { if (!Guard.Enabled) Guard.Enable(); else { Guard.Stop(); Guard.Start(); } } return null; }, () => Turbo.Auto && Guard.Enabled, on => on ? "Da adesso si accende da solo quando apri un gioco." : "Si accende solo quando lo dici tu."));
            Row(mode, "Misura gli FPS", "Conto le immagini vere del gioco e ti dico la media, i momenti peggiori e cosa lo frena. Non entro nel gioco. Windows ti chiede una conferma all'avvio. Se un gioco non vuole programmi di misura, tienilo spento.",
                Toggle("Misura gli FPS", Measure, on => { Measure = on; return null; }, () => Measure, on => on ? "Alla prossima partita misuro gli FPS." : "Non misuro gli FPS."));
            Row(mode, "Misura ogni partita da sola", "Windows ti chiede la conferma una volta sola, adesso, poi mai più. Chiedo solo il permesso di vedere quale programma disegna immagini e quando: niente file, niente password. Vale anche per gli altri programmi che apri tu. Con “Parti da solo” misuro anche a finestra chiusa. Se lo spegni, Windows torna com'era.",
                Toggle("Misura ogni partita da sola", Permit.On, on => { if (on) { Permit.Give(); Measure = true; } else Permit.Take(); Win.Dispatcher.BeginInvoke(new Action(() => { if (Here == "mentre") Go("mentre"); })); return null; }, () => Permit.On, on => on ? "Fatto: da adesso misuro ogni partita senza chiedere niente." : "Fatto: il permesso è stato tolto. La misura torna a chiedere la conferma."));
            WireRow(mode);
            Row(mode, "Servizi in pausa", "Ferma i programmi che cercano aggiornamenti e altri servizi inutili mentre giochi. Ripartono quando esci. Quelli che i server FiveM controllano restano sempre accesi. Serve la conferma di Windows quando avvii il gioco.",
                Toggle("Servizi in pausa", Napping, on => { Napping = on; return null; }, () => Napping, on => on ? "Dalla prossima partita alcuni servizi vanno in pausa." : "I servizi restano accesi."));

            Power(p); LowerTips(p, v);
        }
        // Quanti processi ci sono e chi li apre. Quelli che non servono si possono far chiudere quando parte il gioco.
        async void Count(int v, Panel card, Line sum, HashSet<string> chosen, Task<Fewer.Scene> look)
        {
            var scene = await look; if (v != visit) return; if (scene == null) { sum.Title.Text = "Non riesco a contarli"; sum.Info.Text = ""; return; } var all = scene.Crowd; var rest = all.Where(c => !c.System && !c.Game && !c.Own).ToList();
            sum.Title.Text = "Chi li apre"; sum.Info.Text = "Ogni processo ha il nome del programma che lo ha aperto davvero. Quelli di Windows non li tocco: servono al PC, e alcuni li guardano i server FiveM.";
            long ram, free; Native.Memory(out ram, out free); var eat = rest.OrderByDescending(c => c.Ram).Take(3).ToList(); bool tight = free < Math.Max(3L << 30, Math.Min(5L << 30, ram / 4));
            Row(card, tight ? "Poca memoria libera: " + Size(free) : "Memoria libera: " + Size(free), "Su " + Size(ram) + "." + (tight ? " Se il gioco ne vuole di più, Windows usa il disco e senti gli scatti." : " Per giocare va bene.") + (eat.Count > 0 ? " Ne usano di più: " + string.Join(", ", eat.Select(c => c.Title + " " + Size(c.Ram)).ToArray()) + "." : ""), null);
            var known = new HashSet<string>(HeavyApp.Known.SelectMany(h => h.Names), StringComparer.OrdinalIgnoreCase);
            foreach (var c in rest.Where(c => c.Count >= 3 || c.Closable).Take(9))
            {
                var x = c; string file = System.IO.Path.GetFileNameWithoutExtension(x.Exe), key = "altro:" + x.Title, n = (x.Count == 1 ? "1 processo" : x.Count + " processi") + ", " + Size(x.Ram) + ".";
                if (known.Contains(file)) { var o = scene.Can.Concat(scene.Stay).FirstOrDefault(y => x.Pids.Any(y.Pids.Contains)); Row(card, o == null ? x.Title : o.Title, n + (o != null && o.Why != null && o.Why != "non l'hai scelto" ? " Resta aperto: " + o.Why + "." : o != null && o.Why == null && scene.Asked ? " È tra quelli che chiudo." : " Se vuoi, sceglilo qui sotto tra i programmi da chiudere."), null); continue; }
                if (x.Web) { Row(card, x.Title, n + " Sono pezzi di altri programmi: si chiudono con loro.", null); continue; }
                if (x.Playable) { Row(card, x.Title, n + " Dentro c'è un gioco aperto o una protezione: non lo tocco.", null); continue; } if (!x.Closable) { Row(card, x.Title, n + (x.Title == "Claude" || x.Title == "Lavori di altri programmi" ? " Sono lavori avviati da altri programmi: se puoi, falli finire prima di giocare." : x.Busy ? " Potrebbe avere lavori in corso: se non ti serve mentre giochi, chiudilo tu." : x.Title.StartsWith("nv", StringComparison.OrdinalIgnoreCase) || x.Title.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase) ? " Una parte è il riquadro di NVIDIA nel gioco: se non lo usi, spegnilo nell'app NVIDIA." : x.Service ? " Lo gestisce Windows: si apre e si chiude da solo." : " Serve al PC: resta aperto."), null); continue; }
                Row(card, x.Title, n + " Se lo scegli lo chiudo quando avvii il gioco.", Toggle("Chiudi " + x.Title, chosen.Contains(key), on => { lock (chosen) { if (on) chosen.Add(key); else chosen.Remove(key); Store.SetPref("chiudi", string.Join("|", chosen.ToArray()) + "|"); } return null; }, () => { lock (chosen) return chosen.Contains(key); }, on => x.Title + (on ? " verrà chiuso." : " resta aperto.")));
            }
        }
        // Chi sta usando davvero il processore adesso: si guarda per un secondo e mezzo a pagina gia aperta.
        static readonly System.Text.RegularExpressions.Regex System_ = new System.Text.RegularExpressions.Regex(@"^(System|Registry|Memory Compression|Secure System|OkCapo.*|dwm|MsMpEng|MpDefenderCoreService|WmiPrvSE|svchost|csrss|audiodg|explorer|lsass|services|TiWorker|TrustedInstaller|SearchIndexer|CompatTelRunner|vgc|vmmem.*|conhost|RuntimeBroker|fontdrvhost|winlogon|smss|wininit|spoolsv|sihost|taskhostw|ctfmon|nv.*|amd.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        async void AtWork(int v, Panel card, Dictionary<HeavyApp, Line> lines)
        {
            List<OkCapoApp.Busy.Program> all; try { all = await Load(() => OkCapoApp.Busy.Now()); } catch (Exception e) { Plain(e); return; } if (v != visit) return; Func<string, string> bare = n => n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n.Substring(0, n.Length - 4) : n;
            foreach (var x in lines) { double c = all.Where(a => x.Key.Names.Contains(bare(a.Name), StringComparer.OrdinalIgnoreCase)).Sum(a => a.Cpu); if (c >= 1.5) x.Value.Info.Text += " Adesso usa il " + c.ToString("0", It) + "% del processore: chiuderlo aiuta."; }
            var mine = new HashSet<string>(HeavyApp.Known.SelectMany(h => h.Names), StringComparer.OrdinalIgnoreCase); var more = all.Where(a => a.Cpu >= 2 && !System_.IsMatch(bare(a.Name)) && !mine.Contains(bare(a.Name))).OrderByDescending(a => a.Cpu).Take(4).ToList();
            if (more.Count > 0) Row(card, "Altri al lavoro adesso", string.Join(", ", more.Select(a => bare(a.Name) + " " + a.Cpu.ToString("0", It) + "%").ToArray()) + " del processore. Mentre giochi li metto in silenzio; se non ti servono, chiudili tu.", null);
        }
        // Quanto del PC e gia sbloccato per i giochi: conta solo i controlli che cambiano davvero le prestazioni.
        void Power(Panel p)
        {
            var c = Card(p, "Potenza sbloccata"); if (last == null) { Row(c, "Non lo so ancora", "Controllo il PC e ti dico cosa lo sta frenando nei giochi: memoria, schermo, driver, calore e impostazioni.", Btn("Controlla il PC", "Ghost", () => { Go("pc"); var t = StartScan(); })); return; }
            var mine = last.Findings.Where(f => Levers.Contains(f.Check)).GroupBy(f => f.Check).Where(g => g.Any(f => f.Level != Level.Unknown)).ToList(); var missing = mine.SelectMany(g => g).Where(f => f.Level == Level.Problem || f.Level == Level.Advice).OrderByDescending(f => f.Points).ToList(); int tot = mine.Count, ok = tot - missing.Select(f => f.Check).Distinct().Count();
            Row(c, ok == tot ? "Tutto sbloccato: " + ok + " su " + tot : ok + " su " + tot, ok == tot ? "Da Windows e dai componenti non c'è altro da tirare fuori. Il resto si guadagna nelle impostazioni del gioco." : missing.Count == 1 ? "C'è ancora una cosa che frena i giochi." : "Ci sono ancora " + missing.Count + " cose che frenano i giochi. La prima è la più importante.", null);
            foreach (var f in missing) FindingRow(c, f);
        }
        void Now(Panel p)
        {
            var c = Card(p, "Partita in corso"); int n = Hush.Count; string quiet = !boosted ? (guarded ? "Il PC l'ha preparato il guardiano." : "Sto solo misurando: non ho preparato il PC.") : (n == 0 ? (proof != null && proof.Free.Length > 0 ? proof.Free : "Nessun programma da mettere in silenzio.") : n == 1 ? "Un programma è in silenzio." : n + " programmi sono in silenzio."); int left = Process.GetProcesses().Length;
            if (boosted && procBefore - left > 3) quiet += " Processi: da " + procBefore + " a " + left + "."; if (boosted && n > 0 && Cores.Mine.Length > 0) quiet += " Stanno tutti in un angolo del processore: gli altri nuclei sono del gioco."; if (meter != null && meter.Resting > 0) quiet += meter.Resting == 1 ? " Un servizio è in pausa." : " " + meter.Resting + " servizi sono in pausa.";
            var r = Row(c, current == null ? "PC pronto" : current.Title, quiet, null); var th = Row(c, "Chi ti ruba velocità", "Lo guardo mentre giochi.", null); thiefTitle = th.Title; thiefInfo = th.Info; Thief(); brakeTitle = brakeInfo = null; bool counts = meter != null && meter.Counts;
            if (counts) { var br = Row(c, "Cosa frena il gioco", "Lo guardo mentre giochi: ci vuole circa un minuto.", null); brakeTitle = br.Title; brakeInfo = br.Info; ShowBrake(); }
            if (counts && meter.Field != null) Row(c, "Conto solo gli FPS in partita", current != null && current.Id == "fivem" ? "Menu e connessione al server restano fuori: un calo lì non è un problema del PC." : "Menu e caricamenti restano fuori: un calo lì non è un problema del PC. Li tolgo alla fine, quando chiudi il gioco.", null);
            Row(c, "Puoi chiudere la finestra", "OkCapo resta accesa vicino all'orologio e continua a lavorare. Quando finisci ti dice com'è andata.", null); if (!counts) return;
            liveText = r.Title; if (live == null) { live = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; live.Tick += (s, e) => { if (meter == null || liveText == null || !playing) { live.Stop(); return; } int fps = meter.Now(gamePids), where = meter.Field == null ? -1 : meter.Field.Now; liveText.Text = (current == null ? "" : current.Title + ": ") + (where == OkCapoApp.Field.Menu ? "sei nel menu, qui non conto" : where == OkCapoApp.Field.Load ? "sta caricando, qui non conto" : fps > 0 ? fps + " FPS" + (meter.Hitches > 0 ? ", scatti finora " + meter.Hitches : "") : "aspetto il gioco"); ShowBrake(); }; } live.Start();
        }
        void ShowBrake() { var b = brake; if (b == null || brakeTitle == null) return; var s = b.Live(); if (brakeTitle.Text != s[0]) brakeTitle.Text = s[0]; if (brakeInfo.Text != s[1]) brakeInfo.Text = s[1]; }
        // Ogni mezzo minuto guarda chi, oltre al gioco, sta usando il processore.
        void Thief()
        {
            if (thiefTitle == null) return; if (thieves.Count == 0) { thiefTitle.Text = "Nessuno ti ruba velocità"; thiefInfo.Text = "Mentre giochi controllo se un programma o l'antivirus si prende il processore."; return; }
            thiefTitle.Text = "Ti ruba velocità: " + thieves[0]; thiefInfo.Text = (thieves[0].StartsWith("l'antivirus") ? "Sta controllando i file, di solito finisce da solo. Non spegnerlo." : "È già in silenzio, ma lavora lo stesso. Se non ti serve adesso, chiudilo o mettilo in pausa.") + (thieves.Count > 1 ? " Poi: " + string.Join(", ", thieves.Skip(1).Take(3).ToArray()) + "." : "");
        }
        async Task LookForThieves()
        {
            if (looks++ % 5 != 1) return; var ids = new HashSet<int>(gamePids); var all = await Task.Run(() => { var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var id in ids) try { using (var x = Process.GetProcessById(id)) names.Add(x.ProcessName + ".exe"); } catch (Exception) { } try { return OkCapoApp.Busy.Now().Where(b => b.Cpu >= 4 && !names.Contains(b.Name)).OrderByDescending(b => b.Cpu).ToList(); } catch (Friendly) { return null; } }); if (all == null || !playing) return;
            Func<string, string> bare = n => n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n.Substring(0, n.Length - 4) : n;
            thieves = all.Where(b => bare(b.Name).StartsWith("MsMpEng", StringComparison.OrdinalIgnoreCase) || !System_.IsMatch(bare(b.Name))).Select(b => (bare(b.Name).StartsWith("MsMpEng", StringComparison.OrdinalIgnoreCase) ? "l'antivirus" : bare(b.Name)) + " (" + b.Cpu.ToString("0", It) + "% del processore)").ToList(); Thief();
            if (thieves.Count > 0 && current != null) Store.SetPref("ladro|" + current.Id, thieves[0]);
        }
        void Last(Panel p, Game g, List<FpsResult> past, Gate seen, string tune, bool said) // seen = cosa si e visto della scheda video; tune = la scheda a cui conviene chiedere di piu, o niente; said = la pagella qui sopra ha gia detto i guai di questa partita
        {
            var c = Card(p, "I tuoi FPS"); var x = past[past.Count - 1]; var left = Left.Load(x); string when = x.When.Date == DateTime.Today ? "oggi alle " + x.When.ToString("HH:mm", It) : x.When.ToString("d MMMM", It);
            Row(c, x.Average.ToString("0", It) + " FPS di media, " + x.Low.ToString("0", It) + " nei momenti peggiori", "Partita " + (x.When.Date == DateTime.Today ? "di " : x.When.Day == 8 || x.When.Day == 11 ? "dell'" : "del ") + when + ", " + Math.Max(1, Math.Round(x.Seconds / 60)).ToString("0", It) + " minuti misurati, " + (x.Boost ? "con il PC preparato." : "senza preparare il PC.") + (left != null ? " " + Left.Say(x.Game, left) : x.Seconds < 480 ? " È una misura breve: nei primi minuti ci sono i caricamenti, che abbassano i momenti peggiori." : ""), null);
            Row(c, Brake.Title(x.State), Brake.Advice(x.State) + (x.Card >= 0 ? " Scheda video al " + x.Card + "%." : "") + Gate.Why(x.State, seen), g != null && (x.State == "processore" || x.State == "scheda" || x.State == "limite") ? Btn("Cosa cambiare", "Ghost", () => Go("dentro")) : null); if (tune != null && g != null) TuningRow(c, tune);
            if (!said && !string.IsNullOrEmpty(x.Trouble)) Row(c, Icon("\uE7BA", 18, "Warn"), Brake.TroubleTitle(x.Trouble), Brake.TroubleAdvice(x.Trouble), Cure(x.Trouble, x.Game));
            var jerk = g == null ? null : StutterReport.Load(g.Id); if (jerk != null) { Row(c, jerk.All.Count == 0 ? Icon("\uE73E", 18, "Good") : Icon("\uE7BA", 18, "Warn"), jerk.Title, jerk.Detail, null); var tip = jerk.Advice; if (tip != null) Row(c, tip[0], tip[1], null); }
            var buy = Recipe.Upgrade(past); if (buy != null) Row(c, buy[0], buy[1], null);
            var lad = Store.Pref("ladro|" + (g == null ? "" : g.Id), ""); if (lad.Length > 0) Row(c, "In sottofondo lavorava " + lad, lad.StartsWith("l'antivirus") ? "Stava controllando i file. Se succede spesso mentre giochi, lascialo finire prima." : "È stato il programma più pesante mentre giocavi. Chiuderlo prima può aiutare.", null);
            var tried = Proof.Last(x.Game, When); if (tried != null) Row(c, "Frenare gli altri programmi aiuta?", tried, null);
            var v = Matches.Compare(past); var say = Paper.Say(v);
            Row(c, say[0], say[1], playing || g == null || !Measure || Shy(g) ? null : Btn("Gioca senza preparare", "Ghost", () => Prepare(g, new List<HeavyApp>(), true, false)));
            if (v.Known && g != null) Row(c, "Il foglio da salvare o da mostrare", "Le tue partite con e senza preparare il PC, in un'immagine con i numeri e il loro margine.", Btn("Guardalo", "Ghost", () => ShowProof(g, v)));
        }
        // Chi gioca su FiveM puo ricevere un controllo del PC: qui vede se i servizi richiesti sono accesi. OkCapo guarda e basta.
        async void CheckCard(Panel card, int v)
        {
            var r = Row(card, "Controlli dei server", "Guardo se i servizi richiesti sono accesi.", null); List<string> off; try { off = await Task.Run(() => Watched.Off()); } catch (Exception e) { r.Info.Text = Plain(e); return; } if (v != visit) return;
            const string never = "OkCapo non ferma, non chiude e non rallenta mai questi servizi, gli antitrucchi e i processi di FiveM.";
            if (off.Count == 0) { r.Title.Text = "Pronto per i controlli dei server"; r.Info.Text = "I " + Watched.Asked.Length + " servizi che alcuni server chiedono sono tutti accesi. " + never; return; }
            r.Title.Text = off.Count == 1 ? "Un servizio richiesto è spento" : off.Count + " servizi richiesti sono spenti"; r.Info.Text = "Alcuni server non ti fanno entrare o te lo contestano: " + string.Join(", ", off.ToArray()) + ". Non li ha spenti OkCapo.";
            Row(card, "Come si riaccendono", "Apri Servizi, fai doppio clic su ognuno, metti Tipo di avvio su Automatico, premi Applica e poi Avvia.", Btn("Apri Servizi", "Ghost", () => Launch("services.msc")));
        }
        // Le mod aggiunte e la versione Enhanced: due righe nella pagina di FiveM, solo se servono. Lontano dalla finestra: conta i file.
        static List<string[]> FiveNotes() { long size; int n = FiveM.Mods(out size); return FiveSay(n, size, FiveM.Enhanced); }
        internal static List<string[]> FiveSay(int n, long size, bool fresh)
        {
            var l = new List<string[]>(); string big = size >= 1L << 30 ? (size / 1073741824.0).ToString("0.0", It) + " GB" : Math.Max(1, size >> 20) + " MB";
            if (n > 0) l.Add(new[] { n == 1 ? "Hai aggiunto un file di mod" : "Hai aggiunto " + n + " file di mod", (n == 1 ? "Pesa " : "Pesano ") + big + ". Se FiveM scatta o si chiude da solo, prova una volta senza: è il primo controllo da fare." });
            if (fresh) l.Add(new[] { "In questo mese hai usato FiveM con GTA V Enhanced", "È la versione nuova, ancora in prova. Se senti scatti, prova la versione normale e guarda se va meglio. Le impostazioni che leggo e i consigli di questa pagina valgono per quella normale." });
            return l;
        }
        static bool AtLowest() { try { var t = FiveM.Graphics(); return t != null && t.Slots.All(s => s.Is(s.Get())); } catch (Exception) { return false; } }
        // Con gli antitrucchi piu severi non si misura: nessuno ha mai detto se e permesso, quindi non si rischia.
        static bool Shy(Game g) { return g != null && g.IsRiot; }
        // close = null: li sceglie Sweep, lontano dalla finestra. boost = prepara il PC. Senza, misura soltanto: serve a sapere quanto aiuta davvero.
        bool preparing; // una preparazione alla volta. Se il pulsante "Abbassa i processi" sta ancora chiudendo si aspetta lui, e poi si va avanti da soli.
        static bool ByHand(Game g) { return g.Through != null && g.Through.Hand; }
        DateTime sentAt; bool nudge; // il gioco l'abbiamo chiesto al suo negozio: se non arriva si dice cosa fare
        async Task Prepare(Game g, List<HeavyApp> close, bool launch, bool boost)
        {
            if (preparing) return; preparing = true; try { if (lowering) { Say("Finisco di chiudere i programmi, poi " + (launch ? "parte il gioco…" : "preparo il PC…"), null); while (lowering) await Task.Delay(100); } await PrepareNow(g, close, launch, boost); } finally { preparing = false; }
        }
        async Task PrepareNow(Game g, List<HeavyApp> close, bool launch, bool boost)
        {
            if (playing) return; if (renewing) { Say("Sto aggiornando OkCapo: tra un momento puoi giocare.", null); return; } if (ending) { Say("Sto finendo i conti della partita di prima. Riprova tra un attimo.", null); return; } guarded = Turbo.Elsewhere; if (guarded && boost) { Say("Il guardiano sta già seguendo una partita.", null); return; }
            var stuck = new List<string>(); long before, after, tot; Native.Memory(out tot, out before); procBefore = Process.GetProcesses().Length; string note = ""; DropMeter(); gamePids = new HashSet<int>(); brake = new Brake(); thieves.Clear(); looks = 0; Store.SetPref("ladro|" + g.Id, null);
            bool count = !Shy(g) && (Measure || !boost), rest = boost && Napping; if (Shy(g)) { if (!boost) return; note = " Gli FPS qui non li misuro: l'antitrucchi di Riot è molto severo."; } if (count || rest) { if (rest || !Permit.On) Say("Windows ti chiede una conferma: premi Sì.", null); var m = new FpsMeter { Counts = count, Rests = rest, Only = pid => gamePids.Contains(pid) && Hush.Front() == pid }; if (count) { m.Field = await Task.Run(() => OkCapoApp.Field.For(g)); m.Dress = await Task.Run(() => Eras.Wear(g.Id)); } try { await Task.Run(() => m.Start()); meter = m; if (count) { witness = new Witness { Game = () => gamePids }; witness.Start(); } } catch (Friendly e) { m.Dispose(); if (!boost) { Say(e.Message, false); return; } note = " " + e.Message; } }
            swept = await Task.Run(() => Fewer.Begin()); var asked = close ?? await Task.Run(() => Fewer.For(g)); var why = new Dictionary<string, string>(); if (asked.Count > 0) { Say("Guardo chi ti serve adesso…", null); asked = await Task.Run(() => Fewer.Safe(asked, true, why)); } if (why.Count > 0) note += " " + Fewer.Staying(why); foreach (var a in asked) { Say("Chiudo " + a.Title + "…", null); var app = a; if (await Task.Run(() => Fewer.Close(app, Sweep.Again))) swept = true; else if (app.Names.Length == 0 || app.IsRunning && Sweep.Shown(app)) stuck.Add(app.Title); } swept |= Fewer.Due;
            playing = true; boosted = boost; gameSeen = false; missed = 0; current = g; Game.Played(g.Id); if (boost) { bool quiet = Quieter && !Proof.Hurts(g.Id); await Task.Run(() => Turbo.Start(gamePids, quiet)); } else if (!guarded) guarded = !await Task.Run(() => Turbo.Hold()); if (playing && boost && meter != null && count && Quieter && !Proof.Hurts(g.Id)) { var pm = meter; var pb = brake; proof = Proof.For(g, pm, () => gamePids, () => Proof.Capped(pm, pb)); proof.Start(); } Watch(); // solo misura: il posto si prende lo stesso, cosi il guardiano non prepara il PC per conto suo
            Native.Memory(out tot, out after); var place = Here; Exception bad = null; nudge = false; if (launch) try { g.Start(); Store.Log("Avviato: " + g.Title); sentAt = DateTime.UtcNow; nudge = g.Through != null && !g.Through.Hand; } catch (Exception e) { bad = e; }
            if (bad != null) { await StopPlaying(); Go("gioca"); Say(g.Title + " non si è aperto, e ho rimesso tutto normale. " + Plain(bad), false); return; }
            if (place == "gioca") Go("gioca"); string freed = after - before > 50L * 1048576 ? " Memoria liberata: " + Size(after - before) + "." : "";
            if (stuck.Count > 0) Say("Non si sono chiusi: " + string.Join(", ", stuck.ToArray()) + ". Forse ti stanno chiedendo di salvare." + freed, false);
            else Say((launch && ByHand(g) ? "Ho aperto l'app EA: premi Gioca lì. Il PC è già pronto." : launch ? g.Title + " si sta aprendo. Puoi chiudere questa finestra: continuo a lavorare vicino all'orologio." : "PC pronto per giocare.") + freed + note, note.Length == 0);
        }
        string proofSaid = "";
        void DropMeter() { var w = witness; witness = null; if (w != null) w.Dispose(); var m = meter; meter = null; liveText = null; if (live != null) live.Stop(); if (m != null) Task.Run(() => m.Dispose()); }
        bool ending; // si stanno tirando le somme: una partita nuova aspetta
        DateTime endingAt; Task<FpsResult> sums; // chi chiede di finire mentre si sta gia finendo aspetta lo stesso conto
        Task<FpsResult> StopPlaying() { return ending ? sums : (sums = StopNow()); }
        async Task<FpsResult> StopNow() { ending = true; endingAt = DateTime.Now; try { return await Finish(); } finally { ending = false; } }
        async Task<FpsResult> Finish()
        {
            playing = false; bool seen = gameSeen; gameSeen = false; if (watch != null) watch.Stop(); FpsResult r = null; var m = meter; var g = current; bool did = boosted || guarded;
            // Prima il PC torna normale, poi si fanno i conti: possono volerci un paio di secondi.
            var pf = proof; proof = null; if (pf != null) await Task.Run(() => pf.Leave()); if (Turbo.Mine) await Task.Run(() => Turbo.Stop()); boosted = false;
            if (m != null && g != null) try { var b = brake; var eye = witness; r = await Task.Run(() => { var x = Session.Keep(m, b, eye, g, did); if (x != null && pf != null && pf.Mixed) Matches.Mix(x.When); Gate.Keep(x, b); return x; }); proofSaid = r == null || pf == null ? "" : pf.Told; 
} catch (Exception e) { Plain(e); r = null; }
            DropMeter(); if (await Task.Run(() => swept || Fewer.Waiting)) { swept = false; await Task.Run(() => Fewer.Back(false)); } told = null; var rd = round; round = null; if (rd != null) try { told = await Task.Run(() => rd.End()); } catch (Exception e) { Plain(e); } return r;
        }
        void Watch()
        {
            if (watch == null) { watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; watch.Tick += async (s, e) => await WatchGame(); }
            watch.Start();
        }
        async Task WatchGame()
        {
            if (!playing || watching) return; watching = true;
            try
            {
                var g = current; var pids = g == null ? new HashSet<int>() : await Task.Run(() => g.Pids()); if (!playing) return; if (pids.Count > 0) gamePids = pids;
                if (pids.Count > 0) { if (!gameSeen && !guarded && round == null) { var rd = await Task.Run(() => Round.Begin(g)); if (!playing || round != null) { if (rd != null) rd.Dispose(); return; } round = rd; } if (!gameSeen) began = DateTime.UtcNow; gameSeen = true; missed = 0; }
                else if (gameSeen && ++missed >= 3) { missed = 0; bool timed = meter != null; var r = await StopPlaying(); // tre sguardi a vuoto: alcuni giochi si riaprono da soli
                    // I valori messi da OkCapo sono rimasti? E c'era qualcosa da mettere appena chiuso? Se la partita la seguiva il guardiano, ci pensa lui.
                    string put = guarded ? null : await Task.Run(() => { try { return Later.Ended(g.Id, began); } catch (Exception e) { Store.Log("Impostazioni dopo la partita: " + e.Message); return null; } }); if (put != null) { changed = true; put = " " + put; }
                    var jerks = r == null ? null : StutterReport.Load(g.Id); string shut = told == null ? null : told.Short; if (told != null && told.Crash != null) { FinishNear(shut); if (Here == "gioca") Go("gioca"); Say(told.Crash.Title(g.Title) + ". " + told.Crash.Why + " Il resto è tornato normale." + put, false); return; }
                    FinishNear(r == null ? (shut == null ? "" : shut + " ") + g.Title + " è chiuso: tutto è tornato normale." : g.Title + ": " + r.Average.ToString("0", It) + " FPS di media. " + (jerks == null ? "" : jerks.Title + ". ") + (shut == null ? "" : shut + " ") + (put == null ? "" : put.Trim() + " ") + "Tocca qui per i dettagli."); if (Here == "gioca") Go("gioca"); Say(g.Title + " è chiuso: tutto è tornato normale." + (r != null ? " " + r.Average.ToString("0", It) + " FPS di media, " + r.Low.ToString("0", It) + " nei momenti peggiori." + proofSaid : timed ? " La partita è durata troppo poco per misurarla." : "") + put, true); return; }
                if (gameSeen) nudge = false; else if (nudge && (DateTime.UtcNow - sentAt).TotalSeconds > 45) { nudge = false; Say("Se il gioco non si è aperto, premi Gioca nell'app EA: il PC è già pronto.", null); }
                var b = brake; var rn = round; bool look = meter != null && meter.Counts && gamePids.Contains(Hush.Front()); var mt = meter; await Task.Run(() => { if (boosted) Turbo.Refresh(gamePids); if (look && b != null) { b.Look(); if (mt != null) b.Beat(mt.Now(gamePids)); } if (mt != null && mt.Field != null) mt.Field.Read(); if (rn != null) rn.Look(); Force.Watch(g, gamePids); }); await LookForThieves();
            }
            catch (Exception e) { Plain(e); }
            finally { watching = false; }
        }
    }
}
