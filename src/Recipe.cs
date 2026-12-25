using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // Il profilo "massimi FPS" di un gioco: solo consigli da seguire nel suo menu. OkCapo non apre e non cambia i file di questi giochi.
    public class Recipe
    {
        public string Match, Cpu, First; public string[] Steps, More = new string[0]; public bool Upscale, Heavy; // Upscale = ha DLSS o FSR; Heavy = di solito e il processore a frenare; Cpu = consiglio che vale solo se la misura dice che frena il processore; More = quello che la tabella delle voci non dice; First = cosa conta prima se frena la scheda video, dove non sono ombre, riflessi ed erba
        static Recipe R(string match, bool up, bool heavy, params string[] s) { return new Recipe { Match = match, Upscale = up, Heavy = heavy, Steps = s }; }
        Recipe Top(string first) { First = first; return this; }
        Recipe Plus(params string[] more) { More = more; return this; }
        // Dalla guida di NVIDIA a GTA V: la distanza estesa pesa piu di tutto, l'erba solo dove ce n'e tanta.
        const string Gta = "Impostazioni, Grafica: per prima metti a zero la distanza estesa, poi MSAA su No, poi abbassa l'erba, che pesa molto nei boschi e quasi niente in città. Nella grafica avanzata spegni ombre ad alta definizione e ombre lunghe.";
        static readonly Recipe[] all =
        {
            R("^fivem$", false, true, Gta, "Densità e varietà della popolazione al minimo: nei server pieni pesano sul processore.", "Se il server ha un menu per spegnere effetti, minimappa o scritte sopra le teste, usalo: sono schermate in più da disegnare.", "Se giochi con FiveM per GTA V Enhanced le voci sono altre: di solito la prima da spegnere è il ray tracing.").Top("MSAA, erba, ombre e riflessi"),
            R(@"(grand theft auto|gta) ?v\b(?!.*enhanced)", false, true, Gta, "Densità e varietà della popolazione verso il minimo se a frenare è il processore.", "V-Sync spento se vuoi meno ritardo.").Top("MSAA, erba, ombre e riflessi"),
            R(@"(grand theft auto|gta) ?v\b.*enhanced", true, true, "Impostazioni, Grafica: spegni tutte le voci del ray tracing. Nella versione Enhanced di solito sono le prime da togliere.", "Poi metti a zero la distanza estesa, abbassa l'erba e porta ombre e riflessi su Normale.", "Densità e varietà della popolazione verso il minimo se a frenare è il processore.", "V-Sync spento e NVIDIA Reflex acceso, se c'è.").Top("ray tracing, ombre e riflessi"),
            R("fortnite", true, true, "Impostazioni, Video, Modalità di rendering: Prestazioni. Epic dice che alleggerisce memoria, processore e scheda video. DirectX 11 non c'è più: è normale.", "In Prestazioni metti Mesh su Basse e Distanza visiva su Vicina.", "Se resti in DirectX 12: ombre, riflessi, illuminazione globale e Nanite spenti, effetti e post-elaborazione su Basso.", "V-Sync spento. In DirectX 12 accendi anche NVIDIA Reflex, se c'è."),
            new Recipe { Match = "marvel rivals", First = "illuminazione globale, effetti e ombre", Upscale = true, Heavy = true, Cpu = "Se c'è, in Impostazioni, Altro, trovi l'ottimizzazione delle prestazioni di NetEase, che alleggerisce il processore. È una versione di prova e chiede di accettare delle condizioni: decidi tu. Se il gioco diventa instabile, spegnila.", More = new[] { "Generazione dei fotogrammi spenta nelle partite serie: aggiunge ritardo." }, Steps = new[] { "Illuminazione globale sulla voce più bassa: di solito è quella che pesa di più.", "Effetti e ombre su Basso, poi riflessi e post-elaborazione.", "V-Sync spento e NVIDIA Reflex acceso, se c'è. Generazione dei fotogrammi spenta nelle partite serie: aggiunge ritardo." } },
            R("apex legends", false, false, "Ombre, occlusione ambientale e luci volumetriche spente o su Basso.", "Modelli ed effetti su Basso. Texture secondo la memoria della tua scheda video.", "Schermo intero, V-Sync spento, Reflex acceso."),
            R(@"rainbow six\W*siege", true, true, "Ombre, riflessi e occlusione ambientale su Basso o spenti: di solito pesano più delle altre voci.", "Antialiasing leggero. Texture secondo la memoria della tua scheda video.", "V-Sync spento e NVIDIA Reflex acceso, se c'è.", "Dalle impostazioni puoi avviare la prova di velocità del gioco: usala per confrontare.").Plus("Dalle impostazioni puoi avviare la prova di velocità del gioco: usala per confrontare."),
            R(@"battlefield\W*(6|redsec)\b", true, true, "Occlusione e illuminazione: scegli GTAO su Basso, non SSGI. È tra le due voci che pesano di più.", "Ombre del sole su Basso: è l'altra voce pesante.", "Effetti e nebbia volumetrica su Basso, se gli FPS calano nei momenti pieni.", "V-Sync spento e NVIDIA Reflex acceso, se c'è.").Top("ombre del sole e illuminazione").Plus("Per occlusione e illuminazione scegli GTAO, non SSGI: SSGI pesa di più."),
            R("arc raiders", true, false, "Qui le voci cambiano poco: se frena la scheda video conta soprattutto DLSS o FSR su Qualità.", "Illuminazione globale RTX: Statica è la più leggera.", "Poi ombre, effetti e post-elaborazione su Basso.", "Vegetazione, riflessi e texture pesano poco: puoi tenerli come ti piacciono.", "V-Sync spento e NVIDIA Reflex acceso, se c'è.").Top("DLSS o FSR, poi illuminazione ed effetti").Plus("Qui le voci cambiano poco: se frena la scheda video conta soprattutto DLSS o FSR su Qualità."),
            R("^rust$", true, true, "Ombre, qualità dell'acqua, erba e distanza di disegno verso il minimo.", "Nei server grandi frena il processore: chiudi browser e programmi pesanti prima di entrare.", "Texture secondo la memoria della tua scheda video."),
            R("pubg|battlegrounds", true, true, "Ombre, vegetazione, effetti e post-elaborazione su Molto basso.", "Distanza visiva bassa o media. Antialiasing e texture medi: aiutano a vedere i nemici.", "V-Sync spento."),
            R(@"^call of duty\W*$|call of duty\W*(hq|warzone)|warzone|black ops\W*7\b|modern warfare\W*4\b", true, true, "Per prime al minimo Shadow Quality, Shadow Filtering, Terrain Quality e Detail Quality: sono le quattro voci che contano di più.", "Poi effetti, riflessi e acqua al minimo. Ray tracing spento.", "V-Sync spento e NVIDIA Reflex acceso, se c'è.").Top("ombre e terreno"),
            R("^overwatch", true, true, "Shadow Detail, Lighting Quality ed Effects Detail su Low, riflessi spenti.", "Reduce Buffering acceso: i comandi arrivano prima.", "V-Sync e Triple Buffering spenti, NVIDIA Reflex acceso, se c'è.").Top("ombre, riflessi ed effetti"),
            R("cyberpunk", true, false, "Ray tracing spento: è la voce che pesa di più.", "Riflessi e nebbia volumetrica su Medio o Basso, ombre a cascata su Medio.", "Densità della folla su Bassa se a frenare è il processore."),
            R("dota 2", false, true, "Ombre, occlusione e qualità dell'acqua spente o al minimo.", "Limite di FPS uguale o sopra quello del tuo schermo.", "V-Sync spento.")
        };
        public static Recipe For(string id, string title)
        {
            if (id == "fivem") return all[0]; string t = NewGta(id, title) ? "GTA V Enhanced" : id == "steam:271590" ? "GTA V" : title ?? ""; return all.FirstOrDefault(r => Regex.IsMatch(t, r.Match, RegexOptions.IgnoreCase));
        }
        // GTA V Enhanced ha un menu diverso e un file suo. Si riconosce anche senza titolo, dal nome con cui lo segna OkCapo.
        public static bool NewGta(string id, string title) { return Regex.IsMatch(id ?? "", @"^steam:3240220$|^rockstar:grand theft auto v enhanced$|\\gta5_enhanced\.exe$", RegexOptions.IgnoreCase) || Regex.IsMatch(title ?? "", @"(grand theft auto|gta) ?v\b.*enhanced", RegexOptions.IgnoreCase); }
        // I passi per questo PC: quello che aiuta solo il processore si dice, e per primo, quando e il processore a frenare.
        public string[] Tips(string state) { return Cpu != null && state == "processore" ? new[] { Cpu }.Concat(Steps).ToArray() : Steps; }
        // Dove c'e la tabella delle voci: solo quello che la tabella non dice.
        public string[] Beyond(string state) { return Cpu != null && state == "processore" ? new[] { Cpu }.Concat(More).ToArray() : More; }
        internal static IEnumerable<string> Words() { return all.SelectMany(r => r.More).Concat(Lines()); }
        static IEnumerable<string> Lines() { return all.SelectMany(r => r.First == null ? r.Tips("processore") : r.Tips("processore").Concat(new[] { r.First })); } // tutte le frasi, per la prova che le legge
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
                case "processore": return new[] { "Su misura: qui ti frena il processore", "Abbassa per prime folla, traffico, distanza, ombre ed erba, e chiudi i programmi pesanti. DLSS e FSR qui danno poco." };
                case "scheda": return new[] { "Su misura: qui ti frena la scheda video", "Accendi per primo DLSS o FSR, poi abbassa ombre, riflessi ed effetti. Chiudere programmi qui dà poco." };
                case "limite": return new[] { "Su misura: hai un limite acceso", "Il PC può dare di più: prima di tutto guarda V-Sync e limite di FPS nel gioco." };
                case "misto": return new[] { "Su misura: il PC è già ben usato", "Per salire abbassa prima le ombre, poi effetti e distanza." };
            }
            return new[] { "Diventa su misura dopo una partita", "Accendi “Misura gli FPS” e gioca qualche minuto: ti dico quali voci contano sul tuo PC." + (heavy ? " In questo gioco di solito frena il processore." : "") };
        }
        // Grafica di FiveM gia tutta al minimo: niente consigli su cose gia fatte.
        public static string[] Lowest(string state) { return new[] { "La grafica è già tutta al minimo", state == "scheda" ? "Qui ti frena la scheda video, e dal menu non c'è altro da togliere." : "Dal menu non c'è altro da togliere. Adesso si guadagna chiudendo i programmi pesanti, e nei server meno pieni." }; }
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
