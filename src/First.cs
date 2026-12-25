using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace OkCapoApp
{
    // Una cosa sola da fare, in cima a Gioca. E la promessa di cosa si tocca e cosa no.
    public partial class MainUi
    {
        class Todo { public string Title, Info, Button, Done; public Action Go; public Func<string> Fix; }

        // Il guaio piu importante trovato dal controllo del PC: resta scritto anche quando l'app si chiude. I dischi vengono sempre prima.
        static void Remember(ScanResult r)
        {
            var f = r == null ? null : r.Findings.Where(x => (x.Level == Level.Advice || x.Level == Level.Problem) && x.Points > 0 && (x.Check == "salute-dischi" || Levers.Contains(x.Check))).OrderByDescending(x => x.Check == "salute-dischi").ThenByDescending(x => x.Level == Level.Problem).ThenByDescending(x => x.Points).FirstOrDefault();
            Store.SetPref("prima-cosa", f == null ? null : f.Check + "\t" + f.Points.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\t" + One(f.Title) + "\t" + One(f.Detail));
        }
        static string One(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        // Le modifiche sulla scheda video che si possono fare per questo gioco. Lontano dalla finestra: chiede al driver.
        class Boost { public Mod Card, Strong; public bool CardOn, StrongOn, Wrong, Busy, Shed, Guarded, Yours; } // Shed = c'e da togliere la bassa latenza messa da OkCapo; Guarded = il gioco ha BattlEye; Yours = la bassa latenza l'ha accesa la persona
        static Boost BoostOf(Game g) { if (g == null) return new Boost(); bool guarded = Drs.Here && Shield.BattlEye(g); return Drs.Together(() => BoostNow(g, guarded)); } // la cartella si guarda prima: mentre si cerca, il driver resta libero per gli altri
        static Boost BoostNow(Game g, bool guarded)
        {
            var b = new Boost();
            b.Guarded = guarded; try { b.Card = Drs.For(g); Drs.Follow(b.Card); b.CardOn = b.Card != null && b.Card.IsOn(); b.Shed = b.Guarded && Drs.Sheds(b.Card); b.Busy = b.Card == null && Drs.Busy(g.Id); } catch (Exception e) { Plain(e); b.Card = null; }
            try { if (Force.Two) { b.Strong = Force.Strong(g.Id, g.Title); b.StrongOn = b.Strong != null && b.Strong.IsOn(); b.Wrong = b.Strong != null && !b.StrongOn && Force.Wrong(g.Id); } } catch (Exception e) { Plain(e); b.Strong = null; } return b;
        }

        // In ordine di quanto conta. ok raccoglie quello che e gia a posto, per dirlo in una riga sola.
        List<Todo> Todos(Game g, View w, FpsResult last1, Lag lag, List<string> ok)
        {
            var l = new List<Todo>(); int bad = w.Tunes.Count(t => !t.Good); var s = Store.Pref("prima-cosa", "").Split('\t'); int pts = 0; bool lever = s.Length == 4 && int.TryParse(s[1], out pts);
            if (lever && s[0].StartsWith("mod-", StringComparison.Ordinal)) try { var m = Catalog.Find(s[0].Substring(4)); if (m == null || m.IsOn()) lever = false; } catch (Exception) { } // gia sistemata dopo il controllo
            Action look = async () => { try { int i = Scanner.Checks.FindIndex(c => c.Id == s[0]); Go("pc"); if (last == null) await StartScan(true); if (last != null && Here == "pc" && i >= 0) Reveal(i); } catch (Exception e) { Plain(e); } }; Func<Todo> held = () => new Todo { Title = s[2], Info = s[3], Button = "Come si fa", Go = look };
            if (lever && s[0] == "salute-dischi") l.Add(held());
            var lost = playing ? new List<string>() : Sweep.Lost(); if (lost.Count > 0) l.Add(new Todo { Title = "Riapri le pagine di prima", Info = "Avevo chiuso " + string.Join(" e ", lost.ToArray()) + " per farti giocare, e non ho potuto " + (lost.Count == 1 ? "riaprirlo" : "riaprirli") + ". Le pagine sono ancora lì.", Button = "Riapri", Go = async () => { int n = await Task.Run(() => Sweep.Restore()); Go("gioca"); Say(n > 0 ? "Riaperto. Se manca qualche pagina, premi insieme Ctrl, Maiusc e T." : "Non sono riuscito a riaprirlo. Aprilo tu e premi Ctrl, Maiusc e T: le pagine tornano.", n > 0); } });
            try { foreach (var f in Slide.Fallen().Take(1)) { var ff = f; l.Add(new Todo { Title = ff.Title, Info = ff.Info, Button = "Come si sistema", Go = async () => { try { bool mine = false; var said = new StackPanel(); said.Children.Add(T(ff.Info + (ff.Key == "banchi" ? "" : " Si rimette dal BIOS. Il controllo del PC ti dice se conviene e, quando può, ti mostra i passi."), 14.5, "Muted", false)); var keep = Btn("L'ho voluto io, non dirmelo più", "Ghost", () => { mine = true; Answer(false); }); keep.HorizontalAlignment = HorizontalAlignment.Left; keep.Margin = Gap(0, 16, 0, 0); said.Children.Add(keep); if (await Ask(ff.Title, said, "Apri il controllo", false, "Dopo")) Go("pc"); else if (mine) { await Task.Run(() => Slide.Accept(ff.Key)); Go("gioca"); } } catch (Exception e) { Plain(e); } } }); } } catch (Exception e) { Plain(e); }
            try { var ram = RamTodo(); if (ram != null) l.Add(ram); } catch (Exception e) { Plain(e); }
            // Quanta memoria ha usato il gioco l'ultima volta, contro quella libera adesso.
            int took; if (!playing && !w.Away && int.TryParse(Store.Pref("ram-di|" + g.Id, ""), out took) && took > 1024) { long all, free; Native.Memory(out all, out free); long lack = took - (free >> 20); if (lack > 512) l.Add(new Todo { Title = "Libera un po' di memoria prima di giocare", Info = "L'ultima volta " + g.Title + " ne ha usati circa " + (took / 1024.0).ToString("0", It) + " GB, e adesso ne restano liberi " + (free / 1073741824.0).ToString("0", It) + ". Chiudi il browser e i programmi che non ti servono.", Button = "Vedi quali", Go = () => Go("mentre") }); }
            int juice = Juice.State; if (juice != 0) l.Add(new Todo { Title = Juice.Title(juice), Info = Juice.Why(juice), Button = "Ricontrolla", Go = () => Go("gioca") });
            var shut = Fresh_(g.Id); if (shut != null) l.Add(new Todo { Title = shut.Title(g.Title), Info = shut.Why, Button = "Cosa fare", Go = () => Go("partita") });
            if (last == null && Store.Pref("voto", "").Length == 0) l.Add(new Todo { Title = "Controlla il PC", Info = "Pochi secondi: guardo se qualcosa frena i giochi. Non cambio niente.", Button = "Controlla", Go = () => Go("pc") });
            if (w.Boost.Wrong) l.Add(new Todo { Title = g.Title + " usa la scheda video sbagliata", Info = "Disegna con quella integrata, che è molto più lenta. Lo dico a Windows: vale dalla prossima volta che lo apri.", Button = "Sistema", Fix = () => { Force.Strong(g.Id, g.Title).Set(true); Force.Settle(g.Id); return "Fatto. Se il gioco è aperto, chiudilo e riaprilo."; } });
            if (lever && s[0] != "salute-dischi" && pts >= 4) l.Add(held());
            if (bad > 0) l.Add(new Todo { Title = bad == 1 ? "Una impostazione da cambiare" : bad + " impostazioni da cambiare", Info = "Nel gioco: " + string.Join(", ", w.Tunes.Where(t => !t.Good).Take(3).Select(t => t.Name.ToLower(It)).ToArray()) + ".", Button = "Guarda", Go = () => Go("dentro") }); else if (w.Tunes.Count > 0) ok.Add(w.Tunes.Count < 5 ? "impostazioni che leggo" : "impostazioni del gioco");
            if (!Shy(g)) { if (!(Permit.On && Measure)) l.Add(new Todo { Title = "Misura le tue partite", Info = "Così ti dico cosa frena il gioco e perché gli FPS scendono.", Button = "Accendi", Go = () => Go("mentre") }); else ok.Add("misura"); }
            if (w.Boost.Shed) l.Add(new Todo { Title = w.Boost.Card.Title, Info = Shield.OffWhy, Button = "Guarda", Go = () => Go("dentro") });
            else if (w.Boost.Card != null) { if (!w.Boost.CardOn) l.Add(new Todo { Title = "Prepara la scheda video", Info = w.Boost.Guarded ? "Una voce NVIDIA, solo per questo gioco: immagini più regolari." : "Due voci NVIDIA, solo per questo gioco: immagini più regolari e meno ritardo.", Button = "Guarda", Go = () => Go("dentro") }); else ok.Add("scheda video"); }
            if (lever && s[0] != "salute-dischi" && pts < 4) l.Add(held());
            if (last1 != null && last1.State.Length > 0 && last1.State != "misto") l.Add(new Todo { Title = Brake.Title(last1.State), Info = "Ti dico cosa cambiare.", Button = "Guarda", Go = () => Go("partita") });
            if (lag == null || !lag.KnowsMouse) l.Add(new Todo { Title = "Prova il tuo mouse", Info = "Dieci secondi per capire se aggiunge ritardo.", Button = "Prova", Go = () => Go("ritardo") }); else ok.Add("mouse"); return l;
        }
        void Better(Panel right, Game g, View w, FpsResult last1, Lag lag)
        {
            var ok = new List<string>(); var l = Todos(g, w, last1, lag, ok); var first = l.FirstOrDefault(); var hr = H(first == null ? "Non c'è altro da fare" : "La prima cosa da fare", 19); hr.Margin = Gap(0, 0, 0, 10); AutomationProperties.SetHeadingLevel(hr, AutomationHeadingLevel.Level2); right.Children.Add(hr);
            if (first == null) { var t = T("Per " + g.Title + " il PC è già pronto. Se cambia qualcosa te lo scrivo qui.", 15.5, "OnBand", false); t.Margin = Gap(0, 0, 0, 12); right.Children.Add(t); }
            else
            {
                var t = T(first.Title, 17.5, "Text", true); right.Children.Add(t); var i = T(first.Info, 15, "OnBand", false); i.Margin = Gap(0, 4, 0, 14); right.Children.Add(i);
                var b = first.Fix == null ? Btn(first.Button, "Primary", first.Go) : Btn(first.Button, "Primary", async () => { string said = await Task.Run(first.Fix); changed = true; Go("gioca"); Say(said, true); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = Gap(0, 0, 0, 16); AutomationProperties.SetName(b, first.Button + ": " + first.Title); right.Children.Add(b);
            }
            var rest = new StackPanel(); right.Children.Add(rest); foreach (var x in l.Skip(1).Take(2)) { var y = x; Link_(rest, "\uE7BA", "Now", y.Title, null, null, y.Go ?? (() => Go("dentro"))); }
            Link_(rest, "\uE9F5", "Text", "Mentre giochi", w.Thief.Length > 0 ? "L'ultima volta lavorava " + w.Thief : "Cosa si chiude, cosa resta e cosa si misura", null, () => Go("mentre"));
            Link_(rest, "\uE962", "Text", "Input lag", "Quanto ritardo hanno i comandi, e la prova del mouse", null, () => Go("ritardo"));
            if (ok.Count > 0) { var row = new DockPanel { Margin = Gap(0, 14, 0, 0) }; var tick = Icon("\uE73E", 15, "Good"); tick.Width = 38; tick.TextAlignment = TextAlignment.Left; tick.VerticalAlignment = VerticalAlignment.Top; tick.Margin = Gap(0, 3, 0, 0); row.Children.Add(tick); row.Children.Add(T("A posto: " + string.Join(", ", ok.ToArray()) + ".", 14.5, "Muted", false)); right.Children.Add(row); }
        }

        // Sotto il grafico: cosa si e contato. Le righe sottili sono i punti dove c'era un menu.
        TextBlock OnlyPlay(string id, Left l) { var t = T(OkCapoApp.Left.Say(id, l) + (l != null && l.Cuts.Count > 0 && l.Cuts.Count <= 20 ? l.Cuts.Count == 1 ? " La riga tratteggiata segna dove." : " Le righe tratteggiate segnano dove." : ""), 14.5, "Muted", false); t.TextWrapping = TextWrapping.Wrap; t.Margin = Gap(46, 8, 0, 4); return t; }
        // Sotto il grafico: perche nel momento peggiore gli FPS sono scesi.
        UIElement WhyLow(string id)
        {
            var d = Drop.Load(id).FirstOrDefault(); if (d == null || d.Cause.Length == 0) return null; var t = T("", 15, "OnBand", false); t.Inlines.Add(new Run("Perché è sceso a " + d.Fps.ToString("0", It) + "? ") { Foreground = B("Text"), FontWeight = FontWeights.Medium });
            t.Inlines.Add(new Run(Reason(d) + " " + d.Then)); t.Margin = Gap(46, 8, 0, 18); return t;
        }
        static string Reason(Drop d) { string w = d.Why; return d.Clear ? "Motivo probabile: " + w + "." : w.Substring(0, 1).ToUpper(It) + w.Substring(1) + "."; }
        void DropsCard(Panel p, string id)
        {
            var l = Drop.Load(id).Where(d => d.Cause.Length > 0).ToList(); if (l.Count == 0) return; var c = Card(p, l.Count == 1 ? "Perché gli FPS sono scesi" : "Perché gli FPS sono scesi, nei momenti peggiori");
            foreach (var d in l) Row(c, d.Clear ? Icon("\uE7BA", 18, "Warn") : Icon("\uE946", 18, "Muted"), d.Fps.ToString("0", It) + " FPS al minuto " + d.Minute, (Reason(d) + " " + d.Then).Trim(), null);
        }

        // Le voci della scheda video nella pagina del gioco.
        void CardRows(Panel left, Boost b)
        {
            if (b.Card == null && b.Strong == null && !b.Busy && !b.Yours) return; var c = Card(left, "Scheda video"); if (b.Busy) Row(c, "C'è già un profilo per questo gioco", "Nel Pannello di controllo NVIDIA qualcuno ha già scelto le impostazioni di questo gioco: le lascio come sono.", null);
            Action<Mod, bool, string> add = (m, on, more) => Row(c, m.Title, m.Info + " " + more, Toggle(m.Title, on, want => { m.Set(want); changed = true; return null; }, m.IsOn, want => (want ? "Fatto: " : "Annullato: ") + m.Title + ". Vale dalla prossima volta che apri il gioco."));
            if (b.Yours) Row(c, Icon("\uE7BA", 18, "Warn"), Shield.Yours[0], Shield.Yours[1], null);
            if (b.Shed) { var shed = b.Card; Row(c, Icon("\uE7BA", 18, "Warn"), shed.Title, shed.Info + " Vale dalla prossima volta che apri il gioco.", Btn("Togli", "Ghost", async () => { await Task.Run(() => shed.Set(true)); changed = true; Go("dentro"); Say("Fatto: bassa latenza NVIDIA tolta. Vale dalla prossima volta che apri il gioco.", true); })); }
            if (b.Strong != null) add(b.Strong, b.StrongOn, ""); if (b.Card != null && !b.Shed) add(b.Card, b.CardOn, (b.Guarded ? "Dà soprattutto immagini più regolari, non tanti FPS in più." : "Dà soprattutto immagini più regolari e meno ritardo, non tanti FPS in più.") + " Mentre giochi la scheda consuma e scalda un po' di più. Vale dalla prossima volta che apri il gioco.");
        }
        // La strada ufficiale per chiedere di piu alla scheda video. Se conviene lo decide Gate.Worth, non questa riga.
        void TuningRow(Panel c, string card)
        {
            var t = Gate.For(card); if (t == null) return; const string title = "Puoi chiedere di più alla scheda video";
            Row(c, title, t.Info, Side(Btn("Come si fa", "Ghost", () => Steps(title, t.Why, t.Steps, t.Link, t.LinkText)), Btn("Già fatto", "Plain", () => { Store.SetPref(Gate.Done, card); Go("partita"); Say("Va bene, per questa scheda non te lo dico più.", true); })));
        }

        // Cosa guarda, cosa cambia, cosa non tocca mai. Le stesse parole al primo avvio e in Impostazioni.
        void Promise(Panel p)
        {
            var all = new[] {
                new[] { "\uE7B3", "Guardo", "I componenti, le impostazioni di Windows, i programmi aperti, i giochi installati e gli errori che Windows e FiveM si scrivono quando un gioco si chiude. Se misuri gli FPS, anche il diario che alcuni giochi scrivono da soli, per sapere quando sei in partita. Resta tutto sul tuo PC." },
                new[] { "\uE70F", Pilot.On ? "Cambio solo quello che si può annullare" : "Cambio solo quello che scegli tu", "Impostazioni di Windows, della scheda video, di FiveM e Minecraft. Prima di ogni modifica salvo com'era." },
                new[] { "\uE72E", "Non tocco mai", "Password, foto e documenti. Antivirus, antitrucchi, i processi di FiveM e i servizi che i server controllano. Non entro mai in un gioco aperto." },
                new[] { "\uE7A7", "Si torna indietro", "Le impostazioni che cambio sono in Altro, Cronologia, e si annullano da lì. OkCapo si toglie da Impostazioni. Solo i file inutili che scegli di cancellare non tornano." } };
            foreach (var x in all) { var g = new Grid { Margin = Gap(0, 0, 0, 16) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var ic = Icon(x[0], 20, "Now"); ic.HorizontalAlignment = HorizontalAlignment.Left; ic.VerticalAlignment = VerticalAlignment.Top; ic.Margin = Gap(0, 3, 0, 0); g.Children.Add(ic); var s = new StackPanel(); s.Children.Add(T(x[1], 16, "Text", true)); s.Children.Add(T(x[2], 14.5, "OnBand", false)); Grid.SetColumn(s, 1); g.Children.Add(s); p.Children.Add(g); }
        }
    }
}
