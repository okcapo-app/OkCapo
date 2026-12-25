using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace OkCapoApp
{
    // Prova del riconoscimento del motore: cartelle finte con dentro solo file vuoti, poi i giochi veri di questo PC in sola lettura.
    static class ProvaMotore
    {
        public static void Run(Action<string, bool> check, Action<string> note)
        {
            string root = Path.Combine(Path.GetTempPath(), "okcapo-motori-" + Process.GetCurrentProcess().Id); int n = 0;
            Func<string[], string> make = files => { var d = Path.Combine(root, "g" + ++n); Directory.CreateDirectory(d); foreach (var x in files) { var p = Path.Combine(d, x); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, ""); } return d; };
            Action<string, string, string[]> engine = (say, want, files) => { var got = Engine.Look(make(files)).Name; check("motore: " + say + " (" + (got.Length == 0 ? "sconosciuto" : got) + ")", got == want); };
            try
            {
                engine("Unity nuovo", "Unity", new[] { "Gioco.exe", "UnityPlayer.dll", @"Gioco_Data\globalgamemanagers" });
                engine("Unity vecchio, senza la sua libreria", "Unity", new[] { "Gioco.exe", @"Gioco_Data\mainData" });
                engine("Unreal", "Unreal", new[] { "Gioco.exe", @"Gioco\Binaries\Win64\Gioco-Win64-Shipping.exe" });
                engine("Unreal preso da Xbox", "Unreal", new[] { @"Gioco\Binaries\WinGDK\Gioco-WinGDK-Shipping.exe" });
                engine("Source 2", "Source 2", new[] { @"game\bin\win64\engine2.dll", @"game\csgo\gameinfo.txt" });
                engine("Source", "Source", new[] { "hl2.exe", @"hl2\gameinfo.txt" });
                engine("Godot", "Godot", new[] { "Gioco.exe", "Gioco.pck" });
                engine("un .pck che e audio non e Godot", "", new[] { "Gioco.exe", @"audio\Musica.pck" });
                engine("GameMaker", "GameMaker", new[] { "Gioco.exe", "data.win" });
                engine("RE Engine", "RE Engine", new[] { "re8.exe", "re_chunk_000.pak" });
                engine("sconosciuto", "", new[] { "Gioco.exe", "leggimi.txt" });
                engine("cartella vuota", "", new string[0]);
                check("motore: cartella che non esiste, nessun errore", Engine.Look(Path.Combine(root, "manca")).Name == "");

                var all = Engine.Look(make(new[] { @"a\b\nvngx_dlss.dll", @"a\nvngx_dlssg.dll", @"a\sl.reflex.dll", @"c\amd_fidelityfx_dx12.dll", @"d\libxess.dll" }));
                check("motore: vede DLSS, fotogrammi, Reflex, FSR e XeSS", all.Dlss && all.Frames && all.Reflex && all.Fsr && all.Xess);
                var shade = Engine.Look(make(new[] { @"reshade-shaders\ffxiv_common.fxh", @"docs\ffx_fsr2.txt" })); check("motore: i filtri ReShade non sono FSR", !shade.Scales);

                var only = Engine.Look(make(new[] { "nvngx_dlss.dll" })); Func<Engine, string, string> say2 = (e, card) => { var s = e.Scaling(card); return s == null ? "" : s[0] + " | " + s[1]; };
                check("scheda: RTX 3060 usa DLSS, senza generazione dei fotogrammi", say2(all, "NVIDIA GeForce RTX 3060").Contains("c'è DLSS") && !say2(all, "NVIDIA GeForce RTX 3060").Contains("generazione"));
                check("scheda: RTX 4070 ha anche la generazione dei fotogrammi", say2(all, "NVIDIA GeForce RTX 4070 Laptop GPU").Contains("generazione"));
                check("scheda: GTX 1660 con FSR nel gioco usa FSR", say2(all, "NVIDIA GeForce GTX 1660 SUPER").Contains("c'è FSR"));
                check("scheda: Radeon con solo DLSS non si illude", say2(only, "AMD Radeon RX 6600").Contains("solo sulle schede NVIDIA RTX"));
                check("scheda: Intel Arc usa XeSS", say2(all, "Intel(R) Arc(TM) A750 Graphics").Contains("Intel"));
                check("scheda: gioco senza niente, nessuna frase", Engine.Look(make(new[] { "Gioco.exe" })).Scaling("NVIDIA GeForce RTX 3060") == null);
                check("scheda: nome non letto, nessun errore", say2(all, null).Length > 0);

                check("Riot, FiveM, Roblox e Minecraft non si guardano", new[] { "Riot", "FiveM", "Roblox", "Minecraft" }.All(s => { var e = Engine.Of(new Game { Id = "x", Title = "x", Source = s, Folder = make(new[] { "UnityPlayer.dll", "nvngx_dlss.dll" }) }); return e.Name == "" && !e.Scales; }));
                check("Valorant preso da Epic non si guarda", Engine.Of(new Game { Id = "epic:x", Title = "VALORANT", Source = "Epic Games", Folder = make(new[] { "UnityPlayer.dll" }) }).Name == "");

                var words = new[] { "Unreal", "Unity", "Source", "Source 2", "RE Engine", "Godot", "GameMaker", "" }.SelectMany(x => new Engine { Name = x }.Steps()).Concat(new[] { "processore", "scheda", "limite", "misto", "" }.SelectMany(s => Recipe.Lead(s, true))).Concat(new[] { "RTX 3060", "RTX 4070", "RX 6600", "Arc A750 Graphics", "" }.SelectMany(c => all.Scaling(c).Concat(only.Scaling(c)))).ToArray();
                check("consigli per motore: nessuno parla di risoluzione (" + words.Length + " letti)", words.Length > 40 && words.All(t => new[] { "risoluzion", "strecciat", "formato", "nativa", "percento", "%" }.All(w => t.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0)));

                // una cartella enorme non deve far aspettare
                var big = make(new[] { "Gioco.exe" }); for (int i = 0; i < 3500; i++) Directory.CreateDirectory(Path.Combine(big, "d" + i / 60, "e" + i)); var w0 = Stopwatch.StartNew(); Engine.Look(big); check("cartella con 3500 sottocartelle: " + w0.ElapsedMilliseconds + " ms", w0.ElapsedMilliseconds < 2500);
            }
            finally { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { } }
            foreach (var g in Game.All()) { var w = Stopwatch.StartNew(); var e = Engine.Of(g); var s = e.Scaling("NVIDIA GeForce RTX 3060"); note("vero: " + g.Title + " | " + g.Source + " | motore " + (e.Name.Length == 0 ? "non riconosciuto" : e.Name) + " | " + (s == null ? "niente DLSS, FSR o XeSS visti" : s[0]) + (e.Reflex ? " | Reflex" : "") + " | " + w.ElapsedMilliseconds + " ms"); }
        }
    }
}
