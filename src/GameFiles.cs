using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace OkCapoApp
{
    // Il gioco e aperto, o ha appena finito di salvare: non e un errore, basta riprovare dopo.
    public class Soon : Friendly { public Soon(string message) : base(message) { } }
    // Windows non ha lasciato scrivere: disco pieno, file occupato, cartella protetta. Puo passare da solo.
    public class Stuck : Friendly
    {
        public Stuck(string message) : base(message) { }
        public static void Watch(string title, Action work)
        {
            try { work(); } catch (IOException e) { throw Of(title, e); } catch (UnauthorizedAccessException e) { throw Of(title, e); }
        }
        static Stuck Of(string title, Exception e) { Store.Log("Impostazioni di " + title + " non salvate: " + e.GetType().Name); return new Stuck("Non sono riuscito a salvare le impostazioni di " + title + ": un altro programma sta usando il file, il disco è pieno, oppure Windows protegge quella cartella."); }
    }

    // Le impostazioni dei giochi che stanno in un file di testo e si trovano anche nel menu del gioco.
    // Tre modi, da un elenco chiuso: "scrive" (basta Applica), "chiede" (serve un si della persona, gioco per gioco), "consiglia" (si legge e basta).
    // Si scrivono solo voci che nel file ci sono gia, con valori che il menu sa produrre, annotate una per una per poterle rimettere. Risoluzione, formato e scale interne non si leggono e non si scrivono mai.
    public class GameFile
    {
        public string Id, Of, Title, File_, Section, Shape, Busy, Info, Twice, Book; public Want[] Wants; // Of = il gioco; Twice = una voce che nel file compare due volte: si legge la prima; Book = da quale tabella prendere le parole
        internal Want[] Full; internal Func<string, string, Want, bool> Choice; internal Func<string, string> Source; internal bool Json; // Full = tutte le voci, anche quelle che a questo livello non servono; Choice = quali servono; Source = si legge da un altro posto, non da un file
        // Una voce. Text = il valore per avere piu FPS; Mid e Nice = quelli della via di mezzo e della grafica bella, vuoti se la voce non cambia mai.
        public class Want
        {
            public string Key, Text, Name, Mid, Nice, Shape, Auto, Word; public double Min = double.NaN; public int Way; // Way: -1 = va bene anche piu basso, 1 = va bene anche piu alto, 0 = proprio quello. Auto = il valore che vuol dire "decide il gioco"
            public bool Back, Loose, Twin, Follow, Quiet, Once; public Want[] With = new Want[0]; public string[] Words; // Back = numeri al contrario; Loose = i numeri non si traducono in parole; With = chiavi legate: o tutte o nessuna; Twin = copia di un'altra chiave, si scrive e non si mostra; Follow = si mette solo se cambia qualcos'altro; Quiet = torna com'era senza dirlo; Once = serve solo per avere piu FPS
            internal IEnumerable<Want> All { get { return new[] { this }.Concat(With); } }
            internal Want Copy() { return (Want)MemberwiseClone(); }
        }

        // ---- chi puo scrivere ---------------------------------------------------------------------
        static readonly string[] Ours = { "fivem", "minecraft", "minecraft:prism" }, Asked = { "steam:252950", "epic:Sugar", "epic:Fortnite", "steam:1326470" };
        // PROVATI DAL VIVO: scritto, aperto il gioco, guardato il menu, chiuso, riletto. Dopo la prova vera basta mettere qui il nome preso da Asked, e quel gioco si accende anche per gli amici.
        static readonly string[] Proven = { };
#if MIA
        internal static bool Trial = true; // la versione dell'autore: serve a fare le prove dal vivo
#else
        internal static bool Trial = false;
#endif
        public static string WayOf(string game) { return Ours.Contains(game) ? "scrive" : Asked.Contains(game) && (Trial || Proven.Contains(game)) ? "chiede" : "consiglia"; }
        internal static bool Waits(string game) { return Asked.Contains(game) && WayOf(game) == "consiglia"; } // lo faremo noi, ma prima va provato
        // Sappiamo dove tiene le impostazioni: se il file non c'e, il gioco non e mai stato aperto.
        internal static bool Readable(string game) { return Ours.Contains(game) || Asked.Contains(game) || game == "roblox" || game == "steam:730" || game == "steam:271590" || Recipe.NewGta(game, null) || Regex.IsMatch(game, @"^rockstar:grand theft auto v$"); }
        // La risposta della persona per questo gioco: "si", "no", oppure vuoto se non gliel'abbiamo ancora chiesto.
        public static string Consent(string game) { return Store.Pref("imposto-io|" + game, ""); }
        public static void SetConsent(string game, bool yes) { Store.SetPref("imposto-io|" + game, yes ? "si" : "no"); }
        bool Asks { get { return Of != null && Asked.Contains(Of); } }
        public bool Writes { get { if (Source != null) return false; if (Of == null) return Busy == "minecraft" || Busy == "fivem"; string w = WayOf(Of); return w == "scrive" || w == "chiede" && Consent(Of) == "si" && !Clouded(); } }

        static readonly Encoding Bytes = Encoding.GetEncoding(28591); // un byte = un carattere: il resto del file resta identico
        // Tre livelli diversi, oppure lo stesso valore in tutti e tre.
        static Want S(string key, string fps, string mid, string nice, string name, params Want[] with) { return new Want { Key = key, Text = fps, Mid = mid, Nice = nice, Name = name, Way = -1, With = with }; }
        static Want At(string key, string text, string name) { return new Want { Key = key, Text = text, Name = name }; }
        internal const string Client = @"(?m)^(seta? ""KEY"" "")([^""\r\n]*)("")", Ini = @"(?m)^(KEY=)([^\r\n]*)()", Options = @"(?m)^(KEY:)([^\r\n]*)()", Valve = @"(?m)^(\s*""KEY""\s+"")([^""\r\n]*)("")", Value = @"(<KEY\s+value="")([^""]*)("")", Xml = @"(<int name=""KEY"">)([^<]*)(</int>)", Token = @"(<token name=""KEY"">)([^<]*)(</token>)";
        internal const string Word = @"(""Name"":\s*""KEY"",\s*""SettingType"":\s*3,\s*""StringValue"":\s*"")([^""\r\n]*)("")", Flag = @"(""BoolValue"":\s*)(true|false)(,\s*""Name"":\s*""KEY"")"; // Sons Of The Forest: nelle voci acceso/spento il valore sta prima del nome

        internal static string Away; internal static Func<string, Game> Owner; // solo per le prove: una cartella finta al posto di quelle della persona, e un gioco finto
        static string Roaming { get { return Away != null ? Path.Combine(Away, "Roaming") : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        static string Local { get { return Away != null ? Path.Combine(Away, "Local") : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static string Documents { get { return Away != null ? Path.Combine(Away, "Documenti") : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } }

        // ---- la scheda video: qualche voce ha senso solo se la scheda ce la fa
        internal static Func<Card> Board = () => { var all = Gpu.Cards(); return all.FirstOrDefault(x => !x.Integrated) ?? all.FirstOrDefault(); };
        static Card board; static int boardAt; static bool boardSeen;
        static Card Card_ { get { if (!boardSeen || unchecked((uint)(Environment.TickCount - boardAt)) > 600000) { try { board = Board(); } catch (Exception) { board = null; } boardAt = Environment.TickCount; boardSeen = true; } return board; } }
        internal static void Forget() { boardSeen = false; met = null; }
        static string CardName { get { var c = Card_; return c == null ? "" : c.Name ?? ""; } }
        internal static bool Rays(string card) { return Regex.IsMatch(card ?? "", @"\bRTX\b|\bRX\s*(6|7|9)\d{3}\b|\bArc\b", RegexOptions.IgnoreCase); } // fa i riflessi veri da sola
        static long Memory { get { var c = Card_; return c == null ? 0 : c.Memory; } }
        static bool Roomy { get { return Memory >= 7L << 30; } } // 8 GB: Windows ne conta sempre un po meno

        public static List<GameFile> For(string game)
        {
            var l = new List<GameFile>(); game = game ?? "";
            try
            {
                if (game == "minecraft" || game == "minecraft:prism")
                {
                    var files = new List<string[]>(); if (game == "minecraft") files.Add(new[] { Path.Combine(Roaming, @".minecraft\options.txt"), "Minecraft" }); var prism = Path.Combine(Roaming, @"PrismLauncher\instances");
                    if (game != "minecraft" && Directory.Exists(prism)) foreach (var d in Directory.GetDirectories(prism).OrderByDescending(Directory.GetLastWriteTimeUtc).Take(6)) foreach (var sub in new[] { "minecraft", ".minecraft" }) files.Add(new[] { Path.Combine(d, sub, "options.txt"), "Minecraft " + Path.GetFileName(d) });
                    foreach (var f in files) l.Add(new GameFile { File_ = f[0], Title = f[1], Shape = Options, Busy = "minecraft", Book = "minecraft", Wants = Craft(), Info = "In Minecraft pesa soprattutto la visibilità: a 32 il gioco disegna quasi sette volte più mondo che a 12. Vedrai meno lontano, ma sarà molto più fluido." });
                }
                else if (game == "fivem")
                    l.Add(new GameFile { File_ = Path.Combine(Roaming, @"CitizenFX\fivem.cfg"), Title = "FiveM", Shape = Client, Busy = "fivem", Book = "fivem", Info = "È una voce di FiveM che quasi nessuno conosce: se è spenta mette un tetto fisso di circa 188 FPS e può dare scatti.",
                        Wants = new[] { At("game_useSynchronousAudio", "true", "tetto di 188 FPS") } }); // nui_useInProcessGpu non si tocca: dal 27/08/2024 FiveM la tiene accesa di partenza (commit d22616a). Vedi Mend.
                else if (game == "roblox")
                {
                    var f = Blocks(Path.Combine(Local, "Roblox")); if (f != null) { int hz = 60; try { hz = Displays.All().Max(s => s.Hz); } catch (Friendly) { } l.Add(Roblox(f, hz)); }
                }
                else if (game == "epic:Fortnite") l.Add(Fort());
                else if (game == "steam:252950" || game == "epic:Sugar") l.Add(Rocket());
                else if (game == "steam:1326470") l.Add(Sons());
                else if (game == "steam:730")
                    foreach (var f in Steam(@"730\local\cfg\cs2_video.txt")) l.Add(Strike(f));
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            try
            {
                if (game == "steam:271590" || Recipe.NewGta(game, null) || Regex.IsMatch(game, @"grand theft auto v\b", RegexOptions.IgnoreCase)) l.Add(Gta(Path.Combine(Documents, "Rockstar Games"), Recipe.NewGta(game, null)));
                if (l.Count == 0 && (game.StartsWith("steam:") || game.StartsWith("epic:") || game.StartsWith("mio:") || Regex.IsMatch(game, "^(xbox|ubisoft|ea|battlenet|gog):")))
                {
                    var g = Known(game); if (g != null && Regex.IsMatch(g.Title ?? "", "^fall guys", RegexOptions.IgnoreCase)) l.Add(Guys()); else l.AddRange(Unreal(g).ToList());
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (var g in l) { g.Of = game; g.Id = g.File_ == null ? "gioco|" + game + "|registro" : "gioco|" + game + "|" + Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(g.File_))) + "|" + Path.GetFileName(Path.GetDirectoryName(g.File_)) + "|" + (uint)Hash(g.File_); Mend(g); }
            return l.Where(g => g.Source != null || File.Exists(g.File_)).Select(g => g.At("fps")).ToList();
        }
        static Game Known(string id) { return Owner != null ? Owner(id) : Game.Recent().FirstOrDefault(x => x.Id == id); }
        // Per sapere se e aperto, e come si chiama, basta averlo trovato una volta: mentre si aspetta che si chiuda, l'elenco di tutti i giochi si rifa ogni cinque minuti e non ogni dieci secondi.
        class Met { public string Id; public Game Game; public Func<string, Game> By; public int At; }
        static volatile Met met;
        internal static Game Same_(string id) { var m = met; if (m != null && m.Id == id && m.By == Owner && unchecked((uint)(Environment.TickCount - m.At)) < (m.Game == null ? 60000 : 300000)) return m.Game; m = new Met { Id = id, Game = Known(id), By = Owner, At = Environment.TickCount }; met = m; return m.Game; }

        // ---- le tabelle, gioco per gioco: solo voci che nel menu ci sono, con i valori che il menu scrive -------------
        internal static Want[] Craft()
        {
            return new[] { S("renderDistance", "12", "16", "24", "visibilità"), S("simulationDistance", "8", "10", "12", "simulazione"), At("enableVsync", "false", "sincronismo verticale"), S("entityShadows", "false", "false", "true", "ombre delle entità"), S("renderClouds", "\"false\"", "\"fast\"", "\"true\"", "nuvole"), S("biomeBlendRadius", "2", "2", "3", "sfumatura tra biomi"), S("entityDistanceScaling", "1.0", "1.0", "1.25", "distanza delle entità"), new Want { Key = "graphicsPreset", Text = "\"custom\"", Name = "configurazione", Follow = true } };
        }
        static string Blocks(string dir) { return !Directory.Exists(dir) ? null : Directory.GetFiles(dir, "GlobalBasicSettings_*.xml").Where(x => Regex.IsMatch(Path.GetFileName(x), @"^GlobalBasicSettings_\d+\.xml$")).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault(); }
        // La qualita del menu e SavedQualityLevel, da 1 a 10: GraphicsQualityLevel e un'altra scala e non si usa.
        internal static GameFile Roblox(string file, int hz)
        {
            int want = new[] { 60, 75, 120, 144, 165, 240 }.FirstOrDefault(x => x >= hz - 1); if (want == 0) want = 240; var q = S("SavedQualityLevel", "3", "6", "10", "qualità grafica"); q.Shape = Token; q.Auto = "0";
            return new GameFile { File_ = file, Title = "Roblox", Shape = Xml, Busy = "roblox", Book = "roblox", Info = "Sono le voci delle impostazioni di Roblox.", Wants = new[] { q, new Want { Key = "FramerateCap", Text = want.ToString(CultureInfo.InvariantCulture), Min = hz - 1, Name = "frequenza fotogrammi massima" } } };
        }
        internal const string Mode = "PreferredFeatureLevel", ModeName = "modalità di rendering (Rendering Mode)";
        // In modalità Prestazioni ombre, luci, riflessi, effetti e Nanite non si possono cambiare: li non si nominano. Vegetazione e materiali stanno solo nel file.
        internal static GameFile Fort()
        {
            string high = Rays(CardName) ? "2" : "1"; Func<string, string, Want> twin = (k, nice) => { var w = S(k, "0", "1", nice, ""); w.Twin = true; return w; };
            return new GameFile
            {
                File_ = Path.Combine(Local, @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini"), Title = "Fortnite", Shape = Ini, Busy = "fortnite", Book = "fortnite", Info = "Sono le voci del menu Video di Fortnite.",
                Wants = new[]
                {
                    S(Mode, "es31", "", "sm6", ModeName), S("MeshQuality", "0", "2", "2", "mesh (Meshes)"), S("sg.ViewDistanceQuality", "0", "1", "2", "distanza visiva (View Distance)"), S("sg.TextureQuality", "0", "1", "2", "texture (Textures)"),
                    S("sg.ShadowQuality", "0", "1", "2", "ombre (Shadows)"), S("sg.GlobalIlluminationQuality", "0", "1", high, "illuminazione globale (Global Illumination)", twin("DesiredGlobalIlluminationQuality", high), twin("PreNaniteGlobalIlluminationQuality", high == "1" ? "1" : null)), S("sg.ReflectionQuality", "0", "1", high, "riflessi (Reflections)", twin("DesiredReflectionQuality", high), twin("PreNaniteReflectionQuality", high == "1" ? "1" : null)),
                    S("sg.EffectsQuality", "0", "1", "2", "effetti (Effects)"), S("sg.PostProcessQuality", "0", "1", "2", "post-elaborazione (Post Processing)"), S("bUseNanite", "False", "False", "True", "Nanite"), At("bUseVSync", "False", "V-Sync")
                },
                Choice = (level, mode, w) => w.Key == "bUseVSync" || w.Key == "sg.ViewDistanceQuality" || w.Key == "sg.TextureQuality" || (w.Key == Mode ? level != "medio" : w.Key == "MeshQuality" ? level == "fps" || level == "medio" && mode == "es31" : level == "bello" || level == "medio" && mode != "es31")
            };
        }
        // Nebbia, distorsione e MaxMultiSamples stanno nel file ma nel menu Video non ci sono. Il dettaglio del mondo sono tre chiavi insieme.
        internal static GameFile Rocket()
        {
            var part = S("ParticleLODBias", "1", "0", "0", "dettaglio effetti"); part.Back = true;
            return new GameFile { File_ = Path.Combine(Documents, @"My Games\Rocket League\TAGame\Config\TASystemSettings.ini"), Title = "Rocket League", Section = "SystemSettings", Shape = Ini, Busy = "rocketleague", Book = "rocket", Info = "Sono le voci del menu Video di Rocket League.",
                Wants = new[] { S("DetailMode", "0", "1", "2", "dettaglio del mondo", S("StaticDecals", "False", "True", "True", ""), S("DecalCullDistanceScale", "0.500000", "0.500000", "1.000000", "")), part, S("DynamicShadows", "False", "True", "True", "ombre dinamiche (Dynamic Shadows)"), S("bAllowHighQualityMaterials", "False", "False", "True", "High Quality Shaders"), S("AmbientOcclusion", "False", "False", "True", "occlusione ambientale (Ambient Occlusion)"),
                    S("Bloom", "False", "False", "True", "Bloom"), S("bAllowLightShafts", "False", "False", "True", "raggi di luce (Light Shafts)"), S("LensFlares", "False", "False", "True", "riflessi dell'obiettivo (Lens Flares)"), S("DepthOfField", "False", "False", "False", "profondità di campo (Depth of Field)"), S("MotionBlur", "False", "False", "False", "sfocatura di movimento (Motion Blur)"), At("UseVsync", "False", "sincronizzazione verticale (Vertical Sync)") } };
        }
        // Le maiuscole contano: ombre, distanza e occlusione si scrivono "Low", nebbia, nuvole, acqua ed erba "LOW".
        internal static GameFile Sons()
        {
            Func<string, string, string, string, string, Want> flag = (k, a, b, c, n) => { var w = S("Graphics." + k, a, b, c, n); w.Shape = Flag; return w; }; Func<string, string, string, string, string, Want> word = (k, a, b, c, n) => S("Graphics." + k, a, b, c, n);
            return new GameFile { File_ = Path.Combine(Path.GetDirectoryName(Local) ?? "", @"LocalLow\Endnight\SonsOfTheForest\SonsGameSettings.cfg"), Title = "Sons Of The Forest", Shape = Word, Busy = "", Book = "sons", Json = true, Info = "Sono le voci del menu Grafica di Sons Of The Forest.",
                Wants = new[] { word("ShadowQuality", "Low", "Medium", "High", "qualità ombre"), word("DrawDistance", "Low", "Medium", "High", "distanza di rendering"), word("AmbientOcclusionQuality", "Off", "Low", "High", "occlusione ambientale"), word("FogQuality", "LOW", "LOW", "HIGH", "qualità nebbia"), word("CloudType", "LOW", "LOW", "HIGH", "nuvole"), word("GrassQuality", "LOW", "MEDIUM", "HIGH", "erba"), word("WaterQuality", "LOW", "LOW", "HIGH", "acqua"),
                    flag("ScreenSpaceReflection", "false", "true", "true", "riflesso spazio dello schermo"), flag("ContactShadows", "false", "false", "true", "ombre di contatto"), flag("MicroShadowing", "false", "true", "true", "micro-ombreggiature"), word("TerrainParallaxDistance", "LOW", "MEDIUM", "HIGH", "distanza parallasse"), word("BillboardQuality", "LOW", "MEDIUM", "HIGH", "qualità oggetti pannello"), word("TextureResolution", "HALF", "HALF", "FULL", "texture"), new Want { Key = "Graphics.QualityPreset", Text = "Custom", Name = "preset", Follow = true } } };
        }
        // I numeri di questo file non li abbiamo potuti confrontare con il menu: si dice solo se una voce e al minimo o piu alta, e solo per avere piu FPS.
        internal static GameFile Strike(string file)
        {
            Func<string, string, string, Want> low = (k, word, n) => new Want { Key = k, Text = "0", Word = word, Name = n, Way = -1, Loose = true, Once = true };
            return new GameFile { File_ = file, Title = "Counter-Strike 2", Shape = Valve, Busy = "cs2", Book = "cs2", Info = "Sono le voci del menu Video avanzato di Counter-Strike 2.", Wants = new[] { low("setting.msaa_samples", "CMAA2", "Multisampling Anti-Aliasing Mode"), low("setting.videocfg_shadow_quality", "Low", "Global Shadow Quality"), low("setting.videocfg_particle_detail", "Low", "Particle Detail"), low("setting.videocfg_ao_detail", "Disabled", "Ambient Occlusion"), low("setting.shaderquality", "Low", "Shader Detail"), At("setting.mat_vsync", "0", "V-Sync") } };
        }
        // GTA V normale ed Enhanced hanno due cartelle e voci diverse. Nella Enhanced MSAA non c'e e c'e il ray tracing, e i numeri non li abbiamo potuti confrontare con il menu. Si legge e basta.
        internal static GameFile Gta(string home, bool enhanced)
        {
            const string far = "distanza estesa (Extended Distance Scaling)", crowd = "densità popolazione (Population Density)", mix = "varietà popolazione (Population Variety)", shade = "ombre (Shadow Quality)", mirror = "riflessi (Reflection Quality)", grass = "erba (Grass Quality)", fx = "effetti (Post FX)", longer = "ombre lunghe (Long Shadows)"; string ray = Rays(CardName) ? "true" : "false", all = Regex.IsMatch(CardName, @"RTX\s*[45]0[89]0", RegexOptions.IgnoreCase) ? "true" : "false";
            Func<string, int, string, Want> loose = (k, first, n) => { var w = S(k, first.ToString(CultureInfo.InvariantCulture), (first + 1).ToString(CultureInfo.InvariantCulture), (first + 2).ToString(CultureInfo.InvariantCulture), n); w.Loose = true; w.Words = new[] { "Normale", "Alta", "Molto alta" }; w.Word = w.Words[0]; return w; };
            var wants = enhanced
                ? new[] { S("RTShadows_Enabled", "false", "false", ray, "ombre in ray tracing"), S("RTReflection_Enabled", "false", "false", ray, "riflessi in ray tracing"), S("RTAmbientOcclusion_Enabled", "false", "false", ray, "Ambient Occlusion in ray tracing"), S("RTIndirectDiffuse_Enabled", "false", "false", all, "luce indiretta in ray tracing"), At("MaxLodScale", "0", far), loose("GrassQuality", 0, grass), S("CityDensity", "0", "0.5", "1", crowd), loose("ShadowQuality", 1, shade), loose("ReflectionQuality", 0, mirror), loose("PostFX", 0, fx), S("Shadow_LongShadows", "false", "false", "true", longer), At("VSync", "0", "V-Sync") }
                : new[] { At("MaxLodScale", "0", far), At("MSAA", "0", "MSAA"), At("ReflectionMSAA", "0", "MSAA dei riflessi (Reflection MSAA)"), At("TXAA_Enabled", "false", "TXAA"), S("GrassQuality", "0", "1", "2", grass), S("LodScale", "0", "0.5", "1", "distanza visiva (Distance Scaling)"), S("CityDensity", "0", "0.3", "0.7", crowd), S("PedVarietyMultiplier", "0", "0.3", "0.7", mix), S("VehicleVarietyMultiplier", "0", "0.3", "0.7", mix), S("ShadowQuality", "1", "2", "3", shade), S("ReflectionQuality", "0", "1", "2", mirror), S("SSAO", "0", "1", "2", "occlusione ambientale (Ambient Occlusion)"), S("ShaderQuality", "0", "1", "2", "shader (Shader Quality)"), S("ParticleQuality", "0", "1", "2", "particelle (Particles Quality)"), S("WaterQuality", "0", "1", "2", "acqua (Water Quality)"), S("TextureQuality", Memory >= 3L << 30 ? "1" : "0", "1", "2", "texture (Texture Quality)"), S("PostFX", "0", "1", "2", fx), S("Tessellation", "0", "0", "2", "tassellatura (Tessellation)"), S("AnisotropicFiltering", "8", "16", "16", "filtro anisotropico (Anisotropic Filtering)"), S("Shadow_SoftShadows", "0", "1", "3", "ombre morbide (Soft Shadows)"), S("Shadow_LongShadows", "false", "false", "true", longer), S("UltraShadows_Enabled", "false", "false", "false", "ombre ad alta definizione (High Res Shadows)"), S("DoF", "false", "false", "false", "profondità di campo (Depth of Field)"), At("FXAA_Enabled", "true", "FXAA"), At("VSync", "0", "V-Sync") };
            return new GameFile { File_ = Path.Combine(home, enhanced ? "GTAV Enhanced" : "GTA V", "settings.xml"), Title = enhanced ? "GTA V Enhanced" : "GTA V", Shape = Value, Busy = "", Book = "gta", Twice = enhanced ? "ReflectionQuality" : null, Info = "Sono le voci del menu Grafica di GTA V.", Wants = wants };
        }
        // Fall Guys tiene le sue impostazioni nel registro, come testo. Li dentro c'e anche altro: si leggono solo questi nomi.
        const string GuysKey = @"Software\Mediatonic\FallGuys_client";
        internal static GameFile Guys()
        {
            var wants = new[] { S("ShadowsQuality", "0", "1", "2", "dettaglio ombre (Shadow Detail)"), S("AmbientOcclusion", "0", "1", "2", "occlusione ambientale (Ambient Occlusion)"), S("ScreenSpaceReflections", "0", "1", "3", "riflessi (Reflections)"), S("Antialiasing", "1", "3", "4", "Antialiasing"), S("TextureQuality", "0", "1", "1", "dettaglio texture (Texture Detail)"), S("Bloom", "false", "false", "true", "Bloom"), S("DepthOfField", "false", "false", "true", "profondità di campo (Depth of Field)"), At("AnisotropicFiltering", "true", "filtro anisotropico (Anisotropic Filter)") };
            string[] names; try { names = Reg.Names("HKCU", GuysKey); } catch (Exception) { names = new string[0]; }
            return new GameFile { Title = "Fall Guys", Shape = Ini, Busy = "", Book = "guys", Info = "Sono le voci del menu Grafica di Fall Guys.", Wants = wants, Source = key => { if (wants.All(w => w.Key != key)) return null; var hit = names.Where(n => Regex.IsMatch(n, "^" + key + @"_h\d+$")).ToList(); if (hit.Count != 1) return null; try { var b = Reg.Get("HKCU", GuysKey, hit[0]) as byte[]; return b == null || b.Length > 64 ? null : Encoding.UTF8.GetString(b).TrimEnd((char)0); } catch (Exception) { return null; } } };
        }
        static int Hash(string s) { unchecked { int h = 23; foreach (char c in s.ToLowerInvariant()) h = h * 31 + c; return h; } }
        static IEnumerable<string> Steam(string tail)
        {
            return Shops.SteamHomes().Select(h => Path.Combine(h, "userdata")).Where(Directory.Exists).SelectMany(u => Directory.GetDirectories(u)).Select(d => Path.Combine(d, tail)).Where(File.Exists).ToList();
        }
        internal bool Cloudy { get { return Asks && Clouded(); } }
        // Le impostazioni passano anche da Steam Cloud? Allora le scritture si perderebbero o farebbero litigare due PC: si consiglia e basta.
        bool Clouded()
        {
            if (Of == null || !Of.StartsWith("steam:") || File_ == null) return false; string name = Path.GetFileName(File_); try { return Steam(Of.Substring(6) + @"\remotecache.vdf").Any(f => new FileInfo(f).Length < 4 << 20 && File.ReadAllText(f).IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0); } catch (IOException) { return true; } catch (UnauthorizedAccessException) { return true; }
        }
        // Per la Cronologia: la modifica di questo file, con tutte le voci che OkCapo ha annotato, anche quelle che al livello di adesso non si vedono.
        public static Mod Find(string id) { var p = id.Split('|'); var f = p.Length < 3 ? null : For(p[1]).FirstOrDefault(g => g.Id == id); return f == null ? null : f.Undo(); }

        // ---- leggere ----------------------------------------------------------------------------
        // Il pezzo del file dove cercare: tutto, oppure solo la sua sezione tra parentesi quadre.
        void Range(string t, out int from, out int to)
        {
            from = 0; to = t.Length; if (Section == null) return; var m = Regex.Match(t, @"(?m)^(?:\xEF\xBB\xBF)?\[" + Regex.Escape(Section) + @"\]\s*?$"); if (!m.Success) { to = 0; return; }
            from = m.Index + m.Length; var n = Regex.Match(t.Substring(from), @"(?m)^\["); if (n.Success) to = from + n.Index;
        }
        string Text() { return Source != null ? "" : Bytes.GetString(File.ReadAllBytes(File_)); }
        string Form(string key) { var w = (Full ?? Wants).SelectMany(x => x.All).FirstOrDefault(x => x.Key == key); return w == null || w.Shape == null ? Shape : w.Shape; }
        // La voce si usa solo se c'e una volta sola: due righe uguali vogliono dire che non sappiamo quale vale.
        Match Spot(string t, string key) { int a, b; Range(t, out a, out b); if (b <= a) return null; var m = new Regex(Form(key).Replace("KEY", Regex.Escape(key))).Matches(t).Cast<Match>().Where(x => x.Index >= a && x.Index < b).ToList(); return m.Count == 1 || m.Count > 1 && !Writes && key == Twice ? m[0] : null; }
        string Read(string t, string key) { if (Source != null) return Source(key); var m = Spot(t, key); if (m == null) return null; string v = m.Groups[2].Value.TrimEnd(); return Safe.IsMatch(v) ? v : null; }
        static readonly Regex Safe = new Regex(@"^[\w\.\-]{1,24}$|^""[\w\.\-]{1,24}""$");
        static bool Num(object v, out double d) { return double.TryParse(v as string, NumberStyles.Float, CultureInfo.InvariantCulture, out d); }
        // Dal piu leggero al piu pesante, anche quando il gioco scrive parole.
        static readonly Dictionary<string, double> Ladder = new Dictionary<string, double> { { "false", 0 }, { "off", 0 }, { "es31", 0 }, { "quarter", 1 }, { "fast", 1 }, { "low", 2 }, { "half", 2 }, { "true", 2 }, { "fancy", 2 }, { "on", 2 }, { "sm6", 2 }, { "medium", 3 }, { "high", 4 }, { "full", 4 }, { "ultra", 5 } };
        static double Rank(Want w, string v) { double d; if (v == null) return double.NaN; v = v.Trim('"').ToLowerInvariant(); if (v == w.Auto) return double.NaN; if (Num(v, out d)) return w.Back ? -d : d; return Ladder.TryGetValue(v, out d) ? d : double.NaN; }
        static bool Alike(object a, object b) { double x, y; string p = a as string, q = b as string; return Num(p, out x) && Num(q, out y) ? Math.Abs(x - y) < 0.0001 : p != null && q != null && string.Equals(p.Trim('"'), q.Trim('"'), StringComparison.OrdinalIgnoreCase); } // Minecraft vecchio scrive le nuvole senza virgolette
        static bool Good(Want w, object v)
        {
            double d; string s = v as string; if (s == null) return false; if (!double.IsNaN(w.Min)) return Num(s, out d) && d >= w.Min; double a = Rank(w, s), b = Rank(w, w.Text); if (w.Way == 0 || double.IsNaN(a) || double.IsNaN(b)) return s.Trim('"') != w.Auto && Alike(s, w.Text); return w.Way < 0 ? a <= b + 0.0001 : a >= b - 0.0001;
        }
        // Le chiavi legate valgono insieme: la voce va bene solo se vanno bene tutte. Le copie seguono la voce vera e non decidono.
        bool Fine(string t, Want w) { return w.All.Where(x => !x.Twin).All(x => Good(x, Read(t, x.Key))); }
        // Si puo usare? Tutte le chiavi legate devono esserci; per scrivere servono anche le copie.
        bool Whole(string t, Want w) { return w.All.All(x => x.Twin && !Writes || Read(t, x.Key) != null); }
        List<Kept> Notes() { return Id == null ? new List<Kept>() : Store.All().Where(k => k.Id == Id).ToList(); }
        // Il valore della persona: quello di adesso, oppure quello di prima se adesso c'e il nostro.
        string Own(string t, List<Kept> notes, string key) { var now = Read(t, key); var k = notes.FirstOrDefault(x => x.Slot == key); return k != null && k.Orig is string && Alike(k.Ours, now) ? (string)k.Orig : now; }

        public bool Levels { get { return (Full ?? Wants).Any(w => w.Mid != null); } }
        // Lo stesso file con gli obiettivi di un livello. "Più FPS" non alza mai quello che la persona aveva gia piu basso, "Più bello" non abbassa mai quello che aveva gia piu alto, anche passando da un livello all'altro.
        public GameFile At(string level)
        {
            var g = (GameFile)MemberwiseClone(); var all = g.Full = Full ?? Wants; g.stage = level; string t; List<Kept> notes; try { t = Text(); notes = Notes(); } catch (IOException) { return g; } catch (UnauthorizedAccessException) { return g; }
            string mode = Choice == null ? null : Own(t, notes, Mode); var l = all.Where(w => (!w.Once || level == "fps") && (Choice == null || Choice(level, mode, w))).Select(w => Aim(w, level, t, notes)).ToList(); var used = new HashSet<string>(l.SelectMany(w => w.All).Select(w => w.Key));
            // Le voci messe da un altro livello, che a questo non servono: tornano com'erano.
            if (Choice != null) foreach (var k in notes.Where(k => !used.Contains(k.Slot) && k.Orig is string && Alike(k.Ours, Read(t, k.Slot)))) l.Add(new Want { Key = k.Slot, Text = (string)k.Orig, Name = k.Slot == Mode ? ModeName : "", Quiet = k.Slot != Mode });
            g.Wants = l.ToArray(); return g;
        }
        string stage = "fps";
        Want Aim(Want w, string level, string t, List<Kept> notes)
        {
            if (w.Mid == null) return w; int way = level == "fps" ? -1 : level == "bello" ? 1 : 0; Func<Want, string> to = x => way < 0 ? x.Text : way > 0 ? x.Nice : x.Mid; string own = Own(t, notes, w.Key); double a = Rank(w, own), b = Rank(w, to(w)); bool keep = way < 0 && a < b || way > 0 && a > b;
            Func<Want, Want> set = x => { var n = x.Copy(); n.Way = way; n.Text = keep ? Own(t, notes, x.Key) ?? to(x) : to(x); if (x.Words != null) n.Word = x.Words[way < 0 ? 0 : way > 0 ? 2 : 1]; return n; };
            var main = set(w); main.With = w.With.Where(x => to(x) != null).Select(set).ToArray(); return main;
        }
        // Le voci che pesano piu del necessario, con il nome che capisce una persona.
        public List<string> Heavy() { return Tunes().Where(x => !x.Good).Select(x => x.Name).ToList(); }
        // Le voci viste da una persona: adesso, e come sarebbero con il livello scelto.
        public List<Tune> Tunes()
        {
            var l = new List<Tune>(); string t; try { t = Text(); } catch (IOException) { return l; } catch (UnauthorizedAccessException) { return l; } var notes = Notes();
            foreach (var w in Wants)
            {
                if (w.Quiet || w.Follow) continue; string now = Read(t, w.Key); if (now == null || !Whole(t, w)) continue; bool good = Fine(t, w); var x = Tune.Of(Book, w.Key, w.Name, now, good ? now : w.Text, good); double a = Rank(w, now), b = Rank(w, w.Text); if (!double.IsNaN(a) && !double.IsNaN(b)) x.Up = b > a; else if (now == w.Auto && stage == "fps") x.Up = false; // da "decide il gioco" al minimo non e salire
                if (w.Loose) { x.Now = a <= 0 ? "Al minimo" : good && Math.Abs(a - b) < 0.0001 ? "A posto" : a > b ? "Più alta" : "Più bassa"; x.Best = good ? x.Now : w.Word; } else if (!good && Alike(now, w.Text)) x.Now = "Mista"; // la chiave principale e giusta, ma le altre legate no
                x.Ours = w.All.Where(k => !k.Twin).All(k => notes.Any(n => n.Slot == k.Key && Alike(n.Ours, Read(t, k.Key)))); l.Add(x);
            }
            return l;
        }
        // I nomi delle voci che a questo livello si lasciano stare apposta: non vanno chieste nemmeno a mano.
        public List<string> Hidden() { return Full == null ? new List<string>() : Full.Where(w => !w.Once && !w.Follow && w.Name.Length > 0 && Wants.All(x => x.Key != w.Key)).Select(w => Tune.Cap(w.Name)).ToList(); }
        // Le voci di grafica che si sanno leggere, con il valore di adesso: serve solo a capire se due partite sono state giocate con la stessa grafica.
        internal string Print() { string t; try { t = Text(); } catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; } return string.Join(";", (Full ?? Wants).Where(w => !w.Follow && !w.Twin).Select(w => new { w.Key, V = Read(t, w.Key) }).Where(x => x.V != null).Select(x => x.Key + "=" + Eras.Even(x.V)).ToArray()); }
        // Quante voci messe da OkCapo non sono piu come le aveva messe, e quante sono in tutto. Le chiavi legate contano per una.
        internal int Strays(out int all)
        {
            all = 0; string t; try { t = Text(); } catch (IOException) { return 0; } catch (UnauthorizedAccessException) { return 0; } var notes = Notes(); var sets = (Full ?? Wants).Where(w => !w.Follow).Select(w => w.All.Where(x => !x.Twin).Select(x => notes.FirstOrDefault(n => n.Slot == x.Key)).Where(n => n != null).ToList()).Where(l => l.Count > 0).ToList(); all = sets.Count; return sets.Count(l => l.Any(n => !Alike(n.Ours, Read(t, n.Slot))));
        }

        // ---- i giochi fatti con Unreal: si leggono e basta ------------------------------------------
        static IEnumerable<GameFile> Unreal(Game g)
        {
            if (g == null || g.IsRiot || string.IsNullOrEmpty(g.Folder) || !Directory.Exists(g.Folder)) yield break; bool arc = Regex.IsMatch(g.Title ?? "", "arc raiders", RegexOptions.IgnoreCase); if (!arc && !Regex.IsMatch(g.Title ?? "", "dead by daylight", RegexOptions.IgnoreCase) && Voices.For(g.Id, g.Title) != null) yield break; // chi ha gia il suo elenco del menu usa quello: i nomi comuni potrebbero non essere i suoi
            foreach (var d in Directory.GetDirectories(g.Folder).Take(60).Where(d => (Directory.Exists(Path.Combine(d, @"Binaries\Win64")) || Directory.Exists(Path.Combine(d, @"Binaries\WinGDK"))) && !Path.GetFileName(d).Equals("Engine", StringComparison.OrdinalIgnoreCase)).Take(4))
                foreach (var sub in new[] { "WindowsClient", "Windows", "WindowsNoEditor", "WinGDK" })
                {
                    var f = Path.Combine(Local, Path.GetFileName(d), "Saved", "Config", sub, "GameUserSettings.ini"); if (!File.Exists(f)) continue; string t; try { t = Bytes.GetString(File.ReadAllBytes(f)); } catch (IOException) { yield break; } catch (UnauthorizedAccessException) { yield break; }
                    yield return Plain(f, g.Title, t); yield break;
                }
        }
        internal const string Skip = "Ho letto le impostazioni dal gioco. Se una voce nel tuo menu non c'è, saltala: non tutti i giochi le hanno tutte.";
        static readonly Regex Scale = new Regex(@"(?m)^sg\.(\w+)Quality=(\d+)\s*?$");
        internal static GameFile Plain(string file, string title, string text)
        {
            var g = new GameFile { File_ = file, Title = title, Shape = Ini, Busy = "", Book = "unreal", Info = Skip }; var sync = At("bUseVSync", "False", "V-Sync"); bool arc = Regex.IsMatch(title ?? "", "arc raiders", RegexOptions.IgnoreCase);
            // Il gioco ha una voce sola che decide tutto, come Dead by Daylight: le altre stanno solo nel file.
            if (Regex.IsMatch(text, @"(?m)^ScalabilityLevel=")) { g.Book = "dbd"; g.Wants = new[] { S("ScalabilityLevel", "0", "1", "2", "qualità (Quality)"), S("AntiAliasingMode", "0", "2", "2", "Anti-aliasing"), sync }; if (!Regex.IsMatch(title ?? "", "dead by daylight", RegexOptions.IgnoreCase)) g.Wants = new[] { g.Wants[0], sync }; return g; } if (arc) g.Book = "arc"; // il suo menu dice Medio, Alto, Epico anche per la distanza
            var seen = Scale.Matches(text).Cast<Match>().Where(m => m.Groups[1].Value != "Resolution").Select(m => m.Groups[2].Value).ToList(); // la scala interna non si guarda
            if (!arc && seen.Count >= 4 && seen.Distinct().Count() == 1) { g.Wants = new[] { S("sg.ShadowQuality", "0", "1", "2", "grafica generale"), sync }; return g; }
            g.Wants = (arc ? new[] { S("sg.ShadowQuality", "0", "1", "2", "ombre (Shadows)"), S("sg.EffectsQuality", "0", "1", "2", "effetti (Effects)"), S("sg.PostProcessQuality", "0", "1", "2", "post-elaborazione (Post Processing)"), S("sg.ViewDistanceQuality", "1", "2", "3", "distanza visiva (View Distance)"), sync }
                : new[] { S("sg.GlobalIlluminationQuality", "0", "1", "2", "illuminazione globale (Global Illumination)"), S("sg.ReflectionQuality", "0", "1", "2", "riflessi (Reflections)"), S("sg.ShadowQuality", "1", "2", "3", "ombre (Shadows)"), S("sg.EffectsQuality", "0", "2", "3", "effetti (Effects)"), S("sg.PostProcessQuality", "0", "2", "3", "post-elaborazione (Post Processing)"), S("sg.ViewDistanceQuality", "1", "2", "3", "distanza visiva (View Distance)"), S("sg.TextureQuality", "2", "2", Roomy ? "3" : "2", "texture (Textures)"), sync }).Where(w => !Light(title, w.Key)).ToArray(); return g;
        }
        // ARC Raiders: vegetazione, riflessi e texture li non cambiano quasi niente (prova di GameGPU): non si dice di abbassarli.
        internal static bool Light(string title, string key) { return Regex.IsMatch(title ?? "", "arc raiders", RegexOptions.IgnoreCase) && Regex.IsMatch(key, "Foliage|Reflection|Texture"); }
        // Fino alla 4.3 OkCapo spegneva questa voce di FiveM, ed era un errore: a chi l'ha avuta spenta da noi si propone di riaccenderla, e l'annullo resta possibile.
        internal static void Mend(GameFile g) { if (g.Busy == "fivem" && g.Shape == Client && Store.Find(g.Id, "nui_useInProcessGpu") != null) g.Wants = g.Wants.Concat(new[] { At("nui_useInProcessGpu", "true", "schermate dentro il gioco") }).ToArray(); }

        // ---- scrivere: i cancelli ------------------------------------------------------------------
        // Con certe mod la finestra non si chiama Minecraft: ogni finestra di Java vale. Per gli altri conta ogni programma aperto dalla cartella del gioco; se il gioco non lo trovo non posso dire che e chiuso.
        public bool Open { get { if (Owner == null && (Busy.Length > 0 && Game.PidsOf(Busy).Count > 0 || Busy == "minecraft" && Game.PidsOf("java").Count > 0)) return true; if (!Asks) return false; var g = Same_(Of); return g == null ? Busy.Length == 0 : g.Pids().Count > 0; } }
        internal static bool Lost(string id) { return For(id).Any(f => f.Asks && f.Busy.Length == 0 && f.Writes) && Same_(id) == null; } // tolto dal PC: non sapremo mai se e chiuso, quindi non si aspetta per sempre
        internal static int Patience = 22; // mezzi secondi da aspettare che il file stia fermo
        static readonly Dictionary<string, DateTime> last = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase); // quando l'abbiamo scritto noi
        bool Still { get { var at = File.GetLastWriteTimeUtc(File_); DateTime mine; lock (last) if (last.TryGetValue(File_, out mine) && mine == at) return true; return Math.Abs((DateTime.UtcNow - at).TotalSeconds) >= 10; } }
        // Troppo grande, vuoto o scritto in un altro modo (UTF-16): non e il file che conosciamo.
        internal static bool Odd(byte[] b) { return b.Length == 0 || b.Length > 1 << 20 || b.Length > 1 && (b[0] == 0xFF && b[1] == 0xFE || b[0] == 0xFE && b[1] == 0xFF) || Array.IndexOf(b, (byte)0) >= 0; }
        string Strange { get { return "Il file delle impostazioni di " + Title + " non è come me lo aspetto: non lo tocco."; } }
        internal string Copy_ { get { return Path.Combine(Store.Dir, "copie", ((uint)Hash(File_)).ToString("x8", CultureInfo.InvariantCulture) + ".prima"); } }
        void Gate_()
        {
            if (Open) throw new Soon("Prima chiudi " + Title + ": mentre è aperto riscrive le sue impostazioni."); if ((File.GetAttributes(File_) & FileAttributes.ReadOnly) != 0) throw new Friendly("Il file delle impostazioni di " + Title + " è bloccato in sola lettura: l'hai deciso tu o un altro programma, quindi non lo tocco."); if (!Asks) return;
            for (int i = 0; i < Patience && !Still; i++) Thread.Sleep(500); if (!Still) throw new Soon(Title + " ha appena salvato le sue impostazioni. Riprova tra qualche secondo."); var b = File.ReadAllBytes(File_); if (Odd(b) || Json && !Parses(b)) throw new Friendly(Strange);
            if (Notes().Count == 0) Stuck.Watch(Title, () => Store.WriteSafely(Copy_, b)); // la copia intera, prima della prima scrittura: serve solo se il file si rovina
        }
        static bool Parses(byte[] b) { try { return new JavaScriptSerializer { MaxJsonLength = 4 << 20 }.DeserializeObject(Encoding.UTF8.GetString(b).TrimStart((char)0xFEFF)) != null; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } }
        void Write(string key, object v)
        {
            var s = v as string; if (s == null || !Safe.IsMatch(s)) throw new Friendly("Valore non previsto nelle impostazioni di " + Title + "."); var t = Text(); var m = Spot(t, key); if (m == null) throw new Friendly(Strange);
            var g = m.Groups[2]; var data = Bytes.GetBytes(t.Substring(0, g.Index) + s + t.Substring(g.Index + g.Length)); if (Json && !Parses(data)) throw new Friendly(Strange); Stuck.Watch(Title, () => Store.WriteSafely(File_, data)); if (!Asks) return;
            if (!File.ReadAllBytes(File_).SequenceEqual(data)) { if (File.Exists(Copy_)) Store.WriteSafely(File_, File.ReadAllBytes(Copy_)); throw new Friendly("Il file di " + Title + " non si è scritto bene: ho rimesso la copia di prima."); } lock (last) last[File_] = File.GetLastWriteTimeUtc(File_);
        }
        // La modifica del livello scelto. null = qui non si scrive, o non c'e niente che sappiamo scrivere.
        public Mod AsMod() { return Writes ? Build(false) : null; }
        // Per tornare indietro non serve nessun permesso: si rimettono solo valori che erano della persona.
        public Mod Undo() { return Source != null ? null : Build(true); }
        Mod Build(bool back)
        {
            string t = Text(); var notes = Notes(); var slots = new List<Slot>(); var visible = Wants.Where(w => !w.Follow && !w.Quiet && Whole(t, w)).ToList();
            if (Writes) foreach (var w in Wants)
            {
                if (!Whole(t, w)) continue; var want = w; var keys = w.All.ToList(); bool ours = keys.All(k => { var n = notes.FirstOrDefault(x => x.Slot == k.Key); return n == null || Alike(n.Ours, Read(t, k.Key)); });
                foreach (var x in keys)
                {
                    var k = x; string now = Read(t, k.Key), on = k.Text; if (now.IndexOf('.') < 0 && on.EndsWith(".0")) on = on.Substring(0, on.Length - 2); if (now.IndexOf('"') < 0) on = on.Trim('"'); // come le scrive quel gioco
                    Func<object, bool> fits = v => Good(k, v); if (keys.Count > 1) fits = v => Alike(v, on) || Fine(Text(), want); else if (w.Follow) fits = v => { if (Alike(v, on)) return true; var n = Text(); return visible.All(y => Fine(n, y)); };
                    slots.Add(new Slot { Id = k.Key, On = on, Off = now, Get = () => Read(Text(), k.Key), Put = v => Write(k.Key, v), Is = fits, Like = Same(ours, now) });
                }
            }
            if (back) foreach (var k in notes.Where(k => slots.All(s => s.Id != k.Slot)))
            {
                string key = k.Slot, now = Read(t, key); var family = (Full ?? Wants).FirstOrDefault(w => w.All.Any(x => x.Key == key)); bool ours = family == null || family.All.All(x => { var n = notes.FirstOrDefault(y => y.Slot == x.Key); return n == null || Alike(n.Ours, Read(t, x.Key)); });
                slots.Add(new Slot { Id = key, On = now, Off = now, Get = () => Read(Text(), key), Put = v => Write(key, v), Is = v => true, Like = Same(ours, now) });
            }
            if (slots.Count == 0) return null; bool first = stage == "fps" || !Levels;
            return new Mod { Id = Id, Group = "Giochi", Title = back && Asks ? "Grafica di " + Title : first ? "Impostazioni di " + Title + " per avere più FPS" : stage == "medio" ? "Grafica equilibrata di " + Title : "Grafica più bella di " + Title, Info = first ? Info : "Cambia le voci della grafica di " + Title + ". Quelle di prima sono salvate.", Slots = slots.ToArray(), Before = Gate_ };
        }
        // Se una delle chiavi legate l'ha cambiata qualcun altro, tutto il gruppo e suo e non si tocca: rimetterne solo una parte darebbe una voce che nel menu non esiste.
        static Func<object, object, bool> Same(bool ours, string now) { if (ours) return Alike; return (a, b) => Alike(a, b) && !Alike(b, now); }

        // Quello che nelle tabelle non c'e, da dire a parole.
        public static string[] Menu(string game)
        {
            switch (game)
            {
                case "steam:252950": case "epic:Sugar": return new[] { "Se gli FPS sono fermi su un numero tondo, guarda per primi la sincronizzazione verticale e il limite di fotogrammi: di solito è uno dei due." };
                case "steam:730": return new[] { "Lascia le ombre dinamiche su All: così vedi le ombre dei giocatori anche con Global Shadow Quality su Low.", "Per i bordi usa CMAA2 invece di MSAA: pesa meno." };
                case "roblox": return new[] { "La qualità grafica è la voce che pesa di più: su Automatico il gioco la alza e la abbassa da solo." };
                case "minecraft": case "minecraft:prism": return new[] { "Sodium è una mod gratuita che da sola può aumentare molto gli FPS. Va presa per la tua versione esatta solo da modrinth.com.", "Dalla 26.4 Minecraft usa Vulkan. Se hai scatti, errori o mod che non vanno, nelle impostazioni video scegli OpenGL." };
            }
            return null;
        }
    }

    // La persona ha premuto Applica con il gioco aperto: si scrive dopo, quando e chiuso. E alla fine della prima partita si guarda se il gioco ha tenuto i valori.
    public static class Later
    {
        const string Name = "imposta-dopo"; internal const string No = "Non ho potuto impostare "; const int Enough = 6; // tentativi andati male prima di smettere
        static readonly object one = new object(); static readonly Dictionary<string, int> tries = new Dictionary<string, int>(); static readonly HashSet<string> quit = new HashSet<string>(); static bool looking; internal static bool Asleep; internal static int Pause = 10000; internal static Action<string> Told; // Asleep: nelle prove nessuno guarda da solo. Told(null) = l'ha impostato l'altro programma di OkCapo, che l'ha gia detto: qui basta aggiornare la pagina
        public static string Of(string id) { return Store.Pref(Name + "|" + id, ""); }
        static string[] All { get { return Store.Pref(Name, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries); } }
        static bool Left { get { var all = All; lock (one) return all.Any(x => !quit.Contains(x)); } } // qualcuno aspetta ancora, tolti quelli dove abbiamo smesso
        public static void Put(string id, string level) { lock (one) { tries.Remove(id); quit.Remove(id); } Store.SetPref(Name + "|" + id, level); Store.SetPref(Name, string.Join("\n", All.Concat(new[] { id }).Distinct().ToArray())); Wake(); }
        public static void Drop(string id) { Store.SetPref(Name + "|" + id, null); var rest = All.Where(x => x != id).ToArray(); Store.SetPref(Name, rest.Length == 0 ? null : string.Join("\n", rest)); }
        // Finche qualcosa aspetta, ogni dieci secondi si guarda se il gioco e chiuso. Parte quando si preme Applica e all'avvio di OkCapo.
        public static void Wake()
        {
            if (Asleep || !Left) return; lock (one) { if (looking) return; looking = true; }
            new Thread(() => { try { while (!Asleep && Left) { foreach (var id in All) { var s = Run(id); if (s != null && Told != null) Told(s); } var had = All; if (!Left) break; Thread.Sleep(Pause); if (Told != null && had.Except(All).Any()) Told(null); } } catch (Exception e) { Store.Log("Impostazioni dopo la partita: " + e.Message); } finally { lock (one) looking = false; } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        }
        // Torna la frase per la persona, oppure null se non era il momento.
        public static string Run(string id)
        {
            bool waits = Of(id).Length > 0; lock (one) { if (!waits) { quit.Remove(id); tries.Remove(id); return null; } if (quit.Contains(id)) return null; }
            // Finestra e guardiano sono due programmi e guardano tutti e due: scrive uno solo, l'altro ripassa dopo.
            using (var turn = new Mutex(false, Store.Shared("OkCapoDopo")))
            {
                bool mine; try { mine = turn.WaitOne(0); } catch (AbandonedMutexException) { mine = true; } if (!mine) return null; try { return Now(id); } finally { turn.ReleaseMutex(); }
            }
        }
        static string Now(string id)
        {
            string lv = Of(id); if (lv.Length == 0) return null; if (!Tune.Levels.Contains(lv) && lv != Ladder.Back) { Drop(id); return null; }
            try
            {
                if (GameFile.Lost(id)) throw new Stuck("Non lo trovo più sul PC."); if (MainUi.StillOpen(id)) return null; if (lv == Ladder.Back) { Ladder.PutBack(); Drop(id); return "Ho rimesso la grafica che avevi in " + Called(id) + "."; } bool did = MainUi.ApplyAll(id, lv); Drop(id); if (id == Ladder.Id) { if (did) Ladder.Put_(); else Ladder.Fail(); } if (!did) return GameFile.Consent(id) == "no" ? null : No + Called(id) + ". Apri le sue impostazioni in OkCapo: ti dico cosa cambiare dal menu.";
                Store.Log("Impostato dopo la partita: " + Called(id) + ", " + Tune.Called(lv)); return "Ho impostato la grafica di " + Called(id) + ": " + Tune.Called(lv) + ".";
            }
            catch (Soon) { return null; }
            catch (Exception e)
            {
                // Un intoppo che puo passare si riprova qualche volta. Poi si smette e lo si dice: mai all'infinito.
                bool said = e is Friendly && !(e is Stuck); if (said && Reopened(id)) return null; if (!(e is Friendly)) Store.Log("Impostazioni dopo la partita: " + e.GetType().Name + ": " + e.Message);
                lock (one) { int n; tries.TryGetValue(id, out n); tries[id] = ++n; if (!said && n < Enough) return null; tries.Remove(id); } try { Drop(id); if (id == Ladder.Id) Ladder.Fail(); } catch (Exception x) { lock (one) quit.Add(id); Store.Log("Impostazioni dopo la partita: " + x.GetType().Name); } return No + Called(id) + ". " + (e is Friendly ? e.Message : "Apri le sue impostazioni in OkCapo e riprova da lì.");
            }
        }
        static bool Reopened(string id) { try { return MainUi.StillOpen(id); } catch (Exception) { return false; } } // la persona l'ha riaperto proprio adesso: si aspetta ancora
        static string Called(string id) { try { var g = GameFile.Same_(id); return g == null ? "il gioco" : g.Title; } catch (Exception) { return "il gioco"; } }
        // Alla fine di ogni partita, da chi la seguiva: il guardiano o la finestra. began = quando e cominciata.
        public static string Ended(string id, DateTime began) { var s = Check(id, began); var r = Run(id); return s == null ? r : r == null ? s : s + " " + r; }
        // Prima partita dopo la nostra scrittura: se i valori non sono piu i nostri si dice, e non si riscrive mai da soli. Scritti a partita gia cominciata, o appena finita: si guarda la prossima.
        public static string Check(string id, DateTime began)
        {
            string p = Store.Pref("tenuta|" + id, ""); long at; if (!p.StartsWith("prova")) return null; if (long.TryParse(p.Substring(5), out at) && at > began.Ticks) return null; int all, gone = MainUi.Strays(id, out all); if (all == 0) { Store.SetPref("tenuta|" + id, null); return null; } Store.SetPref("tenuta|" + id, gone == 0 ? "si" : "no");
            return gone == 0 ? null : "Dopo la partita " + (gone == 1 ? "una voce" : gone + " voci") + " di " + Called(id) + (gone == 1 ? " non è più come l'avevo messa." : " non sono più come le avevo messe.") + " Apri le impostazioni del gioco in OkCapo: se vuoi le rimetto.";
        }
    }

    // L'app NVIDIA puo rimettere da sola le sue impostazioni in un gioco, e cancella quelle di OkCapo. Qui si legge soltanto se lo fa: i suoi file non si cambiano mai.
    // Il formato non e documentato: se manca un pezzo, o e scritto in un altro modo, si tace.
    public static class NvidiaApp
    {
        internal static string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"NVIDIA Corporation\NVIDIA App\NvBackend");
        internal static string Exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe");
        static readonly string[][] Names = { new[] { "^minecraft$", "minecraft" }, new[] { "^epic:fortnite$", "fortnite" }, new[] { "^(steam:252950|epic:sugar)$", "rocket_league" }, new[] { "^steam:1326470$", "sons_of_the_forest" }, new[] { "^steam:431240$", "golf_with_your_friends" }, new[] { "^steam:271590$|^rockstar:grand theft auto v$", "grand_theft_auto_v" }, new[] { "^roblox$", "roblox" }, new[] { "^steam:359550$", "tom_clancys_rainbow_six_siege" } };
        // 2 = le rimette ogni volta, 1 = ci prova appena qualcosa cambia, 0 = lascia stare oppure non si sa.
        public static int Fights(Game g)
        {
            if (g == null || g.IsRiot || g.Source == "FiveM") return 0;
            try
            {
                string set = Small(Path.Combine(Home, "config.xml"), 1); if (set == null || !Regex.IsMatch(set, @"<Setting\s+name=['""]EnableAutomaticApplyOPS['""]\s+value=['""]1['""]")) return 0; string list = Small(Path.Combine(Home, "ApplicationStorage.json"), 8); if (list == null) return 0;
                var root = new JavaScriptSerializer { MaxJsonLength = 16 << 20 }.DeserializeObject(list) as Dictionary<string, object>; object raw; if (root == null || !root.TryGetValue("Applications", out raw) || !(raw is object[])) return 0; int worst = 0;
                foreach (var o in (object[])raw)
                {
                    var x = o as Dictionary<string, object>; object app, no; if (x == null || !x.TryGetValue("LocalId", out no) || !x.TryGetValue("Application", out app)) continue; var a = app as Dictionary<string, object>; if (a == null || !(Get(a, "IsOpsSupported") is bool) || !(bool)Get(a, "IsOpsSupported")) continue;
                    string dir = Get(a, "InstallDirectory") as string ?? "", name = Get(a, "ShortName") as string ?? ""; if (!Is(g, name, dir)) continue; string at = Convert.ToString(no, CultureInfo.InvariantCulture); if (!Regex.IsMatch(at, @"^\d{1,12}$")) continue;
                    string s = Small(Path.Combine(Home, "ApplicationState", at + ".json"), 4); if (s == null || !s.Contains("\"EverChangedByGFE\"")) continue; bool ever = Regex.IsMatch(s, "\"EverChangedByGFE\"\\s*:\\s*true"), aim = s.Contains("\"TargetACPosition\""); if (ever == aim) worst = Math.Max(worst, ever ? 2 : 1);
                }
                return worst;
            }
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (FormatException) { } return 0;
        }
        static object Get(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? v : null; }
        static string Small(string path, int mega) { var f = new FileInfo(path); return !f.Exists || f.Length > (long)mega << 20 ? null : File.ReadAllText(path); }
        static bool Is(Game g, string name, string dir)
        {
            var row = Names.FirstOrDefault(n => Regex.IsMatch(g.Id ?? "", n[0], RegexOptions.IgnoreCase)); if (row != null && row[1] == name) return dir.Length == 0 || Directory.Exists(dir); // una versione vecchia che non c'e piu non conta
            string a = dir.TrimEnd('\\') + "\\", b = (g.Folder ?? "").TrimEnd('\\') + "\\"; return a.Length > 3 && b.Length > 3 && (a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase));
        }
        // mine = qui le impostazioni le mette OkCapo, altrimenti la persona.
        public static string Say(int how, bool mine)
        {
            return how == 0 ? null : (how == 2 ? "L'app NVIDIA rimette da sola le sue impostazioni in questo gioco e cancella " : "L'app NVIDIA può mettere da sola le sue impostazioni in questo gioco e cancellare ") + (mine ? "le mie." : "le tue.") + " Aprila, vai nelle impostazioni e spegni “Ottimizza automaticamente i giochi e le app appena aggiunti”. Se succede ancora, nascondi il gioco dall'elenco dell'app.";
        }
        internal static string[] Words() { return new[] { Say(2, true), Say(2, false), Say(1, true), Say(1, false) }; }
    }
}
