using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace OkCapoApp
{
    // A cosa serve ogni cosa che OkCapo trova o propone. Cosi la comodita non si scambia per FPS, e in cima va quello che conta per giocare.
    public static class Worth
    {
        public const string Fps = "FPS", Smooth = "Regolarità", Delay = "Ritardo dei comandi", Net = "Rete", Safe = "Sicurezza", Health = "Salute del PC", Ease = "Comodità";
        static readonly Dictionary<string, string> checks = Book(
            Fps, "processore velocita-memoria canali scheda slot finestra-video freno-processore velocita-vera freno-piano scheda-spenta driver-video portatile temperature trucchi dopo-novita",
            Smooth, "memoria disco-windows spazio dispositivi versione riavvio acceso trim avvio pesanti paging giochi giochi-disco schermi cavo-schermo",
            Delay, "mouse tastiera", Net, "collegamento wifi router vpn", Safe, "aggiornamenti antivirus firewall uac avvio-protetto tpm integrita",
            Health, "salute-dischi batteria servizi spegnimenti schermate-blu blocchi-video errori-pezzi errori-disco programmi-bloccati", Ease, "pulizia giochi-fermi");
        static readonly Dictionary<string, string> mods = Book(
            Fps, "registrazione fivem-grafica processore-libero vecchia-registrazione", Smooth, "energia modalita-gioco usb-sveglio memoria-di-riserva chrome-sottofondo", Delay, "finestra", Ease, "suggerimenti animazioni trasparenza edge tastiera tasti mouse");
        static Dictionary<string, string> Book(params string[] rows) { var d = new Dictionary<string, string>(); for (int i = 0; i + 1 < rows.Length; i += 2) foreach (var id in rows[i + 1].Split(' ')) d.Add(id, rows[i]); return d; }
        // null = non lo sappiamo dire: meglio niente etichetta che una inventata.
        public static string OfCheck(string id) { string s; if (id == null) return null; return id.StartsWith("mod-") ? OfMod(id.Substring(4)) : checks.TryGetValue(id, out s) ? s : null; }
        public static string OfMod(string id) { string s; if (id == null) return null; if (mods.TryGetValue(id, out s)) return s; return id.StartsWith("schermo|") ? Smooth : id.StartsWith("avvio|") ? Smooth : id.StartsWith("scheda-forte|") ? Fps : null; }
        public static string Of(PlanItem x) { return x.Game != null || x.Clean != null ? Ease : x.Mod != null ? OfMod(x.Mod.Id) ?? OfCheck(x.Check) : OfCheck(x.Check); }
        static int Weight(string worth, bool broken) { switch (worth) { case Health: return broken ? 9 : 4; case Safe: return broken ? 8 : 3; case Fps: return 6; case Smooth: return 5; case Delay: return 3; case Net: return 3; case Ease: return 1; } return 2; }
        // Prima quello che non va, poi quello che da di piu a chi gioca. Con meno di cinque voci l'elenco si legge gia da solo.
        public static List<Finding> First(IEnumerable<Finding> all, int many)
        {
            var l = all.Where(f => f.Level == Level.Problem || f.Level == Level.Advice).ToList(); if (l.Count < many + 2) return new List<Finding>();
            return l.OrderByDescending(f => f.Level == Level.Problem).ThenByDescending(f => Weight(OfCheck(f.Check), f.Level == Level.Problem)).ThenByDescending(f => f.Points).Take(many).ToList();
        }
    }

    // Le parole difficili, spiegate con parole di tutti i giorni.
    public static class Hard
    {
        public class Word { public Regex Seek; public string Name, Text; public bool Known; } // Known = la conoscono quasi tutti: sta nella pagina, non sotto ogni istruzione
        static Word W(string seek, string name, string text, bool known = false) { return new Word { Seek = new Regex(@"(?<![\w-])(" + seek + @")(?![\w-])"), Name = name, Text = text, Known = known }; }
        public static readonly List<Word> All = new List<Word>
        {
            W("BIOS|UEFI", "BIOS", "Il programma della scheda madre, che parte prima di Windows. Da lì si regolano memoria e processore."),
            W("XMP|EXPO|DOCP|D\\.O\\.C\\.P\\.", "XMP, EXPO, DOCP", "Un profilo già pronto che fa andare la memoria alla velocità scritta sulla scatola. Se è spento va più piano."),
            W("Resizable BAR|Smart Access Memory", "Resizable BAR", "Il processore legge la memoria della scheda video tutta insieme invece che a pezzi. In alcuni giochi dà qualche FPS."),
            W("[Dd]river", "Driver", "Il programma che fa parlare Windows con un pezzo del PC, per esempio la scheda video."),
            W("[Oo]verlay", "Overlay", "Un riquadro disegnato sopra il gioco, per esempio la chat o il numero degli FPS."),
            W("V-Sync|VSync", "V-Sync", "Il gioco aspetta lo schermo: l'immagine non si spezza, ma i comandi rispondono più tardi."),
            W("G-SYNC|FreeSync", "G-SYNC, FreeSync", "Lo schermo aspetta la scheda video: l'immagine non si spezza e il ritardo resta basso."),
            W("Reflex", "NVIDIA Reflex", "Fa lavorare il processore appena in tempo per la scheda video: i comandi rispondono prima."),
            W("DLSS|FSR|XeSS", "DLSS, FSR, XeSS", "La scheda video disegna meno e ricostruisce il resto: più FPS con un'immagine quasi uguale."),
            W("[Ss]hader", "Shader", "Piccoli programmi con cui il gioco disegna luci e superfici. Se li prepara mentre giochi, senti uno scatto."),
            W("MSAA|FXAA", "MSAA, FXAA", "Tolgono le scalette dai bordi. MSAA pesa tanto, FXAA quasi niente."),
            W("Ctrl\\+Maiusc\\+T", "Ctrl+Maiusc+T", "Tieni premuti Ctrl e Maiusc e tocca T: il browser riapre le pagine appena chiuse."),
            W("TPM", "TPM", "Un chip che custodisce le chiavi di sicurezza. Windows 11 e alcuni giochi lo vogliono acceso."),
            W("Secure Boot|[Aa]vvio protetto", "Avvio protetto", "All'accensione il PC fa partire solo programmi con una firma valida. Alcuni giochi lo vogliono acceso."),
            W("[Ii]ntegrità della memoria", "Integrità della memoria", "Una protezione di Windows contro i driver pericolosi. Può togliere qualche FPS: OkCapo non la spegne."),
            W("PPPoE", "PPPoE", "Il modo in cui alcune linee si collegano a internet, con nome e password della linea."),
            W("TRIM", "TRIM", "La manutenzione che tiene veloce un disco SSD. Windows la fa da solo."),
            W("NVMe|SSD", "SSD, NVMe", "Dischi senza parti che girano, molto più veloci di quelli vecchi. NVMe è il tipo più veloce.", true),
            W("DirectX( 1[12])?", "DirectX", "Il pezzo di Windows che i giochi usano per disegnare. 11 e 12 sono due versioni.", true),
            W("VPN", "VPN", "Fa passare internet da un altro computer. Può nascondere da dove ti colleghi, ma allunga la strada.", true),
            W("[Pp]ing", "Ping", "Quanto ci mette un comando ad arrivare al server e tornare. Più basso è, meglio è.", true),
            W("FPS", "FPS", "Quante immagini al secondo disegna il gioco. Più sono, più il movimento è fluido.", true),
            W("[Mm]omenti peggiori", "Momenti peggiori", "Gli FPS nell'1% di immagini più lente: sono quelli che senti come scatti.", true),
            W("Hz", "Hz", "Quante volte al secondo lo schermo cambia immagine.", true),
            W("[Pp]rocess[oi]", "Processo", "Un programma, o un suo pezzo, acceso in questo momento.", true),
            W("[Aa]ntitrucchi|[Aa]nti-?cheat", "Antitrucchi", "Il programma che controlla che nessuno bari in un gioco. OkCapo non lo tocca mai.", true),
            W("[Ff]irma", "Firma", "Un sigillo che dice chi ha fatto un file e che nessuno l'ha cambiato. Gli aggiornamenti di OkCapo hanno la nostra; quella che riconosce Windows ancora no.", true),
        };
        public static List<Word> In(params string[] texts) { string all = string.Join("\n", texts.Where(x => x != null).ToArray()); return All.Where(w => !w.Known && w.Seek.IsMatch(all)).Take(4).ToList(); }
    }

    public partial class MainUi
    {
        // L'etichetta accanto al titolo di una riga.
        void Tag_(TextBlock title, string worth) { if (worth == null) return; title.Inlines.Add(new System.Windows.Documents.Run("   " + worth) { FontSize = 13, FontWeight = FontWeights.Normal, Foreground = B("Muted") }); }
        void Explain(StackPanel p, params string[] texts)
        {
            var l = Hard.In(texts); if (l.Count == 0) return; p.Children.Add(new Border { Height = 1, Background = B("Line"), Margin = Gap(0, 6, 0, 12) });
            foreach (var w in l) { var t = T(w.Name + ": ", 13.5, "Text", true); t.Inlines.Add(new System.Windows.Documents.Run(w.Text) { FontWeight = FontWeights.Normal, Foreground = B("Muted") }); t.Margin = Gap(0, 0, 0, 6); p.Children.Add(t); }
        }
        void WordsPage() { var p = NewPage("Parole difficili", "Cosa vogliono dire le parole che trovi in OkCapo e nei giochi."); var c = Card(p, null); foreach (var w in Hard.All.OrderBy(w => w.Name, StringComparer.CurrentCultureIgnoreCase)) Row(c, w.Name, w.Text, null); }
    }
}
