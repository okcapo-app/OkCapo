using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace OkCapoApp
{
    public partial class MainUi
    {
        static void Knobs(DependencyObject at, List<Button> to) { if (at == null) return; var b = at as Button; if (b != null && b.IsVisible) to.Add(b); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) Knobs(VisualTreeHelper.GetChild(at, i), to); }
        async Task StoryTour(Photos f)
        {
            // ---- il testo dentro il programma
            var all = Story.All; f.Check("le novità sono dentro il programma e la prima è la versione che si sta costruendo", all.Count >= 10 && all[0].V.Equals(Latest.Mine)); f.Check("dalla più nuova alla più vecchia, senza doppioni", all.Zip(all.Skip(1), (a, b) => a.V > b.V).All(x => x));
            foreach (var c in all) f.Check("OkCapo " + c.V.ToString(2) + ": una frase che la riassume e almeno una novità spiegata", c.Lead.Length > 10 && c.Pieces.Any(x => x.Point) && c.Pieces.All(x => x.Head.Length + x.Text.Length > 10));
            var words = all.SelectMany(c => c.Pieces.SelectMany(x => new[] { x.Head, x.Text }).Concat(new[] { c.Lead })).ToList(); f.Check("nessun segno della pagina web rimasto nel testo", !words.Any(x => x.Contains("**") || x.Contains("](") || x.Contains("`") || x.Contains("http")));
            // ---- testi strani: niente errori e niente invenzioni
            f.Check("testo vuoto o mancante: nessuna versione", Story.Read(null).Count == 0 && Story.Read("").Count == 0 && Story.Read("# Novità\n\n- **Fuori posto.** niente").Count == 0);
            var odd = Story.Read("## 9.1\r\n\r\nPrima riga.\r\n\r\n- **Uno.** Testo.\r\n- **Mezza**, il resto\r\n- **Corretto:** una cosa\r\n- senza titolo\r\n\r\nSistemato anche:\r\n- **Dove?** Qui, [pagina](https://esempio.it/a) e `file`\r\n## beta\r\n- **Da saltare.** x\r\n## 9.0\r\n- ultima");
            f.Check("si leggono versioni, titoli e frasi intere", odd.Count == 2 && odd[0].Lead == "Prima riga." && odd[0].Pieces.Count == 6 && odd[0].Pieces[0].Head == "Uno" && odd[0].Pieces[0].Text == "Testo." && odd[0].Pieces[1].Head == "" && odd[0].Pieces[1].Text == "Mezza, il resto" && odd[0].Pieces[2].Text == "Corretto: una cosa" && !odd[0].Pieces[4].Point && odd[0].Pieces[5].Head == "Dove?" && odd[0].Pieces[5].Text == "Qui, pagina e file" && odd[1].Pieces.Count == 1);
            // ---- cosa e nuovo per questa persona
            var mine = Latest.Mine; string key = "novita-viste", was = Renew.Before; Func<string, string, string> news = (seen, from) => { Store.SetPref(key, seen); Store.SetPref(was, from); return string.Join(" ", Story.New.Select(v => v.ToString(2))); };
            Story.Quiet = false;
            try
            {
                f.Check("chi non ha mai visto la pagina e non si sa da dove arriva: solo l'ultima", news(null, null) == mine.ToString(2)); f.Check("chi arriva dalla 4.7 vede tutto quello che è uscito dopo", news(null, "4.7+") == string.Join(" ", all.Where(c => c.V > new Version(4, 7)).Select(c => c.V.ToString(2))) && Story.New.Count >= 3);
                f.Check("già lette: niente di nuovo", news(mine.ToString(2), "4.7") == ""); f.Check("segno rovinato: si mostra solo l'ultima, senza errori", news("abc", "x.y") == mine.ToString(2)); f.Check("tornati a una versione più vecchia: niente di nuovo", news("60.1", null) == ""); Story.Seen(); f.Check("e il segno non torna indietro", Store.Pref(key, "") == "60.1");
                // ---- appena arrivato: si apre sul PC, non sulle novita
                Func<bool> dot = () => newsDot.Visibility == Visibility.Visible; news(null, null); Inside(true); scanOnOpen = false; await Quiet(); f.Check("chi usa OkCapo per la prima volta parte dal suo PC, senza puntino (" + Here + ")", Here == "pc" && !dot() && Store.Pref(key, "") == mine.ToString(2)); visit++; if (scanning && stop != null) stop.Cancel(); for (int i = 0; i < 300 && scanning; i++) await Task.Delay(100); // il controllo partito qui, finendo dopo, coprirebbe la frase dell'aggiornamento
                // ---- mentre si gioca non si apre: resta il puntino
                news("4.8", null); playing = true; Inside(false); playing = false; await Quiet(); f.Check("mentre si gioca la pagina non si apre, resta il puntino", Here != "storia" && dot() && Story.New.Count > 0); await f.Shot("96-puntino");
                // ---- dopo l'aggiornamento
                news(null, "4.7+"); Inside(false); await Quiet(); await Quiet(); f.Check("dopo un aggiornamento si apre sulle novità", Here == "storia" && !dot() && Store.Pref(key, "") == mine.ToString(2)); string text = AllWords(page); await f.Shot("97-novita-dopo"); await Long(f, "97-novita-dopo");
                f.Check("più versioni saltate: lo dice e sono già aperte", text.Contains("sono uscite") && text.Contains("Nuova per te") && text.Contains("La versione che hai") && unread.All(v => unfolded.Contains(v))); f.Check("e la frase dell'aggiornamento resta in basso (" + status.Text + ")", status.Text.Contains("4.7"));
                Go("gioca"); await Quiet(); Inside(false); await Quiet(); f.Check("la volta dopo si apre come sempre", Here != "storia" && !dot());
                // ---- aprire e chiudere una versione
                unread.Clear(); unfolded.Clear(); folded = false; Go("storia"); await Quiet(); await f.Shot("98-novita"); Func<string, Button> hit = name => { var l = new List<Button>(); Knobs(page, l); return l.FirstOrDefault(b => (b.Content as string) == name || (AutomationProperties.GetName(b) ?? "").StartsWith(name, StringComparison.Ordinal)); }; Action<Button> press = b => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                f.Check("all'inizio è aperta solo la versione che hai", unfolded.Count == 1 && unfolded.Contains(mine) && !AllWords(page).Contains("Si aggiorna da sola")); var row = hit("OkCapo 4.9"); press(row); await Quiet(); f.Check("un clic apre la 4.9", AllWords(page).Contains("Si aggiorna da sola") && AutomationProperties.GetName(row).EndsWith("Aperta", StringComparison.Ordinal)); press(row); await Quiet(); f.Check("un altro clic la chiude", AutomationProperties.GetName(row).EndsWith("Chiusa", StringComparison.Ordinal) && !unfolded.Contains(new Version(4, 9)));
                var big = hit("OkCapo 4.8"); press(big); await Quiet(); big.BringIntoView(); await Quiet(); await f.Shot("98-novita-4.8"); press(big);
                // ---- da mandare a un amico
                string send = Story.ForFriends(all[0]); f.Note(send.Replace("\r\n", " | ")); f.Check("il testo per un amico ha versione, novità e collegamento, e niente del PC", send.Contains("OkCapo " + mine.ToString(2)) && send.Contains(Latest.Page) && all[0].Pieces.All(x => send.Contains(x.Text)) && send.Replace("OkCapo", "").Replace("okcapo-app", "").IndexOf(Environment.UserName, StringComparison.OrdinalIgnoreCase) < 0 && send.IndexOf(Environment.MachineName, StringComparison.OrdinalIgnoreCase) < 0);
                press(hit("Copia per un amico")); await Quiet(); f.Check("il pulsante copia e lo dice (" + status.Text + ")", status.Text.StartsWith("Copiato"));
                // ---- cercare da qui, e quando ce n'e una nuova
                var ask = Latest.Ask; Latest.Ask = () => "https://github.com/okcapo-app/OkCapo/releases/tag/v" + mine.ToString(2); try { press(hit("Cerca adesso")); for (int i = 0; i < 60 && !status.Text.StartsWith("Hai già"); i++) await Task.Delay(50); await Quiet(); f.Check("“Cerca adesso” funziona anche da qui e si resta sulla pagina (" + status.Text + ")", Here == "storia" && status.Text.StartsWith("Hai già l'ultima") && AllWords(page).Contains("Ho guardato se ce n'è una più nuova oggi")); } finally { Latest.Ask = ask; }
                Latest.Wish = "si"; Store.SetPref("versione-nuova", "60.1"); Go("storia"); await Quiet(); f.Check("se ne è uscita una nuova, lo dice in cima", AllWords(page).Contains("È uscita OkCapo 60.1")); Store.SetPref("versione-nuova", null);
                // ---- finestra piccola
                Say("", null); double w = Win.Width, h = Win.Height; Win.Width = Win.MinWidth; Win.Height = Win.MinHeight; await Quiet(); Go("storia"); await Quiet(); await f.Shot("99-novita-piccola"); f.Check("nella finestra più piccola tutto sta nella larghezza", scroll.ExtentWidth <= scroll.ViewportWidth + 1); Latest.Wish = "si"; Store.SetPref("versione-nuova", "60.1"); ShowWho(); Go("storia"); await Quiet(); await Quiet(); await f.Shot("99-novita-piccola-nuova"); var last5 = (ListBoxItem)nav.Items[nav.Items.Count - 1]; f.Check("anche con il pulsante della versione nuova il menu si vede tutto", last5.TranslatePoint(new Point(0, last5.ActualHeight), nav).Y <= nav.ActualHeight + 1); Store.SetPref("versione-nuova", null); ShowWho(); Win.Width = w; Win.Height = h; await Quiet();
            }
            finally { Story.Quiet = true; }
        }
    }
}
