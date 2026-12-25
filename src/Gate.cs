// OkCapo - il cancello: chi frena davvero il gioco, e se ha senso chiedere di piu alla scheda video.
// Qui si legge soltanto: niente in questo file cambia potenza, velocita, ventole o impostazioni della scheda.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    public static partial class Gpu
    {
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetCount_v2(out uint n);
        [DllImport("nvml.dll", CharSet = CharSet.Ansi), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetName(IntPtr h, StringBuilder name, uint size);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetPowerManagementLimit(IntPtr h, out uint mw);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr h, out uint mw);
        [StructLayout(LayoutKind.Sequential)] struct Push { public uint Version; public int Type, State, Now, Min, Max; }
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetClockOffsets(IntPtr h, ref Push p);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetGpcClkVfOffset(IntPtr h, out int mhz);

        public static volatile int Held = -1; // 1 = qualcosa da fuori, di solito l'alimentatore, ha detto alla scheda di rallentare
        // I motivi scritti da NVIDIA in nvml.h. 0x4 e il limite di corrente della scheda, 0x80 e un freno che arriva da fuori: sono due cose diverse e non vanno mischiate.
        internal static void Reasons(ulong r, out int hot, out int tight, out int held) { hot = (r & 0x60) != 0 ? 1 : 0; tight = (r & 0x4) != 0 ? 1 : 0; held = (r & 0x80) != 0 ? 1 : 0; }

        // La scheda e come di fabbrica? 1 = l'ha gia regolata qualcuno (app NVIDIA, Afterburner), 0 = e di fabbrica, -1 = non si sa.
        public static int Tuned()
        {
            lock (once)
            {
                Ready(); if (way != 1) return -1; uint now, born; long limit = 0, normal = 0; int? core = null, memory = null;
                try { if (nvmlDeviceGetPowerManagementLimit(card, out now) == 0 && nvmlDeviceGetPowerManagementDefaultLimit(card, out born) == 0) { limit = now; normal = born; } } catch (EntryPointNotFoundException) { }
                try { core = Offset(0); memory = Offset(2); } catch (EntryPointNotFoundException) { } // i driver vecchi non hanno questa domanda
                if (core == null) try { int old; if (nvmlDeviceGetGpcClkVfOffset(card, out old) == 0) core = old; } catch (EntryPointNotFoundException) { }
                return Touched(limit, normal, core, memory, Gate.Desk());
            }
        }
        static int? Offset(int type) { var p = new Push { Version = 24 | 1 << 24, Type = type }; return nvmlDeviceGetClockOffsets(card, ref p) == 0 ? p.Now : (int?)null; }
        // Limiti in milliwatt, 0 = non si leggono. "Di fabbrica" si dice solo se la spinta del nucleo si e letta davvero.
        // Sui portatili il limite di corrente lo sposta di continuo il PC stesso, per dividerla con il processore: li non vuol dire che l'ha regolata qualcuno.
        internal static int Touched(long limit, long normal, int? core, int? memory, bool desk = true)
        {
            if (desk && limit > 0 && normal > 0 && Math.Abs(limit - normal) > 1000 || core.HasValue && core.Value != 0 || memory.HasValue && memory.Value != 0) return 1; return core.HasValue ? 0 : -1;
        }

        // ---- piu schede nello stesso PC
        static string Bare(string s) { return Regex.Replace((s ?? "").ToUpperInvariant(), @"NVIDIA|GEFORCE|\(R\)|\(TM\)|\s+", ""); }
        internal static bool SameCard(string a, string b) { a = Bare(a); return a.Length > 0 && a == Bare(b); }
        // La scheda NVIDIA con quel nome; senza nome, quella con piu memoria. Zero = non c'e.
        static IntPtr Choose(string name)
        {
            uint n; var best = IntPtr.Zero; ulong size = 0; if (nvmlDeviceGetCount_v2(out n) != 0) return best;
            for (uint i = 0; i < n && i < 16; i++)
            {
                IntPtr h; if (nvmlDeviceGetHandleByIndex_v2(i, out h) != 0) continue; if (name != null) { var b = new StringBuilder(96); if (nvmlDeviceGetName(h, b, 96) != 0 || !SameCard(b.ToString(), name)) continue; }
                Mem m; ulong s = nvmlDeviceGetMemoryInfo(h, out m) == 0 ? m.Total : 0; if (best == IntPtr.Zero || s > size) { best = h; size = s; }
            }
            return best;
        }
        static List<Chip> chips; static DateTime chipsAt; static long aside; internal static void Anew() { aside = 0; } // partita nuova: non vale la risposta di quella prima
        // Se il gioco lo disegna un'altra scheda, dice quale. 0 = e quella che si guarda di solito, o ce n'e una sola.
        // Serve sui PC con due schede: quella sbagliata starebbe ferma, e si darebbe la colpa al processore.
        internal static long Aside(int pid)
        {
            try
            {
                if (chips == null || Math.Abs((DateTime.UtcNow - chipsAt).TotalMinutes) > 5) { chips = Chips(); chipsAt = DateTime.UtcNow; if (!chips.Any(x => x.Luid == aside)) aside = 0; } if (chips.Count < 2) return 0;
                long id = Draws(Counters.Engines(), new[] { pid }); var c = id == 0 ? null : chips.FirstOrDefault(x => x.Luid == id); if (c == null) return aside; // adesso non disegna: vale l'ultima risposta
                lock (once) { Ready(); if (way == 1) { var h = Choose(c.Name); if (h != IntPtr.Zero) card = h; return aside = h != IntPtr.Zero ? 0 : id; } var m = Biggest(); return aside = m != null && m.Luid == id ? 0 : id; }
            }
            catch (Exception) { return 0; }
        }
        // Il lavoro di una scheda sola, dai contatori di Windows.
        internal static int Share(IEnumerable<KeyValuePair<string, double>> engines, long luid)
        {
            string name = "luid_0x" + ((uint)(luid >> 32)).ToString("X8", CultureInfo.InvariantCulture) + "_0x" + ((uint)luid).ToString("X8", CultureInfo.InvariantCulture) + "_";
            return (int)Math.Min(100, engines.Where(e => e.Key.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0).GroupBy(e => Regex.Match(e.Key, @"phys_\d+_eng_\d+").Value).Select(g => g.Sum(e => e.Value)).DefaultIfEmpty(0).Max());
        }
        internal static Load Only(long luid) { try { var h = Heats().FirstOrDefault(x => x.Luid == luid); return new Load { Percent = Share(Counters.Engines(), luid), Temp = h == null ? 0 : (int)Math.Round(h.Temp) }; } catch (Exception) { return null; } }
    }

    // Uno sguardo alla scheda video mentre si gioca. -1 = non si sa.
    public class Sight
    {
        public int Percent, Temp, Full = -1, Hot = -1, Tight = -1, Held = -1; public bool Aside;
        internal static Func<Sight> Read = Real; // le prove ne mettono uno finto
        static Sight Real()
        {
            long other = Gpu.Aside(Hush.Front()); var g = other != 0 ? Gpu.Only(other) : Gpu.Now(); if (g == null) return null; var s = new Sight { Percent = g.Percent, Temp = g.Temp, Aside = other != 0 };
            if (!s.Aside) { Gpu.Strain(out s.Full, out s.Hot); s.Tight = Gpu.Tight; s.Held = Gpu.Held; } return s;
        }
    }

    // Quello che si e visto della scheda video in una partita, accanto alla misura degli FPS. I numeri sono "per quanto tempo, su cento".
    public class Gate
    {
        static readonly CultureInfo In = CultureInfo.InvariantCulture;
        public int Power = -1, Held = -1, Hot = -1, Moved = -1, Heat; public bool Aside;
        static string Stamp(DateTime d) { return d.ToString("yyyyMMddHHmmss", In); }
        public static void Keep(FpsResult x, Brake b)
        {
            try { if (x == null || b == null) return; var g = b.Seen; Store.SetPref("cancello|" + x.Game, string.Join("\t", new[] { Stamp(x.When), g.Power.ToString(In), g.Held.ToString(In), g.Hot.ToString(In), g.Moved.ToString(In), g.Heat.ToString(In), g.Aside ? "si" : "no" })); } catch (Exception e) { Store.Log("Scheda video, non annotata: " + e.Message); }
        }
        // Il guardiano sa solo che una partita e stata misurata: l'ultima salvata e quella.
        public static void Keep(string game) { try { Keep(Matches.All().LastOrDefault(m => m.Game == game), Brake.Latest); } catch (Exception e) { Store.Log("Scheda video, non annotata: " + e.Message); } }
        // null = di questa partita non si e annotato niente, per esempio perche e di prima della 4.8.
        public static Gate Of(FpsResult x)
        {
            if (x == null) return null; var p = Store.Pref("cancello|" + x.Game, "").Split('\t'); int a, b, c, d, e; if (p.Length != 7 || p[0] != Stamp(x.When) || !int.TryParse(p[1], out a) || !int.TryParse(p[2], out b) || !int.TryParse(p[3], out c) || !int.TryParse(p[4], out d) || !int.TryParse(p[5], out e)) return null;
            return new Gate { Power = a, Held = b, Hot = c, Moved = d, Heat = e, Aside = p[6] == "si" };
        }

        internal static string Share(int n) { return (n == 1 || n == 8 || n == 11 || n >= 80 && n < 90 ? "l'" : "il ") + n + "%"; }
        // Una frase in piu dopo il consiglio: perche si ferma li, o perche spingere la scheda non serve. Vuota = niente da aggiungere.
        public static string Why(string state, Gate g)
        {
            if (state == "processore") return " Chiedere di più alla scheda video qui non darebbe FPS, solo calore."; if (state == "limite") return " La scheda video ha ancora margine."; if (state != "scheda" || g == null) return "";
            if (g.Moved == 1) return " È già regolata da un altro programma, come l'app NVIDIA o Afterburner: la lascio com'è."; return g.Power >= 50 && g.Held <= 0 && g.Hot < 10 ? " Per " + Share(g.Power) + " della partita era ferma al suo limite di corrente: quando lavora al massimo è normale." : "";
        }

        // ---- il consiglio: la regolazione automatica del produttore
        // NVIDIA la prevede solo per le GeForce RTX. Le schede dei portatili restano fuori: li comandano il calore e chi ha fatto il PC.
        static bool Rtx(string card) { return Regex.IsMatch(card ?? "", @"GeForce\s+RTX\s*\d{4}", RegexOptions.IgnoreCase) && !Regex.IsMatch(card, "Laptop|Max-Q|Mobile", RegexOptions.IgnoreCase); }
        // Con AMD solo le Radeon RX vere: non quelle dentro al processore, ne quelle fatte per i portatili.
        static bool Amd(string card) { return Regex.IsMatch(card ?? "", @"Radeon\s*(\(TM\)\s*)?RX\s", RegexOptions.IgnoreCase) && !Regex.IsMatch(card, @"Graphics\s*$|\d{4}[MS]\b", RegexOptions.IgnoreCase); }
        // Solo se in una partita vera frenava lei, senza altri guai, fresca, senza freni da fuori, mai regolata da altri e mai bloccata. Se manca una risposta si tace.
        internal static bool May(FpsResult x, Gate g, string card, bool desk, int hangs)
        {
            if (x == null || g == null || !desk || hangs != 0 || x.State != "scheda" || x.Seconds < 300 || !string.IsNullOrEmpty(x.Trouble) || g.Aside || g.Moved == 1 || g.Held > 0 || g.Hot >= 10 || g.Heat <= 0 || g.Heat >= Brake.Warm) return false;
            return Rtx(card) ? g.Power >= 0 : Amd(card);
        }
        // Le prove mettono una scheda, un PC e dei registri finti.
        internal static string Named; internal static Func<bool> Desk = () => System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus == System.Windows.Forms.BatteryChargeStatus.NoSystemBattery; internal static Func<int> Hangs = () => Scanner.VideoDays(null, 90).Count;
        internal const string Done = "regolazione-fatta"; // la scheda per cui la persona ha detto "gia fatto"
        // Lontano dalla finestra: l'ultima domanda legge i registri di Windows.
        public static bool Worth(FpsResult x, Gate g, string card) { try { return Store.Pref(Done, "") != card && May(x, g, card, Desk(), 0) && May(x, g, card, true, Hangs()); } catch (Exception) { return false; } }

        public class Tip { public string Info, Why, Link, LinkText; public string[] Steps; }
        internal static Func<string> App = () => { string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe"); return File.Exists(p) ? p : null; };
        // Il primo passo viene prima di accendere: due programmi sulla stessa scheda si danno fastidio. Nella pagella le differenze sotto il 7% non si dicono: allora non si promettono.
        const string Alone = "Se usi già MSI Afterburner o un programma simile, fermati qui: la scheda la deve regolare un programma solo.", After = "Poi gioca come sempre: nella pagella confronto gli FPS con le ultime volte. Se la differenza è piccola, lì trovi scritto “Come le ultime volte”.";
        // La fa il produttore, non OkCapo: nessuna promessa di FPS e niente garanzia, perche NVIDIA nella sua pagina non ne parla.
        public static Tip For(string card)
        {
            if (Rtx(card))
            {
                string app = App(); return new Tip { Info = "In questo gioco lavora al massimo. NVIDIA ha una regolazione automatica che prova la tua scheda da sola e, se può, la porta un po' più su. La fa la sua app: io non posso accenderla.", Why = "È la strada ufficiale di NVIDIA per le schede RTX. Quanto si guadagna cambia da scheda a scheda.", Link = app ?? "https://www.nvidia.com/it-it/software/nvidia-app/", LinkText = app != null ? "Apri l'app NVIDIA" : "Apri la pagina NVIDIA", Steps = new[] {
                    Alone, (app != null ? "Apri l'app NVIDIA" : "Installa l'app NVIDIA dalla pagina ufficiale e aprila") + ", poi vai in Sistema e in Prestazioni.", "Accendi la regolazione automatica e lascia fermo il PC per 10-20 minuti: niente giochi e niente video mentre prova.", After, "Se un gioco si chiude da solo o lo schermo diventa nero, spegnila dallo stesso punto." } };
            }
            if (Amd(card)) return new Tip { Info = "In questo gioco lavora al massimo. AMD ha una regolazione automatica dentro AMD Software. La fa il suo programma: io non posso accenderla.", Why = "È la strada ufficiale di AMD. Quanto si guadagna cambia da scheda a scheda.", Link = "https://www.amd.com/en/products/software/adrenalin.html", LinkText = "Apri la pagina AMD", Steps = new[] {
                    Alone, "Apri AMD Software, poi Prestazioni, poi la parte di regolazione (“Tuning”). Se non la trovi, la tua scheda non la prevede.", "Prova prima “Undervolt GPU”: scalda meno e di solito tiene meglio la velocità.", After, "Se un gioco si chiude da solo o lo schermo diventa nero, torna a “Default”." } };
            return null;
        }
    }
}
