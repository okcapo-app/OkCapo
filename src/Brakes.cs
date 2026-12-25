// OkCapo - i freni che non si vedono: piano energetico, driver con guasti noti, scheda video spenta, trucchi lasciati da altri.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // I limiti del processore scritti nel piano energetico attivo. Conta solo la parte "attaccato alla corrente".
    // Le voci sono quelle pubblicate da Microsoft: learn.microsoft.com/windows-hardware/customize/power-settings
    public static class PlanBrake
    {
        public const string Id = "processore-libero", UsbId = "usb-sveglio"; const string UsbGroup = "2a737441-1930-4402-8d77-b2bebba308a3", UsbItem = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226"; // il riposo delle prese USB
        const string Group = "54533251-82be-4824-96c1-47b60b740d00", Boost = "be337238-0d82-4146-a960-4f3749d470c7", Idle = "5d76a2ca-e8c0-402f-a133-2158492d58ad";
        static readonly string[] Top = { "bc5038f7-23e0-4960-96da-33abaf5935ec", "bc5038f7-23e0-4960-96da-33abaf5935ed" }, Cap = { "75b0ae3f-bce0-45a7-8c89-c9611c25e100", "75b0ae3f-bce0-45a7-8c89-c9611c25e101" }; // la seconda e per i processori con due tipi di nuclei
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid plan, ref Guid group, ref Guid item, out uint v);
        [DllImport("powrprof.dll")] static extern uint PowerReadACDefaultIndex(IntPtr root, ref Guid kind, ref Guid group, ref Guid item, out uint v);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid plan, ref Guid group, ref Guid item, uint v);
        // Le prove ne mettono di finti: il piano vero non si tocca.
        public static Func<string, string, int> Read = (plan, item) => { Guid p = new Guid(plan), g = new Guid(item == UsbItem ? UsbGroup : Group), i = new Guid(item); uint v; return PowerReadACValueIndex(IntPtr.Zero, ref p, ref g, ref i, out v) == 0 && v <= int.MaxValue ? (int)v : -1; };
        public static Action<string, string, int> Write = (plan, item, n) =>
        {
            Guid p = new Guid(plan), g = new Guid(item == UsbItem ? UsbGroup : Group), i = new Guid(item); uint rc = PowerWriteACValueIndex(IntPtr.Zero, ref p, ref g, ref i, (uint)n);
            if (rc != 0) throw new Friendly("Windows non mi lascia cambiare il piano energetico (codice " + rc + ")."); if (Native.ActivePlan() == plan) Native.SetPlan(plan);
        };
        static int Factory(string item) { Guid p = new Guid(Catalog.Balanced), g = new Guid(Group), i = new Guid(item); uint v; return PowerReadACDefaultIndex(IntPtr.Zero, ref p, ref g, ref i, out v) == 0 && v > 0 && v <= 6 ? (int)v : 2; }
        static bool Held(string item, int v) { return v >= 0 && (Top.Contains(item) ? v < 100 : Cap.Contains(item) ? v > 0 : item == Boost ? v == 0 : v == 1); }
        static Slot[] Of(string p) { return new[] { One(p, "massimo", Top[0], 100), One(p, "massimo-2", Top[1], 100), One(p, "accelerazione", Boost, Factory(Boost)), One(p, "tetto", Cap[0], 0), One(p, "tetto-2", Cap[1], 0), One(p, "riposo", Idle, 0) }; }
        // Gli altri piani gia toccati restano nell'elenco solo per poterli rimettere com'erano: accendendo non si toccano. Un piano che non esiste piu si dimentica.
        static IEnumerable<Slot> Others(string plan, string mine, Func<string, Slot[]> make)
        {
            var kept = Store.All().Where(k => k.Id == mine && k.Slot.IndexOf('@') > 0 && !k.Slot.EndsWith("@" + plan, StringComparison.Ordinal)).ToList(); if (kept.Count == 0 || Read(plan, Boost) < 0 && Read(plan, Top[0]) < 0) return new Slot[0];
            Guid g; Func<Kept, string> of = k => k.Slot.Substring(k.Slot.IndexOf('@') + 1); var gone = kept.Where(k => !Guid.TryParse(of(k), out g) || Read(of(k), Top[0]) < 0 && Read(of(k), Boost) < 0).ToList(); if (gone.Count > 0) Store.Update(new Kept[0], gone);
            return kept.Except(gone).Select(of).Distinct().SelectMany(p => make(p)).Select(s => { var k = Store.Find(mine, s.Id); var cur = s.Get(); s.Off = k != null && Values.Same(k.Ours, cur) ? k.Orig : cur; s.Is = v => true; return s; }).ToList();
        }
        // Il valore porta con se il suo piano: se poi se ne usa un altro, l'annullo torna comunque su quello giusto.
        static bool Split(object v, out string plan, out int n) { var x = (v as string ?? "").Split('|'); plan = x[0]; n = -1; Guid g; return x.Length == 2 && Guid.TryParse(x[0], out g) && int.TryParse(x[1], NumberStyles.None, CultureInfo.InvariantCulture, out n); }
        static Slot One(string plan, string name, string item, int good)
        {
            return new Slot
            {
                Id = name + "@" + plan, On = plan + "|" + good.ToString(CultureInfo.InvariantCulture), Off = plan + "|" + good.ToString(CultureInfo.InvariantCulture),
                Get = () => { int v = Read(plan, item); return v < 0 ? null : plan + "|" + v.ToString(CultureInfo.InvariantCulture); },
                Put = v => { string p; int n; if (v == null) return; if (!Split(v, out p, out n)) throw new Friendly("Il valore di prima del piano energetico non si legge."); Write(p, item, n); },
                Is = v => { string p; int n; return v == null || Split(v, out p, out n) && !Held(item, n); }
            };
        }
        public static Mod AsMod()
        {
            string plan = Native.ActivePlan();
            return new Mod
            {
                Id = Id, Group = "Prestazioni", Title = "Processore senza freni nel piano energetico", Info = "Toglie i limiti messi al processore quando il PC è attaccato alla corrente. A batteria non cambia niente.", Beware = "Se li hai messi tu per scaldare meno o fare meno rumore, lasciali.",
                Slots = Of(plan).Concat(Others(plan, Id, Of)).ToArray()
            };
        }
        // Le prese USB a riposo: di fabbrica Windows le addormenta quando non lavorano, anche con la corrente attaccata.
        static Slot[] Usb(string p) { var s = One(p, "usb", UsbItem, 0); s.Off = p + "|1"; return new[] { s }; }
        public static bool UsbKnown { get { try { return Read(Native.ActivePlan(), UsbItem) >= 0; } catch (Friendly) { return false; } } }
        public static Slot[] UsbSlots() { string plan; try { plan = Native.ActivePlan(); } catch (Friendly) { plan = Catalog.Balanced; } return Usb(plan).Concat(Others(plan, UsbId, Usb)).ToArray(); }
        // Cosa c'e di frenato, a parole. null = niente.
        public static string Why()
        {
            string plan; try { plan = Native.ActivePlan(); } catch (Friendly) { return null; } return Say(i => Read(plan, i));
        }
        internal static string Say(Func<string, int> at)
        {
            var l = new List<string>(); int top = Top.Select(at).Where(v => v >= 0).DefaultIfEmpty(100).Min(), cap = Cap.Select(at).Where(v => v > 0).DefaultIfEmpty(0).Min();
            if (at(Boost) == 0) l.Add("l'accelerazione è spenta"); if (top < 100) l.Add("il massimo è fermo al " + top + "%" + (top == 99 ? ", che su molti processori spegne l'accelerazione" : "")); if (cap > 0) l.Add("c'è un tetto di " + cap + " MHz"); if (at(Idle) == 1) l.Add("non lo si lascia mai riposare, e scalda di più");
            return l.Count == 0 ? null : string.Join("; ", l.ToArray());
        }
    }

    // Guasti dei driver scritti dai produttori nelle loro note. Ogni riga ha una fonte e una scadenza: dopo, non si dice piu.
    public static class Faults
    {
        class Row { public string Vendor, Cards, From, Fixed, Text; public bool Ten; public DateTime Until; public int Build, Patch; }
        static readonly Row[] Rows =
        {
            // NVIDIA, note del 621.40: "Excessive writes to file nvlog.nvlgstg may occur in background" [7116722]
            new Row { Vendor = "NVIDIA", From = "621.14", Fixed = "621.40", Text = "può scrivere di continuo sul disco, anche a PC fermo, e consumarlo", Until = new DateTime(2027, 12, 31) },
            // NVIDIA 581.94 per KB5066835: meno FPS in alcuni giochi su Windows 11 24H2 e 25H2
            new Row { Vendor = "NVIDIA", From = "560.00", Fixed = "581.94", Build = 26100, Patch = 6899, Text = "con questa versione di Windows può far perdere molti FPS in alcuni giochi", Until = new DateTime(2027, 6, 30) },
            // AMD, note del 26.11.2
            new Row { Vendor = "AMD", Cards = @"RX\s*(5[3-7]|6[3-9])\d\d", From = "25.1", Fixed = "26.11.2", Ten = true, Text = "può scrivere troppo sul disco quando il PC è fermo", Until = new DateTime(2027, 12, 31) },
            // AMD, note del 26.12.1: "A kernel memory leak may be observed while repeatedly launching and closing applications"
            new Row { Vendor = "AMD", Cards = @"RX\s*(5[3-7]|6[3-9]|7[4-9]|90)\d\d", From = "26.1", Fixed = "26.12.1", Text = "può lasciare occupata un po' di memoria ogni volta che apri e chiudi un programma: se il PC rallenta dopo tante ore, riavvialo", Until = new DateTime(2027, 12, 31) }
        };
        static int[] Parts(string v) { return Regex.Matches(v ?? "", @"\d+").Cast<Match>().Select(m => { int x; return int.TryParse(m.Value, out x) ? x : 0; }).Take(4).ToArray(); }
        internal static int Compare(string a, string b) { int[] x = Parts(a), y = Parts(b); for (int i = 0; i < 4; i++) { int c = (i < x.Length ? x[i] : 0).CompareTo(i < y.Length ? y[i] : 0); if (c != 0) return c; } return 0; }
        // Titolo e spiegazione, oppure null.
        internal static string[] For(string vendor, string card, string driver, bool win11, int build, int patch, DateTime today)
        {
            if (!Regex.IsMatch(driver ?? "", vendor == "NVIDIA" ? @"^\d{3}\.\d\d$" : @"^\d\d\.\d{1,2}(\.\d+)?")) return null; // un numero scritto in un altro modo non si confronta
            foreach (var r in Rows) if (r.Vendor == vendor && today <= r.Until && (r.Cards == null || Regex.IsMatch(card ?? "", r.Cards, RegexOptions.IgnoreCase)) && (!r.Ten || !win11) && (r.Build == 0 || build > r.Build || build == r.Build && patch >= r.Patch) && Compare(driver, r.From) >= 0 && Compare(driver, r.Fixed) < 0)
                return new[] { "Il tuo driver video ha un problema conosciuto", "Hai il " + driver + ": " + r.Text + ". Lo scrive chi fa il driver, che l'ha corretto nel " + r.Fixed + ". " + (r.Text.Contains("disco") ? "Conviene cambiarlo anche se i giochi vanno bene: passa" : "Se con il tuo i giochi vanno male, passa") + " a quello o a uno più recente dalla pagina ufficiale." };
            return null;
        }
    }

    // La scheda video potente che Windows conosce ma non usa: spenta da qualcuno, oppure tolta dalla modalita Eco dei portatili.
    public static class Asleep
    {
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out uint len, string filter, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, char[] buf, uint len, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint dn, string id, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint dn, uint flags);
        internal static readonly Regex Strong = new Regex(@"GeForce|Quadro|\bRTX\b|Radeon\s*(\(TM\)\s*)?RX(?!\s+Vega\s+(3|6|8|10|11)\b)|Intel\(R\) Arc\(TM\)\s+(Pro\s+)?(A\d{2,3}M?|B[5-9]\d{1,2})\s+Graphics", RegexOptions.IgnoreCase);
        // off = c'e ma e disattivata; gone = Windows se la ricorda, ma adesso non e collegata.
        public static void Look(out string off, out string gone)
        {
            off = gone = null; const string display = "{4d36e968-e325-11ce-bfc1-08002be10318}"; uint len; if (CM_Get_Device_ID_List_SizeW(out len, display, 0x200) != 0) return; var b = new char[len]; if (CM_Get_Device_ID_ListW(display, b, len, 0x200) != 0) return;
            foreach (var id in new string(b).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)))
            {
                string name = Convert.ToString(Reg.Get("HKLM", @"SYSTEM\CurrentControlSet\Enum\" + id, "DeviceDesc")); name = name.Substring(name.LastIndexOf(';') + 1).Trim(); if (!Strong.IsMatch(name)) continue;
                uint dn, st, pr; if (CM_Locate_DevNodeW(out dn, id, 0) != 0) { gone = name; continue; } if (CM_Get_DevNode_Status(out st, out pr, dn, 0) == 0 && (st & 0x400) != 0 && pr == 22) off = name;
            }
        }
    }

    // Opzioni di avvio cambiate da guide e programmi "miracolosi". Si dicono e basta: i comandi di avvio OkCapo non li tocca mai.
    public static class Tricks
    {
        // options = quello che Windows ha letto partendo. Torna titolo, spiegazione, e se si sistema da msconfig.
        internal static List<string[]> Find(string options)
        {
            var l = new List<string[]>(); string o = " " + (options ?? "").ToUpperInvariant() + " "; Func<string, bool> has = x => Regex.IsMatch(o, @"[\s/]" + x + @"\b(?!\s*=\s*(NO|OFF|FALSE|0)\b)");
            if (has("NUMPROC")) l.Add(new[] { "All'avvio c'è un numero fisso di processori", "È una voce consigliata da certe guide. Messa al massimo non serve a niente, messa più bassa toglie prestazioni: in tutti e due i casi conviene toglierla.", "si" });
            if (has("TRUNCATEMEMORY") || has("REMOVEMEMORY") || has("BURNMEMORY")) l.Add(new[] { "All'avvio c'è un limite alla memoria", "È una voce consigliata da certe guide. Se il limite è più basso della memoria che hai perdi prestazioni, altrimenti non serve a niente: conviene toglierlo.", "si" });
            if (has("USEPLATFORMCLOCK")) l.Add(new[] { "Un vecchio trucco sull'orologio di Windows è acceso", "Lo mettono certe guide per “abbassare il ritardo”. Sui PC di oggi di solito fa il contrario e può dare scatti. Se l'ha messo un programma, annullalo da lì.", "" });
            return l;
        }
        public static string Options { get { return Convert.ToString(Reg.Get("HKLM", @"SYSTEM\CurrentControlSet\Control", "SystemStartOptions")); } }
    }

    // La memoria di riserva di Windows: solo rimetterla automatica, mai spegnerla o darle una misura.
    public static class Reserve
    {
        public const string Id = "memoria-di-riserva"; const string Key = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
        static readonly string[] Auto = { @"?:\pagefile.sys" }; static readonly Regex Row = new Regex(@"^[A-Za-z?]:\\pagefile\.sys( \d{1,7} \d{1,7})?$", RegexOptions.IgnoreCase);
        internal static bool Valid(object v) { var x = v as string[]; return v == null || x != null && x.Length <= 26 && x.All(r => r.Length == 0 || Row.IsMatch(r)); }
        public static Mod AsMod()
        {
            var s = Slot.Reg("HKLM", Key, "PagingFiles", Auto, Auto, false); s.Allowed = Valid;
            return new Mod { Id = Id, Group = "Prestazioni", Title = "Memoria di riserva gestita da Windows", Info = "Rimette la misura automatica, com'è di fabbrica. Vale dal prossimo riavvio.", Reboot = true, Slots = new[] { s } };
        }
    }

    public static partial class Scanner
    {
        static Finding PlanHeld(Pc pc)
        {
            string why = PlanBrake.Why(); if (why == null) return Ok("Piano energetico del processore", "Nessun limite nascosto quando il PC è attaccato alla corrente.");
            return Advice(5, "Il piano energetico tiene a freno il processore", "Attaccato alla corrente " + why + ". Se l'hai voluto tu per scaldare meno, lascialo così.").Do(PlanBrake.Id, "Togli il freno");
        }
        static IEnumerable<Finding> Oddities(Pc pc)
        {
            var l = Tricks.Find(Tricks.Options); var rest = Leftovers(pc.Managed); if (l.Count + rest.Count == 0) { yield return Ok("Trucchi lasciati da altri", "Non ho trovato quelli che conosco, né all'avvio né tra i valori di Windows."); yield break; } foreach (var x in rest) yield return x;
            foreach (var x in l) if (x[2] == "si") yield return Advice(x[0].Contains("processori") ? 0 : 2, x[0], x[1]).How("Premi Start, scrivi “msconfig” e aprilo.", "Scheda Opzioni di avvio, poi Opzioni avanzate.", "Togli la spunta da “Numero di processori” e da “Quantità massima di memoria”, premi OK e riavvia."); else yield return Info(x[0], x[1]);
        }
        static Finding Hidden(Pc pc) { string off, gone; Asleep.Look(out off, out gone); return HiddenSays(off, gone, pc.Laptop, pc.Cards.Count > 0 && pc.Cards.All(c => c.Integrated || c.Basic), Juice.State); }
        internal static Finding HiddenSays(string off, string gone, bool laptop, bool weakOnly, int juice)
        {
            const string t = "Scheda video spenta"; if (off != null) return Advice(8, "La scheda video potente è disattivata", off + " c'è, ma Windows non la usa: i giochi vanno su quella integrata.").How("Fai clic destro su Start e apri Gestione dispositivi.", "Apri Schede video, clic destro su " + off + ", poi Abilita dispositivo.", "Se l'avevi spenta tu perché dava problemi, lasciala così e chiedi aiuto a chi ti segue il PC.");
            if (!laptop || !weakOnly || gone == null) return Ok(t, "Nessuna scheda video risulta spenta."); if (juice == 1) return Info("La scheda video potente adesso è spenta", "Sei a batteria: molti portatili lo fanno da soli. Attacca la corrente e rifai il controllo.");
            return Advice(6, "La scheda video potente adesso non si vede", "Windows si ricorda di " + gone + ", ma ora c'è solo quella integrata. Di solito è accesa la modalità “Eco” o “Solo integrata”.").How("Tieni a portata il PIN di Windows e la chiave di BitLocker: dopo il cambio il PC può chiederli.", Juice.Mode(Juice.Maker), "Nello stesso programma, alla voce della scheda video, togli “Eco” e scegli “Standard” o “Ottimizzata”, poi riavvia.");
        }
    }
}
