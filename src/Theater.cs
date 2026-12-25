using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OkCapoApp
{
    // Gli FPS di una partita, dall'inizio alla fine. Ci si passa sopra e si legge il numero di quel momento.
    public class Graph : FrameworkElement
    {
        readonly Trail t; readonly Brush line, area, grid, small, text, back; readonly Typeface face; int hover = -1; const double Left = 46, Foot = 30, Top = 8;
        public Graph(Trail trail, Color c, Func<string, Brush> b, FontFamily f)
        {
            t = trail; line = Tinte.Pieno(c); area = Tinte.Pieno(Color.FromArgb(38, c.R, c.G, c.B)); grid = b("Line"); small = b("Muted"); text = b("Text"); back = b("Ink"); face = new Typeface(f, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
            Height = 196; Cursor = Cursors.Cross; MouseMove += (s, e) => { double w = ActualWidth - Left; int i = w <= 0 ? -1 : (int)Math.Round((e.GetPosition(this).X - Left) / w * (t.Fps.Count - 1)); i = Math.Max(0, Math.Min(t.Fps.Count - 1, i)); if (i != hover) { hover = i; InvalidateVisual(); } }; MouseLeave += (s, e) => { hover = -1; InvalidateVisual(); };
            AutomationProperties.SetName(this, "Andamento degli FPS: da " + t.Fps.Min().ToString("0") + " a " + t.Fps.Max().ToString("0") + ", momento peggiore " + t.Worst.ToString("0"));
        }
        FormattedText F(string s, double size, Brush b) { return new FormattedText(s, CultureInfo.GetCultureInfo("it-IT"), FlowDirection.LeftToRight, face, size, b, null, TextFormattingMode.Ideal, 1); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth - Left, h = ActualHeight - Foot - Top; if (w < 60 || h < 40) return; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
            double max = Math.Max(30, t.Fps.Max()); double step = new[] { 10.0, 20, 30, 60, 100, 120, 200, 300, 600, 1200 }.First(x => max / x <= 4 || x == 1200), top = Math.Ceiling(max * 1.02 / step) * step; Func<double, double> y = v => Top + h - Math.Min(1, v / top) * h; Func<int, double> x0 = i => Left + w * i / (t.Fps.Count - 1);
            var pen = new Pen(grid, 1); for (double v = step; v <= top + 0.1; v += step) { d.DrawLine(pen, new Point(Left, Math.Round(y(v)) + 0.5), new Point(Left + w, Math.Round(y(v)) + 0.5)); var f = F(v.ToString("0"), 13.5, small); d.DrawText(f, new Point(Left - 12 - f.Width, y(v) - f.Height / 2)); } d.DrawLine(pen, new Point(Left, Top + h + 0.5), new Point(Left + w, Top + h + 0.5));
            var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(Left, Top + h), true, true); for (int i = 0; i < t.Fps.Count; i++) c.LineTo(new Point(x0(i), y(t.Fps[i])), false, false); c.LineTo(new Point(Left + w, Top + h), false, false); } d.DrawGeometry(area, null, g);
            var l = new StreamGeometry(); using (var c = l.Open()) { c.BeginFigure(new Point(x0(0), y(t.Fps[0])), false, false); for (int i = 1; i < t.Fps.Count; i++) c.LineTo(new Point(x0(i), y(t.Fps[i])), true, true); } d.DrawGeometry(null, new Pen(line, 2) { LineJoin = PenLineJoin.Round }, l);
            double min = t.Seconds / 60, every = new[] { 1.0, 2, 5, 10, 15, 30, 60, 120 }.First(m => min / m <= 5.5 || m == 120); d.DrawText(F("inizio", 13.5, small), new Point(Left, Top + h + 9)); for (double m = every; m <= min; m += every) { var f = F(m.ToString("0") + " min", 13.5, small); double at = Left + w * m / min; if (at + f.Width / 2 > Left + w) at = Left + w - f.Width / 2; if (at - f.Width / 2 > Left + 52) d.DrawText(f, new Point(at - f.Width / 2, Top + h + 9)); }
            // Il secondo peggiore, sempre scritto: e quello che si sente giocando.
            double wx = Left + w * Math.Min(1, t.WorstAt / t.Seconds), wy = y(t.Worst); var ring = new Pen(text, 2); d.DrawLine(new Pen(line, 1) { DashStyle = DashStyles.Dot }, new Point(wx, y(t.Fps[(int)Math.Min(t.Fps.Count - 1, Math.Round(t.WorstAt / t.Seconds * (t.Fps.Count - 1)))])), new Point(wx, wy)); d.DrawEllipse(back, ring, new Point(wx, wy), 4.5, 4.5); var worst = F(t.Worst.ToString("0"), 15, text); double tx = wx + 11 + worst.Width > Left + w ? wx - 11 - worst.Width : wx + 11; d.DrawText(worst, new Point(tx, wy - worst.Height / 2));
            if (hover < 0) return; double hx = x0(hover), hy = y(t.Fps[hover]); d.DrawLine(new Pen(small, 1), new Point(hx, Top), new Point(hx, Top + h)); d.DrawEllipse(line, new Pen(back, 2), new Point(hx, hy), 5, 5); double sec = t.Seconds * hover / (t.Fps.Count - 1); var tip = F(t.Fps[hover].ToString("0") + " FPS al minuto " + ((int)sec / 60) + ":" + ((int)sec % 60).ToString("00"), 14, back); double bx = Math.Min(hx + 12, Left + w - tip.Width - 20); d.DrawRoundedRectangle(text, null, new Rect(bx, Top, tip.Width + 20, tip.Height + 10), 3, 3); d.DrawText(tip, new Point(bx + 10, Top + 5));
        }
    }

    // La pagina "Gioca" e quello che c'e dentro ogni gioco.
    public partial class MainUi
    {
        string level = "fps";
        static Brush Pure(Color c) { return Tinte.Pieno(c); }
        // L'immagine del gioco, che in basso e a sinistra si scurisce fino al colore della pagina: li sopra si legge.
        Grid Stage(Art art, double height, string name)
        {
            var ink = ((SolidColorBrush)B("Ink")).Color; Func<double, Color> a = k => Color.FromArgb((byte)(255 * k), ink.R, ink.G, ink.B); var g = new Grid { Height = height, ClipToBounds = true, Background = B("Panel") };
            // Le immagini quadrate di Minecraft in alto hanno solo il cielo: di quelle si mostra il centro.
            if (art.Scene != null) { var pic = new System.Windows.Shapes.Rectangle { Fill = new ImageBrush(art.Scene) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center, AlignmentY = art.Scene.PixelWidth == art.Scene.PixelHeight ? AlignmentY.Center : AlignmentY.Top } }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); g.Children.Add(pic); if (!Calm) pic.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260))); }
            else if (art.Face != null) { var f = new Image { Source = art.Face, Width = height > 300 ? 210 : 112, Height = height > 300 ? 210 : 112, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = Gap(0, height > 300 ? 74 : 56, 90, 0) }; RenderOptions.SetBitmapScalingMode(f, BitmapScalingMode.HighQuality); g.Children.Add(f); }
            else { var big = H(name ?? "", 190); big.TextWrapping = TextWrapping.NoWrap; big.Foreground = Pure(art.Tint); big.Opacity = 0.1; big.HorizontalAlignment = HorizontalAlignment.Right; big.VerticalAlignment = VerticalAlignment.Top; big.Margin = Gap(0, 40, -30, 0); big.LineHeight = 200; g.Children.Add(big); }
            var down = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; foreach (var s in new[] { new[] { 0, 0.42 }, new[] { 0.16, 0.05 }, new[] { 0.42, 0.12 }, new[] { 0.78, 0.8 }, new[] { 1, 1.0 } }) down.GradientStops.Add(new GradientStop(a(s[1]), s[0])); g.Children.Add(new System.Windows.Shapes.Rectangle { Fill = down });
            var side = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; foreach (var s in new[] { new[] { 0, 0.86 }, new[] { 0.3, 0.6 }, new[] { 0.62, 0.0 } }) side.GradientStops.Add(new GradientStop(a(s[1]), s[0])); g.Children.Add(new System.Windows.Shapes.Rectangle { Fill = side }); return g;
        }
        StackPanel Number(string value, string what)
        {
            var s = new StackPanel { Margin = Gap(34, 0, 0, 0) }; s.Children.Add(new TextBlock { Text = value, FontFamily = new FontFamily("Bahnschrift SemiCondensed, Bahnschrift, Segoe UI"), FontStretch = FontStretches.Condensed, FontWeight = FontWeights.SemiBold, FontSize = 50, Foreground = B("Text"), LineHeight = 52, LineStackingStrategy = LineStackingStrategy.BlockLineHeight }); s.Children.Add(T(what, 14, "OnBand", false)); return s;
        }
        Button Act(string glyph, string text, string style, Color? fill, Func<Task> go)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(Icon(glyph, 18, null)); row.Children.Add(new TextBlock { Text = text, Margin = Gap(12, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center }); var b = Btn("", style, go); b.Content = row; b.MinHeight = 54; if (fill != null) { b.Background = Pure(fill.Value); b.Padding = Gap(34, 0, 38, 1); b.FontSize = 19; } AutomationProperties.SetName(b, text); return b;
        }
        static string When(DateTime d) { return d.Date == DateTime.Today ? "oggi" : d.Date == DateTime.Today.AddDays(-1) ? "ieri" : d.ToString("d MMMM", It); }

        async Task<Game> Chosen(List<Game> games) { if (gameId == null) gameId = Store.Pref("ultimo-gioco", ""); if (!games.Any(g => g.Id == gameId)) { var liked = Profile.Plays; var f = games.FirstOrDefault(g => liked.Contains(g.Id)) ?? games.FirstOrDefault(); gameId = f == null ? "" : f.Id; } await Task.FromResult(0); return games.FirstOrDefault(g => g.Id == gameId); }
        class View { public Art Art; public List<FpsResult> Past; public Trail Trail; public List<Tune> Tunes; public int Procs, Hz; public string Thief = ""; public List<string> Off = new List<string>(); public Boost Boost = new Boost(); public bool Away; public Dictionary<string, Art> Covers = new Dictionary<string, Art>(); }
        static List<Tune> TunesOf(string id, string level)
        {
            var l = new List<Tune>(); if (string.IsNullOrEmpty(id)) return l; try { if (id == "fivem") l.AddRange(FiveM.Tunes(level)); } catch (Exception e) { Plain(e); } foreach (var f in GameFile.For(id)) try { l.AddRange(f.At(level).Tunes()); } catch (Exception e) { Plain(e); } return l.GroupBy(t => t.Name).Select(g => g.OrderBy(t => t.Good).First()).ToList();
        }
        Lag LagOf(View w) { var x = w.Past.LastOrDefault(); if (x == null) return null; var sync = w.Tunes.FirstOrDefault(t => t.Name == "V-Sync"); return Lag.Of(MouseMeter.Saved, x.Average, x.State, sync != null && sync.Now == "Acceso", w.Hz); }
        static int MainHz(string game) { try { var s = Displays.ForGame(Displays.All(), game); return s == null ? 60 : Displays.Nice(s.Hz); } catch (Friendly) { return 60; } }
        static bool? Gsync(string game) { try { var s = Displays.ForGame(Displays.All(), game); return s == null ? null : Nv.Gsync(s.Device); } catch (Exception) { return null; } }

        async void Play()
        {
            int v = visit; if (page.Child == null || shown != null && !(page.Child is Grid)) page.Child = null; var games = await Load(() => Game.All()); if (v != visit) return; listed = games.ToDictionary(g => g.Id, g => g.Title); var g0 = await Chosen(games); string id = gameId;
            var w = await Load(() =>
            {
                var x = new View { Art = Art.Of(g0, true), Past = Matches.All().Where(m => m.Game == id).ToList(), Trail = Trail.Load(id), Tunes = TunesOf(id, "fps"), Procs = Process.GetProcesses().Length, Hz = MainHz(id), Thief = Store.Pref("ladro|" + id, ""), Away = !playing && Turbo.Elsewhere }; foreach (var g in games) x.Covers[g.Id] = Art.Of(g); if (id == "fivem") try { x.Off = Watched.Off(); } catch (Exception) { } x.Boost = BoostOf(g0); return x;
            }); if (v != visit) return;
            var all = new StackPanel(); page.Child = new Grid { Children = { all } }; scroll.ScrollToTop(); if (keepFor == v) { double to = keepAt; keepFor = -1; var none_ = Win.Dispatcher.BeginInvoke(new Action(() => scroll.ScrollToVerticalOffset(to)), System.Windows.Threading.DispatcherPriority.Loaded); } var tint = w.Art.Tint; double wide = Math.Max(900, scroll.ActualWidth);
            // ---- in alto: il gioco, il pulsante e i numeri
            double tall = Math.Max(340, Math.Min(470, Win.ActualHeight * 0.44)); var hero = Stage(w.Art, tall, g0 == null ? "" : g0.Title); all.Children.Add(hero); var over = new Grid { Margin = Gap(48, 0, 48, 34), VerticalAlignment = VerticalAlignment.Bottom }; if (tall < 420) over.Margin = Gap(48, 0, 48, 22); over.ColumnDefinitions.Add(new ColumnDefinition()); over.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); hero.Children.Add(over); var words = new StackPanel(); over.Children.Add(words);
            if (g0 == null) { var none = H("I tuoi giochi", 56); words.Children.Add(none); var t = T("Non ho trovato giochi installati. Aggiungine uno tu.", 16, "OnBand", false); t.Margin = Gap(0, 8, 0, 22); words.Children.Add(t); var ab = Act("\uE710", "Aggiungi un gioco", "Big", tint, () => { AddGame(); return Task.FromResult(0); }); ab.HorizontalAlignment = HorizontalAlignment.Left; words.Children.Add(ab); words.Children.Add(AgainBtn()); return; }
            if (w.Art.Logo != null) { var im = new Image { Source = w.Art.Logo, MaxWidth = 400, MaxHeight = 118, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left }; if (g0.Id.StartsWith("minecraft")) RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); AutomationProperties.SetName(im, g0.Title); words.Children.Add(im); }
            else { var h = H(g0.Title, g0.Title.Length > 18 ? 44 : 62); AutomationProperties.SetHeadingLevel(h, AutomationHeadingLevel.Level1); h.MaxWidth = 620; h.HorizontalAlignment = HorizontalAlignment.Left; words.Children.Add(h); }
            var state = T("", 17, "Text", false); state.Margin = Gap(0, 14, 0, 24); words.Children.Add(state); Action<string, string, string> say = (lead, brush, rest) => { state.Inlines.Clear(); state.Inlines.Add(new System.Windows.Documents.Run(lead + " ") { Foreground = B(brush), FontWeight = FontWeights.Medium }); state.Inlines.Add(new System.Windows.Documents.Run(rest) { Foreground = B("OnBand") }); };
            bool cfx = g0.Id == "fivem"; if (playing) say("Partita in corso.", "Good", "Puoi chiudere la finestra: OkCapo continua a lavorare."); else if (w.Away) say("Partita in corso.", "Good", FpsMeter.Busy ? "Il PC è preparato e sto misurando." : "Il PC è preparato."); else if (cfx && w.Off.Count > 0) say(w.Off.Count == 1 ? "Un servizio è spento." : w.Off.Count + " servizi sono spenti.", "Warn", "Alcuni server li chiedono accesi."); else say("PC pronto.", "Good", cfx ? "I servizi che i server controllano sono accesi." : Permit.On && !Shy(g0) ? "Misuro la partita e alla fine ti dico com'è andata." : "Quando giochi metto in silenzio gli altri programmi.");
            var row = new StackPanel { Orientation = Orientation.Horizontal }; words.Children.Add(row);
            if (playing) row.Children.Add(Act("\uE73E", "Rimetti tutto normale", "Big", tint, async () => { await StopPlaying(); Go("gioca"); Say("Tutto è tornato alla velocità normale.", true); })); else if (!w.Away) row.Children.Add(Act("\uE768", "Gioca", "Big", tint, () => Prepare(g0, null, true, true)));
            var set = Act("\uE9E9", wide < 1180 ? "Impostazioni" : "Impostazioni del gioco", "Solid", null, () => { Go("dentro"); return Task.FromResult(0); }); set.Margin = Gap(row.Children.Count > 0 ? 12 : 0, 0, 0, 0); row.Children.Add(set);
            var last1 = w.Past.LastOrDefault(); var lag = LagOf(w); var nums = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom }; if (last1 != null) { nums.Children.Add(Number(last1.Average.ToString("0", It), "FPS di media")); nums.Children.Add(Number(last1.Low.ToString("0", It), "momenti peggiori")); } if (lag != null) nums.Children.Add(Number(lag.Total.ToString("0", It), "ms di ritardo, stima")); string vote = last != null ? last.Score.ToString(It) : Store.Pref("voto", ""); if (vote.Length > 0 && wide > 1180) nums.Children.Add(Number(vote, "voto del PC")); Grid.SetColumn(nums, 1); over.Children.Add(nums);
            if (!Calm) { over.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))); }
            // ---- sotto: la partita e cosa fare
            var body = new StackPanel { Margin = Gap(48, 14, 48, 26) }; all.Children.Add(body); if (playing) Now(body); if (cfx && w.Off.Count > 0 && !playing) CheckCard(Card(body, "Controlli dei server"), v);
            var two = new Grid(); two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.65, GridUnitType.Star) }); two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) }); two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); body.Children.Add(two);
            var leftCol = new StackPanel(); two.Children.Add(leftCol); var top = new DockPanel { Margin = Gap(0, 0, 0, 12) }; leftCol.Children.Add(top); if (last1 != null) { var more = Btn("Tutti i dettagli", "Plain", () => Go("partita")); more.Margin = Gap(8, -6, -14, -6); DockPanel.SetDock(more, Dock.Right); top.Children.Add(more); var when = T(When(last1.When) + ", " + Math.Max(1, Math.Round(last1.Seconds / 60)).ToString("0", It) + " minuti", 14.5, "Muted", false); when.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(when, Dock.Right); top.Children.Add(when); } else if (MatchCard.All().Any(t => t.Game == id)) { var more = Btn("Com'è andata", "Plain", () => Go("partita")); more.Margin = Gap(8, -6, -14, -6); DockPanel.SetDock(more, Dock.Right); top.Children.Add(more); }
            var hl = H("Ultima partita", 19); hl.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetHeadingLevel(hl, AutomationHeadingLevel.Level2); top.Children.Add(hl);
            if (w.Trail != null && last1 != null) { leftCol.Children.Add(new Graph(w.Trail, tint, B, (FontFamily)Win.FindResource("Display"))); var low = WhyLow(id); if (low != null) leftCol.Children.Add(low); } else { var e = T(last1 != null ? "Di questa partita ho solo i numeri. Dalla prossima vedi qui i tuoi FPS, minuto per minuto." : Shy(g0) ? "Con i giochi Riot non misuro: il loro antitrucchi è molto severo." : Permit.On && Measure ? "Non l'ho ancora misurata. Gioca una volta: poi qui trovi i tuoi FPS, minuto per minuto." : "Accendi la misura e gioca una volta: qui trovi i tuoi FPS, minuto per minuto.", 16, "Muted", false); e.MaxWidth = 520; e.HorizontalAlignment = HorizontalAlignment.Left; e.Margin = Gap(0, 8, 0, 20); leftCol.Children.Add(e); }
            if (!playing && !w.Away && Measure && Session.WasShort(g0.Id)) { var few = T("L'ultima volta la partita era troppo corta per misurarla: servono almeno due minuti di gioco.", 14.5, "Muted", false); few.TextWrapping = TextWrapping.Wrap; few.MaxWidth = 520; few.HorizontalAlignment = HorizontalAlignment.Left; few.Margin = Gap(0, 6, 0, 12); leftCol.Children.Add(few); }
            var right = new StackPanel(); Grid.SetColumn(right, 2); two.Children.Add(right); Better(right, g0, w, last1, lag);
            // ---- la fila dei giochi
            var shelf = new WrapPanel { Margin = Gap(-6, 10, 0, 0) }; body.Children.Add(shelf); AutomationProperties.SetName(shelf, "I tuoi giochi"); foreach (var g in games) shelf.Children.Add(CoverOf(g, w.Covers[g.Id], g.Id == id));
            var plus = new Button { Style = S("Riga"), Width = 116, Height = 162, Padding = Gap(0, 0, 0, 0), ToolTip = "Aggiungi un gioco" }; var pi = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var pg = Icon("\uE710", 22, "Muted"); pg.HorizontalAlignment = HorizontalAlignment.Center; pi.Children.Add(pg); var pt = T("Aggiungi", 14, "Muted", false); pt.HorizontalAlignment = HorizontalAlignment.Center; pt.Margin = Gap(0, 10, 0, 0); pi.Children.Add(pt); plus.Content = pi; plus.Click += (s, e) => { try { AddGame(); } catch (Exception x) { Say(Plain(x), false); } }; AutomationProperties.SetName(plus, "Aggiungi un gioco"); shelf.Children.Add(plus); body.Children.Add(AgainBtn());
            if (g0.Id.StartsWith("mio:")) { var no = Btn("Togli " + g0.Title + " dalla lista", "Plain", () => { Game.RemoveMine(g0.Launch); gameId = null; Go("gioca"); }); no.HorizontalAlignment = HorizontalAlignment.Left; no.Margin = Gap(-12, 8, 0, 0); body.Children.Add(no); }
        }
        // ---- l'elenco dei giochi segue il PC: quelli nuovi entrano, quelli tolti escono, senza riaprire OkCapo
        Dictionary<string, string> listed = new Dictionary<string, string>(); string stamp; bool looking; int lookedAt, wholeAt;
        double keepAt; int keepFor = -1; void Redo() { keepAt = scroll.VerticalOffset; Go("gioca"); keepFor = visit; } // la pagina si rifa, ma resta dove si stava guardando
        Button AgainBtn() { var b = Btn("Manca un gioco? Ricontrolla", "Plain", () => { Again(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = Gap(-12, 6, 0, 0); return b; }
        async void Again()
        {
            if (Busy() || looking) return; looking = true; Say("Ricontrollo i giochi…", null);
            try { var l = await Task.Run(() => Game.All()); string note = Shops.Note(l); foreach (var x in Shops.Diary(l)) Store.Log(x); if (shown != null && shown.Id == "gioca") Redo(); Say(note, null); } catch (Exception e) { Say(Plain(e), false); } finally { looking = false; }
        }
        async void Fresher()
        {
            Func<int, int, bool> soon = (at, ms) => at != 0 && unchecked((uint)(Environment.TickCount - at)) < ms; Func<bool> quietNow = () => shown != null && shown.Id == "gioca" && !playing && !ending && !working && asking == null && pending == 0 && Win.IsVisible && Win.WindowState != WindowState.Minimized;
            if (looking || !quietNow() || soon(lookedAt, 8000)) return; looking = true;
            try
            {
                int v = visit; var s = await Task.Run(() => Shops.Stamp()); lookedAt = Environment.TickCount | 1; if (s == stamp && soon(wholeAt, 60000)) return; stamp = s; wholeAt = Environment.TickCount | 1; // ogni minuto si guarda tutto, anche se le date non cambiano
                var l = await Task.Run(() => Game.All()); if (v != visit || !quietNow()) return; var plus = l.Where(g => !listed.ContainsKey(g.Id)).Select(g => g.Title).ToArray(); var less = listed.Where(x => l.All(g => g.Id != x.Key)).Select(x => x.Value).ToArray(); if (plus.Length + less.Length == 0) return;
                Redo(); Say((plus.Length > 0 ? (plus.Length == 1 ? "Nuovo nell'elenco: " : "Nuovi nell'elenco: ") + string.Join(", ", plus) + ". " : "") + (less.Length > 0 ? (less.Length == 1 ? "Tolto, non è più installato: " : "Tolti, non sono più installati: ") + string.Join(", ", less) + "." : ""), null);
            }
            catch (Exception e) { Store.Log("ERRORE elenco dei giochi: " + e.Message); } finally { looking = false; }
        }
        void AddGame()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Scegli il gioco", Filter = "Programmi|*.exe" }; if (d.ShowDialog(Win) != true) return; Game.AddMine(d.FileName); gameId = "mio:" + d.FileName.ToLowerInvariant(); Go("gioca"); Say("Gioco aggiunto.", true);
        }
        ToggleButton CoverOf(Game g, Art art, bool on)
        {
            var box = new Grid { Width = 104, Height = 150 }; box.Clip = new RectangleGeometry(new Rect(0, 0, 104, 150), 5, 5); box.Children.Add(new System.Windows.Shapes.Rectangle { Fill = art.Cover == null ? B("Panel") : new ImageBrush(art.Cover) { Stretch = Stretch.UniformToFill } });
            // Il nome si scrive quando l'immagine non lo ha gia: FiveM, Minecraft e i giochi senza copertina.
            if (art.Cover == null || !g.Id.StartsWith("steam:")) { if (art.Cover == null) box.Children.Add(new Border { Height = 4, Background = Pure(art.Tint), VerticalAlignment = VerticalAlignment.Top }); if (art.Cover == null && art.Face != null) box.Children.Add(new Image { Source = art.Face, Width = 58, Height = 58, VerticalAlignment = VerticalAlignment.Top, Margin = Gap(0, 26, 0, 0) }); if (g.Id.StartsWith("minecraft") && art.Logo != null) box.Children.Add(new Image { Source = art.Logo, Width = 92, Margin = Gap(0, 12, 0, 0), VerticalAlignment = VerticalAlignment.Top }); if (!(g.Id == "minecraft" && art.Logo != null)) { var t = new TextBlock { Text = g.Id == "minecraft:prism" ? "Prism" : g.Title, FontSize = 14.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = B("Text"), MaxHeight = art.Cover == null && art.Face == null ? 96 : 42 }; box.Children.Add(art.Cover == null ? (UIElement)new Border { Padding = Gap(8, 0, 8, art.Face != null ? 12 : 0), VerticalAlignment = art.Face != null ? VerticalAlignment.Bottom : VerticalAlignment.Center, Child = t } : new Border { Background = Pure(Color.FromArgb(200, 10, 11, 13)), Padding = Gap(6, 5, 6, 6), VerticalAlignment = VerticalAlignment.Bottom, Child = t }); } }
            var b = new ToggleButton { Style = S("Cover"), Content = box, IsChecked = on, BorderBrush = Pure(art.Tint), Margin = Gap(0, 0, 8, 8), ToolTip = g.Title }; AutomationProperties.SetName(b, g.Title); b.Click += (s, e) => { gameId = g.Id; Store.SetPref("ultimo-gioco", gameId); Go("gioca"); }; return b;
        }

        // ---- dentro il gioco: adesso, consigliato e perche ---------------------------------------
        async void Inside_()
        {
            int v = visit; var games = await Load(() => Game.All()); if (v != visit) return; var g0 = await Chosen(games); if (g0 == null) { Go("gioca"); return; } string id = g0.Id, lv = level; bool three = id == "fivem" || id.StartsWith("minecraft"); if (!three) lv = "fps";
            var w = await Load(() => new { Art = Art.Of(g0, true), Tunes = TunesOf(id, lv), Files = GameFile.For(id), Last = Matches.All().LastOrDefault(m => m.Game == id), Nv = Shy(g0) ? null : Nv.Read(Nv.Programs(g0)), Boost = BoostOf(g0), Gpu = MainCard() }); if (v != visit) return;
            var tint = w.Art.Tint; var allp = new StackPanel(); page.Child = new Grid { Children = { allp } }; scroll.ScrollToTop(); var hero = Stage(w.Art, 236, g0.Title); allp.Children.Add(hero); var words = new StackPanel { Margin = Gap(48, 0, 48, 20), VerticalAlignment = VerticalAlignment.Bottom }; hero.Children.Add(words); var bk = Back_("Gioca", "gioca"); bk.Margin = Gap(-12, 0, 0, 4); words.Children.Add(bk);
            var h = H("Impostazioni di " + g0.Title, 42); AutomationProperties.SetHeadingLevel(h, AutomationHeadingLevel.Level1); words.Children.Add(h); var sub = T(w.Tunes.Count > 0 ? "Le ho lette dal gioco. Ti dico cosa cambiare e perché." : "Questo gioco non mette le sue impostazioni dove posso leggerle. Ti dico io cosa cambiare.", 16.5, "OnBand", false); sub.Margin = Gap(0, 4, 0, 0); words.Children.Add(sub);
            var body = new Grid { Margin = Gap(48, 14, 48, 34) }; body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.05, GridUnitType.Star) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 280 }); allp.Children.Add(body); var left = new StackPanel(); body.Children.Add(left); var right = new StackPanel(); Grid.SetColumn(right, 2); body.Children.Add(right);
            if (three)
            {
                var seg = new Border { BorderBrush = B("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Left, Margin = Gap(0, 0, 0, 14) }; var sp = new StackPanel { Orientation = Orientation.Horizontal }; seg.Child = sp; string[] names = { "Più FPS", "Equilibrato", "Più bello" };
                for (int i = 0; i < 3; i++) { string k = Tune.Levels[i]; var r = new RadioButton { Style = S("Segment"), GroupName = "livello", Content = names[i], IsChecked = k == lv, Background = Pure(tint) }; AutomationProperties.SetName(r, names[i]); r.Checked += (s, e) => { level = k; Go("dentro"); }; sp.Children.Add(r); } left.Children.Add(seg);
            }
            string brake = w.Last == null ? "" : w.Last.State; var rows = w.Tunes.OrderBy(t => t.Good).ThenBy(t => brake == "scheda" ? Tune.OnCpu(t.Name) : !Tune.OnCpu(t.Name)).ToList(); int bad = rows.Count(t => !t.Good);
            string goal = lv == "fps" ? "Consigliato" : "Diventa"; if (rows.Count > 0 && rows.Count <= 4) left.Children.Add(Table(rows, tint, goal)); else { if (bad > 0) left.Children.Add(Table(rows.Where(t => !t.Good).ToList(), tint, goal)); if (bad < rows.Count) left.Children.Add(Fine(rows.Where(t => t.Good).ToList(), tint, goal)); }
            CardRows(left, w.Boost);
            // I consigli scritti: solo quello che il file non dice, o tutto se il file non si legge.
            var recipe = Recipe.For(id, g0.Title); var menu = recipe != null ? recipe.Steps : GameFile.Menu(id); if (id == "fivem" && menu != null && AtLowest()) menu = menu.Skip(2).ToArray();
            if (menu != null) { var c = Card(left, rows.Count > 0 ? "In più, dal menu del gioco" : "Cosa cambiare nel menu del gioco"); if (rows.Count > 0) ((FrameworkElement)c.Parent).Margin = Gap(0, 0, 0, 0); int n = 0; foreach (var s in menu) { var g = new Grid { Margin = Gap(0, 9, 0, 9) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.Children.Add(M((++n).ToString(It), 15, "Muted")); var t = T(s, 15.5, "Text", false); Grid.SetColumn(t, 1); g.Children.Add(t); c.Children.Add(g); } if (recipe != null && recipe.Upscale && brake != "processore") Row(c, "DLSS e FSR", Recipe.Scaling(w.Gpu), null); }
            else if (rows.Count == 0) { var none = T("Non conosco ancora questo gioco. Le voci che di solito pesano di più sono ombre, riflessi, effetti ed erba. V-Sync spento se vuoi meno ritardo.", 16, "Muted", false); none.MaxWidth = 560; none.HorizontalAlignment = HorizontalAlignment.Left; left.Children.Add(none); }
            if (id == "fivem") { var c = Card(left, "Controlli dei server"); CheckCard(c, v); }

            // ---- a destra: quante modifiche, cosa frena, i pulsanti
            bool few = rows.Count < 5; // con poche voci lette non si puo dire che e tutto al massimo
            var big = H(rows.Count == 0 ? "Si cambiano dal gioco" : bad == 0 ? (few ? "Quello che leggo va già bene" : lv == "fps" ? "Già al massimo degli FPS" : "È già così") : (bad == 1 ? "Una modifica " : bad + " modifiche ") + (lv == "fps" ? "per avere più FPS" : lv == "medio" ? "per un buon equilibrio" : "per una grafica più bella"), 23); right.Children.Add(big);
            string lead = brake.Length == 0 ? "Gioca una partita misurata: ti dico quali voci contano di più sul tuo PC." : brake == "processore" ? "Nell'ultima partita frenava il processore: contano prima distanza e folla." : brake == "scheda" ? "Nell'ultima partita frenava la scheda video: contano prima ombre, riflessi ed erba." : brake == "limite" ? "Nell'ultima partita c'era un limite di FPS acceso: guarda V-Sync e limite di FPS." : "Nell'ultima partita processore e scheda video lavoravano alla pari."; if (lv == "bello") lead = "Il gioco sarà più bello e gli FPS scenderanno. Puoi tornare indietro quando vuoi."; else if (lv == "medio") lead = "Una via di mezzo: più bella del minimo, con meno FPS."; var lt = T(lead, 15.5, "OnBand", false); lt.Margin = Gap(0, 10, 0, 0); right.Children.Add(lt);
            if (w.Last != null && w.Last.Card >= 0) { var bars = new Grid { Margin = Gap(0, 22, 0, 0) }; bars.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); bars.ColumnDefinitions.Add(new ColumnDefinition()); bars.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var n = T("Scheda video", 15, "OnBand", false); bars.Children.Add(n); var pc = T(w.Last.Card + "%", 15, "Text", true); Grid.SetColumn(pc, 2); bars.Children.Add(pc); var track = new Grid { Height = 8, Margin = Gap(16, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, Background = B("Raised") }; track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w.Last.Card, GridUnitType.Star) }); track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 100 - w.Last.Card), GridUnitType.Star) }); track.Children.Add(new Border { Background = Pure(tint) }); Grid.SetColumn(track, 1); bars.Children.Add(track); right.Children.Add(bars); }
            bool ours = id == "fivem" || w.Files.Any(f => f.Writes); if (ours && bad > 0) { var go = Btn(bad == 1 ? "Applica" : "Applica tutte", "Big", async () => { await Task.Run(() => ApplyAll(id, lv)); changed = true; Go("dentro"); Say("Fatto. I valori di prima sono salvati.", true); }); go.Background = Pure(tint); go.MinHeight = 54; go.Margin = Gap(0, 24, 0, 0); right.Children.Add(go); }
            bool touched = false; try { touched = Mods(id, lv).Any(m => m.Touched); } catch (Exception e) { Plain(e); } if (touched) { var back = Btn("Rimetti com'era", "Plain", async () => { await Task.Run(() => { foreach (var m in Mods(id, "fps").Where(m => m.Touched)) m.Restore(); }); Go("dentro"); Say("Rimesso com'era.", true); }); back.MinHeight = 44; back.Margin = Gap(0, 8, 0, 0); right.Children.Add(back); }
            if (!ours && bad > 0) { var no = T("Cambiale tu dal menu del gioco. I file di questo gioco li leggo soltanto, per non creare problemi con l'antitrucchi.", 14.5, "Muted", false); no.Margin = Gap(0, 18, 0, 0); right.Children.Add(no); }
            if (w.Nv != null && (w.Nv.Vsync || w.Nv.Cap > 0)) { var gs = w.Nv.Vsync ? Nv.SyncSay(Gsync(id)) : null; var nv = T(w.Nv.Vsync ? gs[0] + ". " + gs[1] : "Nel pannello NVIDIA c'è un limite di " + w.Nv.Cap + " FPS. Se non l'hai messo tu apposta, toglilo da Gestisci impostazioni 3D, Frequenza fotogrammi massima.", 14.5, "Warn", false); nv.Margin = Gap(0, 20, 0, 0); right.Children.Add(nv); }
        }
        static string MainCard() { return Load_(() => { var all = Gpu.Cards(); var x = all.FirstOrDefault(y => !y.Integrated) ?? all.FirstOrDefault(); return x == null ? "" : x.Name; }) ?? ""; }
        static T Load_<T>(Func<T> f) where T : class { try { return f(); } catch (Exception) { return null; } }
        // Tutto quello che OkCapo puo scrivere per questo gioco: solo FiveM e Minecraft.
        static List<Mod> Mods(string id, string lv) { var l = new List<Mod>(); if (id == "fivem") { var m = FiveM.Graphics(lv); if (m != null) l.Add(m); } l.AddRange(GameFile.For(id).Where(f => f.Writes).Select(f => f.At(lv).AsMod()).Where(m => m != null)); return l; }
        static void ApplyAll(string id, string lv) { if (id == "fivem") FiveM.Apply(lv); foreach (var m in Mods(id, lv).Where(m => !m.IsOn())) m.Set(true); }
        // Quelle gia a posto stanno in una riga sola: chi vuole le apre.
        UIElement Fine(List<Tune> rows, Color tint, string goal)
        {
            var all = new StackPanel { Margin = Gap(0, 0, 0, 30) }; var head = new DockPanel { MinHeight = 44 }; all.Children.Add(head); var tick = Icon("\uE73E", 17, "Good"); tick.Width = 38; tick.TextAlignment = TextAlignment.Left; head.Children.Add(tick); UIElement list = null; Button b = null; string word = rows.Count == 1 ? "Una impostazione va già bene" : rows.Count + " impostazioni vanno già bene";
            b = Btn("Mostrale", "Plain", () => { if (list == null) all.Children.Add(list = Table(rows, tint, goal)); else list.Visibility = list.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; b.Content = list.Visibility == Visibility.Visible ? "Nascondi" : "Mostrale"; AutomationProperties.SetName(b, b.Content + ": " + word); }); AutomationProperties.SetName(b, "Mostrale: " + word); DockPanel.SetDock(b, Dock.Right); head.Children.Add(b); var t = T(word, 16, "Text", true); t.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(t); return all;
        }
        UIElement Table(List<Tune> rows, Color tint, string goal)
        {
            var g = new Grid { Margin = Gap(0, 0, 0, 30) }; foreach (var x in new[] { 2.5, 1.0, 1.35 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(x, GridUnitType.Star) }); int r = 0; Action<UIElement, int> put = (e, c) => { Grid.SetRow(e, r); Grid.SetColumn(e, c); g.Children.Add(e); }; Action line = () => { var b = new Border { Height = 1, Background = B("Line"), VerticalAlignment = VerticalAlignment.Bottom }; Grid.SetRow(b, r); Grid.SetColumnSpan(b, 3); g.Children.Add(b); };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) }); int k = 0; foreach (var x in new[] { "Impostazione", "Adesso", goal }) put(T(x, 14, "Muted", false), k++); line();
            foreach (var t in rows)
            {
                r++; g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); var n = new StackPanel { Margin = Gap(0, 9, 16, 10) }; n.Children.Add(T(t.Name, 16, "Text", true)); n.Children.Add(T(t.Why, 14, "Muted", false)); put(n, 0); var now = T(t.Now, 16, "OnBand", false); now.VerticalAlignment = VerticalAlignment.Center; put(now, 1);
                if (t.Good) { var ok = T("Va bene così", 15.5, "Muted", false); ok.VerticalAlignment = VerticalAlignment.Center; put(ok, 2); } else { var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; var a = Icon(t.Up ? "\uE74A" : "\uE74B", 14, null); a.Foreground = Pure(tint); s.Children.Add(a); var b = T(t.Best, 16, "Text", true); b.Margin = Gap(12, 0, 0, 0); s.Children.Add(b); put(s, 2); } line();
            }
            return g;
        }

        // ---- input lag ----------------------------------------------------------------------------
        async void LagPage()
        {
            int v = visit; var p = NewPage("Input lag", "Il tempo tra quando muovi il mouse e quando lo vedi sullo schermo. Meno è, meglio è."); var games = await Load(() => Game.All()); if (v != visit) return; var g0 = await Chosen(games); string id = g0 == null ? "" : g0.Id;
            var w = await Load(() => new { Last = Matches.All().LastOrDefault(m => m.Game == id), Hz = MainHz(id), Gs = Gsync(id), Screens = Load_(() => Displays.All()) ?? new List<Screen>(), Tunes = TunesOf(id, "fps"), Nv = Shy(g0) ? null : Nv.Read(Nv.Programs(g0)), Pc = new Pc() }); if (v != visit) return; var sync = w.Tunes.FirstOrDefault(t => t.Name == "V-Sync"); bool vs = sync != null && sync.Now == "Acceso" || w.Nv != null && w.Nv.Vsync && w.Gs != true; int mouse = MouseMeter.Saved;
            var now = w.Last == null ? null : Lag.Of(mouse, w.Last.Average, w.Last.State, vs, w.Hz); var c = Card(p, "Quanto ritardo hai" + (g0 == null ? "" : " su " + g0.Title));
            if (now == null) Row(c, "Prima serve una partita misurata", "Gioca qualche minuto con la misura accesa: poi faccio il conto con i tuoi FPS veri.", Btn("Vai alla misura", "Ghost", () => Go("mentre")));
            else
            {
                var tot = Row(c, "Circa " + now.Total.ToString("0", It) + " millesimi di secondo", "È una stima fatta con i tuoi numeri veri. Restano fuori il ritardo del monitor, quello del gioco e internet: per misurarli serve uno strumento apposta." + (now.KnowsMouse ? "" : " Per il mouse uso un valore medio: provalo qui sotto."), null); tot.Title.FontSize = 20; double most = new[] { now.Mouse, now.Game, now.Queue, now.Sync, now.Screen }.Max();
                Action<string, string, double> part = (n, why, ms) => { if (ms <= 0) return; var bar = new Grid { Width = 230 }; bar.ColumnDefinitions.Add(new ColumnDefinition()); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) }); bar.Children.Add(new Border { Height = 8, Background = B("Now"), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(3, 168 * ms / most), VerticalAlignment = VerticalAlignment.Center }); var t = T(ms.ToString("0.0", It) + " ms", 15, "Text", true); t.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(t, 1); bar.Children.Add(t); Row(c, n, why, bar); };
                part("Mouse", mouse > 0 ? "Parla al PC " + mouse + " volte al secondo." : "Non l'ho ancora provato.", now.Mouse); part("Gioco", "Con " + w.Last.Average.ToString("0", It) + " FPS di media. Più FPS, meno ritardo.", now.Game); part("Coda della scheda video", "La scheda video è al massimo e le immagini aspettano il loro turno.", now.Queue); part("V-Sync", "L'immagine aspetta lo schermo prima di comparire.", now.Sync); part("Schermo", w.Hz + " immagini al secondo.", now.Screen);
            }
            var m1 = Card(p, "Il tuo mouse"); Line mr = null; Button try_ = null; Func<int, string[]> tell = hz => MouseMeter.Say(hz, id == "fivem" || games.Any(g => g.Id == "fivem"));
            try_ = Btn(mouse > 0 ? "Riprova" : "Prova", "Ghost", async () => { int hz = 0; using (var mm = new MouseMeter(Win)) { for (int i = 5; i > 0; i--) { if (v != visit) return; mr.Title.Text = "Muovi il mouse in fretta: " + i; await Task.Delay(1000); } hz = mm.Rate(); } if (v != visit) return; if (hz == 0) { mr.Title.Text = "Non l'ho sentito muoversi abbastanza"; mr.Info.Text = "Riprova: muovilo in tondo, in fretta, per tutti i cinque secondi."; return; } MouseMeter.Saved = hz; Go("ritardo"); Say("Mouse provato: " + hz + " volte al secondo.", true); }); var said = tell(mouse); mr = Row(m1, said[0], said[1], try_);
            var fix = Card(p, "Cosa lo abbassa"); foreach (var id2 in new[] { "finestra", "mouse" })
            {
                var t = Catalog.Find(id2); if (t == null || t.Unfit != null && t.Unfit(w.Pc) != null) continue; bool on; try { on = t.IsOn(); } catch (Exception e) { Plain(e); continue; } Row(fix, t.Title, t.Info + (t.Beware == null ? "" : " " + t.Beware), Toggle(t.Title, on, want => { t.Set(want); changed = true; return null; }, t.IsOn, want => (want ? "Fatto: " : "Annullato: ") + t.Title + "."));
            }
            var slow = w.Screens.FirstOrDefault(s => s.Slow); if (slow != null) Row(fix, "Uno schermo può andare più veloce", "Va a " + Displays.Nice(slow.Hz) + " Hz ma arriva a " + Displays.Nice(slow.Best) + ".", Btn("Vai a Il tuo PC", "Ghost", () => Go("pc"))); else if (w.Screens.Count > 0) Row(fix, Icon("\uE73E", 18, "Good"), "Schermo alla sua velocità massima", w.Hz + " Hz.", null);
            if (sync != null) Row(fix, Icon(vs ? "\uE7BA" : "\uE73E", 18, vs ? "Warn" : "Good"), vs ? "V-Sync acceso in " + g0.Title : "V-Sync spento in " + g0.Title, vs ? "Spegnilo: i comandi arrivano prima. L'immagine può strapparsi un po'." : "È la scelta giusta per avere meno ritardo.", vs ? Btn("Vedi", "Ghost", () => Go("dentro")) : null);
            if (w.Nv != null) Row(fix, Icon(w.Nv.Vsync && w.Gs != true ? "\uE7BA" : "\uE73E", 18, w.Nv.Vsync && w.Gs != true ? "Warn" : "Good"), w.Nv.Vsync ? Nv.SyncSay(w.Gs)[0] : w.Nv.Extra().Count > 0 ? "Il pannello NVIDIA non forza il V-Sync" : "Nessun freno nascosto nel pannello NVIDIA", w.Nv.Vsync ? Nv.SyncSay(w.Gs)[1] : w.Nv.Cap > 0 ? "C'è però un limite di " + w.Nv.Cap + " FPS." : "Niente V-Sync forzato e nessun limite di FPS.", null);
            if (w.Nv != null) foreach (var x in w.Nv.Extra()) if (id != "fivem" || !x[0].StartsWith("DLSS", StringComparison.Ordinal)) Row(fix, Icon("\uE7BA", 18, "Warn"), x[0], x[1], null);
            if (w.Last == null || w.Last.State == "scheda") Row(fix, "Se la scheda video lavora al massimo", "Nei giochi che ce l'hanno accendi NVIDIA Reflex o AMD Anti-Lag. Negli altri, con NVIDIA: Pannello di controllo, Gestisci impostazioni 3D, Modalità a bassa latenza su Attivato. Se a frenare è il processore non cambia niente.", null);
        }

        // ---- l'ultima partita, per intero -----------------------------------------------------------
        async void MatchPage()
        {
            int v = visit; var p = NewPage("Ultima partita", null); var games = await Load(() => Game.All()); if (v != visit) return; var g0 = await Chosen(games); string id = gameId; var w = await Load(() => new { Past = Matches.All().Where(m => m.Game == id).ToList(), Tally = MatchCard.All().LastOrDefault(t => t.Game == id), Old = OldShuts(g0) }); var past = w.Past; var trail = Trail.Load(id); var card = await Load(MainCard); if (v != visit) return;
            if (w.Tally != null) { if (w.Tally.Crash != null) Store.SetPref("vista|" + id, w.Tally.Crash.Text); Report(p, w.Tally, past, w.Old); }
            if (past.Count == 0) { if (w.Tally == null) p.Children.Add(new Border { Margin = Gap(0, 0, 0, 34), Child = T("Per questo gioco non ho ancora partite misurate.", 16, "Muted", false) }); if (g0 != null) Shuts(p, g0, w.Old, w.Tally); return; } bool same = w.Tally == null || w.Tally.Fps(past) == past[past.Count - 1]; if (!same) { var d = past[past.Count - 1].When; var h = H("L'ultima partita che ho misurato è un'altra: " + When(d) + " alle " + d.ToString("HH:mm", It), 19); h.Margin = Gap(0, 0, 0, 14); p.Children.Add(h); } if (trail != null) { p.Children.Add(new Graph(trail, Art.Of(g0).Tint, B, (FontFamily)Win.FindResource("Display")) { Margin = Gap(0, 0, 0, 30) }); DropsCard(p, id); } Last(p, g0, past, card, w.Tally != null && same); if (g0 != null) Shuts(p, g0, w.Old, w.Tally);
        }
    }
}
