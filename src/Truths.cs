using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace OkCapoApp
{
    // La pagina sui trucchi che girano in rete: quali servono, quali no, quali fanno danni.
    // Si parla delle cose, mai delle persone. I numeri ci sono solo dove c'e una fonte vera, e la fonte si dice.
    public static class Truths
    {
        // I Ryzen da scheda madre AM5: gli unici che possono avere le memorie EXPO Ultra Low Latency.
        internal static bool Expo(string cpu) { return Regex.IsMatch(cpu ?? "", @"Ryzen\s+\d\s+(PRO\s+)?[79]\d{3}(X|X3D|F|GE?)?\b", RegexOptions.IgnoreCase); }
        internal static List<Manual> Real(string cpu, bool laptop, bool nvidia)
        {
            var l = new List<Manual>
            {
                new Manual { Title = "La memoria alla sua velocità vera", Link = laptop ? null : "pagina:migliora", LinkText = "Vedi la tua", Detail = "Se il profilo XMP o EXPO del BIOS è spento, va più piano di quella che hai comprato. Guru3D l'ha misurato con un Ryzen 7 1700 e una GTX 1080: da 91 a 104 FPS in Rise of the Tomb Raider, quasi niente in Battlefield 1." + (laptop ? " Nei portatili e nei PC tutto in uno di solito non si può cambiare." : Expo(cpu) ? " Se la tua memoria è venduta come EXPO Ultra Low Latency, nel BIOS trovi anche quel profilo." : "") },
                new Manual { Title = "La grafica del gioco", Link = "pagina:dentro", LinkText = "Apri", Detail = "Di solito è qui che si guadagna di più, abbassando le voci giuste. OkCapo ti dice quali, gioco per gioco." },
                new Manual { Title = "Resizable BAR, nei giochi giusti", Detail = "Dà qualche FPS in alcuni giochi, niente in altri. Se qui è spento, lo trovi scritto in Il tuo PC." }
            };
            if (nvidia) l.Add(new Manual { Title = "I filtri di gioco dell'app NVIDIA", Detail = "Se li hai accesi e non li usi, spegnili: Tom's Hardware, a dicembre 2024, ha scritto che possono togliere fino al 15% di FPS. Dalla versione 11.0.1 sono spenti di fabbrica. OkCapo non può vedere se li hai riaccesi: guarda nelle impostazioni dell'app NVIDIA, alla voce dei filtri di gioco e della modalità foto." });
            l.Add(new Manual { Title = "Il resto si misura", Link = "pagina:partita", LinkText = "Le tue partite", Detail = "Fai tre partite con il PC preparato e tre senza: OkCapo ti fa vedere la differenza vera, sul tuo PC." }); return l;
        }
        internal static List<Manual> Unproven()
        {
            return new List<Manual>
            {
                new Manual { Title = "Il timer di Windows e HPET", Detail = "I giochi chiedono già da soli l'orologio più veloce quando ne hanno bisogno, e cambiare HPET può dare scatti." },
                new Manual { Title = "I numeri sulle priorità e la modalità MSI", Detail = "Il numero delle priorità va bene com'è di fabbrica. E se un pezzo del PC non sopporta la modalità MSI, può smettere di funzionare." }
            };
        }
        internal static List<Manual> Avoid()
        {
            var l = new List<Manual>
            {
                new Manual { Title = "Togliere le difese del processore", Detail = "Sono quelle contro Spectre e Meltdown. Senza, il PC è più scoperto, e sui processori nuovi può perfino andare più piano: lo avverte anche la guida PC-Tuning." },
                new Manual { Title = "Windows già ridotti e driver video modificati", Detail = "Qualcun altro ha tolto dei pezzi e non sai quali. Aggiornamenti, Store e antitrucchi possono non funzionare più. Meglio quelli ufficiali." }
            };
            l.AddRange(Catalog.Never()); return l;
        }
        internal static string AllText(string cpu, bool laptop, bool nvidia) { return string.Join("\n", Real(cpu, laptop, nvidia).Concat(Unproven()).Concat(Avoid()).Select(m => m.Title + ". " + m.Detail).ToArray()); }
    }

    public static partial class Scanner
    {
        // Lo stesso controllo "Trucchi sbagliati" della pagina Il tuo PC, da solo.
        internal static List<Finding> TricksHere(Pc pc) { var l = Oddities(pc).ToList(); foreach (var f in l) { f.Check = "trucchi"; f.Area = "Windows"; } return l; }
    }

    public partial class MainUi
    {
        async void TruthPage()
        {
            int v = visit; var p = NewPage("I trucchi dei tweaker: cosa è vero", "Tanti consigli girano da anni, anche quando non servono più. Qui trovi quali aiutano davvero e quali è meglio lasciar stare.");
            var w = await Load(() => { var pc = Pc.Light(); List<Finding> here; try { here = Scanner.TricksHere(pc); } catch (Exception) { here = null; } bool nv; try { nv = pc.Cards.Count == 0 || pc.Cards.Any(c => c.Vendor == "NVIDIA"); } catch (Exception) { nv = true; } return new { Pc = pc, Here = here, Nvidia = nv }; }); if (v != visit) return;
            var mine = Card(p, "Su questo PC"); if (w.Here == null) Row(mine, "Non riesco a guardare", "Windows non mi fa leggere questi valori. Non ho toccato niente.", null); else foreach (var f in w.Here) FindingRow(mine, f);
            TruthCard(p, "Questi servono davvero", Truths.Real(w.Pc.Cpu, w.Pc.Laptop || w.Pc.AllInOne || w.Pc.Virtual, w.Nvidia)); TruthCard(p, "Non ho trovato una prova seria che servano", Truths.Unproven()); TruthCard(p, "Meglio lasciarli stare", Truths.Avoid());
        }
        void TruthCard(StackPanel p, string title, List<Manual> rows) { var c = Card(p, title); foreach (var m in rows) { var x = m; Row(c, x.Title, x.Detail, x.Link == null ? null : Btn(x.LinkText, "Ghost", () => Follow(x.Link))); } }
    }
}
