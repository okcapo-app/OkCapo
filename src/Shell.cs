using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace OkCapoApp
{
    // La finestra: barra, pagine, domande e messaggi. Le pagine stanno negli altri file.
    public partial class MainUi
    {
        public readonly Window Win;
        readonly ListBox nav; readonly Border page, welcomePage, welcomeArt, askBody, frame, bar, foot, who; readonly ScrollViewer scroll; readonly TextBlock status, askTitle, barTitle; readonly Marchio logo;
        readonly Grid overlay, welcome, shell; readonly Button askYes, askNo;
        readonly DispatcherTimer meters = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        TaskCompletionSource<bool> asking; IInputElement askedFrom;
        Action updateMeters; int pending, visit;
        static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
        static bool Calm { get { return Moto.Fermo; } }

        class Place { public string Id, Title, Icon, Under, Info; public Action Show; public bool Full; } // Under = la voce del menu sotto cui sta; Full = l'immagine arriva fino in cima
        readonly List<Place> places; readonly List<Place> rail = new List<Place>(); bool moving; public string Here { get { return shown == null ? "" : shown.Id; } }

        // before = la finestra di prima, quando si cambia colore: si rifa uguale, nello stesso posto e con gli stessi risultati.
        public MainUi(MainUi before = null)
        {
            using (var s = typeof(MainUi).Assembly.GetManifestResourceStream("Ui.xaml")) using (var x = new System.IO.StreamReader(s)) Win = (Window)XamlReader.Parse(Tema.Vesti(x.ReadToEnd()));
            // Sui portatili lo schermo puo essere piu basso della finestra: senza questo la barra in alto resterebbe fuori.
            var room = SystemParameters.WorkArea; Win.MinWidth = Math.Min(Win.MinWidth, room.Width); Win.MinHeight = Math.Min(Win.MinHeight, room.Height); Win.Width = Math.Min(Win.Width, room.Width); Win.Height = Math.Min(Win.Height, room.Height);
            nav = Find<ListBox>("Nav"); page = Find<Border>("Page"); scroll = Find<ScrollViewer>("Scroll"); status = Find<TextBlock>("Status"); frame = Find<Border>("Frame"); shell = Find<Grid>("Shell");
            overlay = Find<Grid>("Overlay"); askTitle = Find<TextBlock>("AskTitle"); askBody = Find<Border>("AskBody"); askYes = Find<Button>("AskYes"); askNo = Find<Button>("AskNo");
            welcome = Find<Grid>("Welcome"); welcomePage = Find<Border>("WelcomePage"); welcomeArt = Find<Border>("WelcomeArt"); who = Find<Border>("Who"); bar = Find<Border>("Bar"); foot = Find<Border>("Foot"); barTitle = Find<TextBlock>("BarTitle");
            logo = new Marchio(42, 12, ((SolidColorBrush)B("Off")).Color); Find<Border>("Logo").Child = logo;
            // Quando la testata esce dalla vista, il nome della pagina resta in alto.
            scroll.ScrollChanged += (s, e) => { bool full = shown != null && shown.Full; double at = scroll.VerticalOffset; barTitle.Opacity = at > (full ? 180 : 56) ? 1 : 0; bar.Opacity = !full || at > 180 ? 1 : 0; bar.IsHitTestVisible = bar.Opacity > 0; };
            using (var i = typeof(MainUi).Assembly.GetManifestResourceStream("icona.ico")) if (i != null) Win.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(i, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);

            places = new List<Place>
            {
                new Place { Id = "gioca", Title = "Gioca", Icon = "\uE7FC", Show = Play, Full = true },
                new Place { Id = "dentro", Title = "Impostazioni del gioco", Under = "gioca", Show = Inside_, Full = true },
                new Place { Id = "ritardo", Title = "Input lag", Under = "gioca", Show = LagPage },
                new Place { Id = "mentre", Title = "Mentre giochi", Under = "gioca", Show = Ready },
                new Place { Id = "partita", Title = "Ultima partita", Under = "gioca", Show = MatchPage },
                new Place { Id = "pc", Title = "Il tuo PC", Icon = "\uE9D9", Show = Home },
                new Place { Id = "migliora", Title = "Migliora", Icon = "\uE9E9", Show = Improve },
                new Place { Id = "storia", Title = "Novità", Icon = "\uE789", Show = StoryPage },
                new Place { Id = "altro", Title = "Altro", Icon = "\uE712", Show = More },
                new Place { Id = "rete", Title = "Rete e Wi-Fi", Icon = "\uE701", Under = "altro", Info = "Prova la connessione e il segnale", Show = Network },
                new Place { Id = "avvio", Title = "Avvio", Icon = "\uE7E8", Under = "altro", Info = "I programmi che partono da soli", Show = Startup },
                new Place { Id = "pulizia", Title = "Pulizia", Icon = "\uE74D", Under = "altro", Info = "Libera spazio dai file inutili", Show = Cleaning },
                new Place { Id = "novita", Title = "Aggiornamenti", Icon = "\uE895", Under = "altro", Info = "Driver, Windows e programmi", Show = News },
                new Place { Id = "parole", Title = "Parole difficili", Icon = "\uE82D", Under = "altro", Info = "BIOS, XMP, overlay: cosa vogliono dire", Show = WordsPage },
                new Place { Id = "trucchi", Title = "I trucchi dei tweaker: cosa è vero", Icon = "\uE82F", Under = "altro", Info = "Quali servono, quali no, e se ce ne sono su questo PC", Show = TruthPage },
                new Place { Id = "cronologia", Title = "Cronologia", Icon = "\uE81C", Under = "altro", Info = "Tutto quello che OkCapo ha cambiato: da qui si annulla", Show = History },
                new Place { Id = "impostazioni", Title = "Impostazioni", Icon = "\uE713", Under = "altro", Info = "Colore, profilo, avvisi", Show = Options }
            };
            AddMine();
            foreach (var x in places.Where(x => x.Under == null))
            {
                var mine = x; var row = new StackPanel(); var ic = Icon(x.Icon, 23, null); ic.HorizontalAlignment = HorizontalAlignment.Center; var top = new Grid(); top.Children.Add(ic); row.Children.Add(top); row.Children.Add(new TextBlock { Text = x.Title, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
                if (x.Id == "storia") { newsDot = new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = B("Now"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = Gap(30, -3, 0, 0), Visibility = Visibility.Collapsed }; top.Children.Add(newsDot); }
                var item = new ListBoxItem { Content = row }; AutomationProperties.SetName(item, x.Title); if (x.Id == "storia") newsItem = item; nav.Items.Add(item); rail.Add(x);
                // Da una pagina interna, la voce gia accesa riporta alla sua pagina principale.
                item.PreviewMouseLeftButtonUp += (s, e) => { if (item.IsSelected && Here != mine.Id) Go(mine.Id); }; item.KeyDown += (s, e) => { if ((e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Space) && Here != mine.Id) { e.Handled = true; Go(mine.Id); } };
            }
            askYes.Click += (s, e) => Answer(true); askNo.Click += (s, e) => Answer(false); Hear_();
            // Finestra bassa, o il pulsante della versione nuova sotto: le voci si stringono invece di far scorrere il menu.
            nav.SizeChanged += (s, e) => { double each = Math.Floor(Math.Min(82, Math.Max(62, nav.ActualHeight / Math.Max(1, nav.Items.Count)))); foreach (ListBoxItem x in nav.Items) if (x.Height != each) x.Height = each; };
            nav.SelectionChanged += (s, e) => { if (!moving && nav.SelectedIndex >= 0) Open(rail[nav.SelectedIndex]); };
            Find<Button>("MinB").Click += (s, e) => Win.WindowState = WindowState.Minimized;
            Find<Button>("CloseB").Click += (s, e) => Win.Close();
            var max = Find<Button>("MaxB"); max.Click += (s, e) => Win.WindowState = Win.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            // A tutto schermo Windows spinge la finestra qualche punto oltre il bordo: si rientra.
            Win.StateChanged += (s, e) => { bool m = Win.WindowState == WindowState.Maximized; frame.Padding = new Thickness(m ? 7 : 0); max.Content = m ? "\uE923" : "\uE922"; };
            Win.SourceInitialized += (s, e) => { int on = 1; Native.DwmSetWindowAttribute(new WindowInteropHelper(Win).Handle, 20, ref on, 4); Elevated.Owner = new WindowInteropHelper(Win).Handle; };
            Win.Closing += (s, e) =>
            {
                string t = Trial; if (t != null) { Displays.Revert(t); Answer(false); }
                if (working) { e.Cancel = true; Say("Sto finendo una modifica: tra un momento puoi chiudere.", null); return; }
                if (ending && !leaving && (DateTime.Now - endingAt).TotalSeconds < 20) { e.Cancel = true; Say("Sto finendo i conti della partita: tra un momento puoi chiudere.", null); return; }
                if (StayNear()) e.Cancel = true; // si sta giocando: la finestra si nasconde e il lavoro va avanti
            };
            meters.Tick += (s, e) => { if (updateMeters != null && Win.IsVisible && Win.WindowState != WindowState.Minimized) updateMeters(); Fresher(); Fewer.Peek(); };
            Native.CpuLoad(); Win.Closed += (s, e) => { Art.Forget(); ComeBack(); if (playing || ending) { var pf = proof; proof = null; if (pf != null) pf.Leave(); DropMeter(); if (Turbo.Mine) Turbo.Stop(); } if (round != null) { round.Dispose(); round = null; } };
            // Solo a finestra aperta: prima, le letture in sottofondo tornerebbero sul filo sbagliato.
            Win.Loaded += (s, e) => { meters.Start(); if (before == null) Enter(); else Adopt(before); };
        }
        // Lo schermo in prova adesso: se qualcosa va storto si rimette com'era.
        public static string Trial;
        public static Action<MainUi> Renewed; // chi tiene la finestra (Setup) deve sapere che e cambiata
        // Cambia colore subito: apre la stessa finestra con il colore nuovo e chiude quella di prima.
        void Dress(string name)
        {
            if (name == Tema.Nome) return;
            if (scanning || working || ending || asking != null || pending > 0) { Go("impostazioni"); Say("Sto finendo una cosa: riprova tra un momento.", null); return; }
            try { Tema.Scegli(name); } catch (Exception e) { string err = Plain(e); Go("impostazioni"); Say(err, false); return; }
            var n = new MainUi(this); var w = n.Win; bool big = Win.WindowState == WindowState.Maximized; var at = big ? Win.RestoreBounds : new Rect(Win.Left, Win.Top, Win.Width, Win.Height);
            w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = at.Left; w.Top = at.Top; w.Width = at.Width; w.Height = at.Height; w.ShowInTaskbar = Win.ShowInTaskbar; w.ShowActivated = Win.ShowActivated; if (big) w.WindowState = WindowState.Maximized;
            w.Show(); if (Application.Current != null) Application.Current.MainWindow = w; if (Renewed != null) Renewed(n); visit++; meters.Stop(); if (counting != null) counting.Stop(); leaving = true; Win.Close();
        }
        void Adopt(MainUi o)
        {
            last = o.last; states = o.states; tips = o.tips; changed = o.changed; showFine = o.showFine; pastCpu.AddRange(o.pastCpu); pastRam.AddRange(o.pastRam); pastGpu.AddRange(o.pastGpu); gameId = o.gameId;
            level = o.level; if (o.playing) { playing = true; swept = o.swept; o.swept = false; boosted = o.boosted; gameSeen = o.gameSeen; began = o.began; current = o.current; meter = o.meter; brake = o.brake; guarded = o.guarded; witness = o.witness; o.witness = null; if (witness != null) witness.Game = () => gamePids; gamePids = o.gamePids; proof = o.proof; o.proof = null; if (proof != null) proof.Pids = () => gamePids; procBefore = o.procBefore; if (meter != null) meter.Only = pid => gamePids.Contains(pid) && Hush.Front() == pid; round = o.round; o.round = null; o.playing = false; o.meter = null; if (o.watch != null) o.watch.Stop(); Watch(); }
            welcome.Visibility = Visibility.Collapsed; shell.Visibility = Visibility.Visible; ShowWho(); StartCounting(); Go("impostazioni"); if (swatch != null) swatch.Focus(); Say("Colore cambiato.", true);
        }
        T Find<T>(string n) where T : class { return (T)Win.FindName(n); }
        Brush B(string key) { return (Brush)Win.FindResource(key); }
        Style S(string key) { return (Style)Win.FindResource(key); }

        // ---- pagine ------------------------------------------------------------
        public void Front() { bool was = Near; ComeBack(); if (resting) Wake(); else if (was && Here == "gioca") Go("gioca"); if (Win.WindowState == WindowState.Minimized) Win.WindowState = WindowState.Normal; Win.Show(); Win.Activate(); }
        // Un errore che nessuno aspettava: l'app resta aperta e lo dice.
        public void Trouble(Exception e) { Say(e is Friendly ? e.Message : "Qualcosa non è andato, ma OkCapo resta aperto. L'ho annotato nel file registro.txt: lo trovi da Impostazioni, Apri la cartella.", false); }
        partial void AddMine();
        public void Go(string id) { var p = places.FirstOrDefault(x => x.Id == id); if (p == null) return; int i = rail.FindIndex(x => x.Id == (p.Under ?? p.Id)); if (nav.SelectedIndex != i) { moving = true; nav.SelectedIndex = i; moving = false; } Open(p); }
        Place shown; FrameworkElement sheetHead, sheetBody; // cosa si muove quando si cambia pagina: le scritte, non i campi di colore
        void Open(Place p)
        {
            bool same = shown == p; shown = p;
            visit++; updateMeters = null; barTitle.Text = p.Title; Grid.SetRow(scroll, p.Full ? 0 : 1); Grid.SetRowSpan(scroll, p.Full ? 2 : 1); scroll.Tag = p.Full ? "pieno" : null; bar.Opacity = p.Full ? 0 : 1; bar.IsHitTestVisible = !p.Full; if (!same) { sheetHead = null; sheetBody = null; } p.Show();
            if (Calm || same) return;
            foreach (var x in new[] { sheetHead, sheetBody })
            {
                if (x == null) continue;
                var move = new TranslateTransform(); x.RenderTransform = move; move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                x.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            }
        }
        async Task<TResult> Load<TResult>(Func<TResult> f) { pending++; try { return await Task.Run(f); } finally { pending--; } }

        // ---- pezzi di pagina -----------------------------------------------------
        static string Size(long b) { return b >= 1073741824L ? (b / 1073741824.0).ToString("0.0", It) + " GB" : (b / 1048576.0).ToString("0", It) + " MB"; }
        static string Count(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
        static Thickness Gap(double l, double t, double r, double b) { return new Thickness(l, t, r, b); }
        TextBlock T(string text, double size, string brush, bool bold)
        {
            size = size < 12.6 ? 13 : size < 13.6 ? 14 : size < 14.8 ? 15 : size < 15.8 ? 16 : size; // una scala sola: 13, 14, 15, 16
            var t = new TextBlock { Text = text, FontSize = size, Foreground = B(brush), FontWeight = bold ? FontWeights.Medium : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, LineHeight = Math.Round(size * 1.38), LineStackingStrategy = LineStackingStrategy.BlockLineHeight };
            Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular); return t;
        }
        TextBlock H(string text, double size) { return new TextBlock { Text = text, FontSize = size, FontFamily = (FontFamily)Win.FindResource("Display"), FontWeight = FontWeights.SemiBold, Foreground = B("Text"), TextWrapping = TextWrapping.Wrap, LineHeight = Math.Round(size * 1.14), LineStackingStrategy = LineStackingStrategy.BlockLineHeight }; }
        // I dati tecnici: cifre tutte della stessa larghezza, cosi si incolonnano e non ballano.
        TextBlock M(string text, double size, string brush) { return new TextBlock { Text = text, FontSize = size, FontFamily = (FontFamily)Win.FindResource("Mono"), Foreground = B(brush), TextTrimming = TextTrimming.CharacterEllipsis }; }
        TextBlock Icon(string glyph, double size, string brush)
        {
            var t = new TextBlock { Text = glyph, FontSize = size, FontFamily = (FontFamily)Win.FindResource("Icons"), VerticalAlignment = VerticalAlignment.Center }; if (brush != null) t.Foreground = B(brush); return t;
        }
        StackPanel NewPage(string title, string intro)
        {
            var head = new Grid(); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; head.Children.Add(words);
            var up = shown == null || shown.Under == null ? null : places.First(x => x.Id == shown.Under); if (up != null) { var b = Back_(up.Title, up.Id); b.Margin = Gap(-12, 0, 0, 2); words.Children.Add(b); }
            var h = H(title, 32); AutomationProperties.SetHeadingLevel(h, AutomationHeadingLevel.Level1); words.Children.Add(h);
            if (intro != null) { var i = T(intro, 15.5, "OnBand", false); i.Margin = Gap(0, 6, 0, 0); i.MaxWidth = 700; i.HorizontalAlignment = HorizontalAlignment.Left; words.Children.Add(i); }
            var art = Album.Titolo("pagina:" + title, 84); if (art != null) { art.Margin = Gap(32, 0, 8, 0); Grid.SetColumn(art, 1); head.Children.Add(art); }
            head.MinHeight = 88; var p = new StackPanel(); p.Children.Add(new Border { Visibility = Visibility.Collapsed }); // il primo posto resta vuoto: la testata sta fuori dalla colonna
            page.Child = Sheet(head, Gap(48, 10, 48, 18), p); scroll.ScrollToTop(); return p;
        }
        Button Back_(string text, string id) { var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(Icon("\uE76B", 11, null)); row.Children.Add(new TextBlock { Text = text, Margin = Gap(9, 0, 0, 1) }); var b = Btn("", "Plain", () => Go(id)); b.Content = row; b.HorizontalAlignment = HorizontalAlignment.Left; AutomationProperties.SetName(b, "Torna a " + text); return b; }
        // Una riga da premere: porta a un'altra pagina o fa una cosa sola.
        Button Link_(Panel to, string glyph, string brush, string title, string info, string end, Action go)
        {
            var g = new Grid { Margin = Gap(0, 12, 0, 12) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ic = Icon(glyph, 17, brush); ic.HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(ic); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(T(title, 16, "Text", true)); if (!string.IsNullOrEmpty(info)) { var i = T(info, 14, "Muted", false); i.Margin = Gap(0, 1, 0, 0); words.Children.Add(i); } Grid.SetColumn(words, 1); g.Children.Add(words);
            var tail = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = Gap(16, 0, 0, 0) }; if (!string.IsNullOrEmpty(end)) tail.Children.Add(T(end, 14, "Muted", false)); var arrow = Icon("\uE76C", 11, "Muted"); arrow.Margin = Gap(9, 1, 0, 0); tail.Children.Add(arrow); Grid.SetColumn(tail, 2); g.Children.Add(tail);
            if (to.Children.Count > 0) to.Children.Add(new Border { Height = 1, Background = B("Line") }); var b = Btn("", "Riga", go); b.Content = g; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Margin = Gap(-12, 0, -12, 0); AutomationProperties.SetName(b, title + (string.IsNullOrEmpty(info) ? "" : ". " + info)); to.Children.Add(b); return b;
        }
        // Le pagine che si usano meno, tutte insieme e con una riga che dice a cosa servono.
        void More()
        {
            var p = NewPage("Altro", null); foreach (var x in places.Where(x => x.Under == "altro")) { var y = x; Link_(p, x.Icon, "Text", x.Title, x.Info, null, () => Go(y.Id)); }
        }
        // Ogni pagina e fatta cosi: un campo verde che arriva ai bordi e, sotto, la colonna. Stessi margini, stessa larghezza massima.
        const double Wide = 1080;
        static UIElement Column(FrameworkElement x) { var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1000, GridUnitType.Star), MaxWidth = Wide + x.Margin.Left + x.Margin.Right }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); g.Children.Add(x); return g; }
        UIElement Sheet(FrameworkElement head, Thickness pad, StackPanel body)
        {
            sheetHead = head; sheetBody = body; body.Margin = Gap(48, 22, 48, 28); // le pagine partono tutte dallo stesso bordo a sinistra, come Gioca
            var all = new StackPanel(); all.Children.Add(new Border { Background = B("Head"), Padding = pad, Child = Column(head) }); all.Children.Add(Column(body)); return all;
        }
        // Due colonne per tutti i gruppi: nella prima il disegnino o il segno di stato, nella seconda si legge.
        const double Col = 56; const string Hang = "rientro";
        StackPanel Card(Panel parent, string heading)
        {
            var inner = new StackPanel { Margin = Gap(0, 0, 0, 34) };
            if (heading != null)
            {
                var h = H(heading, 19); h.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetHeadingLevel(h, AutomationHeadingLevel.Level2); var art = Album.Titolo(heading, 36); var top = new Grid { Margin = Gap(0, 0, 0, art == null ? 2 : 4) };
                if (art != null) { art.HorizontalAlignment = HorizontalAlignment.Left; top.Children.Add(art); h.Margin = Gap(Col, 0, 0, 1); inner.Tag = Hang; inner.Margin = Gap(Col, 0, 0, 34); }
                top.Children.Add(h); parent.Children.Add(top);
            }
            parent.Children.Add(inner); return inner;
        }
        class Line { public TextBlock Title, Info; public StackPanel Left; public Border Box; }
        Line Row(Panel card, string title, string info, UIElement right) { return Row(card, null, title, info, right); }
        Line Row(Panel card, UIElement lead, string title, string info, UIElement right)
        {
            var g = new Grid { Margin = Gap(0, 13, 0, 13) }; bool hang = Hang.Equals(card.Tag);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var r = new Line { Left = new StackPanel { VerticalAlignment = VerticalAlignment.Center } };
            if (lead != null)
            {
                var f = Sign(lead); f.HorizontalAlignment = HorizontalAlignment.Left; f.VerticalAlignment = f is Disegno ? VerticalAlignment.Center : VerticalAlignment.Top; if (!(f is Disegno)) f.Margin = Gap(0, 1, 14, 0); else f.Margin = Gap(0, 0, Col - f.Width, 0);
                if (hang) f.Margin = Gap(-Col + (36 - f.Width) / 2, f.Margin.Top, 0, 0); g.Children.Add(f);
            }
            r.Title = T(title, 15.5, "Text", true); r.Left.Children.Add(r.Title);
            r.Info = T(info ?? "", 13.5, "Muted", false); r.Info.Margin = Gap(0, 1, 0, 0); r.Info.MaxWidth = 700; r.Info.HorizontalAlignment = HorizontalAlignment.Left; if (!string.IsNullOrEmpty(info)) r.Left.Children.Add(r.Info);
            Grid.SetColumn(r.Left, 1); g.Children.Add(r.Left);
            if (right != null) { Grid.SetColumn(right, 2); ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center; r.Left.Margin = Gap(0, 0, 28, 0); g.Children.Add(right); }
            if (card.Children.Count > 0) card.Children.Add(new Border { Height = 1, Background = B("Line"), Margin = Gap(lead is Disegno && !hang ? Col : 0, 0, 0, 0) });
            r.Box = new Border { Child = g, CornerRadius = new CornerRadius(3), Margin = Gap(-10, 0, -10, 0), Padding = Gap(10, 0, 10, 0) }; card.Children.Add(r.Box); return r;
        }
        // Le icone di stato delle altre pagine diventano gli stessi segni del quadrante.
        static FrameworkElement Sign(UIElement lead)
        {
            var t = lead as TextBlock; if (t == null) return (FrameworkElement)lead; var k = Look.FirstOrDefault(x => x.Value[0] == t.Text); if (k.Value == null) return t;
            var s = new Segno(k.Key, 20); AutomationProperties.SetName(s, k.Value[2]); return s;
        }
        StackPanel Side(params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items) if (i != null) { if (p.Children.Count > 0) ((FrameworkElement)i).Margin = Gap(i is CheckBox ? 16 : 12, 0, 0, 0); p.Children.Add(i); }
            return p;
        }
        Button Btn(string text, string style, Func<Task> click)
        {
            var b = new Button { Content = text, Style = S(style) };
            b.Click += async (s, e) =>
            {
                bool had = b.IsKeyboardFocused; b.IsEnabled = false; string err = null;
                try { await click(); } catch (Exception x) { err = Plain(x); }
                b.IsEnabled = !Equals(b.Tag, "fatto"); Back(b, had);
                if (err != null) Say(err, false);
            };
            return b;
        }
        // Un comando spento perde il posto della tastiera: finito il lavoro, se nessuno l'ha preso, glielo si ridà.
        void Back(Control c, bool had) { var f = Keyboard.FocusedElement as UIElement; if (had && c.IsVisible && c.IsEnabled && (f == null || f == Win || !f.IsVisible)) c.Focus(); }
        // I lettori di schermo leggono ad alta voce quello che e appena cambiato.
        static void Speak(UIElement e) { var p = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(e); if (p != null) p.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged); }
        Button Btn(string text, string style, Action click) { return Btn(text, style, () => { click(); return Task.FromResult(0); }); }
        // Gli errori imprevisti finiscono nel diario; a chi usa l'app arriva una frase che si capisce.
        static string Plain(Exception e)
        {
            var a = e as AggregateException; if (a != null) e = a.Flatten().InnerException ?? e;
            if (e is Friendly) return e.Message;
            Store.Log("ERRORE " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
            return "Qualcosa non è andato: " + e.Message;
        }
        CheckBox Toggle(string name, bool on, Func<bool, string> apply, Func<bool> read, Func<bool, string> done)
        {
            var c = new CheckBox { IsChecked = on, Style = S("Toggle") }; AutomationProperties.SetName(c, name);
            // Checked/Unchecked e non Click: Click non scatta quando a premere e uno strumento di accessibilita.
            bool mine = false;
            RoutedEventHandler changed = async (s, e) =>
            {
                if (mine) return;
                bool want = c.IsChecked == true, had = c.IsKeyboardFocused; c.IsEnabled = false;
                var r = await Task.Run(() =>
                {
                    string err; bool now = !want;
                    try { err = apply(want); } catch (Exception x) { err = Plain(x); }
                    try { now = read(); } catch (Exception x) { err = err ?? Plain(x); }
                    return Tuple.Create(err, now);
                });
                mine = true; c.IsChecked = r.Item2; mine = false; c.IsEnabled = true; Back(c, had);
                if (r.Item1 != null) Say(r.Item1, false);
                else if (r.Item2 != want) Say("Windows non ha tenuto la modifica: " + name + ".", false);
                else Say(done(want), true);
            };
            c.Checked += changed; c.Unchecked += changed; return c;
        }
        Border Tag(string text, string brush)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(new Segno(brush == "Warn" ? Level.Advice : brush == "Bad" ? Level.Problem : Level.Ok, 14)); var t = T(text, 13, brush, true); t.Margin = Gap(7, 0, 0, 1); row.Children.Add(t);
            return new Border { Child = row, VerticalAlignment = VerticalAlignment.Center };
        }
        DispatcherTimer quiet;
        void Say(string text, bool? good)
        {
            status.Text = text; status.Foreground = B(good == null ? "Muted" : good.Value ? "Good" : "Bad"); if (good != null) Speak(status); foot.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible; if (quiet != null) quiet.Stop(); if (good == true) { if (quiet == null) { quiet = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) }; quiet.Tick += (s, e) => { quiet.Stop(); foot.Visibility = Visibility.Collapsed; }; } quiet.Start(); } // le buone notizie si leggono e spariscono; errori e lavori in corso restano
            // Durante l'ingresso la riga in basso non si vede: un errore va detto davanti.
            if (good == false && welcome.Visibility == Visibility.Visible) { var x = Ask("Non ci sono riuscito", text, "Ho capito", false, null); }
        }
        static void Launch(string target) { using (Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })) { } }

        // ---- domande e finestre di spiegazione -------------------------------------
        Task<bool> Ask(string title, string text, string yes, bool danger) { return Ask(title, T(text, 14.5, "Muted", false), yes, danger, "Annulla"); }
        Task<bool> Ask(string title, string text, string yes, bool danger, string no) { return Ask(title, T(text, 14.5, "Muted", false), yes, danger, no); }
        // preferNo = la scelta pronta sotto Invio e quella prudente, anche se l'altra non e pericolosa.
        Task<bool> Ask(string title, UIElement body, string yes, bool danger, string no, bool preferNo = false)
        {
            // Una domanda alla volta: se ce n'e gia una aperta, la seconda vale "no" e la prima non cambia.
            if (asking != null) return Task.FromResult(false);
            askTitle.Text = title; askBody.Child = body; ((ScrollViewer)askBody.Parent).ScrollToTop(); if (!Calm) { var up = new TranslateTransform(); ((UIElement)askTitle.Parent).RenderTransform = up; up.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); overlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120))); } askYes.Content = yes; askYes.Style = S(danger ? "Danger" : "Primary");
            askNo.Content = no ?? ""; askNo.Visibility = no == null ? Visibility.Collapsed : Visibility.Visible;
            askedFrom = Keyboard.FocusedElement; overlay.Visibility = Visibility.Visible; AutomationProperties.SetName(overlay, title);
            asking = new TaskCompletionSource<bool>();
            Win.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { (no == null || !danger && !preferNo ? askYes : askNo).Focus(); Speak(askTitle); }));
            return asking.Task;
        }
        void Answer(bool yes)
        {
            overlay.Visibility = Visibility.Collapsed; var a = asking; asking = null; if (askedFrom != null) askedFrom.Focus();
            if (a != null) a.TrySetResult(yes);
        }
        // Le istruzioni passo per passo, per quello che OkCapo non puo fare da solo.
        Task Steps(string title, string why, IEnumerable<string> steps, string link, string linkText)
        {
            var p = new StackPanel(); if (!string.IsNullOrEmpty(why)) { var w = T(why, 14, "Muted", false); w.Margin = Gap(0, 0, 0, 16); p.Children.Add(w); }
            int n = 0;
            foreach (var s in steps)
            {
                var g = new Grid { Margin = Gap(0, 0, 0, 11) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) }); g.ColumnDefinitions.Add(new ColumnDefinition());
                var num = M((++n).ToString(It), 15, "Muted"); num.Margin = Gap(0, 1, 0, 0); var t = T(s, 14.5, "Text", false); Grid.SetColumn(t, 1); g.Children.Add(num); g.Children.Add(t); p.Children.Add(g);
            }
            Explain(p, new[] { title, why }.Concat(steps).ToArray()); if (link == null) return Ask(title, p, "Ho capito", false, null);
            return Ask(title, p, linkText, false, "Chiudi").ContinueWith(x => { if (x.Result) Follow(link); }, TaskScheduler.FromCurrentSynchronizationContext());
        }
        async void Follow(string link) { try { if (link.StartsWith("pagina:")) Go(link.Substring(7)); else if (link == Bios.Link) await OpenBios(); else if (link == Bios.TestLink) await TestMemory(); else if (link == WindowsTest.Link) await OpenWindowsTest(); else Launch(link); } catch (Exception e) { Say(Plain(e), false); } }

        // ---- ingresso: profilo, password, domande -------------------------------------
        void Enter()
        {
            if (!Profile.Exists) SignUp(); else if (!Profile.StayIn) SignIn(); else if (!Profile.Finished) Questions(0); else { StartCounting(); Inside(false); }
        }
        void Inside(bool scan)
        {
            welcome.Visibility = Visibility.Collapsed; shell.Visibility = Visibility.Visible; ShowWho(); Announce();
            // Dopo un aggiornamento si apre una volta su cosa e cambiato. A chi e appena arrivato no, e nemmeno mentre si gioca: resta il puntino.
            bool tell = false; try { if (scan) Story.Seen(); else tell = Story.Begin() && !playing && !ending && !Turbo.Elsewhere; } catch (Exception e) { Store.Log("Novità: " + e.Message); }
            if (scan || Pilot.On && last == null && !tell && Store.Pref("voto", "").Length == 0 && !playing && !ending && !Turbo.Elsewhere) scanOnOpen = true; /* chiusa a meta del primo controllo: riparte da sola */ Go(tell ? "storia" : scan || last == null && Store.Pref("voto", "").Length == 0 ? "pc" : "gioca"); Dot();
            Win.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () => { try { string news = Renew.Done(); if (news != null) Say(news, true); var tidy = Task.Run(() => Renew.Tidy()); await AfterBios(); await Replace(); await MayPilot(); await MayLook(); } catch (Exception e) { Say(Plain(e), false); } }));
        }
        void ShowWho()
        {
            who.Child = null; var fresh = Fresh(); var nick = Profile.Nick; if (nick.Length == 0) return; var col = new StackPanel { Margin = Gap(0, 8, 0, 8) }; var face = Icon("\uE77B", 21, "Muted"); face.HorizontalAlignment = HorizontalAlignment.Center; col.Children.Add(face); col.Children.Add(new TextBlock { Text = nick, FontSize = 14, Foreground = B("Muted"), Margin = Gap(0, 7, 0, 0), MaxWidth = 76, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }); col.Children.Add(new TextBlock { Text = "OkCapo " + Latest.Mine.ToString(2), FontSize = 12, Foreground = B("Muted"), Margin = Gap(0, 3, 0, 0), HorizontalAlignment = HorizontalAlignment.Center }); var b = Btn("", "Riga", () => Go("impostazioni")); b.Padding = Gap(2, 0, 2, 0); b.Content = col; b.HorizontalContentAlignment = HorizontalAlignment.Center; AutomationProperties.SetName(b, nick + ", OkCapo " + Latest.Mine.ToString(2) + ", apri le Impostazioni"); if (fresh == null) { who.Child = b; return; } var two = new StackPanel(); two.Children.Add(fresh); two.Children.Add(b); who.Child = two;
        }
        StackPanel WelcomeStep(string over, string title, string text) // over = il passo
        {
            shell.Visibility = Visibility.Hidden; welcome.Visibility = Visibility.Visible; var p = new StackPanel();
            if (over != null) { var o = T(over, 14, "Muted", false); o.Margin = Gap(0, 0, 0, 6); p.Children.Add(o); }
            var h = H(title, 38); p.Children.Add(h); if (text != null) { var t = T(text, 17, "OnBand", false); t.Margin = Gap(0, 10, 0, 0); p.Children.Add(t); }
            bool moved = welcomePage.Child == null || over != lastOver; welcomePage.Child = p; Picture(over); if (moved) { lastOver = over; Scritte.RigaPerRiga(h); }
            if (moved && !Calm) welcomePage.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
            return p;
        }
        // A destra il marchio: si compone una volta all'apertura, e nelle tre domande si riempie un pezzo per volta.
        Marchio big; double bigAt = -1; string lastOver;
        void Picture(string over)
        {
            if (big == null) { big = new Marchio(300, 36, ((SolidColorBrush)B("Off")).Color); welcomeArt.Child = big; big.Loaded += (s, e) => { if (bigAt < 0) big.Componi(); }; }
            var q = over == null ? null : over.Split(' '); int k; int all; if (q == null || q.Length < 4 || !int.TryParse(q[1], out k) || !int.TryParse(q[3], out all) || all < 1) return; double at = k / (double)all; if (at == bigAt) return; big.Parte(Math.Max(0, bigAt), at); bigAt = at;
        }
        TextBox Field(Panel p, string label)
        {
            var l = T(label, 14, "Text", true); l.Margin = Gap(0, 26, 0, 6); var b = new TextBox { MaxLength = 24 }; AutomationProperties.SetName(b, label); p.Children.Add(l); p.Children.Add(b); return b;
        }
        PasswordBox Secret(Panel p, string label)
        {
            var l = T(label, 14, "Text", true); l.Margin = Gap(0, 18, 0, 6); var b = new PasswordBox { MaxLength = 128 }; AutomationProperties.SetName(b, label); p.Children.Add(l); p.Children.Add(b); return b;
        }
        void SignUp()
        {
            var p = WelcomeStep(null, "Ciao, sono OkCapo", "Controllo il tuo PC, ti dico come sta e lo miglioro. Partiamo da come ti chiami.");
            var nick = Field(p, "Nickname"); var pass = Secret(p, "Password");
            var stay = new CheckBox { Style = S("Tick"), Content = "Resta collegato su questo PC", IsChecked = true, Margin = Gap(0, 18, 0, 0) }; p.Children.Add(stay);
            var note = T("Il profilo resta su questo PC e non va su internet. Non usare una password importante, tipo quella dell'e-mail.", 13, "Muted", false); note.Margin = Gap(0, 16, 0, 0);
            var count = CountTick(p); p.Children.Add(note);
            var bad = T("", 14, "Bad", false); bad.Margin = Gap(0, 12, 0, 0); bad.Visibility = Visibility.Collapsed; AutomationProperties.SetLiveSetting(bad, AutomationLiveSetting.Assertive); p.Children.Add(bad);
            Func<Task> go = async () =>
            {
                string n = nick.Text, w = pass.Password, wrong = Profile.Problem(n, w); bool keep = stay.IsChecked == true;
                if (wrong != null) { bad.Text = wrong; bad.Visibility = Visibility.Visible; Speak(bad); ((UIElement)(n.Trim().Length < 2 ? (UIElement)nick : pass)).Focus(); return; }
                await Task.Run(() => Profile.Create(n, w, keep)); if (count != null) Tally.Answer(count.IsChecked == true); Questions(0);
            };
            var b = Btn("Crea il profilo", "Big", go); b.IsDefault = true; b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = Gap(0, 22, 0, 0); p.Children.Add(b);
            Win.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => nick.Focus()));
        }
        void SignIn()
        {
            var p = WelcomeStep(null, "Bentornato, " + Profile.Nick, "Scrivi la password del tuo profilo."); var pass = Secret(p, "Password");
            var stay = new CheckBox { Style = S("Tick"), Content = "Resta collegato su questo PC", Margin = Gap(0, 18, 0, 0) }; p.Children.Add(stay);
            var bad = T("Password sbagliata. Riprova.", 14, "Bad", false); bad.Margin = Gap(0, 12, 0, 0); bad.Visibility = Visibility.Collapsed; AutomationProperties.SetLiveSetting(bad, AutomationLiveSetting.Assertive); p.Children.Add(bad);
            var go = Btn("Entra", "Big", async () =>
            {
                string w = pass.Password; bad.Visibility = Visibility.Collapsed;
                if (!await Task.Run(() => Profile.Check(w))) { await Task.Delay(600); bad.Visibility = Visibility.Visible; Speak(bad); pass.Clear(); pass.Focus(); return; }
                if (stay.IsChecked == true) Profile.StayIn = true;
                if (!Profile.Finished) Questions(0); else { StartCounting(); Inside(false); }
            }); go.IsDefault = true;
            var lost = Btn("Password dimenticata", "Plain", async () =>
            {
                if (!await Ask("Rifaccio il profilo?", "Scegli un nuovo nickname e una nuova password, e rispondi di nuovo alle domande. Le modifiche già fatte al PC restano in Cronologia: le puoi annullare anche dopo.", "Rifai il profilo", false)) return;
                Profile.Reset(); SignUp();
            });
            var row = Side(go, lost); row.Margin = Gap(0, 24, 0, 0); p.Children.Add(row);
            Win.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => pass.Focus()));
        }

        // Tre domande: servono a scegliere cosa proporre, e a non proporre cose che danno fastidio.
        bool? wantsOn, wantsNews, wantsPics; // le spunte dell'ultimo passo, finche non si preme "Ho capito"
        async void Questions(int step)
        {
            if (step == 1 && !Profile.Gamer) step = 2;
            if (step == 0)
            {
                var p = WelcomeStep("Passo 1 di 2", "Per cosa usi di più il PC?", null); var pick = Profile.Use;
                var opts = new[] { Tuple.Create("gioco", "Giocare"), Tuple.Create("lavoro", "Studio o lavoro"), Tuple.Create("creo", "Video, foto, musica"), Tuple.Create("misto", "Un po' di tutto") };
                var g = Choices(p, 2, opts, new HashSet<string> { pick }, true); Next(p, null, "Avanti", () => { Profile.Use = g().FirstOrDefault() ?? "misto"; PilotStep(); });
            }
            else if (step == 1)
            {
                var p = WelcomeStep("Domanda 1 di 2", "A cosa giochi?", "Cerco i giochi installati…"); int v = ++visit;
                var games = await Load(() => Game.All()); if (v != visit) return;
                p = WelcomeStep("Domanda 1 di 2", "A cosa giochi?", games.Count > 0 ? "Questi li ho trovati sul PC. Tocca quelli che usi davvero." : "Non ho trovato giochi installati. Dimmi che genere ti piace.");
                var opts = games.Take(10).Select(x => Tuple.Create(x.Id, x.Title)).Concat(new[] { Tuple.Create("sparatutto", "Sparatutto veloci"), Tuple.Create("altro", "Altri giochi") }).ToArray();
                var had = Profile.Plays; if (had.Count == 0 && games.Count <= 4) had = new HashSet<string>(games.Select(x => x.Id));
                var g = Choices(p, 2, opts, had, false); Next(p, () => { Profile.Plays = g(); PilotStep(); }, "Avanti", () => { Profile.Plays = g(); Questions(2); });
            }
            else if (step == 2)
            {
                var p = WelcomeStep("Domanda 2 di 2", "Cosa vorresti di più?", "Scegline quante vuoi.");
                var all = new[] { Tuple.Create("fps", "Più FPS nei giochi"), Tuple.Create("comandi", "Comandi più pronti"), Tuple.Create("avvio", "Accensione più veloce"), Tuple.Create("spazio", "Più spazio libero"), Tuple.Create("pubblicita", "Meno pubblicità in Windows"), Tuple.Create("silenzio", "PC più silenzioso e fresco") };
                var opts = all.Where(x => Profile.Gamer || x.Item1 != "fps" && x.Item1 != "comandi").ToArray(); var had = Profile.Wants;
                var g = Choices(p, 2, opts, had, false);
                Next(p, () => { Profile.Wants = g(); if (Profile.Gamer) Questions(1); else PilotStep(); }, "Avanti", () => { Profile.Wants = g(); Questions(3); });
            }
            else
            {
                // Prima di toccare qualcosa si dice cosa si tocca. Le due cose che OkCapo fa da sola si scelgono qui.
                var p = WelcomeStep("Prima di cominciare", "Cosa tocco e cosa no", null); var said = new StackPanel { Margin = Gap(0, 22, 0, 0) }; p.Children.Add(said); Promise(said);
                string onSays = (Installer.IsInstalled ? "Accendi OkCapo col PC" : "Installa OkCapo e accendila col PC") + ", senza finestre. Quando apri un gioco rallenta gli altri programmi, e alla fine li rimette normali.";
                var always = new CheckBox { Style = S("Tick"), Content = T(onSays, 15, "Text", false), IsChecked = wantsOn ?? Guard.Wish != "no", Margin = Gap(0, 8, 0, 0) }; AutomationProperties.SetName(always, onSays); p.Children.Add(always);
                const string freshSays = "Mi aggiorno da sola quando esce una versione nuova. Guardo su GitHub una volta al giorno, e mai mentre giochi.";
                var tell = new CheckBox { Style = S("Tick"), Content = T(freshSays, 15, "Text", false), IsChecked = wantsNews ?? (Latest.Wish != "no" && Latest.Alone != "no"), Margin = Gap(0, 12, 0, 0) }; AutomationProperties.SetName(tell, freshSays); p.Children.Add(tell);
                var pics = new CheckBox { Style = S("Tick"), Content = T(Foto.Says, 15, "Text", false), IsChecked = wantsPics ?? Foto.Wish != "no", Margin = Gap(0, 12, 0, 0) }; AutomationProperties.SetName(pics, Foto.Says); if (Profile.Gamer) p.Children.Add(pics); // chi non gioca non ha foto da vedere: gliele propone Gioca, se un giorno servono
                Next(p, () => { wantsOn = always.IsChecked == true; wantsNews = tell.IsChecked == true; wantsPics = pics.IsChecked == true; Questions(2); }, "Ho capito, controlla il PC", async () => { wantsOn = wantsNews = wantsPics = null; Latest.Wish = Latest.Alone = tell.IsChecked == true ? "si" : "no"; if (Profile.Gamer) Foto.Wish = pics.IsChecked == true ? "si" : "no"; bool stay = always.IsChecked == true; if (stay && !Turbo.Auto && !Turbo.AutoUnset) Turbo.Auto = true; if (!stay && Guard.Enabled) await Task.Run(() => Guard.Disable()); Guard.Wish = stay ? "vuole" : "no"; Profile.Finished = true; Store.Log("Profilo pronto"); StartCounting(); Inside(true); });
            }
        }
        Func<HashSet<string>> Choices(Panel p, int columns, Tuple<string, string>[] opts, HashSet<string> chosen, bool one)
        {
            var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = columns, Margin = Gap(-5, 20, -5, 0) }; var all = new List<System.Windows.Controls.Primitives.ToggleButton>();
            foreach (var o in opts)
            {
                var b = new System.Windows.Controls.Primitives.ToggleButton { Style = S("Choice"), Tag = o.Item1, IsChecked = chosen.Contains(o.Item1), Margin = Gap(5, 5, 5, 5) }; var art = Album.Scelta(o.Item1, 34); var word = new TextBlock { Text = o.Item2, FontSize = 16, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = Gap(art == null ? 0 : 13, 0, 0, 1) };
                var both = new DockPanel(); if (art != null) both.Children.Add(art); both.Children.Add(word); b.Content = both;
                AutomationProperties.SetName(b, o.Item2);
                if (one) b.Click += (s, e) => { foreach (var x in all) x.IsChecked = x == b; };
                all.Add(b); g.Children.Add(b);
            }
            p.Children.Add(g); return () => new HashSet<string>(all.Where(x => x.IsChecked == true).Select(x => (string)x.Tag));
        }
        void Next(Panel p, Action back, string text, Func<Task> go) { Next(p, back, Btn(text, "Big", go)); }
        void Next(Panel p, Action back, string text, Action go) { Next(p, back, Btn(text, "Big", go)); }
        void Next(Panel p, Action back, Button n)
        {
            n.IsDefault = true; var row = back == null ? Side(n) : Side(n, Btn("Indietro", "Plain", back)); row.Margin = Gap(0, 26, 0, 0); p.Children.Add(row);
            Win.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => n.Focus()));
        }
    }
}
