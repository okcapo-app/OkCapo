using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // Con che motore e fatto un gioco, e se ha DLSS, FSR o XeSS. Si leggono solo i NOMI dei file nella sua cartella: nessun file viene aperto, il gioco non viene toccato.
    public class Engine
    {
        public string Name = ""; public bool Dlss, Frames, Reflex, Fsr, Xess;
        public bool Scales { get { return Dlss || Fsr || Xess; } }
        const int Deep = 6, Folders = 3000, Millis = 1500;

        public static Engine Of(Game g)
        {
            // Riot non si guarda mai. FiveM, Roblox e Minecraft hanno gia i loro consigli.
            if (g == null || g.IsRiot || g.Source == "FiveM" || g.Source == "Roblox" || g.Source == "Minecraft" || string.IsNullOrEmpty(g.Folder)) return new Engine();
            return Look(g.Folder);
        }
        internal static Engine Look(string folder)
        {
            var e = new Engine(); if (!Directory.Exists(folder)) return e; var clock = Stopwatch.StartNew(); int seen = 0;
            var line = new Queue<KeyValuePair<string, int>>(); line.Enqueue(new KeyValuePair<string, int>(folder, 0));
            while (line.Count > 0 && seen < Folders && clock.ElapsedMilliseconds < Millis)
            {
                var at = line.Dequeue(); seen++;
                try
                {
                    var exes = new List<string>(); var packs = new List<string>(); bool info = false, old = false;
                    foreach (var path in Directory.EnumerateFiles(at.Key))
                    {
                        var n = Path.GetFileName(path).ToLowerInvariant(); if (n.EndsWith(".exe")) exes.Add(n.Substring(0, n.Length - 4)); else if (n.EndsWith(".pck")) packs.Add(n.Substring(0, n.Length - 4)); else if (n == "gameinfo.txt") info = true; else if (n == "globalgamemanagers" || n == "maindata") old = true;
                        e.File_(n); if (clock.ElapsedMilliseconds >= Millis) break;
                    }
                    // Un .pck da solo puo essere audio: e Godot solo se ha lo stesso nome del programma.
                    if (packs.Any(p => exes.Contains(p))) e.Is("Godot"); if (info) e.Is("Source"); if (old) e.Is("Unity");
                    if (at.Value < Deep) foreach (var d in Directory.EnumerateDirectories(at.Key)) if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0 && !Shield.Riot.IsMatch(Path.GetFileName(d))) line.Enqueue(new KeyValuePair<string, int>(d, at.Value + 1));
                }
                catch (UnauthorizedAccessException) { } catch (IOException) { }
            }
            return e;
        }
        void Is(string name) { if (Name.Length == 0 || Name == "Source" && name == "Source 2") Name = name; }
        void File_(string n)
        {
            if (n == "unityplayer.dll") Is("Unity"); else if (n.EndsWith("-win64-shipping.exe") || n.EndsWith("-wingdk-shipping.exe")) Is("Unreal"); else if (n == "engine2.dll") Is("Source 2"); else if (n == "data.win") Is("GameMaker"); else if (n == "re_chunk_000.pak") Is("RE Engine");
            if (!n.EndsWith(".dll")) return;
            if (n == "nvngx_dlss.dll" || n == "sl.dlss.dll") Dlss = true; else if (n == "nvngx_dlssg.dll" || n == "sl.dlss_g.dll") Frames = true; else if (n == "sl.reflex.dll" || n == "nvlowlatencyvk.dll") Reflex = true; else if (n == "libxess.dll") Xess = true; else if (Regex.IsMatch(n, "^(amd_fidelityfx|ffx_fsr|ffx_backend)")) Fsr = true;
        }

        // Cosa abbassare per primo, dal piu pesante. Vale per il motore, non per il singolo gioco: le voci che non ci sono si saltano.
        public string[] Steps()
        {
            const string sync = "V-Sync spento se vuoi meno ritardo. Se le voci hanno nomi un po' diversi, scegli la più vicina.";
            switch (Name)
            {
                case "Unreal": return new[] { "Per prime illuminazione globale e riflessi su Basso: nei giochi come questo di solito pesano più di tutto.", "Poi ombre, effetti e post-elaborazione su Basso. Ray tracing spento.", "Le texture puoi lasciarle alte se la scheda video ha memoria libera: tolgono pochi FPS.", "Se al primo avvio prepara gli shader, aspetta che finisca: chiudere prima porta scatti in partita.", sync };
                case "Unity": return new[] { "Per prime le ombre: qualità su Basso e distanza corta. Pesano sia sul processore sia sulla scheda video.", "Poi spegni occlusione ambientale, riflessi, nebbia e profondità di campo.", "Antialiasing leggero, FXAA o SMAA: MSAA pesa di più.", sync };
                case "Source": case "Source 2": return new[] { "Rendering multicore acceso, se c'è la voce.", "Ombre ed effetti su Basso: qui di solito frena il processore.", "Antialiasing basso: MSAA a 8x pesa molto.", sync };
                case "RE Engine": return new[] { "Per prime ombre, luci volumetriche e riflessi su Basso. Ray tracing spento.", "Poi occlusione ambientale sulla voce più leggera.", "Nel menu c'è una barra della memoria video: tienila sotto il limite della tua scheda, se no arrivano gli scatti.", sync };
                case "Godot": case "GameMaker": return new[] { "Di solito è un gioco leggero: a fermare gli FPS è un limite, non il PC. Guarda per primi V-Sync e limite di FPS.", "Se scende lo stesso, spegni ombre ed effetti." };
            }
            return new[] { "Per prime le ombre su Basso: in quasi tutti i giochi sono tra le voci più pesanti.", "Poi riflessi, effetti, erba e occlusione ambientale. Ray tracing spento.", "Le texture lasciale per ultime: contano solo se la memoria della scheda video è piena.", sync };
        }
        // La frase su DLSS, FSR e XeSS per la scheda che c'e davvero. Si parla solo di quello che si e visto: se manca un file non si dice che non c'e.
        public string[] Scaling(string card)
        {
            card = card ?? ""; if (!Scales) return null; bool rtx = Regex.IsMatch(card, "RTX", RegexOptions.IgnoreCase), arc = Regex.IsMatch(card, @"Intel.*\bArc\b|\bArc\b.*Graphics", RegexOptions.IgnoreCase);
            if (rtx && Dlss) { bool can = Regex.IsMatch(card, @"RTX\s*[4-9]0\d0", RegexOptions.IgnoreCase); return new[] { "Nei file del gioco c'è DLSS", "La tua scheda lo può usare. Cercalo nel menu e mettilo su Qualità, o su Bilanciato se non basta." + (Frames && can ? " C'è anche la generazione dei fotogrammi: va bene nei giochi tranquilli, non in quelli competitivi." : "") }; }
            if (arc && Xess) return new[] { "Nei file del gioco c'è XeSS", "È fatto per la tua scheda Intel. Cercalo nel menu e mettilo su Qualità." };
            if (Fsr) return new[] { "Nei file del gioco c'è FSR", "Funziona anche sulla tua scheda. Cercalo nel menu e mettilo su Qualità." };
            if (Xess) return new[] { "Nei file del gioco c'è XeSS", "Funziona su quasi tutte le schede video recenti. Cercalo nel menu e mettilo su Qualità." };
            return new[] { "Guarda se nel menu c'è FSR", "Nei file vedo DLSS, che però va solo sulle schede NVIDIA RTX. Se trovi FSR, mettilo su Qualità." };
        }
    }
}
