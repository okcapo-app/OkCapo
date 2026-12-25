using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace OkCapoApp
{
    // Come si vede "Abbassa i processi": il riquadro in cima a "Mentre giochi", la riga nella pagina Gioca, la domanda che si fa una volta sola e il clic che ferma chi parte con Windows.
    public partial class MainUi
    {
        const string LowerName = "Abbassa i processi", LowerSafe = "Non tocco FiveM, le chiamate, la musica accesa e l'antivirus.";
        bool lowering; Action<string> lowerTell; Action lowerDone; // chi sta mostrando il lavoro adesso: il riquadro o la riga di Gioca
        HashSet<string> picks; // le scelte che la pagina aperta ha in mano: dopo la domanda si aggiornano, se no un interruttore riscriverebbe quelle vecchie
        void Repick() { var l = picks; if (l != null) lock (l) { l.Clear(); l.UnionWith(Sweep.Picked); } }
        static string Procs_(int n) { return Count(n, "processo", "processi"); }

        // ---- il riquadro in cima a "Mentre giochi"
        class LowerBox { public StackPanel Nums, Facts, More; public Grid Bar; public WrapPanel Key; public TextBlock Line; public ProgressBar Busy; public Button Go; }
        StackPanel Huge(string value, string what, string brush)
        {
            var s = new StackPanel { Margin = Gap(0, 0, 40, 0) }; s.Children.Add(new TextBlock { Text = value, FontFamily = new FontFamily("Bahnschrift SemiCondensed, Bahnschrift, Segoe UI"), FontStretch = FontStretches.Condensed, FontWeight = FontWeights.SemiBold, FontSize = 64, Foreground = B(brush), LineHeight = 66, LineStackingStrategy = LineStackingStrategy.BlockLineHeight }); s.Children.Add(T(what, 15, "OnBand", false)); return s;
        }
        LowerBox NewLower(Panel p, Game g0)
        {
            var b = new LowerBox { Nums = new StackPanel { Orientation = Orientation.Horizontal }, Facts = new StackPanel(), More = new StackPanel(), Bar = new Grid { Height = 10, Margin = Gap(0, 22, 0, 12), Visibility = Visibility.Collapsed }, Key = new WrapPanel(), Line = T("", 16, "OnBand", false), Busy = new ProgressBar { Style = S("Bar"), IsIndeterminate = true, Visibility = Visibility.Collapsed, Margin = Gap(0, 16, 0, 0) } };
            var all = new StackPanel(); var top = new Grid(); top.ColumnDefinitions.Add(new ColumnDefinition()); top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); top.Children.Add(new Viewbox { Child = b.Nums, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = Gap(0, 0, 16, 0) }); b.Go = Act("\uE74B", LowerName, "Big", null, () => Lower(g0)); b.Go.FontSize = 18; b.Go.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(b.Go, 1); top.Children.Add(b.Go);
            b.Line.Margin = Gap(0, 16, 0, 0); AutomationProperties.SetName(b.Busy, "Sto lavorando"); AutomationProperties.SetLiveSetting(b.Line, AutomationLiveSetting.Polite); foreach (UIElement x in new UIElement[] { top, b.Bar, b.Key, b.Line, b.Busy, b.Facts, b.More }) all.Children.Add(x);
            p.Children.Add(new Border { Background = B("Panel"), CornerRadius = new CornerRadius(8), Padding = Gap(30, 24, 30, 26), Margin = Gap(0, 4, 0, 36), Child = all }); b.Nums.Children.Add(Huge("…", "processi aperti", "Text")); b.Line.Text = "Chiudo i programmi che non ti servono mentre giochi e te li riapro alla fine. " + LowerSafe; return b;
        }
        // Cosa torna da solo alla fine. Niente = nessuno di questi.
        static string LowerEnd(List<Fewer.One> l) { var hand = l.Where(x => !x.Returns).Select(x => x.Title).ToList(); return hand.Count == 0 ? (l.Count == 1 ? "te lo riapro alla fine" : "te li riapro alla fine") : hand.Count == l.Count ? null : "alla fine te li riapro, tranne " + Fewer.Names(hand); }
        static string LowerPlan(Fewer.Scene s) { string end = LowerEnd(s.Can); return (s.Auto ? "Lo faccio anche da solo, ogni volta che apri un gioco. " : "Chiudo i programmi che non ti servono mentre giochi" + (s.Can.Count == 0 ? "" : end == null ? ": li riapri tu quando ti servono" : s.Can.Count == 1 ? " e alla fine te li riapro" : " e " + end) + ". ") + LowerSafe; }
        void DrawLower(LowerBox b, Fewer.Scene s, Fewer.Outcome r, int v)
        {
            bool did = r != null && r.Shut.Count > 0, less = did && r.Gone > 0 && s.All < r.Before; b.Nums.Children.Clear(); b.Busy.Visibility = Visibility.Collapsed; b.Line.Text = LowerPlan(s);
            if (less)
            {
                var was = Huge(r.Before.ToString(It), "prima", "Muted"); was.Margin = Gap(0, 0, 18, 0); var arrow = Icon("\uE72A", 26, "Muted"); arrow.Margin = Gap(0, 0, 18, 22); b.Nums.Children.Add(was); b.Nums.Children.Add(arrow); var now = Huge(s.All.ToString(It), "processi adesso", "Text"); b.Nums.Children.Add(now); if (!Calm && !r.Played && (DateTime.Now - r.When).TotalSeconds < 12) { r.Played = true; CountDown((TextBlock)now.Children[0], r.Before, s.All, v); }
                b.Nums.Children.Add(Huge(r.Gone.ToString(It), r.Gone == 1 ? "chiuso" : "chiusi", "Now")); if (r.Weight.Length > 0) b.Nums.Children.Add(Huge(r.Weight, "liberati", "Text"));
            }
            else { b.Nums.Children.Add(Huge(s.All.ToString(It), "processi aperti", "Text")); b.Nums.Children.Add(Huge(s.Closable.ToString(It), s.Closable == 1 ? "si può chiudere adesso" : "si possono chiudere adesso", s.Closable > 0 ? "Now" : "Muted")); }
            b.Go.Style = S(s.Closable > 0 ? "Big" : "BigGhost"); // acceso solo se premerlo serve
            // La striscia: quanti sono di Windows, quanti dei tuoi programmi e, in acceso, quelli che si possono chiudere.
            b.Bar.ColumnDefinitions.Clear(); b.Bar.Children.Clear(); b.Key.Children.Clear(); b.Bar.Visibility = Visibility.Visible; int can = Math.Min(s.Closable, s.Mine); Action<int, string> part = (n, brush) => { if (n <= 0) return; b.Bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(n, GridUnitType.Star) }); var x = new Border { Background = B(brush), CornerRadius = new CornerRadius(2), Margin = Gap(b.Bar.Children.Count == 0 ? 0 : 3, 0, 0, 0) }; Grid.SetColumn(x, b.Bar.Children.Count); b.Bar.Children.Add(x); };
            Action<string, string> key = (brush, text) => { var x = new StackPanel { Orientation = Orientation.Horizontal, Margin = Gap(0, 0, 28, 0) }; x.Children.Add(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = B(brush), VerticalAlignment = VerticalAlignment.Center, Margin = Gap(0, 1, 9, 0) }); x.Children.Add(T(text, 15, "OnBand", false)); b.Key.Children.Add(x); };
            part(s.Windows, "Off"); part(s.Game, "Edge"); part(s.Mine - can, "Muted"); part(can, "Now"); key("Off", "Windows: " + s.Windows + ", dormono quasi tutti"); if (s.Game > 0) key("Edge", "Il gioco: " + s.Game); key("Muted", "I tuoi programmi: " + s.Mine + (can > 0 ? ", qui si guadagna" : "")); if (less && can > 0) key("Now", (can == 1 ? "Se ne può chiudere ancora 1" : "Se ne possono chiudere altri " + can)); AutomationProperties.SetName(b.Bar, "Processi: " + s.Windows + " di Windows, " + s.Mine + " dei tuoi programmi");
            // I nomi: chi si chiude, chi resta e perche, e com'e andata l'ultima volta.
            b.Facts.Children.Clear(); b.Facts.Margin = Gap(0, 14, 0, 0); Action<string, string> fact = (lead, text) => { var t = T("", 15, "OnBand", false); t.Inlines.Add(new System.Windows.Documents.Run(lead + " ") { Foreground = B("Text"), FontWeight = FontWeights.Medium }); t.Inlines.Add(new System.Windows.Documents.Run(text)); t.Margin = Gap(0, 5, 0, 0); b.Facts.Children.Add(t); };
            Action<string> line = x => { int c = x.StartsWith("Resta", StringComparison.Ordinal) ? x.IndexOf(':') : -1; if (c > 0) fact(x.Substring(0, c + 1), x.Substring(c + 2)); else { var t = T(x, 15, "OnBand", false); t.Margin = Gap(0, 5, 0, 0); b.Facts.Children.Add(t); } };
            if (did) { if (!less) line(r.Main); foreach (var x in r.Notes) line(x); }
            if (s.Can.Count > 0) fact(less ? "Si possono chiudere ancora:" : "Si possono chiudere:", string.Join(", ", s.Can.Select(x => x.Title + " " + x.Count).ToArray()) + "."); else if (!did) fact("Niente da chiudere.", s.Live && !s.Asked ? "Con il gioco aperto chiudo solo i programmi che non servono di sicuro." : "Dei programmi che so chiudere non ce n'è nessuno che adesso sia di troppo.");
            var stay = s.Stay.Where(x => !did || !r.Why.ContainsKey(x.Title)).ToDictionary(x => x.Title, x => x.Why); if (stay.Count > 0) line(Fewer.Staying(stay));
        }
        // Il numero scende piano da prima a adesso: si vede quanto e cambiato.
        void CountDown(TextBlock t, int from, int to, int v)
        {
            int step = 0; const int steps = 28; t.Text = from.ToString(It); var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(26) }; clock.Tick += (s, e) => { step++; double k = 1 - Math.Pow(1 - (double)step / steps, 3); if (step >= steps || v != visit) { clock.Stop(); k = 1; } t.Text = Math.Round(from + (to - from) * k).ToString("0", It); }; clock.Start();
        }
        // Torna quello che ha visto, cosi la pagina non deve contare due volte.
        async Task<Fewer.Scene> LowerPanel(Panel p, int v, Game g0)
        {
            var b = NewLower(p, g0); Action<string> tell = t => { if (v != visit) return; b.Line.Text = t + "…"; b.Busy.Visibility = Visibility.Visible; Speak(b.Line); }; lowerTell = tell; lowerDone = () => { if (v == visit) Go("mentre"); }; if (lowering) tell("Ci sto lavorando");
            Fewer.Scene s; Fewer.Outcome r = null; try { s = await Load(() => { bool live; var g = Fewer.Toward(g0, out live); r = Fewer.Shown(); return Fewer.See(g, live); }); } catch (Exception e) { if (v == visit) { b.Line.Text = "Non riesco a contarli. " + Plain(e); b.Go.IsEnabled = false; } return null; } if (v != visit) return null;
            if (!lowering) DrawLower(b, s, r, v); LowerMore(b, v, r); if (!lowering && s.Can.Count > 0) Refine(b, s, r, v); return s;
        }
        // Dopo qualche secondo si sa anche chi serve proprio adesso, e il numero diventa quello vero.
        async void Refine(LowerBox b, Fewer.Scene s, Fewer.Outcome r, int v)
        {
            try { int was = s.Closable; await Task.Run(() => Fewer.Check(s)); if (v != visit || lowering) return; checked_ = s; if (s.Closable != was) DrawLower(b, s, r, v); } catch (Exception e) { Plain(e); }
        }
        Fewer.Scene checked_; // l'ultimo sguardo completo
        // Sotto i numeri: riaprire adesso, le pagine di prima, e chi riparte ogni volta con Windows.
        async void LowerMore(LowerBox b, int v, Fewer.Outcome r)
        {
            bool open = playing; try
            {
                var w = await Task.Run(() => new { Wait = !open && !Fewer.Following() && Fewer.Waiting, Pages = !open && Fewer.Pages, Start = r == null ? 0 : LowerStarters(), Alone = Turbo.Auto && Fewer.Guarded() }); if (v != visit) return; b.More.Children.Clear(); b.More.Margin = Gap(0, w.Wait || w.Pages || w.Start > 0 ? 12 : 0, 0, 0);
                if (w.Pages) PagesRow(b.More, "mentre"); if (w.Wait) Row(b.More, "Riapri tutto adesso", (w.Alone ? "Se giochi" : "Se avvii il gioco da qui") + ", lo faccio da solo alla fine. I negozi di giochi e le app dello Store, come WhatsApp, li riapri tu.", Btn("Riapri tutto adesso", "Ghost", () => LowerBack()));
                if (w.Start > 0) Row(b.More, w.Start == 1 ? "Un programma riparte ogni volta che accendi il PC. Lo fermo?" : "Questi " + w.Start + " ripartono ogni volta che accendi il PC. Li fermo?", LowerStartNames, Btn(w.Start == 1 ? "Non farlo più partire" : "Non farli più partire", "Ghost", () => StopStarting(() => { if (Here == "mentre") Go("mentre"); })));
            }
            catch (Exception e) { Plain(e); }
        }
        string LowerStartNames = ""; int LowerStarters() { try { var l = Fewer.Starters().Where(x => !Fewer.Leave(x)).ToList(); if (l.Count == 0 || (last != null ? last.Pc : Pc.Light()).Managed) return 0; LowerStartNames = "Partono da soli: " + Fewer.Names(l.Select(x => x.Title).ToList()) + ". Si aprono solo quando li apri tu."; return l.Count; } catch (Exception e) { Plain(e); return 0; } }
        void PagesRow(Panel p, string here) { Row(p, "Riapri le pagine di prima", "Chrome era stato chiuso per farti giocare e poi non si è più riaperto. Le pagine tornano, tranne quelle in incognito.", Btn("Riapri le pagine", "Ghost", async () => { await Task.Run(() => Fewer.PagesBack()); if (Here == here) Go(here); Say("Ho riaperto Chrome con le pagine di prima.", true); })); }

        // ---- la riga nella pagina Gioca
        FrameworkElement band; // la fascia di adesso
        async void LowerBand(Panel p, int v, Game g0, int count)
        {
            // Se la pagina si rifa da sola, la fascia nasce alta come prima: chi guarda piu in basso non vede scattare niente.
            var box = new StackPanel { MinHeight = holding >= 0 && band != null ? Math.Max(band.ActualHeight, band.MinHeight) : 0 }; band = box; p.Children.Add(new Border { Background = B("Panel"), CornerRadius = new CornerRadius(8), Padding = Gap(22, 5, 22, 5), Margin = Gap(0, 0, 0, 26), Child = box }); Button go = null, back = Btn("Riapri tutto adesso", "Ghost", () => LowerBack()), more = Btn("Dettagli", "Plain", () => Go("mentre")); go = Btn(LowerName, "BigGhost", () => Lower(g0)); back.Visibility = Visibility.Collapsed; back.MinHeight = 44; more.MinHeight = 44; AutomationProperties.SetName(more, "Dettagli dei processi aperti");
            var r = Row(box, Icon("\uE9F5", 20, "Text"), count + " processi aperti", "Chiudo i programmi che non ti servono e te li riapro alla fine.", Side(back, more, go)); r.Title.FontSize = 17; r.Info.FontSize = 15; bool moved = false; Action<string> tell = t => { moved = true; if (v == visit) { r.Info.Text = t + "…"; Speak(r.Info); } }; lowerTell = tell;
            Action<Fewer.Scene> plain = s => { r.Title.Text = s.All + " processi aperti" + (s.Closable == 0 ? "" : s.Closable == 1 ? ", 1 si può chiudere adesso" : ", " + s.Closable + " si possono chiudere adesso"); r.Info.Text = s.Can.Count == 0 ? "Dei programmi che so chiudere, adesso non ce n'è nessuno di troppo." : Fewer.Names(s.Can.Select(x => x.Title).ToList()) + ": " + (LowerEnd(s.Can) ?? (s.Can.Count == 1 ? "lo riapri tu quando ti serve" : "li riapri tu quando ti servono")) + ". " + (Pilot.On && Sweep.On ? "Quando apri il gioco lo faccio da sola. " : "") + LowerSafe; };
            Action<Fewer.Outcome> told = o => { moved = true; r.Title.Text = o.Gone > 0 && o.After < o.Before ? "Da " + o.Before + " a " + o.After + " processi" : o.After + " processi aperti"; r.Info.Text = o.Text; };
            lowerDone = async () => { if (v != visit || Fewer.Last == null) return; told(Fewer.Last); bool w = await Task.Run(() => Fewer.Waiting); if (v == visit) back.Visibility = w && !playing ? Visibility.Visible : Visibility.Collapsed; }; if (lowering) { tell("Ci sto lavorando"); return; }
            try
            {
                var w = await Load(() => { bool live; var g = Fewer.Toward(g0, out live); return new { Scene = Fewer.See(g, live), Wait = Fewer.Waiting, Pages = Fewer.Pages && Sweep.Lost().Count == 0, Did = Fewer.Shown() }; }); if (v != visit) return; back.Visibility = w.Wait ? Visibility.Visible : Visibility.Collapsed; if (w.Pages) PagesRow(box, "gioca"); if (lowering) return;
                var o = w.Did; if (o != null && o.Shut.Count > 0) { o.After = w.Scene.All; told(o); return; } plain(w.Scene); if (w.Scene.Can.Count == 0) return;
                // Come in "Mentre giochi": dopo qualche secondo si sa chi serve proprio adesso, e il numero diventa quello vero.
                await Task.Run(() => Fewer.Check(w.Scene)); if (v != visit || lowering || moved) return; checked_ = w.Scene; r.Info.MinHeight = r.Info.ActualHeight; plain(w.Scene);
            }
            catch (Exception e) { Plain(e); }
            finally { if (v == visit) box.MinHeight = 0; } // se intanto la pagina si sta rifacendo resta alta com'e: accorciarla adesso farebbe perdere il segno
        }

        // ---- il gesto
        async Task Lower(Game g0)
        {
            if (lowering) { Say("Lo sto già facendo: ancora un momento.", null); return; } if (preparing) { Say("Sto già preparando il PC per giocare: ancora un momento.", null); return; } if (Busy()) return; if (ending) { Say("Sto finendo i conti della partita di prima. Riprova tra un attimo.", null); return; } lowering = true; var ready = checked_; checked_ = null; Action<string> tell = t => { if (lowerTell != null) lowerTell(t); }; string problem = null; bool ran = false;
            try
            {
                bool live = false; var g = await Task.Run(() => Fewer.Toward(g0, out live));
                // La domanda, una volta sola e mai a gioco aperto. Prima si guarda chi serve adesso, cosi l'elenco e quello vero.
                if (!Fewer.Asked && !live)
                {
                    bool fresh = ready != null && !ready.Live && !ready.Asked && (ready.For == null ? "" : ready.For.Id) == (g == null ? "" : g.Id) && (DateTime.Now - ready.When).TotalSeconds < 45; if (!fresh) { tell("Guardo chi ti serve adesso: audio, chiamate, scaricamenti"); ready = await Task.Run(() => Fewer.Check(Fewer.See(g, false))); }
                    if (ready.Can.Count == 0) { var none = new Fewer.Outcome { Before = ready.All, After = ready.All, Why = ready.Stay.ToDictionary(x => x.Title, x => x.Why) }; Say(none.Text, null); return; }
                    var ok = await LowerAsk(ready); if (ok == null) { Say("Non è cambiato niente.", null); return; } Repick(); problem = ok.Length == 0 ? null : ok;
                }
                if (Busy()) return; working = true; Fewer.Outcome r; try { r = await Task.Run(() => Fewer.Run(g, t => Win.Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => tell(t))))); } finally { working = false; }
                ran = true; Fewer.Keep(r); if (playing && r.Shut.Count > 0) swept = true; Say(r.Text + (problem == null ? "" : " " + problem), r.Shut.Count > 0 ? (bool?)true : null);
            }
            finally { lowering = false; if (lowerDone != null && (ran || Here == "mentre" || Here == "gioca")) { if (ran) lowerDone(); else if (Here == "mentre") Go("mentre"); else Redo(); } }
        }
        async Task LowerBack()
        {
            if (lowering || preparing) { Say("Ancora un momento: sto chiudendo i programmi.", null); return; } if (Busy()) return; working = true; int n; try { n = await Task.Run(() => Fewer.Back(true)); } finally { working = false; } var r = Fewer.Last; Fewer.Last = null; if (Here == "mentre" || Here == "gioca") Go(Here);
            // Quelli che non so riaprire si dicono per nome, se li ricordo.
            string hand = r == null ? " I negozi di giochi e le app dello Store li apri tu quando ti servono." : r.Hand.Count == 0 ? "" : " " + Fewer.Names(r.Hand) + (r.Hand.Count == 1 ? " lo apri tu quando ti serve." : " li apri tu quando ti servono.");
            Say((n == 0 ? "Non c'era niente da riaprire: erano già aperti." : n == 1 ? "Ho riaperto un programma." : "Ho riaperto " + n + " programmi.") + hand, n > 0 ? (bool?)true : null);
        }

        // ---- la domanda, una volta sola
        UIElement LowerRow(FrameworkElement lead, Fewer.One x)
        {
            var g = new Grid { Margin = Gap(0, 0, 0, 12) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); lead.HorizontalAlignment = HorizontalAlignment.Left; lead.VerticalAlignment = VerticalAlignment.Top; lead.Margin = Gap(0, 2, 0, 0); g.Children.Add(lead);
            var s = new StackPanel(); s.Children.Add(T(x.Title, 16, "Text", true)); s.Children.Add(T(x.Title == Fewer.Chrome ? "Tornano le stesse pagine, tranne quelle in incognito." : x.Title == "WhatsApp" ? "Lo riapri tu. Può tornare da solo quando arriva un messaggio." : x.Returns ? "Lo riapro io alla fine." : "Lo riapri tu quando ti serve.", 14, "Muted", false)); Grid.SetColumn(s, 1); g.Children.Add(s);
            var n = T(Procs_(x.Count) + (x.Ram > 50L << 20 ? ", " + Size(x.Ram) : ""), 14, "Muted", false); n.Margin = Gap(18, 1, 0, 0); Grid.SetColumn(n, 2); g.Children.Add(n); return g;
        }
        TextBlock LowerNote(string text, string brush, double top) { var t = T(text, 15, brush, false); t.Margin = Gap(0, top, 0, 0); return t; }
        // null = ha detto di no. Vuoto = va bene. Altrimenti una cosa da dirle.
        async Task<string> LowerAsk(Fewer.Scene s)
        {
            var yes = s.Can.Where(x => x.Picked).ToList(); var rest = s.Can.Where(x => !x.Picked).ToList(); if (yes.Count == 0) return await LowerPick(s);
            var p = new StackPanel(); p.Children.Add(LowerNote((yes.All(x => x.Returns) ? "Alla fine della partita li riapro." : yes.Any(x => x.Returns) ? "Alla fine della partita riapro quelli che posso." : "Quando ti servono li riapri tu.") + " Prima finisci chiamate, invii e testi a metà.", "Text", 0)); p.Children.Add(new Border { Height = 16 }); foreach (var x in yes) p.Children.Add(LowerRow(new Segno(Level.Ok, 18), x));
            var stay = s.Stay.Where(x => x.Why != "non l'hai scelto").ToDictionary(x => x.Title, x => x.Why); if (stay.Count > 0) p.Children.Add(LowerNote(Fewer.Staying(stay), "Muted", 6)); if (rest.Count > 0) p.Children.Add(LowerNote("Lascio aperti, come avevi scelto: " + Fewer.Names(rest.Select(x => x.Title).ToList()) + ".", "Muted", 6)); p.Children.Add(LowerNote("Non te lo chiedo più: dalla prossima partita lo faccio da solo. " + (s.Guard ? "" : LowerWake) + "Lo cambi quando vuoi in “Mentre giochi”.", "Muted", 6));
            if (await Ask(yes.Count == 1 ? "Chiudo questo programma?" : "Chiudo questi " + yes.Count + " programmi?", p, "Sì, fallo sempre", false, "Scelgo io")) return await LowerYes(yes, rest, true); return await LowerPick(s);
        }
        const string LowerWake = "Per accorgermi del gioco OkCapo si accende con il PC, senza finestra. ";
        // Lontano dalla finestra: accendere il guardiano puo volerci qualche secondo.
        static async Task<string> LowerYes(List<Fewer.One> yes, List<Fewer.One> no, bool always) { var a = yes.Select(x => x.Title).ToArray(); var b = no.Select(x => x.Title).ToArray(); return await Task.Run(() => Fewer.Accept(a, b, always)) ?? ""; }
        async Task<string> LowerPick(Fewer.Scene s)
        {
            var p = new StackPanel(); p.Children.Add(LowerNote("Togli la spunta a quelli che vuoi tenere aperti. Prima finisci chiamate, invii e testi a metà.", "Text", 0)); p.Children.Add(new Border { Height = 16 }); var ticks = new Dictionary<Fewer.One, CheckBox>(); foreach (var x in s.Can) { var c = new CheckBox { Style = S("Tick"), IsChecked = x.Picked }; AutomationProperties.SetName(c, "Chiudi " + x.Title); ticks[x] = c; p.Children.Add(LowerRow(c, x)); }
            var always = new CheckBox { Style = S("Tick"), IsChecked = true, Content = T("Fallo da solo ogni volta che apro un gioco", 15, "Text", false), Margin = Gap(0, 8, 0, 0) }; var note = T((s.Guard ? "" : LowerWake) + "Senza la spunta li chiudo solo con questo pulsante o quando avvii il gioco da OkCapo.", 14, "Muted", false); note.Margin = Gap(33, 2, 0, 0); p.Children.Add(new Border { Height = 1, Background = B("Line"), Margin = Gap(0, 4, 0, 6) }); p.Children.Add(always); p.Children.Add(note);
            if (!await Ask("Quali chiudo?", p, "Chiudi questi", false, "Annulla")) return null; var yes = ticks.Where(x => x.Value.IsChecked == true).Select(x => x.Key).ToList(); if (yes.Count == 0) return null; return await LowerYes(yes, ticks.Where(x => x.Value.IsChecked != true).Select(x => x.Key).ToList(), always.IsChecked == true);
        }

        // ---- "Non farli piu partire con Windows": un si solo, e si annulla da Cronologia
        async Task StopStarting(Action after)
        {
            if (Busy()) return; var l = await Task.Run(() => Fewer.Starters()); if (l.Count == 0) { Say("Non c'è più niente da fermare.", null); return; }
            var p = new StackPanel(); p.Children.Add(LowerNote("Questi programmi partono da soli ogni volta che accendi il PC. Li fermo tutti insieme: si aprono solo quando li apri tu.", "Text", 0)); p.Children.Add(new Border { Height = 16 }); var ticks = new Dictionary<StartupItem, CheckBox>(); bool all = l.Any(x => x.Hive == "HKLM");
            foreach (var x in l)
            {
                bool keep = Fewer.Leave(x); var t = new StackPanel(); t.Children.Add(T(x.Title, 16, "Text", true)); string info = keep ? "Aprilo prima di FiveM se il tuo server lo chiede." : x.Missing ? "Il programma non c'è più: è un avanzo." : x.Hive == "HKLM" ? "Vale per tutto il PC." : null; if (info != null) t.Children.Add(T(info, 14, "Muted", false));
                var c = new CheckBox { Style = S("Tick"), IsChecked = !keep, Content = t, Margin = Gap(0, 0, 0, 12) }; AutomationProperties.SetName(c, "Ferma " + x.Title); ticks[x] = c; p.Children.Add(c);
            }
            p.Children.Add(LowerNote((all ? "Windows ti chiede una conferma sola. " : "") + "Vale dalla prossima volta che accendi il PC. Si annulla da Cronologia.", "Muted", 4)); if (!await Ask("Non farli più partire con Windows", p, "Fermali", false, "Annulla")) return;
            var chosen = ticks.Where(x => x.Value.IsChecked == true).Select(x => x.Key).ToList(); if (chosen.Count == 0) { Say("Non hai scelto niente: non è cambiato niente.", null); return; } if (Busy()) return; working = true; Mod.Report rep; int left;
            try { rep = await Task.Run(() => Fewer.Halt(chosen.Select(x => x.AsMod()).ToList(), t => Win.Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => Say(t + "…", null))))); left = await Task.Run(() => Fewer.Boots().Count(x => x.Starts)); } finally { working = false; }
            changed = true; int no = chosen.Count - rep.Done.Count; if (after != null) after(); foreach (var x in rep.Failed) Store.Log("Avvio non fermato: " + x);
            Say((rep.Done.Count == 0 ? "Non ne ho fermato nessuno." : rep.Done.Count == 1 ? "Fermato: " + chosen.Where(x => rep.Done.Contains(x.AsMod().Title)).Select(x => x.Title).FirstOrDefault() + "." : "Fermati " + rep.Done.Count + " programmi.") + (no > 0 ? " Per " + no + " Windows non ha dato il permesso: " + (no == 1 ? "è rimasto com'era." : "sono rimasti com'erano.") : "") + (rep.Done.Count == 0 ? "" : left == 0 ? " Dalla prossima accensione non parte più niente da solo." : left == 1 ? " Dalla prossima accensione ne parte solo 1." : " Dalla prossima accensione ne partono " + left + "."), no == 0);
        }
        // In cima alla pagina Avvio. Non si propone sui PC gestiti da un'azienda.
        async void StopStartRow(Panel top, int v)
        {
            try
            {
                var l = await Task.Run(() => (last != null ? last.Pc : Pc.Light()).Managed ? new List<StartupItem>() : Fewer.Starters().Where(x => !Fewer.Leave(x)).ToList()); if (v != visit || l.Count == 0) return;
                Row(Card(top, null), l.Count == 1 ? "Un programma parte da solo e non serve" : l.Count + " programmi partono da soli e non servono", Fewer.Names(l.Select(x => x.Title).ToList()) + ". Li fermo tutti insieme: si aprono solo quando li apri tu.", Btn(l.Count == 1 ? "Non farlo più partire" : "Non farli più partire", "Primary", () => StopStarting(() => { if (Here == "avvio") Go("avvio"); })));
            }
            catch (Exception e) { Plain(e); }
        }

        // ---- piu in basso: quello che si spegne solo nella sua pagina, e solo se e davvero aperto
        async void LowerTips(Panel p, int v)
        {
            List<Fewer.Tip> l; try { l = await Task.Run(() => Fewer.Tips()); } catch (Exception e) { Plain(e); return; } if (v != visit || l.Count == 0) return; var c = Card(p, "Restano accesi da soli"); var watch = new List<Tuple<Fewer.Tip, Line>>();
            foreach (var x in l) { var t = x; var r = Row(c, t.Title, t.Info, t.Button == null ? null : Btn(t.Button, "Ghost", () => Launch(t.Target))); if (t.Watch != null) watch.Add(Tuple.Create(t, r)); }
            // Chi spegne il riquadro torna qui e trova scritto com'e andata, senza premere niente.
            if (watch.Count > 0) updateMeters = async () => { try { foreach (var w in watch.ToList()) { int n = await Task.Run(() => Fewer.Many(w.Item1.Watch)); if (v != visit || n > 0) continue; watch.Remove(w); w.Item2.Title.Text = "Riquadro NVIDIA spento"; w.Item2.Info.Text = "Fatto: i suoi processi si sono chiusi. Per riaccenderlo usa lo stesso interruttore nell'app NVIDIA."; } } catch (Exception e) { updateMeters = null; Plain(e); } };
        }
    }
}
