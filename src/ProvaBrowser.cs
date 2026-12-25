#if PROVA
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace OkCapoApp
{
    // La prova vera con un browser separato: cartella sua, senza internet, su una scrivania di Windows a parte che nessuno vede (ProvaDietro.cs). Da rifare prima di ogni uscita: foto.sh <cartella> "chrome1", poi "chrome2", "chrome3" e "edge", uno alla volta.
    // Il browser della persona non si tocca: ogni messaggio parte solo dopo aver controllato che la finestra sia di un processo nato da qui e con la cartella di prova nella sua riga di avvio.
    sealed class ProvaBrowser
    {
        // Parla con il browser di prova: chi c'e, in quale finestra e di quale profilo.
        sealed class Wire_ : IDisposable
        {
            readonly ClientWebSocket s = new ClientWebSocket(); int n;
            public Wire_(string url) { if (!s.ConnectAsync(new Uri(url), CancellationToken.None).Wait(6000)) throw new Exception("il browser di prova non risponde"); }
            public Dictionary<string, object> Ask(string method, Dictionary<string, object> pars)
            {
                int id = ++n; var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; var b = Encoding.UTF8.GetBytes(js.Serialize(new Dictionary<string, object> { { "id", id }, { "method", method }, { "params", pars ?? new Dictionary<string, object>() } }));
                using (var stop = new CancellationTokenSource(8000))
                {
                    s.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, stop.Token).Wait(); var buf = new byte[65536];
                    while (true) { var m = new MemoryStream(); WebSocketReceiveResult r; do { r = s.ReceiveAsync(new ArraySegment<byte>(buf), stop.Token).Result; m.Write(buf, 0, r.Count); } while (!r.EndOfMessage); var d = js.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(m.ToArray())); object got; if (d.TryGetValue("id", out got) && Convert.ToInt32(got) == id) { object res; return d.TryGetValue("result", out res) ? (Dictionary<string, object>)res : null; } }
                }
            }
            public void Dispose() { try { s.Dispose(); } catch (Exception) { } }
        }
        class Page { public string Id, Url, Profile; public int Window; }

        readonly Photos f; readonly string name, exe, data, down, site; readonly Dictionary<int, long> roots = new Dictionary<int, long>(); readonly HeavyApp app; readonly List<string> sent = new List<string>(); int strays;
        ProvaBrowser(Photos f, HeavyApp app, string exe) { this.f = f; this.app = app; this.exe = exe; name = app.Names[0]; string dir = Path.Combine(Path.GetFullPath(f.Dir), "browser-" + name); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (Exception) { dir += "-" + Process.GetCurrentProcess().Id; } data = Path.Combine(dir, "dati"); down = Path.Combine(dir, "scaricati"); site = Path.Combine(dir, "pagine"); foreach (var d in new[] { Path.Combine(data, "Default"), down, site }) Directory.CreateDirectory(d); }

        // ---- solo i processi nati da qui
        HashSet<int> mineNow = new HashSet<int>(); int mineAt; readonly object gate = new object();
        HashSet<int> Mine()
        {
            lock (gate)
            {
                if (mineAt != 0 && unchecked((uint)(Environment.TickCount - mineAt)) < 120) return mineNow; var up = Native.Parents(); var all = Busy.Photo(); var l = new HashSet<int>(); var good = new Dictionary<int, bool>(); string file = name + ".exe";
                foreach (var x in all.Where(x => string.Equals(x.Value.Name, file, StringComparison.OrdinalIgnoreCase)))
                {
                    int top = (int)x.Key, p; Busy.One o; for (int i = 0; i < 12 && up.TryGetValue(top, out p) && all.TryGetValue(p, out o) && string.Equals(o.Name, file, StringComparison.OrdinalIgnoreCase) && o.Born <= all[top].Born; i++) top = p; bool ok; long born;
                    if (!good.TryGetValue(top, out ok)) good[top] = ok = roots.TryGetValue(top, out born) && born == all[top].Born && (Door.LineOf(top) ?? "").IndexOf(data, StringComparison.OrdinalIgnoreCase) >= 0; if (ok) l.Add((int)x.Key);
                }
                mineAt = Environment.TickCount; if (mineAt == 0) mineAt = 1; return mineNow = l;
            }
        }
        void Start(string words)
        {
            var p = Process.Start(new ProcessStartInfo(exe, words + " --user-data-dir=\"" + data + "\" --no-first-run --no-default-browser-check --disable-background-networking --disable-component-update --disable-sync --host-resolver-rules=\"MAP * ~NOTFOUND , EXCLUDE 127.0.0.1\" --remote-debugging-port=0 --window-position=-20000,0 --window-size=900,700") { UseShellExecute = false });
            var b = Door.Born(new[] { p.Id }); lock (gate) { foreach (var x in b) roots[x.Key] = x.Value; mineAt = 0; } p.Dispose();
        }
        string Hub { get { return Path.Combine(data, "DevToolsActivePort"); } }
        Wire_ Talk() { for (int i = 0; ; i++) try { var l = File.ReadAllLines(Hub); return new Wire_("ws://127.0.0.1:" + l[0] + l[1]); } catch (Exception) { if (i > 100) throw; Thread.Sleep(200); } }
        Wire_ TalkTo(string page) { var l = File.ReadAllLines(Hub); return new Wire_("ws://127.0.0.1:" + l[0] + "/devtools/page/" + page); }
        List<Page> Pages()
        {
            var l = new List<Page>(); using (var w = Talk()) foreach (Dictionary<string, object> t in (System.Collections.IEnumerable)w.Ask("Target.getTargets", null)["targetInfos"])
            {
                if (Convert.ToString(t["type"]) != "page") continue; string id = Convert.ToString(t["targetId"]); object c; var at = w.Ask("Browser.getWindowForTarget", new Dictionary<string, object> { { "targetId", id } }); if (at == null) continue;
                l.Add(new Page { Id = id, Url = Convert.ToString(t["url"]), Profile = t.TryGetValue("browserContextId", out c) ? Convert.ToString(c) : "", Window = Convert.ToInt32(at["windowId"]) });
            }
            return l;
        }
        // Una riga che dice tutto: profili, finestre e pagine. Se prima e dopo e uguale, e tornato tutto.
        static string Shape(IEnumerable<Page> l) { return string.Join("  +  ", l.GroupBy(p => p.Profile).Select(g => "profilo " + string.Join(" ", g.GroupBy(p => p.Window).Select(w => "[" + string.Join(", ", w.Select(p => Path.GetFileName(p.Url)).OrderBy(x => x, StringComparer.Ordinal).ToArray()) + "]").OrderBy(x => x, StringComparer.Ordinal).ToArray())).OrderBy(x => x, StringComparer.Ordinal).ToArray()); }
        static string Count(ICollection<Page> l) { return l.Select(p => p.Window).Distinct().Count() + " finestre, " + l.Count + " pagine, " + l.Select(p => p.Profile).Distinct().Count() + " profili"; }
        // Aspetta che le finestre ci siano e che non cambi piu niente. Prima si guarda da fuori, e solo dopo si parla con il browser: mentre si sta aprendo non va disturbato.
        List<Page> Settle(int pages, int sec)
        {
            var l = new List<Page>(); string old = ""; var t = Stopwatch.StartNew(); while (Windows_().Count == 0 && t.Elapsed.TotalSeconds < sec) Thread.Sleep(250); Thread.Sleep(700);
            do { try { l = Pages(); } catch (Exception e) { f.Note("   (non risponde: " + e.GetBaseException().Message + ")"); l = new List<Page>(); } string now = Shape(l); if (l.Count >= pages && now == old) return l; old = now; Thread.Sleep(600); } while (t.Elapsed.TotalSeconds < sec); return l;
        }
        string Site(string title, string body) { var p = Path.Combine(site, title + ".html"); if (!File.Exists(p)) File.WriteAllText(p, "<!doctype html><meta charset=utf-8><title>" + title + "</title><h1>" + title + "</h1>" + body, Encoding.UTF8); return "\"" + new Uri(p).AbsoluteUri + "\""; }
        List<IntPtr> Windows_() { return Native.Windows(Mine()).Where(h => Door.ClassOf(h) == "Chrome_WidgetWin_1").ToList(); }
        string Seen() { return string.Join(" / ", Native.Windows(Mine()).Select(h => Door.ClassOf(h) + ": " + Native.TitleOf(h)).ToArray()); }
        List<HeavyApp> Me { get { return new List<HeavyApp> { app }; } }
        bool Gone(int sec) { for (var t = Stopwatch.StartNew(); t.Elapsed.TotalSeconds < sec; Thread.Sleep(200)) { lock (gate) mineAt = 0; if (Mine().Count == 0) return true; } return false; }
        // Rimette in moto la stessa strada che usa OkCapo a fine partita.
        int Back() { try { File.Delete(Hub); } catch (IOException) { } return Sweep.Reopen(); }
        // Un tasto a una finestra del browser di prova, come farebbe la persona davanti a una domanda.
        void Key(IntPtr h, int key) { Door.Send(h, 0x100, key); Thread.Sleep(80); Door.Send(h, 0x101, key); }

        public static void Run(Photos f, string what)
        {
            bool edge = what == "edge"; var app = HeavyApp.Known.First(a => a.Names[0] == (edge ? "msedge" : "chrome")); string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), p86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), rest = edge ? @"Microsoft\Edge\Application\msedge.exe" : @"Google\Chrome\Application\chrome.exe";
            var exe = new[] { Path.Combine(pf, rest), Path.Combine(p86, rest) }.FirstOrDefault(File.Exists); if (exe == null) { f.Note(app.Title + " qui non c'e: la prova vera non si fa"); return; }
            f.Note(app.Title + " " + FileVersionInfo.GetVersionInfo(exe).ProductVersion + ", cartella di prova separata"); var t = new ProvaBrowser(f, app, exe); var others = Door.Born(new HashSet<int>(Process.GetProcessesByName(app.Names[0]).Select(p => p.Id))); // quelli della persona, prima
            var send = Door.Send; var run = Door.Run; var state = Door.State; bool again = Sweep.Again; Door.State = p => Path.Combine(t.data, "Local State");
            try
            {
                Door.Send = (h, m, w) => { int pid = Door.PidOf(h); if (pid == 0) return false; if (!t.Mine().Contains(pid)) { t.strays++; throw new InvalidOperationException("finestra non mia: niente messaggi"); } t.sent.Add(m + "/" + w); return send(h, m, w); };
                Door.Run = (x, w) => { if (!x.Equals(exe, StringComparison.OrdinalIgnoreCase)) throw new Exception("programma sbagliato: " + x); t.Start(w); }; Sweep.Again = true; Sweep.Fresh();
                f.Check("il browser di prova non esiste ancora, e quello della persona non e in elenco", t.Mine().Count == 0); app.Only = p => t.Mine().Contains(p); if (edge) t.OneWindow(); else if (what == "chrome1") t.Alone(); else { t.second = what == "chrome3"; t.Whole(); }
            }
            catch (Exception e) { f.Check("prova del browser interrotta: " + e, false); }
            finally
            {
                t.over = true; foreach (var id in t.Mine()) try { using (var p = Process.GetProcessById(id)) p.Kill(); } catch (Exception) { } Door.Send = send; Door.Run = run; Door.State = state; Sweep.Again = again; app.Only = null; File.Delete(Path.Combine(Store.Dir, "da-riaprire.txt")); File.Delete(Path.Combine(Store.Dir, "pagine-di-prima.txt"));
                f.Check("nessun messaggio e partito verso finestre di altri", t.strays == 0); if (others.Count > 0) { var root = others.OrderBy(x => x.Value).First(); f.Check("il browser della persona e rimasto acceso (" + Door.Left(others) + " processi di prima su " + others.Count + ")", Door.Left(new Dictionary<int, long> { { root.Key, root.Value } }) == 1); }
            }
        }

        // ---- Chrome: due profili, tre finestre
        void Whole()
        {
            File.WriteAllText(Path.Combine(data, @"Default\Preferences"), new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "download", new Dictionary<string, object> { { "default_directory", down }, { "prompt_for_download", false } } } }));
            Start("--profile-directory=Default --new-window " + Site("uno", "") + " " + Site("due", "")); Settle(2, 25); Start("--profile-directory=Default --new-window " + Site("tre", "")); Settle(3, 15); Start("--profile-directory=\"Profile 1\" --new-window " + Site("quattro", "") + " " + Site("cinque", "")); var before = Settle(5, 20); string was = Shape(before); f.Note("aperto: " + Count(before) + "  ->  " + was);
            if (second) { Load(was); Rest(was); return; } f.Check("pronti: 3 finestre, 5 pagine, 2 profili", Count(before) == "3 finestre, 5 pagine, 2 profili" && Windows_().Count == 3); app.Only = null; var normal = app.Pids(); var mine = new HashSet<int>(Mine()); app.Only = p => Mine().Contains(p); f.Check("un Chrome aperto da un altro programma non e nell'elenco di quelli da chiudere", mine.Count > 0 && !normal.Overlaps(mine));
            for (int turn = 1; turn <= 3; turn++)
            {
                if (turn == 2) { foreach (var h in Windows_()) if (Mine().Contains(Door.PidOf(h))) ShowWindowAsync(h, 6); Thread.Sleep(800); f.Note("giro 2: tutte ridotte a icona, come quando si gioca"); }
                var why = new Dictionary<string, string>(); var ok = Sweep.Safe(Me, true, why); f.Check("giro " + turn + ": fermo, si puo chiudere" + (why.Count > 0 ? " - " + Sweep.Told(why) : ""), ok.Count == 1); sent.Clear(); int n = Mine().Count; long all, free, after; Native.Memory(out all, out free); long own = app.Memory(); var t = Stopwatch.StartNew(); var shut = Sweep.Close(Me, true); double sec = t.Elapsed.TotalSeconds; bool gone = Gone(3); Native.Memory(out all, out after);
                f.Check("giro " + turn + ": chiuso tutto intero in " + sec.ToString("0.0") + " s con un messaggio solo (" + string.Join(" ", sent.ToArray()) + "), " + n + " processi, " + (own >> 20) + " MB", shut.Count == 1 && gone && sent.Count == 1 && sent[0] == 0x111 + "/" + Door.Exit);
                int back = Back(); var now = Settle(5, 25); f.Check("giro " + turn + ": tornano tutte: " + Count(now) + "  ->  " + Shape(now), back == 1 && Shape(now) == was); if (Windows_().Count != 3) f.Note("finestre viste da Windows: " + Seen());
            }
            Text(was);
        }
        // Un testo a meta: la pagina avverte, e Chrome chiede.
        void Text(string was)
        {
            Start("--profile-directory=Default " + Site("testo", "<textarea id=t></textarea><script>onbeforeunload=function(e){e.preventDefault();return 'no'}</script>")); var all = Settle(6, 15); string full = Shape(all); var page = all.First(p => p.Url.EndsWith("testo.html")).Id;
            bool typed = false; for (int i = 0; i < 20 && !typed; i++) { using (var w = TalkTo(page)) { var r = w.Ask("Runtime.evaluate", new Dictionary<string, object> { { "expression", "document.readyState=='complete' && (document.getElementById('t').value='testo a meta', navigator.userActivation.hasBeenActive)" }, { "userGesture", true } }); object v = null; typed = r != null && ((Dictionary<string, object>)r["result"]).TryGetValue("value", out v) && v is bool && (bool)v; } Thread.Sleep(300); } f.Check("testo a meta scritto nella pagina di prova", typed);
            var first = new HashSet<IntPtr>(Native.Windows(Mine())); sent.Clear(); var t = Stopwatch.StartNew(); var shut = Sweep.Close(Me, true); f.Note("testo a meta: finestre dopo la richiesta: " + Seen() + ", messaggi " + sent.Count + ", " + t.Elapsed.TotalSeconds.ToString("0.0") + " s");
            if (shut.Count > 0) { f.Check("testo a meta: Chrome si e chiuso senza chiedere", false); return; } f.Check("testo a meta: Chrome chiede, resta aperto con tutto, e mai a forza", shut.Count == 0 && app.Asking && Shape(Settle(6, 8)) == full); f.Check("testo a meta: segnato lo stesso, perche la persona puo dire di si dopo", Sweep.Due);
            // La domanda e ancora li e parte un'altra partita: niente secondo Esci, altrimenti Chrome chiude le altre finestre e annullando si perdono.
            sent.Clear(); var why = new Dictionary<string, string>(); bool still = Sweep.Safe(Me, true, why).Count == 0 && !app.Close(); f.Check("la domanda e ancora li: nessun altro messaggio, e tutte le finestre restano. " + Sweep.Told(why), still && sent.Count == 0 && why[app.Title] == "ti sta chiedendo una cosa" && Windows_().Count == 4);
            // La persona dice "Annulla": resta tutto com'era. Poi, alla fine della partita, non si riapre niente perche e gia aperto.
            Answer(false, first); f.Check("la persona annulla: resta tutto, e a fine partita non si apre un doppione", Shape(Settle(6, 8)) == full && Sweep.Reopen() == 0 && Shape(Settle(6, 8)) == full);
            first = new HashSet<IntPtr>(Native.Windows(Mine())); shut = Sweep.Close(Me, true); string seen = Seen(); Answer(true, first); bool gone = Gone(10); f.Note("dopo la seconda richiesta: chiusi " + shut.Count + ", finestre " + seen + "; dopo Esci: andato via " + gone + ", segnato " + Sweep.Due + ", finestre " + Seen()); f.Check("la persona dice di si: allora Chrome si chiude", shut.Count == 0 && gone && Sweep.Due); int back = Back(); var now = Settle(6, 25); f.Check("e a fine partita torna tutto: " + Count(now), back == 1 && Shape(now) == full);
            var again = now.FirstOrDefault(p => p.Url.EndsWith("testo.html")); if (again != null) using (var w = TalkTo(again.Id)) { var r = w.Ask("Runtime.evaluate", new Dictionary<string, object> { { "expression", "document.getElementById('t').value" } }); f.Note("il testo scritto a meta, dopo: \"" + Convert.ToString(((Dictionary<string, object>)r["result"])["value"]) + "\""); }
        }
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int how);
        [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box b);
        bool second;
        // Un sito finto su questo PC, che manda un file piano o in fretta.
        volatile bool over; int port;
        void Serve()
        {
            var net = new TcpListener(IPAddress.Loopback, 0); net.Start(); port = ((IPEndPoint)net.LocalEndpoint).Port;
            new Thread(() => { while (!over) try { if (!net.Pending()) { Thread.Sleep(50); continue; } var c = net.AcceptTcpClient(); new Thread(() => { try { using (c) using (var s = c.GetStream()) { var b = new byte[8192]; int n = s.Read(b, 0, b.Length); string ask = Encoding.ASCII.GetString(b, 0, n); bool fast = ask.StartsWith("GET /veloce"); if (!fast && !ask.StartsWith("GET /piano")) return; var head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Disposition: attachment; filename=" + (fast ? "veloce" : "piano") + ".bin\r\nContent-Length: 400000000\r\nConnection: close\r\n\r\n"); s.Write(head, 0, head.Length); var part = new byte[fast ? 400000 : 8000]; while (!over) { s.Write(part, 0, part.Length); Thread.Sleep(100); } } } catch (Exception) { } }) { IsBackground = true }.Start(); } catch (Exception) { } net.Stop(); }) { IsBackground = true }.Start();
        }
        bool Coming(string file) { for (var t = Stopwatch.StartNew(); t.Elapsed.TotalSeconds < 10; Thread.Sleep(300)) if (Directory.GetFiles(down).Any(x => x.EndsWith(".crdownload") && new FileInfo(x).Length > 0 || Path.GetFileName(x).StartsWith(file))) return true; return Directory.GetFiles(down).Length > 0; }
        // Risponde alla domanda come farebbe la persona: Esc = annulla, Invio = si.
        void Answer(bool yes, HashSet<IntPtr> before)
        {
            foreach (var h in Native.Windows(Mine()).Where(x => !before.Contains(x))) { Box b; GetWindowRect(h, out b); f.Note("   la domanda \"" + Native.TitleOf(h) + "\" sta a " + b.Left + "," + b.Top + " - " + b.Right + "," + b.Bottom); }
            // Appena comparsa la domanda non ascolta i tasti per un attimo: si insiste come farebbe la persona.
            int n = 0; for (; n < 6; n++) { var asked = Native.Windows(Mine()).Where(h => !before.Contains(h)).ToList(); if (asked.Count == 0) break; foreach (var h in asked) Key(h, yes ? 13 : 27); Thread.Sleep(1500); } f.Note("   risposta data in " + n + " volte");
        }
        // Uno scaricamento in corso: se e veloce lo vede OkCapo, se e lento lo dice Chrome.
        void Load(string was)
        {
            var why = new Dictionary<string, string>(); Serve(); Start("--profile-directory=Default http://127.0.0.1:" + port + "/veloce.bin"); f.Check("scaricamento veloce partito, nella cartella di prova", Coming("veloce")); var ok = Sweep.Safe(Me, true, why); f.Check("scaricamento veloce: Chrome resta aperto. " + Sweep.Told(why), ok.Count == 0 && why.ContainsKey(app.Title) && why[app.Title] == "sta scaricando o copiando");
            over = true; Thread.Sleep(2500); over = false; foreach (var x in Directory.GetFiles(down)) try { File.Delete(x); } catch (IOException) { }
            Serve(); Start("--profile-directory=Default http://127.0.0.1:" + port + "/piano.bin"); f.Check("scaricamento lento partito", Coming("piano")); why.Clear(); ok = Sweep.Safe(Me, true, why); f.Note("scaricamento lento: OkCapo da solo " + (ok.Count == 1 ? "non lo vede" : "lo vede")); Thread.Sleep(1500); var full = Shape(Settle(5, 8)); var first = new HashSet<IntPtr>(Native.Windows(Mine())); var shut = Sweep.Close(Me, true); f.Note("dopo la richiesta: " + Seen()); string then = Shape(Settle(5, 8));
            f.Check("scaricamento lento: Chrome chiede, e resta aperto con tutto", shut.Count == 0 && app.Asking && then == full); if (then != full) f.Note("   prima " + full + "\r\n   dopo  " + then); Answer(false, first); var left = Settle(5, 8); f.Note("dopo Annulla: " + string.Join(", ", left.Select(p => Path.GetFileName(p.Url).Length > 0 ? Path.GetFileName(p.Url) : p.Url).ToArray())); f.Check("la persona annulla: resta tutto, lo scaricamento continua e Chrome gli mostra i suoi scaricamenti", Shape(left.Where(p => !p.Url.StartsWith("chrome://downloads"))) == full && Coming("piano")); over = true; Thread.Sleep(2500); Sweep.Fresh();
        }
        // I casi storti: messaggio che non passa, finestra in incognito, app a finestra, un profilo chiuso prima.
        void Rest(string was)
        {
            var real = Door.Send; Door.Send = (h, m, w) => false; var t = Stopwatch.StartNew(); bool shut = app.Close(); Door.Send = real; f.Check("Chrome aperto come amministratore: il messaggio non passa, resta aperto e non si aspetta (" + t.Elapsed.TotalSeconds.ToString("0.0") + " s)", !shut && !app.Asking && t.Elapsed.TotalSeconds < 3 && Windows_().Count >= 3);
            string now = Shape(Settle(5, 8)); Start("--incognito --profile-directory=Default " + Site("segreta", "")); Start("--profile-directory=Default --app=" + Site("app", "")); var all = Settle(7, 12); f.Note("con incognito e app: " + Shape(all)); foreach (var h in Windows_()) f.Note("   " + Native.TitleOf(h) + " = " + Door.BarName(h)); var why = new Dictionary<string, string>(); bool held = Sweep.Safe(Me, true, why).Count == 0 && why[app.Title].StartsWith("ha un'app"); f.Check("con un'app di Chrome aperta resta aperto: poi non tornerebbe. " + Sweep.Told(why), held); var gone = Sweep.Close(Me, true); f.Check("chiuso anche con incognito e app", gone.Count == 1 && Gone(5)); Back(); var back = Settle(5, 20); f.Note("tornate: " + Shape(back)); f.Check("l'incognito non torna, le finestre normali si", !back.Any(p => p.Url.Contains("segreta")) && new[] { "uno", "due", "tre", "quattro", "cinque" }.All(x => back.Any(p => p.Url.EndsWith(x + ".html")))); f.Note("la finestra app " + (back.Any(p => p.Url.EndsWith("app.html")) ? "torna" : "NON torna"));
            // Un profilo chiuso dalla persona prima di giocare non deve ricomparire.
            var l = Settle(5, 8); foreach (var h in Windows_().Where(h => { string s = Native.TitleOf(h); return s.StartsWith("quattro") || s.StartsWith("cinque"); })) Door.Send(h, 0x10, 0); Thread.Sleep(2500); now = Shape(Settle(3, 8)); f.Note("chiuso il secondo profilo a mano, restano: " + now); Sweep.Close(Me, true); Gone(5); Back(); back = Settle(3, 20); f.Check("un profilo chiuso prima di giocare non ricompare: " + Shape(back), Shape(back) == now);
            // Per confronto: la strada di prima, una chiusura per finestra.
            foreach (var h in Windows_()) Door.Send(h, 0x10, 0); Gone(8); File.WriteAllText(Path.Combine(Store.Dir, "da-riaprire.txt"), exe + "\r\n"); Back(); f.Note("per confronto, chiudendo le finestre una per una come prima tornano: " + Shape(Settle(3, 12)));
        }
        // Chrome con un profilo solo, come quasi tutti: nessuna pagina in piu.
        void Alone()
        {
            Start("--new-window " + Site("uno", "") + " " + Site("due", "")); Settle(2, 25); Start("--new-window " + Site("tre", "")); string was = Shape(Settle(3, 15)); var words = Door.Way(exe)[1]; f.Check("un profilo solo: nessuna parola in piu (" + words + ")", words == "--restore-last-session"); for (int i = 1; i <= 2; i++) { var shut = Sweep.Close(Me, true); bool gone = Gone(4); Back(); var now = Settle(3, 20); f.Check("un profilo solo, giro " + i + ": tornano " + Count(now) + "  ->  " + Shape(now), shut.Count == 1 && gone && Shape(now) == was); }
        }
        // Edge: con una finestra sola si chiude e torna, con due non si tocca.
        void OneWindow()
        {
            Start("--profile-directory=Default --new-window " + Site("uno", "") + " " + Site("due", "") + " " + Site("tre", "")); string was = Shape(Settle(3, 30)); f.Note("aperto: " + was + " | " + Seen());
            for (int i = 1; i <= 2; i++) { sent.Clear(); var why = new Dictionary<string, string>(); var ok = Sweep.Safe(Me, true, why); int n = Mine().Count; var t = Stopwatch.StartNew(); var shut = Sweep.Close(ok, true); double sec = t.Elapsed.TotalSeconds; bool gone = Gone(6); f.Check("Edge con una finestra, giro " + i + ": chiuso in " + sec.ToString("0.0") + " s, " + n + " processi, " + Mine().Count + " rimasti. " + Sweep.Told(why), shut.Count == 1); Back(); var now = Settle(3, 25); f.Check("Edge con una finestra, giro " + i + ": tornano " + Count(now) + "  ->  " + Shape(now), Shape(now) == was); if (!gone) f.Note("Edge era rimasto in sottofondo"); }
            Start("--profile-directory=Default --new-window " + Site("quattro", "")); string two = Shape(Settle(4, 15)); sent.Clear(); var no = new Dictionary<string, string>(); var go = Sweep.Safe(Me, true, no); f.Check("Edge con due finestre resta aperto. " + Sweep.Told(no), go.Count == 0 && !app.Close() && sent.Count == 0 && Shape(Settle(4, 8)) == two);
        }
    }
}
#endif
