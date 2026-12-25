using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace OkCapoApp
{
    // La pagina principale: quadrante, voto, piano su misura, risultati.
    public partial class MainUi
    {
        ScanResult last; bool scanning, scanOnOpen, showFine; string nowText = ""; CancellationTokenSource stop;
        bool changed, working; // qualcosa e cambiato dopo il controllo; "Fai tutto" sta lavorando
        Level[] states; string[] tips; Dial dial; TextBlock dialBig, dialSmall; Battuta dialNow; ProgressBar dialBar; bool arrived;
        readonly Dictionary<string, FrameworkElement> rows = new Dictionary<string, FrameworkElement>();

        static readonly Dictionary<Level, string[]> Look = new Dictionary<Level, string[]>
        {
            { Level.Ok, new[] { "\uE73E", "Good", "a posto" } }, { Level.Info, new[] { "\uE946", "Info", "da sapere" } }, { Level.Advice, new[] { "\uE7BA", "Warn", "consiglio" } },
            { Level.Problem, new[] { "\uEA39", "Bad", "problema" } }, { Level.Unknown, new[] { "\uE9CE", "Dim", "non leggibile" } }
        };

        void Home()
        {
            var p = new StackPanel(); rows.Clear(); int n = Scanner.Checks.Count; double turn = dial == null ? 0 : dial.Turn;
            dial = new Dial(B); dial.Setup(Scanner.Checks.Select(c => c.Area).ToList()); AutomationProperties.SetName(dial, "Quadrante con " + n + " controlli"); dial.Picked += Reveal;
            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false };
            dialBig = H("", 100); dialBig.HorizontalAlignment = HorizontalAlignment.Center; Typography.SetNumeralAlignment(dialBig, FontNumeralAlignment.Tabular); dialSmall = T("", 16, "OnBand", false); dialSmall.HorizontalAlignment = HorizontalAlignment.Center; dialSmall.TextAlignment = TextAlignment.Center; mid.Children.Add(dialBig); mid.Children.Add(dialSmall);
            var face = new Grid { VerticalAlignment = VerticalAlignment.Top }; face.Children.Add(dial); face.Children.Add(mid); Grid.SetColumn(face, 1);
            var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var hero = new Grid(); hero.ColumnDefinitions.Add(new ColumnDefinition()); hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); hero.Children.Add(side); hero.Children.Add(face);
            if (states != null) for (int i = 0; i < n; i++) dial.Mark_(i, states[i], tips[i]);
            TextBlock title = scanning ? Scanning(side) : last == null ? Fresh(side, n) : Verdict(side);
            // Il quadrante si adatta alla finestra; il titolo pure, cosi non spinge fuori i pulsanti. Le tacche normali finiscono sul bordo destro della colonna.
            double had = 0; SizeChangedEventHandler fit = (s, e) =>
            {
                double w = hero.ActualWidth, d = w < 700 ? 250 : w < 820 ? 296 : w < 960 ? 340 : 376, t = w < 700 ? 32 : w < 820 ? 36 : 42; if (had == d) return; had = d;
                dial.Width = dial.Height = d; face.Margin = Gap(w < 700 ? 20 : 40, 0, -Dial.Out, 0); dialBig.FontSize = Math.Round(d * 0.3); dialBig.LineHeight = Math.Round(d * 0.3); title.FontSize = t; title.LineHeight = Math.Round(t * 1.12);
            };
            hero.SizeChanged += fit; dial.Width = dial.Height = 340;

            var all = (StackPanel)Sheet(hero, Gap(40, 0, 40, 26), p); page.Child = all; scroll.ScrollToTop();
            if (scanning) { all.Children.Insert(1, dialBar); dial.Spin(turn); }
            Meters(all, scanning ? 2 : 1);
            if (scanning) Diary(p); else if (last == null) Zones(p, "Cosa guardo"); else Results(p);
            if (arrived) { arrived = false; mid.Opacity = 0; Scritte.RigaPerRiga(title); int to = last.Score; var big = dialBig; dial.Land(turn, () => { mid.Opacity = 1; if (!Calm) CountUp(big, to); }); }
            if (scanOnOpen) { scanOnOpen = false; var go = StartScan(); }
        }
        TextBlock Fresh(StackPanel side, int n)
        {
            dialBig.Text = n.ToString(It); dialSmall.Text = "controlli da fare"; var h = H("Vediamo come sta il tuo PC", 42); side.Children.Add(h);
            var t = T("Faccio " + n + " controlli su componenti, Windows, sicurezza, rete, giochi, mouse, tastiera e schermi. Mentre controllo guardo e basta. " + (After == "si" ? "Poi sistemo da solo quello che si può annullare." : "Poi ti faccio vedere cosa posso sistemare io."), 17, "OnBand", false); t.Margin = Gap(0, 12, 0, 26); t.MaxWidth = 470; t.HorizontalAlignment = HorizontalAlignment.Left; side.Children.Add(t);
            var b = Btn("Controlla il PC", "Big", () => StartScan()); b.HorizontalAlignment = HorizontalAlignment.Left; side.Children.Add(b);
            int old; if (int.TryParse(Store.Pref("voto", ""), out old)) { var was = T("L'ultima volta il voto era " + old + " su 100.", 15, "OnBand", false); was.Margin = Gap(0, 12, 0, 0); side.Children.Add(was); } return h;
        }
        TextBlock Scanning(StackPanel side)
        {
            var h = H("Sto controllando…", 42); side.Children.Add(h);
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = Gap(0, 9, 0, 18), Height = 22 }; var now = M("", 15.5, "OnBand"); now.VerticalAlignment = VerticalAlignment.Center; line.Children.Add(now); line.Children.Add(new Border { Width = 8, Height = 17, Background = B("Now"), Margin = Gap(3, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center }); side.Children.Add(line); dialNow = new Battuta(now);
            zones.Clear();
            foreach (var g in Scanner.Checks.GroupBy(c => c.Area))
            {
                var z = new Zone { Art = Album.Titolo(g.Key, 24), Name = T(g.Key, 16, "Text", true), Num = M("", 14, "OnBand"), Sign = new Border { Width = 18, Height = 18, Margin = Gap(0, 3, 0, 0) } }; var row = new Grid { Height = 31, Width = 316, HorizontalAlignment = HorizontalAlignment.Left };
                foreach (var w in new[] { 38.0, 0, 90, 30 }) row.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
                z.Art.HorizontalAlignment = HorizontalAlignment.Left; z.Num.HorizontalAlignment = HorizontalAlignment.Right; z.Num.Margin = Gap(0, 4, 0, 0); z.Sign.HorizontalAlignment = HorizontalAlignment.Right; int k = 0; foreach (FrameworkElement x in new FrameworkElement[] { z.Art, z.Name, z.Num, z.Sign }) { x.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(x, k++); row.Children.Add(x); }
                zones[g.Key] = z; side.Children.Add(row);
            }
            dialBar = new ProgressBar { Style = S("Bar"), Maximum = Scanner.Checks.Count }; AutomationProperties.SetName(dialBar, "Avanzamento della scansione");
            var b = Btn("Ferma", "BigGhost", () => { if (stop != null) stop.Cancel(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.MinHeight = 40; b.Margin = Gap(0, 16, 0, 0); side.Children.Add(b); Progress(); return h;
        }
        class Zone { public Disegno Art; public TextBlock Name, Num; public Border Sign; }
        readonly Dictionary<string, Zone> zones = new Dictionary<string, Zone>();
        static bool Over(Level s) { return s != Level.Waiting && s != Level.Running; }
        void Progress()
        {
            if (states == null) return; int done = states.Count(Over); if (scanning) logo.Lavora(done, states.Length); if (dialBig == null) return;
            dialBig.Text = done.ToString(It); dialSmall.Text = "controlli su " + states.Length; if (dialBar != null) dialBar.Value = done; if (dialNow != null) dialNow.Scrivi(nowText);
            foreach (var z in zones)
            {
                var mine = Scanner.Checks.Select((c, i) => c.Area == z.Key ? i : -1).Where(i => i >= 0).Select(i => states[i]).ToList(); int d = mine.Count(Over); bool on = mine.Any(s => s != Level.Waiting);
                z.Value.Num.Text = d + "/" + mine.Count; z.Value.Num.Opacity = on ? 1 : 0.75; z.Value.Art.Opacity = on ? 1 : 0.45; z.Value.Name.Foreground = B(on ? "Text" : "OnBand");
                if (d == mine.Count) { if (z.Value.Sign.Child == null) z.Value.Sign.Child = new Segno(mine.All(s => s == Level.Unknown) ? Level.Unknown : mine.Where(s => s != Level.Unknown).Max(), 18); } else z.Value.Sign.Child = null;
            }
        }
        // Il diario della scansione: cosa ha letto davvero e a che secondo. L'ultima riga e la piu nuova.
        class Entry { public double At; public int Check; public Level Level; public string Text; }
        readonly List<Entry> diary = new List<Entry>(); System.Diagnostics.Stopwatch clock; StackPanel diaryBox; const int DiaryRows = 6; const double DiaryRow = 30;
        void Diary(Panel p)
        {
            var h = H("Cosa ho appena letto", 19); h.Margin = Gap(0, 0, 0, 8); p.Children.Add(h); diaryBox = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, RenderTransform = new TranslateTransform() };
            p.Children.Add(new Border { Height = DiaryRow * DiaryRows, ClipToBounds = true, Child = diaryBox }); foreach (var x in diary.Skip(diary.Count - DiaryRows)) diaryBox.Children.Add(DiaryLine(x));
        }
        UIElement DiaryLine(Entry x)
        {
            string title = Scanner.Checks[x.Check].Title, text = x.Text.StartsWith(title + ". ") ? x.Text.Substring(title.Length + 2) : x.Text;
            var g = new Grid { Height = DiaryRow }; foreach (var w in new[] { 36.0, 224, 0, 72 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            var name = T(title, 15, "Text", true); name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis; name.Margin = Gap(0, 0, 14, 0); var time = M(x.At.ToString("0.00", It) + " s", 13, "Muted"); time.HorizontalAlignment = HorizontalAlignment.Right; time.Margin = Gap(0, 4, 0, 0);
            var what = M(text, 13, "Muted"); what.Margin = Gap(0, 4, 0, 0); int k = 0; foreach (FrameworkElement e in new FrameworkElement[] { new Segno(x.Level, 18) { HorizontalAlignment = HorizontalAlignment.Left, Margin = Gap(0, 2, 0, 0) }, name, what, time }) { e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, k++); g.Children.Add(e); } return g;
        }
        void Write(Entry x)
        {
            diary.Add(x); if (diaryBox == null) return; diaryBox.Children.Add(DiaryLine(x)); while (diaryBox.Children.Count > DiaryRows + 1) diaryBox.Children.RemoveAt(0);
            if (!Calm) diaryBox.RenderTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(DiaryRow, 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        TextBlock Verdict(StackPanel side)
        {
            dialBig.Text = last.Score.ToString(It); dialSmall.Text = "su 100"; var h = H(last.Word, 42); side.Children.Add(h);
            if (last.Before >= 0 && last.Before != last.Score)
            {
                var was = Change("Dall'ultima volta", last.Before, last.Score, "OnBand"); was.Margin = Gap(0, 8, 0, 0); side.Children.Add(was);
            }
            var row = new WrapPanel { Margin = Gap(0, 18, -18, 16) }; side.Children.Add(row);
            Action<Level, string, string> many = (l, one, more) =>
            {
                int k = last.Findings.Count(f => f.Level == l); if (k == 0) return; var c = new StackPanel { Orientation = Orientation.Horizontal, Margin = Gap(0, 0, 18, 8) }; c.Children.Add(new Segno(l, 18) { VerticalAlignment = VerticalAlignment.Top, Margin = Gap(0, 5, 8, 0) });
                var t = new StackPanel(); var num = H(k.ToString(It), 24); t.Children.Add(num); t.Children.Add(T(k == 1 ? one : more, 14, "OnBand", false)); c.Children.Add(t); AutomationProperties.SetName(num, k + " " + (k == 1 ? one : more)); row.Children.Add(c);
            };
            many(Level.Problem, "problema", "problemi"); many(Level.Advice, "consiglio", "consigli"); many(Level.Info, "da sapere", "da sapere"); many(Level.Ok, "a posto", "a posto"); many(Level.Unknown, "non leggibile", "non leggibili");
            var plan = last.Plan.Count(x => !x.Done); var keys = new WrapPanel { Margin = Gap(0, 0, -10, 0) };
            foreach (var b in new[] { plan > 0 ? Btn("Fai tutto tu", "Big", () => ShowPlan()) : null, Btn("Ricontrolla", "BigGhost", () => StartScan()), Btn("Rapporto", "BigGhost", () => SaveReport()) }) if (b != null) { b.Margin = Gap(0, 0, 10, 8); keys.Children.Add(b); } side.Children.Add(keys);
            if (changed) { var s = T("Hai cambiato qualcosa dopo il controllo: premi Ricontrolla per il voto aggiornato.", 15, "OnBand", false); s.Margin = Gap(0, 5, 0, 0); side.Children.Add(s); }
            else if (plan > 0) { var s = T(Count(plan, "cosa che posso sistemare io", "cose che posso sistemare io") + ". Prima ti faccio vedere la lista.", 15, "OnBand", false); s.Margin = Gap(0, 5, 0, 0); side.Children.Add(s); }
            return h;
        }
        // Prima e dopo, su una riga sola.
        TextBlock Change(string label, int before, int after, string brush) { var t = T(label + "   ", 16, brush, false); t.Inlines.Add(new Run(before + " → " + after) { FontFamily = (FontFamily)Win.FindResource("Mono"), Foreground = B("Text") }); return t; }
        void CountUp(TextBlock big, int to)
        {
            int start = Environment.TickCount; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            t.Tick += (s, e) => { double k = Math.Min(1, (Environment.TickCount - start) / 650.0); k = 1 - Math.Pow(1 - k, 3); big.Text = ((int)Math.Round(to * k)).ToString(It); if (k >= 1) t.Stop(); }; big.Text = "0"; t.Start();
        }

        // Cosa fare quando il controllo finisce: "si" sistema da solo, "no" aspetta che la persona prema, vuoto = non gliel'abbiamo ancora chiesto.
        internal static string After { get { return Store.Pref("sistema-da-solo", ""); } set { Store.SetPref("sistema-da-solo", value.Length == 0 ? null : value); } }
        async Task AfterScan(ScanResult r)
        {
            try
            {
                if (Pilot.On) { await AfterPilot(r); return; }
                if (After == "no" || !r.Plan.Any(x => x.Checked && !x.Done)) return; await Task.Delay(Calm ? 400 : 2600); // prima si guarda il voto
                Func<bool> still = () => last == r && Here == "pc" && !scanning && !working && asking == null; if (!still()) return; if (After.Length == 0) { await ShowPlan(); return; }
                var mine = await Task.Run(() => r.Plan.Where(x => x.Alone() && !Already(x)).ToList()); if (mine.Count == 0) return;
                if (await Task.Run(() => FiveM.IsRunning || r.Pc.Games.Any(g => g.IsRunning))) { Say("C'è un gioco aperto: sistemo quando l'hai chiuso. Premi Ricontrolla dopo la partita.", null); return; }
                if (still()) await DoPlan(mine);
            }
            catch (Exception e) { Say(Plain(e), false); }
        }
        async Task AfterPilot(ScanResult r)
        {
            // Fino alla fine il controllo vale come da rifare: se si chiude la finestra, si apre un gioco o succede altro, ci ripensa il guardiano. Cambiare pagina non ferma niente.
            Month.Soon(); await Task.Delay(Calm ? 400 : 2600); Func<bool> still = () => last == r && !scanning && !working && !playing && !ending; for (int i = 0; i < 1200 && asking != null && still(); i++) await Task.Delay(500); if (!still() || asking != null) return; var mine = await PilotList(r);
            if (await Task.Run(() => FiveM.IsRunning || r.Pc.Games.Any(g => g.IsRunning))) { if (mine.Count > 0) { Say("C'è un gioco aperto: sistemo da sola dopo, quando non usi il PC.", null); } return; }
            if (mine.Count > 0) { if (!still() || asking != null) return; await DoPlan(mine); if (denied) { var left = mine.Where(x => !x.Done && x.Mod != null && x.Mod.Admin).Select(x => x.Mod.Id).ToList(); foreach (var id in left) Mod.Mind(id, null); Pilot.Hold(left); // il primo no non e per sempre: resta il pulsante, e solo il secondo vale come rifiuto
                } if (mine.Any(x => x.Key == Pilot.MeterKey && !x.Done)) Pilot.NoMeter(denied); if (Here == "pc" && denied) Home(); }
            await Task.Run(() => Pilot.Games()); Month.Mark(Month.When, DateTime.Now);
        }
        bool denied; // l'ultima volta la persona ha detto di no alla conferma di Windows
        async Task StartScan(bool alone = false)
        {
            if (scanning || Busy()) return;
            int n = Scanner.Checks.Count; scanning = true; diary.Clear(); clock = System.Diagnostics.Stopwatch.StartNew(); logo.Lavora(0, n); nowText = "Comincio dai componenti."; states = new Level[n]; tips = new string[n]; stop = new CancellationTokenSource(); Say("Scansione in corso: leggo soltanto, non cambio niente.", null); Go("pc");
            ScanResult r = null; string err = null; var token = stop.Token; var st = states; var tp = tips; // questi sono di questa scansione: gli avvisi arrivati in ritardo non toccano quelli dopo
            Action<int, Level, string> mark = (i, level, text) => Win.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (states != st || !scanning) return; st[i] = level; tp[i] = level == Level.Running ? null : text; if (level == Level.Running) nowText = "Guardo: " + text + "."; if (dial != null) dial.Mark_(i, level, tp[i]); if (Over(level)) Write(new Entry { At = clock.Elapsed.TotalSeconds, Check = i, Level = level, Text = text }); Progress();
            }));
            MouseMeter.Listen(Win); try { r = await Task.Run(() => Scanner.Run(mark, token)); } catch (Exception e) { err = Plain(e); } MouseMeter.Hush_();
            scanning = false; diaryBox = null; dialNow = null; dialBar = null; zones.Clear(); logo.Finito(r != null);
            if (r == null) { states = null; if (last != null) { states = last.States; tips = last.Tips; } Say(err ?? "Scansione fermata. Non è cambiato niente.", err == null ? (bool?)null : false); }
            else { states = r.States; tips = r.Tips; r.Shown = Environment.TickCount; last = r; Remember(r); changed = false; arrived = Here == "pc"; Say("Controllo finito in " + r.Seconds.ToString("0", It) + " secondi. Voto: " + r.Score + " su 100.", true); }
            if (Here == "pc") Home(); if (r != null && !alone) { var next = AfterScan(r); }
        }

        // ---- cosa succede adesso ---------------------------------------------------
        readonly List<double> pastCpu = new List<double>(), pastRam = new List<double>(), pastGpu = new List<double>();
        class Meter
        {
            public TextBlock Value, Note; public ProgressBar Bar; public Andamento Trace; public List<double> Past;
            public void Set(double v) { Value.Text = Math.Round(v) + "%"; if (Bar != null) Bar.Value = v; else { Past.Add(v); if (Past.Count > 30) Past.RemoveAt(0); Trace.InvalidateVisual(); } }
        }
        Meter AddMeter(UniformGrid g, string label, string art, List<double> past)
        {
            var m = new Meter { Value = H("–", 27), Note = T(" ", 13.5, "Muted", false), Past = past }; Typography.SetNumeralAlignment(m.Value, FontNumeralAlignment.Tabular);
            var top = new StackPanel { Orientation = Orientation.Horizontal }; top.Children.Add(new Disegno(art, "Componenti", 24)); var name = T(label, 15, "Text", false); name.Margin = Gap(10, 0, 0, 0); name.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(name);
            var line = new DockPanel { Height = 34, Margin = Gap(0, 5, 0, 1) }; m.Value.VerticalAlignment = VerticalAlignment.Center; m.Value.MinWidth = 62; line.Children.Add(m.Value); FrameworkElement show;
            if (past == null) show = m.Bar = new ProgressBar { Style = S("Bar"), Maximum = 100, Foreground = B("Muted"), VerticalAlignment = VerticalAlignment.Bottom, Margin = Gap(8, 0, 0, 5) }; else show = m.Trace = new Andamento(past, B("Muted"), B("Off")) { Margin = Gap(8, 0, 0, 0) };
            AutomationProperties.SetName(show, label); show.MaxWidth = 150; show.HorizontalAlignment = HorizontalAlignment.Stretch; line.Children.Add(show);
            var p = new StackPanel { Margin = Gap(0, 0, 30, 0) }; p.Children.Add(top); p.Children.Add(line); p.Children.Add(m.Note); g.Children.Add(p); return m;
        }
        void Meters(Panel all, int at)
        {
            var g = new UniformGrid { Rows = 1, Margin = Gap(0, 0, -30, 0), MaxWidth = Wide + 30 }; all.Children.Insert(at, new Border { Background = B("Panel"), Padding = Gap(40, 15, 40, 15), Child = g });
            Meter cpu = AddMeter(g, "Processore", "processore", pastCpu), ram = AddMeter(g, "Memoria", "memoria", pastRam), gpu = AddMeter(g, "Scheda video", "video", pastGpu), disk = AddMeter(g, "Disco " + Pc.SystemDrive, "disco", null); bool busy = false;
            updateMeters = async () =>
            {
                int c = Native.CpuLoad(); cpu.Set(c); cpu.Note.Text = c >= 60 ? "lavora tanto" : c >= 25 ? "sta lavorando" : "tranquillo";
                long tot, free; Native.Memory(out tot, out free); ram.Set(100.0 * (tot - free) / tot); ram.Note.Text = Size(free) + " liberi";
                try { var d = new DriveInfo(Pc.SystemDrive); disk.Set(100.0 * (d.TotalSize - d.AvailableFreeSpace) / d.TotalSize); disk.Note.Text = Size(d.AvailableFreeSpace) + " liberi"; } catch (IOException) { }
                if (busy) return; busy = true; var i = await Task.Run(() => Gpu.Now()); busy = false;
                if (i == null) { gpu.Value.Text = "–"; gpu.Note.Text = "non leggibile"; return; }
                gpu.Set(i.Percent); gpu.Note.Text = i.Temp > 0 ? i.Temp + " °C" : " ";
            };
            updateMeters();
        }

        // ---- risultati ---------------------------------------------------------------
        void Results(Panel p)
        {
            var mine = last.Findings.Where(f => (f.Level == Level.Problem || f.Level == Level.Advice) && (f.Fix != null)).ToList();
            var yours = last.Findings.Where(f => (f.Level == Level.Problem || f.Level == Level.Advice) && f.Fix == null).OrderByDescending(f => f.Level).ThenByDescending(f => f.Points).ToList();
            var know = last.Findings.Where(f => f.Level == Level.Info).ToList(); var unk = last.Findings.Where(f => f.Level == Level.Unknown).ToList(); var fine = last.Findings.Where(f => f.Level == Level.Ok).ToList();
            var pilot = new StackPanel(); p.Children.Add(pilot); PilotCard(pilot, visit);
            // In cima le tre cose che contano di piu su questo PC. Sotto non si ripetono.
            var top = Worth.First(last.Findings, 3); if (top.Count > 0) { var c = Card(p, "Comincia da qui"); foreach (var f in top) FindingRow(c, f); yours = yours.Except(top).ToList(); mine = mine.Except(top).ToList(); }
            if (yours.Count > 0) { var c = Card(p, "Qui servi tu"); foreach (var f in yours) FindingRow(c, f); }
            if (mine.Count > 0) { var c = Card(p, "Posso farlo io"); foreach (var f in mine) FindingRow(c, f); }
            if (know.Count > 0) { var c = Card(p, "Da sapere"); foreach (var f in know) FindingRow(c, f); }
            if (unk.Count > 0) { var c = Card(p, "Non sono riuscito a leggere"); foreach (var f in unk) FindingRow(c, f); }
            Zones(p, "Zona per zona");
            var box = new StackPanel(); var b = new Button { Style = S("Ghost"), HorizontalAlignment = HorizontalAlignment.Left, Margin = Gap(0, 0, 0, 26) }; Action draw = null;
            draw = () =>
            {
                b.Content = showFine ? "Nascondi quello che va bene" : "Mostra quello che va bene (" + fine.Count + ")"; box.Children.Clear(); if (!showFine) return;
                foreach (var g in fine.GroupBy(f => f.Area)) { var c = Card(box, g.Key); foreach (var f in g) FindingRow(c, f); }
            };
            b.Click += (s, e) => { showFine = !showFine; draw(); }; draw(); if (fine.Count > 0) { p.Children.Add(b); p.Children.Add(box); }
        }
        // Le sette famiglie: prima della scansione quanti controlli ho per ognuna, dopo quanti sono a posto.
        void Zones(Panel p, string title)
        {
            var h = H(title, 19); h.Margin = Gap(0, 0, 0, 14); AutomationProperties.SetHeadingLevel(h, AutomationHeadingLevel.Level2); p.Children.Add(h); var g = new UniformGrid { Columns = 4, Margin = Gap(0, 0, 0, 12) }; p.Children.Add(g);
            foreach (var a in Scanner.Checks.GroupBy(c => c.Area))
            {
                var ids = new HashSet<string>(a.Select(c => c.Id)); int tot = ids.Count, ok = last == null ? 0 : last.Findings.Where(f => ids.Contains(f.Check)).GroupBy(f => f.Check).Count(x => x.All(f => f.Level == Level.Ok));
                var row = new DockPanel { Margin = Gap(0, 0, 16, 20) }; row.Children.Add(Album.Titolo(a.Key, 38)); var t = new StackPanel { Margin = Gap(Col - 38, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(T(a.Key, 16, "Text", true)); t.Children.Add(T(last == null ? Count(tot, "controllo", "controlli") : ok + " su " + tot + " a posto", 14, "Muted", false)); row.Children.Add(t); g.Children.Add(row);
            }
        }
        void FindingRow(Panel card, Finding f)
        {
            var look = Look[f.Level]; FrameworkElement lead = f.Level == Level.Ok ? (FrameworkElement)new Segno(Level.Ok, 20) : Album.Controllo(f.Check, f.Area, 38).Con(f.Level, B("Ink")); AutomationProperties.SetName(lead, look[2]); Button act = null;
            if (f.Fix != null) act = Btn(f.FixText ?? "Sistema", "Ghost", () => FixOne(f));
            else if (f.Steps != null) act = Btn("Come si fa", "Ghost", () => Steps(f.Title, f.Detail, f.Steps, f.Link, f.LinkText));
            else if (f.Link != null) act = Btn(f.LinkText ?? "Apri", "Ghost", () => Follow(f.Link));
            if (act != null) AutomationProperties.SetName(act, (string)act.Content + ": " + f.Title);
            var line = Row(card, lead, f.Title, f.Detail, act); if (f.Level == Level.Problem || f.Level == Level.Advice) Tag_(line.Title, Worth.OfCheck(f.Check)); var box = line.Box; FrameworkElement old; if (!rows.TryGetValue(f.Check, out old) || !old.IsDescendantOf(page)) rows[f.Check] = box; // con piu risultati dallo stesso controllo si va al piu importante
        }
        void Reveal(int i)
        {
            if (last == null || scanning) return; string id = Scanner.Checks[i].Id;
            FrameworkElement r; if (!rows.TryGetValue(id, out r) || !r.IsDescendantOf(page)) { showFine = true; Home(); }
            if (!rows.TryGetValue(id, out r) || !r.IsDescendantOf(page)) return;
            Win.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                scroll.ScrollToVerticalOffset(Math.Max(0, r.TransformToAncestor((Visual)page.Child).Transform(new Point()).Y - 120));
                var b = (Border)r; b.Background = B("Band"); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) }; t.Tick += (s, e) => { t.Stop(); b.Background = null; }; t.Start();
            }));
        }
        async Task FixOne(Finding f)
        {
            if (Busy()) return; var t = Catalog.Find(f.Fix); if (t == null) { Follow("pagina:migliora"); return; }
            if (t.Id.StartsWith("schermo|")) { if (!await TryScreen(t)) return; }
            else await Task.Run(() => t.Set(true));
            Solved(f.Check, f.Fix, t.Title); Say(t.Title + ": fatto." + (t.Reboot ? " Vale dal prossimo riavvio." : ""), true); if (Here == "pc") Home(); else if (Here == "trucchi") Go("trucchi");
        }
        void Solved(string check, string fix, string title)
        {
            if (last == null) return; int i = Scanner.Checks.FindIndex(c => c.Id == check);
            foreach (var x in last.Findings.Where(x => x.Check == check && (fix != null ? x.Fix == fix : x.Fix == null && x.Link == "pagina:pulizia")).ToList()) { x.Level = Level.Ok; x.Fix = null; x.Points = 0; x.Detail = "Sistemato adesso: " + title + "."; }
            foreach (var x in last.Plan.Where(x => fix != null && x.Mod != null && x.Mod.Id == fix)) x.Done = true;
            last.Rate(); Remember(last); if (i >= 0) { last.States[i] = last.Findings.Where(x => x.Check == check).Select(x => x.Level).DefaultIfEmpty(Level.Ok).Max(l => l == Level.Unknown ? Level.Ok : l); if (last.States[i] == Level.Ok) last.Tips[i] = Scanner.Checks[i].Title + ": sistemato"; }
        }
        bool Busy() { if (working) Say("Sto ancora lavorando: aspetta un momento.", null); return working; }

        // ---- "Fai tutto tu" --------------------------------------------------------------
        async Task ShowPlan()
        {
            if (Busy()) return;
            // Quello che nel frattempo e gia stato acceso da Migliora non si ripropone.
            var items = await Task.Run(() => last.Plan.Where(x => !x.Done && !Already(x)).ToList()); if (items.Count == 0) { Say("È già tutto fatto: premi Ricontrolla per il voto aggiornato.", true); return; }
            var ticks = new Dictionary<PlanItem, CheckBox>(); var p = new StackPanel();
            var intro = T("L'ho preparato per questo PC e per le tue risposte. Togli la spunta a quello che non vuoi.", 14.5, "Muted", false); intro.Margin = Gap(0, 0, 0, 14); p.Children.Add(intro);
            foreach (var g in items.GroupBy(x => x.Game != null ? 2 : x.Clean != null ? 1 : 0).OrderBy(g => g.Key))
            {
                if (g.Key > 0) { var h = T(g.Key == 1 ? "File da cancellare per sempre" : "Giochi che non apri da più di tre mesi", 14, "Text", true); h.Margin = Gap(0, 12, 0, 4); p.Children.Add(h); }
                if (g.Key == 2) p.Children.Add(T("Li toglie Steam, che ti chiede conferma per ognuno. Si possono riscaricare. Prima guarda che i salvataggi siano su Steam Cloud: non tutti i giochi li hanno.", 13.5, "Muted", false));
                foreach (var x in g)
                {
                    var text = new StackPanel { Width = 446 }; var name = T(x.Title, 15.5, "Text", true); Tag_(name, Worth.Of(x)); text.Children.Add(name); text.Children.Add(T(x.Why, 14, "Muted", false)); var kind = Scanner.Checks.FirstOrDefault(k => k.Id == x.Check);
                    var art = kind != null ? Album.Controllo(kind.Id, kind.Area, 34) : x.Clean != null ? new Disegno("cestino", "Componenti", 34) : new Disegno(x.Mod != null && x.Mod.Id.StartsWith("fivem") ? "video" : "accensione", "Windows", 34); art.Margin = Gap(4, 0, 16, 0); art.VerticalAlignment = VerticalAlignment.Center; var both = new StackPanel { Orientation = Orientation.Horizontal }; both.Children.Add(art); both.Children.Add(text);
                    var c = new CheckBox { Style = S("Tick"), IsChecked = x.Checked, Content = both, Margin = Gap(0, 9, 0, 9) }; AutomationProperties.SetName(c, x.Title); ticks[x] = c; p.Children.Add(c);
                }
            }
            var notes = new List<string>(); if (items.Any(x => x.Act != null && x.Game == null || x.Mod != null && x.Mod.Admin)) notes.Add("Windows ti chiederà una conferma: premi Sì.");
            notes.Add("Ogni modifica si può annullare in Cronologia" + (items.Any(x => x.Clean != null) ? "; i file cancellati invece non tornano." : "."));
            var end = T(string.Join(" ", notes.ToArray()), 13, "Muted", false); end.Margin = Gap(0, 12, 0, 0); p.Children.Add(end);
            var self = new StackPanel { Width = 480 }; self.Children.Add(T("D'ora in poi fallo da solo dopo ogni controllo", 15, "Text", true)); self.Children.Add(T("Solo le cose che ti propongo già con la spunta. " + "I file da cancellare e i giochi te li chiedo sempre. " + "Si spegne in Impostazioni.", 13.5, "Muted", false));
            var always = new CheckBox { Style = S("Tick"), IsChecked = After != "no", Content = self, Margin = Gap(0, 14, 0, 0) }; AutomationProperties.SetName(always, "D'ora in poi fallo da solo dopo ogni controllo"); bool free = !Pilot.On; if (free) p.Children.Add(always); // con "Pensa a tutto tu" e gia cosi
            if (!await Ask("Ecco cosa farei sul tuo PC", p, "Fai tutto", false, "Annulla")) { if (After.Length == 0) After = "no"; return; } if (free) After = always.IsChecked == true ? "si" : "no";
            var chosen = items.Where(x => ticks[x].IsChecked == true).ToList(); if (chosen.Count == 0) { Say("Non hai scelto niente: non è cambiato niente.", null); return; }
            await DoPlan(chosen);
        }
        internal static bool Already(PlanItem x) { try { return x.Mod != null && x.Mod.IsOn(); } catch (Exception) { return false; } }
        async Task DoPlan(List<PlanItem> chosen)
        {
            if (Busy()) return; working = true;
            Action<string> now = x => Win.Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => Say(x + "…", null))); // con la precedenza piu alta: una frase di passaggio non deve arrivare dopo il risultato e coprirlo
            var tweaks = chosen.Where(x => x.Mod != null && !x.Mod.Id.StartsWith("schermo|")).ToList();
            var done = new List<string>(); var failed = new List<string>(); long freed = 0; bool reboot = false; int was = last == null ? 0 : last.Score; Dictionary<string, string> before = null;
            try
            {
                // Il permesso della misura viaggia insieme alle modifiche per tutto il PC: cosi la conferma di Windows e una sola.
                denied = Elevated.No = false; var meter = chosen.FirstOrDefault(x => x.Key == Pilot.MeterKey); if (meter != null && (Native.IsAdmin() || !tweaks.Any(x => x.Mod.Admin))) meter = null; Elevated.With = meter == null ? null : Permit.Who;
                before = await Task.Run(() => Portrait());
                foreach (var x in chosen.Where(x => x.Act != null && x.Game == null && x != meter)) { now(x.Title); try { await Task.Run(x.Act); x.Done = true; done.Add(x.Title); if (x.Key == Pilot.MeterKey) Pilot.Metered(); } catch (Exception e) { failed.Add(x.Title + ": " + Plain(e)); } }
                var rep = await Task.Run(() => Mod.Many(tweaks.Select(x => x.Mod), false, now));
                if (meter != null)
                {
                    bool sent = Elevated.With == null; Elevated.With = null; if (!Elevated.No) try { await Task.Run(() => { if (sent) Permit.Settle(); else Permit.Give(); Pilot.Metered(); }); meter.Done = true; done.Add(meter.Title); } catch (Exception e) { failed.Add(meter.Title + ": " + Plain(e)); } // sent falso = le modifiche si sono fermate prima di arrivare alla conferma
                }
                denied = Elevated.No; done.AddRange(rep.Done); failed.AddRange(rep.Failed); Pilot.Mark(tweaks.Where(x => rep.Done.Contains(x.Mod.Title)).Select(x => x.Mod));
                foreach (var x in tweaks.Where(x => rep.Done.Contains(x.Mod.Title))) { x.Done = true; if (x.Mod.Reboot) reboot = true; if (x.Check != null) Solved(x.Check, x.Mod.Id, x.Title); else changed = true; }
                var swept = new List<PlanItem>();
                foreach (var x in chosen.Where(x => x.Clean != null))
                {
                    var c = x.Clean; now(c.Title);
                    try { var r = await Task.Run(() => c.Clean(null)); if (r.Files == 0 && r.Skipped > 0) { failed.Add(c.Title + ": i file sono in uso, riprova dopo un riavvio"); continue; } freed += r.Bytes; x.Done = true; done.Add(c.Title); if (x.Check != null) swept.Add(x); } catch (Exception e) { failed.Add(c.Title + ": " + Plain(e)); }
                }
                // Il punto torna solo se gli avanzi sono spariti davvero: si rimisura, con la stessa soglia del controllo.
                if (swept.Count > 0) { if (await Task.Run(() => CleanTarget.All().Where(t => t.Suggested).Sum(t => t.Measure().Bytes)) <= Scanner.JunkLimit) foreach (var x in swept) Solved(x.Check, null, x.Title); else changed = true; }
                // Gli schermi per ultimi: ognuno vuole la conferma a occhio.
                foreach (var x in chosen.Where(x => x.Mod != null && x.Mod.Id.StartsWith("schermo|")))
                    try { if (await TryScreen(x.Mod)) { done.Add(x.Title); x.Done = true; if (x.Check != null) Solved(x.Check, x.Mod.Id, x.Title); } else { Mod.Mind(x.Mod.Id, Mod.Refused); failed.Add(x.Title + ": rimesso com'era"); } } catch (Exception e) { failed.Add(x.Title + ": " + Plain(e)); }
            }
            finally { working = false; Elevated.With = null; } // se ci si e fermati prima, la conferma dopo non deve dare anche il permesso della misura
            // I giochi per ultimi: si apre Steam, e la conferma la chiede lui. Finche non risponde la persona, qui non e fatto niente.
            var games = new List<string>(); foreach (var x in chosen.Where(x => x.Game != null)) try { await Task.Run(x.Act); games.Add(x.Game.Title); await Task.Delay(400); } catch (Exception e) { failed.Add(x.Title + ": " + Plain(e)); }
            if (Here == "pc") Home();
            var p = new StackPanel(); if (games.Count > 0) { var st = T("Steam ti chiede conferma per: " + string.Join(", ", games.ToArray()) + ". Se non vedi la sua finestra, guarda nella barra in basso.", 14.5, "Text", false); st.Margin = Gap(0, 0, 0, 14); p.Children.Add(st); }
            if (done.Count > 0) { var d = T(Count(done.Count, "cosa sistemata", "cose sistemate") + (freed > 0 ? ", liberati " + Size(freed) : "") + ".", 15, "Text", true); p.Children.Add(d); foreach (var x in done) p.Children.Add(Bullet("\uE73E", "Good", x)); }
            if (last != null && last.Score != was) { var v = Change("Il voto", was, last.Score, "Muted"); v.Margin = Gap(0, 14, 0, 0); p.Children.Add(v); }
            if (done.Count > 0 && before != null)
            {
                var after = await Task.Run(() => Portrait()); var moved = before.Where(x => after.ContainsKey(x.Key) && after[x.Key] != x.Value).ToList();
                if (moved.Count > 0) { var h = T("Prima e dopo", 15, "Text", true); h.Margin = Gap(0, 14, 0, 0); p.Children.Add(h); foreach (var x in moved) { var row = T(x.Key + ": " + x.Value + " → " + after[x.Key], 14.5, "Muted", false); row.Margin = Gap(0, 4, 0, 0); p.Children.Add(row); } }
            }
            if (failed.Count > 0) { var f = T("Non riuscite", 15, "Text", true); f.Margin = Gap(0, 14, 0, 0); p.Children.Add(f); foreach (var x in failed) p.Children.Add(Bullet("\uE711", "Bad", x)); }
            if (reboot) { var r = T("Per completare, riavvia il PC quando ti fa comodo.", 14, "Muted", false); r.Margin = Gap(0, 14, 0, 0); p.Children.Add(r); }
            Say(failed.Count == 0 ? "Fatto: " + Count(done.Count, "cosa sistemata.", "cose sistemate.") : done.Count + " riuscite, " + failed.Count + " no.", failed.Count == 0);
            while (asking != null) await Task.Delay(200); // se c'e un'altra domanda aperta, il riassunto aspetta il suo turno
            await Ask(failed.Count == 0 ? done.Count == 0 && games.Count > 0 ? "Manca il tuo sì su Steam" : "Fatto" : done.Count == 0 ? "Non è andata" : "Fatto in parte", p, "Va bene", false, null);
        }
        // Pochi numeri che si vedono cambiare davvero, letti prima e dopo.
        static Dictionary<string, string> Portrait()
        {
            var d = new Dictionary<string, string>(); Action<string, Func<string>> put = (k, f) => { try { string v = f(); if (v != null) d[k] = v; } catch (Exception) { } };
            try { foreach (var s in Displays.All()) d[s.Name] = Displays.Nice(s.Hz) + " Hz"; } catch (Exception) { }
            put("Spazio libero", () => (new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).AvailableFreeSpace >> 30) + " GB"); put("Programmi che partono con Windows", () => StartupItem.All().Count(x => x.Starts).ToString(CultureInfo.InvariantCulture));
            put("Voci di FiveM già a posto", () => { var f = GameFile.For("fivem").FirstOrDefault(x => x.Writes); if (f == null) return null; var m = f.At("fps").AsMod(); return m == null ? null : m.Slots.Count(s => s.Is(s.Get())) + " su " + m.Slots.Length; }); return d;
        }
        UIElement Bullet(string icon, string brush, string text)
        {
            var g = new Grid { Margin = Gap(0, 6, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var i = new Segno(brush == "Bad" ? Level.Problem : Level.Ok, 16); i.HorizontalAlignment = HorizontalAlignment.Left; i.VerticalAlignment = VerticalAlignment.Top; i.Margin = Gap(0, 3, 0, 0); var t = T(text, 14, "Text", false); Grid.SetColumn(t, 1); g.Children.Add(i); g.Children.Add(t); return g;
        }
        // Cambia la frequenza in prova: se entro 15 secondi nessuno dice "si vede bene", torna da solo com'era.
        async Task<bool> TryScreen(Mod t)
        {
            if (asking != null) return false;
            var screen = await Task.Run(() => Displays.All().FirstOrDefault(x => "schermo|" + x.Key == t.Id)); if (screen == null) throw new Friendly("Questo schermo adesso non risponde.");
            string name = screen.Device; int best = (int)t.Slots[0].On, left = 15; bool kept = false;
            var text = T("", 15, "Muted", false); Action draw = () => text.Text = "Sto provando “" + t.Title + "”. Guarda quello schermo: se resta nero o si vede male non toccare niente, tra " + left + " secondi torna come prima."; draw();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; timer.Tick += (s, e) => { if (--left <= 0) { timer.Stop(); Answer(false); } else draw(); };
            // Qualunque cosa succeda da qui in poi, se nessuno ha detto di si lo schermo torna com'era.
            try
            {
                Trial = name; await Task.Run(() => Displays.Try(name, best)); timer.Start();
                if (asking == null && await Ask("Si vede bene?", text, "Sì, tieni così", false, "Torna come prima", true)) { timer.Stop(); await Task.Run(() => t.Set(true)); kept = true; }
            }
            finally { timer.Stop(); Trial = null; if (!kept) Displays.Revert(name); }
            return kept;
        }
        async Task SaveReport()
        {
            var r = last; if (r == null) return; string text = await Task.Run(() => Reports.Text(r));
            string file = await Task.Run(() => Reports.Save(text)); bool copied = Reports.Copy(text); if (file == null && !copied) { Say("Non riesco a salvare il rapporto sul desktop. Guarda se c'è spazio sul disco e riprova.", false); return; }
            string how = (copied ? "L'ho già copiato: apri la chat di chi ti aiuta e premi Ctrl+V. " : "") + (file == null ? "" : copied ? "È anche sul desktop, si chiama “" + System.IO.Path.GetFileNameWithoutExtension(file) + "”. " : "È sul desktop, si chiama “" + System.IO.Path.GetFileNameWithoutExtension(file) + "”: allegalo nella chat di chi ti aiuta. ");
            how += "Non l'ho mandato a nessuno: lo fai tu. Ho tolto il nome del tuo account e quello del PC. Dentro ci sono i componenti, i programmi, i giochi, le ultime partite e gli errori di OkCapo.";
            if (await Ask("Rapporto pronto", how, file == null ? "Ho capito" : "Fammelo leggere", false, file == null ? null : "Chiudi") && file != null) Launch(file);
        }
    }
}
