using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OkCapoApp
{
    // Il confronto tra le partite con il PC preparato e quelle senza, a parole e in un'immagine da salvare.
    // Non e un "prima e dopo OkCapo": memoria, scheda video e piano energetico sono uguali nelle due parti, e si dice.
    public static class Paper
    {
        static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
        public const string Name = "Con e senza preparare il PC", Sure = "Nessuna differenza sicura", Other = "Tra queste partite OkCapo ha cambiato anche altro nel PC: il confronto può non essere giusto.";
        internal static string Percent(double d) { string s = d.ToString("0.#", It); return (d > 0 && s != "0" ? "+" : "") + s + "%"; }
        static string Edge(double d) { return "margine " + d.ToString("0.#", It) + "%"; }
        // Titolo e spiegazione per la pagina dell'ultima partita.
        internal static string[] Say(Matches.Verdict v)
        {
            if (!v.Known) return new[] { "Quanto aiuta preparare il PC?", "Per una risposta onesta servono tre partite con il PC preparato e tre senza, nella stessa situazione. Finora: " + v.With + " con e " + v.Without + " senza." };
            string low = !v.LowKnown ? "" : v.LowReal ? " Nei momenti peggiori " + Percent(v.LowGain) + " (" + Edge(v.LowMargin) + ")." : " Nei momenti peggiori nessuna differenza sicura."; bool worse = v.Real && v.Gain < 0 || v.LowReal && v.LowGain < 0;
            return new[] { v.Real ? "Con il PC preparato " + Percent(v.Gain) + " di FPS" : "Preparare il PC non cambia gli FPS di media in modo sicuro", v.With + " partite con e " + v.Without + " senza. Differenze sotto il " + v.Margin.ToString("0.#", It) + "% sono normali tra una partita e l'altra." + low + (v.Mixed ? " " + Other : "") + (worse && !v.Mixed ? " Se resta così anche dopo altre partite, gioca senza preparare." : "") };
        }
        // Il nome del gioco senza cartelle; se l'ha aggiunto la persona e dentro c'e il suo nome, non si scrive.
        internal static string Clean(Game g) { return Clean(g.Title, g.Id.StartsWith("mio:", StringComparison.Ordinal), Environment.UserName, Environment.MachineName, Profile.Nick); }
        internal static string Clean(string title, bool added, params string[] secret)
        {
            string t = title ?? ""; bool path = t.IndexOf('\\') >= 0; if (path) { t = t.Substring(t.LastIndexOf('\\') + 1); if (t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) t = t.Substring(0, t.Length - 4); }
            t = Regex.Replace(t, @"[\x00-\x1f]", " ").Trim(); if (t.Length > 60) t = t.Substring(0, 60).Trim() + "…"; if (t.Length == 0 || (added || path) && secret.Any(s => !string.IsNullOrEmpty(s) && s.Length > 2 && t.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0)) return "Un gioco aggiunto a mano"; return t;
        }
        internal static string When(DateTime a, DateTime b) { return a.Date == b.Date ? "il " + b.ToString("d MMMM yyyy", It) : "dal " + a.ToString(a.Year != b.Year ? "d MMMM yyyy" : a.Month != b.Month ? "d MMMM" : "%d", It) + " al " + b.ToString("d MMMM yyyy", It); }
        internal static string FileName(string game, DateTime day) { return "OkCapo con e senza preparare - " + string.Concat(game.Where(c => Array.IndexOf(Path.GetInvalidFileNameChars(), c) < 0).ToArray()).Trim(' ', '.') + " " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".png"; }
        internal static void Save(BitmapSource b, string file)
        {
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); byte[] all; using (var m = new MemoryStream()) { e.Save(m); all = m.ToArray(); }
            try { File.WriteAllBytes(file, all); } catch (IOException) { throw new Friendly("Non riesco a salvare lì. Scegli un'altra cartella."); } catch (UnauthorizedAccessException) { throw new Friendly("Windows non mi fa scrivere in quella cartella. Scegline un'altra."); }
        }
        internal static Action<BitmapSource> Clip = b => Clipboard.SetImage(b);
        internal static bool Copy(BitmapSource b) { try { Clip(b); return true; } catch (System.Runtime.InteropServices.ExternalException) { return false; } } // gli appunti possono essere occupati da un altro programma
    }

    public partial class MainUi
    {
        // Una misura: due strisce che partono da zero, i numeri accanto e a destra la differenza con il suo margine.
        UIElement ProofPair(string title, string info, double before, double after, double gain, double margin, bool real)
        {
            var p = new StackPanel { Margin = Gap(0, 26, 0, 0) }; var top = new Grid(); top.ColumnDefinitions.Add(new ColumnDefinition()); top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); p.Children.Add(top);
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom }; left.Children.Add(H(title, 20)); if (info != null) left.Children.Add(T(info, 14, "Muted", false)); top.Children.Add(left);
            var right = new StackPanel { Margin = Gap(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Bottom }; var big = H(real ? Paper.Percent(gain) : Paper.Sure, real ? 32 : 18); var small = T((real ? "" : "Misurato " + Paper.Percent(gain) + ", ") + "margine " + margin.ToString("0.#", It) + "%", 14, "Muted", false); big.TextAlignment = small.TextAlignment = TextAlignment.Right; right.Children.Add(big); right.Children.Add(small); Grid.SetColumn(right, 1); top.Children.Add(right);
            double max = Math.Max(before, after); const double wide = 430; int n = 0;
            foreach (var x in new[] { new { Say = "Senza preparare", Fps = before, Ink = "Edge" }, new { Say = "Con il PC preparato", Fps = after, Ink = "Text" } })
            {
                var g = new Grid { Margin = Gap(0, n++ == 0 ? 12 : 6, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
                var name = T(x.Say, 15, "Text", false); name.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(name); var bar = new Border { Width = Math.Max(2, wide * x.Fps / max), Height = 20, CornerRadius = new CornerRadius(0, 4, 4, 0), Background = B(x.Ink) }; Grid.SetColumn(bar, 1); g.Children.Add(bar);
                var num = T(x.Fps.ToString("0", It) + " FPS", 15, "Text", true); num.VerticalAlignment = VerticalAlignment.Center; num.Margin = Gap(10, 0, 0, 0); Grid.SetColumn(num, 2); g.Children.Add(num); p.Children.Add(g);
            }
            return p;
        }
        // Il foglio intero. machine = i pezzi del PC, senza nomi della persona o del computer.
        Border ProofSheet(Matches.Verdict v, string game, string machine)
        {
            var p = new StackPanel(); p.Children.Add(H(Paper.Name, 30)); var s = T(game + ": " + v.With + " partite con il PC preparato e " + v.Without + " senza, " + Paper.When(v.From, v.To) + ".", 16, "OnBand", false); s.Margin = Gap(0, 4, 0, 0); p.Children.Add(s);
            p.Children.Add(ProofPair("FPS di media", null, v.Before, v.After, v.Gain, v.Margin, v.Real));
            if (v.LowKnown) p.Children.Add(ProofPair("Momenti peggiori", "La velocità dell'1% di immagini più lente.", v.LowBefore, v.LowAfter, v.LowGain, v.LowMargin, v.LowReal)); else { var no = T("Momenti peggiori: non ho abbastanza numeri.", 15, "Muted", false); no.Margin = Gap(0, 24, 0, 0); p.Children.Add(no); }
            p.Children.Add(new Border { Height = 1, Background = B("Line"), Margin = Gap(0, 28, 0, 16) });
            if (!string.IsNullOrEmpty(machine)) p.Children.Add(T(machine, 14, "Text", false)); p.Children.Add(T("Sotto il margine la differenza non conta: gli FPS cambiano da soli tra una partita e l'altra. Il confronto è tra partite con il PC preparato e partite senza: non è un prima e dopo OkCapo. Memoria, scheda video e piano energetico sono uguali nelle due parti, se nel mezzo non li hai cambiati. Vale per questo PC.", 14, "Muted", false)); if (v.Mixed) { var mix = T(Paper.Other, 14, "Text", false); mix.Margin = Gap(0, 8, 0, 0); p.Children.Add(mix); }
            var foot_ = T("Misurato con OkCapo " + Latest.Mine.ToString(2), 14, "Muted", true); foot_.Margin = Gap(0, 12, 0, 0); p.Children.Add(foot_);
            var r = new Border { Width = 760, Background = B("Ink"), Padding = Gap(40, 34, 40, 34), Child = p, UseLayoutRounding = true, SnapsToDevicePixels = true }; TextElement.SetFontFamily(r, Win.FontFamily); return r;
        }
        static BitmapSource ProofPicture(FrameworkElement x, double k)
        {
            x.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); x.Arrange(new Rect(x.DesiredSize)); x.UpdateLayout();
            var b = new RenderTargetBitmap((int)Math.Ceiling(x.ActualWidth * k), (int)Math.Ceiling(x.ActualHeight * k), 96 * k, 96 * k, PixelFormats.Pbgra32); b.Render(x); b.Freeze(); return b;
        }
        static string ProofMachine(Pc pc, string card) { return string.Join(", ", new[] { pc.Cpu, card, pc.RamGb > 0 ? pc.RamGb + " GB di memoria" : "" }.Where(x => !string.IsNullOrEmpty(x)).ToArray()); }
        async Task ShowProof(Game g, Matches.Verdict v)
        {
            if (!v.Known) return; string game = Paper.Clean(g), machine = await Load(() => { try { return ProofMachine(Pc.Light(), MainCard()); } catch (Exception) { return ""; } }); var b = ProofPicture(ProofSheet(v, game, machine), 2);
            var body = new StackPanel(); var view = new Image { Source = b, Stretch = Stretch.Uniform }; view.Margin = Gap(0, 10, 0, 0); RenderOptions.SetBitmapScalingMode(view, BitmapScalingMode.HighQuality); var said = Paper.Say(v); AutomationProperties.SetName(view, said[0] + ". " + said[1]); body.Children.Add(view);
            var note = T("Nell'immagine non ci sono il tuo nome, quello del PC o le tue cartelle.", 14, "Muted", false); note.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetLiveSetting(note, AutomationLiveSetting.Polite); var line = new Grid { Margin = Gap(0, 14, 0, 0) }; line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.Children.Add(note);
            var copy = Btn("Copia", "Ghost", () => { note.Text = Paper.Copy(b) ? "Copiata: adesso la puoi incollare dove vuoi." : "Un altro programma sta usando gli appunti. Riprova tra un attimo, oppure salvala."; Speak(note); }); copy.Margin = Gap(16, 0, 0, 0); Grid.SetColumn(copy, 1); line.Children.Add(copy); body.Children.Add(line);
            if (!await Ask(Paper.Name, body, "Salva l'immagine", false, "Chiudi")) return;
            var d = new Microsoft.Win32.SaveFileDialog { FileName = Paper.FileName(game, DateTime.Now), Filter = "Immagine|*.png", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }; if (d.ShowDialog(Win) != true) return;
            await Task.Run(() => Paper.Save(b, d.FileName)); Say("Immagine salvata.", true);
        }
    }
}
