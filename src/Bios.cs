using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
        internal static bool? Encrypted()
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

        // Il giro contrario: la memoria non regge la velocita che le e stata chiesta.
        public static string[] Lower()
        {
            return new[]
            {
                "Fai una foto a questi passi con il telefono, poi " + (Safety.Uefi ? "premi “Riavvia nel BIOS” qui sotto." : "riavvia il PC e premi subito, più volte, Canc oppure F2 finché si apre il BIOS."),
                Where(Board()).Replace(": scegli XMP, D.O.C.P. oppure EXPO", ""), "Rimetti la voce su “Disabled” oppure “Auto”. Non cambiare nient'altro.", "Salva ed esci: tasto F10, oppure “Save & Exit”.",
                "Rifai la prova della memoria. Se va bene, era la velocità: più avanti puoi provarne una un po' più bassa di quella piena. Se dà errori anche così, un banco può essere guasto."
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
        internal static int Speed() { var s = Stick.All().Where(x => x.Now > 0).ToList(); return s.Count == 0 ? 0 : s.Min(x => x.Now); }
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
        static bool Slow() { var s = Stick.All().Where(x => x.Now > 0).ToList(); return s.Count > 0 && s.All(x => x.Rated > 0) && s.Min(x => x.Now) < s.Min(x => x.Rated) * 0.96 && !BadAt(s.Min(x => x.Rated)) && !Raised.Accused(s.Min(x => x.Rated)); }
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
                if (Faster) return new[] { "La memoria va più veloce", "È passata da " + Before + " a " + After + "." + (Opened ? " Anche Resizable BAR adesso è acceso." : "") + " Adesso conviene metterla alla prova: ci vogliono cinque minuti e puoi restare al PC. Prima salva i lavori aperti: se la velocità è troppa il PC può bloccarsi." + (Left('r') ? " Se va tutto bene, in un secondo giro puoi accendere Resizable BAR: una cosa per volta." : "") };
                if (Opened) return new[] { "Resizable BAR adesso è acceso", "Processore e scheda video si parlano al meglio. In alcuni giochi dà qualche FPS, in altri non cambia niente." + (Left('m') ? " La memoria invece lavora ancora a " + After + ": puoi sistemarla in un altro giro." : "") };
                if (Aims == null || Left('m')) return new[] { "La memoria va come prima", "Lavora ancora a " + After + "." + back }; if (Left('r')) return new[] { "Resizable BAR è ancora spento", "La memoria va bene." + back }; return null;
            }
        }
        // Diverso da null solo la prima volta che OkCapo si apre dopo il giro nel BIOS.
        public static Trip Back()
        {
            var p = Store.Pref("bios-prima", "").Split('|'); int before; long t; if (p.Length != 2 && p.Length != 4 || !int.TryParse(p[0], out before) || !long.TryParse(p[1], out t)) return null;
            if (Math.Abs((Boot - new DateTime(t, DateTimeKind.Utc)).TotalSeconds) < 90) return null; // non si e ancora riavviato
            int after = 0; try { after = Speed(); } catch (Exception) { } Forget(); Raised.Mark(before, after); long wide = 0; if (p.Length == 4) long.TryParse(p[2], out wide); return new Trip { Before = before, After = after, WideBefore = wide, WideAfter = p.Length == 4 ? Wide() : 0, Aims = p.Length == 4 ? p[3] : null };
        }
        // Errori di processore e memoria da quando il PC e acceso: con una memoria spinta troppo compaiono prima dei blocchi. Quelli degli altri pezzi non contano.
        public static int Whispers()
        {
            try { return Whea.Ask(Whea.Core, "", "TimeCreated[timediff(@SystemTime) <= " + ((long)Pc.Uptime.TotalMilliseconds).ToString(CultureInfo.InvariantCulture) + "]", 50).Count; } catch (Exception) { return 0; }
        }
        public static string LastTest()
        {
            var p = Store.Pref("memoria-provata", "").Split('|'); long t; if (p.Length != 3 || !long.TryParse(p[0], out t)) return null;
            int now; try { now = Speed(); } catch (Exception) { return null; } if (p[1] != now.ToString(CultureInfo.InvariantCulture)) return null; // la velocita e cambiata: la prova non vale piu
            return p[2] == "si" ? "Provata il " + new DateTime(t).ToString("d MMMM", CultureInfo.GetCultureInfo("it-IT")) + ": nessun errore." : null;
        }
        // how: "si" nessun errore, "poca" nessun errore ma era quasi tutta occupata, "no" la memoria ha risposto giusto ma i pezzi hanno corretto errori, "errori" la prova ne ha trovati, "blocco" il PC si e fermato durante la prova.
        public static void Tested(string how) { int now = 0; try { now = Speed(); } catch (Exception) { } Tested(how, now, DateTime.Now); }
        internal static void Tested(string how, int mhz, DateTime when)
        {
            string at = when.Ticks.ToString(CultureInfo.InvariantCulture), speed = mhz.ToString(CultureInfo.InvariantCulture); Store.SetPref("memoria-provata", at + "|" + speed + "|" + how);
            if ((how == "errori" || how == "blocco") && mhz > 0) Store.SetPref("memoria-no", at + "|" + speed + "|" + how); else if (how == "si" && BadAt(mhz)) Store.SetPref("memoria-no", null);
        }
        // La velocita che questa memoria non ha retto. Resta scritta anche dopo averla abbassata: cosi OkCapo non consiglia di rimetterla.
        public class Fail { public int Mhz; public DateTime When; public bool Froze; }
        public static Fail Bad()
        {
            var p = Store.Pref("memoria-no", "").Split('|'); long t; int m; return p.Length == 3 && long.TryParse(p[0], out t) && t > 0 && t <= DateTime.MaxValue.Ticks && int.TryParse(p[1], out m) && m > 0 ? new Fail { Mhz = m, When = new DateTime(t), Froze = p[2] == "blocco" } : null;
        }
        public static bool BadAt(int mhz) { var f = Bad(); return f != null && mhz >= f.Mhz * 0.98; }
    }

    // Scrive nella memoria libera numeri che sa ricalcolare e li rilegge: se tornano diversi, la memoria sbaglia.
    // Lascia sempre spazio agli altri: se serve ne restituisce, e se si apre un gioco si ferma da sola.
    public class MemoryTest
    {
        const int Words = 4 << 20; const long Block = Words * 8L; // blocchi da 32 MB
        readonly List<ulong[]> blocks = new List<ulong[]>(); volatile bool stop, cut; long bad;
        public long Bytes { get; private set; } public long Given { get; private set; } public int Rounds { get; private set; } public long Bad { get { return Interlocked.Read(ref bad); } } public bool Stopped { get { return stop; } }
        volatile string why = ""; public string Why { get { return why; } } // perche si e fermata da sola: "gioco", "batteria" o "memoria"
        public void Stop() { stop = true; }
        static ulong Mix(ulong x) { x ^= x >> 33; x *= 0xff51afd7ed558ccdUL; x ^= x >> 33; x *= 0xc4ceb9fe1a85ec53UL; return x ^ (x >> 33); }
        void Each(Action<int> work)
        {
            int n = Math.Max(1, Environment.ProcessorCount - 1), next = -1;
            var crew = Enumerable.Range(0, n).Select(i => new Thread(() => { int b; while (!stop && !cut && (b = Interlocked.Increment(ref next)) < blocks.Count) work(b); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }).ToList(); int up = 0; try { foreach (var t in crew) { t.Start(); up++; } } finally { foreach (var t in crew.Take(up)) t.Join(); } // se Windows non ne fa partire uno, gli altri si aspettano: i blocchi si toccano solo a lavoro finito
        }
        [StructLayout(LayoutKind.Sequential)] class Room_ { public int Length = 64; public int Load; public long Total, Free, TotalPage, FreePage, TotalVirt, FreeVirt, Ext; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] Room_ m);
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        // Memoria del PC, quella libera adesso, e quanta Windows puo ancora prometterne ai programmi. Le prove mettono i loro numeri.
        internal static Func<long[]> Room = () => { var m = new Room_(); return GlobalMemoryStatusEx(m) ? new[] { m.Total, m.Free, m.FreePage } : new[] { 0L, 0L, 0L }; };
        internal static int Pace = 1000; // ogni quanto guarda se deve fermarsi
        // Quanta ne lascia sempre libera: un ottavo del PC, da 768 MB a un giga e mezzo.
        internal static long Keep(long total) { return Math.Max(768L << 20, Math.Min(total / 8, 1536L << 20)); }
        // Quanta ne prende. Mai piu di due terzi di quella libera, e mai quella che Windows non puo piu promettere agli altri.
        internal static long Want(long[] r) { long keep = Keep(r[0]); return Math.Min(Math.Min((long)(r[1] * 0.65), r[1] - keep), r[2] - 2 * keep); }
        // Quanti blocchi restituire quando gli altri programmi ne hanno bisogno. Zero = c'e ancora posto.
        internal static int Back(long[] r, int have) { long keep = Keep(r[0]), left = Math.Min(r[1], r[2] - keep); return left >= keep * 2 / 3 ? 0 : Math.Min(have, Math.Max(have / 8 + 1, (int)((keep - left + Block - 1) / Block))); }

        // Un gioco aperto? Si guarda la finestra davanti, come fa il guardiano: nel gioco non si entra.
        List<Game> known = new List<Game>(); internal static Func<MemoryTest, bool, string> Gaming = (t, all) => t.Playing(all);
        string Playing(bool all)
        {
            if (FiveM.IsRunning) return "FiveM"; if (Turbo.Mine || Turbo.Elsewhere) return "il gioco"; if (all) { known = Game.All(); var g = known.FirstOrDefault(x => { var p = x.Pids(); return p.Count > 0 && Native.Windows(p).Count > 0; }); return g == null ? null : g.Title; }
            int front = Hush.Front(); var path = front <= 4 ? null : Game.PathOf(front); var now = path == null ? null : known.FirstOrDefault(x => x.Owns(front, path)); return now == null ? null : now.Title;
        }
        void Look(WaitHandle done)
        {
            string said = null; Action<Action> safe = a => { try { a(); } catch (Exception e) { if (said != e.Message) Store.Log("Prova della memoria: " + (said = e.Message)); } }; // uno sguardo che non riesce non ferma gli altri, e si scrive una volta sola
            for (int n = 1; !done.WaitOne(Pace); n++)
            {
                safe(() => { if (blocks.Count > 0 && !cut && Back(Room(), blocks.Count) > 0) cut = true; }); if (n % 20 == 0) Trying.Beat();
                safe(() => { if (Gaming(this, false) != null) { why = "gioco"; stop = true; } }); if (!stop) safe(() => { if (Juice.State == 1) { why = "batteria"; stop = true; } }); if (stop) return;
            }
        }
        // Ne ha guardata abbastanza da fidarsi? Con quasi tutto occupato una prova buona dice poco, e non cancella gli errori trovati prima.
        public bool Enough { get { return Bytes - Given >= whole / 8; } } long whole;
        // Fra un giro e l'altro, mai mentre i fili lavorano. Falso = ne resta troppo poca per andare avanti.
        bool Give()
        {
            int n = Back(Room(), blocks.Count); if (n > 0) { blocks.RemoveRange(blocks.Count - n, n); Given += n * Block; GC.Collect(); } cut = false; return blocks.Count >= 4;
        }
        void Wrong(int b, int with, ulong seed, ulong flip) { var a = blocks[b]; ulong at = (ulong)with * Words + seed; long e = 0; for (int i = a.Length - 1; i >= 0; i--) if (a[i] != (Mix(at + (ulong)i) ^ flip)) e++; if (e > 0) Interlocked.Add(ref bad, e); }
        public void Run(TimeSpan time)
        {
            if (Juice.State == 1) throw new Friendly("Prima attacca il caricatore: a batteria la prova non si fa."); string open = Gaming(this, true); if (open != null) throw new Friendly("Prima chiudi " + open + ": la prova prende quasi tutta la memoria libera e lo farebbe scattare.");
            var room = Room(); whole = room[0]; long want = Want(room); if (want < 256L << 20) throw new Friendly("Adesso c'è poca memoria libera. Chiudi browser e giochi, poi riprova.");
            int mhz = 0; try { mhz = Bios.Speed(); } catch (Exception) { } var done = new ManualResetEvent(false); var eye = new Thread(() => Look(done)) { IsBackground = true };
            Trying.Begin(mhz); SetThreadExecutionState(0x80000001); // il PC non si addormenta: vale per questo filo, e solo finche dura la prova
            try
            {
                try { for (long got = 0; got + Block <= want && !stop; got += Block) blocks.Add(new ulong[Words]); } catch (OutOfMemoryException) { if (blocks.Count < 4) throw new Friendly("Windows non mi ha dato abbastanza memoria per la prova. Chiudi qualche programma e riprova."); }
                Bytes = blocks.Count * Block; eye.Start(); var clock = Stopwatch.StartNew();
                do
                {
                    if (cut && !Give()) { why = "memoria"; break; }
                    ulong seed = Mix((ulong)Rounds + 0x9E3779B97F4A7C15UL), flip = (Rounds & 1) == 0 ? 0UL : ulong.MaxValue; int half = blocks.Count / 2;
                    Each(b => { var a = blocks[b]; ulong at = (ulong)b * Words + seed; for (int i = 0; i < a.Length; i++) a[i] = Mix(at + (ulong)i) ^ flip; }); if (stop || cut) continue; // scritta a meta: non si rilegge
#if PROVA
                    if (Environment.GetEnvironmentVariable("OKCAPO_GUASTO") == "memoria" && Rounds == 1) blocks[blocks.Count / 2][12345] ^= 1UL << 17;
#endif
                    Each(b => Wrong(b, b, seed, flip)); if (stop || cut) continue;
                    // Un giro su tre sposta anche meta dei blocchi sull'altra meta: muove i dati molto piu in fretta.
                    if (Rounds % 3 == 2)
                    {
                        Each(b => { if (b < half) Buffer.BlockCopy(blocks[b], 0, blocks[b + half], 0, (int)Block); }); if (stop || cut) continue;
#if PROVA
                        if (Environment.GetEnvironmentVariable("OKCAPO_GUASTO") == "copia") blocks[half + 1][777] ^= 1UL << 40;
#endif
                        Each(b => { if (b < half) Wrong(b + half, b, seed, flip); }); if (stop || cut) continue;
                    }
                    Rounds++;
                } while (!stop && Bad == 0 && clock.Elapsed < time);
            }
            finally { SetThreadExecutionState(0x80000000); done.Set(); if (eye.IsAlive) eye.Join(5000); blocks.Clear(); GC.Collect(); Trying.End(); }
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
            var t = await Task.Run(() => Bios.Back()); if (asking != null) return; var say = t == null || t.After == 0 ? null : t.Say(); if (say == null) { await AfterMemory(); return; }
            if (t.Faster) { Store.Log("Memoria da " + t.Before + " a " + t.After); if (await Ask(say[0], say[1], "Prova la memoria", false, "Più tardi")) await TestMemory(); }
            else await Ask(say[0], say[1], "Ho capito", false, null);
        }
        internal static TimeSpan LongTime = TimeSpan.FromMinutes(30);
        async Task TestMemory(bool longer = false)
        {
            var time = longer ? LongTime : TestTime; if (asking != null) return; var test = new MemoryTest(); var clock = Stopwatch.StartNew(); Exception wrong = null;
            var p = new StackPanel(); var text = T("", 15, "Muted", false); var bar = new ProgressBar { Style = S("Bar"), Maximum = time.TotalSeconds, Margin = Gap(0, 18, 0, 4) }; AutomationProperties.SetName(bar, "Avanzamento della prova"); p.Children.Add(text); p.Children.Add(bar);
            Action draw = () => { var left = time - clock.Elapsed; if (left < TimeSpan.Zero) left = TimeSpan.Zero; bar.Value = Math.Min(bar.Maximum, clock.Elapsed.TotalSeconds); text.Text = "Scrivo e rileggo la memoria libera cercando errori. " + (longer ? "Puoi lasciare il PC da solo: finché dura non si addormenta. " : "Puoi usare il PC, ma andrà più piano. ") + "Se non l'hai fatto, salva adesso i lavori aperti: se la memoria non è a posto il PC può bloccarsi. Se succede, riaccendilo e apri OkCapo. " + (left.TotalSeconds < 1 ? "Finisco l'ultimo giro." : "Mancano " + ((int)left.TotalMinutes > 0 ? Count((int)left.TotalMinutes, "minuto", "minuti") + " e " : "") + Count(left.Seconds, "secondo", "secondi") + "."); }; draw();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; timer.Tick += (s, e) => draw(); timer.Start();
            var job = Task.Factory.StartNew(() => { try { test.Run(time); } catch (Exception e) { wrong = e; } }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            var asked = Ask("Provo la memoria", p, "Ferma la prova", false, null); var ended = job.ContinueWith(x => { if (!asked.IsCompleted) Answer(false); }, TaskScheduler.FromCurrentSynchronizationContext());
            await asked; bool quit = !job.IsCompleted; test.Stop(); timer.Stop(); await job; await ended;
            if (wrong != null) { Say(Plain(wrong), false); return; }
            if (test.Bad > 0)
            {
                Store.Log("Prova della memoria: ERRORI " + test.Bad); await Task.Run(() => Bios.Tested("errori"));
                bool other = false; if (await Ask("La memoria ha dato errori", TellBad(() => other = true, "Non usare il PC per cose importanti finché non è sistemato. Torna nel BIOS, rimetti XMP, DOCP o EXPO su “Disabled”, salva e rifai questa prova. Se gli errori ci sono anche così, un banco di memoria può essere guasto."), Safety.Uefi ? "Riavvia nel BIOS" : "Come si fa", false, "Chiudi")) await OpenBios(); else if (other) await OpenWindowsTest(); return;
            }
            if (test.Why.Length > 0) { Store.Log("Prova della memoria fermata: " + test.Why); Say(test.Why == "gioco" ? "Hai aperto un gioco: ho fermato la prova e ridato la memoria. Finora nessun errore, ma non è finita." : test.Why == "batteria" ? "Il caricatore si è staccato: ho fermato la prova. Finora nessun errore, ma non è finita." : "Gli altri programmi avevano bisogno della memoria: ho fermato la prova. Chiudine qualcuno e riprova.", null); return; }
            if (quit || test.Rounds == 0) { Say("Prova fermata: finora nessun errore, ma non è finita.", null); return; }
            int small = await Task.Run(() => Bios.Whispers()); await Task.Run(() => Bios.Tested(small > 0 ? "no" : test.Enough ? "si" : "poca")); string did = "Ho scritto e riletto " + Size(test.Bytes - test.Given) + " per " + Count(test.Rounds, "volta", "volte") + "." + (test.Enough ? "" : " È poca memoria: il resto era occupato. Chiudi qualche programma e rifalla.");
            Store.Log("Prova della memoria" + (longer ? " lunga" : "") + ": nessun errore"); bool more = false; var end = new StackPanel();
            end.Children.Add(T(did + (small == 0 ? "" : " La memoria ha risposto giusto, ma da quando il PC è acceso Windows ha corretto " + Count(small, "piccolo errore", "piccoli errori") + " del processore o della memoria. Se vedi blocchi, rimetti XMP, DOCP o EXPO su “Disabled”.") + " Nessuna prova trova tutto, e questa non guarda la memoria già occupata: se nei prossimi giorni il PC si blocca o si riavvia da solo, torna nel BIOS e rimetti la voce su “Disabled”.", 14.5, "Muted", false));
            if (!longer) { var go = Btn("Fai anche quella lunga, mezz'ora", "Ghost", () => { more = true; Answer(false); }); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = Gap(0, 16, 0, 0); end.Children.Add(go); }
            await Ask(small == 0 ? "Nessun errore" : "Quasi a posto", end, "Va bene", false, null); if (more) { await TestMemory(true); return; }
            if (Here == "migliora") Go("migliora");
        }
        void BiosCard(Panel p, Pc pc)
        {
            var c = Card(p, "Memoria e BIOS"); var f = Scanner.MemorySpeed(pc);
            Row(c, f.Title, f.Detail, Side(f.Steps != null ? Btn(f.Level == Level.Info || f.Title.StartsWith("La memoria va", StringComparison.Ordinal) ? "Come si sblocca" : "Cosa fare", "Primary", () => Steps(f.Title, f.Detail, f.Steps, f.Link, f.LinkText)) : null));
            Row(c, "Prova la memoria", "Cinque minuti a cercare errori nella memoria libera, e intanto puoi usare il PC. Prima salva i lavori aperti. Se apri un gioco si ferma da sola.", Btn("Prova la memoria", "Ghost", () => TestMemory()));
            Row(c, "Apri il BIOS", "È il menu che viene prima di Windows. OkCapo lo apre, ma dentro decidi tu: se non sai cos'è una voce, lasciala com'è.", Btn("Riavvia nel BIOS", "Ghost", () => OpenBios()));
        }
    }
}
