#if PROVA
using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OkCapoApp
{
    // Chiudere e riaprire i programmi, provato solo su programmini finti costruiti qui: mai su quelli della persona. Ogni finto si spegne da solo dopo due minuti.
    static class Finto
    {
        const string Source = @"
using System; using System.Diagnostics; using System.Drawing; using System.IO; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms;
[assembly: System.Reflection.AssemblyTitle(""NOME"")]
class Quiet : Form { protected override bool ShowWithoutActivation { get { return true; } } }
static class F
{
    static int x = -12000, y = -12000; static Form New(string t) { return new Quiet { Text = t, FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Location = new Point(x, y), Size = new Size(2, 2), MinimumSize = new Size(1, 1), ShowInTaskbar = false }; }
    [STAThread] static void Main(string[] a)
    {
        new Thread(() => { Thread.Sleep(120000); Environment.Exit(1); }) { IsBackground = true }.Start(); string how = a[0], more = a.Length > 1 ? a[1] : """"; Form f = New(""Finestra finta"");
        if (how == ""nascosto"") { Application.Run(); return; } if (how == ""browser"") { Web.Run(more); return; }
        if (how == ""posto"") { x = int.Parse(more); y = int.Parse(a[2]); f = New(""Finestra finta""); if (a.Length > 3) f.WindowState = FormWindowState.Minimized; }
        if (how == ""duro"") f.FormClosing += (s, e) => e.Cancel = true;
        if (how == ""rinasce"") f.FormClosing += (s, e) => { e.Cancel = true; Process.Start(Application.ExecutablePath, ""nascosto""); };
        if (how == ""vassoio"") f.FormClosing += (s, e) => { e.Cancel = true; f.Hide(); };
        if (how == ""modale"") f.Shown += (s, e) => New(""Salva con nome"").ShowDialog(f);
        if (how == ""domanda"") f.FormClosing += (s, e) => { e.Cancel = true; New(""Vuoi salvare?"").Show(); };
        if (how == ""due"") New(""Seconda finestra"").Show();
        if (how == ""padre"") Process.Start(more, ""nascosto"");
        if (how == ""scrive"") new Thread(() => { var b = new byte[int.Parse(more) * 1024 / 10]; using (var o = new FileStream(Application.ExecutablePath + "".dati"", FileMode.Create)) while (true) { o.Write(b, 0, b.Length); o.Flush(); if (o.Length > 20000000) o.Position = 0; Thread.Sleep(100); } }) { IsBackground = true }.Start();
        Application.Run(f);
        if (how == ""lento"") { Thread.Sleep(4000); File.WriteAllText(more, ""salvato""); }
        if (how == ""torna"") Process.Start(Application.ExecutablePath, ""finestra"");
    }
}
// Un browser finto: due finestre con la classe di quelle di Chrome e, in cima, un riquadro sempre sopra che non sente la voce Esci. Scrive nel file .sentito ogni messaggio ricevuto.
static class Web
{
    delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Cls { public uint Style; public Proc P; public int A, B; public IntPtr I, C, D, E; public string Menu, Name; }
    [DllImport(""user32.dll"", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref Cls c);
    [DllImport(""user32.dll"", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l);
    [DllImport(""user32.dll"", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport(""user32.dll"")] static extern bool ShowWindow(IntPtr h, int how);
    [DllImport(""user32.dll"")] static extern bool EnableWindow(IntPtr h, bool on);
    static Proc keep = On; static string how; static IntPtr above;
    static IntPtr New(string title, uint style, uint ex) { var h = CreateWindowExW(0x08000080 | ex, ""Chrome_WidgetWin_1"", title, style, -12000, -12000, 200, 100, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); ShowWindow(h, 4); return h; }
    static IntPtr On(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        if (m == 0x10 || m == 0x111) File.AppendAllText(Application.ExecutablePath + "".sentito"", m == 0x10 ? ""chiudi "" : h == above ? ""sopra "" : ""esci "");
        if (m == 0x111 && w.ToInt64() == 34031 && h != above) { if (how == ""chiede"") { EnableWindow(h, false); New(""Vuoi uscire dal sito?"", 0x00CF0000, 0); } else { int ms = how == ""lento"" ? 4000 : 200; new Thread(() => { Thread.Sleep(ms); Environment.Exit(0); }).Start(); } return IntPtr.Zero; }
        return DefWindowProcW(h, m, w, l);
    }
    public static void Run(string words) { how = words; var c = new Cls { P = keep, Name = ""Chrome_WidgetWin_1"" }; RegisterClassW(ref c); New(""Uno"", 0x00CF0000, 0); New(""Due"", 0x00CF0000, 0); above = New(""Video staccato"", 0x80C00000, 8); Application.Run(); }
}";
        public static string Dir, Title; static readonly List<string> made = new List<string>();
        public static void Build(string dir)
        {
            Dir = Path.Combine(Path.GetFullPath(dir), "finti"); Clear(); if (Directory.Exists(Dir)) try { Directory.Delete(Dir, true); } catch (Exception) { } Directory.CreateDirectory(Dir); Title = "Programma finto " + Process.GetCurrentProcess().Id; string exe = Path.Combine(Dir, "base.exe");
            using (var c = new Microsoft.CSharp.CSharpCodeProvider()) { var o = new CompilerParameters(new[] { "System.dll", "System.Drawing.dll", "System.Windows.Forms.dll" }, exe) { GenerateExecutable = true, CompilerOptions = "/target:winexe /platform:x64" }; var r = c.CompileAssemblyFromSource(o, Source.Replace("NOME", Title)); if (r.Errors.HasErrors) throw new Exception(r.Errors[0].ToString()); }
        }
        // Un finto acceso, con un nome suo. Si riconosce dalla cartella: nessun programma vero sta li dentro.
        public static bool Mine(int pid) { var p = Game.PathOf(pid); return p != null && p.StartsWith(Dir + "\\", StringComparison.OrdinalIgnoreCase); }
        public static string Exe(string name) { var to = Path.Combine(Dir, name + ".exe"); if (!File.Exists(to)) File.Copy(Path.Combine(Dir, "base.exe"), to); return to; }
        public static HeavyApp Open(string name, string words)
        {
            var p = Process.Start(new ProcessStartInfo(Exe(name), words) { UseShellExecute = false }); var a = new HeavyApp { Title = name, Names = new[] { name }, Only = Mine }; bool blind = words.StartsWith("nascosto") || words.Contains(" giu");
            for (int i = 0; i < 80 && !(blind ? Ready(p) : Native.Windows(new[] { p.Id }).Count > 0); i++) Thread.Sleep(100); if (words.StartsWith("due") || words.StartsWith("padre")) Thread.Sleep(600); p.Dispose(); return a;
        }
        static bool Ready(Process p) { Thread.Sleep(500); return true; }
        public static void Clear() { foreach (var p in Process.GetProcesses()) using (p) try { if (p.Id > 4 && Mine(p.Id)) { p.Kill(); p.WaitForExit(3000); } } catch (Exception) { } }
    }

    public partial class MainUi
    {
        async Task Closing(Photos f)
        {
            Finto.Build(f.Dir); var ears = Sweep.Ears; var plays = Sweep.Plays; var five = Sweep.Five; var look = Sweep.Look; var aside = Door.Aside; var run = Door.Run; var local = Door.Local; var leaving = Sweep.Leaving; var real = Door.Real; int pause = Sweep.Pause; var send = Door.Send; var chrome = HeavyApp.Known.First(a => a.Whole);
            Door.Send = (h, m, w) => { if (!Finto.Mine(Door.PidOf(h))) throw new InvalidOperationException("finestra non mia"); return send(h, m, w); };
            try
            {
                Sweep.Ears = t => new HashSet<int>(); Sweep.Five = () => false; await Task.Run(() => Shutting(f)); await Task.Run(() => Guarding(f)); await Task.Run(() => Working_(f, look)); await Task.Run(() => Returning(f, chrome)); await Task.Run(() => Leaving_(f, chrome)); await Task.Run(() => Broken(f, chrome));
                // Cosa si legge di un browser aperto nella pagina Mentre giochi.
                chrome.Only = Finto.Mine; Finto.Open("chrome", "browser"); Finto.Open("msedge", "finestra"); var edge = HeavyApp.Known.First(a => a.Names[0] == "msedge"); edge.Only = Finto.Mine; Inside(false); await Quiet(); Go("mentre"); await Quiet(); await Task.Delay(1500); await f.Shot("121-browser-da-chiudere"); await Long(f, "121-browser-da-chiudere"); Finto.Clear(); edge.Only = null; chrome.Only = p => false;
                // La riga nella pagina Gioca, dopo che il PC si e spento a meta partita.
                var exe = Path.Combine(f.Dir, "chrome.exe"); File.WriteAllText(exe, ""); chrome.Only = p => false; File.WriteAllText(Path.Combine(Store.Dir, "da-riaprire.txt"), exe + "\r\n"); Sweep.Fresh(); gameId = "fivem"; Inside(false); await Quiet(); Go("gioca"); await Quiet(); await f.Shot("120-riapri-pagine"); await Long(f, "120-riapri-pagine");
                var g = new Game { Id = "fivem", Title = "FiveM", Source = "FiveM" }; Func<Todo> row = () => Todos(g, new View { Past = new List<FpsResult>(), Tunes = new List<Tune>() }, null, null, new List<string>()).FirstOrDefault(t => t.Title == "Riapri le pagine di prima"); f.Check("spento a meta partita: la riga per riaprire le pagine c'e", row() != null && row().Info.Contains("Google Chrome"));
                playing = true; bool quiet = row() == null; playing = false; f.Check("mentre si gioca quella riga non c'e", quiet); string ran = null; Door.Run = (x, w) => ran = w; row().Go(); await Task.Delay(500); await Quiet(); f.Check("premuta: riapre le pagine e la riga sparisce (" + status.Text + ")", ran == "--restore-last-session" && row() == null);
            }
            finally { Finto.Clear(); Sweep.Ears = ears; Sweep.Plays = plays; Sweep.Five = five; Sweep.Look = look; Door.Aside = aside; Door.Run = run; Door.Local = local; Sweep.Leaving = leaving; Door.Real = real; Sweep.Pause = pause; Door.Send = send; chrome.Only = null; Sweep.Again = false; Sweep.Fresh(); File.Delete(Path.Combine(Store.Dir, "pagine-di-prima.txt")); }
        }
        // Come si chiude: prima si chiede, sei secondi, e solo dopo la forza.
        static void Shutting(Photos f)
        {
            var t = Stopwatch.StartNew(); Func<double> sec = () => t.ElapsedMilliseconds / 1000.0; string note = Path.Combine(Finto.Dir, "salvato.txt");
            var a = Finto.Open("Buono", "finestra"); t.Restart(); f.Check("programma normale: si chiude chiedendo (" + sec().ToString("0.0") + " s)", a.Close() && !a.IsRunning && sec() < 3);
            a = Finto.Open("Lento", "lento \"" + note + "\""); t.Restart(); bool ok = a.Close(); f.Check("chi salva per quattro secondi fa in tempo a finire (" + sec().ToString("0.0") + " s)", ok && File.Exists(note) && !a.IsRunning);
            a = Finto.Open("Duro", "duro"); t.Restart(); ok = a.Close(); f.Check("chi non si chiude: la forza arriva solo dopo sei secondi (" + sec().ToString("0.0") + " s)", ok && !a.IsRunning && sec() >= 6 && sec() < 11);
            a = Finto.Open("Gentile", "duro"); a.Gentle = true; ok = a.Close(); f.Check("browser e Teams che non si chiudono restano aperti, mai a forza", !ok && a.Asking && a.IsRunning); Finto.Clear();
            a = Finto.Open("Domanda", "domanda"); ok = a.Close(); f.Check("se fa una domanda resta aperto, e lo sappiamo", !ok && a.Asking && a.IsRunning && Native.Windows(a.Pids()).Count == 2); Finto.Clear();
            a = Finto.Open("Torna", "torna"); ok = a.Close(); Thread.Sleep(800); f.Check("chi si riapre da solo conta come chiuso, e non lo inseguo", ok && a.IsRunning); Finto.Clear();
            a = Finto.Open("Rinasce", "rinasce"); var old = a.Pids(); ok = a.Close(); f.Check("chi non si chiude ma intanto si riapre: la forza tocca solo quello di prima", ok && a.Pids().Count == 1 && !a.Pids().Overlaps(old)); Finto.Clear();
            a = Finto.Open("Doppio", "due"); a.Gentle = a.Single = true; ok = a.Close(); f.Check("Edge, Brave e Opera con due finestre: non le tocco", !ok && Native.Windows(a.Pids()).Count == 2); Finto.Clear();
            a = Finto.Open("Unico", "finestra"); a.Gentle = a.Single = true; ok = a.Close(); Thread.Sleep(1000); f.Check("con una finestra sola si chiudono", ok && !a.IsRunning);
            Finto.Open("Ombra", "nascosto"); Func<Crowd> seen = () => Crowd.Now(null).FirstOrDefault(c => c.Title == Finto.Title); var one = seen(); f.Check("il finto senza finestre si vede fra i processi e si puo chiudere", one != null && one.Closable && one.Count == 1);
            ok = Crowd.Close(Finto.Title, false); f.Check("senza finestre: da solo non lo chiudo mai", !ok && seen() != null); ok = Crowd.Close(Finto.Title, true); f.Check("senza finestre: se l'hai scelto e premuto tu, si", ok && seen() == null);
            Finto.Open("Vassoio", "vassoio"); t.Restart(); ok = Crowd.Close(Finto.Title, false); f.Check("chi va vicino all'orologio: da solo lo lascio li", !ok && seen() != null); ok = Crowd.Close(Finto.Title, true); f.Check("e se l'hai premuto tu si chiude", ok && seen() == null);
            Finto.Open("Rifiuta", "duro"); ok = Crowd.Close(Finto.Title, true); f.Check("chi ha una finestra e non si chiude resta aperto anche se l'hai premuto", !ok && seen() != null); Finto.Clear(); f.Check("un programma che non c'e piu conta come chiuso", Crowd.Close(Finto.Title, false));
        }
        // Chi resta aperto, e perche.
        static void Guarding(Photos f)
        {
            var why = new Dictionary<string, string>(); Sweep.Pause = 300; Func<HeavyApp, bool, bool> goes = (a, asked) => { why.Clear(); return Sweep.Safe(new List<HeavyApp> { a }, asked, why).Count == 1; }; Func<string, string> said = n => why.ContainsKey(n) ? why[n] : "";
            var app = Finto.Open("Musica", "finestra"); var none = new HashSet<int>(); HashSet<int> talk = none, play = none; Sweep.Ears = m => m ? talk : play; bool both = true;
            f.Check("fermo e silenzioso: si puo chiudere", goes(app, true) && goes(app, false) && why.Count == 0);
            foreach (bool asked in new[] { true, false }) { play = app.Pids(); talk = none; both &= !goes(app, asked) && said("Musica") == "sta suonando o è in chiamata"; play = none; talk = app.Pids(); both &= !goes(app, asked); } f.Check("chi suona o parla resta aperto, anche quando premi Gioca", both);
            play = app.Pids(); talk = none; goes(app, true); f.Check("si dice perche: " + Sweep.Told(why), Sweep.Told(why) == "Resta aperto: Musica, sta suonando o è in chiamata.");
            foreach (bool asked in new[] { true, false }) { talk = null; play = none; both &= !goes(app, asked) && said("Musica").StartsWith("non riesco a sentire"); talk = none; play = null; both &= !goes(app, asked); talk = play = null; both &= !goes(app, asked); app.Title = "Adobe Creative Cloud"; both &= goes(app, asked); app.Title = "Epic Games"; both &= goes(app, asked); app.Title = "Musica"; } f.Check("audio che non si legge: si chiudono solo Epic, Riot e Adobe", both); talk = play = none;
            Finto.Clear(); app = Finto.Open("Aspetta", "modale"); Thread.Sleep(800); int went = 0; var post = Door.Send; Door.Send = (h, m, w) => { went++; return true; }; bool left; both = !goes(app, true) && said("Aspetta") == "ti sta chiedendo una cosa" && !goes(app, false) && !Door.Leave(app, out left) && !left && went == 0; Door.Send = post; f.Check("chi ha gia una domanda aperta resta aperto e non riceve niente", both && Native.Windows(app.Pids()).Count == 2);
            Finto.Clear(); app = Finto.Open("Padre", "padre \"" + Finto.Exe("Figlio") + "\""); int kid = Process.GetProcessesByName("Figlio").Select(p => p.Id).FirstOrDefault(Finto.Mine); play = new HashSet<int> { kid }; f.Check("la musica esce da un programma figlio: resta aperto il padre", kid > 0 && !goes(app, true) && said("Padre").StartsWith("sta suonando")); play = none;
            var plays = Sweep.Plays; Sweep.Plays = (n, p) => n == "Figlio.exe"; f.Check("chi ha aperto un gioco resta aperto", !goes(app, true) && said("Padre") == "ha un gioco aperto"); Sweep.Plays = (n, p) => { throw new Friendly("prova"); }; f.Check("processi che non si leggono: resta aperto", !goes(app, true) && said("Padre").StartsWith("non riesco")); Sweep.Plays = plays;
            app.Title = "Discord"; Sweep.Five = () => true; bool held = !goes(app, true) && said("Discord") == "serve a FiveM"; app.Title = "Steam"; held &= !goes(app, true); app.Title = "Altro"; held &= goes(app, true); Sweep.Five = () => false; app.Title = "Discord"; held &= goes(app, true); f.Check("con FiveM aperto Discord e Steam restano, comunque si arrivi qui", held); Finto.Clear();
            app = Finto.Open("Doppio", "due"); app.Single = app.Gentle = true; f.Check("Edge con due finestre: resta aperto e si dice", !goes(app, true) && said("Doppio").StartsWith("ha più finestre")); Finto.Clear();
            Finto.Open("Ombra", "nascosto"); var other = new HeavyApp { Title = Finto.Title, Names = new string[0] }; f.Check("programma scelto da te, senza finestre: da solo resta aperto", !goes(other, false) && said(Finto.Title).StartsWith("è acceso senza finestre") && goes(other, true) && other.Pressed); play = new HashSet<int>(Crowd.Now(null).First(c => c.Title == Finto.Title).Pids); f.Check("programma scelto da te che suona: resta aperto", !goes(other, true)); play = none; Finto.Clear();
            Store.SetPref("chiudi", "altro:" + Finto.Title + "|"); Finto.Open("Ombra", "nascosto"); var got = Sweep.For(null); f.Check("dalla scelta alla chiusura: da solo no", got.Count == 1 && Sweep.Close(got, false).Count == 0 && Crowd.Now(null).Any(c => c.Title == Finto.Title)); got = Sweep.Safe(Sweep.For(null), true, why); f.Check("dalla scelta alla chiusura: premuto si", got.Count == 1 && Sweep.Close(got, false).Count == 1); Store.SetPref("chiudi", null);
            // Gli schermi veri di questo PC, con una finestra finta di due punti: nessuno la vede.
            var walls = System.Windows.Forms.Screen.AllScreens; var main = walls.First(s => s.Primary); app = Finto.Open("Qui", "posto " + (main.Bounds.X + 9) + " " + (main.Bounds.Y + 9)); f.Check("sullo schermo principale: si puo chiudere", goes(app, true)); Finto.Clear();
            var side = walls.FirstOrDefault(s => !s.Primary); if (side == null) f.Note("un solo schermo: il secondo non si prova"); else { app = Finto.Open("La", "posto " + (side.Bounds.X + 9) + " " + (side.Bounds.Y + 9)); f.Check("sul secondo schermo: resta aperto e si dice", !goes(app, true) && said("La") == "è aperto sul secondo schermo"); Finto.Clear(); app = Finto.Open("La", "posto " + (side.Bounds.X + 9) + " " + (side.Bounds.Y + 9) + " giu"); f.Check("sul secondo schermo ma ridotto a icona: si puo chiudere", goes(app, true)); Finto.Clear(); }
            // Solo uno sguardo ai programmi veri di questo PC, senza chiudere niente: quanto ci mette e cosa direbbe.
            { Sweep.Ears = Sound.Active; Sweep.Pause = 2000; Store.SetPref("chiudi", string.Join("|", HeavyApp.Known.Select(x => x.Title).ToArray())); why.Clear(); var all = Sweep.For(null); var t = Stopwatch.StartNew(); var ok = Sweep.Safe(all, true, why); f.Check("uno sguardo ai programmi veri: finisce in tempo (" + (t.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s)", t.ElapsedMilliseconds < 12000 && ok.Count + why.Count == all.Count); f.Note("si potrebbero chiudere: " + string.Join(", ", ok.Select(x => x.Title).ToArray()) + ". " + Sweep.Told(why)); Store.SetPref("chiudi", null); Sweep.Pause = 300; Sweep.Ears = m => m ? talk : play; }
            f.Check("un elenco vuoto non fa niente", Sweep.Safe(new List<HeavyApp>(), true, why).Count == 0); var ghost = new HeavyApp { Title = "Fantasma", Names = new[] { "non-esiste-davvero" } }; f.Check("un programma gia chiuso non dà errori", goes(ghost, true) && ghost.Close());
        }
        // Chi sta scaricando o copiando: solo le scritture, tre volte di fila.
        static void Working_(Photos f, Func<Dictionary<long, Busy.One>> look)
        {
            var why = new Dictionary<string, string>(); Sweep.Pause = 1000; Func<HeavyApp, bool> goes = a => { why.Clear(); return Sweep.Safe(new List<HeavyApp> { a }, true, why).Count == 1; };
            var app = Finto.Open("Scarica", "scrive 4000"); f.Check("scrive 4 mega al secondo: resta aperto e si dice", !goes(app) && why["Scarica"] == "sta scaricando o copiando"); int n = 0; Sweep.Look = () => { if (n++ > 0) throw new Friendly("prova"); return look(); }; f.Check("letture che si rompono a meta: resta aperto", !goes(app) && why["Scarica"].StartsWith("non riesco")); Sweep.Look = look; Finto.Clear();
            app = Finto.Open("Piano", "scrive 300"); var t = Stopwatch.StartNew(); f.Check("scrive poco, come Discord fermo: si puo chiudere", goes(app)); f.Check("e non si aspetta per niente (" + (t.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s)", t.ElapsedMilliseconds < 2600);
            // Una raffica sola e poi niente: non e uno scaricamento. E chi legge tanto senza scrivere non conta.
            long add = 0; int pid = app.Pids().First(); Func<long, long, Dictionary<long, Busy.One>> fake = (w, r) => { var d = look(); d[pid].Write = w; d[pid].Read = r; return d; }; Sweep.Look = () => fake(add == 0 ? 0 : 50 << 20, add++ * (90 << 20)); f.Check("una raffica sola, o tante letture: non e uno scaricamento", goes(app)); Sweep.Look = look; Finto.Clear();
        }
        // L'uscita di Chrome con un browser finto: quale finestra riceve la richiesta, quante volte, e cosa resta scritto. E chi serve all'ultimo momento.
        static void Leaving_(Photos f, HeavyApp chrome)
        {
            string list = Path.Combine(Store.Dir, "da-riaprire.txt"), heard = Finto.Exe("chrome") + ".sentito"; bool held; var real = Door.Real; var t = Stopwatch.StartNew(); Func<string> sec = () => (t.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s", got = () => File.Exists(heard) ? File.ReadAllText(heard).Trim() : "", noted = () => File.Exists(list) ? File.ReadAllText(list).Trim() : "";
            chrome.Only = Finto.Mine; Sweep.Again = true; Sweep.Ears = m => new HashSet<int>(); Action<string> open = w => { Finto.Clear(); File.Delete(heard); File.Delete(list); Finto.Open("chrome", "browser " + w); Thread.Sleep(600); }; Func<int> shut = () => Sweep.Close(new[] { chrome }, true).Count;
            open(""); var all = Native.Windows(chrome.Pids()); f.Check("browser finto: due finestre, e in cima un riquadro che sta sempre sopra", all.Count == 3 && Native.TitleOf(all[0]) == "Video staccato"); var why = new Dictionary<string, string>(); int n = shut(); Sweep.Safe(new List<HeavyApp> { chrome }, true, why); f.Check("un altro browser con lo stesso nome non riceve niente e resta aperto", n == 0 && got() == "" && noted() == "" && chrome.IsRunning && why.ContainsKey(chrome.Title) && why[chrome.Title].StartsWith("non è il Chrome di Google"));
            f.Check("solo il Chrome di Google riceve quel comando", real(@"C:\Program Files\Google\Chrome\Application\chrome.exe") && real(@"C:\Users\x\AppData\Local\Google\Chrome SxS\Application\chrome.exe") && !real(@"C:\Users\x\AppData\Local\CentBrowser\Application\chrome.exe") && !real(@"C:\Chromium\chrome.exe") && !real(null));
            Door.Real = x => real(x) || x != null && x.StartsWith(Finto.Dir, StringComparison.OrdinalIgnoreCase); t.Restart(); n = shut(); f.Check("Esci va a una finestra normale, una volta sola, e si chiude tutto (" + sec() + ", sentito: " + got() + ")", n == 1 && got() == "esci" && !chrome.IsRunning && noted().EndsWith("\\chrome.exe") && t.ElapsedMilliseconds < 5000);
            open("chiede"); n = shut(); f.Check("se chiede una conferma resta aperto, e resta segnato", n == 0 && chrome.Asking && chrome.IsRunning && got() == "esci" && noted().EndsWith("\\chrome.exe")); t.Restart(); n = shut(); f.Check("con la domanda aperta non riceve altro (" + sec() + ")", n == 0 && got() == "esci" && t.ElapsedMilliseconds < 4000 && noted().Split('\n').Length == 1); f.Check("e a fine partita non se ne apre un altro", Sweep.Reopen() == 0 && noted() == ""); string pages = Path.Combine(Store.Dir, "pagine-di-prima.txt"); held = Sweep.Lost().Count == 0 && File.Exists(pages); Finto.Clear(); f.Check("dice di si solo dopo la partita: le pagine si possono ancora rimettere", held && Sweep.Lost().Count == 1); File.Delete(pages);
            open("lento"); var job = Task.Run(shut); bool early = false; for (int i = 0; i < 35 && !early; i++) { Thread.Sleep(100); early = noted().Length > 0 && chrome.IsRunning; } f.Check("si segna prima che si chiuda: se manca la corrente a meta si sa cosa riaprire", early && job.Result == 1 && !chrome.IsRunning);
            open(""); using (new FileStream(list, FileMode.Create, FileAccess.ReadWrite, FileShare.None)) n = shut(); f.Check("se non riesco a segnarlo non lo chiudo", n == 0 && chrome.IsRunning && got() == ""); Finto.Clear(); File.Delete(list); chrome.Only = p => false;
            // Fra il primo sguardo e la chiusura puo passare un minuto.
            var none = new HashSet<int>(); var app = Finto.Open("Arriva", "finestra"); var mine = app.Pids(); Func<bool> stays = () => Sweep.Close(new[] { app }, false).Count == 0 && app.IsRunning; Sweep.Ears = m => m ? mine : none; held = stays(); Sweep.Ears = m => m ? none : null; held &= stays(); Sweep.Ears = m => none; f.Check("una chiamata arrivata nel frattempo: resta aperto", held);
            app.Title = "Discord"; Sweep.Five = () => true; held = stays(); app.Title = "Steam"; held &= stays(); Sweep.Five = () => false; f.Check("FiveM aperto nel frattempo: Discord e Steam restano", held); var plays = Sweep.Plays; Sweep.Plays = (x, p) => x == "Arriva.exe"; held = stays(); Sweep.Plays = plays; app.Title = "Arriva"; f.Check("un gioco aperto nel frattempo da lui: resta aperto, e poi si chiude", held && !stays()); Finto.Clear();
            app = Finto.Open("Muto", "nascosto"); t.Restart(); bool ok = app.Close(); f.Check("chi non ha finestre non fa aspettare sei secondi (" + sec() + ")", ok && !app.IsRunning && t.ElapsedMilliseconds >= 2400 && t.ElapsedMilliseconds < 5500);
            // Lo stesso programma, aperto anche da un altro utente rimasto collegato.
            Finto.Open("Ombra", "nascosto"); Finto.Open("Ombra2", "nascosto"); Func<string, int> id = x => Process.GetProcessesByName(x).Select(p => p.Id).FirstOrDefault(Finto.Mine); int his = id("Ombra2"); var ours = Crowd.Ours; Crowd.Ours = x => x != his && ours(x); ok = Crowd.Close(Finto.Title, true); Crowd.Ours = ours; f.Check("il programma di un altro utente con lo stesso nome resta aperto", ok && his > 0 && id("Ombra2") == his && id("Ombra") == 0); Finto.Clear();
        }
        // Le cose storte a fine partita: niente deve perdersi in silenzio.
        static void Broken(Photos f, HeavyApp chrome)
        {
            string list = Path.Combine(Store.Dir, "da-riaprire.txt"), pages = Path.Combine(Store.Dir, "pagine-di-prima.txt"), exe = Path.Combine(f.Dir, "chrome.exe"), hello = Path.Combine(Store.Dir, "riaperto.html"); File.WriteAllText(exe, ""); File.Delete(pages); chrome.Only = p => false; Sweep.Again = true; int ran = 0;
            Door.Run = (x, w) => { throw new InvalidOperationException("prova"); }; File.WriteAllText(list, exe + "\r\n"); f.Check("il browser non parte: resta la riga per riprovare, anche dopo un'altra volta", Sweep.Reopen() == 0 && Sweep.Lost().Count == 1 && Sweep.Restore() == 0 && Sweep.Lost().Count == 1); Door.Run = (x, w) => ran++; File.Delete(pages);
            File.WriteAllText(list, exe + "\r\n"); int n; using (new FileStream(list, FileMode.Open, FileAccess.Read, FileShare.Read)) n = Sweep.Reopen(); f.Check("un foglio che non si cancella non impedisce di riaprire", n == 1 && ran == 1); File.Delete(list);
            string who = Path.Combine(Door.Local(), @"Google\Chrome\User Data"), few = Path.Combine(who, "Local State"); Directory.CreateDirectory(who); File.WriteAllText(few, "{\"profile\":{\"info_cache\":{\"Default\":{},\"Profile 1\":{}}}}"); File.Delete(hello); Directory.CreateDirectory(hello); string words = Door.Way(@"C:\Program Files\Google\Chrome\Application\chrome.exe")[1]; Directory.Delete(hello); File.Delete(few); f.Check("la paginetta non si scrive: il browser si riapre lo stesso", words == "--restore-last-session");
            File.WriteAllText(pages, exe); bool ok; using (new EventWaitHandle(false, EventResetMode.ManualReset, Turbo.Name)) ok = Sweep.Lost().Count == 0 && File.Exists(pages); f.Check("mentre il guardiano segue una partita la riga non c'e, dopo si", ok && Sweep.Lost().Count == 1); File.SetLastWriteTime(pages, DateTime.Now.AddDays(-4)); f.Check("dopo tre giorni non si propone piu", Sweep.Lost().Count == 0 && !File.Exists(pages));
            var a = Sound.Sure(false); var b = Sound.Sure(true); if (a == null || b == null) f.Note("un dispositivo audio di questo PC non si legge: qui si chiuderebbero solo Epic, Riot e Adobe"); else f.Check("tutti i dispositivi audio di questo PC si leggono", true);
        }
        // Cosa si riapre, da dove e con quali parole.
        static void Returning(Photos f, HeavyApp chrome)
        {
            var ran = new List<string>(); Door.Run = (x, w) => ran.Add(Path.GetFileName(x) + "|" + w); string list = Path.Combine(Store.Dir, "da-riaprire.txt"), pages = Path.Combine(Store.Dir, "pagine-di-prima.txt"), exe = Path.Combine(f.Dir, "chrome.exe"); File.WriteAllText(exe, ""); File.Delete(pages); chrome.Only = p => false; Sweep.Again = true;
            string home = Path.Combine(f.Dir, "casa"), dis = Path.Combine(home, "Discord"), old = Path.Combine(dis, @"app-1.0.1\Discord.exe"); if (Directory.Exists(home)) Directory.Delete(home, true); Directory.CreateDirectory(dis); Door.Local = () => home; Func<string> way = () => string.Join("|", Door.Way(old)).Replace(home, "");
            f.Check("Discord senza il suo avvio: si riapre da dov'era", way() == @"\Discord\app-1.0.1\Discord.exe|"); File.WriteAllText(Path.Combine(dis, "Update.exe"), ""); f.Check("Discord dal suo aggiornatore", way() == @"\Discord\Update.exe|--processStart Discord.exe"); File.WriteAllText(Path.Combine(dis, "Discord.exe"), ""); f.Check("Discord dal suo avvio giusto", way() == @"\Discord\Discord.exe|"); f.Check("un Discord in un'altra cartella resta il suo", Door.Way(@"D:\Altro\Discord.exe")[0] == @"D:\Altro\Discord.exe");
            f.Check("le parole giuste per ognuno", new[] { "chrome", "msedge", "brave", "opera" }.All(x => Door.Way(@"C:\x\" + x + ".exe")[1] == "--restore-last-session") && Door.Way(@"C:\x\Spotify.exe")[1] == "--minimized" && Door.Way(@"C:\x\Signal.exe")[1] == "--start-in-tray" && Door.Way(@"C:\x\firefox.exe")[1] == "" && Door.Way(@"C:\x\Telegram.exe")[1] == "");
            // Con piu profili Chrome all'avvio chiede chi sei e non rimette niente: allora si aggiunge una pagina nostra, che si chiude da sola.
            string who = Path.Combine(home, @"Google\Chrome\User Data"), goo = @"C:\Program Files\Google\Chrome\Application\chrome.exe", few = Path.Combine(who, "Local State"); Directory.CreateDirectory(who); Func<string, string> says = t => { File.WriteAllText(few, t); return Door.Way(goo)[1]; };
            f.Check("un profilo solo: nessuna pagina in piu", says("{\"profile\":{\"info_cache\":{\"Default\":{}}}}") == "--restore-last-session"); string two = says("{\"profile\":{\"info_cache\":{\"Default\":{},\"Profile 1\":{}}}}"); f.Check("due profili: con la pagina che si chiude da sola", Regex.IsMatch(two, "^--restore-last-session \"file:///[^\" ]+/riaperto\\.html\"$") && File.ReadAllText(Path.Combine(Store.Dir, "riaperto.html")).Contains("window.close()"));
            f.Check("elenco dei profili rovinato: si aggiunge lo stesso, e senza elenco no", says("{rotto") == two && says("{\"profile\":[]}") == "--restore-last-session" && Door.Way(@"C:\Altro\chrome.exe")[1] == "--restore-last-session"); File.Delete(few);
            File.WriteAllText(list, exe + "\r\n" + exe + "\r\nC:\\Windows\\System32\\charmap.exe\r\n" + exe + " --brutto\r\nC:\\non\\esiste\\chrome.exe\r\n<>|\r\n"); int n = Sweep.Reopen(); f.Check("si riapre una volta sola, solo chi si conosce, e le parole scritte nel foglio non valgono: " + string.Join(", ", ran.ToArray()), n == 1 && ran.Count == 1 && ran[0] == "chrome.exe|--restore-last-session" && !File.Exists(list));
            ran.Clear(); File.WriteAllText(list, exe + "\r\n"); Sweep.Leaving = () => true; n = Sweep.Reopen(); f.Check("il PC si sta spegnendo: non apro niente, ma le pagine restano segnate", n == 0 && ran.Count == 0 && !File.Exists(list) && Sweep.Lost().SequenceEqual(new[] { "Google Chrome" })); Sweep.Leaving = () => false;
            f.Check("il segno resta finche nessuno lo usa", Sweep.Lost().Count == 1 && Sweep.Restore() == 1 && ran.Count == 1 && Sweep.Lost().Count == 0 && Sweep.Restore() == 0);
            File.WriteAllText(list, exe + "\r\n"); Sweep.Fresh(); f.Check("spento a meta partita: il browser resta da riaprire", !File.Exists(list) && Sweep.Lost().Count == 1); File.Delete(pages); File.WriteAllText(list, @"C:\x\Spotify.exe" + "\r\n"); Sweep.Fresh(); f.Check("per la musica non si insiste", Sweep.Lost().Count == 0 && !File.Exists(pages));
            File.WriteAllText(list, exe + "\r\n"); f.Check("partita ancora aperta: niente riga", Sweep.Lost().Count == 0 && File.Exists(list)); File.SetLastWriteTime(list, new DateTime(2020, 1, 1)); f.Check("foglio di prima dell'accensione: la riga c'e", Sweep.Lost().Count == 1 && !File.Exists(list)); File.Delete(pages);
            File.WriteAllText(pages, "C:\\Windows\\System32\\cmd.exe\r\nrovinato\r\n"); f.Check("foglio rovinato: niente riga e niente si apre", Sweep.Lost().Count == 0 && Sweep.Restore() == 0); ran.Clear(); File.WriteAllText(list, exe); Sweep.Again = false; f.Check("se non lo vuoi non riapro niente", Sweep.Reopen() == 0 && ran.Count == 0 && Sweep.Lost().Count == 0); Sweep.Again = true;
            // Le parole di avvio, lette dai programmi finti: un browser aperto da un altro programma non e quello della persona.
            Func<string, bool> odd = words => { Finto.Open("Assunto", "nascosto " + words); var ids = Process.GetProcessesByName("Assunto").Select(p => p.Id).Where(Finto.Mine).ToList(); bool s = Door.Strange(ids).Count == ids.Count && ids.Count == 1; Finto.Clear(); return s; };
            f.Check("browser aperto da un altro programma: riconosciuto", odd("--user-data-dir=C:\\x") && odd("--headless=new") && odd("--remote-debugging-port=0")); f.Check("il browser normale resta il suo", !odd("") && !odd("--profile-directory=Default") && !odd("--type=crashpad-handler --user-data-dir=C:\\x"));
        }
    }
}
#endif
