using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace OkCapoApp
{
    public partial class MainUi
    {
        // ---- Migliora ------------------------------------------------------------
        async void Improve()
        {
            int v = visit; var p = NewPage("Migliora", "Accendi quello che vuoi. Ogni interruttore si può rimettere com'era, qui o in Cronologia.");
            var pc = last != null ? last.Pc : await Load(() => Pc.Light()); if (v != visit) return;
            var all = Catalog.All();
            foreach (var g in all.GroupBy(t => t.Group))
            {
                var card = Card(p, g.Key);
                foreach (var x in g.Where(x => Fewer.Shows(x, pc)))
                {
                    var t = x; string no = t.Unfit == null ? null : t.Unfit(pc), why = no != null || t.Suggest == null ? null : t.Suggest(pc);
                    bool on; try { on = t.IsOn(); } catch (Exception e) { Row(card, t.Title, "Non riesco a leggerla: " + Plain(e), null); continue; }
                    if (t.Repair && on && !t.Touched) { Row(card, t.Title, t.Info, Tag("Già a posto", "Good")); continue; }
                    var c = Toggle(t.Title, on, want => { t.Set(want); changed = true; if (!want || t.Id != Fewer.Secret) return null; Win.Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => Say("Guardo se Chrome si chiude davvero: ci vuole al massimo mezzo minuto…", null))); return Fewer.Proven(t); }, t.IsOn, want => (want ? "Fatto: " : "Annullato: ") + t.Title + "." + (t.Reboot ? " Riavvia per completare." : t.SignOut ? " Esci e rientra in Windows per completare." : ""));
                    if (no != null && !on) c.IsEnabled = false;
                    var extra = (t.Admin ? " Chiede la conferma di Windows." : "") + (t.Reboot ? " Vale dal prossimo riavvio." : "");
                    var r = Row(card, t.Title, no != null ? t.Info + " " + no : t.Info + extra, Side(why != null && !on ? Tag("Consigliata", "Good") : null, c));
                    if (why != null && !on) { var w = T(why, 13, "Good", false); w.Margin = Gap(0, 3, 0, 0); r.Left.Children.Add(w); }
                    if (t.Id == "energia" && !on && Catalog.AlreadyFast()) { var w = T("Usi già un piano sempre al massimo: accenderla non aggiunge niente.", 13, "Muted", false); w.Margin = Gap(0, 3, 0, 0); r.Left.Children.Add(w); }
                    if (t.Id == Fewer.Secret && on && Fewer.Hidden) { var w = T("Chrome resta aperto lo stesso: qui non serve, conviene annullarla.", 13, "Warn", false); w.Margin = Gap(0, 3, 0, 0); r.Left.Children.Add(w); }
                    if (t.Beware != null && no == null) { var w = T(t.Beware, 13, "Warn", false); w.Margin = Gap(0, 3, 0, 0); r.Left.Children.Add(w); }
                }
            }
            if (!pc.Laptop && !pc.AllInOne && !pc.Virtual) BiosCard(p, pc);
            var manual = Card(p, "Si fanno dalle Impostazioni di Windows");
            foreach (var m in Catalog.ByHand()) { var x = m; Row(manual, x.Title, x.Detail, Btn(x.LinkText, "Ghost", () => Launch(x.Link))); }
            var never = Card(p, "Quello che OkCapo non fa, e perché");
            Row(never, "Trucchi che non danno FPS o fanno danni", "Antivirus spento, registro “pulito”, servizi tolti in blocco e altri. Qui trovi anche quelli che servono davvero.", Btn("Leggi quali", "Ghost", () => Go("trucchi")));
        }

        // ---- Avvio ---------------------------------------------------------------
        async void Startup()
        {
            int v = visit; var p = NewPage("Avvio", "I programmi che partono da soli quando accendi il PC. Spenti qui, si aprono solo quando li apri tu."); var top = new StackPanel(); p.Children.Add(top); StopStartRow(top, v); var card = Card(p, null);
            var items = await Load(() => StartupItem.All()); if (v != visit) return;
            foreach (var x in items)
            {
                var s = x; var t = s.AsMod(); bool on; try { on = !t.IsOn(); } catch (Exception e) { Row(card, s.Title, "Non riesco a leggerla: " + Plain(e), null); continue; }
                var tg = Toggle(s.Title, on, want => { t.Set(!want); changed = true; return null; }, () => !t.IsOn(), want => s.Title + (want ? " partirà da solo." : " non partirà più da solo.")); tg.IsEnabled = s.Locked == null;
                string info = s.Locked != null ? s.Locked : s.Missing ? "Il programma non c'è più: è un avanzo, puoi spegnerlo." : s.Advice != null ? s.Advice : s.Hive == "HKLM" ? "Vale per tutto il PC. Chiede la conferma di Windows." : "";
                Row(card, s.Title, info, Side(s.Locked == null && on && (s.Missing || s.Advice != null) ? Tag(s.Missing ? "Avanzo" : "Si può spegnere", "Warn") : null, tg));
            }
            if (items.Count == 0) Row(card, Icon("\uE73E", 18, "Good"), "Niente parte da solo", "L'avvio è già pulito.", null);
            var more = Card(p, null); Row(more, "Altri programmi all'avvio", "Le app del Microsoft Store si gestiscono dalle Impostazioni di Windows.", Btn("Apri Impostazioni", "Ghost", () => Launch("ms-settings:startupapps")));
        }

        // ---- Pulizia ---------------------------------------------------------------
        async void Cleaning()
        {
            int v = visit; var p = NewPage("Pulizia", "Avanzi e copie di comodo che i programmi rifanno o riscaricano quando servono. Desktop, Documenti, Immagini e Video non vengono toccati. Quello che cancelli qui non va nel cestino."); var card = Card(p, null); int shown = 0;
            foreach (var x in CleanTarget.All())
            {
                var t = x; var m = await Load(() => t.Measure()); if (v != visit) return; if (m.Files == 0) continue; shown++;
                var size = T(Size(m.Bytes), 14.5, "Text", true); size.VerticalAlignment = VerticalAlignment.Center; Button b = null;
                b = Btn("Cancella", "Ghost", async () =>
                {
                    if (Busy()) return;
                    var now = await Task.Run(() => t.Measure());
                    if (!await Ask("Cancello: " + t.Title + "?", Size(now.Bytes) + " in " + now.Files.ToString("N0", It) + " file, eliminati per sempre. " + t.Info, "Cancella per sempre", true)) return;
                    var r = await Task.Run(() => t.Clean(q => { string s = Size(q.Bytes); Win.Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => Say(t.Title + ": liberati " + s + "…", null))); }));
                    changed = true; var left = await Task.Run(() => t.Measure()); if (left.Files == 0) { size.Text = "Vuota"; b.Tag = "fatto"; } else size.Text = Size(left.Bytes);
                    Say(t.Title + ": liberati " + Size(r.Bytes) + "." + (r.Skipped == 0 ? "" : r.Skipped == 1 ? " Un file era in uso ed è rimasto." : " " + r.Skipped.ToString("N0", It) + " file erano in uso e sono rimasti."), true);
                });
                AutomationProperties.SetName(b, "Cancella: " + t.Title); Row(card, t.Title, t.Info, Side(size, b));
            }
            if (shown == 0) Row(card, Icon("\uE73E", 18, "Good"), "Già pulito", "Non c'è niente da cancellare.", null);
            var win = Card(p, "Con gli strumenti di Windows");
            long bin = await Load(() => Pc.RecycleBin()); if (v != visit) return;
            if (bin > 0) Row(win, "Cestino", "Contiene " + Size(bin) + ". Guarda cosa c'è dentro prima di svuotarlo.", Btn("Apri il cestino", "Ghost", () => Launch("shell:RecycleBinFolder")));
            Row(win, "Cosa occupa spazio", "Windows mostra app, giochi e cartelle più grandi, e può pulire i resti degli aggiornamenti.", Btn("Apri Archiviazione", "Ghost", () => Launch("ms-settings:storagesense")));
        }

        // ---- Aggiornamenti -----------------------------------------------------------
        async void News()
        {
            int v = visit; var p = NewPage("Aggiornamenti", "Cosa aspetta di essere aggiornato. Leggo quello che Windows sa già, senza collegarmi a niente."); var win = Card(p, "Windows"); var wait = Row(win, "Cerco…", "Di solito bastano pochi secondi.", null);
            var u = await Load(() => Updates.Read()); if (v != visit) return; win.Children.Clear();
            var check = Btn("Controlla adesso", "Ghost", () => { Task.Run(() => Updates.Forget()); Launch("ms-settings:windowsupdate-action"); }); AutomationProperties.SetName(check, "Controlla adesso con Windows Update"); var look = Look[u.Level]; Row(win, Icon(look[0], 18, look[1]), u.Title, u.Detail, check);
            foreach (var x in u.Pending) Row(win, x.Title, x.Info, null);
            if (u.Optional.Count > 0) { var opt = Card(p, "Facoltativi"); foreach (var x in u.Optional) Row(opt, x.Title, x.Info, null); Row(opt, "Se tutto funziona, puoi lasciarli stare", "Sono quasi sempre driver. Installane uno solo se quel pezzo del PC dà problemi.", Btn("Vedi in Windows", "Ghost", () => Launch("ms-settings:windowsupdate-optionalupdates"))); }
            var gpus = await Load(() => Gpu.Cards()); if (v != visit) return; var g = Card(p, "Scheda video");
            foreach (var x in gpus) { var c = x; Row(g, c.Name, c.Say, c.Page == null ? null : Btn("Pagina ufficiale", "Ghost", () => Launch(c.Page))); }
            if (gpus.Count == 0) Row(g, "Scheda video non leggibile", "Windows non mi ha dato queste informazioni.", null);
            else Row(g, "Il driver più nuovo non è sempre il migliore", "Se i giochi vanno bene, aspetta qualche settimana e leggi se altri segnalano problemi.", null);
            var apps = Card(p, "Programmi"); Row(apps, "App del Microsoft Store", "Lo Store aggiorna da solo, ma a volte resta indietro.", Btn("Apri lo Store", "Ghost", () => Launch("ms-windows-store://downloadsandupdates")));
            Row(apps, "Tutti gli altri", "Browser, Discord, Steam e giochi si aggiornano da soli quando li apri.", null);
        }

        // ---- Cronologia ----------------------------------------------------------------
        async void History()
        {
            int v = visit; var p = NewPage("Cronologia", "Tutto quello che OkCapo ha cambiato. Puoi annullare una cosa sola oppure tutto."); var kept = Store.All(); var list = new List<Mod>(); var did = Pilot.Did;
            // Si cercano lontano dalla finestra: alcune chiedono al driver o guardano i giochi installati.
            var found = await Load(() => Drs.Together(() => kept.Select(k => k.Id).Distinct().ToDictionary(k => k, k => { try { return Tuple.Create(Catalog.Find(k), false); } catch (Exception) { return Tuple.Create((Mod)null, true); } }))); if (v != visit) return; var card = Card(p, "Cambiate adesso");
            foreach (var g in kept.GroupBy(k => k.Id).OrderByDescending(g => g.Max(k => k.When)))
            {
                string id = g.Key; Mod t = found[id].Item1; bool busy = found[id].Item2;
                if (busy || t == null && id.StartsWith("schermo|", StringComparison.Ordinal)) { Row(card, busy ? "Una modifica che adesso non riesco a leggere" : "La frequenza di uno schermo che ora è staccato", busy ? "Riprova tra poco: il valore di prima è al sicuro." : "Ricollega lo schermo e torna qui: il valore di prima è al sicuro.", null); continue; }
                if (t == null) { Row(card, "Una modifica che non trovo più", "Il programma a cui si riferiva adesso non c'è. Se torna, la puoi annullare da qui. Se la togli dalla lista, non più.", Btn("Togli dalla lista", "Ghost", async () => { if (await Ask("Togliere questa modifica dalla lista?", T("Dimentico il valore che c'era prima: dopo non si può più rimettere.", 14.5, "Muted", false), "Toglila", true, "Lasciala")) { Store.Forget(id); Go("cronologia"); } })); continue; }
                list.Add(t); Row(card, t.Title, (did.Contains(id) ? "Fatta da OkCapo il " : "Cambiata il ") + g.Max(k => k.When).ToString("d MMMM 'alle' HH:mm", It) + "." + (t.Admin ? " Chiede la conferma di Windows." : ""), Btn("Rimetti com'era", "Ghost", async () =>
                {
                    if (Busy()) return; int alone = await Task.Run(() => t.Restore()); changed = true;
                    if (alone > 0)
                    {
                        bool again = await Ask("Qualcosa è cambiato dopo OkCapo", T("Alcuni valori non sono più come li avevo lasciati. Vuoi rimettere lo stesso quelli che c'erano prima di OkCapo?", 14.5, "Muted", false), "Rimetti lo stesso", false, "Lascia così");
                        if (again) alone = await Task.Run(() => t.Restore(true)); else Store.Forget(id);
                    }
                    Go("cronologia"); Say(alone == 0 ? t.Title + ": rimesso com'era." : t.Title + ": qualcosa è rimasto com'è adesso.", true);
                }));
            }
            if (kept.Count == 0) Row(card, "Niente da annullare", "Le modifiche che fai compaiono qui.", null);
            if (list.Count > 1)
            {
                var all = Btn("Rimetti tutto com'era", "Ghost", async () =>
                {
                    if (!await Ask("Rimetto tutto com'era?", "Riporto al valore di prima: " + string.Join(", ", list.Select(t => t.Title).ToArray()) + ".", "Rimetti tutto", false)) return;
                    if (Busy()) return; var r = await Task.Run(() => Mod.Many(list, true, null)); changed = true; Go("cronologia");
                    if (r.Failed.Count == 0) Say("Tutto rimesso com'era." + (r.LeftAlone > 0 ? " Qualcosa era stato cambiato dopo, fuori da OkCapo, e l'ho lasciato com'è: lo trovi ancora qui." : ""), true);
                    else { Say(r.Done.Count + (r.Done.Count == 1 ? " rimessa, " : " rimesse, ") + r.Failed.Count + " no.", false); await Ask("Queste non sono riuscite", T(string.Join("\n\n", r.Failed.ToArray()), 14.5, "Muted", false), "Ho capito", false, null); }
                }); all.HorizontalAlignment = HorizontalAlignment.Left; all.Margin = Gap(0, -10, 0, 30); p.Children.Add(all);
            }
            var log = Store.ReadLog(5000).Where(x => !x[1].StartsWith("ERRORE")).Take(40).ToList(); if (log.Count == 0) return; var diary = Card(p, "Diario");
            foreach (var x in log) { DateTime d; bool ok = DateTime.TryParseExact(x[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d); var when = T(ok ? d.ToString("d MMM, HH:mm", It) : x[0], 13, "Muted", false); var r = Row(diary, x[1], null, when); r.Title.FontWeight = FontWeights.Normal; r.Title.FontSize = 14; ((Grid)r.Box.Child).Margin = Gap(0, 8, 0, 8); }
        }

        // ---- Impostazioni ----------------------------------------------------------------
        void Options()
        {
            var p = NewPage("Impostazioni", null); ((FrameworkElement)p.Children[0]).Margin = Gap(0, 0, 0, 20); var style = Card(p, "Aspetto"); Row(style, "Colore", "Cambia subito.", Swatches());
            Row(style, "Animazioni", "Il logo che gira, il voto che sale, le scritte che arrivano." + (SystemParameters.ClientAreaAnimation ? "" : " In Windows le hai spente: qui le accendi solo per OkCapo."), Toggle("Animazioni di OkCapo", !Moto.Fermo, on => { Moto.Scegli(on); return null; }, () => !Moto.Fermo, on => on ? "Animazioni accese." : "Animazioni spente."));
            var care = Card(p, "Chi decide"); Row(care, "Pensa a tutto tu", "Un sì solo: controllo, sistemo, preparo il PC quando giochi e ricontrollo ogni settimana. File e giochi non li tolgo mai da sola. Quello che cambio si annulla in Cronologia.",
                Pilot.On ? Btn("Spegni", "Ghost", async () => { await Task.Run(() => Pilot.TurnOff()); Go("impostazioni"); Say("Spento: gli interruttori sono tornati com'erano prima.", true); }) : Btn("Accendi", "Primary", async () => { await PilotAsk(); if (Here == "impostazioni") Go("impostazioni"); }));
            var guard = Card(p, "Sempre accesa");
            Row(guard, "Accendi OkCapo col PC", "Senza finestra: resta una piccola icona vicino all'orologio, pronta. Con un doppio clic si apre. Intanto fa da guardiano: controlla ogni tanto spazio, salute del disco, antivirus, temperatura della scheda video, blocchi e aggiornamenti. Parla solo se serve: al massimo una volta al giorno, salvo le cose urgenti, e mai mentre un gioco o un video è a schermo intero." + (Guard.Notices ? "" : " Su questo PC gli avvisi di Windows sono spenti: cambierà solo la sua icona.") + (Installer.IsInstalled ? "" : " Accendendolo installo anche OkCapo, così resta al suo posto."),
                Toggle("Guardiano", Guard.Enabled, want => { if (want) Guard.Enable(); else Guard.Disable(); return null; }, () => Guard.Enabled, want => want ? "OkCapo si accende col PC: la trovi vicino all'orologio." : "OkCapo non si accende più da sola."));
            bool piloted = Pilot.On; Row(guard, piloted ? "Un controllo alla settimana" : "Un controllo al mese", (piloted ? "Quando nessuno usa il PC, OkCapo ricontrolla e sistema da sola." : "Se passano trenta giorni dall'ultimo controllo, OkCapo lo rifà da sola quando nessuno usa il PC e ti dice com'è andata. Guarda e basta: non cambia niente.") + (Guard.Enabled ? "" : " Serve OkCapo accesa col PC."),
                Toggle("Un controllo al mese", Month.On, want => { Month.On = want; return null; }, () => Month.On, want => want ? piloted ? "Ogni settimana ricontrollo da sola." : "Una volta al mese rifaccio il controllo da sola." : "Il controllo lo fai partire solo tu."));
            if (!piloted) Row(guard, "Dopo il controllo sistema da solo", "Quando finisce “Controlla il PC”, OkCapo fa subito le cose che ti proporrebbe con la spunta. " + "I file da cancellare e i giochi da togliere te li chiede sempre. Quello che fa da solo si annulla in Cronologia.",
                Toggle("Dopo il controllo sistema da solo", After == "si", want => { After = want ? "si" : "no"; return null; }, () => After == "si", want => want ? "Dopo ogni controllo sistemo da solo." : "Dopo il controllo aspetto che tu prema “Fai tutto tu”."));
            var app = Card(p, "OkCapo su questo PC"); bool inst = Installer.IsInstalled; var there = Installer.Version; VersionRow(app);
            Row(app, inst ? "Installato" : "Mettilo nel menu Start e sul desktop", inst ? "Hai i collegamenti nel menu Start e sul desktop." : "Copio OkCapo in una cartella fissa, creo i collegamenti e la accendo col PC, senza finestra. Si toglie da qui.", inst ? Btn("Disinstalla", "Ghost", () => Uninstall()) : Btn("Installa", "Ghost", async () => { await Task.Run(() => Guard.Enable()); Go("impostazioni"); Say("Fatto: trovi OkCapo sul desktop, nel menu Start e vicino all'orologio.", true); }));
            if (Installer.Different) Row(app, there != null && there > Latest.Mine ? "La copia installata è più nuova di questa" : "La copia installata è diversa da questa", there != null && there > Latest.Mine ? "Installata: " + there.ToString(2) + ". Questa: " + Latest.Mine.ToString(2) + ". Con questo pulsante torneresti indietro." : "Metto questa, la " + Latest.Mine.ToString(2) + ", al posto di quella installata.", Btn(there != null && there > Latest.Mine ? "Torna a questa" : "Aggiorna", there != null && there > Latest.Mine ? "Ghost" : "Primary", async () => { await Task.Run(() => Installer.Install()); Go("impostazioni"); Say("Fatto: la copia installata è uguale a questa.", true); }));
            Row(app, "Avvisami quando esce una versione nuova", "Una volta al giorno OkCapo guarda la sua pagina su GitHub. Se c'è una versione nuova te lo dice.", Toggle("Avviso di versione nuova", Latest.On, on => { Latest.Wish = on ? "si" : "no"; return null; }, () => Latest.On, on => { ShowWho(); return on ? "Ti avviso quando esce una versione nuova." : "Non guardo più se ci sono versioni nuove."; }));
            if (Renew.Ready) Row(app, "Aggiornati da sola", "Scarico la versione nuova, controllo la firma e la metto quando la finestra è chiusa e non stai giocando. " + (Guard.Enabled ? "Se è spento, ti avviso e premi tu." : "Serve OkCapo accesa col PC: adesso è spenta, quindi ti avviso e premi tu."),
                Toggle("Aggiornati da sola", Latest.Self, on => { Latest.Alone = on ? "si" : "no"; if (on) Latest.Wish = "si"; return null; }, () => Latest.Self, on => on ? "Da adesso mi aggiorno da sola." : "Non mi aggiorno più da sola: se esce una versione nuova ti avviso."));
            var me = Card(p, "Profilo");
            Row(me, Profile.Nick, "Il profilo sta solo su questo PC.", Btn("Rifai le domande", "Ghost", () => { Profile.Finished = false; Questions(0); }));
            Row(me, "Resta collegato", "Se lo spegni, OkCapo chiede la password ogni volta che si apre.", Toggle("Resta collegato", Profile.StayIn, on => { Profile.StayIn = on; return null; }, () => Profile.StayIn, on => on ? "Non chiederò più la password." : "La prossima volta chiederò la password."));
            PhotoCard(p); var priv = Card(p, "Cosa esce dal tuo PC");
            Row(priv, Tally.On ? "Solo il conteggio" : "Nessun dato tuo", (Tally.On ? "Mando un numero a caso, la versione, se hai un profilo, i giorni e i minuti d'uso. Nient'altro. " : "OkCapo non manda i tuoi dati a nessuno. ") + "Se l'avviso di versione nuova è acceso, una volta al giorno, e quando premi “Cerca adesso”, chiedo alla pagina di OkCapo su GitHub qual è l'ultima, senza dire niente del PC: GitHub vede il tuo indirizzo internet, come ogni sito. Se premi “Aggiorna”, o se mi hai detto di aggiornarmi da sola, scarico da lì la versione nuova. " + (Foto.Lit ? "“Foto dei giochi” è accesa: se una foto manca la chiedo al negozio ufficiale (Steam, Epic, Microsoft o GOG), che vede quale gioco è e il tuo indirizzo internet. Per i giochi Riot non chiedo niente. " : "") + "Il test della rete parte solo se lo premi. " + (Wire.On ? "“Guarda anche la rete” è accesa: mentre giochi, ogni due secondi, un segnale vuoto va al tuo router e uno a Cloudflare, e a Google se il primo non risponde bene. Si spegne in “Mentre giochi”. " : "") + "Altri pulsanti aprono pagine di Windows o siti ufficiali, sempre quando li premi tu.", null); CountRow(priv);
            Row(priv, "Cosa tocco e cosa no", "Cosa guardo, cosa posso cambiare e cosa non tocco mai.", Btn("Leggi", "Ghost", async () => { var said = new StackPanel(); Promise(said); await Ask("Cosa tocco e cosa no", said, "Ho capito", false, null); }));
            Row(priv, "Il diario e i valori di prima", "Sono file di testo in una cartella del tuo profilo.", Btn("Apri la cartella", "Ghost", () => { Directory.CreateDirectory(Store.Dir); Launch(Store.Dir); }));
            var about = T("OkCapo " + typeof(Installer).Assembly.GetName().Version.ToString(2) + ". Fatto per gli amici, gratis.\nLe immagini e i nomi dei giochi sono dei loro proprietari. OkCapo non è collegata a Steam, Epic, Microsoft, Riot, Rockstar o altri, e non è approvata da loro.", 13, "Muted", false); about.MaxWidth = 700; about.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(about);
        }
        // I colori fra cui scegliere: ogni quadratino e la finestra in piccolo, con il menu, la testata, la pagina e il pulsante.
        RadioButton swatch;
        UIElement Swatches()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = Gap(0, 0, -18, 0) }; swatch = null;
            foreach (var x in Tema.Nomi)
            {
                string name = x, word = x == "blu" ? "Blu notte" : char.ToUpper(x[0], It) + x.Substring(1); Func<int, System.Windows.Media.Brush> c = rgb => Tinte.Pieno(Tema.Campione(name, rgb));
                var mini = new Grid { Width = 72, Height = 44, Background = c(0x0B2D21) }; mini.Children.Add(new Border { Height = 24, Background = c(0x184D39), VerticalAlignment = VerticalAlignment.Top }); mini.Children.Add(new Border { Width = 17, Background = c(0x07231A), HorizontalAlignment = HorizontalAlignment.Left });
                mini.Children.Add(new Border { Width = 18, Height = 7, CornerRadius = new CornerRadius(1.5), Background = B("Now"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = Gap(24, 9, 0, 0) });
                var r = new RadioButton { Style = S("Swatch"), GroupName = "colore", Content = mini, Tag = word, IsChecked = name == Tema.Nome }; AutomationProperties.SetName(r, "Colore " + word); if (name == Tema.Nome) swatch = r;
                r.Checked += (s, e) => Win.Dispatcher.BeginInvoke(new Action(() => Dress(name))); row.Children.Add(r);
            }
            return row;
        }
        async Task Uninstall()
        {
            int changes = Store.All().Select(k => k.Id).Distinct().Count();
            if (changes > 0 && !await Ask("Prima di togliere OkCapo", (changes == 1 ? "C'è una modifica ancora attiva." : "Ci sono " + changes + " modifiche ancora attive.") + " Restano come sono. Se vuoi annullarle, fallo prima in Cronologia.", "Continua", false)) return;
            if (!await Ask("Disinstallo OkCapo?", "Tolgo il guardiano, i collegamenti e la copia installata." + (Permit.On ? " Windows ti chiede una conferma: serve a togliere il permesso della misura." : "") + " Il profilo, le partite e l'elenco delle modifiche restano, così se lo rimetti puoi ancora annullarle.", "Disinstalla", true)) return;
            await Task.Run(() => Installer.Remove()); if (Installer.RunningInstalled) { await Ask("Quasi finito", "Un programma aperto non può cancellare se stesso. Adesso OkCapo si chiude e ti apro la cartella: metti “OkCapo” nel Cestino.", "Va bene", false); Installer.ShowLeftover(); Win.Close(); return; } Go("impostazioni"); Say("OkCapo è stato tolto dal menu Start e dal desktop.", true);
        }
        // All'apertura: rimette a posto cio che era rimasto lento dopo una chiusura improvvisa.
        void Announce()
        {
            Task.Run(() => { string back = null; Matches.Honest(); try { Turbo.Recover(); back = Round.Back(Round.Recover()); } catch (Exception e) { Plain(e); } try { string told = Guard.ByDefault(); Guard.Repair(); if (back != null) told = back; if (told != null) Win.Dispatcher.BeginInvoke(new Action(() => Say(told, true))); } catch (Exception e) { Plain(e); } LookForNew(); });
        }
    }
}
