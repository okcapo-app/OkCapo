// OkCapo - mouse, tastiera e giochi fermi dentro il controllo. Si legge l'elenco dei dispositivi di Windows: ai dispositivi non si manda niente.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace OkCapoApp
{
    public class Gear
    {
        public string Kind = "", Name = "", Maker = "", Vid = "", Pid = "", Road = ""; // Kind: mouse, tastiera. Road: usb, senza fili, bluetooth, interno
        public int Most; // quante volte al secondo puo parlare al massimo con questa presa; 0 = non si sa
        public string Title { get { return Maker.Length > 0 && Name.IndexOf(Maker, StringComparison.OrdinalIgnoreCase) < 0 ? (Maker + " " + Name).Trim() : Name; } }

        // Una voce dell'elenco di Windows, con i pezzi a cui e attaccata (dal piu vicino al piu lontano) e i nomi che dicono di avere.
        public class Raw { public string Kind, Id; public List<string> Up = new List<string>(), Names = new List<string>(); }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out uint len, string filter, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, char[] buf, uint len, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint dn, string id, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint up, uint dn, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_IDW(uint dn, StringBuilder b, uint len, uint flags);
        [StructLayout(LayoutKind.Sequential)] struct PropKey { public Guid Set; public uint Id; }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint dn, ref PropKey key, out uint type, byte[] buf, ref uint size, uint flags);
        static readonly PropKey BusName = new PropKey { Set = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), Id = 4 }, Friendly_ = new PropKey { Set = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 };
        static string Prop(uint dn, PropKey k)
        {
            uint type, n = 1024; var b = new byte[n]; if (CM_Get_DevNode_PropertyW(dn, ref k, out type, b, ref n, 0) != 0 || type != 18 || n < 2) return ""; // 18 = testo
            return Encoding.Unicode.GetString(b, 0, (int)n).Split('\0')[0].Trim();
        }
        static IEnumerable<Raw> Of(string kind, string family)
        {
            uint len; if (CM_Get_Device_ID_List_SizeW(out len, family, 0x300) != 0 || len < 2) yield break; var b = new char[len]; if (CM_Get_Device_ID_ListW(family, b, len, 0x300) != 0) yield break; // 0x300 = solo questa famiglia, solo cio che e attaccato adesso
            foreach (var id in new string(b).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                uint dn, up; if (CM_Locate_DevNodeW(out dn, id, 0) != 0) continue; var r = new Raw { Kind = kind, Id = id };
                for (int i = 0; i < 12 && CM_Get_Parent(out up, dn, 0) == 0; i++) { var t = new StringBuilder(260); if (CM_Get_Device_IDW(up, t, 260, 0) != 0) break; r.Up.Add(t.ToString()); string n = Prop(up, BusName); if (n.Length == 0) n = Prop(up, Friendly_); r.Names.Add(n); dn = up; }
                yield return r;
            }
        }
        public static Func<List<Raw>> Look = () => Of("mouse", "{4d36e96f-e325-11ce-bfc1-08002be10318}").Concat(Of("tastiera", "{4d36e96b-e325-11ce-bfc1-08002be10318}")).ToList();

        // Chi li fa: il numero e quello assegnato a ogni marca per le prese USB. Il programma e la pagina sono quelli ufficiali.
        public class Brand { public string Vid, Name, App, Find, Page; public bool Taps; }
        public static readonly Brand[] Brands =
        {
            new Brand { Vid = "046D", Name = "Logitech", App = "G HUB", Find = "Logitech G HUB", Page = "https://www.logitechg.com/it-it/software/ghub", Taps = true },
            new Brand { Vid = "1532", Name = "Razer", App = "Razer Synapse", Find = "Razer Synapse", Page = "https://www.razer.com/synapse-4", Taps = true },
            new Brand { Vid = "1B1C", Name = "Corsair", App = "iCUE", Find = "iCUE", Page = "https://www.corsair.com/it/it/s/icue", Taps = true },
            new Brand { Vid = "1038", Name = "SteelSeries", App = "SteelSeries GG", Find = "SteelSeries GG", Page = "https://steelseries.com/gg", Taps = true },
            new Brand { Vid = "0B05", Name = "ASUS", App = "Armoury Crate", Find = "Armoury Crate", Page = "https://rog.asus.com/content/armoury-crate/", Taps = true },
            new Brand { Vid = "31E3", Name = "Wooting", App = "Wootility", Find = "Wootility", Page = "https://wootility.io/", Taps = true },
            new Brand { Vid = "3434", Name = "Keychron", App = "Keychron Launcher", Find = "Keychron", Page = "https://launcher.keychron.com/", Taps = true },
            new Brand { Vid = "0951", Name = "HyperX" }, new Brand { Vid = "1E7D", Name = "ROCCAT" }, new Brand { Vid = "2516", Name = "Cooler Master" }, new Brand { Vid = "09DA", Name = "A4Tech" },
            new Brand { Vid = "045E", Name = "Microsoft" }, new Brand { Vid = "413C", Name = "Dell" }, new Brand { Vid = "17EF", Name = "Lenovo" }, new Brand { Vid = "361D", Name = "Finalmouse" }, new Brand { Vid = "05AC", Name = "Apple" }
        };
        public Brand Mark { get { return Brands.FirstOrDefault(b => b.Vid == Vid); } }
        static readonly Regex Usb = new Regex(@"^USB\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})(?!&MI_)", RegexOptions.IgnoreCase), Air = new Regex(@"^BTH(ENUM|LEDEVICE|LE)\\", RegexOptions.IgnoreCase), Piece = new Regex(@"&MI_([0-9A-F]{2})", RegexOptions.IgnoreCase), Part = new Regex(@"&COL([0-9A-F]{2})", RegexOptions.IgnoreCase);
        static readonly Regex Dull = new Regex(@"^\s*((USB|HID|Wireless|Composite|Compliant|Compatible|Optical|Gaming|Standard|Input|Dispositivo|di|composito|input|2\.4G(Hz)?|LIGHTSPEED|Receiver|Ricevitore|Device|Keyboard|Mouse|Tastiera)\s*)+$", RegexOptions.IgnoreCase), NoWire = new Regex(@"receiver|2\.4\s*G|wireless|dongle|lightspeed|hyperspeed|slipstream|senza fili", RegexOptions.IgnoreCase);
        static readonly Regex Board = new Regex(@"^(PCI|ACPI)\\", RegexOptions.IgnoreCase);
        static int Hex(Regex r, string s) { var m = r.Match(s); return m.Success ? Convert.ToInt32(m.Groups[1].Value, 16) : 0; }

        // Dall'elenco grezzo ai dispositivi veri. I mouse da gioco si presentano anche come tastiera, e viceversa: vale il primo pezzo che dichiarano. Quelli finti, creati dai programmi, non contano.
        public static List<Gear> Sort(List<Raw> all)
        {
            var l = new List<Gear>(); var found = new Dictionary<string, List<Raw>>();
            foreach (var r in all)
            {
                var chain = new[] { r.Id }.Concat(r.Up).ToList(); // Quelli finti pendono da ROOT senza passare da un pezzo vero. Piu in su della scheda madre anche i veri finiscono li: per questo ci si ferma a PCI o ACPI.
                if (chain.TakeWhile(x => !Board.IsMatch(x)).Any(x => x.StartsWith(@"ROOT\", StringComparison.OrdinalIgnoreCase))) continue;
                string key = chain.FirstOrDefault(x => Usb.IsMatch(x)) ?? chain.FirstOrDefault(x => Air.IsMatch(x)) ?? (chain.Take(2).Any(x => x.StartsWith(@"ACPI\", StringComparison.OrdinalIgnoreCase)) ? "interno:" + r.Id : null); if (key == null) continue;
                List<Raw> g; if (!found.TryGetValue(key, out g)) found[key] = g = new List<Raw>(); g.Add(r);
            }
            foreach (var f in found)
            {
                var first = f.Value.OrderBy(r => Hex(Piece, r.Id)).ThenBy(r => Hex(Part, r.Id)).First(); var m = Usb.Match(f.Key); bool air = Air.IsMatch(f.Key), inside = f.Key.StartsWith("interno:", StringComparison.Ordinal);
                int at = first.Up.IndexOf(f.Key); string name = at >= 0 && at < first.Names.Count ? first.Names[at] : ""; var x = new Gear { Kind = first.Kind, Vid = m.Groups[1].Value.ToUpperInvariant(), Pid = m.Groups[2].Value.ToUpperInvariant(), Road = inside ? "interno" : air ? "bluetooth" : NoWire.IsMatch(name) ? "senza fili" : "usb" };
                if (air) { var v = Regex.Match(f.Key + " " + first.Id, @"VID&0[12]([0-9A-F]{4})", RegexOptions.IgnoreCase); if (v.Success) x.Vid = v.Groups[1].Value.ToUpperInvariant(); }
                var mark = x.Mark; x.Maker = mark == null ? "" : mark.Name; x.Name = Dull.IsMatch(name) ? "" : name; if (x.Title.Length == 0) x.Name = name.Length > 0 && !inside ? name : x.Kind == "mouse" ? (inside ? "Touchpad" : "Mouse") : "Tastiera"; l.Add(x);
                // Un ricevitore solo per tutti e due: se nessun altro fa il mouse (o la tastiera), lo fa lui.
                if (f.Value.Any(r => r.Kind != x.Kind)) l.Add(new Gear { Kind = x.Kind == "mouse" ? "tastiera" : "mouse", Name = x.Name, Maker = x.Maker, Vid = x.Vid, Pid = x.Pid, Road = x.Road, Most = -1 });
            }
            foreach (var kind in new[] { "mouse", "tastiera" }) { if (l.Any(x => x.Kind == kind && x.Most == 0)) l.RemoveAll(x => x.Kind == kind && x.Most < 0); if (l.Any(x => x.Kind == kind && x.Road != "interno")) l.RemoveAll(x => x.Kind == kind && x.Road == "interno"); }
            foreach (var x in l) x.Most = 0; return l;
        }

        // Ogni quanto la presa USB va a chiedere notizie al dispositivo. E un tetto: di piu non puo fare, di meno si.
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out uint n, ref Guid g, string id, uint f);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid g, string id, char[] b, uint n, uint f);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string p, uint access, uint share, IntPtr sec, uint make, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] i, int il, byte[] o, int ol, out int got, IntPtr v);
        internal static int PerSecond(int speed, int gap)
        {
            if (gap < 1) return 0; if (speed >= 2) return gap > 16 ? 0 : 8000 >> Math.Min(gap - 1, 12); int step = 1; while (step * 2 <= gap && step < 32) step *= 2; return 1000 / step; // Windows arrotonda sempre verso il piu veloce: 10 diventa 8
        }
        public static Func<Dictionary<string, int>> Ports = () =>
        {
            var d = new Dictionary<string, int>(); var g = new Guid("f18a0e88-c30c-11d0-8815-00a0c906bed8"); uint n; if (CM_Get_Device_Interface_List_SizeW(out n, ref g, null, 0) != 0 || n < 2) return d; var b = new char[n]; if (CM_Get_Device_Interface_ListW(ref g, null, b, n, 0) != 0) return d;
            foreach (var hub in new string(b).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries)) using (var h = CreateFileW(hub, 0x40000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid) continue;
                    for (int port = 1; port <= 32; port++)
                    {
                        var q = new byte[35 + 11 * 30]; q[0] = (byte)port; int got; if (!DeviceIoControl(h, 0x220448, q, q.Length, q, q.Length, out got, IntPtr.Zero)) break; if (got < 35 || BitConverter.ToInt32(q, 31) != 1 || q[24] != 0) continue; // 1 = collegato; gli hub no
                        int pipes = Math.Min(30, BitConverter.ToInt32(q, 27)), top = 0; for (int i = 0; i < pipes; i++) { int o = 35 + 11 * i; if ((q[o + 3] & 3) == 3 && (q[o + 2] & 128) != 0) top = Math.Max(top, PerSecond(q[23], q[o + 6])); }
                        string key = BitConverter.ToUInt16(q, 12).ToString("X4") + ":" + BitConverter.ToUInt16(q, 14).ToString("X4"); int had; d[key] = d.TryGetValue(key, out had) ? Math.Max(had, top) : top;
                    }
                }
            return d;
        };

        public static List<Gear> All()
        {
            var l = Sort(Look()); Dictionary<string, int> p; try { p = Ports(); } catch (Exception) { p = new Dictionary<string, int>(); } int hz;
            foreach (var x in l) { if (x.Road != "bluetooth" && p.TryGetValue(x.Vid + ":" + x.Pid, out hz)) x.Most = hz; if (x.Vid == "046D" && x.Name.Length == 0) x.Name = Model(x.Kind) ?? (x.Road == "senza fili" ? "senza fili" : x.Kind == "mouse" ? "mouse" : "tastiera"); } return l;
        }
        // Il ricevitore Logitech non dice quale modello ha davanti: lo sa G HUB. Dal suo file si prende solo il nome del modello, e solo se ce n'e uno.
        internal static string FromHub(string text, string kind)
        {
            string tail = kind == "mouse" ? "mouse" : "keyboard"; var l = Regex.Matches(text, "\"modelId\"\\s*:\\s*\"([a-z0-9_]{2,40}?)_" + tail + "(?:_ext\\d+)?\"").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList(); if (l.Count != 1) return null;
            return l[0] == "pro_x_wireless" ? "PRO X SUPERLIGHT" : l[0].Replace('_', ' ').ToUpperInvariant(); // G HUB chiama cosi il primo SUPERLIGHT
        }
        static string Model(string kind)
        {
            try { var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"LGHUB\settings.db"); if (!File.Exists(f) || new FileInfo(f).Length > 16 << 20) return null; using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(s, Encoding.GetEncoding(28591))) return FromHub(r.ReadToEnd(), kind); }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }

        // Il programma ufficiale c'e? Versione come la scrive lui, "" = c'e ma non la dice, null = non c'e.
        public static Func<Brand, string> Has = b =>
        {
            if (b == null || b.Find == null) return null;
            foreach (var root in new[] { new[] { "HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall" }, new[] { "HKLM", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" }, new[] { "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Uninstall" } })
                foreach (var k in Reg.SubKeys(root[0], root[1])) { string n = Convert.ToString(Reg.Get(root[0], root[1] + "\\" + k, "DisplayName")); if (n.IndexOf(b.Find, StringComparison.OrdinalIgnoreCase) >= 0) return Convert.ToString(Reg.Get(root[0], root[1] + "\\" + k, "DisplayVersion")); }
            return null;
        };
        // Chi pensa agli aggiornamenti. OkCapo non ne installa: se un aggiornamento del mouse si interrompe, il mouse puo non accendersi piu.
        public string Updates()
        {
            var b = Mark; if (b == null || b.App == null) return ""; string v = Has(b), what = Kind == "mouse" ? "del mouse" : "della tastiera";
            return v == null ? " Gli aggiornamenti " + what + " si fanno con " + b.App + ", il programma di " + b.Name + ": se va tutto bene non ti serve." : " Agli aggiornamenti " + what + " pensa " + b.App + ", che hai già" + (v.Length > 0 ? " (" + v + ")" : "") + ": aprilo ogni tanto.";
        }
        public string How { get { return Road == "bluetooth" ? "Collegato in Bluetooth." : Road == "interno" ? "È quello del portatile." : Road == "senza fili" ? "Senza fili, con il suo ricevitore." : "Collegato con il cavo USB o con un ricevitore."; } }
    }

    public static partial class Scanner
    {
        internal static Finding MouseSay(List<Gear> all, bool gamer, bool five, int saved)
        {
            var l = all.Where(x => x.Kind == "mouse").ToList(); if (l.Count == 0) return Unknown("Mouse", "Windows non mi dice quale mouse usi."); var m = l[0]; string more = l.Count > 1 ? " C'è anche: " + string.Join(", ", l.Skip(1).Take(3).Select(x => x.Title).ToArray()) + "." : "", up = m.Updates();
            if (m.Road == "interno") return Info("Usi il touchpad", gamer ? "Per giocare un mouse con il cavo o con il suo ricevitore cambia molto: anche uno semplice." : m.How);
            if (saved > 2300 && five) { var s = MouseMeter.Say(saved, true); return Advice(0, m.Title + ": " + s[0], s[1] + more).Go("pagina:ritardo", "Riprova"); }
            if (m.Road == "bluetooth" && gamer) return Advice(0, m.Title + " è in Bluetooth", "Il Bluetooth parla al PC meno spesso: di solito tra 100 e 133 volte al secondo, contro le 1000 di un cavo. Se il mouse ha un ricevitore o un cavo, usa quello per giocare." + up + more);
            bool known = saved > 0 && (m.Most == 0 || saved <= m.Most); int hz = known ? saved : m.Most;
            if (hz > 0 && hz < 900 && gamer && (known || m.Most <= 500)) return Advice(0, m.Title + (known ? " parla al PC " : " parla al PC al massimo ") + hz + " volte al secondo", "I mouse da gioco arrivano a 1000: i tuoi movimenti arrivano prima di circa " + Math.Max(0.5, 500.0 / hz - 0.5).ToString("0.0", It) + " millesimi. Se il tuo lo permette si cambia nel suo programma, alla voce “frequenza di polling”." + up + more).Go(m.Mark != null && m.Mark.Page != null ? m.Mark.Page : "pagina:ritardo", m.Mark != null && m.Mark.Page != null ? "Programma ufficiale" : "Provalo");
            return Ok(m.Title, m.How + (known ? " Parla al PC " + hz + " volte al secondo: va benissimo." : m.Most > 0 ? " Può parlare al PC fino a " + m.Most + " volte al secondo. Se vuoi sapere quante ne fa davvero, muovilo in fretta durante il prossimo controllo." : "") + up + more);
        }
        internal static Finding KeyboardSay(List<Gear> all, bool gamer, bool cs)
        {
            var l = all.Where(x => x.Kind == "tastiera").ToList(); if (l.Count == 0) return Unknown("Tastiera", "Windows non mi dice quale tastiera usi."); var k = l[0]; string up = k.Updates() + (l.Count > 1 ? " C'è anche: " + string.Join(", ", l.Skip(1).Take(3).Select(x => x.Title).ToArray()) + "." : "");
            string taps = cs && k.Mark != null && k.Mark.Taps ? " Se usi Snap Tap, o una funzione che gestisce da sola due tasti opposti, spegnila in Counter-Strike 2: Valve ti butta fuori dalla partita." : "";
            if (k.Road == "bluetooth" && gamer) return Advice(0, k.Title + " è in Bluetooth", "Per giocare è meglio il cavo o il suo ricevitore: in Bluetooth i tasti arrivano un po' dopo e ogni tanto si può staccare." + taps + up);
            return taps.Length > 0 ? Info(k.Title, k.How + taps + up) : Ok(k.Title, k.How + up);
        }
        static Finding MouseCheck(Pc pc) { if (pc.Remote) return Unknown("Mouse", "Stai usando il PC da lontano: da qui non si vede."); return MouseSay(Gear.All(), Profile.Gamer, pc.Games.Any(g => g.Id == "fivem"), MouseMeter.Learn()); }
        static Finding KeyboardCheck(Pc pc) { if (pc.Remote) return Unknown("Tastiera", "Stai usando il PC da lontano: da qui non si vede."); return KeyboardSay(Gear.All(), Profile.Gamer, pc.Games.Any(g => g.Id == "steam:730")); }

        // I giochi di Steam che non si aprono da piu di tre mesi. Degli altri negozi non si sa quando li hai aperti: non si dice niente. GTA V e Red Dead servono a FiveM e RedM anche se da soli non li apri mai.
        internal static List<Game> Still(IEnumerable<Game> all, DateTime now, bool five, bool red)
        {
            string edge = now.AddMonths(-3).ToString("yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture);
            return all.Where(g => g.Source == "Steam" && Regex.IsMatch(g.Id, @"^steam:\d+$") && g.Last != null && g.Last.Length == 12 && string.CompareOrdinal(g.Last, edge) < 0 && g.Size >= 1L << 30 && !(five && g.Title.StartsWith("Grand Theft Auto", StringComparison.OrdinalIgnoreCase)) && !(red && g.Title.StartsWith("Red Dead", StringComparison.OrdinalIgnoreCase))).OrderByDescending(g => g.Size).ToList();
        }
        static List<Game> Still(Pc pc) { bool red = false; try { red = Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RedM")); } catch (Exception) { } return Still(pc.Games, DateTime.Now, FiveM.Installed || pc.Games.Any(g => g.Id == "fivem"), red); }
        static string Since(Game g) { DateTime d; return DateTime.TryParseExact(g.Last, "yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? Day(d) : "tanto tempo fa"; }
        static Finding Resting(Pc pc)
        {
            var l = Still(pc); if (l.Count == 0) return Ok("Giochi che non usi", "Nessun gioco di Steam è fermo da più di tre mesi. Degli altri negozi non so quando li hai aperti."); long sum = l.Sum(g => g.Size);
            return Info(N(l.Count, "gioco fermo", "giochi fermi") + " da più di tre mesi: " + Gb(sum), string.Join(", ", l.Take(5).Select(g => g.Title + " (" + Gb(g.Size) + ")").ToArray()) + (l.Count > 5 ? " e altri" : "") + ". Se vuoi li togliamo insieme: scegli tu quali, poi Steam ti chiede conferma.");
        }
    }
}
