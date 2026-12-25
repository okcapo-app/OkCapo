using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace OkCapoApp
{
    // Il quadrante e il marchio in grande: ogni tacca e un controllo vero, raccolto con quelli della sua famiglia.
    // Mentre controllo il PC l'anello gira e le tacche si accendono; alla fine si ferma, si disegna la spunta e resta la mappa del PC:
    // ci si passa sopra e si legge cosa ha trovato.
    public class Dial : FrameworkElement
    {
        class Mark { public string Tip; public Level Level; public double Glow, Angle; public int Group; }
        class Arc { public Color Color; public double From, To; }
        readonly List<Mark> marks = new List<Mark>(); readonly List<Arc> arcs = new List<Arc>();
        readonly ToolTip tip = new ToolTip { Placement = System.Windows.Controls.Primitives.PlacementMode.Mouse };
        readonly Color off, line; int hover = -1; bool live, spinning; TimeSpan last; double step, speed, landing = -1, landFrom, check; Action settled;
        public event Action<int> Picked;
        public double Turn { get; private set; }

        public Dial(Func<string, Brush> brush)
        {
            off = ((SolidColorBrush)brush("Off")).Color; line = ((SolidColorBrush)brush("Band")).Color;
            Loaded += (s, e) => { if (spinning || landing >= 0) Start(); }; Unloaded += (s, e) => { Stop(); tip.IsOpen = false; };
        }
        // Le famiglie stanno vicine anche se i controlli arrivano in un altro ordine.
        public void Setup(IList<string> areas)
        {
            marks.Clear(); arcs.Clear(); int n = areas.Count; if (n == 0) return; var names = areas.Distinct().ToList(); const double gap = 0.075; step = (2 * Math.PI - gap * names.Count) / n; double a = -Math.PI / 2 + gap / 2;
            foreach (var x in areas) marks.Add(new Mark { Group = names.IndexOf(x) });
            for (int g = 0; g < names.Count; g++)
            {
                var arc = new Arc { Color = Tinte.Di(names[g]), From = a }; foreach (var m in marks.Where(m => m.Group == g)) { m.Angle = a + step / 2; a += step; }
                arc.To = a; a += gap; arcs.Add(arc);
            }
            InvalidateVisual();
        }
        public void Mark_(int i, Level level, string text)
        {
            if (i < 0 || i >= marks.Count) return; var m = marks[i]; if (spinning && !Moto.Fermo && level != Level.Waiting && level != Level.Running && m.Level != level) m.Glow = 1;
            m.Level = level; m.Tip = text; InvalidateVisual();
        }
        // from: a che punto era il giro quando la pagina e stata ridisegnata.
        public void Spin(double from) { Turn = from; if (Moto.Fermo) { Turn = 0; return; } spinning = true; Start(); }
        public void Land(double from, Action done) { if (Moto.Fermo) { done(); return; } settled = done; Turn = landFrom = from; landing = 0; Start(); }
        void Start() { if (live) return; live = true; last = TimeSpan.Zero; CompositionTarget.Rendering += Frame; }
        void Stop() { if (!live) return; live = false; CompositionTarget.Rendering -= Frame; }
        void Frame(object s, EventArgs e)
        {
            var t = ((RenderingEventArgs)e).RenderingTime; if (last == TimeSpan.Zero) { last = t; return; }
            double dt = Math.Min(0.05, (t - last).TotalSeconds); if (dt <= 0) return; last = t; bool more = spinning;
            foreach (var m in marks) if (m.Glow > 0) { m.Glow = Math.Max(0, m.Glow - dt * 1.5); more = true; }
            if (spinning) { speed = Math.Min(0.8, speed + dt * 1.2); Turn = (Turn + dt * speed) % (2 * Math.PI); }
            else if (landing >= 0)
            {
                landing += dt; double end = landFrom > Math.PI ? 2 * Math.PI : 0; Turn = landFrom + (end - landFrom) * Anello.Dolce(landing / 0.75);
                check = landing < 0.72 ? Anello.Dolce((landing - 0.12) / 0.38) : Math.Max(0, 1 - (landing - 0.72) / 0.14) + 1; more = true; // sopra 1 sta svanendo
                if (landing >= 0.86) { landing = -1; Turn = 0; check = 0; more = false; if (settled != null) { var f = settled; settled = null; f(); } }
            }
            InvalidateVisual(); if (!more) Stop();
        }

        public const double Out = 13; // spazio per le tacche che sporgono
        double Radius { get { return Math.Min(ActualWidth, ActualHeight) / 2 - Out; } }
        protected override void OnRender(DrawingContext d)
        {
            double r = Radius; if (r < 20 || marks.Count == 0) return; var c = new Point(ActualWidth / 2, ActualHeight / 2); d.DrawEllipse(Brushes.Transparent, null, c, r + Out, r + Out);
            double lung = r * 0.165, thick = Math.Max(2.5, step * r * 0.52), k = r / 150;
            for (int g = 0; g < arcs.Count; g++)
            {
                var a = arcs[g]; bool seen = marks.Any(m => m.Group == g && m.Level != Level.Waiting); double ra = r - lung - 8 * k; var geo = new StreamGeometry();
                using (var x = geo.Open()) { double f = a.From + Turn + 0.01, t = a.To + Turn - 0.01; x.BeginFigure(new Point(c.X + ra * Math.Cos(f), c.Y + ra * Math.Sin(f)), false, false); x.ArcTo(new Point(c.X + ra * Math.Cos(t), c.Y + ra * Math.Sin(t)), new Size(ra, ra), 0, t - f > Math.PI, SweepDirection.Clockwise, true, false); }
                geo.Freeze(); d.DrawGeometry(null, new Pen(Tinte.Pieno(seen ? a.Color : Tinte.Mix(line, a.Color, 0.38)), 2.6 * k), geo);
            }
            for (int i = 0; i < marks.Count; i++)
            {
                var m = marks[i]; double a = m.Angle + Turn, h = i == hover ? 4 : 0, inner = r - lung, outer = r + h; Color col = m.Level == Level.Ok || m.Level == Level.Info ? Tinte.Carta : Segno.Colori[m.Level]; if (m.Level == Level.Waiting) col = off;
                if (m.Level == Level.Advice) outer += 6 * k; else if (m.Level == Level.Problem) outer += 11 * k; else if (m.Level == Level.Waiting) { inner += lung * 0.18; outer -= lung * 0.18; }
                if (m.Glow > 0) { Anello.Alone(d, col, c, a, inner, outer, thick, m.Glow); outer += 4 * m.Glow * m.Glow; }
                if (m.Level == Level.Unknown) Anello.Tacca(d, null, Tinte.Tratto(col, 1.4, PenLineCap.Flat), c, a, inner + 0.7, outer - 0.7, thick - 1.4);
                else if (m.Level == Level.Info) { double mid = (inner + outer) / 2; Anello.Tacca(d, Tinte.Pieno(col), null, c, a, inner, mid - 2, thick); Anello.Tacca(d, Tinte.Pieno(col), null, c, a, mid + 2, outer, thick); }
                else Anello.Tacca(d, Tinte.Pieno(col), null, c, a, inner, outer, thick);
            }
            if (check > 0) { double via = check > 1 ? check - 1 : 1; Anello.Spunta(d, Tinte.Pieno(Color.FromArgb((byte)(255 * via), 0xF7, 0xA2, 0x3A)), c, r * 0.72, Math.Min(1, check)); }
        }
        int At(Point p)
        {
            var v = p - new Point(ActualWidth / 2, ActualHeight / 2); double r = Radius; if (spinning || marks.Count == 0 || v.Length < r * 0.8 || v.Length > r + Out) return -1;
            double a = Math.Atan2(v.Y, v.X) - Turn; for (int i = 0; i < marks.Count; i++) { double q = Math.IEEERemainder(a - marks[i].Angle, 2 * Math.PI); if (Math.Abs(q) <= step / 2) return i; } return -1;
        }
        void Hover(int i)
        {
            if (i == hover) return; hover = i; InvalidateVisual();
            string t = i >= 0 ? marks[i].Tip : null; tip.IsOpen = false; Cursor = t != null ? Cursors.Hand : null;
            if (t != null) { tip.Content = new TextBlock { Text = t }; tip.PlacementTarget = this; tip.IsOpen = true; }
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Hover(At(e.GetPosition(this))); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Hover(-1); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { base.OnMouseLeftButtonUp(e); int i = At(e.GetPosition(this)); if (i >= 0 && marks[i].Tip != null && Picked != null) Picked(i); }
    }
}
