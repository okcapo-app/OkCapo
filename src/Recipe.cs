using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // Il profilo "massimi FPS" di un gioco: solo consigli da seguire nel suo menu. OkCapo non apre e non cambia i file di questi giochi.
    public class Recipe
    {
        public string Match; public string[] Steps; public bool Upscale, Heavy; // Upscale = ha DLSS o FSR; Heavy = di solito e il processore a frenare
        static Recipe R(string match, bool up, bool heavy, params string[] s) { return new Recipe { Match = match, Upscale = up, Heavy = heavy, Steps = s }; }
        static readonly Recipe[] all =
        {
            R("^fivem$|grand theft auto v|gta ?v", false, true, "Impostazioni, Grafica: per prima abbassa l'erba, poi MSAA su No, poi la distanza estesa a zero.", "Densità e varietà della popolazione al minimo: nei server pieni pesano sul processore.", "Se il server ha un menu per spegnere effetti, minimappa o scritte sopra le teste, usalo: sono schermate in più da disegnare."),
            R("fortnite", true, true, "Impostazioni, Video, Modalità di rendering: Prestazioni. Epic stessa dice che alleggerisce memoria, processore e scheda video.", "Risoluzione 3D al 100%, ombre ed effetti spenti, distanza visiva come preferisci.", "V-Sync spento e NVIDIA Reflex su “Attivato + Boost”, se c'è."),
            R("marvel rivals", true, true, "Ray tracing e illuminazione globale al minimo: sono le voci che pesano di più.", "Ombre, effetti e vegetazione su Basso.", "V-Sync spento e NVIDIA Reflex acceso, se c'è. Generazione dei fotogrammi spenta nelle partite serie: aggiunge ritardo."),
            R("apex legends", false, false, "Ombre, occlusione ambientale e luci volumetriche spente o su Basso.", "Modelli ed effetti su Basso. Texture secondo la memoria della tua scheda video.", "Schermo intero, V-Sync spento, Reflex acceso."),
            R("rainbow six|siege", true, true, "Se il gioco offre Vulkan, provalo: su molti PC va meglio.", "Ombre, riflessi e occlusione ambientale su Basso o spenti; antialiasing leggero.", "Dalle impostazioni puoi avviare la prova di velocità del gioco: usala per confrontare."),
            R("battlefield", true, true, "Occlusione e illuminazione: scegli GTAO, non SSGI, che può costare circa un terzo degli FPS.", "Effetti e nebbia volumetrica su Basso: aiutano soprattutto nei momenti peggiori.", "V-Sync spento e NVIDIA Reflex acceso, se c'è."),
            R("arc raiders", true, false, "Illuminazione globale RTX: Statica, non Dinamica.", "Ombre e vegetazione su Basso. La distanza visiva pesa poco: puoi tenerla alta.", "V-Sync spento e NVIDIA Reflex acceso, se c'è."),
            R("^rust$", true, true, "Ombre, qualità dell'acqua, erba e distanza di disegno verso il minimo.", "Nei server grandi frena il processore: chiudi browser e programmi pesanti prima di entrare.", "Texture secondo la memoria della tua scheda video."),
            R("pubg|battlegrounds", false, true, "Ombre, vegetazione, effetti e post-elaborazione su Molto basso.", "Distanza visiva bassa o media. Antialiasing e texture medi: aiutano a vedere i nemici.", "V-Sync spento."),
            R("cyberpunk", true, false, "Ray tracing spento: è la voce che pesa di più.", "Riflessi e nebbia volumetrica su Medio o Basso, ombre a cascata su Medio.", "Densità della folla su Bassa se a frenare è il processore."),
            R("dota 2", false, true, "Ombre, occlusione e qualità dell'acqua spente o al minimo.", "Limite di FPS uguale o sopra quello del tuo schermo.", "V-Sync spento.")
        };
        public static Recipe For(string id, string title)
        {
            if (id == "fivem") return all[0]; return all.FirstOrDefault(r => Regex.IsMatch(title ?? "", r.Match, RegexOptions.IgnoreCase));
        }
        // DLSS e FSR per la scheda che c'e davvero.
        public static string Scaling(string card)
        {
            card = card ?? ""; var rtx = Regex.Match(card, @"RTX\s*(\d)0\d0", RegexOptions.IgnoreCase);
            if (rtx.Success) { int gen = int.Parse(rtx.Groups[1].Value); return "La tua " + Short(card) + " ha DLSS: mettilo su Qualità, o su Bilanciato se non basta. " + (gen >= 4 ? "Ha anche la generazione dei fotogrammi: va bene nei giochi tranquilli, non in quelli competitivi." : "La generazione dei fotogrammi di DLSS su questa scheda non c'è."); }
            if (Regex.IsMatch(card, "RTX", RegexOptions.IgnoreCase)) return "La tua " + Short(card) + " ha DLSS: mettilo su Qualità.";
            if (Regex.IsMatch(card, "Intel.*Arc|Arc.*Graphics", RegexOptions.IgnoreCase)) return "Sulla tua " + Short(card) + " scegli XeSS su Qualità, oppure FSR.";
            return card.Length == 0 ? "Usa DLSS con le schede NVIDIA RTX, FSR con le altre. Parti da Qualità." : "Sulla tua " + Short(card) + " scegli FSR su Qualità.";
        }
        static string Short(string c) { return Regex.Replace(c, @"\b(NVIDIA|GeForce|AMD|Laptop GPU|\(TM\)|\(R\))\b|\((TM|R)\)", "").Replace("  ", " ").Trim(); }
        // Il consiglio principale cambia secondo cosa frena davvero questo PC in questo gioco.
        public static string[] Lead(string state, bool heavy)
        {
            switch (state)
            {
                case "processore": return new[] { "Su misura: qui ti frena il processore", "Abbassa per prime folla, traffico, distanza, ombre ed erba, e chiudi i programmi pesanti. Risoluzione e DLSS qui danno poco." };
                case "scheda": return new[] { "Su misura: qui ti frena la scheda video", "Accendi per primo DLSS o FSR, poi abbassa ombre, riflessi ed effetti. Chiudere programmi qui dà poco." };
                case "limite": return new[] { "Su misura: hai un limite acceso", "Il PC può dare di più: prima di tutto guarda V-Sync e limite di FPS nel gioco." };
                case "misto": return new[] { "Su misura: il PC è già ben usato", "Per salire abbassa prima le ombre, poi effetti e distanza." };
            }
            return new[] { "Diventa su misura dopo una partita", "Accendi “Misura gli FPS” e gioca qualche minuto: ti dico quali voci contano sul tuo PC." + (heavy ? " In questo gioco di solito frena il processore." : "") };
        }
        // Grafica di FiveM gia tutta al minimo: niente consigli su cose gia fatte.
        public static string[] Lowest(string state) { return new[] { "La grafica è già tutta al minimo", state == "scheda" ? "Qui ti frena la scheda video: resta solo da abbassare la risoluzione." : "Dal menu non c'è altro da togliere. Adesso si guadagna chiudendo i programmi pesanti, e nei server meno pieni." }; }
        // Il pezzo da cambiare, solo se quasi tutte le partite dicono la stessa cosa.
        public static string[] Upgrade(IList<FpsResult> past)
        {
            var l = past.Where(x => x.Seconds >= 300 && x.State.Length > 0).Reverse().Take(6).ToList(); if (l.Count < 3) return null; Func<string, bool> mostly = s => l.Count(x => x.State == s) >= l.Count * 0.75;
            if (mostly("processore")) return new[] { "Se un giorno cambi un pezzo: il processore", "In " + l.Count(x => x.State == "processore") + " partite su " + l.Count + " la scheda video aspettava. Una scheda video nuova qui non ti darebbe quasi niente." };
            if (mostly("scheda")) return new[] { "Se un giorno cambi un pezzo: la scheda video", "In " + l.Count(x => x.State == "scheda") + " partite su " + l.Count + " lavorava al massimo. Un processore nuovo qui non ti darebbe quasi niente." };
            return null;
        }
    }
}
