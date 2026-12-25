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
        string gameId; bool playing, boosted, gameSeen, swept; int missed; Game current; DispatcherTimer watch, live; bool watching;
        FpsMeter meter; Brake brake; Witness witness; HashSet<int> gamePids = new HashSet<int>(); TextBlock liveText; int procBefore;
        static bool Measure { get { return Store.Pref("misura-fps", "") == "si"; } set { Store.SetPref("misura-fps", value ? "si" : null); } }
        // Ferma i servizi che non servono mentre si gioca. Se si misurano gia gli FPS il permesso e lo stesso, quindi parte acceso.
        static bool Napping { get { var x = Store.Pref("pausa-servizi", ""); return x == "si" || x == "" && Measure && !Permit.On; } set { Store.SetPref("pausa-servizi", value ? "si" : "no"); } }
        TextBlock thiefTitle, thiefInfo; int looks; bool guarded; List<string> thieves = new List<string>();
        static bool Quieter { get { return Store.Pref("silenzio-giochi", "si") == "si"; } set { Store.SetPref("silenzio-giochi", value ? "si" : "no"); } }
        // I controlli che cambiano davvero i giochi.
        static readonly string[] Levers = { "velocita-memoria", "canali", "slot", "finestra-video", "freno-processore", "velocita-vera", "schermi", "cavo-schermo", "driver-video", "temperature", "pesanti", "avvio", "giochi-disco", "mod-energia", "mod-finestra", "mod-modalita-gioco", "mod-registrazione" };

        // "Mentre giochi": quali programmi si chiudono, chi resta in silenzio, cosa si misura.
        async void Ready()
        {
            int v = visit; var p = NewPage("Mentre giochi", "Meno processi e meno programmi che disturbano il gioco. Quando esci tutto torna com'era.");
            var games = await Load(() => Game.All()); var open = await Load(() => HeavyApp.Known.Select(a => new { App = a, Mem = a.Memory() }).Where(x => x.Mem > 0).OrderByDescending(x => x.Mem).ToList()); if (v != visit) return;
            var game0 = games.FirstOrDefault(g => g.Id == gameId); var chosen = new HashSet<string>(Sweep.Picked);
            if (!playing && !Turbo.Elsewhere && game0 != null) { var just = Btn("Prepara il PC senza avviare il gioco", "Ghost", () => Prepare(game0, null, false, true)); just.HorizontalAlignment = HorizontalAlignment.Left; just.Margin = Gap(0, 0, 0, 30); p.Children.Add(just); }
            var many = Card(p, "Processi aperti"); var sum = Row(many, "Li conto…", "Guardo quale programma ne apre di più.", null);
            var card = Card(p, "Programmi aperti da chiudere"); var lines = new Dictionary<HeavyApp, Line>();
            Row(card, "Chiudili anche se apro il gioco da solo", "Quando OkCapo si accorge del gioco chiude i programmi scelti qui sotto. Restano aperti chi sta suonando o è in chiamata, i negozi di giochi e, con FiveM, anche Discord: alcuni server lo vogliono.",
                Toggle("Chiudili anche se apro il gioco da solo", Sweep.On && Turbo.Auto && Guard.Enabled, on => { if (!on) { Sweep.On = false; return null; } if (!Turbo.Auto) Turbo.Auto = true; if (!Guard.Enabled) Guard.Enable(); Sweep.On = true; return null; }, () => Sweep.On && Turbo.Auto && Guard.Enabled, on => on ? "Dalla prossima partita li chiudo da solo." : "Li chiudo solo quando avvii il gioco da OkCapo."));
            Row(card, "Riaprili quando esco", "Finita la partita riapro i programmi che ho chiuso io. I negozi di giochi e le app dello Store no.", Toggle("Riaprili quando esco", Sweep.Again, on => { Sweep.Again = on; return null; }, () => Sweep.Again, on => on ? "Alla fine della partita li riapro." : "Restano chiusi."));
            foreach (var o in open)
            {
                var app = o.App; if (Sweep.Spare(app.Title, app.Shop, game0)) { Row(card, app.Title, app.Shop == game0.Source ? "Serve a " + game0.Title + ": resta aperto." : "Resta aperto: alcuni server di FiveM lo vogliono per riconoscerti.", null); continue; }
                lines[app] = Row(card, app.Title, "Occupa circa " + Size(o.Mem) + " di memoria." + (app.Gentle ? " Chiudo tutte le sue finestre: salva prima quello che stai scrivendo, anche nelle pagine web." : " Se non si chiude da solo lo chiudo io: prima finisci chiamate, invii e scaricamenti."), Toggle("Chiudi " + app.Title, chosen.Contains(app.Title), on =>
                {
                    lock (chosen) { if (on) chosen.Add(app.Title); else chosen.Remove(app.Title); Store.SetPref("chiudi", string.Join("|", chosen.ToArray()) + "|"); } return null;
                }, () => { lock (chosen) return chosen.Contains(app.Title); }, on => app.Title + (on ? " verrà chiuso." : " resta aperto.")));
            }
            if (open.Count == 0) Row(card, Icon("\uE73E", 18, "Good"), "Niente da chiudere", "Nessuno dei programmi pesanti che conosco è aperto.", null); AtWork(v, card, lines); Count(v, many, sum, chosen, game0);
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

            Power(p);
        }
        // Quanti processi ci sono e chi li apre. Quelli che non servono si possono far chiudere quando parte il gioco.
        async void Count(int v, Panel card, Line sum, HashSet<string> chosen, Game g)
        {
            List<Crowd> all; try { all = await Load(() => Crowd.Now(g == null ? null : g.Pids())); } catch (Exception e) { sum.Title.Text = "Non riesco a contarli"; sum.Info.Text = Plain(e); return; } if (v != visit) return;
            int tot = all.Sum(c => c.Count), win = all.Where(c => c.System).Sum(c => c.Count), play = all.Where(c => c.Game).Sum(c => c.Count); var rest = all.Where(c => !c.System && !c.Game && !c.Own).ToList(); int mine = rest.Sum(c => c.Count);
            sum.Title.Text = tot + " processi aperti"; sum.Info.Text = win + " sono di Windows" + (play > 0 ? ", " + play + " del gioco" : "") + " e " + mine + " dei tuoi programmi. Quelli di Windows non li tocco: servono al PC, e alcuni li guardano i server FiveM. Si guadagna chiudendo i programmi.";
            long ram, free; Native.Memory(out ram, out free); var eat = rest.OrderByDescending(c => c.Ram).Take(3).ToList(); bool tight = free < Math.Max(3L << 30, Math.Min(5L << 30, ram / 4));
            Row(card, tight ? "Poca memoria libera: " + Size(free) : "Memoria libera: " + Size(free), "Su " + Size(ram) + "." + (tight ? " Se il gioco ne vuole di più, Windows usa il disco e senti gli scatti." : " Per giocare va bene.") + (eat.Count > 0 ? " Ne usano di più: " + string.Join(", ", eat.Select(c => c.Title + " " + Size(c.Ram)).ToArray()) + "." : ""), null);
            var known = new HashSet<string>(HeavyApp.Known.SelectMany(h => h.Names), StringComparer.OrdinalIgnoreCase);
            foreach (var c in rest.Where(c => c.Count >= 3 || c.Closable).Take(9))
            {
                var x = c; string file = System.IO.Path.GetFileNameWithoutExtension(x.Exe), key = "altro:" + x.Title, n = (x.Count == 1 ? "1 processo" : x.Count + " processi") + ", " + Size(x.Ram) + ".";
                if (known.Contains(file)) { Row(card, x.Title, n + " Se vuoi, sceglilo qui sotto tra i programmi da chiudere.", null); continue; }
                if (x.Web) { Row(card, x.Title, n + " Di solito sono i Widget, il riquadro con meteo e notizie. Se non lo usi, spegni “Widget” nella barra delle applicazioni.", Btn("Apri Barra", "Ghost", () => Launch("ms-settings:taskbar"))); continue; }
                if (x.Playable) { Row(card, x.Title, n + " Dentro c'è un gioco aperto o una protezione: non lo tocco.", null); continue; } if (!x.Closable) { Row(card, x.Title, n + (x.Title == "Claude" || x.Title == "Lavori di altri programmi" ? " Sono lavori in corso, per esempio delle chat di Claude: fermali prima di giocare, qui si guadagna tanto." : x.Busy ? " Potrebbe avere lavori in corso: se non ti serve mentre giochi, chiudilo tu." : x.Title.StartsWith("nv", StringComparison.OrdinalIgnoreCase) || x.Title.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase) ? " Una parte è il riquadro di NVIDIA nel gioco: se non lo usi, spegnilo nell'app NVIDIA." : x.Service ? " Lo gestisce Windows: si apre e si chiude da solo." : " Serve al PC: resta aperto."), null); continue; }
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
            var c = Card(p, "Partita in corso"); int n = Hush.Count; string quiet = !boosted ? (guarded ? "Il PC l'ha preparato il guardiano." : "Sto solo misurando: non ho preparato il PC.") : (n == 0 ? "Nessun programma da mettere in silenzio." : n == 1 ? "Un programma è in silenzio." : n + " programmi sono in silenzio."); int left = Process.GetProcesses().Length;
            if (boosted && procBefore - left > 3) quiet += " Processi: da " + procBefore + " a " + left + "."; if (boosted && n > 0 && Cores.Mine.Length > 0) quiet += " Stanno tutti in un angolo del processore: gli altri nuclei sono del gioco."; if (meter != null && meter.Resting > 0) quiet += meter.Resting == 1 ? " Un servizio è in pausa." : " " + meter.Resting + " servizi sono in pausa.";
            var r = Row(c, current == null ? "PC pronto" : current.Title, quiet, null); var th = Row(c, "Chi ti ruba velocità", "Lo guardo mentre giochi.", null); thiefTitle = th.Title; thiefInfo = th.Info; Thief(); Row(c, "Puoi chiudere la finestra", "OkCapo resta accesa vicino all'orologio e continua a lavorare. Quando finisci ti dice com'è andata.", null); if (meter == null || !meter.Counts) return;
            liveText = r.Title; if (live == null) { live = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; live.Tick += (s, e) => { if (meter == null || liveText == null || !playing) { live.Stop(); return; } int fps = meter.Now(gamePids); liveText.Text = (current == null ? "" : current.Title + ": ") + (fps > 0 ? fps + " FPS" + (meter.Hitches > 0 ? ", scatti finora " + meter.Hitches : "") : "aspetto il gioco"); }; } live.Start();
        }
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
        void Last(Panel p, Game g, List<FpsResult> past, string card, bool said) // said = la pagella qui sopra ha gia detto i guai di questa partita
        {
            var c = Card(p, "I tuoi FPS"); var x = past[past.Count - 1]; string when = x.When.Date == DateTime.Today ? "oggi alle " + x.When.ToString("HH:mm", It) : x.When.ToString("d MMMM", It);
            Row(c, x.Average.ToString("0", It) + " FPS di media, " + x.Low.ToString("0", It) + " nei momenti peggiori", "Partita " + (x.When.Date == DateTime.Today ? "di " : x.When.Day == 8 || x.When.Day == 11 ? "dell'" : "del ") + when + ", " + Math.Max(1, Math.Round(x.Seconds / 60)).ToString("0", It) + " minuti misurati, " + (x.Boost ? "con il PC preparato." : "senza preparare il PC.") + (x.Seconds < 480 ? " È una misura breve: nei primi minuti ci sono i caricamenti, che abbassano i momenti peggiori." : ""), null);
            Row(c, Brake.Title(x.State), Brake.Advice(x.State) + (x.Card >= 0 ? " Scheda video al " + x.Card + "%." : ""), g != null && (x.State == "processore" || x.State == "scheda" || x.State == "limite") ? Btn("Cosa cambiare", "Ghost", () => Go("dentro")) : null); if (x.State == "scheda" && g != null) TuningRow(c, g.Id, card);
            if (!said && !string.IsNullOrEmpty(x.Trouble)) Row(c, Icon("\uE7BA", 18, "Warn"), Brake.TroubleTitle(x.Trouble), Brake.TroubleAdvice(x.Trouble), Cure(x.Trouble, x.Game));
            var jerk = g == null ? null : StutterReport.Load(g.Id); if (jerk != null) { Row(c, jerk.All.Count == 0 ? Icon("\uE73E", 18, "Good") : Icon("\uE7BA", 18, "Warn"), jerk.Title, jerk.Detail, null); var tip = jerk.Advice; if (tip != null) Row(c, tip[0], tip[1], null); }
            var buy = Recipe.Upgrade(past); if (buy != null) Row(c, buy[0], buy[1], null);
            var lad = Store.Pref("ladro|" + (g == null ? "" : g.Id), ""); if (lad.Length > 0) Row(c, "In sottofondo lavorava " + lad, lad.StartsWith("l'antivirus") ? "Stava controllando i file. Se succede spesso mentre giochi, lascialo finire prima." : "È stato il programma più pesante mentre giocavi. Chiuderlo prima ti dà più FPS.", null);
            var v = Matches.Compare(past); string t, d;
            if (!v.Known) { t = "Quanto aiuta OkCapo?"; d = "Per una risposta onesta servono tre partite con il PC preparato e tre senza, nella stessa situazione. Finora: " + v.With + " con e " + v.Without + " senza."; }
            else { t = !v.Real ? "Con OkCapo non cambia in modo misurabile" : (v.Gain > 0 ? "Con OkCapo +" : "Con OkCapo ") + v.Gain.ToString("0.#", It) + "% di FPS"; d = v.With + " partite con e " + v.Without + " senza. Differenze sotto il " + v.Margin.ToString("0.#", It) + "% sono normali tra una partita e l'altra."; }
            Row(c, t, d, playing || g == null || !Measure || Shy(g) ? null : Btn("Gioca senza preparare", "Ghost", () => Prepare(g, new List<HeavyApp>(), true, false)));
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
        void ExtraCard(Panel p)
        {
            long size; int n = FiveM.Mods(out size); bool fresh = FiveM.Enhanced; if (n == 0 && !fresh) return; var c = Card(p, "Il tuo FiveM");
            if (n > 0) Row(c, n == 1 ? "Hai aggiunto una mod" : "Hai aggiunto " + n + " file di mod", "Pesano " + (size >= 1L << 30 ? (size / 1073741824.0).ToString("0.0", It) + " GB" : Math.Max(1, size >> 20) + " MB") + ". Se FiveM scatta o si chiude da solo, prova una volta senza: è il primo controllo da fare.", null);
            if (fresh) Row(c, "Usi FiveM con GTA V Enhanced", "È la versione nuova, ancora in prova. Se senti scatti, prova la versione normale: alcuni giocatori lì vanno meglio. I consigli sulla grafica qui sotto valgono per quella normale.", null);
        }
        static bool AtLowest() { try { var t = FiveM.Graphics(); return t != null && t.Slots.All(s => s.Is(s.Get())); } catch (Exception) { return false; } }
        void FiveMCard(Panel p)
        {
            CheckCard(Card(p, "Controlli dei server"), visit); ExtraCard(p);
            Mod t; try { t = FiveM.Graphics(); } catch (Exception) { t = null; } if (t == null) return;
            var five = Card(p, "Grafica di FiveM"); int low = t.Slots.Count(s => s.Is(s.Get())), tot = t.Slots.Length;
            Row(five, (low == 1 ? "1 voce su " + tot + " è al minimo" : low + " voci su " + tot + " sono al minimo"), FiveM.Screen() + (low < tot ? ". Al minimo di solito il gioco è più fluido, ma è più brutto." : ". Più giù di così non si può andare."),
                Side(low < tot ? Btn("Porta al minimo", "Ghost", async () => { await Task.Run(() => FiveM.Graphics().Set(true)); Go("gioca"); Say("Grafica di FiveM al minimo. I valori di prima sono salvati.", true); }) : null,
                     t.Touched ? Btn("Rimetti com'era", "Ghost", async () => { await Task.Run(() => FiveM.Graphics().Restore()); Go("gioca"); Say("Grafica di FiveM rimessa com'era.", true); }) : null));
        }
        // Con gli antitrucchi piu severi non si misura: nessuno ha mai detto se e permesso, quindi non si rischia.
        static bool Shy(Game g) { return g != null && g.IsRiot; }
        // close = null: li sceglie Sweep, lontano dalla finestra. boost = prepara il PC. Senza, misura soltanto: serve a sapere quanto aiuta davvero.
        async Task Prepare(Game g, List<HeavyApp> close, bool launch, bool boost)
        {
            if (playing) return; if (renewing) { Say("Sto aggiornando OkCapo: tra un momento puoi giocare.", null); return; } if (ending) { Say("Sto finendo i conti della partita di prima. Riprova tra un attimo.", null); return; } guarded = Turbo.Elsewhere; if (guarded && boost) { Say("Il guardiano sta già seguendo una partita.", null); return; }
            var stuck = new List<string>(); long before, after, tot; Native.Memory(out tot, out before); procBefore = Process.GetProcesses().Length; string note = ""; DropMeter(); gamePids = new HashSet<int>(); brake = new Brake(); thieves.Clear(); looks = 0; Store.SetPref("ladro|" + g.Id, null);
            bool count = !Shy(g) && (Measure || !boost), rest = boost && Napping; if (Shy(g)) { if (!boost) return; note = " Gli FPS qui non li misuro: l'antitrucchi di Riot è molto severo."; } if (count || rest) { if (rest || !Permit.On) Say("Windows ti chiede una conferma: premi Sì.", null); var m = new FpsMeter { Counts = count, Rests = rest, Only = pid => gamePids.Contains(pid) && Hush.Front() == pid }; try { await Task.Run(() => m.Start()); meter = m; if (count) { witness = new Witness { Game = () => gamePids }; witness.Start(); } } catch (Friendly e) { m.Dispose(); if (!boost) { Say(e.Message, false); return; } note = " " + e.Message; } }
            swept = false; Sweep.Fresh(); var asked = close ?? await Task.Run(() => Sweep.For(g)); close = await Task.Run(() => Sweep.Quiet(asked, true)); var calls = asked.Except(close).Select(a => a.Title).ToArray(); if (calls.Length > 0) note += " In chiamata, quindi " + (calls.Length == 1 ? "resta aperto: " : "restano aperti: ") + string.Join(", ", calls) + "."; foreach (var a in close) { Say("Chiudo " + a.Title + "…", null); var app = a; if (await Task.Run(() => Sweep.Close(new[] { app }, Sweep.Again).Count > 0)) swept = true; else if (app.Names.Length == 0 || app.IsRunning && Sweep.Shown(app)) stuck.Add(app.Title); }
            playing = true; boosted = boost; gameSeen = false; missed = 0; current = g; Game.Played(g.Id); if (boost) { bool quiet = Quieter; await Task.Run(() => Turbo.Start(gamePids, quiet)); } else if (!guarded) guarded = !await Task.Run(() => Turbo.Hold()); Watch(); // solo misura: il posto si prende lo stesso, cosi il guardiano non prepara il PC per conto suo
            Native.Memory(out tot, out after); var place = Here; Exception bad = null; if (launch) try { g.Start(); Store.Log("Avviato: " + g.Title); } catch (Exception e) { bad = e; }
            if (bad != null) { await StopPlaying(); Go("gioca"); Say(g.Title + " non si è aperto, e ho rimesso tutto normale. " + Plain(bad), false); return; }
            if (place == "gioca") Go("gioca"); string freed = after - before > 50L * 1048576 ? " Memoria liberata: " + Size(after - before) + "." : "";
            if (stuck.Count > 0) Say("Non si sono chiusi: " + string.Join(", ", stuck.ToArray()) + ". Forse ti stanno chiedendo di salvare." + freed, false);
            else Say((launch ? g.Title + " si sta aprendo. Puoi chiudere questa finestra: continuo a lavorare vicino all'orologio." : "PC pronto per giocare.") + freed + note, note.Length == 0);
        }
        void DropMeter() { var w = witness; witness = null; if (w != null) w.Dispose(); var m = meter; meter = null; liveText = null; if (live != null) live.Stop(); if (m != null) Task.Run(() => m.Dispose()); }
        bool ending; // si stanno tirando le somme: una partita nuova aspetta
        DateTime endingAt; Task<FpsResult> sums; // chi chiede di finire mentre si sta gia finendo aspetta lo stesso conto
        Task<FpsResult> StopPlaying() { return ending ? sums : (sums = StopNow()); }
        async Task<FpsResult> StopNow() { ending = true; endingAt = DateTime.Now; try { return await Finish(); } finally { ending = false; } }
        async Task<FpsResult> Finish()
        {
            playing = false; bool seen = gameSeen; gameSeen = false; if (watch != null) watch.Stop(); FpsResult r = null; var m = meter; var g = current; bool did = boosted || guarded;
            // Prima il PC torna normale, poi si fanno i conti: possono volerci un paio di secondi.
            if (Turbo.Mine) await Task.Run(() => Turbo.Stop()); boosted = false;
            if (m != null && g != null) try { var b = brake; var eye = witness; r = await Task.Run(() => Session.Keep(m, b, eye, g, did)); } catch (Exception e) { Plain(e); r = null; }
            DropMeter(); if (swept) { swept = false; await Task.Run(() => Sweep.Reopen()); } told = null; var rd = round; round = null; if (rd != null) try { told = await Task.Run(() => rd.End()); } catch (Exception e) { Plain(e); } return r;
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
                if (pids.Count > 0) { if (!gameSeen && !guarded && round == null) { var rd = await Task.Run(() => Round.Begin(g)); if (!playing || round != null) { if (rd != null) rd.Dispose(); return; } round = rd; } gameSeen = true; missed = 0; }
                else if (gameSeen && ++missed >= 3) { missed = 0; bool timed = meter != null; var r = await StopPlaying(); // tre sguardi a vuoto: alcuni giochi si riaprono da soli
                    var jerks = r == null ? null : StutterReport.Load(g.Id); string shut = told == null ? null : told.Short; if (told != null && told.Crash != null) { FinishNear(shut); if (Here == "gioca") Go("gioca"); Say(told.Crash.Title(g.Title) + ". " + told.Crash.Why + " Il resto è tornato normale.", false); return; }
                    FinishNear(r == null ? (shut == null ? "" : shut + " ") + g.Title + " è chiuso: tutto è tornato normale." : g.Title + ": " + r.Average.ToString("0", It) + " FPS di media. " + (jerks == null ? "" : jerks.Title + ". ") + (shut == null ? "" : shut + " ") + "Tocca qui per i dettagli."); if (Here == "gioca") Go("gioca"); Say(g.Title + " è chiuso: tutto è tornato normale." + (r != null ? " " + r.Average.ToString("0", It) + " FPS di media, " + r.Low.ToString("0", It) + " nei momenti peggiori." : timed ? " La partita è durata troppo poco per misurarla." : ""), true); return; }
                var b = brake; var rn = round; bool look = meter != null && meter.Counts && gamePids.Contains(Hush.Front()); await Task.Run(() => { if (boosted) Turbo.Refresh(gamePids); if (look && b != null) b.Look(); if (rn != null) rn.Look(); Force.Watch(g, gamePids); }); await LookForThieves();
            }
            catch (Exception e) { Plain(e); }
            finally { watching = false; }
        }
    }
}
