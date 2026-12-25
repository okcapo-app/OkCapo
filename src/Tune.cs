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
        public string Name, Why, Now, Best; public bool Good, Up; // Up = il consiglio alza la voce, non la abbassa
        public static readonly string[] Levels = { "fps", "medio", "bello" };
        static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
        // Il perche si capisce dal nome della voce: chi lavora di piu quando e alta.
        public static string Reason(string name)
        {
            string n = name.ToLowerInvariant(); Func<string, bool> has = x => Regex.IsMatch(n, x);
            if (has("tetto|limite")) return "Ferma gli FPS sotto quello che il PC può dare"; if (has("v-sync")) return "Se è acceso, i comandi arrivano dopo"; if (has("schermate del server")) return "Se è acceso, rallenta le schermate del server";
            if (has("distanza|simulazione|folla|variet|mob")) return "Pesa sul processore"; if (has("texture")) return "Pesa sulla memoria della scheda video"; if (has("sfocatura|sfondo|riflessi dell'obiettivo|bagliori|distorsioni")) return "Pesa poco e sporca l'immagine"; if (has("prestazioni")) return "È la modalità più veloce del gioco"; return "Pesa sulla scheda video";
        }
        public static bool OnCpu(string name) { return Reason(name).Contains("processore"); }
        // Un valore scritto nel file, detto con parole.
        public static string Say(string key, string v)
        {
            if (v == null) return "?"; v = v.Trim('"'); double d; bool num = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
            if (v.Equals("true", StringComparison.OrdinalIgnoreCase)) return "Acceso"; if (v.Equals("false", StringComparison.OrdinalIgnoreCase)) return "Spento"; if (key == "PreferredFeatureLevel") return v == "es31" ? "Prestazioni" : "Normale"; if (v == "fast") return "Veloci"; if (v == "fancy") return "Belle"; if (!num) return v;
            if (key.IndexOf("vsync", StringComparison.OrdinalIgnoreCase) >= 0) return d == 0 ? "Spento" : "Acceso"; if (Regex.IsMatch(key, "msaa|MultiSamples", RegexOptions.IgnoreCase)) return d <= 1 ? "Spento" : d.ToString("0", It) + "x"; if (key == "AnisotropicFiltering") return d <= 1 ? "Spento" : d.ToString("0", It) + "x";
            if (key.StartsWith("sg.") && !key.Contains("Resolution")) { var w = new[] { "Basso", "Medio", "Alto", "Epico", "Cinematico" }; return d >= 0 && d < w.Length && d == Math.Floor(d) ? w[(int)d] : d.ToString("0.##", It); }
            if (Regex.IsMatch(key, "^(LodScale|MaxLodScale|PedLodBias|VehicleLodBias|CityDensity|PedVarietyMultiplier|VehicleVarietyMultiplier|MotionBlurStrength)$")) return d <= 0 ? "Al minimo" : (d * 100).ToString("0", It) + "%";
            if (Regex.IsMatch(key, "Quality$|^(SSAO|PostFX|Tessellation|Shadow_SoftShadows)$|_detail$|shaderquality|shadow_quality", RegexOptions.IgnoreCase)) { var w = new[] { "Al minimo", "Medio", "Alto", "Molto alto" }; return d < 0 ? "Automatico" : d < w.Length && d == Math.Floor(d) ? w[(int)d] : "Al massimo"; }
            return d.ToString("0.##", It);
        }
        public static Tune Of(string key, string name, string now, string best, bool good)
        {
            double a, b; bool up = double.TryParse(now, NumberStyles.Float, CultureInfo.InvariantCulture, out a) && double.TryParse(best, NumberStyles.Float, CultureInfo.InvariantCulture, out b) && b > a; name = name.Length == 0 ? name : char.ToUpper(name[0], It) + name.Substring(1);
            // Nel file e scritta al contrario: si dice la voce vera, senno "Tetto di 188 FPS: Acceso" confonde.
            string why = null; if (key == "game_useSynchronousAudio") { name = "Audio sincronizzato"; why = "Se è spento il gioco si ferma a circa 188 FPS. È il comando di F8"; } else if (key == "nui_useInProcessGpu") { name = "Schermate dentro il gioco"; why = "FiveM la tiene accesa di partenza"; }
            return new Tune { Name = name, Why = why ?? Reason(name), Now = Say(key, now), Best = Say(key, best), Good = good, Up = up };
        }
    }

    public static partial class FiveM
    {
        // Le voci della grafica, in ordine di quanto si sentono, con i valori dei tre livelli. Al minimo restano quelli di sempre.
        static readonly string[][] Table =
        {
            new[] { "LodScale", "distanza visiva", "0", "0.5", "1" }, new[] { "CityDensity", "folla e traffico", "0", "0.3", "0.6" }, new[] { "PedVarietyMultiplier", "varietà di persone", "0", "0.3", "0.7" }, new[] { "VehicleVarietyMultiplier", "varietà di auto", "0", "0.3", "0.7" }, new[] { "MaxLodScale", "distanza estesa", "0", "0", "0" },
            new[] { "GrassQuality", "erba", "0", "1", "2" }, new[] { "MSAA", "bordi levigati (MSAA)", "0", "0", "0" }, new[] { "ShadowQuality", "ombre", "0", "1", "2" }, new[] { "ReflectionQuality", "riflessi", "0", "1", "2" }, new[] { "PostFX", "effetti", "0", "1", "2" }, new[] { "SSAO", "ombre morbide", "0", "1", "2" },
            new[] { "TextureQuality", "texture", "0", "1", "2" }, new[] { "ShaderQuality", "materiali", "0", "1", "2" }, new[] { "ParticleQuality", "particelle", "0", "1", "2" }, new[] { "WaterQuality", "acqua", "0", "1", "2" }, new[] { "Tessellation", "tassellatura", "0", "0", "2" }, new[] { "AnisotropicFiltering", "nitidezza da lontano", "0", "8", "16" }, new[] { "FXAA_Enabled", "bordi levigati leggeri (FXAA)", "false", "true", "true" }, new[] { "VSync", "V-Sync", "0", "0", "0" }
        };
        // Quanto si sente ogni voce, dalla guida di NVIDIA a GTA V. Dove la guida non si sbilancia non diciamo niente.
        internal static readonly Dictionary<string, string> Weight = new Dictionary<string, string>
        {
            { "GrassQuality", ": è la voce più pesante di tutte" }, { "MSAA", ": molto" }, { "MaxLodScale", ": molto" }, { "LodScale", ": dipende da dove sei" }, { "CityDensity", ": abbastanza, soprattutto in città" }, { "ShadowQuality", ": abbastanza" }, { "ReflectionQuality", ": dipende da dove sei" },
            { "TextureQuality", ", e finché basta non toglie FPS" }, { "WaterQuality", ": quasi niente" }, { "Tessellation", ": poco" }, { "SSAO", ": poco" }
        };
        static string At(string key, string level) { var r = Table.FirstOrDefault(x => x[0] == key); string low; Low.TryGetValue(key, out low); return r == null || level == "fps" ? low : level == "medio" ? r[3] : r[4]; }
        public static List<Tune> Tunes(string level)
        {
            var l = new List<Tune>(); if (!HasSettings) return l;
            foreach (var x in Table) { var now = Read(x[0]); if (now == null || !Regex.IsMatch(now, @"^[\w\.\-]{1,24}$")) continue; var best = At(x[0], level); var t = Tune.Of(x[0], x[1], now, best, Equal(now, best)); string w; if (Weight.TryGetValue(x[0], out w)) t.Why += w; l.Add(t); } return l;
        }
        // Applica un livello. Passando a una grafica piu bella tornano prima i valori di partenza, cosi non resta al minimo qualche voce che non si vede nella pagina.
        public static void Apply(string level)
        {
            if (level != "fps") { var old = Graphics(); if (old != null && old.Touched) old.Restore(); } var m = Graphics(level); if (m != null && !m.IsOn()) m.Set(true);
        }
        // La stessa modifica di sempre con altri valori: si annota e si annulla nello stesso modo, dalla Cronologia.
        public static Mod Graphics(string level)
        {
            var m = Graphics(); if (m == null || level == "fps" || !Tune.Levels.Contains(level)) return m; m.Title = level == "medio" ? "Grafica di FiveM equilibrata" : "Grafica di FiveM più bella"; m.Info = "Cambia le voci della grafica di FiveM. Quelle di prima sono salvate.";
            m.Slots = m.Slots.Where(s => Table.Any(x => x[0] == s.Id)).ToArray(); if (m.Slots.Length == 0) return null; // solo le voci che la persona vede nella pagina
            foreach (var s in m.Slots) { var slot = s; string v = At(slot.Id, level), now = slot.Off as string; slot.On = now != null && now.IndexOf('.') >= 0 && v.IndexOf('.') < 0 && Regex.IsMatch(v, @"^\d+$") ? v + ".000000" : v; slot.Is = x => x != null && Equal((string)x, v); } return m;
        }
    }
}
