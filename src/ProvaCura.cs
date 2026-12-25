#if PROVA
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace OkCapoApp
{
    public partial class MainUi
    {
        // La 4.5: freni, consigli corretti, rimedi dopo la partita, diario del PC, piano completo.
        async Task Cures(Photos f)
        {
            ProvaRapporto.Run((s, ok) => f.Check(s, ok), s => f.Note(s));
            // ---- schermo: gli Hz si dicono giusti, e la risoluzione non e mai un errore
            f.Check("schermo: 59, 143 e 239 si dicono 60, 144 e 240", Displays.Nice(59) == 60 && Displays.Nice(143) == 144 && Displays.Nice(239) == 240 && Displays.Nice(144) == 144 && Displays.Nice(72) == 72);
            f.Check("FiveM a schermo intero: si dice solo se lo schermo puo dare di piu, e senza toccare la risoluzione", Scanner.RateSay(60, 144) != null && Scanner.RateSay(60, 144)[1].Contains("La risoluzione lasciala") && Scanner.RateSay(144, 144) == null && Scanner.RateSay(143, 144) == null && Scanner.RateSay(0, 144) == null);
            { var all = Displays.All(); if (all.Count > 0) { var s = Displays.ForGame(all, "prova-mai-vista"); Store.SetPref("schermo-di|prova-vista", all.Last().Device); f.Check("schermo del gioco: quello segnato, altrimenti il principale", s != null && Displays.ForGame(all, "prova-vista").Device == all.Last().Device); Store.SetPref("schermo-di|prova-vista", null); } }
            // ---- mouse, V-Sync, Resizable BAR, disco di GTA V
            f.Check("mouse: 1000 giri vanno bene, 8000 su FiveM si dicono", MouseMeter.Say(1000, true) != null && MouseMeter.Say(8000, true) != null && MouseMeter.Say(1000, true)[0] != MouseMeter.Say(8000, true)[0]); f.Note("mouse 8000: " + string.Join(" | ", MouseMeter.Say(8000, true)));
            f.Check("V-Sync: con G-SYNC non e un errore", Nv.SyncSay(true)[1].Contains("possono andare bene") && Nv.SyncSay(false)[1].StartsWith("Aggiunge ritardo") && Nv.SyncSay(null)[1].StartsWith("Se usi G-SYNC"));
            { const long shut = 256L << 20; f.Check("Resizable BAR: chi gioca solo a FiveM con NVIDIA non viene mandato nel BIOS", Scanner.WindowSays("x", shut, true, false, true, "NVIDIA GeForce RTX 3060", true).Level == Level.Info && Scanner.WindowSays("x", shut, true, false, true, "NVIDIA GeForce RTX 3060", false).Level == Level.Advice && Scanner.WindowSays("x", shut, true, false, true, "AMD Radeon RX 6700 XT", true).Level == Level.Advice && Scanner.WindowSays("x", 8L << 30, true, false, true, "NVIDIA", true).Level == Level.Ok); }
            f.Check("disco di GTA V: si dice sotto i 15 GB", Scanner.RoomSay(14L << 30) != null && Scanner.RoomSay(16L << 30) == null && Scanner.RoomSay(-1) == null);
            // ---- il giro nel BIOS
            {
                Func<int, int, long, long, string, Bios.Trip> trip = (a, b, c, d, e) => new Bios.Trip { Before = a, After = b, WideBefore = c << 20, WideAfter = d << 20, Aims = e };
                f.Check("BIOS: chi e entrato per altro non viene disturbato", trip(3600, 3600, 8192, 8192, "").Say() == null); f.Check("BIOS: memoria piu veloce", trip(2133, 3600, 256, 256, "mr").Say()[0].Contains("più veloce") && trip(2133, 3600, 256, 256, "mr").Say()[1].Contains("secondo giro")); f.Check("BIOS: Resizable BAR acceso", trip(3600, 3600, 256, 12288, "r").Say()[0].Contains("adesso è acceso")); f.Check("BIOS: ancora spento, senza spavento", trip(3600, 3600, 256, 256, "r").Say()[1].Contains("non si è rotto niente"));
            }
            // ---- freni del piano energetico, su un piano finto
            {
                var read = PlanBrake.Read; var write = PlanBrake.Write; var fake = new Dictionary<string, int>(); int first = -7; Func<string, string, int> get = (p, i) => { int v; return fake.TryGetValue(i, out v) ? v : first; };
                try
                {
                    PlanBrake.Read = (p, i) => i.StartsWith("bc5038f7") ? (fake.ContainsKey(i) ? fake[i] : 100) : fake.ContainsKey(i) ? fake[i] : i.StartsWith("be337238") ? 2 : 0; PlanBrake.Write = (p, i, n) => fake[i] = n;
                    f.Check("piano: senza freni non si dice niente", PlanBrake.Why() == null && PlanBrake.AsMod().IsOn()); foreach (var bad in new[] { "bc5038f7-23e0-4960-96da-33abaf5935ec=99", "75b0ae3f-bce0-45a7-8c89-c9611c25e100=3000", "be337238-0d82-4146-a960-4f3749d470c7=0", "5d76a2ca-e8c0-402f-a133-2158492d58ad=1" })
                    {
                        fake.Clear(); var x = bad.Split('='); fake[x[0]] = int.Parse(x[1]); string why = PlanBrake.Why(); var m = PlanBrake.AsMod(); bool off = !m.IsOn(); m.Set(true); bool on = PlanBrake.AsMod().IsOn() && PlanBrake.Why() == null; PlanBrake.AsMod().Set(false); f.Check("piano: freno trovato, tolto e rimesso com'era: " + why, why != null && off && on && fake[x[0]] == int.Parse(x[1]));
                    }
                }
                finally { PlanBrake.Read = read; PlanBrake.Write = write; foreach (var k in Store.All().Where(k => k.Id == PlanBrake.Id).ToList()) Store.Update(new Kept[0], new[] { k }); }
                // due piani frenati: ognuno ha la sua nota, e si annullano tutti e due
                try
                {
                    string mine = Native.ActivePlan(), other = "11111111-2222-3333-4444-555555555555"; var two = new Dictionary<string, int> { { mine, 99 }, { other, 90 } }; PlanBrake.Read = (p, i) => !two.ContainsKey(p) ? -1 : i.StartsWith("bc5038f7-23e0-4960-96da-33abaf5935ec") ? two[p] : i.StartsWith("be337238") ? 2 : i.StartsWith("bc5038f7") ? 100 : 0; PlanBrake.Write = (p, i, n) => { if (i.StartsWith("bc5038f7-23e0-4960-96da-33abaf5935ec")) two[p] = n; };
                    Store.Update(new[] { new Kept { Id = PlanBrake.Id, Slot = "massimo@" + other, Orig = other + "|90", Ours = other + "|100", When = DateTime.Now } }, new Kept[0]); two[other] = 100; bool off = !PlanBrake.AsMod().IsOn(); PlanBrake.AsMod().Set(true); f.Check("piano: due piani, si tocca solo quello in uso", off && two[mine] == 100 && two[other] == 100 && PlanBrake.AsMod().IsOn());
                    int left = PlanBrake.AsMod().Restore(); f.Check("piano: due piani, l'annullo rimette tutti e due", left == 0 && two[mine] == 99 && two[other] == 90 && !PlanBrake.AsMod().Touched); PlanBrake.AsMod().Set(true); Store.Update(new[] { new Kept { Id = PlanBrake.Id, Slot = "massimo@" + other, Orig = other + "|90", Ours = other + "|100", When = DateTime.Now } }, new Kept[0]); two.Remove(other); left = PlanBrake.AsMod().Restore(); f.Check("piano: uno cancellato nel frattempo non blocca l'annullo", left == 0 && two[mine] == 99 && !PlanBrake.AsMod().Touched);
                }
                finally { PlanBrake.Read = read; PlanBrake.Write = write; foreach (var k in Store.All().Where(k => k.Id == PlanBrake.Id).ToList()) Store.Update(new Kept[0], new[] { k }); } f.Note("piano vero di questo PC: " + (PlanBrake.Why() ?? "nessun freno"));
            }
            // ---- guasti conosciuti dei driver
            {
                var day = new DateTime(2026, 12, 25); Func<string, string, string, bool, int, int, string[]> say = (v, c, d, w, b, p) => Faults.For(v, c, d, w, b, p, day);
                f.Check("driver: 621.14 si, 621.40 no, 610.88 no", say("NVIDIA", "RTX 3060", "621.14", true, 26200, 9000) != null && say("NVIDIA", "RTX 3060", "621.40", true, 26200, 9000) == null && say("NVIDIA", "RTX 3060", "610.88", true, 26200, 9000) == null); f.Check("driver: AMD solo sulle schede e sui Windows giusti", say("AMD", "AMD Radeon RX 6700 XT", "25.9.1", false, 19045, 6000) != null && say("AMD", "AMD Radeon RX 6700 XT", "25.9.1", true, 26200, 9000) == null && say("AMD", "AMD Radeon RX 580", "26.12.0", true, 26200, 9000) == null && say("AMD", "AMD Radeon RX 7800 XT", "26.11.1", true, 26200, 9000) != null && say("AMD", "AMD Radeon RX 7800 XT", "26.12.1", true, 26200, 9000) == null);
                f.Check("driver: un numero strano non si confronta, e dopo la scadenza si tace", say("AMD", "AMD Radeon RX 7800 XT", "32.0.21025.1024", true, 26200, 9000) == null && say("NVIDIA", "RTX 3060", "", true, 26200, 9000) == null && Faults.For("NVIDIA", "RTX 3060", "621.14", true, 26200, 9000, new DateTime(2030, 1, 1)) == null);
            }
            // ---- scheda spenta, trucchi all'avvio, memoria di riserva
            f.Check("scheda spenta: si dice, ma non a batteria e non sui fissi", Scanner.HiddenSays("GeForce RTX 4060", null, true, false, 0).Level == Level.Advice && Scanner.HiddenSays(null, "GeForce RTX 4060", true, true, 0).Level == Level.Advice && Scanner.HiddenSays(null, "GeForce RTX 4060", true, true, 1).Level == Level.Info && Scanner.HiddenSays(null, "GeForce RTX 4060", false, true, 0).Level == Level.Ok && Scanner.HiddenSays(null, "GeForce RTX 4060", true, false, 0).Level == Level.Ok);
            f.Check("scheda spenta: le integrate con il nome da potente non ingannano", new[] { "NVIDIA GeForce RTX 3060", "AMD Radeon RX 580", "AMD Radeon RX 6700 XT", "AMD Radeon(TM) RX 6600M", "AMD Radeon RX Vega", "Intel(R) Arc(TM) A750 Graphics", "Intel(R) Arc(TM) B580 Graphics", "Intel(R) Arc(TM) Pro A60 Graphics" }.All(x => Asleep.Strong.IsMatch(x)) && new[] { "AMD Radeon(TM) RX Vega 11 Graphics", "Intel(R) Arc(TM) Graphics", "Intel(R) Arc(TM) 140V GPU (16GB)", "Intel(R) Arc(TM) B390 Graphics", "AMD Radeon(TM) RX Vega 10 Graphics", "AMD Radeon(TM) Graphics", "Intel(R) UHD Graphics 770" }.All(x => !Asleep.Strong.IsMatch(x)));
            f.Check("driver: se consuma il disco si cambia anche se i giochi vanno bene", Faults.For("NVIDIA", "RTX 3060", "621.14", true, 26200, 9000, new DateTime(2026, 12, 25))[1].Contains("anche se i giochi vanno bene") && Faults.For("NVIDIA", "RTX 3060", "576.02", true, 26200, 9000, new DateTime(2026, 12, 25))[1].Contains("i giochi vanno male"));
            f.Check("solo FiveM: riconosciuto con e senza GTA V", Scanner.OnlyFive(new[] { new Game { Id = "fivem", Title = "FiveM" }, new Game { Id = "steam:271590", Title = "Grand Theft Auto V Legacy" } }) && !Scanner.OnlyFive(new[] { new Game { Id = "fivem", Title = "FiveM" }, new Game { Id = "steam:730", Title = "Counter-Strike 2" } }) && !Scanner.OnlyFive(new Game[0])); f.Note("Resizable BAR servirebbe qui: " + Bios.WorthBar());
            { string off, gone; Asleep.Look(out off, out gone); f.Note("schede spente su questo PC: " + (off ?? "nessuna") + "; ricordate: " + (gone ?? "nessuna")); }
            f.Check("trucchi: trovati, e quelli spenti no", Tricks.Find(" NOEXECUTE=OPTIN  NUMPROC=4").Count == 1 && Tricks.Find("USEPLATFORMCLOCK=YES TRUNCATEMEMORY=0x100000000").Count == 2 && Tricks.Find("USEPLATFORMCLOCK=NO").Count == 0 && Tricks.Find(" NOEXECUTE=OPTIN  FVEBOOT=2674688  NOVGA").Count == 0 && Tricks.Find(null).Count == 0);
            f.Check("riserva: si accettano solo righe vere", Reserve.Valid(new[] { @"?:\pagefile.sys" }) && Reserve.Valid(new[] { @"C:\pagefile.sys 0 0", @"D:\pagefile.sys 4096 8192" }) && Reserve.Valid(null) && !Reserve.Valid(new[] { @"C:\Windows\cattivo.exe" }) && !Reserve.Valid(new[] { @"C:\pagefile.sys 1 2 3" }) && !Reserve.Valid("testo"));
            // ---- memoria: velocita dalla sigla; batteria che scende col caricatore
            f.Check("sigle: HyperX e Ballistix, e quelle sconosciute restano sconosciute", Stick.FromPart("HX432C16FB3/8", 26) == 3200 && Stick.FromPart("BL8G32C16U4B.8FE", 26) == 3200 && Stick.FromPart("CMK16GX4M2B3200C16", 26) == 3200 && Stick.FromPart("F4-3600C18-8GVK", 26) == 3600 && Stick.FromPart("ABC123", 26) == 0);
            f.Check("caricatore: scende di 5, o di 2 quando e gia bassa", Juice.Weak(90, 84) && !Juice.Weak(90, 87) && Juice.Weak(22, 20) && !Juice.Weak(-1, 20) && Juice.Title(3).Contains("caricatore"));
            // ---- diario del PC
            {
                var now = Slide.Now; try
                {
                    long ram = 3600, bar = 12288; Slide.Now = () => new Dictionary<string, long> { { "memoria", ram }, { "finestra", bar } }; f.Check("diario: la prima volta si segna e basta", Slide.Look().Count == 0 && Slide.Fallen().Count == 0);
                    ram = 2133; bool once = Slide.Look().Count == 0 && Slide.Fallen().Count == 0; bool twice = Slide.Look().Count == 1 && Slide.Fallen().Count == 1; f.Check("diario: la memoria rallentata si dice alla seconda lettura", once && twice && Slide.Fallen()[0].Title.Contains("più lenta") && Slide.Fallen()[0].Info.Contains("3600"));
                    int rows = Store.ReadLog(500).Count(x => x[1].Contains("tornata più lenta")); Slide.Look(); f.Check("diario: si scrive una volta sola", rows == 1 && Store.ReadLog(500).Count(x => x[1].Contains("tornata più lenta")) == 1);
                    ram = 3600; Slide.Look(); f.Check("diario: se torna a posto smette", Slide.Fallen().Count == 0); ram = 2133; Slide.Look(); Slide.Look(); bool again = Slide.Fallen().Count == 1; Slide.Accept("memoria"); f.Check("diario: \"l'ho voluto io\" vale per sempre", again && Slide.Fallen().Count == 0 && Slide.Look().Count == 0 && Slide.Fallen().Count == 0);
                    bar = 256; Slide.Look(); bar = 12288; Slide.Look(); bar = 256; Slide.Look(); f.Check("diario: due letture cattive non di fila non bastano", Slide.Fallen().Count == 0); Slide.Look(); f.Check("diario: Resizable BAR spento da solo", Slide.Fallen().Count == 1 && Slide.Fallen()[0].Title.Contains("Resizable BAR"));
                    Slide.Now = () => new Dictionary<string, long>(); Slide.Look(); f.Check("diario: se il PC non risponde non si inventa niente", Slide.Fallen().Count == 1); File.WriteAllText(Path.Combine(Store.Dir, "diario-pc.txt"), "rotto\tx\t\r\n\0\0"); f.Check("diario: un file rovinato non ferma niente", Slide.Look().Count == 0);
                    Slide.Now = now; File.Delete(Path.Combine(Store.Dir, "diario-pc.txt")); var clock = System.Diagnostics.Stopwatch.StartNew(); await Task.Run(() => Slide.Look()); f.Check("diario: lettura vera in " + clock.ElapsedMilliseconds + " ms: " + File.ReadAllText(Path.Combine(Store.Dir, "diario-pc.txt")).Replace("\t", " ").Replace("\r\n", "; "), clock.ElapsedMilliseconds < 4000);
                }
                finally { Slide.Now = now; try { File.Delete(Path.Combine(Store.Dir, "diario-pc.txt")); } catch (IOException) { } }
            }
            // ---- chi occupava la linea
            {
                f.Check("linea: i nomi si puliscono", Eaters.Pretty("chrome.exe") == "Chrome" && Eaters.Pretty("svchost.exe") == "Windows" && Eaters.Pretty("SpotifyAB.SpotifyMusic_zpdnekdrzrea0") == "SpotifyAB.SpotifyMusic" && Eaters.Pretty("a\tb<c>.exe") == "Abc"); var read = Eaters.Read;
                try
                {
                    Eaters.Read = (a, b) => new List<Eaters.Eater> { new Eaters.Eater { Name = "steam.exe", Bytes = 3L << 30 }, new Eaters.Eater { Name = "FiveM_b3889_GTAProcess.exe", Bytes = 9L << 30 }, new Eaters.Eater { Name = "chrome.exe", Bytes = 200L << 20 }, new Eaters.Eater { Name = "Discord.exe", Bytes = 50L << 20 }, new Eaters.Eater { Name = "OkCapo.exe", Bytes = 5L << 30 } };
                    string l = Eaters.During(DateTime.Now.AddHours(-1), DateTime.Now, n => n.StartsWith("fivem", StringComparison.OrdinalIgnoreCase)); f.Check("linea: i due piu pesanti, gioco escluso: " + l, l == "Steam 3,0 GB, Chrome 200 MB"); Eaters.Read = (a, b) => { throw new InvalidOperationException(); }; f.Check("linea: se Windows non risponde si tace", Eaters.During(DateTime.Now.AddHours(-1), DateTime.Now, n => false) == "");
                }
                finally { Eaters.Read = read; } f.Check("linea: il gioco si riconosce anche dal titolo", Eaters.Named("ROBLOXCORPORATION.ROBLOX_55nm5eh3cm0pr", "Roblox") && Eaters.Named("RocketLeague.exe", "Rocket League") && !Eaters.Named("steam.exe", "Roblox") && !Eaters.Named("chrome.exe", "") && !Eaters.Named("chrome.exe", null));
                var clock = System.Diagnostics.Stopwatch.StartNew(); var real = await Task.Run(() => { try { return Eaters.Read(DateTime.Now.AddHours(-1), DateTime.Now); } catch (Exception e) { f.Note("linea vera: " + e.GetType().Name + " " + e.Message); return null; } }); f.Check("linea vera: " + (real == null ? "errore" : real.Count + " programmi") + " in " + clock.ElapsedMilliseconds + " ms", real != null && clock.ElapsedMilliseconds < 8000);
                var full = new Func<double, double, bool, bool, string>((c, b, no, fast) => FullLine.Say(new FullLine.Result { Calm = c, Busy = b, Refused = no, TooFast = fast, Mbit = 900 })[0]); await LineTour(f); f.Check("linea piena: le quattro risposte", full(12, 200, false, false).StartsWith("Quando qualcuno") && full(12, 20, false, false).StartsWith("Anche con") && full(12, -1, false, true).Contains("troppo veloce") && full(-1, -1, true, false).StartsWith("Non sono riuscito"));
            }
            // ---- la pagella tiene la riga nuova, e legge quelle vecchie
            {
                string file = Path.Combine(Store.Dir, "pagelle.txt"); if (File.Exists(file)) File.Delete(file); new MatchCard { Game = "prova", Title = "Prova", From = DateTime.Now.AddMinutes(-30), To = DateTime.Now, Drain = 7, Line = "Steam 3,0 GB, Chrome|x\t200 MB" }.Save(); var t = MatchCard.All().LastOrDefault(); f.Check("pagella: riga nuova scritta e riletta", t != null && t.Line == "Steam 3,0 GB, Chrome|x\t200 MB" && t.Drain == 7);
                var row = File.ReadAllLines(file).Last().Split('\t'); File.WriteAllText(file, string.Join("\t", row.Take(9).ToArray()) + "\r\n" + string.Join("\t", row.Take(11).ToArray()) + "\r\n"); var old = MatchCard.All(); f.Check("pagella: quelle della 4.4 si leggono ancora: " + old.Count, old.Count == 2 && old.All(x => x.Line == "")); File.Delete(file);
            }
            // ---- le texture un gradino piu giu, su una copia del file
            {
                string real = FiveM.SettingsPath, copy = Path.Combine(f.Dir, "copia-fivem-cura.xml"); if (File.Exists(real) && !FiveM.IsRunning) try
                    {
                        string was = Regex.Replace(File.ReadAllText(real), "(<TextureQuality value=\")\\d+", "${1}2"); File.WriteAllText(copy, was); FiveM.SettingsPath = copy; Func<string> tex = () => Regex.Match(File.ReadAllText(copy), "<TextureQuality value=\"(\\d+)").Groups[1].Value;
                        if (tex() == "2")
                        {
                            var m = FiveM.Lighter(); m.Set(true); bool one = tex() == "1"; f.Check("texture: scese di un gradino solo, il resto uguale", one && Regex.Replace(File.ReadAllText(copy), "(<TextureQuality value=\")\\d+", "${1}2") == was); FiveM.Lighter().Set(true); f.Check("texture: poi al minimo, e dopo non si propone piu", tex() == "0" && FiveM.Lighter() == null);
                            foreach (var k in Store.All().Where(k => k.Id == FiveM.Id).ToList()) { } var undo = FiveM.Graphics(); undo.Restore(); f.Check("texture: annullando tornano com'erano all'inizio: " + tex(), tex() == "2" && File.ReadAllText(copy) == was);
                        }
                        else f.Note("texture: voce non presente nel file, prova saltata");
                    }
                    finally { FiveM.SettingsPath = real; try { File.Delete(copy); } catch (IOException) { } }
            }
            // ---- un rimedio solo per ogni guaio
            f.Check("rimedi: pulsante dove serve, solo parole dove non si puo", Cure("ram", "fivem") != null && Cure("risparmio", "fivem") != null && Cure("caldo", "fivem") == null && Cure("disco", "fivem") == null && Cure(null, "fivem") == null && Cure("memoria", "steam:1") == null);
            // ---- il piano completo, su questo PC: niente si applica
            {
                Inside(false); await Quiet(); await StartScan(); await Quiet(); var plan = last == null ? new List<PlanItem>() : last.Plan; f.Note("piano: " + string.Join(" / ", plan.Select(x => (x.Checked ? "[x] " : "[ ] ") + x.Title).ToArray()));
                foreach (var g in Game.Recent().Where(g => !g.IsRiot).Take(5)) { string say; try { var m = Drs.For(g); say = m == null ? "niente da proporre" : m.IsOn() ? "gia accesa" : "da proporre"; } catch (Exception e) { say = e.GetType().Name + " " + e.Message; } f.Note("scheda video per " + g.Title + ": " + say); }
                foreach (var x in GameFile.For("fivem")) { var m = x.At("fps").AsMod(); f.Note("voci di FiveM: " + (m == null ? "niente" : m.IsOn() ? "gia a posto" : "da proporre")); }
                f.Check("piano: il permesso di misura e la grafica non sono mai gia spuntati", plan.Where(x => x.Act != null || x.Mod != null && x.Mod.Id == FiveM.Id).All(x => !x.Checked)); f.Check("piano: nessuna cosa due volte", plan.Where(x => x.Mod != null).GroupBy(x => x.Mod.Id).All(g => g.Count() == 1)); f.Check("piano: tutto si puo annullare o e una pulizia", plan.All(x => x.Mod != null || x.Clean != null || x.Act != null));
                f.Check("piano: niente sulla risoluzione", plan.All(x => !Regex.IsMatch(x.Title + " " + x.Why, "risoluzion|strecc|4:3|16:9", RegexOptions.IgnoreCase))); var clock = System.Diagnostics.Stopwatch.StartNew(); var shot = await Task.Run(() => Portrait()); f.Check("prima e dopo: " + string.Join(", ", shot.Select(x => x.Key + " " + x.Value).ToArray()), shot.Count >= 3 && clock.ElapsedMilliseconds < 4000);
                if (plan.Any(x => !x.Done)) { var t = ShowPlan(); await Task.Delay(500); await f.Shot("96-piano-completo"); Answer(false); await t; }
            }
            // ---- le pagine
            {
                var end = DateTime.Now; Matches.Add(new FpsResult { Game = "fivem", Average = 96, Low = 41, Seconds = 1800, State = "processore", Trouble = "ram", Boost = true, Card = 62, When = end }); new MatchCard { Game = "fivem", Title = "FiveM", From = end.AddMinutes(-42), To = end, Heat = 71, Calm = 23, Drain = 9, Checked = true, Line = "Steam 3,0 GB, Chrome 200 MB", Net = new NetStory { State = "buchi", Kind = NetKind.Wifi, Ping = 21, Jitter = 9, Lost = 1.4, Minutes = 42, Holes = new List<Hole> { new Hole { At = 610, Seconds = 9, Cause = "scarico" } } } }.Save();
                gameId = "fivem"; Go("partita"); await Quiet(); await f.Shot("97-pagella-rimedi"); await Long(f, "97-pagella-rimedi"); var now = Slide.Now; try { long ram = 3600; Slide.Now = () => new Dictionary<string, long> { { "memoria", ram } }; Slide.Look(); ram = 2133; Slide.Look(); Slide.Look(); Go("gioca"); await Quiet(); await f.Shot("98-diario-avviso"); } finally { Slide.Now = now; File.Delete(Path.Combine(Store.Dir, "diario-pc.txt")); } Go("rete"); await Quiet(); await Task.Delay(1500); await f.Shot("99-rete-linea"); await Long(f, "99-rete-linea");
            }
        }
    }
}
#endif
