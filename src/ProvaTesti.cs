#if PROVA
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace OkCapoApp
{
    // Prove dei consigli per i giochi e della regola di BattlEye. Tutto finto: titoli inventati, file in una cartella di prova, voci del driver tenute in memoria.
    static class ProvaTesti
    {
        // La risoluzione e di chi gioca: queste parole non devono comparire in nessun consiglio.
        static readonly Regex Never = new Regex(@"risoluzion|strecc|formato|nativ|\bscala\b|rapporto d|4:3|16:9|qualità del rendering|percento|%", RegexOptions.IgnoreCase);
        static readonly string[] Menus = { "riot:valorant", "riot:league_of_legends", "steam:1938090", "steam:252950", "epic:Sugar", "steam:730", "steam:271590", "steam:3240220", "fivem", "roblox", "minecraft", "minecraft:prism", "epic:Fortnite" };
        // Tutte le frasi che una persona puo leggere come consiglio su un gioco.
        public static List<string> Words(string dir)
        {
            var l = Recipe.Words().ToList(); l.AddRange(Menus.SelectMany(x => GameFile.Menu(x) ?? new string[0])); l.AddRange(Shield.Words()); l.AddRange(MainUi.FiveSay(1, 9, true).Concat(MainUi.FiveSay(3, 9, true)).SelectMany(x => x)); l.AddRange(FiveM.Weight.Values);
            foreach (var g in new[] { GameFile.Gta(dir, false), GameFile.Gta(dir, true) }) { l.Add(g.Info); l.AddRange(g.Wants.Select(w => w.Name + ". " + Tune.Reason(w.Name))); }
            l.AddRange(Voices.Words()); l.AddRange(new[] { "processore", "scheda", "limite", "misto", "" }.SelectMany(s => Recipe.Lead(s, true))); l.AddRange(new[] { "NVIDIA GeForce RTX 3060", "NVIDIA GeForce RTX 5070", "AMD Radeon RX 6600", "Intel(R) Arc(TM) A750 Graphics", "" }.Select(Recipe.Scaling)); return l;
        }
        public static void Run(Action<string, bool> check, Action<string> note)
        {
            string root = Path.Combine(Path.GetTempPath(), "okcapo-testi-" + Process.GetCurrentProcess().Id); Directory.CreateDirectory(root);
            try { Tips(check, root); Settings(check, root); Folders(check, root); Queue(check); }
            finally { try { Directory.Delete(root, true); } catch (IOException) { } }
            foreach (var g in Game.All()) { var w = Stopwatch.StartNew(); bool be = Shield.BattlEye(g); note("vero: " + g.Title + " | BattlEye " + (be ? "si" : "no") + " | " + w.ElapsedMilliseconds + " ms"); }
        }
        static void Tips(Action<string, bool> check, string root)
        {
            Func<string, string, string> all = (id, title) => { var r = Recipe.For(id, title); return r == null ? "" : string.Join(" ", r.Steps); }; Func<string, bool> none = title => Recipe.For("steam:1", title) == null;
            string five = all("fivem", "FiveM"), old = all("steam:271590", "Grand Theft Auto V Legacy"), fresh = all("steam:3240220", "Grand Theft Auto V Enhanced");
            check("GTA V normale ed Enhanced hanno consigli diversi", old.Contains("MSAA") && !old.Contains("ray tracing") && fresh.Contains("ray tracing") && !fresh.Contains("MSAA"));
            check("GTA V Enhanced riconosciuto da ogni negozio, anche senza titolo", new[] { all("rockstar:grand theft auto v enhanced", "Grand Theft Auto V Enhanced"), all("epic:x", "Grand Theft Auto V Enhanced"), all("steam:3240220", null), all(@"mio:d:\giochi\gta5_enhanced.exe", "GTA V") }.All(x => x == fresh));
            check("GTA V normale da ogni negozio", new[] { all("rockstar:grand theft auto v", "Grand Theft Auto V"), all("epic:x", "Grand Theft Auto V: Premium Edition"), all("steam:271590", null), all("xbox:x", "GTA V") }.All(x => x == old));
            check("GTA VI, Vice City e San Andreas non prendono i consigli di GTA V", none("Grand Theft Auto VI") && none("Grand Theft Auto: Vice City") && none("Grand Theft Auto: San Andreas") && !Recipe.NewGta("steam:271590", "Grand Theft Auto V Legacy") && !Recipe.NewGta(null, null));
            check("FiveM: prima la distanza estesa, poi MSAA, poi l'erba", five.IndexOf("distanza estesa") > 0 && five.IndexOf("distanza estesa") < five.IndexOf("MSAA") && five.IndexOf("MSAA") < five.IndexOf("l'erba")); var rest = Recipe.For("fivem", "FiveM").Steps.Skip(2).ToArray(); check("FiveM gia al minimo: restano solo il menu del server e la nota su Enhanced", rest.Length == 2 && rest[0].Contains("server") && rest[1].Contains("Enhanced"));
            check("FiveM: la voce piu pesante e la distanza estesa, non l'erba", FiveM.Weight["MaxLodScale"].Contains("più pesante") && !FiveM.Weight["GrassQuality"].Contains("più pesante") && FiveM.Weight.Values.Count(x => x.Contains("più pesante")) == 1);
            var six = new[] { "Tom Clancy's Rainbow Six® Siege X", "Rainbow Six Siege", "Tom Clancy's Rainbow Six Siege" }; check("Rainbow Six Siege: niente Vulkan, e gli altri giochi con quel nome restano fuori", six.All(x => all("steam:1", x).Length > 0 && !all("steam:1", x).Contains("Vulkan")) && none("Siege Survival") && none("Tom Clancy's Rainbow Six® Extraction"));
            check("Battlefield 6 e REDSEC si, V, 1 e 2042 no", new[] { "Battlefield™ 6", "Battlefield 6", "Battlefield™ REDSEC" }.All(x => all("steam:1", x).Contains("Ombre del sole")) && none("Battlefield™ V") && none("Battlefield™ 2042") && none("Battlefield 1") && !all("steam:1", "Battlefield 6").Contains("terzo"));
            string fort = all("epic:Fortnite", "Fortnite"); check("Fortnite: Mesh su Basse, distanza Vicina e niente DirectX 11", fort.Contains("Mesh su Basse") && fort.Contains("Distanza visiva su Vicina") && fort.Contains("DirectX 11 non c'è più") && GameFile.Menu("epic:Fortnite") == null); check("Fortnite: tabella e consiglio dicono la stessa distanza", Tune.Say("fortnite", "sg.ViewDistanceQuality", "0") == "Vicina" && Tune.Say("fortnite", "sg.ViewDistanceQuality", "3") == "Epica" && Tune.Say("fortnite", "MeshQuality", "0") == "Basse" && Tune.Say("fortnite", "sg.ShadowQuality", "0") == "Spente" && Tune.Say("unreal", "sg.ShadowQuality", "0") == "Basso" && Tune.Say("gta", "ShadowQuality", "2") == "Alta");
            var rivals = Recipe.For("steam:1", "Marvel Rivals"); check("Marvel Rivals: lo strumento per il processore solo se frena il processore, e per primo", rivals.Tips("processore")[0].Contains("NetEase") && rivals.Tips("processore").Length == rivals.Steps.Length + 1 && new[] { "scheda", "misto", "limite", "", null }.All(s => rivals.Tips(s).All(x => !x.Contains("NetEase")))); check("gli altri giochi non cambiano se frena il processore", Recipe.For("fivem", null).Tips("processore").SequenceEqual(Recipe.For("fivem", null).Steps));
            check("ARC Raiders: non si toglie la vegetazione, ne nel testo ne nella tabella", all("steam:1", "ARC Raiders").Contains("Vegetazione, riflessi e texture pesano poco") && new[] { "sg.FoliageQuality", "sg.ReflectionQuality", "sg.TextureQuality" }.All(k => GameFile.Light("ARC Raiders", k) && !GameFile.Light("Un altro gioco", k)) && !GameFile.Light("ARC Raiders", "sg.ShadowQuality") && !GameFile.Light(null, "sg.TextureQuality"));
            check("Minecraft: Vulkan con la strada per tornare a OpenGL", string.Join(" ", GameFile.Menu("minecraft")).Contains("Vulkan") && string.Join(" ", GameFile.Menu("minecraft:prism")).Contains("OpenGL")); check("Counter-Strike 2 e Rocket League: tolte le frasi senza prova", !string.Join(" ", GameFile.Menu("steam:730")).Contains("pochissimo") && !string.Join(" ", GameFile.Menu("steam:252950")).Contains("rendering")); check("Apex e Rust restano com'erano, Tarkov non ha una ricetta sua", !none("Apex Legends") && !none("Rust") && none("Escape from Tarkov"));
            check("se frena la scheda video la pagina non si contraddice", new[] { "ARC Raiders", "Grand Theft Auto V Enhanced", "Marvel Rivals", "Battlefield 6" }.All(x => { var f = Recipe.For("steam:1", x).First; return f != null && !f.Contains("erba") && !f.Contains("MSAA"); }) && !Recipe.For("steam:1", "ARC Raiders").First.Contains("riflessi") && Recipe.For("steam:1", "GTA V Enhanced").First.StartsWith("ray tracing") && Recipe.For("fivem", null).First.StartsWith("MSAA") && Recipe.For("steam:1", "Fortnite").First == null);
            check("Input lag: dove la bassa latenza la mette OkCapo non si manda nel pannello", new bool?[] { true, false }.All(x => !Shield.Lag(false, x).Contains("Impostazioni programma")) && Shield.Lag(false, null).Contains("Impostazioni programma") && new bool?[] { null, true, false }.All(x => Shield.Lag(true, x).Contains("lasciala spenta")));
            check("avviso di FiveM: niente se non serve", MainUi.FiveSay(0, 0, false).Count == 0); var two = MainUi.FiveSay(3, 5L << 30, true); check("avviso di FiveM: mod ed Enhanced, una riga ciascuno", two.Count == 2 && two[0][0].Contains("3 file") && two[0][1].Contains("GB") && two[1][0].Contains("Enhanced") && MainUi.FiveSay(1, 10, false)[0][1].StartsWith("Pesa 1 MB"));
            var words = Words(root); var bad = words.Where(x => Never.IsMatch(x)).ToList(); check("frasi dei giochi: nessuna parla di risoluzione o promette numeri (" + words.Count + " lette)" + (bad.Count == 0 ? "" : ": " + bad[0]), words.Count > 120 && bad.Count == 0); check("la prova sulle parole vietate funziona davvero", new[] { "Abbassa la risoluzione", "in 4:3 strecciato", "scala di rendering", "formato dello schermo", "+20% di FPS" }.All(x => Never.IsMatch(x)));
        }
        static void Settings(Action<string, bool> check, string root)
        {
            Func<bool, string, GameFile> file = (enhanced, text) => { var g = GameFile.Gta(root, enhanced); Directory.CreateDirectory(Path.GetDirectoryName(g.File_)); File.WriteAllText(g.File_, text); return g; }; Func<GameFile, string, string> now = (g, name) => g.Tunes().Where(t => t.Name == name).Select(t => t.Now + " " + (t.Good ? "bene" : t.Best)).FirstOrDefault() ?? "manca";
            const string body = "<Settings>\r\n <graphics>\r\n  <ShadowQuality value=\"2\" />\r\n  <ReflectionQuality value=\"3\" />\r\n  <GrassQuality value=\"2\" />\r\n  <CityDensity value=\"1.000000\" />\r\n  <PostFX value=\"3\" />\r\n  <MaxLodScale value=\"0.000000\" />\r\n{0}  <VSync value=\"1\" />\r\n </graphics>\r\n{1}</Settings>";
            var e = file(true, string.Format(body, "  <RTShadows_Enabled value=\"true\" />\r\n  <RTReflection_Enabled value=\"true\" />\r\n  <RTAmbientOcclusion_Enabled value=\"false\" />\r\n  <RTIndirectDiffuse_Enabled value=\"false\" />\r\n", " <altro><ReflectionQuality value=\"0\" /></altro>\r\n")); string before = File.ReadAllText(e.File_);
            check("GTA V Enhanced: ray tracing letto e consigliato spento", now(e, "Ombre in ray tracing") == "Acceso Spento" && now(e, "Riflessi in ray tracing") == "Acceso Spento" && now(e, "Ambient Occlusion in ray tracing") == "Spento bene" && e.Tunes().First().Name.Contains("ray tracing")); check("GTA V Enhanced: riflessi scritti due volte, vale il primo (" + now(e, "Riflessi (Reflection Quality)") + ")", now(e, "Riflessi (Reflection Quality)") == "Più alta Normale"); check("GTA V Enhanced: MSAA non compare", now(e, "MSAA") == "manca" && now(e, "Distanza estesa (Extended Distance Scaling)") == "Al minimo bene");
            check("GTA V Enhanced: si legge e basta, il file resta uguale", !e.Writes && e.AsMod() == null && File.ReadAllText(e.File_) == before && e.File_.Contains("GTAV Enhanced"));
            var o = file(false, string.Format(body, "  <MSAA value=\"4\" />\r\n", "")); check("GTA V normale: MSAA si legge, ray tracing no", now(o, "MSAA") == "X4 Spento" && o.Tunes().All(t => !t.Name.Contains("ray tracing")) && o.Tunes().First().Name == "Distanza estesa (Extended Distance Scaling)"); o = file(false, string.Format(body, "", "<ReflectionQuality value=\"0\" />")); check("GTA V normale: una voce doppia che non aspettiamo non si legge", now(o, "Riflessi (Reflection Quality)") == "manca");
            foreach (var x in new[] { "", "\0\0\0\0", "<Settings><RTShadows_Enabled value=\"", "<RTShadows_Enabled value=\"a;b<c\" /><VSync value=\"abc def\" />" }) { var g = file(true, x); check("GTA V Enhanced: file rovinato, nessuna voce e nessun errore (" + x.Length + ")", g.Tunes().Count == 0 && g.Heavy().Count == 0); }
            check("GTA VI non legge il file di GTA V", GameFile.For("rockstar:grand theft auto vi").Count == 0);
        }
        static void Folders(Action<string, bool> check, string root)
        {
            int n = 0; Func<string[], string> make = files => { var d = Path.Combine(root, "g" + ++n); Directory.CreateDirectory(d); foreach (var x in files) { var p = Path.Combine(d, x); Directory.CreateDirectory(Path.GetDirectoryName(p)); if (!x.EndsWith(@"\")) File.WriteAllText(p, ""); } return d; }; Action<string, bool, string[]> be = (say, want, files) => check("BattlEye: " + say, Shield.Look(make(files), "") == want);
            be("cartella accanto al gioco", true, new[] { "Gioco.exe", @"BattlEye\BEClient_x64.dll" }); be("cartella vuota, scritta in minuscolo", true, new[] { "Gioco.exe", @"battleye\" }); be("dentro ai programmi di un gioco Unreal", true, new[] { "Gioco.exe", @"Gioco\Binaries\Win64\BattlEye\BEService_x64.exe" }); be("solo il suo servizio", true, new[] { @"bin\BEService.exe" });
            be("un altro antitrucchi non c'entra", false, new[] { "Gioco.exe", @"EasyAntiCheat\EasyAntiCheat_EOS.exe" }); be("un file che gli somiglia non basta", false, new[] { "Gioco.exe", "BattlEye.txt", "BEServizio.txt", "obeservice.exe" }); be("cartella vuota", false, new string[0]); be("nella cartella di un gioco Riot non si entra", false, new[] { "Gioco.exe", @"Riot Games\VALORANT\BattlEye\x.dll", @"League of Legends\BattlEye\x.dll" }); be("ma negli altri li accanto si", true, new[] { @"Riot Games\x.dll", @"Zeta\BattlEye\x.dll" });
            var far = make(new[] { @"a\b\c\d\e\f\g\Gioco.exe", @"a\b\c\d\e\f\g\BattlEye\x.dll" }); check("BattlEye: accanto al programma si trova anche in fondo a tante cartelle", Shield.Look(far, Path.Combine(far, @"a\b\c\d\e\f\g\Gioco.exe")) && !Shield.Look(far, "")); check("BattlEye: un programma di un'altra cartella non conta", !Shield.Look(make(new[] { "Gioco.exe" }), Path.Combine(far, @"a\b\c\d\e\f\g\Gioco.exe")));
            check("BattlEye: cartella che manca, vuota, disco intero o nome strano: nessun errore", !Shield.Look(null, null) && !Shield.Look("", "") && !Shield.Look(Path.Combine(root, "manca"), "x") && !Shield.Look(Path.GetPathRoot(root), "") && !Shield.Look(make(new[] { "Gioco.exe" }), "C:\\a|b<>\\x.exe"));
            var yes = make(new[] { @"BattlEye\BEService_x64.exe" }); Func<string, string, Game> game = (source, title) => new Game { Id = "prova-" + source + title.Length, Title = title, Source = source, Folder = yes }; check("BattlEye: un gioco normale si", Shield.BattlEye(game("Steam", "Prova"))); check("BattlEye: giochi Riot, FiveM, Roblox e Minecraft mai guardati", !Shield.BattlEye(game("Riot", "VALORANT")) && !Shield.BattlEye(game("Epic Games", "League of Legends")) && !Shield.BattlEye(game("FiveM", "FiveM")) && !Shield.BattlEye(game("Roblox", "Roblox")) && !Shield.BattlEye(game("Minecraft", "Minecraft")) && !Shield.BattlEye(null));
            var big = make(new[] { "Gioco.exe" }); for (int i = 0; i < 2500; i++) Directory.CreateDirectory(Path.Combine(big, "d" + i / 60, "e" + i)); var w = Stopwatch.StartNew(); Shield.Look(big, ""); check("BattlEye: cartella con 2500 sottocartelle: " + w.ElapsedMilliseconds + " ms", w.ElapsedMilliseconds < 2000);
        }
        // Le due voci NVIDIA tenute in memoria: stesso comportamento del driver, senza toccarlo. factory = valore di fabbrica della voce "coda".
        internal static Mod Two(string id, object[] at, Func<int?> factory)
        {
            Func<string, int, Slot> slot = (name, i) => new Slot { Id = name, On = 1, Off = null, Is = v => Values.Same(v, 1), Allowed = v => false, Get = () => at[i], Put = v => at[i] = v ?? (i == 1 ? (object)factory() : null), Like = (x, y) => Values.Same(x, y) || x is int && y == null && i == 1 && factory() == (int)x };
            return new Mod { Id = "nvidia|" + id, Group = "Giochi", Title = "Scheda video pronta per Prova", Info = "Due voci", Slots = new[] { slot("potenza", 0), slot("coda", 1) } };
        }
        static void Queue(Action<string, bool> check)
        {
            const string id = "prova-battleye"; int? fac = null; var at = new object[2]; Func<Mod> old = () => Two(id, at, () => fac), mod = () => Drs.Guarded(Two(id, at, () => fac), "Prova", ""); Func<string> state = () => (at[0] ?? "niente") + " " + (at[1] ?? "niente"); Func<int> notes = () => Store.All().Count(k => k.Id == "nvidia|" + id); Action<object, object> start = (p, q) => { Store.Forget("nvidia|" + id); at[0] = p; at[1] = q; fac = null; };
            try
            {
                start(null, null); var m = mod(); check("BattlEye: la bassa latenza non si propone", m.Slots.Length == 1 && m.Slots[0].Id == "potenza" && !Drs.Sheds(m) && !m.IsOn() && m.Info.Contains("BattlEye")); m.Set(true); check("BattlEye: accendendo si mette solo la velocita piena (" + state() + ")", state() == "1 niente" && mod().IsOn() && notes() == 1); mod().Restore(); check("BattlEye: e si annulla", state() == "niente niente" && notes() == 0);
                start(null, null); old().Set(true); m = mod(); check("BattlEye: chi l'aveva dalla versione di prima riceve la proposta di toglierla", state() == "1 1" && Drs.Sheds(m) && !m.IsOn() && m.Title.StartsWith("Togli la bassa latenza")); m.Set(true); check("BattlEye: tolta, il resto rimane (" + state() + ")", state() == "1 niente" && m.IsOn() && notes() == 1 && mod().IsOn() && !Drs.Sheds(mod()) && mod().Slots.Length == 1); int alone = old().Restore(); /* la Cronologia annulla con le due voci di sempre */ check("BattlEye: poi l'annullo di sempre rimette tutto com'era", alone == 0 && state() == "niente niente" && notes() == 0);
                start(null, null); old().Set(true); int left = old().Restore(); check("BattlEye: annullando dalla Cronologia prima di toglierla tornano tutte e due", left == 0 && state() == "niente niente" && notes() == 0);
                start(null, null); var hand = new Nv { Queued = true }; bool by = Shield.ByHand(id, hand); old().Set(true); check("BattlEye: \"non l'ho messa io\" solo se e vero", by && !Shield.ByHand(id, hand) && !Shield.ByHand(id, null) && !Shield.ByHand(id, new Nv()));
                start(null, 2); old().Set(true); mod().Set(true); check("BattlEye: se prima c'era un altro valore torna quello (" + state() + ")", state() == "1 2" && notes() == 1);
                start(null, 1); m = mod(); m.Set(true); string on = state(); mod().Restore(); check("BattlEye: quella messa dalla persona non si tocca mai", m.Slots.Length == 1 && on == "1 1" && state() == "niente 1" && notes() == 0);
                start(null, null); old().Set(true); at[1] = null; m = mod(); bool shed = Drs.Sheds(m); m.Set(true); check("BattlEye: gia tolta a mano, nessuna proposta e nessun errore", !shed && m.IsOn() && state() == "1 niente" && notes() == 1 && mod().Slots.Length == 1);
                start(null, null); old().Set(true); at[1] = null; left = old().Restore(); check("BattlEye: gia tolta a mano, e l'annullo dalla Cronologia riesce", left == 0 && state() == "niente niente" && notes() == 0);
                start(null, null); old().Set(true); at[0] = null; mod().Set(true); check("BattlEye: togliendola non si riaccende quello che la persona aveva spento (" + state() + ")", state() == "niente niente" && notes() == 0);
                start(null, null); old().Set(true); fac = 1; m = mod(); check("BattlEye: se e NVIDIA a volerla di fabbrica non si propone di toglierla", !Drs.Sheds(m) && m.IsOn()); m.Restore(); check("BattlEye: e l'annullo riesce lo stesso", state() == "niente 1" && notes() == 0);
                start(null, null); m = old(); m.Set(true); check("senza BattlEye le voci restano due, come sempre", state() == "1 1" && !Drs.Sheds(m) && notes() == 2); m.Restore(); check("e si annullano", state() == "niente niente" && notes() == 0);
            }
            finally { start(null, null); }
        }
    }

    public partial class MainUi
    {
        // Le pagine con le frasi nuove. Le voci NVIDIA sono finte: si guarda la pagina, il driver non si tocca.
        async Task Texts(Photos f)
        {
            ProvaTesti.Run((s, ok) => f.Check(s, ok), s => f.Note(s)); string month = Store.Pref("fivem-enhanced", ""); var had = gameId;
            try
            {
                Func<List<string>> read = () => { var l = new List<TextBlock>(); Buttons(page.Child, l); return l.Select(x => x.Text).ToList(); };
                if (Game.All().Any(g => g.Id == "fivem"))
                {
                    gameId = "fivem"; level = "fps"; Store.SetPref("fivem-enhanced", DateTime.Now.ToString("yyyyMM", CultureInfo.InvariantCulture)); Go("dentro"); await Quiet(); f.Check("pagina di FiveM: l'avviso su Enhanced si vede", read().Any(x => x.Contains("hai usato FiveM con GTA V Enhanced"))); await f.Shot("113-fivem-avviso"); await Long(f, "113-fivem-avviso");
                    Store.SetPref("fivem-enhanced", null); Go("dentro"); await Quiet(); f.Check("pagina di FiveM: senza Enhanced l'avviso non c'e", !read().Any(x => x.Contains("hai usato FiveM con GTA V Enhanced")));
                }
                else f.Note("(FiveM non c'e: avviso non provato nella pagina)");
                foreach (var g in Game.All().Where(x => x.Id == "fivem" || Shield.BattlEye(x)).Take(3)) { gameId = g.Id; Go("ritardo"); await Quiet(); bool be = Drs.Here && Shield.BattlEye(g); var mine = await Task.Run(() => Quick(g)); var line = read().FirstOrDefault(x => x.Contains("AMD Anti-Lag")); f.Check("Input lag di " + g.Title + ": il consiglio giusto per questo gioco", line == Shield.Lag(be, mine)); scroll.ScrollToEnd(); await f.Shot("116-ritardo-" + (be ? "battleye" : "fivem")); }
                var gta = Game.All().FirstOrDefault(g => Recipe.NewGta(g.Id, g.Title)); if (gta != null) { gameId = gta.Id; Go("dentro"); await Quiet(); f.Check("pagina di GTA V Enhanced: parla di ray tracing e non di MSAA", read().Any(x => x.Contains("ray tracing")) && !read().Any(x => x.Contains("MSAA"))); await f.Shot("114-gta-enhanced"); await Long(f, "114-gta-enhanced"); }
                const string id = "prova-pagina"; var at = new object[2]; Func<Mod> two = () => ProvaTesti.Two(id, at, () => null); two().Set(true); var shed = Drs.Guarded(two(), "Gioco di prova", ""); var p = NewPage("Prova", null); CardRows(p, new Boost { Card = shed, Guarded = true, Shed = Drs.Sheds(shed) }); shed.Set(true); var calm = Drs.Guarded(two(), "Gioco di prova", ""); CardRows(p, new Boost { Card = calm, CardOn = calm.IsOn(), Guarded = true }); CardRows(p, new Boost { Guarded = true, Yours = true }); await Quiet(); await f.Shot("115-battleye");
                var said = read(); f.Check("pagina con BattlEye: togliere, lasciare e avvisare, ognuno con la sua frase", said.Contains(Shield.Off("Gioco di prova")) && said.Any(x => x.StartsWith(Shield.One)) && said.Contains(Shield.Yours[0]) && at[1] == null); calm.Restore(); f.Check("pagina con BattlEye: dopo la prova non resta niente", at[0] == null && !calm.Touched);
            }
            finally { Store.SetPref("fivem-enhanced", month.Length == 0 ? null : month); gameId = had; Store.Forget("nvidia|prova-pagina"); }
        }
    }
}
#endif
