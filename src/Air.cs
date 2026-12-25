// OkCapo - il Wi-Fi: trova da sola perche va piano o non si collega, e mentre si gioca chiede a Windows di non cercare altre reti.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace OkCapoApp
{
    // Uno sguardo alla scheda Wi-Fi. I nomi delle reti servono solo per contare e confrontare: non si mostrano, non si scrivono e non escono da qui.
    public class Air
    {
        public class Net_ { public string Name; public byte[] Mac = new byte[6]; public int Mhz, Dbm; public int Band { get { return Mhz < 2500 ? 2 : Mhz < 5925 ? 5 : 6; } } public int Channel { get { return Mhz == 2484 ? 14 : Band == 2 ? (Mhz - 2407) / 5 : Band == 5 ? (Mhz - 5000) / 5 : (Mhz - 5950) / 5; } } }
        public bool Card, Radio, Linked, Seen; // Seen = Windows ha lasciato leggere l'elenco delle reti vicine
        public string Mine, Profile_; public List<Net_> Near = new List<Net_>(); public int Errors; // Errors = quante volte in due settimane il programma della scheda si e bloccato

        // ---- cosa dire. Una cosa sola, la piu importante, e solo se e sicura.
        public enum Case { Fine, Deaf, Broken, Slow, Crowded }
        // La stessa rete di casa si sente bene anche sulla banda veloce, ma il PC sta su quella lenta.
        internal Net_ Faster { get { if (!Linked || string.IsNullOrEmpty(Mine)) return null; var own = Near.Where(x => x.Name == Mine).ToList(); if (!own.Any(x => x.Band == 2)) return null; return own.Where(x => x.Band >= 5 && x.Dbm >= -67).OrderByDescending(x => x.Dbm).FirstOrDefault(); } }
        // Reti di altri che si sentono forte e pestano lo stesso canale. A 2,4 GHz i canali vicini si coprono.
        internal int Rivals(int mhz, int band) { return Near.Where(x => x.Name != Mine && x.Dbm >= -75 && x.Band == band && (band == 2 ? Math.Abs(x.Mhz - mhz) < 20 : x.Mhz == mhz)).Select(x => x.Name + x.Mhz).Distinct().Count(); }
        public Case Judge(WifiInfo now)
        {
            // Visto su un PC vero senza antenne: a volte zero reti, a volte una sola che si sente appena.
            if (Card && Radio && Seen && !Linked && Near.Count <= 2 && Near.All(x => x.Dbm <= -85)) return Case.Deaf; if (Card && Errors >= 5) return Case.Broken; if (!Linked || now == null) return Case.Fine;
            if (now.Band == 2 && now.Links < 2 && Faster != null) return Case.Slow; return now.Mhz > 0 && now.Band == 2 && Rivals(now.Mhz, 2) >= 4 ? Case.Crowded : Case.Fine;
        }
        // Il canale a 2,4 GHz con meno vicini forti, fra i tre che non si coprono. 0 = cambiare non serve.
        internal int Better(int mhz) { int now = Rivals(mhz, 2); var best = new[] { 2412, 2437, 2462 }.Select(m => new { m, n = Rivals(m, 2) }).OrderBy(x => x.n).First(); return now - best.n >= 2 ? (best.m - 2407) / 5 : 0; }
        // Il canale più libero da mettere nel router. 0 = non lo so: serve essere sul Wi-Fi di casa, se no la tua rete passerebbe per un vicino.
        internal int Free { get { return !Linked || string.IsNullOrEmpty(Mine) || !Near.Any(x => x.Band == 2 && x.Name != Mine) ? 0 : (new[] { 2412, 2437, 2462 }.OrderBy(m => Rivals(m, 2)).First() - 2407) / 5; } }
        public static string[] Say(Case c, bool laptop, int channel = 0)
        {
            switch (c)
            {
                case Case.Deaf: return new[] { "La scheda Wi-Fi non sente quasi niente", laptop ? "È accesa, ma intorno non trova reti. Spegni il PC del tutto, riaccendilo e riprova. Se resta così può essersi staccata l'antenna dentro: falla guardare." : "È accesa, ma intorno non trova reti. Nei PC fissi di solito mancano le antenne: si avvitano a mano dietro, sui due attacchi dorati vicino alle prese USB. Di solito sono nella scatola della scheda madre, a volte in uno scomparto di cartone che non si nota." };
                case Case.Broken: return new[] { "La scheda Wi-Fi si blocca spesso", "Windows ha segnato molti errori nelle ultime due settimane. Quasi sempre basta il programma nuovo della scheda, dal sito di chi ha fatto il PC o la scheda." };
                case Case.Slow: return new[] { "Sei sulla rete Wi-Fi lenta, ma quella veloce c'è", "La tua rete si sente bene anche a 5 GHz, dove di solito va più forte e ha meno disturbi, ma il PC è rimasto su quella a 2,4. " + (Proven ? "Ti ci sposto io: la rete si stacca per qualche secondo, quindi non farlo mentre giochi." : "Spegni e riaccendi il Wi-Fi: di solito passa a quella veloce.") };
                case Case.Crowded: return new[] { "Intorno a te ci sono molte reti sullo stesso canale", "Si disturbano tra loro e il ritardo balla. " + (channel > 0 ? "Nel router, per la rete a 2,4 GHz, scegli il canale " + channel + ": è quello con meno vicini. " : "") + "Ancora meglio la rete a 5 GHz, o il cavo." };
            }
            return null;
        }

        // ---- lettura
        [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(uint v, IntPtr r, out uint nv, out IntPtr h);
        [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr h, IntPtr r);
        [DllImport("wlanapi.dll")] static extern uint WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr list);
        [DllImport("wlanapi.dll")] static extern uint WlanQueryInterface(IntPtr h, ref Guid g, uint op, IntPtr r, out uint size, out IntPtr data, IntPtr t);
        [DllImport("wlanapi.dll")] static extern uint WlanSetInterface(IntPtr h, ref Guid g, uint op, uint size, ref int data, IntPtr r);
        [DllImport("wlanapi.dll")] static extern uint WlanScan(IntPtr h, ref Guid g, IntPtr ssid, IntPtr ie, IntPtr r);
        [DllImport("wlanapi.dll")] static extern uint WlanGetNetworkBssList(IntPtr h, ref Guid g, IntPtr ssid, uint type, bool secure, IntPtr r, out IntPtr list);
        [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
        const uint RadioOp = 4, NowOp = 7, ScanOp = 2, StreamOp = 3;

        static List<KeyValuePair<Guid, int>> Cards(IntPtr h)
        {
            var r = new List<KeyValuePair<Guid, int>>(); IntPtr l; if (WlanEnumInterfaces(h, IntPtr.Zero, out l) != 0) return r;
            try { int n = Marshal.ReadInt32(l); for (int i = 0; i < n && i < 16; i++) { var p = IntPtr.Add(l, 8 + i * 532); var b = new byte[16]; Marshal.Copy(p, b, 0, 16); r.Add(new KeyValuePair<Guid, int>(new Guid(b), Marshal.ReadInt32(p, 528))); } } finally { WlanFreeMemory(l); } return r;
        }
        // Windows 11 lega l'elenco delle reti al permesso Posizione. Senza il permesso non si chiede: se no comparirebbe una domanda che la persona non si aspetta.
        internal static bool MayLook(string user, string desktop, string pc, int build) { return build < 26100 || user == "Allow" && desktop == "Allow" && pc != "Deny"; }
        static bool May()
        {
            const string k = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location"; Func<string, string, string> get = (hive, path) => { try { return Convert.ToString(Reg.Get(hive, path, "Value")); } catch (Exception) { return ""; } };
            return MayLook(get("HKCU", k), get("HKCU", k + @"\NonPackaged"), get("HKLM", k), Native.Build);
        }
        static string Ssid(IntPtr p) { int n = Marshal.ReadInt32(p); if (n < 1 || n > 32) return ""; var b = new byte[n]; Marshal.Copy(IntPtr.Add(p, 4), b, 0, n); return Convert.ToBase64String(b); }
        // Dura al massimo cinque secondi. fresh = chiede prima una ricerca nuova: mai mentre si gioca.
        public static Air Look(bool fresh)
        {
            var a = new Air(); uint v; IntPtr h; try { if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return a; } catch (DllNotFoundException) { return a; } catch (EntryPointNotFoundException) { return a; }
            try
            {
                var cards = Cards(h); if (cards.Count == 0) return a; a.Card = true; var one = cards.OrderByDescending(x => x.Value == 1).First(); var g = one.Key; a.Linked = one.Value == 1; uint size; IntPtr d;
                if (WlanQueryInterface(h, ref g, RadioOp, IntPtr.Zero, out size, out d, IntPtr.Zero) == 0) try { int n = Marshal.ReadInt32(d); for (int i = 0; i < n && i < 64 && 4 + (i + 1) * 12 <= size; i++) if (Marshal.ReadInt32(d, 4 + i * 12 + 4) == 1 && Marshal.ReadInt32(d, 4 + i * 12 + 8) == 1) a.Radio = true; } finally { WlanFreeMemory(d); }
                if (a.Radio && May())
                {
                    if (fresh && !a.Linked && WlanScan(h, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) == 0) Thread.Sleep(4200); // Microsoft: entro quattro secondi
                    if (a.Linked && WlanQueryInterface(h, ref g, NowOp, IntPtr.Zero, out size, out d, IntPtr.Zero) == 0) try { if (size >= 556) { a.Mine = Ssid(IntPtr.Add(d, 520)); a.Profile_ = Marshal.PtrToStringUni(IntPtr.Add(d, 8), 256).Split('\0')[0]; } } finally { WlanFreeMemory(d); }
                    IntPtr l; if (WlanGetNetworkBssList(h, ref g, IntPtr.Zero, 3, false, IntPtr.Zero, out l) == 0) try { a.Seen = true; a.Near = Parse(l); } finally { WlanFreeMemory(l); }
                }
            }
            finally { WlanCloseHandle(h, IntPtr.Zero); }
            a.Errors = Faults(); return a;
        }
        // Elenco di WLAN_BSS_ENTRY: 360 byte l'uno, nome a 0, segnale a 56, frequenza in kHz a 92.
        internal static List<Net_> Parse(IntPtr l)
        {
            var r = new List<Net_>(); int total = Marshal.ReadInt32(l), n = Marshal.ReadInt32(l, 4); if (n < 0 || n > 2000 || total < 8 + n * 360) return r;
            for (int i = 0; i < n; i++) { var p = IntPtr.Add(l, 8 + i * 360); int dbm = Marshal.ReadInt32(p, 56), mhz = Marshal.ReadInt32(p, 92) / 1000; if (dbm >= 0 || dbm < -110 || !(mhz >= 2400 && mhz <= 2500 || mhz >= 5150 && mhz <= 7125)) continue; var one = new Net_ { Name = Ssid(p), Dbm = dbm, Mhz = mhz }; Marshal.Copy(IntPtr.Add(p, 40), one.Mac, 0, 6); r.Add(one); } return r;
        }
        // Gli errori che il programma della scheda Intel lascia nel registro di Windows. Delle altre marche non conosco i numeri, e non si indovina. Il 5010 non conta: esce una volta a ogni accensione anche sulle schede sane.
        static int Faults()
        {
            try
            {
                string who = string.Join(" or ", Enumerable.Range(2, 15).Select(i => "@Name='Netwtw" + i.ToString("00") + "'").ToArray()); var q = new EventLogQuery("System", PathType.LogName, "*[System[Provider[" + who + "] and (EventID=5002 or EventID=5005 or EventID=5007) and TimeCreated[timediff(@SystemTime) <= 1209600000]]]") { ReverseDirection = true };
                int n = 0; using (var r = new EventLogReader(q)) for (var e = r.ReadEvent(); e != null && n < 200; e = r.ReadEvent()) { e.Dispose(); n++; } return n;
            }
            catch (Exception) { return 0; }
        }

        // ---- un clic: dalla banda lenta a quella veloce della stessa rete. Usa il collegamento gia salvato in Windows: la password non la legge nessuno. Se non riesce si torna dov'era.
        [StructLayout(LayoutKind.Sequential)] struct Join { public int Mode; [MarshalAs(UnmanagedType.LPWStr)] public string Profile; public IntPtr Ssid, Bssids; public int Bss, Flags; }
        [DllImport("wlanapi.dll")] static extern uint WlanConnect(IntPtr h, ref Guid g, ref Join how, IntPtr r);
        internal static byte[] Target(byte[] mac) { var b = new byte[20]; b[0] = 0x80; b[1] = 1; b[2] = 20; b[4] = 1; b[8] = 1; Array.Copy(mac, 0, b, 12, 6); return b; }
        public static bool Jump()
        {
            var a = Look(false); var to = a.Faster; if (to == null || string.IsNullOrEmpty(a.Profile_)) return false; uint v; IntPtr h, list = Marshal.AllocHGlobal(20); if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) { Marshal.FreeHGlobal(list); return false; }
            try
            {
                var on = Cards(h).Where(x => x.Value == 1).ToList(); if (on.Count == 0) return false; var g = on[0].Key; Marshal.Copy(Target(to.Mac), 0, list, 20); var how = new Join { Profile = a.Profile_, Bssids = list, Bss = 1 };
                if (WlanConnect(h, ref g, ref how, IntPtr.Zero) == 0) for (int i = 0; i < 24; i++) { Thread.Sleep(500); var w = WifiInfo.Read(); if (w != null && w.Band >= 5) return true; }
                if (!Cards(h).Any(x => x.Key == g && x.Value == 1)) { how.Bssids = IntPtr.Zero; WlanConnect(h, ref g, ref how, IntPtr.Zero); } return false;
            }
            finally { WlanCloseHandle(h, IntPtr.Zero); Marshal.FreeHGlobal(list); }
        }

        // ---- mentre si gioca: niente ricerca di altre reti. Lo prevede Windows, senza amministratore, e finisce da solo quando si chiude il collegamento con il servizio.
        // Spento finche non e provato su un PC davvero collegato in Wi-Fi: di quello che non ho visto funzionare non prometto niente.
        internal static bool Proven = false; static readonly object gate = new object(); static IntPtr held; static Timer again;
        internal static Func<int> Signal = () => { var w = WifiInfo.Read(); return w == null ? 0 : w.Dbm; };
        public static bool Holding { get { lock (gate) return held != IntPtr.Zero; } }
        public static void Begin() { if (Proven) Hold(); }
        internal static void Hold()
        {
            lock (gate) { if (held != IntPtr.Zero) return; try { uint v; IntPtr h; if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return; held = h; } catch (Exception) { return; } again = new Timer(x => Keep(), null, 0, 30000); }
        }
        // Ogni mezzo minuto: se il Wi-Fi e caduto Windows ha rimesso tutto normale. Con il segnale basso si lascia cercare, magari c'e un ripetitore piu vicino.
        static void Keep()
        {
            try { int dbm = Signal(); lock (gate) { if (held == IntPtr.Zero) return; bool on = dbm != 0 && dbm > -72; foreach (var c in Cards(held).Where(c => c.Value == 1)) { var g = c.Key; Put(g, StreamOp, on ? 1 : 0); Put(g, ScanOp, on ? 0 : 1); } } } catch (Exception e) { Store.Log("Wi-Fi in partita: " + e.Message); }
        }
        static void Put(Guid g, uint op, int want)
        {
            uint size; IntPtr d; if (WlanQueryInterface(held, ref g, op, IntPtr.Zero, out size, out d, IntPtr.Zero) != 0) return; int now; try { now = size >= 4 ? Marshal.ReadInt32(d) : want; } finally { WlanFreeMemory(d); } if ((now != 0) == (want != 0)) return; WlanSetInterface(held, ref g, op, 4, ref want, IntPtr.Zero);
        }
        // Solo per le prove: come sta davvero la scheda. x = modalita per il gioco, y = ricerca di altre reti; -1 = non si legge.
        internal static int[] State()
        {
            var r = new[] { -1, -1 }; uint v; IntPtr h; if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return r;
            try { foreach (var c in Cards(h).Where(x => x.Value == 1)) { var g = c.Key; uint size; IntPtr d; for (int i = 0; i < 2; i++) if (WlanQueryInterface(h, ref g, i == 0 ? StreamOp : ScanOp, IntPtr.Zero, out size, out d, IntPtr.Zero) == 0) try { r[i] = Marshal.ReadInt32(d) == 0 ? 0 : 1; } finally { WlanFreeMemory(d); } break; } } finally { WlanCloseHandle(h, IntPtr.Zero); } return r;
        }
        public static void End()
        {
            lock (gate) { if (again != null) { again.Dispose(); again = null; } if (held == IntPtr.Zero) return; try { foreach (var c in Cards(held).Where(c => c.Value == 1)) { Put(c.Key, StreamOp, 0); Put(c.Key, ScanOp, 1); } } catch (Exception) { } try { WlanCloseHandle(held, IntPtr.Zero); } catch (Exception) { } held = IntPtr.Zero; }
        }
    }

    public partial class MainUi
    {
        // Nella pagina Rete: il guasto del Wi-Fi, se c'e. Cerca le reti da capo, quindi arriva dopo qualche secondo e non ferma la pagina.
        int airBest;
        async void AirRow(Panel p, int v, WifiInfo w)
        {
            try
            {
                airBest = 0; int free = 0;
                if (playing) return; var c = Air.Case.Fine; bool known = last != null, laptop = known && last.Pc.Laptop; var say = await Task.Run(() => { var a = Air.Look(w == null); c = a.Judge(w); free = a.Free; return Air.Say(c, known ? laptop : Pc.Light().Laptop, w != null && w.Band == 2 ? a.Better(w.Mhz) : 0); }); if (v != visit) return; airBest = free; if (say == null) return;
                Row(p, say[0], say[1] + (w == null && Net.Current() != null ? " Adesso usi un altro collegamento, quindi non ti toglie niente." : ""), c == Air.Case.Slow && Air.Proven ? Btn("Passa alla veloce", "Primary", () => Faster_()) : Btn("Apri Wi-Fi", "Ghost", () => Launch("ms-settings:network-wifi")));
            }
            catch (Exception e) { Store.Log("Wi-Fi non guardato: " + e.Message); }
        }
        async void Faster_()
        {
            if (playing) { Say("Prima finisci la partita.", false); return; } Say("Passo alla rete veloce…", null);
            try { bool ok = await Task.Run(() => Air.Jump()); Say(ok ? "Fatto: ora sei sulla rete a 5 GHz." : "Non ci sono riuscito: sei rimasto sulla rete di prima.", ok); if (ok) Go("rete"); } catch (Exception e) { Store.Log("Rete veloce: " + e.Message); Say("Non ci sono riuscito: sei rimasto sulla rete di prima.", false); }
        }
    }
}
