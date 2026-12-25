using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace OkCapoApp
{
    // L'aiuto per sbloccare la memoria: apre il BIOS, spiega i passi giusti per questa scheda madre e, al ritorno, controlla com'e andata.
    // Dentro il BIOS decide sempre la persona: OkCapo non ne cambia nessuna voce.
    public static class Bios
    {
        public const string Link = "bios:apri", TestLink = "memoria:prova";
        const string Once = @"Software\Microsoft\Windows\CurrentVersion\RunOnce", OnceName = "OkCapo dopo il BIOS";
        static string Tool { get { return Path.Combine(Environment.SystemDirectory, "shutdown.exe"); } }

        static string Board()
        {
            const string k = @"HARDWARE\DESCRIPTION\System\BIOS"; string s = "";
            foreach (var n in new[] { "BaseBoardManufacturer", "SystemManufacturer" }) try { s += Convert.ToString(Reg.Get("HKLM", k, n)) + " "; } catch (Exception) { }
            return s;
        }
        // Dove sta la voce, marca per marca. I nomi cambiano da un modello all'altro: per questo c'e sempre "di solito".
        public static string Where(string board)
        {
            board = board ?? "";
            if (Regex.IsMatch(board, "gigabyte|aorus", RegexOptions.IgnoreCase)) return "La tua scheda madre è una Gigabyte: di solito si apre “Tweaker” in alto e la voce è “Extreme Memory Profile (X.M.P.)”, oppure “EXPO”. Se vedi una schermata semplice, clicca prima “Advanced Mode”.";
            if (Regex.IsMatch(board, "asus", RegexOptions.IgnoreCase)) return "La tua scheda madre è una ASUS: di solito si apre “Ai Tweaker” o “Extreme Tweaker” e la voce è “Ai Overclock Tuner”: scegli XMP, D.O.C.P. oppure EXPO. Se vedi una schermata semplice, clicca prima “Advanced Mode”.";
            if (Regex.IsMatch(board, "micro-star|\\bmsi\\b", RegexOptions.IgnoreCase)) return "La tua scheda madre è una MSI: di solito c'è un pulsante “XMP”, “A-XMP” oppure “EXPO” in alto nella prima schermata. Se non c'è, cercala nel menu “OC”.";
            if (Regex.IsMatch(board, "asrock", RegexOptions.IgnoreCase)) return "La tua scheda madre è una ASRock: di solito si apre “OC Tweaker” e la voce è “Load XMP Setting” o “DRAM Profile”.";
            return "Cerca la voce XMP, DOCP oppure EXPO. Di solito sta nella pagina della memoria o delle prestazioni.";
        }
        // true = il disco e protetto, false = no, null = non si sa.
        static bool? Encrypted()
        {
            try { var t = Type.GetTypeFromProgID("Shell.Application"); dynamic shell = Activator.CreateInstance(t); object v = shell.NameSpace(Pc.SystemDrive + "\\").Self.ExtendedProperty("System.Volume.BitLockerProtection"); if (v == null) return null; int n = Convert.ToInt32(v, CultureInfo.InvariantCulture); return n == 2 ? (bool?)false : n == 0 ? null : (bool?)true; }
            catch (Exception) { return null; }
        }
        public static string[] Steps() { return Steps(Board(), Encrypted(), Safety.Uefi); }
        public static string[] Steps(string board, bool? locked, bool direct)
        {
            return new[]
            {
                "Salva i tuoi lavori e assicurati di conoscere la password del tuo account Windows, non solo il PIN." + (locked == false ? "" : (locked == true ? " Il disco è protetto con BitLocker:" : " Se il disco è protetto con BitLocker o Crittografia dispositivo,") + " trova prima la chiave di ripristino. Di solito è nel tuo account Microsoft, ma può essere stampata o su una chiavetta. Se non la trovi, non andare avanti."),
                "Fai una foto a questi passi con il telefono: nel BIOS OkCapo è spento. " + (direct ? "Poi premi “Riavvia nel BIOS” qui sotto." : "Poi riavvia il PC e premi subito, più volte, Canc oppure F2 finché si apre il BIOS."),
                "Nel BIOS puoi usare il mouse. " + Where(board),
                "Scegli il profilo 1. Non cambiare nient'altro e non premere “Load Optimized Defaults”. È la velocità promessa da chi vende la memoria, ma chi fa il processore può non coprirla in garanzia.",
                "Salva ed esci: tasto F10, oppure “Save & Exit” o “Exit” con il mouse. Se la tastiera è piccola, spesso F10 è Fn + 0.",
                "Il primo avvio può restare nero qualche minuto: è normale. Se dopo cinque minuti è ancora nero, spegni tenendo premuto il pulsante e riaccendi: molte schede madri tornano da sole ai valori di prima. Se non succede, fermati e fatti aiutare: serve il “Clear CMOS” spiegato nel manuale della scheda madre.",
                "Quando torna Windows " + (direct ? "OkCapo si riapre da solo e" : "riapri OkCapo:") + " ti dice se la memoria va più veloce e la mette alla prova. Se il PC diventa instabile, torna nel BIOS e rimetti la voce su “Disabled”."
            };
        }

        // La parte con il permesso di amministratore: un solo comando, sempre lo stesso, senza niente che arrivi da fuori.
        // La prima richiesta puo fallire con il codice 203, perche Windows deve ancora creare la voce che gli serve: si riprova.
        public static int Restart()
        {
            int code = 1;
            for (int i = 0; i < 3; i++) { code = Run("/r /fw /t 60 /c \"Tra un minuto il PC si riavvia e apre il BIOS. Salva quello che hai aperto.\""); if (code != 203) return code; Thread.Sleep(700); }
            return code;
        }
#if PROVA
        // Nelle prove il PC non si riavvia mai davvero.
        public static Func<string, int> Finto = x => 0;
        static int Run(string args) { return Finto(args); }
        public static void Request() { int c = Finto("permesso"); if (c == Elevated.Cancelled) throw new Friendly("Hai annullato la conferma di Windows."); c = Restart(); if (c != 0) throw new Friendly("Codice " + c); }
#else
        static int Run(string args) { using (var p = Process.Start(new ProcessStartInfo(Tool, args) { UseShellExecute = false, CreateNoWindow = true })) return p.WaitForExit(15000) ? p.ExitCode : 1460; }
        public static void Request() { Elevated.Run("bios apri"); }
#endif
        public static bool Cancel() { try { return Run("/a") == 0; } catch (Exception) { return false; } }

        // ---- cosa si ricorda tra prima e dopo ----------------------------------------
        static int Speed() { var s = Stick.All().Where(x => x.Now > 0).ToList(); return s.Count == 0 ? 0 : s.Min(x => x.Now); }
        static DateTime Boot { get { return DateTime.UtcNow - Pc.Uptime; } }
        public static void Remember()
        {
            int now = 0; try { now = Speed(); } catch (Exception) { } long wide = Wide(); string aims = ""; try { if (Slow()) aims += "m"; } catch (Exception) { } if (wide > 0 && wide <= Open_ && WorthBar()) aims += "r";
            Store.SetPref("bios-prima", now.ToString(CultureInfo.InvariantCulture) + "|" + Boot.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + wide.ToString(CultureInfo.InvariantCulture) + "|" + aims);
            string me = "\"" + typeof(Bios).Assembly.Location + "\""; if (me.Length > 260) return;
            try { using (var r = Reg.Root("HKCU")) using (var k = r.CreateSubKey(Once)) k.SetValue(OnceName, me); } catch (Exception e) { Store.Log("ERRORE riapertura dopo il BIOS: " + e.Message); }
        }
        public static void Forget()
        {
            Store.SetPref("bios-prima", null);
            try { using (var r = Reg.Root("HKCU")) using (var k = r.OpenSubKey(Once, true)) if (k != null) k.DeleteValue(OnceName, false); } catch (Exception) { }
        }
        const long Open_ = 300L << 20; // oltre questa misura la finestra della scheda video e aperta: Resizable BAR acceso
        // Quanta memoria della scheda video vede il processore. 0 = non si sa.
        internal static Func<long> Wide = () => { try { var c = Gpu.Cards().FirstOrDefault(x => !x.Integrated && !x.Basic); return c == null || !Force.Fits(Convert.ToString(Reg.Get("HKLM", @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString")), Force.CpuId, c.Name) ? 0 : Force.Window(c.Device, c.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0); } catch (Exception) { return 0; } };
        // Accendere Resizable BAR qui servirebbe? Le stesse eccezioni del controllo: portatili, avvio vecchio, chi gioca solo a FiveM con NVIDIA.
        internal static bool WorthBar() { try { var c = Gpu.Cards().FirstOrDefault(x => !x.Integrated && !x.Basic); return c != null && Scanner.WindowSays("", 256L << 20, true, new Pc().Laptop, Safety.Uefi, c.Name, Scanner.OnlyFive(Game.Recent())).Level == Level.Advice; } catch (Exception) { return false; } }
        // La memoria va sotto la velocita scritta sulla confezione?
        static bool Slow() { var s = Stick.All().Where(x => x.Now > 0).ToList(); return s.Count > 0 && s.All(x => x.Rated > 0) && s.Min(x => x.Now) < s.Min(x => x.Rated) * 0.96; }
        // Aims: cosa c'era da sistemare prima, "m" memoria e "r" Resizable BAR. null = scritto da un OkCapo piu vecchio, che guardava solo la memoria.
        public class Trip
        {
            public int Before, After; public long WideBefore, WideAfter; public string Aims;
            public bool Faster { get { return After > Before * 1.04 && Before > 0; } } public bool Opened { get { return WideBefore > 0 && WideBefore <= Open_ && WideAfter > Open_; } }
            public bool Left(char c) { return Aims != null && Aims.IndexOf(c) >= 0 && (c == 'm' ? !Faster : !Opened && WideAfter > 0); }
            // Titolo e spiegazione. null = non c'era niente da sistemare: chi e entrato nel BIOS per altro non viene disturbato.
            public string[] Say()
            {
                const string back = " Se avevi cambiato la voce, forse il PC non l'ha accettata ed è tornato da solo ai valori di prima: non si è rotto niente.";
                if (Faster) return new[] { "La memoria va più veloce", "È passata da " + Before + " a " + After + "." + (Opened ? " Anche Resizable BAR adesso è acceso." : "") + " Adesso conviene metterla alla prova: ci vogliono cinque minuti e puoi restare al PC." + (Left('r') ? " Se va tutto bene, in un secondo giro puoi accendere Resizable BAR: una cosa per volta." : "") };
                if (Opened) return new[] { "Resizable BAR adesso è acceso", "Processore e scheda video si parlano al meglio. In alcuni giochi dà qualche FPS, in altri non cambia niente." + (Left('m') ? " La memoria invece lavora ancora a " + After + ": puoi sistemarla in un altro giro." : "") };
                if (Aims == null || Left('m')) return new[] { "La memoria va come prima", "Lavora ancora a " + After + "." + back }; if (Left('r')) return new[] { "Resizable BAR è ancora spento", "La memoria va bene." + back }; return null;
            }
        }
        // Diverso da null solo la prima volta che OkCapo si apre dopo il giro nel BIOS.
        public static Trip Back()
        {
            var p = Store.Pref("bios-prima", "").Split('|'); int before; long t; if (p.Length != 2 && p.Length != 4 || !int.TryParse(p[0], out before) || !long.TryParse(p[1], out t)) return null;
            if (Math.Abs((Boot - new DateTime(t, DateTimeKind.Utc)).TotalSeconds) < 90) return null; // non si e ancora riavviato
            int after = 0; try { after = Speed(); } catch (Exception) { } Forget(); long wide = 0; if (p.Length == 4) long.TryParse(p[2], out wide); return new Trip { Before = before, After = after, WideBefore = wide, WideAfter = p.Length == 4 ? Wide() : 0, Aims = p.Length == 4 ? p[3] : null };
        }
        // Piccoli errori che il PC corregge da solo: con una memoria spinta troppo compaiono prima dei blocchi.
        public static int Whispers()
        {
            try { return Logs.Read("System", "*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and TimeCreated[timediff(@SystemTime) <= " + ((long)Pc.Uptime.TotalMilliseconds).ToString(CultureInfo.InvariantCulture) + "]]]", 50).Count; } catch (Exception) { return 0; }
        }
        public static string LastTest()
        {
            var p = Store.Pref("memoria-provata", "").Split('|'); long t; if (p.Length != 3 || !long.TryParse(p[0], out t)) return null;
            int now; try { now = Speed(); } catch (Exception) { return null; } if (p[1] != now.ToString(CultureInfo.InvariantCulture)) return null; // la velocita e cambiata: la prova non vale piu
            return p[2] == "si" ? "Provata il " + new DateTime(t).ToString("d MMMM", CultureInfo.GetCultureInfo("it-IT")) + ": nessun errore." : null;
        }
        public static void Tested(bool good) { int now = 0; try { now = Speed(); } catch (Exception) { } Store.SetPref("memoria-provata", DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + now.ToString(CultureInfo.InvariantCulture) + "|" + (good ? "si" : "no")); }
    }

    // Scrive nella memoria libera numeri che sa ricalcolare e li rilegge: se tornano diversi, la memoria sbaglia.
    public class MemoryTest
    {
        const int Words = 4 << 20; // blocchi da 32 MB
        readonly List<ulong[]> blocks = new List<ulong[]>(); volatile bool stop; long bad;
        public long Bytes { get; private set; } public int Rounds { get; private set; } public long Bad { get { return Interlocked.Read(ref bad); } } public bool Stopped { get { return stop; } }
        public void Stop() { stop = true; }
        static ulong Mix(ulong x) { x ^= x >> 33; x *= 0xff51afd7ed558ccdUL; x ^= x >> 33; x *= 0xc4ceb9fe1a85ec53UL; return x ^ (x >> 33); }
        void Each(Action<int> work)
        {
            int n = Math.Max(1, Environment.ProcessorCount - 1), next = -1;
            var crew = Enumerable.Range(0, n).Select(i => new Thread(() => { int b; while (!stop && (b = Interlocked.Increment(ref next)) < blocks.Count) work(b); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }).ToList(); foreach (var t in crew) t.Start(); foreach (var t in crew) t.Join();
        }
        public void Run(TimeSpan time)
        {
            long total, free; Native.Memory(out total, out free); long want = Math.Min((long)(free * 0.65), free - (1L << 30));
            if (want < 256L << 20) throw new Friendly("Adesso c'è poca memoria libera. Chiudi browser e giochi, poi riprova.");
            try { for (long got = 0; got + Words * 8L <= want && !stop; got += Words * 8L) blocks.Add(new ulong[Words]); } catch (OutOfMemoryException) { if (blocks.Count < 4) throw new Friendly("Windows non mi ha dato abbastanza memoria per la prova. Chiudi qualche programma e riprova."); }
            Bytes = blocks.Count * Words * 8L; var clock = Stopwatch.StartNew();
            try
            {
                do
                {
                    ulong seed = Mix((ulong)Rounds + 0x9E3779B97F4A7C15UL), flip = (Rounds & 1) == 0 ? 0UL : ulong.MaxValue;
                    Each(b => { var a = blocks[b]; ulong at = (ulong)b * Words + seed; for (int i = 0; i < a.Length; i++) a[i] = Mix(at + (ulong)i) ^ flip; });
#if PROVA
                    if (Environment.GetEnvironmentVariable("OKCAPO_GUASTO") == "memoria" && Rounds == 1) blocks[blocks.Count / 2][12345] ^= 1UL << 17;
#endif
                    Each(b => { var a = blocks[b]; ulong at = (ulong)b * Words + seed; long e = 0; for (int i = a.Length - 1; i >= 0; i--) if (a[i] != (Mix(at + (ulong)i) ^ flip)) e++; if (e > 0) Interlocked.Add(ref bad, e); });
                    if (!stop) Rounds++;
                } while (!stop && Bad == 0 && clock.Elapsed < time);
            }
            finally { blocks.Clear(); GC.Collect(); }
        }
    }

    public partial class MainUi
    {
        internal static TimeSpan TestTime = TimeSpan.FromMinutes(5);
        // Una sola strada per aprire il BIOS: prima si spiega, poi Windows chiede il permesso, poi resta un minuto per ripensarci.
        async Task OpenBios()
        {
            if (asking != null) return;
            if (!Safety.Uefi) { await Steps("Apri il BIOS", "Su questo PC non lo posso aprire io.", new[] { "Riavvia il PC.", "Premi subito, più volte, Canc oppure F2 finché si apre il BIOS." }, null, null); return; }
            if (!await Ask("Riavvio il PC e apro il BIOS?", T("Salva prima quello che hai aperto: dopo un minuto Windows chiude tutti i programmi, anche quelli con lavori non salvati. Se devi seguire dei passi, fai adesso una foto con il telefono.", 14.5, "Muted", false), "Riavvia nel BIOS", false, "Annulla", true)) return;
            Say("Premi Sì quando Windows te lo chiede.", null);
            Exception no = null; try { await Task.Run(() => { Bios.Remember(); Bios.Request(); }); } catch (Exception e) { no = e; }
            if (no != null) { await Task.Run(() => Bios.Forget()); Say(no is Friendly && no.Message.StartsWith("Hai annullato") ? "Hai annullato: il PC non si riavvia." : "Windows non ha aperto il BIOS. Riavvia tu e premi subito, più volte, Canc oppure F2.", false); if (!(no is Friendly)) Plain(no); return; }
            Say("Il PC si riavvia tra un minuto.", true);
            if (await Ask("Tra un minuto il PC si riavvia", "Si apre il BIOS. Salva quello che hai aperto: sei ancora in tempo per annullare.", "Va bene", false, "Annulla il riavvio")) return;
            bool stopped = await Task.Run(() => Bios.Cancel()); if (stopped) await Task.Run(() => Bios.Forget());
            Say(stopped ? "Riavvio annullato. Al prossimo riavvio il BIOS potrebbe aprirsi lo stesso: in quel caso esci senza salvare." : "Non sono riuscito ad annullare: il PC si sta riavviando.", stopped);
        }
        // Al ritorno: dice se e servito e propone la prova.
        async Task AfterBios()
        {
            var t = await Task.Run(() => Bios.Back()); if (t == null || t.After == 0 || asking != null) return;
            var say = t.Say(); if (say == null) return;
            if (t.Faster) { Store.Log("Memoria da " + t.Before + " a " + t.After); if (await Ask(say[0], say[1], "Prova la memoria", false, "Più tardi")) await TestMemory(); }
            else await Ask(say[0], say[1], "Ho capito", false, null);
        }
        async Task TestMemory()
        {
            if (asking != null) return; var test = new MemoryTest(); var clock = Stopwatch.StartNew(); Exception wrong = null;
            var p = new StackPanel(); var text = T("", 15, "Muted", false); var bar = new ProgressBar { Style = S("Bar"), Maximum = TestTime.TotalSeconds, Margin = Gap(0, 18, 0, 4) }; AutomationProperties.SetName(bar, "Avanzamento della prova"); p.Children.Add(text); p.Children.Add(bar);
            Action draw = () => { var left = TestTime - clock.Elapsed; if (left < TimeSpan.Zero) left = TimeSpan.Zero; bar.Value = Math.Min(bar.Maximum, clock.Elapsed.TotalSeconds); text.Text = "Scrivo e rileggo la memoria libera cercando errori. Puoi usare il PC, ma andrà più piano. " + (left.TotalSeconds < 1 ? "Finisco l'ultimo giro." : "Mancano " + ((int)left.TotalMinutes > 0 ? Count((int)left.TotalMinutes, "minuto", "minuti") + " e " : "") + Count(left.Seconds, "secondo", "secondi") + "."); }; draw();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; timer.Tick += (s, e) => draw(); timer.Start();
            var job = Task.Factory.StartNew(() => { try { test.Run(TestTime); } catch (Exception e) { wrong = e; } }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            var asked = Ask("Provo la memoria", p, "Ferma la prova", false, null); var ended = job.ContinueWith(x => { if (!asked.IsCompleted) Answer(false); }, TaskScheduler.FromCurrentSynchronizationContext());
            await asked; bool quit = !job.IsCompleted; test.Stop(); timer.Stop(); await job; await ended;
            if (wrong != null) { Say(Plain(wrong), false); return; }
            if (test.Bad > 0)
            {
                Store.Log("Prova della memoria: ERRORI " + test.Bad); await Task.Run(() => Bios.Tested(false));
                if (await Ask("La memoria ha dato errori", "Non usare il PC per cose importanti finché non è sistemato. Torna nel BIOS, rimetti XMP, DOCP o EXPO su “Disabled”, salva e rifai questa prova. Se gli errori ci sono anche così, un banco di memoria può essere guasto.", Safety.Uefi ? "Riavvia nel BIOS" : "Come si fa", false, "Chiudi")) await OpenBios(); return;
            }
            if (quit || test.Rounds == 0) { Say("Prova fermata: finora nessun errore, ma non è finita.", null); return; }
            int small = await Task.Run(() => Bios.Whispers()); await Task.Run(() => Bios.Tested(small == 0)); string did = "Ho scritto e riletto " + Size(test.Bytes) + " per " + Count(test.Rounds, "volta", "volte") + ".";
            Store.Log("Prova della memoria: nessun errore");
            await Ask(small == 0 ? "Nessun errore" : "Quasi a posto", did + (small == 0 ? "" : " La memoria ha risposto giusto, ma da quando è acceso Windows ha corretto " + Count(small, "piccolo errore", "piccoli errori") + " dei componenti. Se vedi blocchi, rimetti XMP, DOCP o EXPO su “Disabled”.") + " È una prova breve, che non guarda la memoria già occupata: se nei prossimi giorni il PC si blocca o si riavvia da solo, torna nel BIOS e rimetti la voce su “Disabled”.", "Va bene", false, null);
            if (Here == "migliora") Go("migliora");
        }
        void BiosCard(Panel p, Pc pc)
        {
            var c = Card(p, "Memoria e BIOS"); var f = Scanner.MemorySpeed(pc);
            Row(c, f.Title, f.Detail, Side(f.Steps != null ? Btn("Come si sblocca", "Primary", () => Steps(f.Title, f.Detail, f.Steps, f.Link, f.LinkText)) : null, Btn("Prova la memoria", "Ghost", () => TestMemory())));
            Row(c, "Apri il BIOS", "È il menu che viene prima di Windows. OkCapo lo apre, ma dentro decidi tu: se non sai cos'è una voce, lasciala com'è.", Btn("Riavvia nel BIOS", "Ghost", () => OpenBios()));
        }
    }
}
