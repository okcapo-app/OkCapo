using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // Le impostazioni dei giochi che stanno in un file di testo e si trovano anche nel menu del gioco.
    // Si scrive solo in quello di Minecraft: una voce che c'e gia, solo se pesa piu del necessario, annotata per poterla rimettere.
    // Gli altri giochi hanno un antitrucchi: i loro file si leggono e basta, e si dice quali voci cambiare dal menu. Gli FPS sono gli stessi, senza rischi.
    public class GameFile
    {
        public string Id, Title, File_, Section, Shape, Busy, Info; public Want[] Wants; public bool Writes { get { return Busy == "minecraft" || Busy == "fivem"; } } // solo dove non c'è un antitrucchi che vieta di toccare i file
        public class Want { public string Key, Text, Name; public double Max = double.NaN, Min = double.NaN; }
        static readonly Encoding Bytes = Encoding.GetEncoding(28591); // un byte = un carattere: il resto del file resta identico
        static Want At(string key, string text, string name) { return new Want { Key = key, Text = text, Name = name }; }
        static Want Most(string key, double max, string name) { return new Want { Key = key, Text = max.ToString("0.0###", CultureInfo.InvariantCulture), Max = max, Name = name }; }
        static Want Top(string key, int max, string name) { return new Want { Key = key, Text = max.ToString(CultureInfo.InvariantCulture), Max = max, Name = name }; }
        internal const string Client = @"(?m)^(seta? ""KEY"" "")([^""\r\n]*)("")", Ini = @"(?m)^(KEY=)([^\r\n]*)()", Options = @"(?m)^(KEY:)([^\r\n]*)()", Valve = @"(?m)^(\s*""KEY""\s+"")([^""\r\n]*)("")", Value = @"(<KEY\s+value="")([^""]*)("")", Xml = @"(<int name=""KEY"">)([^<]*)(</int>)";

        static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static string Documents { get { return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } }

        public static List<GameFile> For(string game)
        {
            var l = new List<GameFile>(); game = game ?? "";
            try
            {
                if (game == "minecraft" || game == "minecraft:prism")
                {
                    var files = new List<string[]>(); if (game == "minecraft") files.Add(new[] { Path.Combine(Roaming, @".minecraft\options.txt"), "Minecraft" }); var prism = Path.Combine(Roaming, @"PrismLauncher\instances");
                    if (game != "minecraft" && Directory.Exists(prism)) foreach (var d in Directory.GetDirectories(prism).OrderByDescending(Directory.GetLastWriteTimeUtc).Take(6)) foreach (var sub in new[] { "minecraft", ".minecraft" }) files.Add(new[] { Path.Combine(d, sub, "options.txt"), "Minecraft " + Path.GetFileName(d) });
                    foreach (var f in files) l.Add(new GameFile { File_ = f[0], Title = f[1], Shape = Options, Busy = "minecraft", Info = "In Minecraft pesa soprattutto la distanza di visione: a 32 il gioco disegna quasi sette volte più mondo che a 12. Vedrai meno lontano, ma sarà molto più fluido.",
                        Wants = new[] { Top("renderDistance", 12, "distanza di visione"), Top("simulationDistance", 8, "distanza di simulazione"), At("enableVsync", "false", "V-Sync"), At("entityShadows", "false", "ombre dei mob"), At("renderClouds", "\"false\"", "nuvole"), Top("biomeBlendRadius", 2, "sfumatura dei biomi"), Most("entityDistanceScaling", 1, "distanza dei mob") } });
                }
                else if (game == "fivem")
                    l.Add(new GameFile { File_ = Path.Combine(Roaming, @"CitizenFX\fivem.cfg"), Title = "FiveM", Shape = Client, Busy = "fivem", Info = "È una voce di FiveM che quasi nessuno conosce: se è spenta mette un tetto fisso di circa 188 FPS e può dare scatti.",
                        Wants = new[] { At("game_useSynchronousAudio", "true", "tetto di 188 FPS") } }); // nui_useInProcessGpu non si tocca: dal 27/08/2024 FiveM la tiene accesa di partenza (commit d22616a). Vedi Mend.
                else if (game == "roblox")
                {
                    var dir = Path.Combine(Local, "Roblox"); int hz = 60; try { hz = Displays.All().Max(s => s.Hz); } catch (Friendly) { } int want = new[] { 60, 75, 120, 144, 165, 240 }.FirstOrDefault(x => x >= hz - 1); if (want == 0) want = 240;
                    var f = !Directory.Exists(dir) ? null : Directory.GetFiles(dir, "GlobalBasicSettings_*.xml").Where(x => Regex.IsMatch(Path.GetFileName(x), @"^GlobalBasicSettings_\d+\.xml$")).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                    if (f != null) l.Add(new GameFile { File_ = f, Title = "Roblox", Shape = Xml, Busy = "roblox", Info = "Porta il limite di FPS a " + want + ", quanto serve al tuo schermo. Se era a 60 il gioco diventa molto più fluido.", Wants = new[] { new Want { Key = "FramerateCap", Text = want.ToString(CultureInfo.InvariantCulture), Min = hz - 1, Name = "limite di FPS" } } });
                }
                else if (game == "epic:Fortnite")
                    l.Add(new GameFile { File_ = Path.Combine(Local, @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini"), Title = "Fortnite", Shape = Ini, Busy = "fortnite", Info = "Accende la modalità Prestazioni, quella che usano i professionisti, e mette al minimo ombre, erba, effetti e modelli. Il gioco è più veloce ma più brutto.",
                        Wants = new[] { At("PreferredFeatureLevel", "es31", "modalità Prestazioni"), Top("MeshQuality", 0, "modelli"), Top("sg.ViewDistanceQuality", 1, "distanza visiva"), Top("sg.ShadowQuality", 0, "ombre"), Top("sg.GlobalIlluminationQuality", 0, "illuminazione"), Top("sg.ReflectionQuality", 0, "riflessi"), Top("sg.PostProcessQuality", 0, "ritocchi dell'immagine"), Top("sg.EffectsQuality", 0, "effetti"), Top("sg.FoliageQuality", 0, "vegetazione"), Top("sg.ShadingQuality", 0, "materiali"), At("bMotionBlur", "False", "sfocatura"), At("bShowGrass", "False", "erba"), At("bRayTracing", "False", "ray tracing"), At("bUseNanite", "False", "Nanite"), At("bUseVSync", "False", "V-Sync") } });
                else if (game == "steam:252950" || game == "epic:Sugar")
                    l.Add(new GameFile { File_ = Path.Combine(Documents, @"My Games\Rocket League\TAGame\Config\TASystemSettings.ini"), Title = "Rocket League", Section = "SystemSettings", Shape = Ini, Busy = "rocketleague", Info = "Spegne ombre, riflessi, bagliori e nebbia. Le texture restano come sono. Se il gioco li riaccende, cambiali dal suo menu Video.",
                        Wants = new[] { At("DynamicShadows", "False", "ombre"), At("AmbientOcclusion", "False", "ombre morbide"), At("Bloom", "False", "bagliori"), At("LensFlares", "False", "riflessi dell'obiettivo"), At("MotionBlur", "False", "sfocatura"), At("DepthOfField", "False", "sfondo sfocato"), At("FogVolumes", "False", "nebbia"), At("Distortion", "False", "distorsioni"), At("bAllowLightShafts", "False", "raggi di luce"), Top("MaxMultiSamples", 1, "bordi levigati"), At("UseVsync", "False", "V-Sync") } });
                else if (game == "steam:730")
                    foreach (var f in Steam(@"730\local\cfg\cs2_video.txt")) l.Add(new GameFile { File_ = f, Title = "Counter-Strike 2", Shape = Valve, Busy = "cs2", Info = "Bordi levigati con CMAA2, che costa pochissimo, e ombre, particelle e ombre morbide al minimo. Le ombre dei giocatori restano: servono a vederli arrivare.",
                        Wants = new[] { Top("setting.msaa_samples", 0, "bordi levigati MSAA (usa CMAA2)"), Top("setting.videocfg_shadow_quality", 1, "ombre"), Top("setting.videocfg_particle_detail", 0, "particelle"), Top("setting.videocfg_ao_detail", 0, "ombre morbide"), Top("setting.shaderquality", 0, "materiali"), At("setting.mat_vsync", "0", "V-Sync") } });
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            try
            {
                if (game == "steam:271590" || game == "steam:3240220" || game.IndexOf("grand theft auto v", StringComparison.OrdinalIgnoreCase) >= 0)
                    foreach (var sub in new[] { "GTA V", "GTAV Enhanced" }) if ((sub == "GTA V") == (game != "steam:3240220" && game != "rockstar:grand theft auto v enhanced")) l.Add(new GameFile { File_ = Path.Combine(Documents, "Rockstar Games", sub, "settings.xml"), Title = "GTA V", Shape = Value, Busy = "", Info = "Sono le voci del menu Grafica di GTA V.", Wants = new[] { Top("GrassQuality", 0, "erba"), Top("MSAA", 0, "bordi levigati (MSAA)"), Top("MaxLodScale", 0, "distanza estesa"), Most("CityDensity", 0.3, "folla e traffico"), Top("ShadowQuality", 1, "ombre"), Top("ReflectionQuality", 1, "riflessi"), Top("PostFX", 1, "effetti"), At("VSync", "0", "V-Sync") } });
                if (l.Count == 0 && (game.StartsWith("steam:") || game.StartsWith("epic:") || game.StartsWith("mio:") || Regex.IsMatch(game, "^(xbox|ubisoft|ea|battlenet|gog):"))) l.AddRange(Unreal(Game.All().FirstOrDefault(x => x.Id == game)).ToList());
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (var g in l) { g.Id = "gioco|" + game + "|" + Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(g.File_))) + "|" + Path.GetFileName(Path.GetDirectoryName(g.File_)) + "|" + (uint)Hash(g.File_); Mend(g); }
            return l.Where(g => File.Exists(g.File_)).ToList();
        }
        static int Hash(string s) { unchecked { int h = 23; foreach (char c in s.ToLowerInvariant()) h = h * 31 + c; return h; } }
        static IEnumerable<string> Steam(string tail)
        {
            var root = Convert.ToString(Reg.Get("HKCU", @"Software\Valve\Steam", "SteamPath")).Replace('/', '\\'); var users = Path.Combine(root, "userdata"); if (root.Length == 0 || !Directory.Exists(users)) return new string[0];
            return Directory.GetDirectories(users).Select(d => Path.Combine(d, tail)).Where(File.Exists).ToList();
        }
        public static Mod Find(string id) { var p = id.Split('|'); var f = p.Length < 3 ? null : For(p[1]).FirstOrDefault(g => g.Id == id); return f == null ? null : f.AsMod(); }

        // Il pezzo del file dove cercare: tutto, oppure solo la sua sezione tra parentesi quadre.
        void Range(string t, out int from, out int to)
        {
            from = 0; to = t.Length; if (Section == null) return; var m = Regex.Match(t, @"(?m)^\[" + Regex.Escape(Section) + @"\]\s*$"); if (!m.Success) { to = 0; return; }
            from = m.Index + m.Length; var n = Regex.Match(t.Substring(from), @"(?m)^\["); if (n.Success) to = from + n.Index;
        }
        string Text() { return Bytes.GetString(File.ReadAllBytes(File_)); }
        Match Spot(string t, string key) { int a, b; Range(t, out a, out b); if (b <= a) return null; var m = new Regex(Shape.Replace("KEY", Regex.Escape(key))).Matches(t).Cast<Match>().Where(x => x.Index >= a && x.Index < b).ToList(); return m.Count == 1 ? m[0] : null; }
        string Read(string key) { var m = Spot(Text(), key); return m == null ? null : m.Groups[2].Value.TrimEnd(); }
        static readonly Regex Safe = new Regex(@"^[\w\.\-]{1,24}$|^""[\w\.\-]{1,24}""$");
        void Write(string key, object v)
        {
            var s = v as string; if (s == null || !Safe.IsMatch(s)) throw new Friendly("Valore non previsto nelle impostazioni di " + Title + "."); var t = Text(); var m = Spot(t, key); if (m == null) throw new Friendly("Il file delle impostazioni di " + Title + " non è come me lo aspetto: non lo tocco.");
            var g = m.Groups[2]; Store.WriteSafely(File_, Bytes.GetBytes(t.Substring(0, g.Index) + s + t.Substring(g.Index + g.Length)));
        }
        static bool Num(object v, out double d) { return double.TryParse(v as string, NumberStyles.Float, CultureInfo.InvariantCulture, out d); }
        static bool Good(Want w, object v)
        {
            double d; if (v == null) return false; if (!double.IsNaN(w.Max)) return Num(v, out d) && d <= w.Max + 0.0001; if (!double.IsNaN(w.Min)) return Num(v, out d) && d >= w.Min; return string.Equals(((string)v).Trim((char)34), w.Text.Trim((char)34), StringComparison.OrdinalIgnoreCase); // Minecraft vecchio scrive le nuvole senza virgolette
        }
        static bool Alike(object a, object b) { double x, y; return Num(a, out x) && Num(b, out y) ? Math.Abs(x - y) < 0.0001 : string.Equals(a as string, b as string, StringComparison.OrdinalIgnoreCase); }
        public bool Open { get { return Game.PidsOf(Busy).Count > 0 || Busy == "minecraft" && Game.PidsOf("java").Count > 0; } } // con certe mod la finestra non si chiama Minecraft: ogni finestra di Java vale
        // Le voci che pesano piu del necessario, con il nome che capisce una persona.
        public List<string> Heavy() { return Wants.Where(w => { var v = Read(w.Key); return v != null && Safe.IsMatch(v) && !Good(w, v); }).Select(w => w.Name).ToList(); }
        // Le stesse voci, con il valore di adesso e quello nuovo: "distanza di visione da 32 a 12".
        public string Changes()
        {
            return string.Join(", ", Wants.Select(w => new { W = w, Now = Read(w.Key) }).Where(x => x.Now != null && Safe.IsMatch(x.Now) && !Good(x.W, x.Now)).Select(x => { double d; string to = x.W.Text.EndsWith(".0") ? x.W.Text.Substring(0, x.W.Text.Length - 2) : x.W.Text; return Num(x.Now, out d) ? x.W.Name + " da " + d.ToString("0.##", CultureInfo.GetCultureInfo("it-IT")) + " a " + to : x.W.Name + " via"; }).ToArray());
        }
        // Le voci viste da una persona. best = come sarebbero con il livello scelto.
        public List<Tune> Tunes() { return Wants.Select(w => new { W = w, Now = Read(w.Key) }).Where(x => x.Now != null && Safe.IsMatch(x.Now)).Select(x => Tune.Of(x.W.Key, x.W.Name, x.Now.Trim((char)34), Good(x.W, x.Now) ? x.Now.Trim((char)34) : x.W.Text.Trim((char)34), Good(x.W, x.Now))).ToList(); }
        // Lo stesso file con altri obiettivi. Solo Minecraft ha tre livelli: gli altri file si possono solo consigliare, o hanno due voci fisse.
        public GameFile At(string level)
        {
            if (Busy != "minecraft" || level == "fps") return this; bool nice = level == "bello"; Func<string, string, string, Want> v = (k, t, n) => At(k, t, n);
            return new GameFile { Id = Id, File_ = File_, Title = Title, Section = Section, Shape = Shape, Busy = Busy, Info = Info, Wants = new[] { v("renderDistance", nice ? "24" : "16", "distanza di visione"), v("simulationDistance", nice ? "12" : "10", "distanza di simulazione"), At("enableVsync", "false", "V-Sync"), v("entityShadows", nice ? "true" : "false", "ombre dei mob"), v("renderClouds", nice ? "\"true\"" : "\"fast\"", "nuvole"), v("biomeBlendRadius", nice ? "3" : "2", "sfumatura dei biomi"), v("entityDistanceScaling", nice ? "1.25" : "1.0", "distanza dei mob") } };
        }
        // I giochi fatti con Unreal scrivono tutti le stesse voci nello stesso posto: si leggono e basta.
        static IEnumerable<GameFile> Unreal(Game g)
        {
            if (g == null || g.IsRiot || string.IsNullOrEmpty(g.Folder) || !Directory.Exists(g.Folder)) yield break;
            foreach (var d in Directory.GetDirectories(g.Folder).Take(60).Where(d => Directory.Exists(Path.Combine(d, @"Binaries\Win64")) && !Path.GetFileName(d).Equals("Engine", StringComparison.OrdinalIgnoreCase)).Take(4))
                foreach (var sub in new[] { "WindowsClient", "Windows", "WindowsNoEditor" })
                {
                    var f = Path.Combine(Local, Path.GetFileName(d), "Saved", "Config", sub, "GameUserSettings.ini"); if (!File.Exists(f)) continue;
                    yield return new GameFile { File_ = f, Title = g.Title, Shape = Ini, Busy = "", Info = "Sono le voci comuni dei giochi Unreal.", Wants = new[] { At("bUseVSync", "False", "V-Sync"), Top("sg.ShadowQuality", 1, "ombre"), Top("sg.GlobalIlluminationQuality", 1, "illuminazione"), Top("sg.ReflectionQuality", 1, "riflessi"), Top("sg.EffectsQuality", 1, "effetti"), Top("sg.PostProcessQuality", 1, "ritocchi dell\u0027immagine"), Top("sg.FoliageQuality", 1, "vegetazione"), Top("sg.ViewDistanceQuality", 1, "distanza visiva"), Top("sg.ShadingQuality", 1, "materiali"), Top("sg.TextureQuality", 2, "texture") } }; yield break;
                }
        }
        // Fino alla 4.3 OkCapo spegneva questa voce di FiveM, ed era un errore: a chi l'ha avuta spenta da noi si propone di riaccenderla, e l'annullo resta possibile.
        internal static void Mend(GameFile g) { if (g.Busy == "fivem" && g.Shape == Client && Store.Find(g.Id, "nui_useInProcessGpu") != null) g.Wants = g.Wants.Concat(new[] { At("nui_useInProcessGpu", "true", "schermate dentro il gioco") }).ToArray(); }
        public Mod AsMod()
        {
            if (!Writes) return null; var slots = new List<Slot>();
            foreach (var x in Wants)
            {
                var w = x; var now = Read(w.Key); if (now == null || !Safe.IsMatch(now)) continue; string on = w.Text; if (!double.IsNaN(w.Max) && now.IndexOf('.') < 0 && on.EndsWith(".0")) on = on.Substring(0, on.Length - 2); if (now.IndexOf((char)34) < 0) on = on.Trim((char)34); // come le scrive quel gioco
                slots.Add(new Slot { Id = w.Key, On = on, Off = now, Get = () => Read(w.Key), Put = v => Write(w.Key, v), Is = v => Good(w, v), Like = Alike });
            }
            if (slots.Count == 0) return null;
            return new Mod { Id = Id, Group = "Giochi", Title = "Impostazioni di " + Title + " per avere più FPS", Info = Info, Slots = slots.ToArray(), Before = () => { if (Open) throw new Friendly("Prima chiudi " + Title + ": mentre è aperto riscrive le sue impostazioni."); if ((File.GetAttributes(File_) & FileAttributes.ReadOnly) != 0) throw new Friendly("Il file delle impostazioni di " + Title + " è bloccato in sola lettura: l'hai deciso tu o un altro programma, quindi non lo tocco."); } };
        }

        // Quello che si cambia a mano dal menu del gioco, dal piu utile al meno utile.
        public static string[] Menu(string game)
        {
            switch (game)
            {
                case "riot:valorant": return new[] { "Impostazioni, Video, Grafica: qualità di materiali, texture, dettagli e interfaccia su Basso.", "V-Sync spento, antialiasing spento o MSAA 2x, rendering multithread acceso.", "NVIDIA Reflex su “Attivato + Boost”, se c'è." };
                case "riot:league_of_legends": return new[] { "Impostazioni, Video: ombre spente, effetti e ambiente su Basso.", "Antialiasing e “Attendi sincronia verticale” spenti.", "Limite di FPS uguale o sopra quello del tuo schermo." };
                case "steam:1938090": return new[] { "Grafica, Qualità: ombre, filtro delle ombre, terreno e dettagli su Basso.", "Upscaling (DLSS o FSR) su Qualità. Generazione dei fotogrammi spenta nel competitivo.", "NVIDIA Reflex acceso. V-Sync spento." };
                case "steam:252950": case "epic:Sugar": return new[] { "Impostazioni, Video: qualità del rendering su Alte prestazioni, dettagli del mondo e delle particelle su Prestazioni.", "V-Sync spento e fotogrammi al secondo su Illimitati, o quanto il tuo schermo." };
                case "steam:730": return new[] { "Impostazioni, Video, Avanzate: antialiasing CMAA2 invece di MSAA, ombre globali su Basso o Medio, particelle e ombre morbide al minimo.", "Lascia le ombre dinamiche su Tutte: servono a vedere arrivare i nemici e costano pochissimo.", "NVIDIA Reflex attivato, V-Sync spento." };
                case "steam:271590": case "steam:3240220": case "rockstar:grand theft auto v": case "rockstar:grand theft auto v enhanced": case "fivem": return new[] { "Impostazioni, Grafica: per prima abbassa l'erba, poi MSAA su No, poi la distanza estesa a zero. Sono le tre voci che pesano di più.", "Nei server pieni a frenare è spesso il processore: abbassa densità e varietà della popolazione." };
                case "roblox": return new[] { "Nelle impostazioni del gioco alza “Frequenza fotogrammi massima” fino al numero del tuo schermo.", "Nel gioco premi Esc, Impostazioni, Modalità grafica: Manuale, poi qualità tra 3 e 5. È la voce che pesa di più." };
                case "minecraft": case "minecraft:prism": return new[] { "Sodium è una mod gratuita che da sola può aumentare molto gli FPS. Va presa per la tua versione esatta solo da modrinth.com." };
                case "epic:Fortnite": return new[] { "Impostazioni, Video: risoluzione 3D al 100% e, se la scheda video è piena, scendi verso 80.", "NVIDIA Reflex su “Attivato + Boost”." };
            }
            return null;
        }
    }
}
