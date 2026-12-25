#if PROVA
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace OkCapoApp
{
    // Menu, caricamenti e partita: diari finti, con dentro anche nomi e indirizzi finti che non devono restare da nessuna parte.
    static class ProvaCampo
    {
        static readonly CultureInfo In = CultureInfo.InvariantCulture; const string Nick = "PippoSegreto", Ip = "203.0.113.77";
        static string dir;
        static string Put(string file, string text, DateTime wrote) { var f = Path.Combine(dir, file); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, text, new UTF8Encoding(false)); File.SetLastWriteTime(f, wrote); return f; }
        // Un diario di Rocket League: ogni voce, secondi dall'avvio e mappa. Una mappa vuota chiude il gioco.
        static string Rocket(DateTime t0, params object[] steps)
        {
            var s = new StringBuilder("Log: Log file open, " + t0.ToString("dd/MM/yyyy HH:mm:ss", In) + "\r\n"); for (int i = 0; i < steps.Length; i += 2)
            {
                double at = Convert.ToDouble(steps[i], In); var map = (string)steps[i + 1]; Func<double, string> p = x => "[" + x.ToString("0000.00", In) + "] "; if (map == "") { s.Append(p(at) + "Log: appRequestExit(0)\r\n" + p(at + 9) + "Exit: Exiting.\r\n" + p(at + 9) + "Log: Log file closed, x\r\n"); continue; }
                s.Append(p(at) + "Log: LoadMap: " + (map.StartsWith("MENU") ? map + "?Name=" + Nick : Ip + ":7777/" + map + "?Name=" + Nick) + "\r\n" + p(at + 1.2) + "Log: Bringing World " + map + ".TheWorld up for play (0) at " + t0.AddSeconds(at + 1.2).ToString("yyyy.MM.dd-HH.mm.ss", In) + "\r\n" + p(at + 1.6) + "Log: Bringing up level for play took: 0.21\r\n" + p(at + 2) + "Log: " + Nick + " LoadMap: finto\r\n");
            }
            return s.ToString();
        }
        static string Stamp(DateTime t) { return "[" + t.ToString("yyyy.MM.dd-HH.mm.ss:fff", In) + "][ 77]"; }
        static string World(DateTime local, double shift, string map) { return Stamp(local.AddHours(shift)) + "LogLoad: LoadMap: " + map + "?Name=" + Nick + "\r\n" + Stamp(local.AddHours(shift).AddSeconds(3)) + "LogWorld: Bringing World " + map + "." + map.Substring(map.LastIndexOf('/') + 1) + " up for play (max tick rate 120) at " + local.AddSeconds(3).ToString("yyyy.MM.dd-HH.mm.ss", In) + "\r\n"; }
        // Una partita finta secondo per secondo: how dice gli FPS di quel secondo, 0 = gioco non davanti.
        static FpsMeter Play(DateTime t0, int seconds, Func<int, double> how)
        {
            var m = new FpsMeter(); for (int i = 0; i < seconds; i++) { double fps = how(i); if (fps < 1) continue; int n = (int)Math.Round(fps); m.Feed(7, Enumerable.Repeat((int)(1e6 / n), n).ToList(), t0.AddSeconds(i + 1.3)); if (fps < 15) m.Hitch(7, t0.AddSeconds(i + 1), 300); } return m;
        }
        static Game G(string title, string source = "Steam", string folder = null) { return new Game { Id = "prova:" + title.Replace(" ", ""), Title = title, Source = source, Folder = folder }; }
        static bool Near(double a, double b, double e) { return Math.Abs(a - b) <= e; }

        public static void Run(Action<string, bool> check)
        {
            dir = Path.Combine(Store.Dir, "diari-finti"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Field.Away = dir; try { All(check); } finally { Field.Away = null; try { Directory.Delete(dir, true); } catch (IOException) { } }
        }
        // I diari veri di questo PC: si stampano solo gli orari e se era menu, caricamento o partita. Sola lettura.
        public static void Real(string to, string away)
        {
            Field.Away = away;
            var o = new StringBuilder(); foreach (var g in Game.All().Where(x => !x.IsRiot))
            {
                var f = Field.For(g, new DateTime(2020, 1, 2)); if (f == null) { o.AppendLine(g.Title + ": non lo so"); continue; } var w = System.Diagnostics.Stopwatch.StartNew(); var c = f.End(); var p = f.All; o.AppendLine(g.Title + ": letto in " + w.ElapsedMilliseconds + " ms, " + (c == null ? "niente diario" : c.Match.Count + " pezzi di partita, " + c.Match.Where(x => x[1] < double.MaxValue).Sum(x => x[1] - x[0]).ToString("0", In) + " secondi"));
                foreach (var x in p) o.AppendLine("   " + new DateTime(2020, 1, 1).AddSeconds(x[0]).ToString("dd/MM HH:mm:ss", In) + "  " + new[] { "menu", "carica", "PARTITA", "chiuso" }[(int)x[2]]);
            }
            File.WriteAllText(to, o.ToString());
        }
        static void All(Action<string, bool> check)
        {
            Func<string, int> k = Field.Kind; check("i menu si riconoscono dalla mappa", new[] { "MENU_Main_p?x", "/Game/Maps/Frontend.Frontend up", "/Game/NWX/Maps/Menu_StartScreen", "/Game/X/L_Mars_menu", "/Game/Maps/MainMenuMap", "/Game/Maps/InitialBlankMap?Name=a", "/Game/Entry" }.All(x => k(x) == Field.Menu));
            check("le mappe vere non passano per menu", new[] { "1.2.3.4:7/Farm_GRS_P?Name=Menu", "EuroStadium_P", "/Game/Menu/Maps/Arena", "/Vega_Map/Maps/Vega_Terrain.Vega_Terrain up", "/Game/Maps/LoadingDock", "/Game/Maps/Monument", "/Game/Maps/SentryTown", "/Game/Maps/StartingZone" }.All(x => k(x) == Field.Play)); check("il passaggio fra due partite e un caricamento", k("JoinGameTransition.TheWorld up") == Field.Load && k("/Game/TransitionMap") == Field.Load);

            // ---- Rocket League: menu, partita, menu, partita, menu. Nei menu gli FPS sono altissimi, nei caricamenti quasi zero.
            var now = DateTime.Now; var t0 = now.AddSeconds(-1000); var rl = G("Rocket League"); const string Log = @"Documenti\My Games\Rocket League\TAGame\Logs\Launch.log";
            Func<int, double> two = i => i < 60 ? 240 : i < 63 ? 4 : i < 360 ? i == 200 ? 70 : 165 : i < 364 ? 6 : i < 460 ? 240 : i < 464 ? 5 : i < 760 ? 165 : i < 763 ? 8 : 240;
            Put(Log, Rocket(t0, 0, "MENU_Main_p", 60, "JoinGameTransition", 61, "Farm_GRS_P", 360, "MENU_Main_p", 460, "mall_day_p", 760, "MENU_Main_p", 850, ""), now);
            using (var m = Play(t0, 850, two))
            {
                m.Field = Field.For(rl, t0); check("Rocket League: il pezzo aperto si dice solo alla fine", m.Field.Now == -1 && !m.Field.Idle); Store.SetPref("solo-partita-dal|" + rl.Id, null); var r = Session.Keep(m, new Brake(), null, rl, true); var t = Trail.Load(rl.Id); var l = Left.Load(r);
                check("Rocket League: media solo in partita (" + (r == null ? "niente" : r.Average.ToString("0.0", In)) + ")", r != null && Near(r.Average, 165, 1)); check("Rocket League: niente caricamenti nei momenti peggiori (" + (r == null ? 0 : r.Low).ToString("0", In) + ")", r != null && r.Low > 60);
                check("Rocket League: il calo vero resta (" + (t == null ? 0 : t.Worst).ToString("0", In) + ")", t != null && Near(t.Worst, 70, 1)); check("Rocket League: due partite, un taglio", l != null && l.Cuts.Count == 1 && Near(l.Cuts[0], 292, 6)); check("Rocket League: quanto e rimasto fuori (" + (l == null ? 0 : l.Away).ToString("0", In) + ")", l != null && Near(l.Away, 262, 15) && Left.Say(rl.Id, l).Contains("4 minuti"));
                check("Rocket League: il calo a meta partita non e colpa dell'inizio", Drop.Load(rl.Id).All(d => d.Cause != "inizio")); check("da qui il confronto riparte", Matches.Pure(rl.Id) > DateTime.MinValue && Matches.Pure(rl.Id) <= r.When);
            }
            using (var m = Play(t0, 850, two)) { var r = Session.Keep(m, new Brake(), null, rl, true); check("senza diario si conta tutto come prima, e lo si dice (" + r.Average.ToString("0", In) + ")", r.Average > 180 && Left.Load(r) == null && Left.Say(rl.Id, null).Contains("anche menu")); check("e quella partita non entra nel confronto", Matches.Compare(Matches.All().Where(x => x.Game == rl.Id)).With == 1); }
            using (var m = Play(t0, 850, i => two(i) + 0)) { for (int i = 0; i < 850; i++) if (two(i) < 15) continue; m.Field = Field.For(rl, t0); m.Within = m.Field.End().Match; DateTime a; check("gli scatti dei caricamenti non sono scatti", m.Pauses(out a).Count == 0 && m.Hitches == 0); m.Within = null; check("prima invece si contavano", m.Pauses(out a).Count > 5); }

            // ---- solo menu: nessun numero, e si spiega
            Put(Log, Rocket(t0, 0, "MENU_Main_p", 850, ""), now); int had = Matches.All().Count; using (var m = Play(t0, 850, i => 240)) { m.Field = Field.For(rl, t0); check("sempre nel menu: nessuna media inventata", Session.Keep(m, new Brake(), null, rl, true) == null && Matches.All().Count == had && Session.WasShort(rl.Id) && Session.WasMenu(rl.Id)); }
            // ---- si chiude di colpo: le ultime righe non ci sono, e la partita non si butta
            Put(Log, Rocket(t0, 0, "MENU_Main_p"), t0.AddSeconds(30)); using (var m = Play(t0, 850, i => 165)) { m.Field = Field.For(rl, t0); var r = Session.Keep(m, new Brake(), null, rl, true); check("chiuso di colpo: si conta tutto, non si butta la partita", r != null && Left.Load(r) == null && !Session.WasShort(rl.Id)); }
            // ---- un diario vecchio non c'entra con la partita di adesso
            Put(Log, Rocket(t0.AddDays(-1), 0, "MENU_Main_p", 60, "Farm_GRS_P"), t0.AddDays(-1).AddSeconds(90)); check("un diario di ieri non si usa", Field.For(rl, t0).End() == null);

            // ---- il diario cresce mentre si legge, si interrompe a meta riga, e poi il gioco si riapre con un diario nuovo
            {
                string whole = Rocket(t0, 0, "MENU_Main_p", 60, "Farm_GRS_P", 400, ""); int half = whole.IndexOf("Bringing World Farm", StringComparison.Ordinal) + 9; var f = Put(Log, whole.Substring(0, half), now); var c = Field.For(rl, t0); c.Read(); File.AppendAllText(f, whole.Substring(half), new UTF8Encoding(false)); File.SetLastWriteTime(f, now); c.Read(); var one = c.End();
                check("una riga a meta si legge intera la volta dopo", one != null && one.Match.Count == 1 && Near(one.Match[0][1] - one.Match[0][0], 333, 3)); File.Delete(f); Put(Log, Rocket(t0.AddSeconds(420), 0, "MENU_Main_p", 30, "mall_day_p", 300, ""), now); var both = c.End(); check("il gioco si riapre: valgono tutti e due i diari", both != null && both.Match.Count == 2 && Near(both.Match[1][0] - Drop.Clock(t0), 420 + 30 + 1.6 + 5, 1.5));
            }

            // ---- Fortnite, con gli orari di una partita vera: atrio, caricamento, partita, ritorno. Il diario e nell'ora di Greenwich.
            var fn = G("Fortnite", "Epic Games"); var f0 = now.AddSeconds(-900); double utc = -TimeZoneInfo.Local.GetUtcOffset(now).TotalHours; Func<double, string, string> veil = (s, w) => Stamp(f0.AddHours(utc).AddSeconds(s)) + "LogFortLoadingScreen: " + w + " loading screen when 'IsShowingInitialLoadingScreen()' is false.\r\n";
            string fort = "Log file open, 12/25/26 09:04:45\r\n" + World(f0, utc, "/Game/Maps/Frontend") + veil(9, "Showing") + veil(14, "Hiding") + veil(205, "Showing") + World(f0.AddSeconds(206), utc, "/Vega_Map/Maps/Vega_Terrain") + veil(228, "Hiding") + Stamp(f0.AddHours(utc).AddSeconds(300)) + "LogChat: " + Nick + ": LogLoad: LoadMap: /Game/Maps/Frontend\r\n";
            var ff = Put(@"Local\FortniteGame\Saved\Logs\FortniteGame.log", fort, now); var live = Field.For(fn, f0); live.Read(); check("Fortnite: in partita lo so mentre succede, e la chat non mi inganna", live.Now == Field.Play && !live.Idle); File.AppendAllText(ff, veil(819, "Showing")); live.Read(); check("Fortnite: anche quando sta caricando", live.Now == Field.Load && live.Idle); File.AppendAllText(ff, World(f0.AddSeconds(820), utc, "/Game/Maps/Frontend") + veil(825, "Hiding")); live.Read(); check("Fortnite: e quando torno nel menu", live.Now == Field.Menu);
            using (var m = Play(f0, 860, i => i < 205 ? 118 : i < 228 ? 5 : i < 819 ? 170 : i < 826 ? 9 : 120)) { m.Field = live; var r = Session.Keep(m, new Brake(), null, fn, true); check("Fortnite: conta solo la partita (" + (r == null ? "niente" : r.Average.ToString("0", In) + ", peggiori " + r.Low.ToString("0", In) + ", " + r.Seconds.ToString("0", In) + " secondi") + ")", r != null && Near(r.Average, 170, 1) && Near(r.Low, 170, 2) && Near(r.Seconds, 585, 6)); }

            // ---- un gioco Unreal qualsiasi, con il diario nell'ora del posto invece che di Greenwich
            var root = Path.Combine(dir, "Giochi", "Prova"); Directory.CreateDirectory(Path.Combine(root, @"Isola\Binaries\Win64")); Directory.CreateDirectory(Path.Combine(root, @"Engine\Binaries\Win64")); var un = G("Isola", "Steam", root); check("Unreal: il nome del gioco si trova dalla cartella", Field.Projects(root).SequenceEqual(new[] { "Isola" }) && Field.Projects(Path.Combine(root, @"Isola\Binaries\Win64")).SequenceEqual(new[] { "Isola" }));
            foreach (double zone in new[] { utc, 0.0 }) { Put(@"Local\Isola\Saved\Logs\Isola.log", World(f0, zone, "/Game/Maps/MainMenu") + World(f0.AddSeconds(100), zone, "/Game/Maps/Spiaggia") + Stamp(f0.AddHours(zone).AddSeconds(104)) + "LogWorld: Bringing World /Temp/Untitled_1.Mare up for play (max tick rate 199) at " + f0.AddSeconds(104).ToString("yyyy.MM.dd-HH.mm.ss", In) + "\r\n" + Stamp(f0.AddHours(zone).AddSeconds(800)) + "LogExit: Exiting.\r\n", now); var c = Field.For(un, f0).End(); check("Unreal: orari giusti, diario " + (zone == 0 ? "locale" : "di Greenwich"), c != null && c.Match.Count == 1 && Near(c.Match[0][0] - Drop.Clock(f0), 108, 0.1) && Near(c.Match[0][1] - Drop.Clock(f0), 800, 0.1)); }
            Put(@"Local\Isola\Saved\Logs\Isola.log", World(f0, utc, "/Game/Maps/MainMenu"), now); using (var m = Play(f0, 800, i => 100)) { m.Field = Field.For(un, f0); var r = Session.Keep(m, new Brake(), null, un, true); check("Unreal: se non so dov'e la partita, conto tutto come prima", r != null && Left.Load(r) == null && r.Seconds > 700); }

            // ---- FiveM: il conto parte quando si entra nel server
            var fm = new Game { Id = "fivem", Title = "FiveM", Source = "FiveM" }; Func<double, string> ms = x => "[" + (x * 1000).ToString("0", In).PadLeft(10) + "] [         FiveM]             MainThrd/ ";
            Put(@"Local\FiveM\FiveM.app\logs\CitizenFX_log_2026-12-25T000000.log", ms(0.4) + "--- BEGIN LOGGING AT " + f0.AddHours(utc).ToString("ddd MMM", In) + " " + f0.AddHours(utc).Day.ToString(In).PadLeft(2) + f0.AddHours(utc).ToString(" HH:mm:ss yyyy", In) + " ---\r\n" + ms(100) + "HostState transitioning from HS_IDLE to HS_LOADED\r\n" + ms(103) + "HostState transitioning from HS_HOSTING_NET_GAME to HS_HOSTED\r\n" + ms(104) + Nick + " " + Ip + "\r\n", now);
            using (var m = Play(f0, 860, i => i < 100 ? 60 : i < 110 ? 3 : i < 240 ? 45 : 110)) { m.Field = Field.For(fm, f0); m.Field.Read(); check("FiveM: so quando sei nel server", m.Field.Now == Field.Play); var r = Session.Keep(m, new Brake(), null, fm, true); var l = Left.Load(r); check("FiveM: menu e connessione fuori (" + (l == null ? "niente" : l.Away.ToString("0", In)) + ")", l != null && Near(l.Away, 124, 6) && Left.Say("fivem", l).StartsWith("Solo dentro il server")); check("FiveM: il primo minuto nel server resta segnato come inizio", m.Warm == 180); }

            // ---- Fall Guys e Roblox: righe come quelle dei diari veri. Il primo scrive l'ora senza il giorno.
            var fg = G("Fall Guys", "Epic Games"); Func<double, string, string> turn = (s, w) => f0.AddHours(utc).AddSeconds(s).ToString("HH:mm:ss.fff", In) + ": [GameStateMachine] Replacing FGClient.StateX with FGClient.State" + w + "\r\n"; Put(@"LocalLow\Mediatonic\FallGuys_client\Player.log", "Initialize engine version: 2022\r\n" + turn(5, "MainMenu") + turn(60, "Matchmaking") + turn(70, "GameLoading") + turn(90, "GameInProgress") + turn(400, "QualificationScreen") + turn(410, "GameLoading") + turn(430, "GameInProgress") + turn(700, "RewardScreen") + turn(710, "MainMenu"), now);
            { var c = Field.For(fg, f0); c.Read(); var e = c.End(); check("Fall Guys: due giri, senza attese e classifica", c.Now == Field.Menu && e != null && e.Match.Count == 2 && Near(e.Match[0][0] - Drop.Clock(f0), 95, 0.1) && Near(e.Match[1][1] - Drop.Clock(f0), 700, 0.1)); }
            { var night = now.Date.AddMinutes(2); double z = -TimeZoneInfo.Local.GetUtcOffset(night).TotalHours; var wrote = DateTime.SpecifyKind(now.ToUniversalTime().Date.AddMinutes(3), DateTimeKind.Utc).ToLocalTime(); Put(@"LocalLow\Mediatonic\FallGuys_client\Player.log", "23:50:00.000: [GameStateMachine] Replacing FGClient.StateX with FGClient.StateGameInProgress\r\n00:02:30.000: [GameStateMachine] Replacing FGClient.StateGameInProgress with FGClient.StateMainMenu\r\n", wrote); var e = Field.For(fg, wrote.AddMinutes(-20)).End(); check("Fall Guys: una partita a cavallo della mezzanotte", e != null && e.Match.Count == 1 && Near(e.Match[0][1] - e.Match[0][0], 745, 0.1)); }
            var rb = new Game { Id = "roblox", Title = "Roblox", Source = "Roblox" }; Func<double, string, string> iso = (s, w) => f0.AddHours(utc).AddSeconds(s).ToString("yyyy-MM-ddTHH:mm:ss.fff", In) + "Z," + s.ToString("0.000000", In) + ",488c,6 [FLog::" + w + " " + Nick + " " + Ip + "\r\n"; Put(@"Local\Roblox\logs\0.700.0_20261225T000000Z_Player_ABCDE_last.log", iso(20, "Output] ! Joining game") + iso(25, "Network] serverId:") + iso(30, "Output] " + Nick + ": ! Joining game") + iso(500, "SingleSurfaceApp] leaveUGCGameInternal") + iso(501, "Network] Time to disconnect"), now);
            Put(@"Local\Roblox\logs\0.700.0_20261225T000000Z_Player_FEDCB_CrashHandler_last.log", "altro", now.AddSeconds(5)); // questo non e il diario del gioco, anche se e piu nuovo
            { var c = Field.For(rb, f0); c.Read(); var e = c.End(); check("Roblox: solo dentro l'esperienza", c.Now == Field.Menu && e != null && e.Match.Count == 1 && Near(e.Match[0][0] - Drop.Clock(f0), 35, 0.1) && Near(e.Match[0][1] - Drop.Clock(f0), 500, 0.1)); }

            check("i giochi Riot non si guardano mai", Field.For(new Game { Id = "riot:valorant", Title = "VALORANT", Source = "Riot", Folder = root }) == null && Field.For(new Game { Id = "epic:v", Title = "VALORANT", Source = "Epic Games", Folder = root }) == null); check("un gioco che non scrive niente: non lo so", Field.For(G("Sconosciuto", "Steam", dir)) == null && Field.For(null) == null);
            var saved = Directory.GetFiles(Store.Dir, "*", SearchOption.TopDirectoryOnly).Select(x => { try { return File.ReadAllText(x); } catch (IOException) { return ""; } }).ToList(); check("nomi e indirizzi del diario non restano da nessuna parte (" + saved.Count + " file)", saved.Count > 1 && saved.All(x => x.IndexOf(Nick, StringComparison.Ordinal) < 0 && x.IndexOf(Ip, StringComparison.Ordinal) < 0 && x.IndexOf("Farm_GRS", StringComparison.Ordinal) < 0));

            // ---- il freno si guarda solo in partita, e il confronto non mischia partite vecchie e nuove
            var real = Sight.Read; try { var b = new Brake(); int use = 30; Sight.Read = () => new Sight { Percent = use, Temp = 60 }; for (int i = 0; i < 20; i++) b.Look(); double cut = Drop.Clock(DateTime.Now); System.Threading.Thread.Sleep(40); double from = Drop.Clock(DateTime.Now); use = 97; for (int i = 0; i < 8; i++) b.Look(); check("con i menu dentro il freno sembrava un altro", b.Card == 30); b.Only(new List<double[]> { new[] { from, double.MaxValue } }); check("solo in partita si vede quello vero", b.Card == 97); b.Only(new List<double[]> { new[] { 0.0, 1.0 } }); check("se in partita ho guardato troppo poco, tengo tutto", b.Card == 97); } finally { Sight.Read = real; }
            var mix = Enumerable.Range(0, 12).Select(i => new FpsResult { Game = "prova:misto", When = now.AddDays(-20 + i), Average = 100 + i % 3, Low = 50 + i % 2, Seconds = 600, Boost = i % 2 == 0 }).ToList(); var was = Matches.Compare(mix); Store.SetPref("solo-partita-dal|prova:misto", now.AddDays(-14).ToString("yyyyMMddHHmmss", In)); var v = Matches.Compare(mix); check("il confronto riparte dalle partite contate allo stesso modo", was.With + was.Without == 12 && v.With + v.Without == 6); Store.SetPref("solo-partita-dal|prova:misto", null);
        }
    }

    public partial class MainUi
    {
        async Task FieldTour(Photos f)
        {
            Inside(false); await Quiet(); var g = Game.All().FirstOrDefault(x => x.Title.StartsWith("Rocket League", StringComparison.OrdinalIgnoreCase)) ?? Game.All().First(x => !x.IsRiot); gameId = g.Id; level = "fps"; Store.SetPref("misura-fps", "si"); var rnd = new Random(3);
            var line = Enumerable.Range(0, 905).Select(i => new[] { 1.0, i == 511 ? 92 : 163 + 6 * Math.Sin(i / 30.0) + rnd.Next(-5, 6), Drop.Clock(DateTime.Now.AddSeconds(i - 1200)) }).ToList(); var t = Trail.From(line, 0); t.Save(g.Id); foreach (var d in t.Drops) d.Cause = "gioco"; Drop.Save(g.Id, t.Drops);
            var r = new FpsResult { Game = g.Id, Average = 163, Low = 118, Seconds = 905, State = "limite", Boost = true, Card = 41, When = DateTime.Now }; Matches.Add(r); Left.Save(g.Id, r.When, 372, new[] { 301.0, 608 }); Go("gioca"); await Quiet(); await f.Shot("90-solo-partita"); Go("partita"); await Quiet(); await f.Shot("91-solo-partita-dettagli"); Left.Forget(g.Id); Go("gioca"); await Quiet(); await f.Shot("92-tutto-insieme");
            Store.SetPref("corta|" + g.Id, DateTime.Now.ToString("yyyyMMddHHmm") + "m"); Go("gioca"); await Quiet(); await f.Shot("93-solo-menu"); Store.SetPref("corta|" + g.Id, null);
            var had = Latest.Ask; string home = "https://github.com/okcapo-app/OkCapo/releases/tag/v", mine = Latest.Mine.ToString(2); int asked = 0; try
            {
                Latest.Wish = "no"; Store.SetPref("versione-guardata", null); Go("impostazioni"); await Quiet(); await f.Shot("94-cerca-adesso"); Latest.Ask = () => { asked++; return home + mine; }; await Search(); f.Check("Cerca adesso: vale anche con l'avviso spento, e dice che e l'ultima", asked == 1 && status.Text.Contains("l'ultima") && Latest.Wish == "no" && Latest.Seen > DateTime.Now.AddMinutes(-2)); Latest.Ask = () => { asked++; return null; }; await Search(); f.Check("Cerca adesso: se GitHub non risponde lo dice", asked == 2 && status.Text.Contains("non mi ha risposto"));
                Latest.Ask = () => { asked++; return home + "99.9"; }; var s = Search(); await Asked(); f.Check("Cerca adesso: la versione nuova si offre subito", asked == 3 && asking != null && askTitle.Text.Contains("99.9")); await f.Shot("95-trovata"); Answer(false); await s; await Search0(f);
            }
            finally { Latest.Ask = had; Store.SetPref("versione-nuova", null); Store.SetPref("versione-guardata", null); Latest.Forget(); }
        }
        async Task Search0(Photos f) { ShowWho(); await Quiet(); var said = new List<System.Windows.Controls.TextBlock>(); Buttons(who.Child, said); f.Check("il numero della versione si vede nel menu", said.Any(x => x.Text == "OkCapo " + Latest.Mine.ToString(2))); }
    }
}
#endif
