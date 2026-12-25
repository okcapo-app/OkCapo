// OkCapo - la memoria: di chi e davvero la colpa di un errore, da quando va piu veloce, la nota della prova, e la prova che fa Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace OkCapoApp
{
    // Gli errori che i pezzi del PC raccontano a Windows. Il numero dell'evento dice da dove arrivano: la memoria non paga per la scheda video o per il disco.
    public static class Whea
    {
        internal static readonly int[] Core = { 18, 19, 20, 21, 22, 23, 28, 29, 46, 47, 48, 49 }; // memoria, processore e quello che li unisce
        internal static readonly int[] Sly = { 29 };                                              // grave, ma Windows lo segna come un avviso qualunque
        internal static readonly int[] Slot = { 16, 17, 24, 25, 26, 27, 42, 43, 44, 45 };         // il collegamento di un pezzo: scheda video, disco, rete
        internal static readonly int[] Vague = { 1, 2, 40, 41 };                                  // un pezzo, ma non dicono quale. Il 3 e solo un'informazione
        internal static Func<string, string, int, List<Event1>> Read = Logs.Read; // le prove mettono eventi finti
        // I numeri vanno nella domanda a Windows: contandoli dopo, una pioggia di errori del collegamento coprirebbe quelli della memoria.
        internal static List<Event1> Ask(int[] ids, string level, string when, int max)
        {
            return Read("System", "*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (" + string.Join(" or ", ids.Select(x => "EventID=" + x.ToString(CultureInfo.InvariantCulture)).ToArray()) + ")" + (level.Length > 0 ? " and (" + level + ")" : "") + " and " + when + "]]", max);
        }
        internal const string Grave = "Level=1 or Level=2", Small = "Level=3";
        // Gli errori gravi e quelli piccoli di processore e memoria, ognuno dalla sua parte.
        internal static List<Event1> CoreGrave(string when, int max) { return Ask(Core, Grave, when, max).Concat(Ask(Sly, Small, when, max)).OrderByDescending(e => e.When).Take(max).ToList(); }
        internal static List<Event1> CoreSmall(string when, int max) { return Ask(Core.Except(Sly).ToArray(), Small, when, max); }

        // Quale pezzo? Lo dice l'evento, con il codice di chi l'ha costruito e quello del modello. Vuoto = non si capisce.
        internal static Func<string, string, string[]> Named = Lookup;
        static string[] Lookup(string maker, string model)
        {
            var w = Wmi.Ask(@"\\.\root\cimv2", "SELECT Name,PNPClass FROM Win32_PnPEntity WHERE DeviceID LIKE 'PCI\\\\VEN[_]" + maker + "&DEV[_]" + model + "%'", 6).FirstOrDefault(); return w == null ? null : new[] { w.Str("Name"), w.Str("PNPClass") };
        }
        static string Hex(string s) { var m = Regex.Match(s ?? "", "^(?:0x)?0*([0-9A-Fa-f]{1,4})$"); return m.Success ? m.Groups[1].Value.ToUpperInvariant().PadLeft(4, '0') : ""; }
        internal static string Id(Event1 e)
        {
            string v, d; foreach (var n in new[] { "SecondaryDeviceName", "PrimaryDeviceName" }) if (e.Named.TryGetValue(n, out v)) { var m = Regex.Match(v ?? "", "VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})", RegexOptions.IgnoreCase); if (m.Success) return (m.Groups[1].Value + "|" + m.Groups[2].Value).ToUpperInvariant(); }
            e.Named.TryGetValue("VendorID", out v); e.Named.TryGetValue("DeviceID", out d); v = Hex(v); d = Hex(d); return v.Length == 0 || d.Length == 0 || v == "0000" || v == "FFFF" ? "" : v + "|" + d;
        }
        // Il pezzo nominato piu spesso, con parole sue.
        internal static string Piece(List<Event1> l)
        {
            var g = l.Select(Id).Where(x => x.Length > 0).GroupBy(x => x).OrderByDescending(x => x.Count()).FirstOrDefault(); if (g == null) return ""; string[] w; try { var p = g.Key.Split('|'); w = Named(p[0], p[1]); } catch (Exception) { return ""; } if (w == null || w.Length != 2) return "";
            string kind = w[1] ?? "", name = (w[0] ?? "").Trim(), what = kind == "Display" ? "la scheda video" : kind == "Net" ? "la scheda di rete" : kind == "SCSIAdapter" || kind == "HDC" ? "un disco" : kind == "MEDIA" ? "l'audio" : kind == "USB" ? "quello che gestisce le prese USB" : ""; if (what.Length == 0) return kind == "System" ? "un collegamento della scheda madre: può essere quello della scheda video, di un disco o della rete" : name;
            return name.Length == 0 ? what : what + " (" + name + ")";
        }
    }

    // Da quando la memoria va piu veloce. Per trenta giorni, se il PC comincia a fermarsi, si dice che puo essere lei.
    public static class Raised
    {
        const string Key = "memoria-salita", Doubt = "memoria-sospetta"; internal const int Watch = 30; static readonly CultureInfo In = CultureInfo.InvariantCulture, It = CultureInfo.GetCultureInfo("it-IT");
        public class Climb { public DateTime When; public int Before, After; }
        // La velocita cambia solo a PC spento: il giorno giusto e quello dell'accensione.
        internal static DateTime Start { get { DateTime boot = DateTime.Now - Pc.Uptime, inside = Round.Entered(); return inside > boot ? inside : boot; } }
        public static void Mark(int before, int after) { Mark(before, after, Start); }
        internal static void Mark(int before, int after, DateTime when)
        {
            if (before <= 0 || after <= before * 1.04) return; var old = Last(); if (old != null && old.After == after) return; // gia segnata, dalla finestra o dal guardiano
            Store.SetPref(Key, when.ToUniversalTime().Ticks.ToString(In) + "|" + before.ToString(In) + "|" + after.ToString(In)); if (Accused(after)) Store.SetPref(Doubt, null); // rimessa a quella velocita: si ricomincia a guardare da capo
        }
        public static Climb Last()
        {
            var p = Store.Pref(Key, "").Split('|'); long t; int a, b; if (p.Length != 3 || !long.TryParse(p[0], out t) || t <= 0 || t > DateTime.MaxValue.Ticks || !int.TryParse(p[1], out a) || !int.TryParse(p[2], out b)) return null;
            var w = new DateTime(t, DateTimeKind.Utc).ToLocalTime(); return w > DateTime.Now.AddMinutes(5) || w < DateTime.Now.AddDays(-Watch) ? null : new Climb { When = w, Before = a, After = b };
        }
        public static void Forget() { Store.SetPref(Key, null); Store.SetPref(Doubt, null); Blamed = null; }
        // La velocita con cui il PC si fermava. Se poi la persona l'abbassa ha fatto bene: OkCapo non deve dirle di rimetterla. 0 = nessuna.
        internal static int Doubted { get { int n; return int.TryParse(Store.Pref(Doubt, ""), out n) && n > 0 ? n : 0; } }
        internal static bool Accused(int mhz) { int n = Doubted; return n > 0 && mhz >= n * 0.98; }
        // Davanti a 8 e 11 l'articolo cambia: "dall'8 dicembre", "l'11 dicembre".
        internal static string From(DateTime d) { return (d.Day == 8 || d.Day == 11 ? "dall'" : "dal ") + d.ToString("d MMMM", It); }
        internal static string The(DateTime d, string form) { return (d.Day == 8 || d.Day == 11 ? "l'" : "il ") + d.ToString(form, It); }
        // Le volte che il PC si e fermato di colpo, schermate blu comprese. Chi ha tenuto premuto il pulsante, o l'ha lasciato scaricare mentre dormiva, non conta.
        internal static bool Counts(Event1 e)
        {
            string v; if (e.Named.TryGetValue("LongPowerButtonPressDetected", out v) && v == "true" || e.Named.TryGetValue("PowerButtonTimestamp", out v) && v.Length > 1) return false;
            return !(e.Named.TryGetValue("ConnectedStandbyInProgress", out v) && v == "true" || e.Named.TryGetValue("SleepInProgress", out v) && v.Length > 0 && v != "0" && v != "false");
        }
        internal static Func<int, List<DateTime>> Falls = days => Logs.Read("System", "*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=41) and " + Logs.Days(days) + "]]", 100).Where(Counts).Select(e => e.When).ToList();
        internal static Func<int> Speed = Bios.Speed;
        public class Blame { public Climb From; public int Times; public string Text { get { return "La memoria va più veloce " + Raised.From(From.When) + ": può essere lei."; } } }
        // Quella trovata per ultima: la finestra la legge da qui senza aspettare Windows.
        public static Blame Blamed;
        // null = non c'e motivo di sospettarla: prima si fermava gia, dopo e successo una volta sola, oppure la memoria e tornata piu lenta.
        public static Blame Look() { return Blamed = Judge(); }
        static Blame Judge()
        {
            var c = Last(); if (c == null) return null; var all = Falls(Watch * 2 + 1); var before = all.Count(d => d < c.When && d >= c.When.AddDays(-Watch)); var after = all.Where(d => d >= c.When).ToList();
            if (before > 0 || after.Count < 3 && after.Select(d => d.Date).Distinct().Count() < 2) return null; int now = 0; try { now = Speed(); } catch (Exception) { } if (now > 0 && now < c.After * 0.96) return null; if (Doubted != c.After) Store.SetPref(Doubt, c.After.ToString(In)); return new Blame { From = c, Times = after.Count };
        }
        // L'avviso degli spegnimenti e uno solo: quando c'entra la memoria si allunga, non se ne aggiunge un altro.
        internal static string Alert(int twoWeeks, Blame b)
        {
            if (twoWeeks < 3 && b == null) return null; return (twoWeeks >= 3 ? "Il PC si è spento di colpo " + twoWeeks + " volte in due settimane." : "Il PC si è fermato di colpo " + b.Times + " volte.") + (b == null ? "" : " " + b.Text) + " Apri OkCapo per capire perché.";
        }
    }

    // La nota della prova: si scrive prima di cominciare e si toglie alla fine. Se dopo un blocco e ancora li, si sa cosa stava succedendo.
    public static class Trying
    {
        const string Due = "memoria-da-dire", Form = "yyyyMMddHHmmss"; static readonly CultureInfo In = CultureInfo.InvariantCulture; static readonly object gate = new object();
        static string FilePath { get { return Path.Combine(Store.Dir, "memoria-in-prova.txt"); } } // un file suo: con la memoria in dubbio non si riscrivono le preferenze
        static DateTime began; static int mhz; static bool open; static readonly EventHandler bye = (s, e) => End();
        static void Write() { try { Store.WriteSafely(FilePath, began.ToString(Form, In) + "\t" + DateTime.Now.ToString(Form, In) + "\t" + mhz.ToString(In)); } catch (Exception e) { Store.Log("Nota della prova non scritta: " + e.Message); } }
        internal static void Begin(int speed) { lock (gate) { began = DateTime.Now; mhz = speed; if (!open) AppDomain.CurrentDomain.ProcessExit += bye; open = true; Write(); } }
        internal static void Beat() { lock (gate) if (open) Write(); }
        internal static void End() { lock (gate) { if (!open) return; open = false; AppDomain.CurrentDomain.ProcessExit -= bye; Clear(); } }
        static void Clear() { try { File.Delete(FilePath); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        // All'accensione. Vero solo la prima volta che si scopre che il PC si e fermato durante la prova. window = lo chiede la finestra, l'unica che fa le prove.
        public static bool Look(bool window) { return Look(Raised.Start, Crash.Dead, window); }
        internal static bool Look(DateTime boot, Func<DateTime, Crash> dead, bool window)
        {
            lock (gate)
            {
                // Finestra e guardiano possono aprirsi insieme: la nota la tiene uno solo, cosi non lo dicono in due. La finestra aspetta che l'altro abbia finito, poi legge cosa ha scoperto.
                for (int i = 0; ; i++)
                {
                    if (open || !File.Exists(FilePath)) return false; Stream hold = Hold();
                    if (hold == null) { if (!window || i >= 30) return false; Thread.Sleep(100); continue; }
                    using (hold) return Judge(hold, boot, dead, window);
                }
            }
        }
        static Stream Hold() { try { return new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Delete); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        static bool Judge(Stream note, DateTime boot, Func<DateTime, Crash> dead, bool window)
        {
            string[] p; try { using (var r = new StreamReader(note, Encoding.UTF8, false, 256, true)) p = r.ReadToEnd().Split('\t'); } catch (IOException) { return false; }
            DateTime last; int speed = 0; bool good = p.Length == 3 & DateTime.TryParseExact(p.Length > 1 ? p[1] : "", Form, In, DateTimeStyles.None, out last) && int.TryParse(p[2], out speed); if (good && last >= boot && !window) return false; // la sta facendo adesso la finestra
            Crash x = null; if (good && last < boot) try { x = dead(last); } catch (Exception e) { Store.Log("Spegnimento non letto: " + e.Message); } bool ours = x != null && x.Code != Crash.Button; // chiusa solo OkCapo o spento bene: non si dice niente
            // Pulsante tenuto premuto: spesso e l'unico modo per uscire da un blocco. Non si accusa nessuno: lo chiede la finestra a chi c'era.
            if (x != null && !ours) Store.SetPref(Due, Crash.Button + "|" + speed.ToString(In) + "|" + last.Ticks.ToString(In));
            if (ours) { Bios.Tested("blocco", speed, last); Store.SetPref(Due, x.Kind); Store.Log("Il PC si è fermato durante la prova della memoria: " + x.Kind); } Clear(); return ours;
        }
        // La finestra lo dice una volta sola, anche se l'aveva gia scoperto il guardiano.
        internal static string Take() { string s = Store.Pref(Due, ""); if (s.Length > 0) Store.SetPref(Due, null); return s; }
        // La persona ha detto che era tutto fermo: allora vale come un blocco.
        internal static void Froze(string s) { var p = s.Split('|'); int m; long t; if (p.Length == 3 && int.TryParse(p[1], out m) && long.TryParse(p[2], out t) && t > 0 && t <= DateTime.MaxValue.Ticks) Bios.Tested("blocco", m, new DateTime(t)); }
        public const string Told = "Mentre provavo la memoria il PC si è fermato. Può essere la memoria: apri OkCapo e ti dico cosa fare.";
    }

    // La prova della memoria che fa Windows prima di accendersi: vede anche la memoria che da qui non si puo toccare. OkCapo la apre e poi legge com'e andata.
    public static class WindowsTest
    {
        const string Key = "prova-windows"; static readonly CultureInfo In = CultureInfo.InvariantCulture;
        static string Tool { get { return Path.Combine(Environment.SystemDirectory, "mdsched.exe"); } }
        // Microsoft dice che la sua prova non e adatta con BitLocker senza avvio protetto, sui PC Arm e con la protezione amministratore: li non si propone.
        internal static bool Fits(bool there, bool arm, bool guarded, bool? locked, bool? secure) { return there && !arm && !guarded && (locked == false || secure == true); }
        internal static Func<bool> Can = () =>
        {
            try { return Fits(File.Exists(Tool), Convert.ToString(Reg.Get("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment", "PROCESSOR_ARCHITECTURE")).StartsWith("ARM", StringComparison.OrdinalIgnoreCase), Reg.Int("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "TypeOfAdminApprovalMode", 1) == 2, Bios.Encrypted(), Safety.SecureBoot()); } catch (Exception) { return false; }
        };
#if PROVA
        internal static Func<int> Finto = () => 0; static void Launch() { if (Finto() == Elevated.Cancelled) throw new System.ComponentModel.Win32Exception(Elevated.Cancelled); } // nelle prove non si apre mai
#else
        static void Launch() { using (Process.Start(new ProcessStartInfo(Tool) { UseShellExecute = true, ErrorDialog = Elevated.Owner != IntPtr.Zero, ErrorDialogParentHandle = Elevated.Owner })) { } }
#endif
        internal const string Link = "memoria:windows";
        public static void Open()
        {
            try { Launch(); } catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode == Elevated.Cancelled) throw new Friendly("Hai annullato la conferma di Windows: la prova non si è aperta."); throw new Friendly("Windows non ha aperto la sua prova. Cercala tu: premi Start e scrivi “diagnostica memoria”."); }
            Store.SetPref(Key, DateTime.UtcNow.Ticks.ToString(In)); Store.Log("Aperta la prova della memoria di Windows");
        }
        internal static Func<string, string, int, List<Event1>> Read = Logs.Read; // le prove mettono eventi finti
        // L'ultimo risultato scritto da Windows, anche se la prova non l'ha aperta OkCapo. null = nessuno. ended = solo le prove arrivate in fondo: una annullata dopo non cancella gli errori trovati prima.
        public static Event1 Latest(int days, bool ended = false) { return Read("System", "*[System[Provider[@Name='Microsoft-Windows-MemoryDiagnostics-Results'] and (EventID=1101 or EventID=1102" + (ended ? "" : " or EventID=1103 or EventID=1104") + " or EventID=1201 or EventID=1202) and " + Logs.Days(days) + "]]", 1).FirstOrDefault(); }
        internal static bool Wrong(Event1 e) { return e != null && (e.Id == 1102 || e.Id == 1202); }
        internal const string Then = "Se nel BIOS è acceso XMP, DOCP o EXPO, rimettilo su “Disabled” e rifai la prova. Se gli errori restano, un banco è quasi di sicuro guasto: a PC spento e staccato dalla corrente provane uno alla volta, poi guarda la garanzia.";
        // Il risultato della prova aperta da OkCapo, una volta sola. null = non c'e ancora niente da dire.
        public static string[] Back()
        {
            long t; string s = Store.Pref(Key, ""); if (s.Length == 0) return null; if (!long.TryParse(s, out t) || t <= 0 || t > DateTime.MaxValue.Ticks) { Store.SetPref(Key, null); return null; } var from = new DateTime(t, DateTimeKind.Utc).ToLocalTime(); if (from > DateTime.Now.AddMinutes(5) || from < DateTime.Now.AddDays(-14)) { Store.SetPref(Key, null); return null; }
            Event1 e; try { e = Latest(15); } catch (Exception x) { Store.Log("Risultato della prova di Windows non letto: " + x.Message); return null; } if (e == null || e.When < from) return null; Store.SetPref(Key, null); Store.Log("Prova della memoria di Windows: " + e.Id);
            if (Wrong(e)) { Bios.Tested("errori"); return new[] { "Windows ha trovato errori nella memoria", "Non usare il PC per cose importanti finché non è sistemato. " + Then }; }
            if (e.Id == 1103) return new[] { "La prova di Windows è stata annullata", "Quindi non dice niente sulla memoria. Se il PC continua a bloccarsi, rifalla e lasciala finire." }; if (e.Id == 1104) return new[] { "La prova di Windows non è riuscita a finire", "Quindi non dice niente sulla memoria. Puoi rifarla quando vuoi." };
            return new[] { "La prova di Windows non ha trovato errori", "È un buon segno, ma nessuna prova trova tutto: se il PC si blocca ancora, la memoria resta fra i sospetti." };
        }
    }

    public static partial class Scanner
    {
        internal static IEnumerable<Finding> HardwareErrors(Pc pc)
        {
            const string D = "d MMMM yyyy"; string fit = pc.Laptop ? " Aggiorna il suo driver. Se continua, fallo controllare." : " A PC spento e staccato dalla corrente guarda che sia tutto infilato bene, e aggiorna il suo driver. Se continua, fallo controllare."; // in un portatile non c'e niente da infilare
            int n = 0; string year = Logs.Days(90), month = Logs.Days(30); var test = WindowsTest.Latest(90, true);
            // Se la stessa cosa la dice gia la voce della velocita, qui non toglie altri punti: il guaio e uno solo.
            if (WindowsTest.Wrong(test)) { n++; string day = Raised.The(test.When, D); yield return Bad(Bios.Bad() != null && Bios.BadAt(Bios.Speed()) ? 2 : 12, "La prova di Windows ha trovato errori nella memoria", char.ToUpper(day[0], It) + day.Substring(1) + ". " + WindowsTest.Then + " Se l'hai già sistemata rifai la prova di Windows: se va bene, questo avviso sparisce.").Go(WindowsTest.Link, "Rifai la prova"); }
            Func<List<Event1>, int, string> many = (l, max) => (l.Count >= max ? "almeno " : "") + N(l.Count, "volta", "volte"); Func<List<Event1>, string> last = l => (l.Count == 1 ? ", " : ", l'ultima ") + Raised.The(l.Max(e => e.When), D); var raised = Blame();
            var bad = Whea.CoreGrave(year, 100); if (bad.Count > 0) { n++; yield return Bad(10, "Il processore o la memoria hanno dato errori gravi", "È successo " + many(bad, 100) + " in tre mesi" + last(bad) + "." + raised + " Se hai aumentato le velocità nel BIOS, rimettile normali. Altrimenti fai controllare il PC."); }
            bad = Whea.Ask(Whea.Slot, Whea.Grave, year, 100); if (bad.Count > 0) { n++; string who = Whea.Piece(bad); yield return Bad(6, "Il collegamento di un pezzo ha dato errori gravi", "È successo " + many(bad, 100) + " in tre mesi" + last(bad) + "." + (who.Length > 0 ? " Il pezzo è " + who + "." : " Windows non dice quale pezzo.") + " Di solito la memoria non c'entra." + fit); }
            bad = Whea.Ask(Whea.Vague, Whea.Grave, year, 100); if (bad.Count > 0) { n++; yield return Bad(8, "Un componente ha dato errori gravi", "È successo " + many(bad, 100) + " in tre mesi" + last(bad) + ". Windows non dice quale pezzo è stato: se si ripete, fai controllare il PC."); }
            var small = Whea.CoreSmall(month, 200); if (small.Count > 10) { n++; yield return Advice(3, "Il processore o la memoria correggono spesso piccoli errori", "È successo " + many(small, 200) + " nell'ultimo mese. Il PC li ripara da solo, ma può essere il segno di una velocità troppo alta nel BIOS." + raised).Go(Bios.TestLink, "Prova la memoria"); }
            small = Whea.Ask(Whea.Slot, Whea.Small, month, 200); if (small.Count > 10) { n++; string who = Whea.Piece(small); yield return Info("Il collegamento di un pezzo corregge spesso piccoli errori", "È successo " + many(small, 200) + " nell'ultimo mese." + (who.Length > 0 ? " Il pezzo è " + who + "." : "") + " Il PC li corregge da solo, e se tutto va bene non serve fare niente. Se lo schermo diventa nero o i giochi si bloccano, " + (pc.Laptop ? "fallo controllare." : "a PC spento guarda che sia tutto infilato bene.")); }
            small = Whea.Ask(Whea.Vague, Whea.Small, month, 200); if (small.Count > 10) { n++; yield return Info("Un componente corregge spesso piccoli errori", "È successo " + many(small, 200) + " nell'ultimo mese. Windows non dice quale pezzo. Se il PC va bene non serve fare niente."); }
            if (n == 0) yield return Ok("Nessun errore dai componenti", "Processore, memoria e scheda madre non segnalano guasti. Quasi tutte le memorie, però, non sanno segnalare i loro errori: per quelle c'è “Prova la memoria”." + Memory1("System", 90));
        }
        // La frase sulla memoria appena accelerata, pronta da attaccare. Vuota se non c'entra o non si legge.
        static string Blame() { try { var b = Raised.Look(); return b == null ? "" : " " + b.Text; } catch (Exception) { return ""; } }

        // Sigla sconosciuta: non si giudica. Ma se la memoria va alla velocita di partenza, il numero sulla scatola dice se c'e da sbloccare.
        internal static Finding BoxSays(Pc pc, List<Stick> s, int now)
        {
            int said = s.All(x => x.Said > 0) ? s.Min(x => x.Said) : 0, start = Stick.Start(now, s[0].Kind), real = start > 0 ? start : now;
            if (said > 0 && real >= said * 0.97) { string t = Bios.LastTest(); return Ok("La memoria va alla sua velocità", "La sigla dice " + said + " e lavora a " + real + "." + (t == null ? "" : " " + t)).Go(Bios.TestLink, "Provala"); }
            if (pc.Laptop || !pc.KindSure || pc.AllInOne || pc.Virtual || start == 0 && said == 0) return Info("Memoria a " + now, "La velocità scritta sulla confezione non si capisce da Windows, quindi non la giudico.");
            string part = Regex.Replace(s[0].Part ?? "", @"[^A-Za-z0-9 ./\-]", "").Trim(); bool five = s[0].Kind == 34; if (part.Length < 5 || part.Length > 40) part = "";
            var f = Info("Guarda il numero sulla scatola della memoria", (said > 0 ? "La sigla dice " + said + " e lavora a " + real + ". Può essere il massimo di questo PC, oppure un'opzione spenta." : "Lavora a " + real + ".") + " Se sulla scatola il numero è più alto, si sblocca gratis dal BIOS, il menu che si apre prima di Windows. Se è uguale, sei già a posto." + (s.Count > 2 ? " Con quattro banchi una velocità più bassa può essere normale." : "") + (!five && real >= 2666 && (pc.Cpu ?? "").IndexOf("Intel", StringComparison.Ordinal) >= 0 ? " Con alcune schede madri per Intel questo è già il massimo." : ""))
                .How(new[] { "Guarda il numero sulla scatola o sull'adesivo dei banchi: è scritto vicino a DDR" + (five ? "5, per esempio 6000." : "4, per esempio 3200 o 3600.") + (part.Length > 0 ? " Se non lo trovi, cerca su internet la sigla " + part + "." : "") + " Se non è più alto di " + real + " fermati qui: sei già a posto." }.Concat(Bios.Steps()).ToArray());
            return Safety.Uefi ? f.Go(Bios.Link, "Riavvia nel BIOS") : f;
        }
        // Una velocita che questo PC non ha retto, e adesso la memoria va piu piano: va bene cosi. null = non e questo il caso.
        internal static Finding Tamed(string kit, int now, int promised)
        {
            var bad = Bios.Bad(); int at = bad != null ? bad.Mhz : Raised.Doubted; if (at <= 0 || now >= at * 0.96 || promised > 0 && promised < at * 0.98) return null;
            return Info("La memoria va più piano, ed è meglio così", kit + " A " + at + (bad == null ? " il PC si era fermato più volte" : bad.Froze ? " il PC si era fermato durante la prova" : " la prova aveva trovato errori") + ". Se vuoi riprovare, nel BIOS scegli una velocità un po' più bassa di quella.").Go(Bios.TestLink, "Provala");
        }
        // La prova e andata male proprio a questa velocita. low = va gia alla velocita di partenza: non c'e niente da abbassare. laptop = non si apre, e nel BIOS la voce di solito non c'e.
        internal static Finding Shaky(Bios.Fail b, bool low, bool laptop = false)
        {
            string day = Raised.The(b.When, "d MMMM") + ", a " + b.Mhz + ", "; day = char.ToUpper(day[0], It) + day.Substring(1); var f = b.Froze ? Advice(4, "Il PC si è fermato mentre provavo la memoria", day + "il PC si è fermato durante la prova. Può essere la memoria, ma anche la corrente.") : Bad(10, "La memoria ha dato errori", day + "la prova ha trovato errori. Finché ci sono, i giochi possono chiudersi da soli e i file rovinarsi.");
            f.How(laptop ? new[] { "Rifai la prova con pochi programmi aperti e il caricatore attaccato.", "Se succede ancora, portalo a controllare: in molti portatili la memoria non si può togliere. Guarda prima la garanzia." } : low ? new[] { "Rifai la prova con pochi programmi aperti.", "Se succede ancora, spegni il PC, staccalo dalla corrente, togli i banchi e rimettili bene fino al clic. Se non l'hai mai fatto, fatti aiutare.", "Prova un banco alla volta: quello che dà errori è guasto. Guarda la garanzia." } : Bios.Lower()); return low || laptop ? f.Go(Bios.TestLink, "Rifai la prova") : Safety.Uefi ? f.Go(Bios.Link, "Riavvia nel BIOS") : f;
        }
    }

    public partial class MainUi
    {
        // All'apertura, dopo il giro nel BIOS: un blocco durante la prova, il risultato di quella di Windows, e se da quando la memoria corre il PC si ferma.
        async Task AfterMemory()
        {
            if (asking != null) return; await Task.Run(() => { try { Trying.Look(true); } catch (Exception e) { Plain(e); } });
            string fell = await Task.Run(() => Trying.Take()); if (asking != null) return;
            if (fell.StartsWith(Crash.Button, StringComparison.Ordinal))
            {
                if (!await Ask("Il PC si era bloccato durante la prova?", "Mentre provavo la memoria il PC è stato spento con il pulsante. Se l'hai fatto perché era tutto fermo, può essere la memoria.", "Sì, era bloccato", false, "No, l'ho spento io")) return; await Task.Run(() => Trying.Froze(fell));
            }
            if (fell.Length > 0)
            {
                var b = Bios.Bad(); bool other = false; if (await Ask("Il PC si è fermato durante la prova", TellBad(() => other = true, "Mentre provavo la memoria" + (b != null && b.Froze ? " a " + b.Mhz : "") + " il PC si è fermato di colpo. Può essere la memoria, ma anche la corrente. Se avevi acceso XMP, DOCP o EXPO, rimetti la voce su “Disabled” nel BIOS e rifai la prova."), Safety.Uefi ? "Riavvia nel BIOS" : "Come si fa", false, "Chiudi")) await OpenBios(); else if (other) await OpenWindowsTest(); return;
            }
            var w = await Task.Run(() => WindowsTest.Back()); if (w != null && asking == null) { await Ask(w[0], w[1], "Ho capito", false, null); return; }
            var had = Raised.Blamed; await Task.Run(() => { try { Raised.Look(); } catch (Exception e) { Plain(e); } }); if (had == null && Raised.Blamed != null && Here == "gioca" && asking == null) Go("gioca");
        }
        // Il testo di una prova andata male, con sotto la strada in piu: la prova di Windows.
        UIElement TellBad(Action other, string text)
        {
            var p = new StackPanel(); p.Children.Add(T(text, 14.5, "Muted", false)); if (!WindowsTest.Can()) return p;
            var b = Btn("Fai anche la prova di Windows", "Ghost", () => { other(); Answer(false); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = Gap(0, 16, 0, 0); p.Children.Add(b); return p;
        }
        async Task OpenWindowsTest()
        {
            if (asking != null) return; bool? locked = null; bool can = await Task.Run(() => { locked = Bios.Encrypted(); return WindowsTest.Can(); }); if (asking != null) return; if (!can) { Say("Su questo PC la prova di Windows non è adatta.", null); return; }
            if (!await Ask("Apro la prova della memoria di Windows?", "Gira prima di Windows, così guarda anche la memoria che adesso è occupata. Può durare a lungo e intanto il PC non si può usare. Salva quello che hai aperto: nella finestra di Windows scegli tu se riavviare subito o al prossimo avvio. Windows chiede una conferma: se non sei amministratore serve la password di chi lo è." + (locked == false ? "" : (locked == true ? " Il disco è protetto:" : " Se il disco è protetto con BitLocker,") + " tieni a portata la chiave di ripristino.") + " Quando riapri OkCapo ti dico com'è andata.", "Apri la prova", false)) return;
            try { await Task.Run(() => WindowsTest.Open()); Say("Fatto: scegli nella finestra di Windows quando riavviare.", true); } catch (Exception e) { Say(Plain(e), false); }
        }
        // In cima a Gioca, solo se il PC si ferma da quando la memoria va piu veloce.
        Todo RamTodo()
        {
            var b = Raised.Blamed; if (b == null) return null; string title = "Il PC si è fermato " + b.Times + " volte da quando la memoria corre di più";
            return new Todo { Title = title, Info = b.Text + " Prova la memoria, o rimetti la voce di prima nel BIOS.", Button = "Cosa fare", Go = async () => { try { await RamHelp(title, b); } catch (Exception e) { Plain(e); } } };
        }
        async Task RamHelp(string title, Raised.Blame b)
        {
            int go = 0; var p = new StackPanel(); string day = Raised.From(b.From.When); p.Children.Add(T("D" + day.Substring(1) + " va a " + b.From.After + ", prima andava a " + b.From.Before + ". Nel mese prima Windows non ha segnato altri blocchi. Può essere la memoria, ma anche un driver o la corrente. Comincia dalla prova: se trova errori, o se il PC si ferma ancora, nel BIOS rimetti XMP, DOCP o EXPO su “Disabled”.", 14.5, "Muted", false));
            Action<string, int> add = (t, n) => { var x = Btn(t, "Ghost", () => { go = n; Answer(false); }); x.HorizontalAlignment = HorizontalAlignment.Left; x.Margin = Gap(0, n == 1 ? 16 : 8, 0, 0); p.Children.Add(x); }; add("Riavvia nel BIOS", 1); add("Non è la memoria, non dirmelo più", 2);
            if (await Ask(title, p, "Prova la memoria", false, "Dopo")) await TestMemory(); else if (go == 1) await OpenBios(); else if (go == 2) { await Task.Run(() => Raised.Forget()); if (Here == "gioca") Go("gioca"); }
        }
    }
}
