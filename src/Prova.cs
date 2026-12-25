#if PROVA
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OkCapoApp
{
    // Solo nella versione di prova, mai in quella per gli amici: scansione su file e fotografie delle pagine fuori dallo schermo.
    public static class Prova
    {
        public static int Run(string[] a)
        {
            try
            {
                if (a[0] == "--prova-scansione") { Scan(a[1]); return 0; }
                if (a[0] == "--prova-foto" && a.Length > 2 && Backstage.Needed(a[2])) return Backstage.Run(a);
                if (a[0] == "--prova-diari") { ProvaCampo.Real(a[1], a.Length > 2 ? a[2] : null); return 0; }
                if (a[0] == "--prova-foto") { new Photos().Take(a[1], a.Length > 2 ? a[2] : ""); return 0; }
                if (a[0] == "--prova-modifiche") return Changes(a[1]); if (a[0] == "--prova-installa" || a[0] == "--prova-rinnovo" || a[0] == "--prova-rinnovo-zitta" || a[0] == "--prova-dopo") return RenewTrial.Live(a);
                if (a[0] == "--prova-apri")
                {
                    // Lo stesso percorso del doppio clic, ma lontano dallo schermo e per pochi secondi.
                    using (var show = new EventWaitHandle(false, EventResetMode.AutoReset))
                        return Program.Window(show, ui => { var w = ui.Win; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = w.Top = -12000; w.ShowInTaskbar = false; w.ShowActivated = false; w.Loaded += async (s, e) => { await Task.Delay(1500); show.Set(); await Task.Delay(300); File.WriteAllText(a[1], "account: " + (Program.WrongAccount() ?? "giusto") + "\r\naperta: " + w.IsVisible + "\r\ninstallato: " + Installer.IsInstalled + "\r\nguardiano: " + Guard.Enabled + "\r\navvisi: " + Guard.Notices + "\r\n", Encoding.UTF8); w.Close(); }; });
                }
                if (a[0] == "--prova-guardiano") { File.WriteAllText(a[1], string.Join("\r\n", new Watcher().Look().Select(x => x.Key + "\t" + x.Urgent + "\t" + x.Text).ToArray()) + "\r\nfine, schermo intero: " + FullScreen.Busy() + "\r\n", Encoding.UTF8); return 0; }
                if (a[0] == "--prova-versione") { string at = Latest.Web(); var v = Latest.Read(at); File.WriteAllText(a[1], "la pagina vera risponde: " + (at ?? "niente") + " -> " + (v == null ? "niente" : v.ToString(2)) + "\r\n", Encoding.UTF8); return v == null ? 1 : 0; }
                return 87;
            }
            catch (Exception e) { File.WriteAllText(a[1] + ".errore.txt", e.ToString()); return 1; }
        }
        static void Scan(string file)
        {
            var times = new Dictionary<int, Stopwatch>(); var s = new StringBuilder(); var total = Stopwatch.StartNew();
            var r = Scanner.Run((i, l, t) => { lock (times) if (l == Level.Running) times[i] = Stopwatch.StartNew(); else times[i].Stop(); }, CancellationToken.None);
            s.AppendLine("voto " + r.Score + " (" + r.Word + ") in " + r.Seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s, controlli " + Scanner.Checks.Count);
            for (int i = 0; i < Scanner.Checks.Count; i++) { var c = Scanner.Checks[i]; foreach (var f in r.Findings.Where(f => f.Check == c.Id)) s.AppendLine(times[i].ElapsedMilliseconds.ToString().PadLeft(6) + " ms  " + f.Level.ToString().PadRight(8) + " -" + f.Points + "  [" + c.Id + "] " + f.Title + " | " + f.Detail + (f.Fix != null ? "  => " + f.Fix : "") + (f.Link != null ? "  -> " + f.Link : "")); }
            s.AppendLine().AppendLine("PIANO"); foreach (var p in r.Plan) s.AppendLine((p.Checked ? "[x] " : "[ ] ") + p.Title + " | " + p.Why + " | " + p.Check); s.AppendLine().AppendLine(Reports.Text(r)); File.WriteAllText(file, s.ToString(), Encoding.UTF8);
        }
        // Ogni modifica sui valori finti: accendi, controlla, rimetti, confronta con prima.
        static int Changes(string file)
        {
            var s = new StringBuilder(); int bad = 0;
            foreach (var m in Catalog.All().Where(m => m.Id != "energia" && m.Id != "animazioni" && m.Id != PlanBrake.UsbId))
            {
                var before = m.Slots.Select(x => x.Get()).ToArray(); string e = null;
                try { bool was = m.IsOn(); m.Set(true); if (!m.IsOn()) e = "non si accende"; m.Restore(); var after = m.Slots.Select(x => x.Get()).ToArray(); for (int i = 0; i < before.Length; i++) if (!Values.Same(before[i], after[i])) e = "non torna uguale: " + m.Slots[i].Id; if (Store.All().Any(k => k.Id == m.Id)) e = "resta nel taccuino"; if (e == null && !was) { m.Set(true); m.Set(false); after = m.Slots.Select(x => x.Get()).ToArray(); for (int i = 0; i < before.Length; i++) if (!Values.Same(before[i], after[i])) e = "spegnendo non torna uguale: " + m.Slots[i].Id; m.Restore(); } }
                catch (Exception x) { e = x.GetType().Name + ": " + x.Message; }
                s.AppendLine((e == null ? "OK   " : "NO   ") + m.Id + (e == null ? "" : "  " + e)); if (e != null) bad++;
            }
            File.WriteAllText(file, s.ToString(), Encoding.UTF8); return bad == 0 ? 0 : 1;
        }
    }

    public class Photos
    {
        string dir; MainUi ui;
        public void Take(string folder, string only)
        {
            dir = folder; Directory.CreateDirectory(dir); var app = new Application(); app.DispatcherUnhandledException += (s, e) => { File.AppendAllText(Path.Combine(dir, "errori.txt"), e.Exception + "\r\n\r\n"); e.Handled = true; };
            var tinta = Environment.GetEnvironmentVariable("OKCAPO_COLORE"); if (!string.IsNullOrEmpty(tinta)) Tema.Scegli(tinta);
            ui = new MainUi(); MainUi.Renewed = n => ui = n; var w = ui.Win; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -12000; w.Top = -12000; w.ShowInTaskbar = false; w.ShowActivated = false; w.Topmost = false;
            w.Loaded += async (s, e) => { try { await ui.Tour(this, only); } catch (Exception x) { File.AppendAllText(Path.Combine(dir, "errori.txt"), x + "\r\n\r\n"); } ui.Win.Close(); }; app.Run(w);
        }
        public async Task Shot(string name)
        {
            await ui.Win.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); await Task.Delay(420); var root = (FrameworkElement)VisualTreeHelper.GetChild(ui.Win, 0); const double k = 1.25;
            var b = new RenderTargetBitmap((int)(root.ActualWidth * k), (int)(root.ActualHeight * k), 96 * k, 96 * k, PixelFormats.Pbgra32); b.Render(root); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path.Combine(dir, name + ".png"))) enc.Save(f);
        }
        public MainUi Now { get { return ui; } } public string Dir { get { return dir; } }
        public void Png(BitmapSource b, string name) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using (var o = File.Create(Path.Combine(dir, name + ".png"))) enc.Save(o); }
        public void Check(string what, bool good) { Note((good ? "giusto     " : "SBAGLIATO  ") + what); }
        public void Note(string t) { for (int i = 0; ; i++) try { File.AppendAllText(Path.Combine(dir, "note.txt"), t + "\r\n"); return; } catch (IOException) { if (i > 100) throw; System.Threading.Thread.Sleep(20); } } // piu prove insieme scrivono nello stesso foglio
    }

    public partial class MainUi
    {
        async Task Quiet() { for (int i = 0; i < 600 && (pending > 0 || i < 4); i++) await Task.Delay(100); }
        // Fa il giro dell'app come lo farebbe una persona, senza premere niente che cambi il PC.
        public async Task Tour(Photos f, string only)
        {
            await Quiet(); if (Latest.Wish.Length == 0) Latest.Wish = "si"; if (After.Length == 0) After = "no"; if (Foto.Wish.Length == 0) Foto.Wish = "no"; if (only != "ingresso" && only != "pilota" && Pilot.Wish.Length == 0) Pilot.TurnOff(); // le altre prove non parlano di versioni e di foto, e dopo il controllo non aspettano nessuno

            if (only == "ingresso") { Profile.Reset(); SignUp(); await f.Shot("01-ciao"); Profile.Create("Prova", "prova-di-oggi", false); SignIn(); await f.Shot("02-password"); Questions(0); await f.Shot("03-domanda1"); Profile.Use = "gioco"; Questions(1); await Quiet(); await f.Shot("04-domanda2"); Questions(2); await f.Shot("05-domanda3");
                f.Check("prima volta: si accende col PC", Guard.Decide("", false, false, false) == "accendi" && Guard.Decide("vuole", false, false, true) == "accendi" && Guard.Decide("vuole", false, true, false) == "accendi"); f.Check("chi l'ha spenta resta spento", new[] { Guard.Decide("no", false, false, false), Guard.Decide("no", true, false, false), Guard.Decide("", false, true, false), Guard.Decide("", false, false, true), Guard.Decide("si", false, false, false), Guard.Decide("si", false, true, false) }.All(x => x == "no")); f.Check("se e gia acceso non dice niente", Guard.Decide("", true, false, false) == "si" && Guard.Decide("si", true, false, true) == "si");
                int lit = 0; Guard.TurnOn = () => lit++; Guard.Wish = "no"; string said = Guard.ByDefault(); f.Check("spenta apposta: non si riaccende", said == null && lit == 0 && Guard.Wish == "no" && !Turbo.Auto && Turbo.AutoUnset); Guard.Wish = "vuole"; said = Guard.ByDefault(); f.Check("scelta con la spunta: niente messaggio, giochi preparati da sola", said == null && Guard.Wish == "si" && Turbo.Auto && lit == (Guard.Enabled ? 0 : 1));
                Turbo.Auto = false; Guard.Wish = "vuole"; said = Guard.ByDefault(); f.Check("Parti da solo spento apposta resta spento", said == null && !Turbo.Auto && !Turbo.AutoUnset); Store.SetPref("gioco-da-solo", null); Guard.Wish = ""; if (Guard.Enabled) { said = Guard.ByDefault(); f.Check("chi aggiorna riceve il messaggio, una volta sola", said != null && said.Contains("quando apri un gioco") && Turbo.Auto && Guard.ByDefault() == null); } return; }
            if (!Profile.Exists) { Profile.Create("Prova", "prova-di-oggi", true); Profile.Use = "gioco"; Profile.Wants = new HashSet<string> { "fps", "avvio", "spazio" }; Profile.Plays = new HashSet<string> { "fivem" }; Profile.Finished = true; }
            if (only == "pilota") { await PilotTour(f); return; } if (only == "storia") { await StoryTour(f); return; } if (only == "cinque") { await FiveOne(f); return; }
            if (only == "finto") { Inside(false); await Quiet(); await Fake(f); return; }
            if (only == "foto") { await Pictures(f); return; } if (only == "fotovere") { await RealPictures(f); return; } if (only == "fotoviste") { await SeenPictures(f); return; } if (only == "fotopeso") { await WeighPictures(f); return; }
            if (only == "colori") { Inside(false); await Quiet(); await Colours(f); return; }
            if (only == "periferiche") { await Things(f); return; }
            if (only == "aria") { await Task.Run(() => ProvaAria.Run((s, ok) => f.Check(s, ok))); Inside(false); await Quiet(); Go("rete"); await Task.Delay(7000); await f.Shot("46-aria"); return; } if (only == "duello") { ProvaDuello.Run((s, ok) => f.Check(s, ok)); return; } if (only == "campo") { ProvaCampo.Run((s, ok) => f.Check(s, ok)); await FieldTour(f); return; } if (only == "nuovo") { await News(f); return; } if (only == "rinnovo") { await Renewal(f); return; } if (only == "giochi") { Inside(false); await Quiet(); await Shelf(f); return; } if (only == "versione") { await Newest(f); return; } if (only == "potenza") { await Strength(f); return; } if (only == "chiusure") { await Rounds(f); return; } if (only == "livelli") { await ThreeLevels(f); return; } if (only == "cura") { await Cures(f); return; } if (only == "trucchi") { await Tweaks_(f); return; } if (only == "abbassa") { await LowerTour(f); return; }
            if (only == "bios") { await BiosTour(f); return; } if (only == "partita") { await PlayTour(f); return; }
            if (only == "schermi" || only == "fermate" || only == "piano") { await Window(f, only); return; }
            if (only == "icona") { Icon_(f); return; }
            if (only == "chiudi") { await Closing(f); return; } if (only.StartsWith("chrome") || only == "edge") { if (Environment.GetEnvironmentVariable("OKCAPO_BROWSER") != "si") { f.Note("Browser veri fermi: aprono finestre sullo schermo di chi usa il PC. Si accendono solo con OKCAPO_BROWSER=si"); return; } await Task.Run(() => ProvaBrowser.Run(f, only)); return; }
            Inside(false); await Quiet(); if (only.Length == 0 || only == "pc") await f.Shot("10-pc-prima");
            if (only.Length == 0 || only == "pc") {
            var scan = StartScan(); await Task.Delay(1500); await f.Shot("11-scansione"); await Task.Delay(2500); await f.Shot("12-scansione"); await scan; await Quiet(); await f.Shot("13-risultato"); await Long(f, "13-risultato");
            if (last != null && last.Plan.Any(x => !x.Done)) { var t = ShowPlan(); await f.Shot("14-piano"); Answer(false); await t; } }
            if (only == "pc") return;
            if (only.Contains("gioca") && Matches.All().Count == 0) { var line = new List<double[]>(); var rnd = new Random(5); for (int i = 0; i < 508; i++) line.Add(new[] { 1.0, i < 14 ? 60 + i * 7 : i == 298 ? 40 : 166 + 9 * Math.Sin(i / 21.0) + rnd.Next(-9, 10) - (i % 71 == 3 ? 46 : 0) }); Trail.From(line).Save("fivem"); Matches.Add(new FpsResult { Game = "fivem", Average = 161.5, Low = 39.7, Seconds = 508, State = "processore", Boost = true, Card = 38, When = DateTime.Now }); MouseMeter.Saved = 1000; }
            foreach (var p in places.Where(p => p.Id != "pc" && (only.Length == 0 || only.Split(',').Contains(p.Id)))) { Go(p.Id); await Quiet(); await f.Shot("20-" + p.Id); await Long(f, "20-" + p.Id); }
        }
        // Le cose nuove della 4: conti giusti, chiusure prudenti, tre livelli che si annullano, pagine che reggono i casi strani. I file dei giochi sono copie.
        async Task News(Photos f)
        {
            long hz = 10000000; Func<int, double, long[]> beat = (rate, sec) => Enumerable.Range(0, (int)(rate * sec)).Select(i => (long)(i * (double)hz / rate)).ToArray();
            f.Check("mouse 1000, 500, 125 e 8000 riconosciuti", MouseMeter.Best(beat(1000, 3), hz) == 1000 && MouseMeter.Best(beat(500, 3), hz) == 500 && MouseMeter.Best(beat(125, 3), hz) == 125 && MouseMeter.Best(beat(8000, 2), hz) == 8000);
            f.Check("mouse fermo, o mosso a scatti", MouseMeter.Best(new long[0], hz) == 0 && MouseMeter.Best(beat(1000, 0.6).Concat(beat(1000, 0.6).Select(t => t + hz * 3)).ToArray(), hz) == 1000 && MouseMeter.Best(new long[] { 1, 2, 3 }, hz) == 0);
            var a = Lag.Of(1000, 160, "processore", false, 144); var b = Lag.Of(125, 60, "scheda", true, 60); f.Check("ritardo: PC veloce " + a.Total.ToString("0.0") + ", PC lento " + b.Total.ToString("0.0"), a.Total > 8 && a.Total < 20 && b.Total > 50 && b.Total < 90 && a.KnowsMouse && Lag.Of(0, 60, "", false, 60).KnowsMouse == false && Lag.Of(1000, 0, "", false, 60) == null && Lag.Of(1000, 60, "", false, 0) == null);
            var line = Enumerable.Range(0, 300).Select(i => new[] { 1.0, i == 200 ? 31.0 : 120.0 }).ToList(); var t0 = Trail.From(line); t0.Save("prova"); var t1 = Trail.Load("prova"); f.Check("andamento salvato e riletto uguale", t1 != null && t1.Worst == 31 && Math.Abs(t1.WorstAt - 200.5) <= 1 && t1.Seconds == 300 && t1.Fps.Count == t0.Fps.Count); Trail.Forget("prova"); f.Check("andamento: cancellato, corto o rovinato non si mostra", Trail.Load("prova") == null && Trail.From(line.Take(30).ToList()) == null);
            Store.SetPref("andamento|rotto", "abc;1 2 3;x"); bool calm = Trail.Load("rotto") == null; Store.SetPref("andamento|rotto", "300;;40 2"); f.Check("andamento con dati strani: niente errori", calm && Trail.Load("rotto") == null); Store.SetPref("andamento|rotto", null);
            var five = new Game { Id = "fivem", Title = "FiveM", Source = "FiveM" }; var st = new Game { Id = "steam:1", Title = "Uno", Source = "Steam" }; var ep = new Game { Id = "epic:x", Title = "Due", Source = "Epic Games" };
            f.Check("con FiveM Steam e Discord restano aperti, sempre", Sweep.Spare("Steam", "Steam", five) && Sweep.Spare("Discord", null, five) && !Sweep.Spare("Spotify", null, five)); f.Check("il negozio del gioco non si chiude", Sweep.Spare("Steam", "Steam", st) && Sweep.Spare("Epic Games", "Epic Games", ep) && !Sweep.Spare("Steam", "Steam", ep));
            f.Check("chiudere da solo e riaprire partono spenti", !Sweep.On && !Sweep.Again); Store.SetPref("chiudi", "Steam|Discord|Spotify|"); f.Check("tra quelli da chiudere con FiveM non ci sono Steam e Discord", Sweep.For(five).All(x => x.Title == "Spotify")); Store.SetPref("chiudi", null);
            var list = Path.Combine(Store.Dir, "da-riaprire.txt"); string note = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "charmap.exe"); File.WriteAllText(list, note + "\r\nC:\\non\\esiste.exe\r\n"); Sweep.Again = true; int n = Sweep.Reopen(); f.Check("si riaprono solo i programmi conosciuti", n == 0 && !File.Exists(list) && Process.GetProcessesByName("charmap").Length == 0); File.WriteAllText(list, note); Sweep.Again = false; f.Check("se non lo vuoi non riapro niente", Sweep.Reopen() == 0 && !File.Exists(list));
            // Quello che il controllo del 25/12 ha trovato: non deve tornare.
            f.Check("giochi e protezioni riconosciuti dal nome", new[] { "FiveM_GTAProcess", "FiveM.exe", "javaw.exe", "java", "RobloxPlayerBeta", "Minecraft.Windows", "EasyAntiCheat_EOS", "vgc", "RockstarService" }.All(x => Game.Alive(x, null)) && !new[] { "chrome", "Discord", "javascript", "Spotify", "explorer" }.Any(x => Game.Alive(x, null)));
            var crowd = Crowd.Now(null); var bodies = new HashSet<int>(Process.GetProcesses().Where(p => Game.Alive(p.ProcessName, Game.PathOf(p.Id))).Select(p => p.Id)); f.Check("nessun programma chiudibile ha dentro un gioco o una protezione (" + bodies.Count + " aperti)", crowd.Where(c => c.Closable).All(c => !c.Pids.Any(bodies.Contains))); f.Check("chi ha dentro un gioco non e mai chiudibile", crowd.All(c => !(c.Playable && c.Closable)));
            int self = Process.GetCurrentProcess().Id; var up = Sweep.Family(new[] { self }, Native.Parents()); f.Check("chi ha aperto il gioco non e chiudibile (" + (up.Count - 1) + " sopra)", up.Count > 1 && Crowd.Now(new[] { self }).Where(c => c.Closable).All(c => !c.Pids.Any(up.Contains)));
            Store.SetPref("chiudi", string.Join("|", HeavyApp.Known.Select(ap => ap.Title).ToArray())); var time = Stopwatch.StartNew(); var would = Sweep.For(null); f.Check("scegliere cosa chiudere e veloce: " + time.ElapsedMilliseconds + " ms", time.ElapsedMilliseconds < 3000); f.Check("solo programmi che hanno qualcosa da chiudere: " + string.Join(", ", would.Select(ap => ap.Title).ToArray()), would.All(ap => ap.IsRunning && Sweep.Shown(ap))); f.Check("il negozio del gioco aperto resta aperto", Process.GetProcessesByName("RocketLeague").Length == 0 || !would.Any(ap => ap.Shop == "Epic Games")); Store.SetPref("chiudi", null);
            f.Check("in silenzio non ci va nessun gioco", Hush.Targets(new HashSet<int>()).All(p => !bodies.Contains(p.Id)));
            var tree = new Dictionary<int, int> { { 900, 800 }, { 800, 700 }, { 700, 4 }, { 600, 500 } }; f.Check("chi ha aperto il programma che suona resta aperto", Sweep.Family(new[] { 900 }, tree).SetEquals(new[] { 900, 800, 700 }));
            Turbo.Auto = true; Sweep.On = true; bool lit = Sweep.On; Turbo.Auto = false; f.Check("spento Parti da solo si spegne anche la chiusura", lit && !Sweep.On); Store.SetPref("gioco-da-solo", null);
            foreach (var old in new[] { new[] { "false", "false" }, new[] { "true", "false" }, new[] { "\"true\"", "\"false\"" }, new[] { "\"fast\"", "\"false\"" } })
            {
                var file = Path.Combine(f.Dir, "nuvole.txt"); File.WriteAllText(file, "fov:0.0\nrenderClouds:" + old[0] + "\nlang:it_it\n"); var g = new GameFile { Id = "prova-nuvole", File_ = file, Title = "Prova", Shape = GameFile.Options, Busy = "minecraft", Wants = new[] { new GameFile.Want { Key = "renderClouds", Text = "\"false\"", Name = "nuvole" } } }; var m = g.AsMod(); bool ok = old[0] != "false" || m.IsOn() && g.Tunes()[0].Good;
                if (Game.PidsOf("java").Count == 0 && !g.Open) { if (!m.IsOn()) m.Set(true); ok &= File.ReadAllText(file).Contains("renderClouds:" + old[1] + "\n"); if (m.Touched) m.Restore(); ok &= File.ReadAllText(file).Contains("renderClouds:" + old[0] + "\n"); } f.Check("nuvole di Minecraft scritte come le vuole il gioco: " + old[0], ok);
            }
            // I tre livelli su una copia delle impostazioni di FiveM: il secondo livello non deve cancellare il ricordo dei valori veri.
            string real = FiveM.SettingsPath, copy = Path.Combine(f.Dir, "copia-fivem.xml");
            if (File.Exists(real) && !FiveM.IsRunning)
            {
                byte[] whole = File.ReadAllBytes(real), first = System.Text.Encoding.UTF8.GetBytes(System.Text.RegularExpressions.Regex.Replace(System.Text.Encoding.UTF8.GetString(whole), "(<(?:UltraShadows_Enabled|Shadow_LongShadows|DoF) value=\")false", "$1true")); File.WriteAllBytes(copy, first); FiveM.SettingsPath = copy;
                try
                {
                    Func<string> now = () => string.Join(" ", FiveM.Tunes("fps").Select(x => x.Name + "=" + x.Now).ToArray()); string start = now(); var said = new List<string>();
                    foreach (var lv in new[] { "bello", "medio", "fps", "bello" }) { FiveM.Apply(lv); f.Check("FiveM livello " + lv + ": le voci che non si vedono nella pagina", new[] { "UltraShadows_Enabled", "Shadow_LongShadows", "DoF" }.All(x => { var z = FiveM.Read(x); return z == null || z == (lv == "fps" ? "false" : "true"); })); f.Check("FiveM livello " + lv + ": tutto come consigliato", FiveM.Graphics(lv).IsOn() && FiveM.Tunes(lv).All(x => x.Good)); said.Add(now()); }
                    f.Check("i livelli sono davvero diversi", said.Take(3).Distinct().Count() == 3); var kept = Store.All().Where(x => x.Id == "fivem-grafica").ToList(); f.Check("ogni voce è annotata una volta sola, con il valore vero di prima", kept.Count > 0 && kept.Select(x => x.Slot).Distinct().Count() == kept.Count && Store.All().Select(x => x.Id).Distinct().Count() == 1); FiveM.Graphics("fps").Restore(); f.Check("rimesso: identico byte per byte a prima", File.ReadAllBytes(copy).SequenceEqual(first) && now() == start && Store.All().All(x => x.Id != "fivem-grafica"));
                }
                finally { FiveM.SettingsPath = real; }
                f.Check("il file vero di FiveM non è cambiato", File.ReadAllBytes(real).SequenceEqual(whole));
            }
            else f.Note("(FiveM non c'è o è aperto: tre livelli non provati)");
            var mine = GameFile.For("minecraft").FirstOrDefault() ?? GameFile.For("minecraft:prism").FirstOrDefault();
            if (mine != null && !mine.Open)
            {
                var first = File.ReadAllBytes(mine.File_); string orig = mine.File_, dup = Path.Combine(f.Dir, "options.txt"); File.WriteAllBytes(dup, first); mine.File_ = dup;
                foreach (var lv in new[] { "bello", "fps", "medio" }) { var m = mine.At(lv).AsMod(); if (!m.IsOn()) m.Set(true); f.Check("Minecraft livello " + lv, mine.At(lv).AsMod().IsOn()); } mine.At("bello").AsMod().Restore(); f.Check("Minecraft rimesso identico, file vero intatto", File.ReadAllBytes(dup).SequenceEqual(first) && File.ReadAllBytes(orig).SequenceEqual(first) && Store.All().Count == 0);
            }
            else f.Note("(Minecraft non c'è o è aperto: tre livelli non provati)");
            f.Check("si scrive solo in FiveM e Minecraft", new[] { "epic:Fortnite", "epic:Sugar", "steam:252950", "steam:1326470", "steam:730", "roblox", "steam:271590" }.SelectMany(GameFile.For).All(x => !x.Writes && x.AsMod() == null) && Mods("epic:Fortnite", "fps").Count == 0 && Mods("steam:730", "bello").Count == 0);
            f.Check("le voci non confondono", TunesOf("fivem", "fps").All(x => !x.Name.StartsWith("Tetto") && !x.Name.StartsWith("Freno") && x.Why.Length > 0 && x.Now != "?"));
            // Le immagini: un gioco senza niente, un file rotto, una cartella che non esiste.
            var bare = Art.Of(new Game { Id = "mio:c:\\niente.exe", Title = "Niente", Source = "Aggiunto da te", Folder = "C:\\non-esiste", Launch = "c:\\niente.exe" }); f.Check("gioco senza immagini: colore di riserva e nessun errore", bare.Cover == null && bare.Scene == null && bare.Face == null && bare.Tint == Art.Amber && Art.Of(null) != null);
            f.Check("programmi nella cartella di un gioco riconosciuti", Game.All().Where(g => !string.IsNullOrEmpty(g.Folder)).All(g => Game.IsHome(Path.Combine(g.Folder, "x.exe"))) && !Game.IsHome(null) && !Game.IsHome("C:\\Windows\\explorer.exe") && !Game.IsHome(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google\\Chrome\\Application\\chrome.exe")));
            // Le pagine, gioco per gioco, anche senza partite misurate.
            Inside(false); await Quiet(); foreach (var g in Game.All()) { gameId = g.Id; level = "fps"; foreach (var x in new[] { "gioca", "dentro", "ritardo", "mentre", "partita" }) { Go(x); await Quiet(); f.Check(g.Title + ", " + x, Here == x && page.Child != null); if (x == "gioca" || x == "dentro") await f.Shot("60-" + System.Text.RegularExpressions.Regex.Replace(g.Id, "[^a-zA-Z0-9]", "").Substring(0, Math.Min(14, System.Text.RegularExpressions.Regex.Replace(g.Id, "[^a-zA-Z0-9]", "").Length)) + "-" + x); } }
            gameId = "fivem"; foreach (var lv in new[] { "medio", "bello" }) { level = lv; Go("dentro"); await Quiet(); await f.Shot("61-livello-" + lv); } level = "fps"; double was = Win.Width, tall = Win.Height; Win.Width = Win.MinWidth; Win.Height = Win.MinHeight; foreach (var x in new[] { "gioca", "dentro", "ritardo" }) { Go(x); await Quiet(); await f.Shot("62-piccola-" + x); } Win.Width = 1920; Win.Height = 1040; foreach (var x in new[] { "gioca", "dentro" }) { Go(x); await Quiet(); await f.Shot("63-grande-" + x); } Win.Width = was; Win.Height = tall;
        }
        // Cambia davvero colore quattro volte, dalle Impostazioni, e guarda che la finestra resti la stessa.
        async Task Colours(Photos f)
        {
            Go("pc"); await StartScan(); int score = last.Score; double left = Win.Left, wide = Win.Width; MainUi u = this;
            foreach (var x in new[] { "verde", "grafite", "prugna", "nero", "blu" })
            {
                bool closed = false; u.Go("impostazioni"); await u.Quiet(); u.Win.Closed += (s, e) => closed = true; var row = new List<RadioButton>(); Buttons(u.page, row); var b = row.First(r => ((string)r.Tag).StartsWith(char.ToUpper(x[0]) + x.Substring(1))); b.IsChecked = true;
                await Task.Delay(700); var n = f.Now; f.Check("colore " + x + ": finestra nuova, vecchia chiusa, stesso posto, stesso voto", n != u && closed && Tema.Nome == x && n.Win.Left == left && n.Win.Width == wide && n.last != null && n.last.Score == score && Application.Current.Windows.Count == 1); u = n;
                await u.Quiet(); await f.Shot("40-impostazioni-" + x); u.Go("pc"); await u.Quiet(); await f.Shot("41-pc-" + x); u.Go("migliora"); await u.Quiet(); await f.Shot("42-migliora-" + x);
            }
            f.Check("colore salvato per la prossima volta", Store.Pref("colore", "") == "blu");
            u.scanning = true; u.Dress("verde"); f.Check("mentre controlla non cambia colore", Tema.Nome == "blu" && f.Now == u); u.scanning = false;
        }
        static void Buttons<T>(DependencyObject o, List<T> l) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var k = VisualTreeHelper.GetChild(o, i); var t = k as T; if (t != null) l.Add(t); Buttons(k, l); } }
        // La pagina Gioca nelle sue situazioni: partite finte, controllo vero. Mentre si prova si toccano solo programmi inventati.
        static bool Elevated_Blocked() { try { Elevated.Write(new List<Write>()); return false; } catch (Friendly) { return true; } }
        async Task PlayTour(Photos f)
        {
            Hush.May = n => false; Precedence.Prefixes = new[] { "okcapo-nessuno" }; Inside(false); await Quiet(); Store.SetPref("ultimo-gioco", "minecraft:prism"); await StartScan(); await Quiet(); var rnd = new Random(7);
            Func<double, double, bool, string, int, string, FpsResult> r = (a, l, b, s, c, t) => new FpsResult { Game = "minecraft:prism", Average = a, Low = l, Seconds = 1260, When = DateTime.Now, Boost = b, State = s, Card = c, Trouble = t };
            Matches.Add(r(131, 71, true, "processore", 58, "")); Go("gioca"); await Quiet(); await f.Shot("60-gioca-prima-partita"); await Long(f, "60-gioca-prima-partita"); f.Check("con una partita sola non si sbilancia", !Matches.Compare(Matches.All()).Known);
            foreach (var x in new[] { 118, 121, 119 }) Matches.Add(r(x, 60, false, "processore", 55, "")); foreach (var x in new[] { 130, 133, 129 }) Matches.Add(r(x, 74, true, "scheda", 97, "memoria")); Go("gioca"); await Quiet(); await f.Shot("61-gioca-guadagno"); await Long(f, "61-gioca-guadagno");
            f.Check("con sette partite: guadagno vero", Matches.Compare(Matches.All()).Real); Measure = true; f.Check("scelta di misurare salvata", Measure);
            var tiny = new Game { Id = "minecraft:prism", Title = "Partita corta", Source = "Minecraft" }; using (var nothing = new FpsMeter()) f.Check("partita corta: nessun numero, ma resta scritto", Session.Keep(nothing, new Brake(), null, tiny, true) == null && Session.WasShort(tiny.Id));
            Go("gioca"); await Quiet(); var said = new List<TextBlock>(); Buttons(page.Child, said); f.Check("partita corta: la pagina Gioca lo dice", said.Any(x => x.Text.Contains("troppo corta"))); await f.Shot("61-corta"); Store.SetPref("corta|" + tiny.Id, null);
            using (var plain = Tray.Load()) using (var dot = Tray.WithDot(plain)) f.Check("icona vicino all'orologio, anche col segno", plain.Width >= 16 && dot.Width == plain.Width);
            Measure = false;
            // una partita finta: niente gioco avviato, niente conferma di Windows
            var g = new Game { Id = "finta", Title = "Partita di prova", Source = "Aggiunto da te", Folder = Path.Combine(Path.GetTempPath(), "okcapo-non-esiste"), Launch = "x" }; await Prepare(g, new List<HeavyApp>(), false, true); await Quiet(); f.Check("preparato: partita in corso", playing && boosted && Turbo.Mine); await f.Shot("62-in-corso");
            await Prepare(g, new List<HeavyApp>(), false, true); f.Check("due volte non si puo", playing); var res = await StopPlaying(); f.Check("rimesso normale", !playing && !Turbo.Mine && res == null && !File.Exists(Path.Combine(Store.Dir, "efficienza.txt")));
            using (var other = new EventWaitHandle(false, EventResetMode.ManualReset, Turbo.Name)) { await Prepare(g, new List<HeavyApp>(), false, true); f.Check("se segue il guardiano non si raddoppia", !playing && status.Text.StartsWith("Il guardiano")); Go("gioca"); await Quiet(); await f.Shot("63-guardiano"); }
            await Prepare(new Game { Id = "riot:valorant", Title = "VALORANT", Source = "Riot", Launch = "x" }, new List<HeavyApp>(), true, false); f.Check("con Valorant non si misura", !playing && meter == null);
            await Prepare(new Game { Id = "rotto", Title = "Gioco rotto", Source = "Aggiunto da te", Launch = @"C:\non\esiste.exe" }, new List<HeavyApp>(), true, true); f.Check("gioco che non parte: tutto rimesso e detto", !playing && !Turbo.Mine && status.Text.Contains("non si è aperto"));
            f.Check("con questa partita niente misura e niente pausa", !Napping); Measure = true; f.Check("con la misura anche la pausa dei servizi", Napping); Napping = false; f.Check("si puo spegnere da sola", !Napping && Measure); Measure = false;
            await Prepare(g, new List<HeavyApp>(), false, true); await Quiet(); int gone = 0; Goodbye = () => gone++; Win.Close(); await Task.Delay(200); f.Check("finestra chiusa mentre si gioca: continua a lavorare", Near && !Win.IsVisible && playing && Turbo.Mine && gone == 0); f.Check("a finestra chiusa pagina e immagini lasciano la memoria al gioco", page.Child == null); Front(); await Task.Delay(300); await Quiet(); f.Check("si riapre e non perde niente", !Near && Win.IsVisible && playing && page.Child != null);
            Win.Close(); await Task.Delay(200); double wait = ByeSeconds; ByeSeconds = 0.5; gameSeen = true; missed = 2; await WatchGame(); f.Check("partita finita a finestra chiusa: rimette normale", !playing && !Turbo.Mine && Near); await Task.Delay(1000); f.Check("poi si chiude da sola", gone == 1 && leaving && !Near); ByeSeconds = wait; leaving = false; Goodbye = null; Front(); await Quiet(); f.Check("senza partita la X chiude davvero", !StayNear());
            var t1 = DateTime.Now.AddMinutes(-12); var jl = new StutterReport { Minutes = 12, Early = 4 }; foreach (var q in new[] { "programma:Godot_v4.8", "programma:Godot_v4.8", "programma:Godot_v4.8", "carica", "gioco", "gioco" }) { t1 = t1.AddMinutes(1.7); jl.All.Add(new Stutter { When = t1, Ms = 90 + 37 * jl.All.Count, Cause = q }); } jl.Save("fivem"); for (int q = 0; q < 3; q++) Matches.Add(new FpsResult { Game = "fivem", Average = 146 + q, Low = 61, Seconds = 900, When = DateTime.Now, Boost = true, State = "processore", Card = 28, Trouble = q == 2 ? "ram" : "" });
            thieves = new List<string> { "Godot (23% del processore)", "l'antivirus (20% del processore)" }; current = g; playing = true; boosted = true; Go("gioca"); await Quiet(); f.Check("le prove non toccano il registro vero", Environment.GetEnvironmentVariable("OKCAPO_REGISTRO") == "finto" || Elevated_Blocked()); f.Check("dice chi ruba velocita", thiefTitle.Text.Contains("Godot") && thiefInfo.Text.Contains("antivirus")); await f.Shot("64-chi-ruba"); playing = false; boosted = false; current = null; thieves.Clear(); Store.SetPref("ultimo-gioco", "fivem"); gameId = null; Go("gioca"); await Quiet(); await Task.Delay(1800); await f.Shot("65-fivem"); await Long(f, "65-fivem");
            f.Check("la pausa non contiene servizi controllati", !Naps.Known.Keys.Any(Watched.Service)); var may = Naps.May; Naps.May = n => true; try { var up = Naps.Awake(); f.Check("anche scegliendoli tutti, quelli controllati restano fuori", up.Count > 20 && !up.Any(Watched.Service) && !Watched.Asked.Any(n => up.Contains(n))); } finally { Naps.May = may; }
            f.Check("nomi con la coda riconosciuti", Watched.Service("CDPUserSvc_4f3a1") && Watched.Service("pcasvc") && !Watched.Service("AdobeUpdateService")); f.Check("FiveM e antitrucchi mai in silenzio", new[] { "FiveM", "FiveM_b3095_GTAProcess", "FiveM_ChromeBrowser", "RockstarService", "SocialClubHelper", "EasyAntiCheat_EOS", "BEService", "vgc", "Server AntiCheat", "MsMpEng" }.All(Hush.Keeps) && !Hush.Keeps("chrome") && !Hush.Keeps("Spotify"));
            f.Check("FiveM e antitrucchi mai da chiudere", new[] { "FiveM", "RockstarService", "EasyAntiCheat" }.All(n => !new Crowd { Title = n, Exe = @"C:\x\" + n + ".exe" }.Closable) && !new Crowd { Title = "Server Anti-Cheat", Exe = @"C:\x\sac.exe" }.Closable && new Crowd { Title = "Prova", Exe = @"C:\x\prova.exe" }.Closable); f.Check("nessuna voce tocca i servizi di Windows", Catalog.Find("raggruppa") == null); f.Note("servizi richiesti spenti: " + Watched.Off().Count);
            var crowd = Crowd.Now(null); var wrong = crowd.Where(c => c.Closable && c.Exe.IndexOf(@"\finti\", StringComparison.OrdinalIgnoreCase) < 0 && System.Text.RegularExpressions.Regex.IsMatch(c.Title + c.Exe, "Defender|OkCapo|Windows Security|claude|bash|nvcontainer", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).Select(c => c.Title).ToArray(); f.Check("mai proporre di chiudere Windows, antivirus o OkCapo" + (wrong.Length > 0 ? ": " + string.Join(", ", wrong) : ""), wrong.Length == 0); foreach (var c in crowd.Take(14)) f.Note(c.Count + " " + c.Title + (c.Closable ? " (si chiude)" : ""));
            foreach (var id in new[] { "minecraft", "steam:730", "fivem" }) foreach (var x in GameFile.For(id)) f.Note(x.Title + ": " + string.Join(", ", x.Heavy().ToArray()));
        }
        // Il giro nel BIOS: il riavvio e finto, la prova della memoria e vera ma dura pochi secondi.
        async Task BiosTour(Photos f)
        {
            Inside(false); await Quiet(); var said = new List<string>(); var codes = new Queue<int>(); Bios.Finto = x => { lock (said) { said.Add(x.Split(' ')[0]); return codes.Count > 0 ? codes.Dequeue() : 0; } };
            Func<string> tale = () => { lock (said) { var t = string.Join(" ", said.ToArray()); said.Clear(); codes.Clear(); return t; } }; Func<bool> saved = () => Store.Pref("bios-prima", "").Length > 0; Func<string> title = () => askTitle.Text;
            foreach (var x in new[] { new[] { "Gigabyte Technology Co., Ltd.", "Tweaker" }, new[] { "ASUSTeK COMPUTER INC.", "D.O.C.P." }, new[] { "Micro-Star International Co., Ltd.", "A-XMP" }, new[] { "ASRock", "OC Tweaker" }, new[] { "Acer", "XMP, DOCP" } }) f.Check("passi per " + x[0], Bios.Where(x[0]).Contains(x[1]));
            f.Check("disco protetto: si parla della chiave", Bios.Steps("", true, true)[0].Contains("BitLocker") && !Bios.Steps("", false, true)[0].Contains("BitLocker") && Bios.Steps("", null, false)[1].Contains("Canc"));
            var s = Steps("La memoria va più piano di quanto potrebbe", "La memoria è venduta per 3600 e lavora a 2133.", Bios.Steps("Gigabyte", false, true), Bios.Link, "Riavvia nel BIOS"); await f.Shot("50-passi-bios"); Answer(false); await s;
            Environment.SetEnvironmentVariable("OKCAPO_REGISTRO", "finto");
            var a = OpenBios(); await Asked(); f.Check("apri il BIOS: Invio vale \"Annulla\"", FocusManager.GetFocusedElement(Win) == askNo); await f.Shot("51-apri-bios"); Answer(false); await a; f.Check("apri il BIOS, no: non succede niente", tale() == "" && !saved());
            codes.Enqueue(1223); a = OpenBios(); await Asked(); Answer(true); await a; f.Check("permesso negato: niente riavvio, niente ricordi", tale() == "permesso" && !saved() && status.Text.StartsWith("Hai annullato"));
            codes.Enqueue(0); codes.Enqueue(203); codes.Enqueue(203); codes.Enqueue(0); a = OpenBios(); await Asked(); Answer(true); await Task.Delay(1900); await Asked(); string w = title(); await f.Shot("52-un-minuto"); f.Check("codice 203: riprova da solo", w.StartsWith("Tra un minuto") && saved() && Reg.Get("HKCU", @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "OkCapo dopo il BIOS") != null); Answer(false); await a; var t0 = tale(); f.Check("riavvio annullato: " + t0, t0 == "permesso /r /r /r /a" && !saved() && Reg.Get("HKCU", @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "OkCapo dopo il BIOS") == null);
            codes.Enqueue(0); codes.Enqueue(5); a = OpenBios(); await Asked(); Answer(true); await a; f.Check("Windows rifiuta: lo dice e non si ricorda niente", !saved() && status.Text.Contains("Canc")); tale();
            a = OpenBios(); await Asked(); Answer(true); await Task.Delay(300); await Asked(); Answer(true); await a; f.Check("prima del riavvio il ritorno non scatta", saved() && Bios.Back() == null && saved()); Bios.Forget(); Environment.SetEnvironmentVariable("OKCAPO_REGISTRO", null);
            Func<int, string> trip = n => n + "|" + (DateTime.UtcNow - Pc.Uptime).AddHours(-3).Ticks;
            Store.SetPref("bios-prima", trip(1000)); a = AfterBios(); await Asked(); f.Check("ritorno, più veloce", title() == "La memoria va più veloce"); await f.Shot("53-ritorno"); Answer(false); await a; f.Check("il ritorno si dice una volta sola", !saved());
            Store.SetPref("bios-prima", trip(9000)); a = AfterBios(); await Asked(); f.Check("ritorno, come prima", title() == "La memoria va come prima"); await f.Shot("54-come-prima"); Answer(true); await a;
            TestTime = TimeSpan.FromSeconds(6); a = TestMemory(); await Task.Delay(2500); await f.Shot("55-prova-memoria"); for (int i = 0; i < 200 && title() == "Provo la memoria"; i++) await Task.Delay(100); await Asked(); w = title(); f.Check("prova della memoria: " + w, w == "Nessun errore" || w == "Quasi a posto"); await f.Shot("56-esito"); Answer(true); await a; f.Check("la prova resta scritta: " + Bios.LastTest(), Bios.LastTest() != null);
            a = TestMemory(); await Asked(); Answer(true); await a; f.Check("prova fermata a metà", asking == null && status.Text.StartsWith("Prova fermata"));
            Environment.SetEnvironmentVariable("OKCAPO_GUASTO", "memoria"); a = TestMemory(); await Asked(); for (int i = 0; i < 200 && title() == "Provo la memoria"; i++) await Task.Delay(100); await Asked(); f.Check("memoria guasta: la trova", title() == "La memoria ha dato errori"); await f.Shot("57-memoria-guasta"); Answer(false); await a; f.Check("memoria guasta: il vecchio esito non vale più", Bios.LastTest() == null); Environment.SetEnvironmentVariable("OKCAPO_GUASTO", null); await RamTour(f);
        }
        // Le situazioni scomode: schermo in prova, controllo fermato a meta, doppio "Fai tutto", chiusura mentre lavora.
        async Task Asked() { for (int i = 0; i < 100 && asking == null; i++) await Task.Delay(50); for (int i = 0; i < 60; i++) { var on = FocusManager.GetFocusedElement(Win); if (on == askYes || on == askNo) break; await Task.Delay(50); } await Task.Delay(150); } // aspetta che la domanda sia davvero sullo schermo
        async Task Window(Photos f, string part)
        {
            SignIn(); Say("Il disco è pieno.", false); f.Check("un errore durante l'ingresso si vede davanti", asking != null && overlay.IsVisible); Answer(true); Inside(false); await Quiet(); bool alive = true; Win.Closed += (s, e) => alive = false;
            if (part == "schermi") {
            // schermo
            var seen = new List<string>(); Displays.Finto = x => { lock (seen) seen.Add(x); }; Func<string> tale = () => { lock (seen) { var t = string.Join(", ", seen.ToArray()); seen.Clear(); return t; } };
            var screen = Displays.All()[0]; int hz = screen.Hz; object now = hz; bool refuse = false; Func<Mod> trial = () => new Mod { Id = "schermo|" + screen.Key, Group = "Schermo", Title = "Schermo di prova a " + hz + " Hz", Info = "", Slots = new[] { new Slot { Id = "hz", On = hz, Off = 60, Get = () => now, Put = v => { if (refuse) throw new Friendly("Rifiutato."); now = v; Displays.Finto("SALVA"); }, Is = v => Equals(v, hz) } } };
            now = 60; var a = TryScreen(trial()); await Asked(); f.Check("prova schermo: Invio vale \"torna come prima\"", FocusManager.GetFocusedElement(Win) == askNo); await f.Shot("43-prova-schermo"); Answer(true); bool kept = await a; var said = tale(); f.Check("prova schermo, sì: " + said, kept && said == "PROVA " + hz + ", SALVA");
            now = 60; a = TryScreen(trial()); await Asked(); Answer(false); kept = await a; said = tale(); f.Check("prova schermo, no: " + said, !kept && said == "PROVA " + hz + ", COM'ERA");
            now = 60; refuse = true; a = TryScreen(trial()); await Asked(); Answer(true); bool threw = false; try { await a; } catch (Friendly) { threw = true; } said = tale(); f.Check("prova schermo, il salvataggio non riesce: " + said, threw && said == "PROVA " + hz + ", COM'ERA"); refuse = false;
            var other = Ask("Un'altra domanda", "", "Sì", false); kept = await TryScreen(trial()); said = tale(); f.Check("prova schermo con un'altra domanda aperta: non tocca niente", !kept && said == ""); Answer(false); await other;
            var clock15 = System.Diagnostics.Stopwatch.StartNew(); a = TryScreen(trial()); kept = await a; said = tale(); f.Check("prova schermo, nessuno risponde: " + said + " dopo " + clock15.Elapsed.TotalSeconds.ToString("0") + " secondi", !kept && said == "PROVA " + hz + ", COM'ERA" && clock15.Elapsed.TotalSeconds < 20); f.Check("dopo la prova non resta uno schermo segnato", Trial == null);
            // chiusura con lo schermo in prova: per ultima, perche la finestra si chiude davvero
            now = 60; a = TryScreen(trial()); await Asked(); Win.Close(); said = tale(); f.Check("chiusa con lo schermo in prova: " + said, !alive && said.StartsWith("PROVA " + hz + ", COM'ERA")); return; }
            // controllo fermato
            if (part == "fermate") {
            int broken = 0; var rnd = new Random(7); for (int i = 0; i < 24; i++) { var s = StartScan(); await Task.Delay(rnd.Next(5, 260)); if (stop != null) stop.Cancel(); await s; await Task.Delay(60); if (states != null && states.Any(x => !Over(x)) || status.Text.StartsWith("Qualcosa")) broken++; } f.Check("24 controlli fermati a metà, rovinati: " + broken, broken == 0);
            await StartScan(); int full = last.Score; for (int i = 0; i < 12; i++) { var s = StartScan(); await Task.Delay(rnd.Next(5, 260)); stop.Cancel(); await s; await Task.Delay(60); if (states == null || states.Any(x => !Over(x)) || last.Score != full) broken++; } f.Check("12 ricontrolli fermati, il risultato di prima resta intero", broken == 0); return; }
            // piano: due volte insieme, voto che cambia, chiusura mentre lavora
            int puts = 0; var id = Scanner.Checks.Take(3).Select(x => x.Id).ToArray(); var plan = new List<PlanItem>(); var found = Scanner.Checks.Select(x => new Finding { Check = x.Id, Area = x.Area, Level = Level.Ok, Title = x.Title, Detail = "Tutto a posto." }).ToList();
            for (int i = 0; i < 3; i++) { object v = 0; int k = i; var m = new Mod { Id = "prova-" + i, Group = "Prova", Title = "Modifica di prova " + (i + 1), Info = "Serve solo alla prova.", Slots = new[] { new Slot { Id = "v", On = 1, Off = 0, Get = () => v, Put = x => { Thread.Sleep(350); Interlocked.Increment(ref puts); v = x; }, Is = x => Equals(x, 1) } } }; var y = found.First(x => x.Check == id[k]); y.Level = Level.Advice; y.Points = 5; y.Fix = m.Id; plan.Add(new PlanItem { Title = m.Title, Why = m.Info, Check = id[k], Mod = m, Checked = true }); }
            var r = new ScanResult { Findings = found, Seconds = 1, When = DateTime.Now, Plan = plan }; r.States = Scanner.Checks.Select(x => found.First(y => y.Check == x.Id).Level).ToArray(); r.Tips = Scanner.Checks.Select(x => x.Title).ToArray(); r.Rate(); last = r; states = r.States; tips = r.Tips; Go("pc"); await Quiet(); int was = r.Score;
            var ask = ShowPlan(); await Task.Delay(400); var box = (ScrollViewer)askBody.Parent; box.ScrollToBottom(); await Task.Delay(100); Answer(false); await ask; ask = ShowPlan(); await Task.Delay(400); f.Check("la domanda riaperta parte dall'inizio", box.VerticalOffset == 0);
            bool inside = true; foreach (var way in new[] { FocusNavigationDirection.Down, FocusNavigationDirection.Up, FocusNavigationDirection.Left, FocusNavigationDirection.Right }) foreach (var b in new[] { askYes, askNo }) { var to = b.PredictFocus(way) as Visual; if (to != null && !to.IsDescendantOf(overlay)) inside = false; } f.Check("con una domanda aperta le frecce non escono", inside);
            Answer(true); await Task.Delay(150); var twice = DoPlan(plan); Win.Close(); f.Check("mentre lavora non si chiude", alive && working); await StartScan(); f.Check("mentre lavora non parte un altro controllo", !scanning && last == r); await twice;
            for (int i = 0; i < 60 && asking == null; i++) await Task.Delay(100); await f.Shot("44-fatto"); var words = new List<TextBlock>(); Buttons(askBody, words); f.Check("ogni modifica fatta una volta sola: " + puts, puts == 3); f.Check("il riassunto dice il voto prima e dopo", askTitle.Text == "Fatto" && words.Any(x => new System.Windows.Documents.TextRange(x.ContentStart, x.ContentEnd).Text.Contains(was + " → " + (was + 15)))); Answer(true); await ask;
            Go("pc"); f.Check("quello già fatto non si ripropone", last.Plan.All(x => x.Done));
            changed = true; Go("pc"); await Quiet(); await f.Shot("45-cambiato");
        }
        static void IconAt(DrawingContext d, double s)
        {
            // Il Contagiri, scelto il 25/12: si disegna su un foglio di 100 per 100. Sotto i 40 punti le tacche si impastano: resta un anello aperto, piu spesso.
            bool small = s < 40; double m = s < 32 ? 0 : 3; Func<int, Color> k = Tinte.Da; d.PushTransform(new ScaleTransform(s / 100, s / 100)); var box = new Rect(m, m, 100 - 2 * m, 100 - 2 * m);
            d.DrawRoundedRectangle(new LinearGradientBrush(k(0x23272E), k(0x0B0C0F), 90), null, box, 23, 23); if (s >= 32) { box.Inflate(-0.8, -0.8); d.DrawRoundedRectangle(null, new Pen(new LinearGradientBrush(Color.FromArgb(0x50, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90), 1.6), box, 22, 22); }
            var paper = new LinearGradientBrush(k(0xFFFFFF), k(0xDAD7CE), 90); var c = new Point(50, 50); Func<double, double, Point> on = (r, g) => new Point(50 + r * Math.Cos(g * Math.PI / 180), 50 + r * Math.Sin(g * Math.PI / 180));
            if (small) { double r = s < 32 ? 41 : 37; var f = new PathFigure { StartPoint = on(r, -14) }; f.Segments.Add(new ArcSegment(on(r, -82), new Size(r, r), 0, true, SweepDirection.Clockwise, true)); d.DrawGeometry(null, new Pen(paper, s < 32 ? 11 : 9.5), new PathGeometry(new[] { f })); }
            else { int n = s < 64 ? 12 : 18; for (int i = 0; i < n; i++) { double a = 2 * Math.PI * i / n - Math.PI / 2; if (!Anello.Varco(a)) Anello.Tacca(d, paper, null, c, a, 24.5, 38, s < 64 ? 9.5 : 6.6); } }
            d.DrawGeometry(null, new Pen(Anello.Oro, s < 32 ? 15 : small ? 13 : 12), Geometry.Parse(s < 32 ? "M27,49 L46,67 L88,18" : small ? "M29,50 L46.5,66 L84,21" : "M32,50 L47,64.5 L82,23")); d.Pop();
        }
        static BitmapSource IconBmp(int s) { var v = new DrawingVisual(); using (var d = v.RenderOpen()) IconAt(d, s); var b = new RenderTargetBitmap(s, s, 96, 96, PixelFormats.Pbgra32); b.Render(v); var c = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); c.Freeze(); return c; }
        void Icon_(Photos f)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 }; var data = new List<byte[]>();
            foreach (var s in sizes)
            {
                var b = IconBmp(s); if (s == 256) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using (var m = new MemoryStream()) { enc.Save(m); data.Add(m.ToArray()); } continue; }
                var px = new byte[s * s * 4]; b.CopyPixels(px, s * 4, 0); int mask = (s + 31) / 32 * 4;
                using (var m = new MemoryStream()) using (var w = new BinaryWriter(m)) { w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(s * s * 4 + mask * s); w.Write(0); w.Write(0); w.Write(0); w.Write(0); for (int y = s - 1; y >= 0; y--) w.Write(px, y * s * 4, s * 4); for (int y = s - 1; y >= 0; y--) { var row = new byte[mask]; for (int x = 0; x < s; x++) if (px[(y * s + x) * 4 + 3] == 0) row[x / 8] |= (byte)(0x80 >> (x % 8)); w.Write(row); } data.Add(m.ToArray()); }
            }
            using (var o = new BinaryWriter(File.Create(Path.Combine(f.Dir, "icona.ico")))) { o.Write((short)0); o.Write((short)1); o.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length; for (int i = 0; i < sizes.Length; i++) { o.Write((byte)(sizes[i] == 256 ? 0 : sizes[i])); o.Write((byte)(sizes[i] == 256 ? 0 : sizes[i])); o.Write((byte)0); o.Write((byte)0); o.Write((short)1); o.Write((short)32); o.Write(data[i].Length); o.Write(at); at += data[i].Length; } foreach (var x in data) o.Write(x); }
            // il foglio: misure vere e, sotto, le piccole ingrandite otto volte
            var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.NearestNeighbor); using (var d = v.RenderOpen())
                for (int k = 0; k < 2; k++) { double y = k * 480; d.DrawRectangle(new SolidColorBrush(k == 0 ? Color.FromRgb(0xF3, 0xF3, 0xF3) : Color.FromRgb(0x1C, 0x1C, 0x1C)), null, new Rect(0, y, 1100, 480)); double x = 20; foreach (var s in new[] { 256, 48, 32, 24, 16 }) { d.DrawImage(IconBmp(s), new Rect(x, y + 20, s, s)); x += s + 24; } x = 480; foreach (var s in new[] { 16, 24, 32 }) { d.DrawImage(IconBmp(s), new Rect(x, y + 100, s * 6, s * 6)); x += s * 6 + 16; } }
            var all = new RenderTargetBitmap(1100, 960, 96, 96, PixelFormats.Pbgra32); all.Render(v); f.Png(all, "icona");
        }
        // L'avviso di versione nuova e la scheda video letta da Windows, come sui PC senza NVIDIA.
        async Task Newest(Photos f)
        {
            string home = "https://github.com/okcapo-app/OkCapo/releases/tag/"; Func<string, string> ver = x => { var v = Latest.Read(x); return v == null ? "" : v.ToString(2); };
            f.Check("versione letta solo dalla pagina giusta", ver(home + "v4.10") == "4.10" && ver(home + "v12.3") == "12.3" && new[] { null, "", home, home + "v4", home + "v4.2.1", home + "v4.2/", home + "v4.2\n", home + "v4.2?x=1", home + "v999.1", home + "v-1.2", "http://github.com/okcapo-app/OkCapo/releases/tag/v4.3", "https://github.com.male.it/okcapo-app/OkCapo/releases/tag/v4.3", "https://github.com/altri/OkCapo/releases/tag/v4.3", "https://github.com/okcapo-app/OkCapo/releases" }.All(x => ver(x) == ""));
            int asked = 0; string answer = home + "v99.9"; Latest.Ask = () => { asked++; return answer; }; Action clean = () => { Store.SetPref("versione-nuova", null); Store.SetPref("versione-guardata", null); Latest.Forget(); }; clean();
            Latest.Wish = ""; Latest.Look(); bool mute = asked == 0; Latest.Wish = "no"; Latest.Look(); f.Check("finche la persona non lo sa, o se dice no, nessuna richiesta", mute && asked == 0 && Latest.Newer == null);
            Latest.Wish = ""; var may = MayLook(); await Asked(); f.Check("chi aveva gia OkCapo sceglie prima della prima richiesta", asking != null && asked == 0 && Latest.Wish == ""); await f.Shot("69-avviso"); Answer(false); await may; f.Check("chi dice no resta no, e non si richiede", Latest.Wish == "no" && asked == 0 && MayLook().IsCompleted && asking == null);
            Latest.Wish = ""; may = MayLook(); await Asked(); Answer(true); await may; f.Check("chi dice si: una richiesta", Latest.On && asked == 1); clean(); asked = 0;
            Latest.Look(); Latest.Look(); Latest.Forget(); Latest.Look(); f.Check("una richiesta sola al giorno", asked == 1 && Latest.Newer != null && Latest.Newer.ToString(2) == "99.9");
            f.Check("l'avviso vicino all'orologio c'e, e non e urgente", new Watcher().Look().Count(x => x.Key == "versione-99.9" && !x.Urgent) == 1);
            Store.SetPref("versione-nuova", Latest.Mine.ToString(2)); bool same = Latest.Newer == null; Store.SetPref("versione-nuova", "1.0"); bool older = Latest.Newer == null; Store.SetPref("versione-nuova", "9.9; robaccia"); f.Check("uguale, piu vecchia o rovinata: nessun avviso", same && older && Latest.Newer == null);
            clean(); asked = 0; answer = "https://github.com/okcapo-app/OkCapo/releases/tag/v4.2.1"; Latest.Look(); Latest.Forget(); Latest.Look(); f.Check("risposta strana: ignorata, e una volta sola al giorno", asked == 1 && Latest.Newer == null);
            clean(); asked = 0; answer = null; Latest.Look(); Latest.Look(); f.Check("senza internet: niente errori e non insiste", asked == 1 && Latest.Newer == null); clean(); answer = home + "v99.9"; Latest.Look();

            Questions(2); await Quiet(); await f.Shot("70-domanda3"); Inside(false); await Quiet(); ShowWho(); await Quiet(); await f.Shot("71-menu"); var t = Offer(Latest.Newer); await Asked(); f.Check("la domanda dice le due versioni", askTitle.Text.Contains("99.9") && asking != null); await f.Shot("72-scarica"); Answer(false); await t;
            Go("impostazioni"); await Quiet(); await Long(f, "73-impostazioni");
            Installer.Fake = new Version(1, 0); t = Replace(); await Asked(); f.Check("copia nuova aperta: si offre di aggiornare", asking != null && askTitle.Text.Contains("1.0")); await f.Shot("74-aggiorna"); Answer(false); await t;
            foreach (var v in new[] { null, Latest.Mine, new Version(99, 0) }) { Installer.Fake = v; t = Replace(); await Task.Delay(150); f.Check("non si offre se la copia installata e " + (v == null ? "assente" : v.ToString(2)), asking == null && t.IsCompleted); if (asking != null) Answer(false); } Installer.Fake = null;
            clean(); Latest.Wish = "no"; ShowWho(); f.Check("senza versione nuova il menu torna com'era", !(who.Child is StackPanel));

            // Questa scheda guardata nei due modi: con NVIDIA e come se fosse di un'altra marca.
            var nv = await Task.Run(() => Gpu.Now()); int full, hot, full2 = -1, hot2 = -1; Gpu.Strain(out full, out hot); Gpu.Way(2); var w1 = await Task.Run(() => Gpu.Now()); var clock1 = Stopwatch.StartNew(); await Task.Run(() => Gpu.Strain(out full2, out hot2)); long first = clock1.ElapsedMilliseconds; await Task.Delay(600);
            clock1.Restart(); Gpu.Load w2 = null; for (int i = 0; i < 5; i++) { w2 = Gpu.Now(); int x, y; Gpu.Strain(out x, out y); } long five = clock1.ElapsedMilliseconds; Gpu.Way(0);
            f.Note("scheda: NVIDIA " + nv.Percent + "% " + nv.Temp + " gradi, memoria " + full + ", caldo " + hot + "; Windows " + w1.Percent + "% " + w1.Temp + " gradi, memoria " + full2 + ", caldo " + hot2 + "; prima lettura " + first + " ms, cinque giri " + five + " ms");
            f.Check("memoria della scheda video uguale nei due modi", full2 >= 0 && Math.Abs(full - full2) <= 3); f.Check("temperatura uguale nei due modi", Math.Abs(nv.Temp - w1.Temp) <= 3); f.Check("la lettura di Windows non pesa", five < 250);
            Func<double, double, int> warm = (temp, warn) => Gpu.Hot(new Gpu.Heat { Temp = temp, Warn = warn }); f.Check("rallenta per il caldo solo se lo dice il driver", Gpu.Hot(null) == -1 && warm(90, 0) == -1 && warm(90, 500) == -1 && warm(0, 90) == -1 && warm(70, 90) == 0 && warm(90, 90) == 1 && warm(96, 90) == 1);
        }
        // Un PC finto e malandato, uno perfetto e una scansione a meta: servono a vedere la grafica anche quando qui va tutto bene.
        async Task Fake(Photos f)
        {
            int n = Scanner.Checks.Count; Func<string, Check> c = id => Scanner.Checks.First(x => x.Id == id); var list = new List<Finding>();
            Action<string, Level, int, string, string, Action<Finding>> add = (id, l, p, t, d, more) => { var x = new Finding { Check = id, Area = c(id).Area, Level = l, Points = p, Title = t, Detail = d }; if (more != null) more(x); list.Add(x); };
            add("spazio", Level.Problem, 9, "Il disco C: è quasi pieno", "Restano 21 GB su 476. Con così poco spazio Windows rallenta e gli aggiornamenti possono non riuscire.", x => x.Do("pulizia", "Fai spazio"));
            add("salute-dischi", Level.Problem, 12, "Un disco sta avendo problemi", "Il disco dati segnala errori. Copia subito le cose importanti su un altro disco.", x => x.How("Copia foto e documenti su un altro disco.", "Fai controllare il disco."));
            add("velocita-memoria", Level.Advice, 5, "La memoria può andare più veloce", "Va a 2133 ma è fatta per 3600. Si cambia una volta sola, nel menu della scheda madre.", x => x.How("Riavvia il PC.", "Premi Canc."));
            add("wifi", Level.Advice, 4, "Il Wi-Fi arriva debole", "Segnale al 41%. Nei giochi online può dare scatti: avvicina il PC al modem o usa un cavo.", x => x.Go("ms-settings:network-wifi", "Apri Wi-Fi"));
            add("schermi", Level.Advice, 5, "Lo schermo può essere più fluido", "Mostra 60 immagini al secondo, ma può arrivare a 144.", x => x.Do("schermo", "Sistema"));
            add("avvio", Level.Advice, 3, "Nove programmi partono da soli", "Il PC ci mette di più ad accendersi. Scegli tu quali lasciare.", x => x.Do("avvio", "Scegli"));
            add("spegnimenti", Level.Info, 0, "Tre spegnimenti improvvisi negli ultimi tre mesi", "Possono essere la corrente o il tasto tenuto premuto. L'ultimo è del 24 novembre 2026.", null);
            add("integrita", Level.Info, 0, "L'integrità della memoria è spenta", "È una protezione in più. Accenderla è più sicuro, ma può togliere qualcosa nei giochi.", x => x.Go("windowsdefender:", "Apri Sicurezza"));
            add("temperature", Level.Unknown, 0, "Temperature", "Questo PC non le fa leggere a Windows.", null); add("batteria", Level.Ok, 0, "Nessuna batteria", "È un PC fisso.", null);
            var seen = new HashSet<string>(list.Select(x => x.Check)); foreach (var x in Scanner.Checks) if (!seen.Contains(x.Id)) list.Add(new Finding { Check = x.Id, Area = x.Area, Level = Level.Ok, Title = x.Title, Detail = "Tutto a posto." });
            Func<List<Finding>, int, ScanResult> make = (l, before) => { var r = new ScanResult { Findings = l, Before = before, Seconds = 6, When = DateTime.Now, Plan = new List<PlanItem>() }; r.States = Scanner.Checks.Select(x => l.First(y => y.Check == x.Id).Level).ToArray(); r.Tips = Scanner.Checks.Select(x => { var y = l.First(z => z.Check == x.Id); return y.Title + ". " + y.Detail; }).ToArray(); r.Rate(); return r; };
            var bad = make(list, 74); bad.Plan = list.Where(x => x.Fix != null).Select((x, i) => new PlanItem { Title = x.Title, Why = x.Detail, Check = x.Check, Checked = i != 2 }).ToList();
            last = bad; states = bad.States; tips = bad.Tips; Go("pc"); await Quiet(); await Task.Delay(1200); await f.Shot("15-malandato"); await Long(f, "15-malandato"); var plan = ShowPlan(); await f.Shot("16-piano-lungo"); Answer(false); await plan;
            double w0 = Win.Width, h0 = Win.Height; foreach (var s in new[] { new[] { 940, 600 }, new[] { 1600, 1000 } }) { Win.Width = s[0]; Win.Height = s[1]; await Quiet(); await f.Shot("17-finestra-" + s[0]); } Win.Width = w0; Win.Height = h0;
            var good = make(Scanner.Checks.Select(x => new Finding { Check = x.Id, Area = x.Area, Level = Level.Ok, Title = x.Title, Detail = "Tutto a posto." }).ToList(), 96); last = good; states = good.States; tips = good.Tips; Go("pc"); await Quiet(); await Task.Delay(1200); await f.Shot("18-perfetto");
            scanning = true; stop = new CancellationTokenSource(); nowText = "Guardo: Antivirus."; states = Scanner.Checks.Select((x, i) => i < 26 ? bad.States[i] : i < 30 ? Level.Running : Level.Waiting).ToArray(); tips = new string[n]; Go("pc"); await Quiet(); await f.Shot("19-scansione-ferma"); scanning = false; last = null; states = null;
        }
        // Anche il resto della pagina, scorrendo.
        async Task Long(Photos f, string name) { for (int i = 1; i < 6 && scroll.VerticalOffset + 1 < scroll.ScrollableHeight; i++) { scroll.ScrollToVerticalOffset(scroll.VerticalOffset + scroll.ViewportHeight * 0.92); await f.Shot(name + "-" + (i + 1)); } scroll.ScrollToTop(); }
    }
}
#endif
