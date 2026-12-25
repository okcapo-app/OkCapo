#if PROVA
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace OkCapoApp
{
    // Secondo controllo dei tre livelli: quello che la pagina promette deve succedere davvero, e quello che non riesce si deve dire. Tutto su file finti.
    public partial class MainUi
    {
        async Task Promises(Photos f)
        {
            string root = Path.Combine(f.Dir, "promesse"), lib = Path.Combine(root, "Steam"), shut = Path.Combine(root, "chiuso"), craft = Path.Combine(root, @"Roaming\.minecraft\options.txt"), sons = "steam:1326470"; Directory.CreateDirectory(shut); Directory.CreateDirectory(Path.GetDirectoryName(craft)); int wait = GameFile.Patience;
            Action<string, string, string> card = (id, name, exe) => { Directory.CreateDirectory(Path.Combine(lib, @"steamapps\common", name)); File.WriteAllText(Path.Combine(lib, @"steamapps\common", name, exe), "MZ"); File.WriteAllText(Path.Combine(lib, "steamapps", "appmanifest_" + id + ".acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"" + id + "\"\n\t\"name\"\t\t\"" + name + "\"\n\t\"StateFlags\"\t\t\"4\"\n\t\"installdir\"\t\t\"" + name + "\"\n}\n"); };
            card("1326470", "Sons Of The Forest", "SonsOfTheForest.exe"); card("252490", "Rust", "RustClient.exe"); const string play = "renderDistance:32\r\nsimulationDistance:32\r\nenableVsync:false\r\nentityShadows:true\r\nrenderClouds:\"true\"\r\nbiomeBlendRadius:7\r\nentityDistanceScaling:5.0\r\n";
            Func<string, string, Task<List<string>>> show = async (id, l) => { gameId = id; level = l; Go("dentro"); await Quiet(); await Task.Delay(300); var seen = new List<TextBlock>(); Buttons(page.Child, seen); return seen.Select(x => x.Text).ToList(); }; Func<string, Button> hit = name => { var l = new List<Button>(); Buttons(page.Child, l); return l.FirstOrDefault(b => name.Equals(b.Content)); }; Action<string> press = name => hit(name).RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
            try
            {
                Shops.Homes = new[] { lib }; GameFile.Away = root; GameFile.Patience = 1; GameFile.Owner = id => new Game { Id = id, Title = "Prova", Source = "Prova", Folder = shut }; Later.Asleep = true; ProvaValori.Sons(root);
                // ---- la domanda dice solo cose vere: in Sons Of The Forest un antitrucchi non risulta
                GameFile.Trial = true; Store.SetPref("imposto-io|" + sons, null); var said = await show(sons, "fps"); await f.Shot("67-sons-chiede"); f.Check("Sons Of The Forest: chiede il permesso senza parlare di un antitrucchi che non risulta", hit("Imposta tu") != null && said.Any(x => x.StartsWith("Imposto io la grafica")) && !said.Any(x => x.Contains("ha un antitrucchi")));
                // ---- il file passa anche da Steam: niente domanda a vuoto, e mai "Fatto" se non si e fatto niente
                string cloud = Path.Combine(lib, @"userdata\1\1326470\remotecache.vdf"); Directory.CreateDirectory(Path.GetDirectoryName(cloud)); File.WriteAllText(cloud, "\"1326470\"\n{\n\t\"SonsGameSettings.cfg\"\n\t{\n\t}\n}\n"); said = await show(sons, "fps"); await f.Shot("67-sons-copia-in-rete"); f.Check("file copiato da Steam: lo dice subito e non chiede un permesso che non userebbe", hit("Imposta tu") == null && said.Any(x => x.StartsWith("Steam copia questo file")));
                byte[] copied = File.ReadAllBytes(cloud); File.Delete(cloud); await show(sons, "fps"); Say("", null); File.WriteAllBytes(cloud, copied); press("Imposta tu"); for (int i = 0; i < 100 && status.Text.Length == 0; i++) await Task.Delay(50); await Quiet(); f.Check("non dice Fatto se non ha scritto niente (" + status.Text + ")", status.Text.StartsWith("Qui non ho potuto")); File.Delete(cloud); Store.SetPref("imposto-io|" + sons, null); GameFile.Trial = false;
                // ---- un gioco con una ricetta e senza elenco: non si dice "non ti consiglio niente" sopra a dei consigli
                said = await show("steam:252490", "fps"); await f.Shot("67-ricetta"); f.Check("Rust, Più FPS: niente frase che contraddice i consigli", said.Any(x => x.StartsWith("Ombre, qualità dell'acqua")) && !said.Any(x => x.Contains("non ti consiglio niente a caso"))); said = await show("steam:252490", "medio"); f.Check("Rust, Equilibrato: qui la frase onesta ci vuole", said.Contains(Voices.Unknown));
                // ---- Minecraft mai aperto: OkCapo le sue voci le conosce benissimo
                if (Game.All().All(g => g.Id != "minecraft")) f.Note("(Minecraft non c'è: le sue pagine non sono state provate)");
                else
                {
                    said = await show("minecraft", "fps"); await f.Shot("67-minecraft-mai-aperto"); f.Check("Minecraft mai aperto: dice di aprirlo, non che non lo conosce", said.Any(x => x.StartsWith("Apri il gioco una volta")) && !said.Any(x => x.Contains("non ho ancora un elenco sicuro")) && !said.Contains("Si cambiano dal gioco"));
                    // ---- il file non si riesce a scrivere: frase chiara, file intero, nessun avanzo
                    File.WriteAllText(craft, play); byte[] first = File.ReadAllBytes(craft); said = await show("minecraft", "fps"); using (new FileStream(craft, FileMode.Open, FileAccess.Read, FileShare.Read)) { press("Applica tutte"); for (int i = 0; i < 120 && status.Text.Length == 0 | status.Text.StartsWith("Va bene"); i++) await Task.Delay(50); await Task.Delay(2500); await Quiet(); }
                    f.Check("file tenuto fermo da un altro programma: lo dice con parole semplici (" + status.Text + ")", status.Text.Contains("rimasto com'era")); f.Check("e il file è intero, senza avanzi vicino e senza appunti", File.ReadAllBytes(craft).SequenceEqual(first) && Directory.GetFiles(Path.GetDirectoryName(craft)).Length == 1 && !Undos("minecraft").Any(m => m.Touched));
                }
                Later_(f, craft, play); Words_(f, root, sons); Places_(f, root); GameFile.Away = root;
                // ---- l'altro programma di OkCapo ha gia impostato tutto, e la pagina aperta e rimasta indietro
                string own = Path.GetDirectoryName(typeof(MainUi).Assembly.Location); GameFile.Trial = true; GameFile.SetConsent(sons, true); GameFile.Owner = id => new Game { Id = id, Title = "Prova", Source = "Prova", Folder = own }; GameFile.Forget(); Later.Put(sons, "fps"); said = await show(sons, "fps"); bool waits = said.Any(x => x.StartsWith("Appena chiudi")) && hit("Lascia stare") != null; Later.Drop(sons); Store.SetPref("livello|" + sons, "fps"); Say("", null); press("Lascia stare"); await Task.Delay(600); await Quiet(); f.Check("Lascia stare premuto tardi: non dice che non cambia niente, se è già cambiato (" + status.Text + ")", waits && status.Text.StartsWith("Ho già finito"));
                Later.Pause = 300; Later.Asleep = false; Later.Put(sons, "fps"); await show(sons, "fps"); Later.Drop(sons); await Task.Delay(1500); await Quiet(); { var seen = new List<TextBlock>(); Buttons(page.Child, seen); f.Check("se imposta l'altro programma, la pagina aperta si aggiorna da sola", !seen.Any(x => x.Text.StartsWith("Appena chiudi"))); } Later.Asleep = true; Later.Pause = 10000; GameFile.Trial = false; GameFile.Owner = id => new Game { Id = id, Title = "Prova", Source = "Prova", Folder = shut }; GameFile.Forget();
                // ---- partita aperta dalla finestra di OkCapo: anche qui, alla fine, si guarda se i valori sono rimasti
                File.WriteAllText(craft, play); ApplyAll("minecraft", "fps"); File.WriteAllText(craft, File.ReadAllText(craft).Replace("renderDistance:12", "renderDistance:20")); await Quiet(); Inside(false); await Quiet(); current = new Game { Id = "minecraft", Title = "Minecraft", Source = "Steam", Folder = shut }; playing = true; guarded = false; boosted = false; gameSeen = true; missed = 2; began = DateTime.UtcNow.AddSeconds(5); await WatchGame(); f.Check("partita finita nella finestra: dice che una voce non è rimasta (" + status.Text + ")", !playing && status.Text.Contains("non è più come l'avevo messa")); guarded = false; current = null;
            }
            finally
            {
                playing = guarded = false; Shops.Homes = null; GameFile.Away = null; GameFile.Owner = null; GameFile.Trial = false; GameFile.Patience = wait; foreach (var id in new[] { "minecraft", sons }) { foreach (var n in new[] { "imposto-io|", "livello|", "tenuta|" }) Store.SetPref(n + id, null); Later.Drop(id); foreach (var k in Store.All().Where(k => k.Id.StartsWith("gioco|" + id + "|") && k.Id.Contains("|Roaming|") || k.Id.StartsWith("gioco|" + sons + "|")).Select(k => k.Id).Distinct().ToList()) Store.Forget(k); }
            }
        }
        // "Appena chiudi il gioco, imposto tutto io": due programmi di OkCapo aperti, file bloccato, prima partita.
        static void Later_(Photos f, string craft, string play)
        {
            const string id = "minecraft"; Func<string> now = () => System.Text.RegularExpressions.Regex.Match(File.ReadAllText(craft), @"renderDistance:(\d+)").Groups[1].Value; Func<string> run = () => { try { return Later.Run(id); } catch (Exception e) { return "ERRORE " + e.GetType().Name; } };
            File.WriteAllText(craft, play); Later.Put(id, "fps"); var held = new ManualResetEvent(false); var go = new ManualResetEvent(false); var other = new Thread(() => { using (var m = new Mutex(false, Store.Shared("OkCapoDopo"))) { m.WaitOne(); held.Set(); go.WaitOne(); m.ReleaseMutex(); } }); other.Start(); held.WaitOne(); string busy = run(); f.Check("finestra e guardiano insieme: scrive uno solo", busy == null && now() == "32" && Later.Of(id) == "fps"); go.Set(); other.Join(); string done = run(); f.Check("poi tocca a chi aspettava (" + done + ")", done != null && done.StartsWith("Ho impostato") && now() == "12" && Later.Of(id) == "");
            // la partita appena finita e quella di prima: i valori nuovi non li ha ancora visti nessuno
            Func<DateTime, string> ended = began => Later.Ended(id, began); string early = ended(DateTime.UtcNow.AddMinutes(-20)); f.Check("scritto dopo la partita: il controllo aspetta quella dopo", early == null && Store.Pref("tenuta|" + id, "").StartsWith("prova")); File.WriteAllText(craft, File.ReadAllText(craft).Replace("renderDistance:12", "renderDistance:32")); string lost = ended(DateTime.UtcNow.AddSeconds(5)); f.Check("la partita dopo: dice che il valore non è rimasto (" + lost + ")", lost != null && lost.Contains("non è più come l'avevo messa") && ended(DateTime.UtcNow.AddSeconds(5)) == null);
            foreach (var m in Undos(id).Where(m => m.Touched)) m.Restore(true);
            // file bloccato un momento: si aspetta. Bloccato per sempre: si smette e si dice, senza riprovare all'infinito.
            File.WriteAllText(craft, play); Later.Put(id, "fps"); string first; using (new FileStream(craft, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) first = run(); f.Check("file bloccato un momento: la promessa resta (" + first + ")", first == null && Later.Of(id) == "fps"); done = run(); f.Check("appena si libera, imposta", done != null && done.StartsWith("Ho impostato") && now() == "12"); foreach (var m in Undos(id).Where(m => m.Touched)) m.Restore(true);
            File.WriteAllText(craft, play); Later.Put(id, "fps"); string end = null; int tries = 0; using (new FileStream(craft, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) while (tries < 12 && (end == null || end.StartsWith("ERRORE"))) { tries++; end = run(); } f.Check("file bloccato sempre: dopo " + tries + " tentativi smette e lo dice (" + end + ")", end != null && end.StartsWith("Non ho potuto impostare") && Later.Of(id) == "" && run() == null && now() == "32");
        }
        // PC diversi da questo: nomi con accenti e altri alfabeti, nessuna scheda video letta, cartella protetta, Documenti che non c'e. E quanto ci mette ogni pagina a leggere.
        static void Places_(Photos f, string root)
        {
            const string rl = "epic:Sugar"; string home = Path.Combine(root, "Nicolò Perché (日本) & C"); bool trial = GameFile.Trial; var card = GameFile.Board; var owner = GameFile.Owner;
            try
            {
                Directory.CreateDirectory(home); GameFile.Away = home; GameFile.Trial = true; GameFile.SetConsent(rl, true); string file = ProvaValori.Rocket(home); byte[] first = File.ReadAllBytes(file); ApplyAll(rl, "fps"); bool done = File.ReadAllText(file).Contains("DetailMode=0"); foreach (var m in Undos(rl).Where(m => m.Touched)) m.Restore(); f.Check("cartelle con accenti, spazi e altri alfabeti: scrive e rimette identico", done && File.ReadAllBytes(file).SequenceEqual(first));
                Directory.CreateDirectory(file + ".nuovo"); string why = null; try { ApplyAll(rl, "fps"); } catch (Stuck e) { why = e.Message; } catch (Exception e) { why = "ERRORE " + e.GetType().Name; } f.Check("cartella dove Windows non lascia scrivere: frase chiara e file intero (" + why + ")", why != null && why.Contains("Windows protegge") && File.ReadAllBytes(file).SequenceEqual(first) && !Undos(rl).Any(m => m.Touched)); Directory.Delete(file + ".nuovo");
                foreach (var b in new Func<Card>[] { () => null, () => { throw new InvalidOperationException("prova"); }, () => new Card { Name = null } }) { GameFile.Board = b; GameFile.Forget(); bool calm; try { calm = GameFile.Fort().Wants.First(w => w.Key == "sg.ReflectionQuality").Nice == "1" && GameFile.Gta(home, true).Wants[0].Nice == "false" && GameFile.Gta(home, false).Wants.Length > 20 && GameFile.Plain(file, "Prova", "sg.ShadowQuality=1").Wants.Length > 5; } catch (Exception) { calm = false; } f.Check("scheda video che non si legge: niente ray tracing, e nessun errore", calm); }
                GameFile.Away = Path.Combine(root, "non", "esiste"); f.Check("cartelle che non ci sono: nessun file, nessun errore", new[] { rl, "epic:Fortnite", "steam:1326470", "steam:271590", "roblox", "minecraft", "minecraft:prism", "fivem", "steam:730", "", null }.All(id => GameFile.For(id).Count == 0));
            }
            finally { GameFile.Away = null; GameFile.Board = card; GameFile.Forget(); GameFile.Trial = trial; foreach (var n in new[] { "imposto-io|", "livello|", "tenuta|" }) Store.SetPref(n + rl, null); foreach (var k in Store.All().Where(k => k.Id.StartsWith("gioco|" + rl + "|")).Select(k => k.Id).Distinct().ToList()) Store.Forget(k); }
            try { GameFile.Owner = null; foreach (var g in Game.All()) { var t = System.Diagnostics.Stopwatch.StartNew(); TunesOf(g.Id, "bello"); PlacedOf(g.Id); Undos(g.Id); HiddenOf(g.Id, "bello"); GameFile.For(g.Id).Any(x => x.Writes); GameFile.For(g.Id).Any(x => x.Cloudy); NvidiaApp.Fights(g); t.Stop(); f.Note("lettura di " + g.Title + ": " + t.ElapsedMilliseconds + " millesimi"); if (t.ElapsedMilliseconds > 3000) f.Check(g.Title + ": la pagina legge in fretta", false); } } finally { GameFile.Owner = owner; }
        }
        // Parole e frecce giuste, e niente lavoro pesante mentre si aspetta che un gioco si chiuda.
        static void Words_(Photos f, string root, string sons)
        {
            string ini = Path.Combine(root, @"Local\Arc\GameUserSettings.ini"), text = "[ScalabilityGroups]\r\nsg.ViewDistanceQuality=2\r\nsg.ShadowQuality=3\r\nsg.EffectsQuality=2\r\nsg.PostProcessQuality=2\r\n"; Directory.CreateDirectory(Path.GetDirectoryName(ini)); File.WriteAllText(ini, text); var arc = GameFile.Plain(ini, "ARC Raiders", text); arc.Of = "steam:1808500"; arc.Id = "prova-arc"; var far = arc.At("bello").Tunes().First(t => t.Name.StartsWith("Distanza")); f.Check("ARC Raiders: la distanza si chiama come nel suo menu (" + far.Now + ")", far.Now == "Alto" && far.Best == "Epico");
            var golf = Voices.For("steam:431240", "Golf With Your Friends").At("fps", new List<string>(), "", 60).Select(x => x[0]).ToList(); f.Check("Golf With Your Friends: la distanza si chiama come nel gioco", golf.Any(x => x.StartsWith("Distanza rendering")) && !golf.Any(x => x.StartsWith("Distanza di disegno")));
            f.Check("distorsione dell'obiettivo: pesa poco, anche detta in inglese", Tune.Reason("Lens Distortion").StartsWith("Pesa poco") && Tune.Reason("Bloom").StartsWith("Pesa poco") && Tune.Reason("Textures").Contains("memoria"));
            string rb = Path.Combine(root, "roblox.xml"); File.WriteAllText(rb, "<roblox><Properties><token name=\"SavedQualityLevel\">0</token></Properties></roblox>"); var ro = GameFile.Roblox(rb, 60); ro.Of = "roblox"; ro.Id = "prova-roblox"; f.Check("Roblox da Automatico: per avere più FPS la freccia non va in su", !ro.At("fps").Tunes()[0].Up && !ro.At("fps").Tunes()[0].Good && ro.At("bello").Tunes()[0].Up);
            // mentre si gioca si guarda solo se il gioco e chiuso: l'elenco dei giochi non si rifa ogni volta
            var was = GameFile.Owner; bool trial = GameFile.Trial; int looked = 0; string here = Path.GetDirectoryName(typeof(MainUi).Assembly.Location);
            try { ProvaValori.Sons(root); GameFile.Trial = true; GameFile.SetConsent(sons, true); GameFile.Owner = id => { looked++; return new Game { Id = id, Title = "Prova", Source = "Prova", Folder = here }; }; Later.Put(sons, "fps"); bool quiet = true; for (int i = 0; i < 6; i++) quiet &= Later.Run(sons) == null; f.Check("aspettando che il gioco si chiuda, l'elenco dei giochi si guarda una volta (" + looked + ")", quiet && Later.Of(sons) == "fps" && looked <= 1);
                GameFile.Owner = id => null; Later.Put(sons, "fps"); string gone = null; int n = 0; while (gone == null && n < 12) { n++; gone = Later.Run(sons); } f.Check("gioco tolto dal PC: non aspetta per sempre (" + n + ", " + gone + ")", gone != null && gone.Contains("Non lo trovo più") && Later.Of(sons) == "");
            }
            finally { Later.Drop(sons); GameFile.Owner = was; GameFile.Trial = trial; Store.SetPref("imposto-io|" + sons, null); }
        }

    }
}
#endif
