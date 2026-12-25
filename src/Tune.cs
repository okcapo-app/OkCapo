using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // Una voce delle impostazioni di un gioco, come la vede una persona: adesso, consigliato e perche.
    public class Tune
    {
        public string Key, Name, Why, Now, Best; public bool Good, Up, Ours, Sync; // Up = il consiglio alza la voce, non la abbassa; Ours = il valore di adesso l'ha messo OkCapo; Sync = e la sincronizzazione con lo schermo, comunque si chiami
        public static readonly string[] Levels = { "fps", "medio", "bello" };
        public bool Lit { get { return Now == "Acceso" || Now == "Sì"; } } // Minecraft dice Sì e No
        public static string Called(string level) { return level == "bello" ? "Più bello" : level == "medio" ? "Equilibrato" : "Più FPS"; }
        static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
        internal static string Cap(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], It) + s.Substring(1); }
        // Il perche si capisce dal nome della voce, italiano o inglese: chi lavora di piu quando e alta. La prima riga che va bene vince.
        static readonly string[][] Reasons =
        {
            new[] { "reflex|bassa latenza|low latency|reduce buffering", "I comandi arrivano prima. Gli FPS non cambiano" },
            new[] { "v-?sync|vertical sync|sincron\\w+ verticale|triplo buffering|triple buffering", "Se è acceso, i comandi arrivano dopo" },
            new[] { "limit|tetto|max fps|framerate|frame rate|fotogrammi massima", "Se è basso, ferma gli FPS sotto quello che il PC può dare" },
            new[] { "multithread|multicore", "Fa lavorare insieme tutto il processore" },
            new[] { "schermate del server", "Se è acceso, rallenta le schermate del server" },
            new[] { "contrast|chiarezza|goalposts", "Aiuta a vedere meglio, e pesa poco" },
            new[] { "filtro|texture filtering|anisotrop", "Pesa poco: tiene nitido il terreno da lontano" },
            new[] { "parallasse|ombre lunghe|distanza ombre", "Pesa sulla scheda video" },
            new[] { "distan|visibilità|simulazione|popolazione|folla|pubblico|variet|entità|ragdoll|dettaglio del mondo", "Pesa sul processore" },
            new[] { "texture", "Pesa sulla memoria della scheda video" },
            new[] { "sfocatura|motion blur|profondità di campo|depth of field|riflessi dell'obiettivo|raggi di luce|bagliori|bloom|lente|vignett|grana|aberrazione|distorsione|distortion|aberration", "Pesa poco: è un effetto dell'immagine" },
            new[] { "segni impatto|interfaccia", "Pesa poco" },
            new[] { "modalità di rendering", "Prestazioni è la modalità più veloce del gioco" },
            new[] { "modalità grafica", "Su Manuale decidi tu la qualità" },
            new[] { "ray tracing|illuminazione globale|global illumination", "Pesa molto sulla scheda video" },
        };
        public static string Reason(string name) { string n = name.ToLowerInvariant(); var r = Reasons.FirstOrDefault(x => Regex.IsMatch(n, x[0])); return r == null ? "Pesa sulla scheda video" : r[1]; }
        public static bool OnCpu(string name) { return Reason(name).Contains("processore"); }

        // ---- le parole del menu, gioco per gioco e voce per voce: lo stesso numero in un altro gioco vuol dire un'altra cosa
        static readonly Dictionary<string, string> words = Book(
            "fivem,gta|TextureQuality,ShaderQuality,WaterQuality,ParticleQuality|0=Normale;1=Alta;2=Molto alta",
            "fivem,gta|ReflectionQuality,GrassQuality,PostFX|0=Normale;1=Alta;2=Molto alta;3=Ultra",
            "fivem,gta|ShadowQuality|0=Sotto il minimo del menu;1=Normale;2=Alta;3=Molto alta", // il menu parte da 1
            "fivem,gta|SSAO|0=Spento;1=Normale;2=Alta", "fivem,gta|Tessellation|0=Spento;1=Normale;2=Alta;3=Molto alta", "fivem,gta|AnisotropicFiltering,MSAA,ReflectionMSAA|0=Spento;1=Spento;2=X2;4=X4;8=X8;16=X16",
            "gta|Shadow_SoftShadows|0=Sharp;1=Soft;2=Softer;3=Softest;4=AMD CHS;5=NVIDIA PCSS",
            "minecraft|enableVsync,entityShadows|false=No;true=Sì", "minecraft|renderClouds|false=No;fast=Semplici;true=Sofisticate;fancy=Sofisticate", "minecraft|biomeBlendRadius|0=No;1=3x3;2=5x5;3=7x7;4=9x9;5=11x11;6=13x13;7=15x15",
            "rocket|DetailMode|0=Prestazioni;1=Qualità;2=Alta qualità", "rocket|ParticleLODBias|1=Prestazioni;0=Alta qualità",
            "fortnite|PreferredFeatureLevel|es31=Prestazioni;sm6=DirectX 12", "fortnite|MeshQuality|0=Basse;2=Alte", "fortnite|sg.ViewDistanceQuality|0=Vicina;1=Media;2=Lontana;3=Epica", "fortnite|sg.ShadowQuality|0=Spente;1=Medie;2=Alte;3=Epiche",
            "fortnite|sg.GlobalIlluminationQuality|0=Spenta;1=Occlusione ambientale;2=Lumen alto;3=Lumen epico", "fortnite|sg.ReflectionQuality|0=Spenti;1=Screen Space;2=Lumen alto;3=Lumen epico", "fortnite|sg.TextureQuality,sg.EffectsQuality,sg.PostProcessQuality|0=Basso;1=Medio;2=Alto;3=Epico",
            "sons|Graphics.ShadowQuality,Graphics.DrawDistance,Graphics.AmbientOcclusionQuality,Graphics.FogQuality,Graphics.CloudType,Graphics.GrassQuality,Graphics.WaterQuality,Graphics.TerrainParallaxDistance,Graphics.BillboardQuality,Graphics.TextureResolution|off=Spento;on=Acceso;low=Basso;medium=Medio;high=Alto;ultra=Ultra;quarter=Un quarto;half=Metà;full=Piena",
            "guys|ShadowsQuality|0=Low;1=Medium;2=High", "guys|AmbientOcclusion|0=None;1=SAO;2=MSVO", "guys|ScreenSpaceReflections|0=None;1=Medium;2=High;3=Ultra", "guys|Antialiasing|0=None;1=FXAA;2=Low SMAA;3=Medium SMAA;4=High SMAA", "guys|TextureQuality|0=Metà;1=Piena",
            "roblox|SavedQualityLevel|0=Automatico", "dbd|ScalabilityLevel|0=Basso;1=Medio;2=Alto;3=Ultra", "dbd|AntiAliasingMode|0=Spento;2=TAA",
            "arc|sg.ViewDistanceQuality,sg.ShadowQuality,sg.EffectsQuality,sg.PostProcessQuality|0=Basso;1=Medio;2=Alto;3=Epico;4=Cinematico",
            "unreal|sg.ViewDistanceQuality|0=Vicino;1=Medio;2=Lontano;3=Epico;4=Cinematico", "unreal|sg.ShadowQuality,sg.TextureQuality,sg.EffectsQuality,sg.PostProcessQuality,sg.GlobalIlluminationQuality,sg.ReflectionQuality|0=Basso;1=Medio;2=Alto;3=Epico;4=Cinematico");
        static Dictionary<string, string> Book(params string[] rows)
        {
            var d = new Dictionary<string, string>(); foreach (var r in rows) { var p = r.Split('|'); foreach (var g in p[0].Split(',')) foreach (var k in p[1].Split(',')) foreach (var v in p[2].Split(';')) { int i = v.IndexOf('='); d[g + "|" + k + "|" + v.Substring(0, i)] = v.Substring(i + 1); } } return d;
        }
        internal static IEnumerable<string> Words() { return words.Values.Distinct(); }
        // Un valore scritto nel file, detto con la parola del menu di quel gioco. Se la parola non la conosciamo resta il numero.
        public static string Say(string game, string key, string v)
        {
            if (v == null) return "?"; v = v.Trim('"'); double d; bool num = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d); string said; if (words.TryGetValue(game + "|" + key + "|" + (num ? d.ToString("0.####", CultureInfo.InvariantCulture) : v.ToLowerInvariant()), out said)) return said;
            if (v.Equals("true", StringComparison.OrdinalIgnoreCase)) return "Acceso"; if (v.Equals("false", StringComparison.OrdinalIgnoreCase)) return "Spento"; if (!num) return key == GameFile.Mode ? "Un'altra" : v; if (IsSync(key)) return d == 0 ? "Spento" : "Acceso";
            if (Regex.IsMatch(key, "^(LodScale|MaxLodScale|CityDensity|PedVarietyMultiplier|VehicleVarietyMultiplier)$")) return d <= 0 ? "Al minimo" : (d * 100).ToString("0", It) + "%"; if (key == "entityDistanceScaling") return (d * 100).ToString("0", It) + "%"; // cosi le scrive il menu
            return d.ToString("0.##", It);
        }
        static bool IsSync(string key) { return key.IndexOf("vsync", StringComparison.OrdinalIgnoreCase) >= 0; }
        public static Tune Of(string game, string key, string name, string now, string best, bool good)
        {
            double a, b; bool up = double.TryParse(now, NumberStyles.Float, CultureInfo.InvariantCulture, out a) && double.TryParse(best, NumberStyles.Float, CultureInfo.InvariantCulture, out b) && b > a; name = Cap(name);
            // Nel file e scritta al contrario: si dice la voce vera, senno "Tetto di 188 FPS: Acceso" confonde.
            string why = null; if (key == "game_useSynchronousAudio") { name = "Audio sincronizzato"; why = "Se è spento il gioco si ferma a circa 188 FPS. È il comando di F8"; } else if (key == "nui_useInProcessGpu") { name = "Schermate dentro il gioco"; why = "FiveM la tiene accesa di partenza"; }
            return new Tune { Key = key, Name = name, Why = why ?? Reason(name), Now = Say(game, key, now), Best = Say(game, key, best), Good = good, Up = up, Sync = IsSync(key) };
        }
    }

    public static partial class FiveM
    {
        // Le voci della grafica, in ordine di quanto si sentono, con i valori dei tre livelli. I nomi sono quelli di GTA V: l'italiano non e confermato nel gioco, quindi accanto resta l'inglese.
        static readonly string[][] Table =
        {
            new[] { "MaxLodScale", "distanza estesa (Extended Distance Scaling)", "0", "0", "0" }, new[] { "LodScale", "distanza visiva (Distance Scaling)", "0", "0.5", "1" }, new[] { "CityDensity", "densità popolazione (Population Density)", "0", "0.3", "0.6" }, new[] { "PedVarietyMultiplier", "varietà popolazione (Population Variety)", "0", "0.3", "0.7" }, new[] { "VehicleVarietyMultiplier", "varietà popolazione (Population Variety)", "0", "0.3", "0.7" },
            new[] { "MSAA", "MSAA", "0", "0", "0" }, new[] { "GrassQuality", "erba (Grass Quality)", "0", "1", "2" }, new[] { "ShadowQuality", "ombre (Shadow Quality)", "1", "2", "3" }, new[] { "ReflectionQuality", "riflessi (Reflection Quality)", "0", "1", "2" }, new[] { "PostFX", "effetti (Post FX)", "0", "1", "2" }, new[] { "SSAO", "occlusione ambientale (Ambient Occlusion)", "0", "1", "2" },
            new[] { "TextureQuality", "texture (Texture Quality)", "0", "1", "2" }, new[] { "ShaderQuality", "shader (Shader Quality)", "0", "1", "2" }, new[] { "ParticleQuality", "particelle (Particles Quality)", "0", "1", "2" }, new[] { "WaterQuality", "acqua (Water Quality)", "0", "1", "2" }, new[] { "Tessellation", "tassellatura (Tessellation)", "0", "0", "2" }, new[] { "AnisotropicFiltering", "filtro anisotropico (Anisotropic Filtering)", "0", "8", "16" }, new[] { "FXAA_Enabled", "FXAA", "false", "true", "true" }, new[] { "VSync", "V-Sync", "0", "0", "0" }
        };
        // Quanto si sente ogni voce, dalla guida di NVIDIA a GTA V: la piu pesante e la distanza estesa, non l'erba. Dove la guida non si sbilancia non diciamo niente.
        internal static readonly Dictionary<string, string> Weight = new Dictionary<string, string>
        {
            { "MaxLodScale", ": è la voce più pesante di tutte" }, { "MSAA", ": molto" }, { "GrassQuality", ": molto nei boschi, quasi niente in città" }, { "LodScale", ": dipende da dove sei" }, { "CityDensity", ": abbastanza, soprattutto in città" }, { "ShadowQuality", ": abbastanza" }, { "ReflectionQuality", ": dipende da dove sei" },
            { "TextureQuality", ", e finché basta non toglie FPS" }, { "WaterQuality", ": quasi niente" }, { "Tessellation", ": poco" }, { "SSAO", ": poco" }
        };
        static double Number(string v) { double d; return v != null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN; }
        static string At(string key, string level) { var r = Table.FirstOrDefault(x => x[0] == key); string low; Low.TryGetValue(key, out low); return r == null ? low : level == "fps" ? r[2] : level == "medio" ? r[3] : r[4]; }
        // "Più bello" non abbassa mai e "Più FPS" non alza mai: chi ha gia di piu, o di meno, tiene il suo. Le voci uguali in tutti i livelli, come MSAA, restano un consiglio.
        internal static bool Fits(string key, string level, string now)
        {
            string best = At(key, level); if (Equal(now, best)) return true; var r = Table.FirstOrDefault(x => x[0] == key); if (r == null || r[2] == r[4]) return false; double a = Number(now), b = Number(best); return level == "bello" && a >= b || level == "fps" && a <= b;
        }
        // Il valore da mettere. Passando da un livello all'altro si tiene conto di quello che la persona aveva prima di OkCapo.
        static string Goal(string key, string level, string now, List<Kept> notes)
        {
            string best = At(key, level); var k = notes.FirstOrDefault(x => x.Slot == key); var own = k == null || !(k.Orig is string) || !Equal((string)k.Ours, now) ? null : (string)k.Orig; return own != null && level != "medio" && Fits(key, level, own) ? own : best;
        }
        static List<Kept> Notes() { return Store.All().Where(k => k.Id == Id && k.Ours is string).ToList(); }
        internal static int Strays(out int all) { var seen = Notes().Where(k => Table.Any(x => x[0] == k.Slot)).ToList(); all = HasSettings ? seen.Count : 0; return HasSettings ? seen.Count(k => !Equal((string)k.Ours, Read(k.Slot))) : 0; }
        public static List<Tune> Tunes(string level)
        {
            var l = new List<Tune>(); if (!HasSettings) return l; var notes = Notes();
            foreach (var x in Table) { var now = Read(x[0]); if (now == null || !Regex.IsMatch(now, @"^[\w\.\-]{1,24}$")) continue; var t = Tune.Of("fivem", x[0], x[1], now, Goal(x[0], level, now, notes), Fits(x[0], level, now)); string w; if (Weight.TryGetValue(x[0], out w)) t.Why += w; t.Ours = notes.Any(k => k.Slot == x[0] && Equal((string)k.Ours, now)); l.Add(t); } return l;
        }
        // Applica un livello. Passando a una grafica piu bella tornano prima i valori di partenza, cosi non resta al minimo qualche voce che non si vede nella pagina.
        public static void Apply(string level)
        {
            if (level != "fps") { var old = Graphics(); if (old != null && old.Touched) old.Restore(); } var m = Graphics(level); if (m != null && !m.IsOn()) m.Set(true);
        }
        // Le voci sono davvero quelle di questo livello?
        internal static bool Holds(string level) { if (!HasSettings) return false; var m = Graphics(level); return m == null || m.IsOn(); }
        // Tutte le voci che OkCapo puo cambiare, con il valore di adesso. E il contrario: rimette quelle, tenendo buono l'annulla fino a com'era prima di OkCapo.
        internal static string Values() { var m = HasSettings ? Graphics() : null; return m == null ? "" : string.Join(";", m.Slots.Select(s => new { s.Id, V = Read(s.Id) }).Where(x => x.V != null && Regex.IsMatch(x.V, @"^[\w\.\-]{1,24}$")).Select(x => x.Id + "=" + x.V).ToArray()); }
        internal static void Put(string values)
        {
            var want = values.Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]); var old = Graphics(); if (old == null) return; if (old.Touched) old.Restore();
            var m = Graphics(); m.Slots = m.Slots.Where(s => want.ContainsKey(s.Id) && !Equal(want[s.Id], Read(s.Id))).ToArray(); if (m.Slots.Length == 0) return; m.Title = "Grafica di FiveM com'era prima della prova"; foreach (var s in m.Slots) { string v = want[s.Id]; s.On = v; s.Is = x => x != null && Equal((string)x, v); } m.Set(true);
        }
        // La stessa modifica di sempre con altri valori: si annota e si annulla nello stesso modo, dalla Cronologia.
        public static Mod Graphics(string level)
        {
            var m = Graphics(); if (m == null || !Tune.Levels.Contains(level)) return m; bool low = level == "fps"; var notes = Notes(); if (!low) { m.Title = level == "medio" ? "Grafica di FiveM equilibrata" : "Grafica di FiveM più bella"; m.Info = "Cambia le voci della grafica di FiveM. Quelle di prima sono salvate."; m.Slots = m.Slots.Where(s => Table.Any(x => x[0] == s.Id)).ToArray(); } if (m.Slots.Length == 0) return null; // solo le voci che la persona vede nella pagina
            foreach (var s in m.Slots.Where(s => Table.Any(x => x[0] == s.Id))) { var slot = s; string now = slot.Off as string, v = Goal(slot.Id, level, now, notes); slot.On = now != null && now.IndexOf('.') >= 0 && Regex.IsMatch(v, @"^\d+$") ? v + ".000000" : v; slot.Is = x => x != null && Fits(slot.Id, level, (string)x); } return m;
        }
    }
}
