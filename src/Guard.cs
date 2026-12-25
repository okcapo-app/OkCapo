using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OkCapoApp
{
    // Il guardiano: una piccola icona vicino all'orologio. Si accende col PC, senza finestra, e si spegne quando si vuole.
    // Guarda soltanto e sta zitto durante giochi e video. Ripara da solo unicamente se la persona ha scelto "Pensa a tutto tu": vedi Pilot.
    public static class Guard
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", Name = "OkCapo Guardiano";
#if PROVA
        static readonly string Alive = @"Local\OkCapoGuardianoProva" + Environment.GetEnvironmentVariable("OKCAPO_NOME"), StopName = @"Local\OkCapoGuardianoFermoProva" + Environment.GetEnvironmentVariable("OKCAPO_NOME"); // le prove non fermano quello vero, e due prove insieme non si disturbano
#else
        const string Alive = @"Local\OkCapoGuardiano", StopName = @"Local\OkCapoGuardianoFermo";
#endif
        static string Command { get { return "\"" + Installer.Exe + "\" --guardiano"; } }

#if PROVA
        // Un guardiano finto per provare l'aggiornamento: tiene solo il posto, senza icona e senza toccare il PC. Con "non-resta.txt" accanto, la versione nuova cade subito.
        internal static bool? Pretend = Environment.GetEnvironmentVariable("OKCAPO_GUARDIANO") == "finto" ? true : (bool?)null;
        static int Dummy() { if (Latest.Mine.Major == 9 && File.Exists(Path.Combine(Installer.Dir, "non-resta.txt"))) return 1; using (var m = new Mutex(true, Alive)) using (var e = new EventWaitHandle(false, EventResetMode.AutoReset, StopName)) { e.WaitOne(90000); m.ReleaseMutex(); } return 0; }
#endif
        public static bool Enabled
        {
            get
            {
#if PROVA
                if (Pretend.HasValue) return Pretend.Value;
#endif
                if (string.IsNullOrEmpty(Reg.Get("HKCU", RunKey, Name) as string)) return false;
                var b = Reg.Get("HKCU", Approved, Name) as byte[]; return b == null || b.Length == 0 || (b[0] & 1) == 0; // spento da Gestione attivita vale come spento
            }
        }
        // Di base OkCapo si accende col PC. Chi l'ha spento, da qui o da Gestione attivita, resta spento.
        // Scelta: "" = mai chiesto, "vuole" = spunta appena messa, "si" = acceso, "no" = spento dalla persona.
        public static string Wish { get { return Store.Pref("acceso-col-pc", ""); } set { Store.SetPref("acceso-col-pc", value); } }
        internal static string Decide(string wish, bool on, bool blocked, bool offBefore)
        {
            if (wish == "no") return "no"; if (on) return "si"; if (wish == "vuole") return "accendi"; // la spunta l'ha messa adesso: vale piu di prima
            return wish == "si" || blocked || offBefore ? "no" : "accendi"; // era acceso e non lo e piu: l'ha tolto qualcuno, si rispetta
        }
#if PROVA
        internal static Action TurnOn = () => { }; // le prove non installano e non accendono niente
#else
        internal static Action TurnOn = Enable;
#endif
        // All'apertura. Se accendo qualcosa che la persona non aveva scelto, torna la frase da dirle; altrimenti niente.
        public static string ByDefault()
        {
            string was = Wish; bool there = !string.IsNullOrEmpty(Reg.Get("HKCU", RunKey, Name) as string); var last = Store.ReadLog(5000).FirstOrDefault(x => x.Length > 1 && (x[1] == "Spento: guardiano" || x[1] == "Acceso: guardiano"));
            string now = Decide(was, Enabled, there && !Enabled, last != null && last[1] == "Spento: guardiano"); bool auto = now != "no" && Turbo.AutoUnset; if (auto) Turbo.Auto = true;
            if (now == "accendi") { TurnOn(); Wish = "si"; } else if (now != was) Wish = now; if (was == "vuole") return null;
            if (now == "accendi") return "Da adesso OkCapo si accende col PC, senza finestra" + (auto ? ", e prepara il PC quando apri un gioco" : "") + ". Se non vuoi, si spegne in Impostazioni."; return auto ? "Da adesso OkCapo prepara il PC da sola quando apri un gioco. Se non vuoi, si spegne in “Mentre giochi”." : null;
        }
        public static bool Running { get { Mutex m; if (!Mutex.TryOpenExisting(Alive, out m)) return false; m.Dispose(); return true; } }
        // Windows mostra gli avvisi? Se sono spenti il guardiano puo solo cambiare la sua icona.
        public static bool Notices { get { return Reg.Int("HKCU", @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 1) != 0; } }

        public static void Enable()
        {
            if (!Installer.IsInstalled) Installer.Install(); // deve stare in un posto fisso, o al prossimo avvio non si trova piu
            Reg.Set("HKCU", RunKey, Name, Command); Reg.Set("HKCU", Approved, Name, null); Wish = "si"; Start(); Store.Log("Acceso: guardiano");
        }
        public static void Disable() { Reg.Set("HKCU", RunKey, Name, null); Reg.Set("HKCU", Approved, Name, null); Wish = "no"; Sweep.On = false; Stop(); Store.Log("Spento: guardiano"); }
        // La cartella di lavoro e quella di OkCapo: se restasse quella di chi lo accende, dopo un aggiornamento terrebbe occupata la cartella di passaggio e quello dopo non partirebbe.
        public static void Start() { if (!Running && File.Exists(Installer.Exe)) using (Process.Start(new ProcessStartInfo(Installer.Exe, "--guardiano") { UseShellExecute = false, WorkingDirectory = Installer.Dir })) { } }
        public static void Stop()
        {
            EventWaitHandle e; if (EventWaitHandle.TryOpenExisting(StopName, out e)) using (e) e.Set();
            for (int i = 0; i < 40 && Running; i++) Thread.Sleep(100);
        }
        // All'apertura dell'app: se il guardiano e acceso ma la sua copia non parte piu, lo rimette in piedi.
        public static void Repair()
        {
            if (!Enabled) return; if (!File.Exists(Installer.Exe)) { Reg.Set("HKCU", RunKey, Name, null); return; }
            if (!Values.Same(Reg.Get("HKCU", RunKey, Name), Command)) Reg.Set("HKCU", RunKey, Name, Command); Start();
        }

        // Il guardiano non sparisce in silenzio: scrive nel diario perche si chiude. Finche e acceso lascia un segno: se al prossimo avvio il segno c'e ancora, l'ultima volta e caduto.
        internal static string Why; static string Sign { get { return Path.Combine(Store.Dir, "guardiano-acceso.txt"); } }
        internal static string Fell(string mark, DateTime boot)
        {
            DateTime at; if (!DateTime.TryParseExact((mark ?? "").Trim(), "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at)) return null; string since = at.ToLocalTime().ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
            return at.ToUniversalTime() < boot.ToUniversalTime() ? "Guardiano: era acceso dal " + since + " e il PC si è spento di colpo" : "Guardiano: era acceso dal " + since + " e si è chiuso senza dire perché. L'ho riacceso";
        }
        internal static void Begin() { try { if (File.Exists(Sign)) { string s = Fell(File.ReadAllText(Sign), DateTime.UtcNow - TimeSpan.FromMilliseconds(GetTickCount64())); if (s != null) Store.Log(s); } Directory.CreateDirectory(Store.Dir); File.WriteAllText(Sign, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)); } catch (Exception) { } }
        static int ended; internal static void End() { if (Interlocked.Exchange(ref ended, 1) == 1) return; try { File.Delete(Sign); } catch (Exception) { } Store.Log("Guardiano chiuso: " + (Why ?? "non so perché")); }
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        // Caduto per un errore: prima di chiudersi ne accende uno nuovo, che aspetta il suo posto. Se cade appena acceso no: non deve ripartire all'infinito.
        internal static int Lived = 60000; // le prove l'accorciano
        static void Fallen(object error, Stopwatch alive)
        {
            var x = error as Exception; bool again = alive.ElapsedMilliseconds >= Lived; Store.Log("ERRORE guardiano, si chiude: " + (x == null ? "?" : x.GetType().Name + ": " + x.Message) + (again ? ". Ne accendo un altro" : "")); try { File.Delete(Sign); } catch (Exception) { } // il motivo e gia scritto
            if (again) try { using (Process.Start(new ProcessStartInfo(Installer.Exe, "--guardiano dopo") { UseShellExecute = false, WorkingDirectory = Installer.Dir })) { } } catch (Exception e) { Store.Log("ERRORE guardiano: " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int GuardMain(bool after = false)
        {
#if PROVA
            if (Environment.GetEnvironmentVariable("OKCAPO_GUARDIANO") == "finto") return Dummy();
#endif
            for (int i = 0; after && i < 120 && Running; i++) Thread.Sleep(250);
            bool mine; using (var m = new Mutex(true, Alive, out mine))
            {
                if (!mine) return 0; if (!Enabled) { m.ReleaseMutex(); return 0; } Application.EnableVisualStyles();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); Application.ThreadException += (s, e) => Store.Log("ERRORE guardiano: " + e.Exception.GetType().Name + ": " + e.Exception.Message);
                var alive = Stopwatch.StartNew(); AppDomain.CurrentDomain.UnhandledException += (s, e) => Fallen(e.ExceptionObject, alive);
#if PROVA
                string fall = Environment.GetEnvironmentVariable("OKCAPO_CADE"); if (fall != null && !after) { Lived = fall == "subito" ? 60000 : 1000; new Thread(() => { Thread.Sleep(2500); throw new InvalidOperationException("caduta di prova"); }).Start(); }
#endif
                Microsoft.Win32.SystemEvents.SessionEnded += (s, e) => { Why = "il PC si spegne o si riavvia"; End(); }; Begin(); // qui Windows chiude tutto subito dopo: si scrive adesso o mai
                using (var stop = new EventWaitHandle(false, EventResetMode.AutoReset, StopName)) using (var tray = new Tray(stop)) Application.Run(tray);
                End(); m.ReleaseMutex(); return 0;
            }
        }
    }

    public class Alert { public string Key, Text; public bool Urgent, Late; }

    // Cosa merita un avviso. Le letture stanno qui, separate dall'icona, cosi si possono provare da sole.
    public class Watcher
    {
        static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
        readonly DateTime born = DateTime.Now; DateTime updatesAt, poorSince, heatSince; int updates = -1;
        static DateTime Since(string pref, bool on)
        {
            // Ricorda da quando una cosa va avanti, anche tra un'accensione e l'altra.
            DateTime d; if (!on) { if (Store.Pref(pref, null) != null) Store.SetPref(pref, null); return DateTime.MaxValue; }
            if (DateTime.TryParse(Store.Pref(pref, ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out d) && d <= DateTime.Now) return d; Store.SetPref(pref, DateTime.Now.ToString("o", CultureInfo.InvariantCulture)); return DateTime.Now;
        }
        static string lastError; // lo stesso errore si scrive una volta sola
        static void Try(Action a) { try { a(); } catch (Exception e) { string t = "ERRORE guardiano: " + e.GetType().Name + ": " + e.Message; if (t != lastError) { lastError = t; Store.Log(t); } } }

        // In ordine di importanza.
        public List<Alert> Look()
        {
            var l = new List<Alert>(); bool settled = DateTime.Now - born > TimeSpan.FromMinutes(30);
            Try(() =>
            {
                bool dying = Disk.All().Any(d => !d.Usb && (d.Health == 2 || d.Smart && (d.Critical & 13) != 0)); if (!dying) dying = Logs.Read("System", "*[System[Provider[@Name='disk'] and (EventID=52) and " + Logs.Days(7) + "]]", 1).Count > 0;
                if (dying) l.Add(new Alert { Key = "disco-rotto", Urgent = true, Text = "Un disco sta per rompersi. Copia subito le cose importanti da un'altra parte." });
            });
            Try(() =>
            {
                int h = Safety.Health(4); if (h != 2) poorSince = default(DateTime); else if (poorSince == default(DateTime)) poorSince = DateTime.Now;
                if (settled && h == 2 && DateTime.Now - poorSince > TimeSpan.FromMinutes(15)) l.Add(new Alert { Key = "antivirus", Urgent = true, Text = "Sicurezza di Windows segnala un problema con l'antivirus. Aprila e guarda cosa chiede." });
            });
            Try(() =>
            {
                var d = new DriveInfo(Pc.SystemDrive); long free = d.AvailableFreeSpace; string gb = (free / 1073741824.0).ToString("0.#", It); if (free < 5L << 30) l.Add(new Alert { Key = "spazio-finito", Urgent = true, Text = "Restano solo " + gb + " GB sul disco di Windows. Apri OkCapo e fai un po' di pulizia." });
                else if (free < 15L << 30 && free < d.TotalSize / 10) l.Add(new Alert { Key = "spazio", Text = "Il disco di Windows si sta riempiendo: restano " + gb + " GB." });
            });
            Try(() =>
            {
                var hot = Gpu.Heats().Where(h => h.Max >= 70 && h.Temp >= h.Max - 3 && h.Temp < 125).ToList(); if (hot.Count == 0) { if (heatSince != default(DateTime) && DateTime.Now - heatSince > TimeSpan.FromHours(6)) heatSince = default(DateTime); return; }
                if (heatSince == default(DateTime)) { heatSince = DateTime.Now; return; } l.Add(new Alert { Key = "caldo", Text = "La scheda video è arrivata a " + hot[0].Temp.ToString("0", It) + " °C. Controlla che le prese d'aria siano libere e pulite." });
            });
            Try(() =>
            {
                int n = Logs.Read("System", "*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=41) and " + Logs.Days(14) + "]]", 50).Count; Raised.Blame ram = null; try { ram = Raised.Look(); } catch (Exception) { } string say = Raised.Alert(n, ram); if (say != null) l.Add(new Alert { Key = "spegnimenti", Text = say });
            });
            Try(() => { if (DateTime.Now - Since("riavvio-dal", Updates.RebootWaiting()) > TimeSpan.FromDays(3)) l.Add(new Alert { Key = "riavvio", Text = "Windows aspetta un riavvio da più di tre giorni. Fallo quando ti è comodo." }); });
            if (settled) Try(() =>
            {
                if (DateTime.Now - updatesAt > TimeSpan.FromHours(6)) { var u = Updates.Read(); updatesAt = DateTime.Now; updates = u.Level == Level.Unknown ? -1 : u.Pending.Count; } if (updates < 0) return;
                if (DateTime.Now - Since("aggiornamenti-dal", updates > 0) > TimeSpan.FromDays(7)) l.Add(new Alert { Key = "aggiornamenti", Text = "C'è un aggiornamento di Windows che aspetta da più di una settimana." });
            });
            Try(() => { if (settled && !FullScreen.Busy()) Latest.Look(); var v = Latest.Newer; if (v != null && !Renew.Minds(v)) l.Add(new Alert { Key = "versione-" + v.ToString(2), Text = "È uscita OkCapo " + v.ToString(2) + ". Aprila: in basso a sinistra c'è il pulsante per scaricarla." }); });
            Try(() => { if (FullScreen.Busy()) return; var a = Eras.Alert_(); if (a != null) l.Add(a); }); Try(() => { var a = Ladder.Alert_(); if (a != null) l.Add(a); }); Try(() => { var a = Month.Alert_(); if (a != null) l.Add(a); });
            return l;
        }

        // Quale avviso si puo dare adesso: quelli non urgenti al massimo uno al giorno e tre a settimana, e lo stesso solo dopo 7 e poi 30 giorni.
        public static Alert Choose(List<Alert> found, DateTime now)
        {
            var log = History(); if (Store.Pref("silenzio-fino", "") == now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) return null;
            foreach (var a in found)
            {
                var same = log.Where(x => x.Item1 == a.Key).Select(x => x.Item2).ToList();
                if (same.Count > 0 && now - same.Max() < TimeSpan.FromDays(same.Count(d => now - d < TimeSpan.FromDays(60)) >= 2 ? 30 : 7)) continue;
                if (!a.Urgent && (log.Any(x => now - x.Item2 < TimeSpan.FromHours(20)) || log.Count(x => now - x.Item2 < TimeSpan.FromDays(7)) >= 3)) continue; return a;
            }
            return null;
        }
        static List<Tuple<string, DateTime>> History()
        {
            var l = new List<Tuple<string, DateTime>>(); foreach (var x in Store.Pref("avvisi", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)) { int i = x.IndexOf('@'); DateTime d; if (i > 0 && DateTime.TryParse(x.Substring(i + 1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out d) && d <= DateTime.Now.AddMinutes(5)) l.Add(Tuple.Create(x.Substring(0, i), d)); }
            return l;
        }
        public static void Shown(Alert a, DateTime now)
        {
            Month.Shown(a); var l = History().Where(x => now - x.Item2 < TimeSpan.FromDays(60)).ToList(); l.Add(Tuple.Create(a.Key, now)); Store.SetPref("avvisi", string.Join("|", l.Select(x => x.Item1 + "@" + x.Item2.ToString("o", CultureInfo.InvariantCulture)).ToArray())); Store.Log("Avviso del guardiano: " + a.Text);
        }
    }

    class Tray : ApplicationContext
    {
        readonly NotifyIcon icon; readonly System.Windows.Forms.Timer timer; readonly Watcher watcher = new Watcher(); readonly Icon calm, alarm; readonly SynchronizationContext ui; readonly RegisteredWaitHandle wait;
        Alert waiting; DateTime waitingFrom; bool looking, tidied; readonly AutoPlay auto = new AutoPlay(); readonly System.Windows.Forms.Timer play; bool stepping;

        public Tray(EventWaitHandle stop)
        {
            if (SynchronizationContext.Current == null) SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); ui = SynchronizationContext.Current;
            calm = Load(); alarm = WithDot(calm); var menu = new ContextMenu(new[] { new MenuItem("Apri OkCapo", (s, e) => Open()) { DefaultItem = true }, new MenuItem("Silenzio per oggi", (s, e) => { Store.SetPref("silenzio-fino", DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); Rest(); }), new MenuItem("-"), new MenuItem("Spegni il guardiano", (s, e) => { Task.Run(() => Guard.Disable()); }), new MenuItem("Esci fino al prossimo avvio", (s, e) => { Guard.Why = "l'hai chiuso tu dal menu, fino al prossimo avvio"; ExitThread(); }) });
            icon = new NotifyIcon { Icon = calm, Text = "OkCapo è accesa. Doppio clic per aprirla.", ContextMenu = menu, Visible = true }; icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Open(); }; icon.BalloonTipClicked += (s, e) => Open();
            // I primi tre minuti dopo l'accensione il PC ha altro da fare.
            timer = new System.Windows.Forms.Timer { Interval = 180000 }; timer.Tick += (s, e) => { timer.Interval = waiting != null ? 60000 : 600000; Tick(); }; timer.Start();
            // Quando si apre un gioco, prepara il PC. Costa un'occhiata ogni dieci secondi, e solo se la persona l'ha acceso.
            // Prima si rimette a posto quello rimasto a meta, poi, se il PC si era spento di colpo mentre si giocava, lo si dice.
            Task.Run(() => { Matches.Honest(); try { Turbo.Recover(); string played = Round.Back(Round.Recover()); return played ?? (Trying.Look(false) ? Trying.Told : null); } catch (Exception e) { Store.Log("ERRORE guardiano: " + e.Message); return null; } }).ContinueWith(t => { if (t.Result != null) ui.Post(x => { if (MaySay) icon.ShowBalloonTip(10000, "OkCapo", t.Result, ToolTipIcon.Info); }, null); });
            Later.Told = s => ui.Post(x => { if (s != null && MaySay) icon.ShowBalloonTip(10000, "OkCapo", s, ToolTipIcon.Info); }, null); // le impostazioni messe appena chiuso il gioco
            play = new System.Windows.Forms.Timer { Interval = 10000 }; play.Tick += (s, e) => Follow(); play.Start();
            wait = ThreadPool.RegisterWaitForSingleObject(stop, (o, late) => ui.Post(x => { Guard.Why = Guard.Enabled ? "si aggiorna o cambia impostazioni" : "l'hai spento tu"; ExitThread(); }, null), null, -1, true);
        }
        static bool MaySay { get { return Guard.Notices && Store.Pref("silenzio-fino", "") != DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); } } // avvisi accesi, e niente "Silenzio per oggi"
        void Follow()
        {
            if (stepping) return; stepping = true;
            Task.Run(() => { try { return auto.Step(); } catch (Exception e) { Store.Log("ERRORE guardiano: " + e.Message); return null; } }).ContinueWith(t => ui.Post(x => { stepping = false; if (t.Result == null) return; Store.Log("Guardiano: " + t.Result); var news = auto.News; auto.News = null; if (news != null && MaySay) icon.ShowBalloonTip(10000, "OkCapo", news, ToolTipIcon.Info); if (waiting == null) Calm(); }, null));
        }
        void Calm() { var g = auto.Now; string t = g == null ? "OkCapo è accesa. Doppio clic per aprirla." : "OkCapo: PC preparato per " + g.Title; icon.Text = t.Length > 63 ? t.Substring(0, 62) + "…" : t; }
        void Tick()
        {
            if (waiting != null) { Tell(waiting); return; } if (looking) return; looking = true;
            Task.Run(() => { try { if (auto.Now == null && !FullScreen.Busy() && Juice.State == 0 && !SystemInformation.TerminalServerSession) Slide.Turn(); } catch (Exception e) { Store.Log("Diario del PC: " + e.Message); } try { if (!tidied && !Renew.Window()) tidied = Renew.Clean(); if (Renew.Alone(() => auto.Now == null)) return null; } catch (Exception e) { Store.Log("ERRORE aggiornamento: " + e.Message); } try { Month.Turn(() => auto.Now == null); if (auto.Now == null && !FullScreen.Busy()) Pilot.Daily(DateTime.Now); } catch (Exception e) { Store.Log("ERRORE controllo del mese: " + e.Message); } try { return Watcher.Choose(watcher.Look(), DateTime.Now); } catch (Exception e) { Store.Log("ERRORE guardiano: " + e.Message); return null; } }).ContinueWith(t => ui.Post(x => { looking = false; if (t.Result != null) { waiting = t.Result; waitingFrom = DateTime.Now; Tell(waiting); } }, null));
        }
        void Tell(Alert a)
        {
            // Mentre si gioca o si guarda un film si aspetta. Dopo un giorno resta solo il segno sull'icona.
            if (FullScreen.Busy()) { if (DateTime.Now - waitingFrom > TimeSpan.FromHours(24)) Mark(a, true); return; }
            bool can = Guard.Notices; Mark(a, true); if (can) icon.ShowBalloonTip(10000, "OkCapo", a.Text, a.Urgent ? ToolTipIcon.Warning : ToolTipIcon.Info);
        }
        void Mark(Alert a, bool count) { waiting = null; icon.Icon = alarm; string t = "OkCapo: " + a.Text; icon.Text = t.Length > 63 ? t.Substring(0, 62) + "…" : t; if (count) Watcher.Shown(a, DateTime.Now); }
        void Rest() { waiting = null; icon.Icon = calm; Calm(); }
        DateTime opened; // un doppio clic sono due clic: la finestra si apre una volta sola
        void Open() { if ((DateTime.Now - opened).TotalSeconds < 1.5) return; opened = DateTime.Now; Rest(); try { using (Process.Start(new ProcessStartInfo(typeof(Tray).Assembly.Location) { UseShellExecute = true })) { } } catch (Exception e) { Store.Log("ERRORE guardiano: " + e.Message); } }
        protected override void ExitThreadCore() { play.Stop(); try { if (auto.Now != null) auto.Stop(); } catch (Exception e) { Store.Log("ERRORE guardiano: " + e.Message); } icon.Visible = false; base.ExitThreadCore(); }
        protected override void Dispose(bool all) { if (all) { wait.Unregister(null); timer.Dispose(); play.Dispose(); icon.Visible = false; icon.Dispose(); alarm.Dispose(); calm.Dispose(); } base.Dispose(all); }
        internal static Icon Load() { using (var s = typeof(Tray).Assembly.GetManifestResourceStream("icona.ico")) return new Icon(s, SystemInformation.SmallIconSize); }
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        internal static Icon WithDot(Icon from)
        {
            using (var b = from.ToBitmap())
            {
                using (var g = Graphics.FromImage(b)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; float r = b.Width * 0.5f; g.FillEllipse(Brushes.Black, b.Width - r - 1, b.Height - r - 1, r + 1, r + 1); using (var red = new SolidBrush(Color.FromArgb(0xFF, 0x4D, 0x3D))) g.FillEllipse(red, b.Width - r, b.Height - r, r - 1, r - 1); }
                var h = b.GetHicon(); try { using (var i = Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { DestroyIcon(h); }
            }
        }
    }

    // C'e qualcosa a schermo intero? Si guarda ogni schermo, perche molti giochi usano una finestra senza bordi.
    public static class FullScreen
    {
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct Monitor { public int Size; public Rect All, Work; public int Flags; }
        delegate bool Each(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m, ref Monitor i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);

        public static bool Busy()
        {
            if (Native.DoNotDisturb()) return true; bool full = false;
            EnumWindows((h, x) =>
            {
                if (!IsWindowVisible(h) || IsIconic(h)) return true; int hidden; if (DwmGetWindowAttribute(h, 14, out hidden, 4) == 0 && hidden != 0) return true; int ex = GetWindowLongW(h, -20), st = GetWindowLongW(h, -16);
                if ((ex & 0x20) != 0 || (ex & 0x08000000) != 0 || (st & 0x01000000) != 0 && (st & 0x00C00000) == 0x00C00000) return true; // trasparente ai clic, mai attiva, oppure normale ingrandita
                var c = new StringBuilder(64); GetClassNameW(h, c, 64); if (new[] { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }.Contains(c.ToString())) return true;
                Rect r; var m = new Monitor { Size = 40 }; if (!GetWindowRect(h, out r) || !GetMonitorInfoW(MonitorFromWindow(h, 2), ref m)) return true;
                if (r.L <= m.All.L && r.T <= m.All.T && r.R >= m.All.R && r.B >= m.All.B) { full = true; return false; } return true;
            }, IntPtr.Zero);
            return full;
        }
    }
}
