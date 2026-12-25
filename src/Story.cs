using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Shapes;

namespace OkCapoApp
{
    class Piece { public bool Point; public string Head = "", Text = ""; } // Point = una novita; se no e una riga di passaggio, come "Sistemato anche:"
    class Chapter { public Version V; public string Lead = ""; public readonly List<Piece> Pieces = new List<Piece>(); }

    // Cosa e cambiato in ogni versione. Il testo e lo stesso NOVITA.md della pagina pubblica, messo dentro il programma da build.ps1:
    // e uno solo, quindi l'app e la pagina non possono dire cose diverse, e senza le novita della versione nuova il programma non si costruisce.
    static class Story
    {
        static List<Chapter> all;
        public static List<Chapter> All { get { return all ?? (all = Read(Raw())); } }
        static string Raw() { using (var s = typeof(Story).Assembly.GetManifestResourceStream("novita.md")) { if (s == null) return ""; using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd(); } }

        internal static List<Chapter> Read(string text)
        {
            var l = new List<Chapter>(); Chapter c = null;
            foreach (var raw in (text ?? "").Split('\n'))
            {
                string s = raw.Trim(); if (s.Length == 0) continue; if (s.StartsWith("## ", StringComparison.Ordinal)) { var v = Number(s.Substring(3)); c = v == null ? null : new Chapter { V = v }; if (c != null) l.Add(c); continue; }
                if (c == null || s[0] == '#') continue; bool point = s.StartsWith("- ", StringComparison.Ordinal); if (point) s = s.Substring(2);
                if (!point && c.Pieces.Count == 0 && c.Lead.Length == 0) { c.Lead = Bare(s); continue; }
                // "**Titolo.** testo" va su due righe; "**Mezza frase**, il resto" resta una frase sola.
                var m = Regex.Match(s, @"\A\*\*(.+?)\*\*\s*(.*)\z"); string head = m.Success ? Bare(m.Groups[1].Value) : "", rest = m.Success ? Bare(m.Groups[2].Value) : Bare(s);
                if (m.Success && rest.Length > 0 && !(head.EndsWith(".", StringComparison.Ordinal) || head.EndsWith("?", StringComparison.Ordinal) || head.EndsWith("!", StringComparison.Ordinal))) { rest = head + (char.IsPunctuation(rest[0]) && rest[0] != '"' ? "" : " ") + rest; head = ""; }
                c.Pieces.Add(new Piece { Point = point, Head = head.TrimEnd('.'), Text = rest });
            }
            return l;
        }
        // Dal testo della pagina al testo da leggere: via asterischi, apici e indirizzi dei collegamenti.
        static string Bare(string s) { return Regex.Replace(s, @"\[([^\]]+)\]\([^)]*\)", "$1").Replace("**", "").Replace("`", "").Trim(); }
        static Version Number(string s) { var m = Regex.Match(s ?? "", @"\A([0-9]{1,2})\.([0-9]{1,2})\+?\s*\z"); return m.Success ? new Version(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) : null; }

        // ---- cosa ha gia letto questa persona --------------------------------------------
        const string Key = "novita-viste";
#if PROVA
        internal static bool Quiet = true; // le altre prove devono aprirsi dove si aprivano prima
#else
        const bool Quiet = false;
#endif
        // Chi arriva da una versione senza questa pagina: vale quella di prima, se si sa; se no si mostra solo l'ultima.
        static Version Since { get { var v = Number(Store.Pref(Key, "")) ?? Number(Store.Pref(Renew.Before, "")); if (v != null) return v; var last = All.FirstOrDefault(c => c.V < Latest.Mine); return last == null ? new Version(0, 0) : last.V; } }
        // Le versioni che non ha ancora letto, dalla piu nuova.
        public static List<Version> New { get { if (Quiet) return new List<Version>(); var from = Since; return All.Where(c => c.V > from && c.V <= Latest.Mine).Select(c => c.V).ToList(); } }
        // Prima che Renew cancelli da dove si arriva: se adesso si sta giocando, la pagina si aprira la volta dopo.
        public static bool Begin() { if (Quiet) return false; var from = Since; if (Store.Pref(Key, "").Length == 0) Store.SetPref(Key, from.ToString(2)); return New.Count > 0; }
        public static void Seen() { if (Quiet) return; var had = Number(Store.Pref(Key, "")); if (had == null || had < Latest.Mine) Store.SetPref(Key, Latest.Mine.ToString(2)); }

        // Da incollare in una chat: titoli e spiegazioni, niente che riguardi questo PC.
        public static string ForFriends(Chapter c)
        {
            var b = new StringBuilder("OkCapo " + c.V.ToString(2) + ": cosa c'è di nuovo\r\n"); if (c.Lead.Length > 0) b.Append(c.Lead + "\r\n");
            foreach (var x in c.Pieces) b.Append(x.Point ? "\r\n• " + (x.Head.Length == 0 ? x.Text : x.Text.Length == 0 ? x.Head : x.Head + (char.IsPunctuation(x.Head[x.Head.Length - 1]) && !x.Head.EndsWith("\"", StringComparison.Ordinal) ? " " : ": ") + x.Text) : "\r\n" + x.Text);
            return b + "\r\n\r\nSi scarica da qui: " + Latest.Page;
        }
    }

    public partial class MainUi
    {
        List<Version> unread = new List<Version>(); readonly HashSet<Version> unfolded = new HashSet<Version>(); bool folded; Ellipse newsDot; ListBoxItem newsItem;
        // Il puntino nel menu: c'e qualcosa che non hai ancora letto.
        void Dot()
        {
            if (newsDot == null) return; bool on = Story.New.Count > 0; newsDot.Visibility = on ? Visibility.Visible : Visibility.Collapsed; AutomationProperties.SetName(newsItem, on ? "Novità, da leggere" : "Novità");
        }
        // La riga con la versione che hai, uguale qui e in Impostazioni.
        void VersionRow(Panel card)
        {
            var newer = Latest.Newer; if (newer != null) { Row(card, "È uscita OkCapo " + newer.ToString(2), "Tu hai la " + Latest.Mine.ToString(2) + ". " + (Renew.Ready ? "Si aggiorna da qui, con un clic." : "Si scarica dalla pagina ufficiale."), Btn(Renew.Ready ? "Aggiorna" : "Scarica", "Primary", () => Offer(newer))); return; }
            var saw = Latest.Seen; Row(card, "Hai OkCapo " + Latest.Mine.ToString(2), saw == DateTime.MinValue ? "Premi per sapere se è l'ultima." : "Ho guardato se ce n'è una più nuova " + (saw.Date == DateTime.Today ? "oggi" : "il " + saw.ToString("d MMMM", It)) + " alle " + saw.ToString("HH:mm", It) + ".", Btn("Cerca adesso", "Ghost", () => Search()));
        }
        void StoryPage()
        {
            var more = Story.New; if (more.Count > 0) { unread = more; foreach (var v in more) unfolded.Add(v); } if (!folded) { folded = true; unfolded.Add(Latest.Mine); } Story.Seen(); Dot();
            var p = NewPage("Novità", unread.Count > 1 ? "Dall'ultima volta sono uscite " + unread.Count + " versioni: le trovi già aperte." : "Cosa cambia in OkCapo a ogni aggiornamento."); VersionRow(Card(p, null));
            foreach (var c in Story.All.Where(x => x.V <= Latest.Mine)) Tell(p, c);
        }
        void Tell(Panel to, Chapter c)
        {
            var g = new Grid { Margin = Gap(0, 14, 0, 14) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var num = H(c.V.ToString(2), 24); num.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(num); bool mine = c.V.Equals(Latest.Mine), fresh = unread.Contains(c.V); int n = c.Pieces.Count(x => x.Point);
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; string count = n == 0 ? "" : n == 1 ? "1 novità" : n + " novità", state = mine ? "La versione che hai" : fresh ? "Nuova per te" : ""; if (c.Lead.Length > 0) words.Children.Add(T(c.Lead, 15.5, "Text", true));
            var under = T(state, 14, "Now", false); if (state.Length == 0) under = T(count, 14, "Muted", false); else if (count.Length > 0) under.Inlines.Add(new Run("  ·  " + count) { Foreground = B("Muted") }); words.Children.Add(under); Grid.SetColumn(words, 1); g.Children.Add(words);
            var arrow = Icon("\uE70D", 12, "Muted"); arrow.Margin = Gap(16, 0, 4, 0); Grid.SetColumn(arrow, 2); g.Children.Add(arrow);
            var body = new StackPanel { Margin = Gap(72, 0, 0, 22), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left }; Button b = null;
            Action show = () =>
            {
                bool open = unfolded.Contains(c.V); if (open && body.Children.Count == 0) Fill(body, c); body.Visibility = open ? Visibility.Visible : Visibility.Collapsed; arrow.Text = open ? "\uE70E" : "\uE70D"; AutomationProperties.SetName(b, "OkCapo " + c.V.ToString(2) + ". " + c.Lead + " " + (open ? "Aperta" : "Chiusa"));
            };
            b = Btn("", "Riga", () => { if (!unfolded.Remove(c.V)) unfolded.Add(c.V); show(); }); b.Content = g; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Margin = Gap(-12, 0, -12, 0); show();
            to.Children.Add(new Border { Height = 1, Background = B("Line") }); to.Children.Add(b); to.Children.Add(body);
        }
        void Fill(Panel body, Chapter c)
        {
            foreach (var x in c.Pieces)
            {
                if (!x.Point) { var t = T(x.Text, 14.5, "Text", true); t.Margin = Gap(0, 16, 0, 0); body.Children.Add(t); continue; }
                var g = new Grid { Margin = Gap(0, 12, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = B("Now"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = Gap(0, 8, 0, 0) });
                var words = new StackPanel(); if (x.Head.Length > 0) words.Children.Add(T(x.Head, 15.5, "Text", true)); if (x.Text.Length > 0) { var t = T(x.Text, 14.5, "Muted", false); if (x.Head.Length > 0) t.Margin = Gap(0, 2, 0, 0); words.Children.Add(t); } Grid.SetColumn(words, 1); g.Children.Add(words); body.Children.Add(g);
            }
            if (!c.V.Equals(Latest.Mine)) return; var copy = Btn("Copia per un amico", "Ghost", () => { bool ok = Reports.Copy(Story.ForFriends(c)); Say(ok ? "Copiato: incollalo in chat. C'è anche il collegamento per scaricare OkCapo." : "Windows non mi ha lasciato copiare: riprova tra un momento.", ok); }); copy.HorizontalAlignment = HorizontalAlignment.Left; copy.Margin = Gap(20, 20, 0, 0); body.Children.Add(copy);
        }
    }
}
