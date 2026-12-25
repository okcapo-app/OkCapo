using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace OkCapoApp
{
    public enum NetKind { Cable, Wifi, Vpn, Mobile, Line, Other }

    // Da dove passa adesso il traffico verso internet. Per saperlo non si manda niente a nessuno.
    public class NetLink
    {
        public uint Index; public NetKind Kind; public Guid Id; public string Name = ""; public long Bits; public IPAddress Gateway;
        public string KindName { get { switch (Kind) { case NetKind.Cable: return "Cavo di rete"; case NetKind.Wifi: return "Wi-Fi"; case NetKind.Vpn: return "VPN"; case NetKind.Mobile: return "Rete del telefono"; case NetKind.Line: return "Collegamento diretto alla linea"; } return "Scheda di rete virtuale"; } }
    }
    public class Series { public int Sent, Good; public double Average, Median, Jitter; public int Lost { get { return Sent - Good; } } }

    public static class Net
    {
        [DllImport("iphlpapi.dll")] static extern int GetBestInterfaceEx(byte[] address, out uint index);
        [DllImport("iphlpapi.dll")] static extern int GetIfEntry2(IntPtr row);
        static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

        internal static bool Best(string ip, out uint index)
        {
            var sa = new IPEndPoint(IPAddress.Parse(ip), 53).Serialize(); var b = new byte[sa.Size]; for (int i = 0; i < b.Length; i++) b[i] = sa[i]; return GetBestInterfaceEx(b, out index) == 0;
        }
        static T Row<T>(uint index, Func<IntPtr, T> read, T none)
        {
            var r = Marshal.AllocHGlobal(1352); try { for (int i = 0; i < 1352; i += 8) Marshal.WriteInt64(r, i, 0); Marshal.WriteInt32(r, 8, (int)index); return GetIfEntry2(r) == 0 ? read(r) : none; } finally { Marshal.FreeHGlobal(r); }
        }
        [DllImport("rasapi32.dll", CharSet = CharSet.Unicode)] static extern int RasEnumConnectionsW(IntPtr list, ref int bytes, out int count);
        // Con alcune linee e il PC a fare la chiamata (PPPoE): per Windows somiglia a una VPN ma non lo e.
        static bool DirectLine()
        {
            const int one = 1388, room = 16; int bytes = one * room, count; var p = Marshal.AllocHGlobal(bytes);
            try
            {
                for (int i = 0; i < bytes; i += 4) Marshal.WriteInt32(p, i, 0); Marshal.WriteInt32(p, one); if (RasEnumConnectionsW(p, ref bytes, out count) != 0) return false; bool line = false;
                for (int i = 0; i < Math.Min(count, room); i++) { string kind = Marshal.PtrToStringUni(IntPtr.Add(p, i * one + 526)) ?? ""; if (kind.Equals("vpn", StringComparison.OrdinalIgnoreCase)) return false; if (kind.Equals("PPPoE", StringComparison.OrdinalIgnoreCase)) line = true; }
                return line;
            }
            catch (DllNotFoundException) { return false; } finally { Marshal.FreeHGlobal(p); }
        }
        // Windows sa gia se internet funziona: si chiede a lui, senza mandare niente.
        public static bool Online() { try { dynamic m = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"))); return (bool)m.IsConnectedToInternet; } catch (Exception) { return false; } }
        public static NetLink Current()
        {
            uint i; bool six = false; if (!Best("1.1.1.1", out i)) { six = true; if (!Best("2606:4700:4700::1111", out i)) return null; }
            var n = Row(i, r =>
            {
                int type = Marshal.ReadInt32(r, 1128), tunnel = Marshal.ReadInt32(r, 1132), medium = Marshal.ReadInt32(r, 1140); bool hard = (Marshal.ReadByte(r, 1152) & 1) != 0; if (type == 24) return null; // solo questo PC: non e un collegamento
                var x = new NetLink { Index = i, Name = Marshal.PtrToStringUni(IntPtr.Add(r, 542)) ?? "", Bits = Marshal.ReadInt64(r, 1200) }; var g = new byte[16]; Marshal.Copy(IntPtr.Add(r, 12), g, 0, 16); x.Id = new Guid(g);
                if (type == 6 && Regex.IsMatch(x.Name, "Remote NDIS|RNDIS|Apple Mobile Device|UsbNcm", RegexOptions.IgnoreCase)) { x.Kind = NetKind.Mobile; return x; } // il telefono collegato col cavetto
                if (type == 23 && DirectLine()) { x.Kind = NetKind.Line; return x; }
                x.Kind = medium == 9 || type == 71 ? NetKind.Wifi : medium == 8 || type == 243 || type == 244 ? NetKind.Mobile : (medium == 14 || type == 6) && hard ? NetKind.Cable : type == 23 || type == 53 || type == 131 || tunnel != 0 ? NetKind.Vpn : NetKind.Other; return x;
            }, null);
            if (n == null) return null;
            foreach (var a in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    var p = a.GetIPProperties(); int at = six ? p.GetIPv6Properties().Index : p.GetIPv4Properties().Index; if (at != (int)i) continue;
                    var gw = p.GatewayAddresses.Select(x => x.Address).Where(x => !x.Equals(IPAddress.Any) && !x.Equals(IPAddress.IPv6Any)).ToList(); n.Gateway = gw.FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork) ?? gw.FirstOrDefault(); break;
                }
                catch (NetworkInformationException) { }
            }
            return n;
        }
        public static long BytesIn(uint index) { return Row(index, r => Marshal.ReadInt64(r, 1208) + Marshal.ReadInt64(r, 1280), 0L); }
        public static long BytesDown(uint index) { return Row(index, r => Marshal.ReadInt64(r, 1208), 0L); }
        public static long BytesOut(uint index) { return Row(index, r => Marshal.ReadInt64(r, 1280), 0L); }
        public static string Speed(long bits) { return bits >= 1000000000 ? (bits / 1e9).ToString("0.#", It) + " Gbps" : (bits / 1e6).ToString("0", It) + " Mbps"; }
        // La scheda sa fare almeno 1 Gbps? Lo dicono i valori che il suo driver accetta.
        public static bool CanGigabit(NetLink n)
        {
            try
            {
            foreach (var d in Wmi.Ask(@"\\.\root\StandardCimv2", "SELECT InstanceID,ValidRegistryValues FROM MSFT_NetAdapterAdvancedPropertySettingData WHERE RegistryKeyword='*SpeedDuplex'", 8))
                if (d.Str("InstanceID").IndexOf(n.Id.ToString(), StringComparison.OrdinalIgnoreCase) >= 0) { var v = d["ValidRegistryValues"] as string[]; return v != null && v.Any(x => x == "6" || x == "2500" || x == "5000" || x == "10000" || x == "7"); }
            }
            catch (Exception) { } // non si legge: non si accusa il cavo
            return false;
        }
        // C'e una presa di rete vera, senza cavo dentro?
        public static bool FreeCablePort()
        {
            try { return Wmi.Ask(@"\\.\root\StandardCimv2", "SELECT NdisPhysicalMedium,MediaConnectState,HardwareInterface FROM MSFT_NetAdapter", 8).Any(d => d.Num("NdisPhysicalMedium") == 14 && d.Num("MediaConnectState") == 2 && d.Str("HardwareInterface") == "True"); } catch (Exception) { return false; }
        }
        // Una serie di "ci sei?". La prima va a vuoto apposta: serve solo a svegliare il collegamento.
        public static Series Series(IPAddress to, int count, int gapMs, int ttl, CancellationToken token)
        {
            var good = new List<double>(); var s = new Series(); var data = new byte[32]; var o = to.AddressFamily == AddressFamily.InterNetwork ? new PingOptions(ttl, true) : null;
            using (var p = new Ping())
                for (int i = -1; i < count && !token.IsCancellationRequested; i++)
                {
                    var w = Stopwatch.StartNew(); bool ok = false; try { var r = o == null ? p.Send(to, 1000, data) : p.Send(to, 1000, data, o); ok = r.Status == IPStatus.Success || ttl < 128 && r.Status == IPStatus.TtlExpired; } catch (PingException) { }
                    double ms = w.Elapsed.TotalMilliseconds; if (i < 0) continue; s.Sent++; if (ok) { good.Add(ms); s.Good++; } if (s.Good == 0 && s.Sent >= 8) break; int rest = gapMs - (int)w.ElapsedMilliseconds; if (rest > 0) token.WaitHandle.WaitOne(rest);
                }
            if (good.Count > 0) { s.Average = good.Average(); var z = good.OrderBy(x => x).ToList(); s.Median = z[z.Count / 2]; double j = 0; for (int i = 1; i < good.Count; i++) j += Math.Abs(good[i] - good[i - 1]); s.Jitter = good.Count > 1 ? j / (good.Count - 1) : 0; }
            return s;
        }
        [DllImport("dnsapi.dll", CharSet = CharSet.Unicode)] static extern int DnsQuery_W(string name, ushort type, uint options, IntPtr extra, out IntPtr results, IntPtr reserved);
        [DllImport("dnsapi.dll")] static extern void DnsRecordListFree(IntPtr p, int freeType);
        // Quanto ci mette la rubrica dei nomi. -1 = non risponde.
        public static double Names()
        {
            var l = new List<double>(); foreach (var n in new[] { "www.wikipedia.org", "www.microsoft.com", "www.google.com" }) { IntPtr r; var w = Stopwatch.StartNew(); int rc = DnsQuery_W(n, 1, 8, IntPtr.Zero, out r, IntPtr.Zero); double ms = w.Elapsed.TotalMilliseconds; if (rc == 0) { DnsRecordListFree(r, 1); l.Add(ms); } }
            return l.Count == 0 ? -1 : l.OrderBy(x => x).ElementAt(l.Count / 2);
        }
        public static bool Home(IPAddress a)
        {
            if (a == null || a.AddressFamily != AddressFamily.InterNetwork) return false; var b = a.GetAddressBytes(); return b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] < 32 || b[0] == 192 && b[1] == 168;
        }
    }

    // Il Wi-Fi letto senza chiedere il permesso Posizione, senza nome della rete e senza password.
    public class WifiInfo
    {
        public int Dbm, Mhz, Channel, Standard, Links;
        // 2, 5, 6 GHz; 0 = non si sa.
        public int Band { get { return Mhz <= 0 ? 0 : Mhz < 2500 ? 2 : Mhz < 5925 ? 5 : 6; } }
        public string Strength { get { return Dbm >= -60 ? "ottimo" : Dbm >= -67 ? "buono" : Dbm >= -75 ? "debole" : "molto debole"; } }
        public string Say
        {
            get
            {
                string s = "Segnale " + Strength + " (" + Dbm + " dBm)"; if (Band > 0) s += ", rete a " + (Band == 2 ? "2,4" : Band.ToString(CultureInfo.InvariantCulture)) + " GHz"; if (Channel > 0) s += ", canale " + Channel;
                string std = Standard == 7 ? "Wi-Fi 4" : Standard == 8 ? "Wi-Fi 5" : Standard == 10 ? (Band == 6 ? "Wi-Fi 6E" : "Wi-Fi 6") : Standard == 11 ? "Wi-Fi 7" : null; return s + (std != null ? ", " + std : "") + ".";
            }
        }
        [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(uint v, IntPtr r, out uint nv, out IntPtr h);
        [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr h, IntPtr r);
        [DllImport("wlanapi.dll")] static extern uint WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr list);
        [DllImport("wlanapi.dll")] static extern uint WlanQueryInterface(IntPtr h, ref Guid g, uint op, IntPtr r, out uint size, out IntPtr data, IntPtr t);
        [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);

        // null = nessun Wi-Fi collegato, oppure Windows non lo fa leggere.
        public static WifiInfo Read() { var c = Net.Current(); return c == null || c.Kind != NetKind.Wifi ? null : Read(c.Id); }
        static WifiInfo Read(Guid active)
        {
            uint v; IntPtr h, l; try { if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return null; } catch (DllNotFoundException) { return null; }
            try
            {
                if (WlanEnumInterfaces(h, IntPtr.Zero, out l) != 0) return null;
                try
                {
                    int n = Marshal.ReadInt32(l);
                    for (int i = 0; i < n; i++)
                    {
                        var p = IntPtr.Add(l, 8 + i * 532); if (Marshal.ReadInt32(p, 528) != 1) continue; var b = new byte[16]; Marshal.Copy(p, b, 0, 16); var g = new Guid(b); if (g != active) continue; var w = new WifiInfo();
                        Ask(h, g, 19, (d, size) =>
                        {
                            if (size < 24) return; w.Standard = Marshal.ReadInt32(d, 0); int quality = Marshal.ReadInt32(d, 4); if (quality > 0 && quality <= 100) w.Dbm = quality / 2 - 100; int links = Marshal.ReadInt32(d, 20); w.Links = links; if (links < 1 || links > 8 || size < 24 + links * 272) return;
                            // Con piu collegamenti insieme (Wi-Fi 7) conta quello che si sente meglio.
                            int best = int.MinValue; for (int k = 0; k < links; k++) { var x = IntPtr.Add(d, 24 + k * 272); int f = Marshal.ReadInt32(x, 4), rssi = Marshal.ReadInt32(x, 12); if (f > 100000) f /= 1000; if (!(f >= 2400 && f <= 2500 || f >= 5150 && f <= 7125) || rssi >= 0 || rssi < -110 || rssi <= best) continue; best = rssi; w.Mhz = f; w.Dbm = rssi; }
                        });
                        if (w.Mhz > 0) w.Channel = w.Mhz == 2484 ? 14 : w.Band == 2 ? (w.Mhz - 2407) / 5 : w.Band == 5 ? (w.Mhz - 5000) / 5 : (w.Mhz - 5950) / 5;
                        else Ask(h, g, 8, (d, size) => { if (size >= 4) w.Channel = Marshal.ReadInt32(d); }); // dal solo canale la banda non si indovina: resta sconosciuta
                        if (w.Dbm == 0) Ask(h, g, 0x10000102, (d, size) => { if (size >= 4) { int r = Marshal.ReadInt32(d); if (r < 0 && r > -110) w.Dbm = r; } }); return w;
                    }
                }
                finally { WlanFreeMemory(l); }
            }
            finally { WlanCloseHandle(h, IntPtr.Zero); }
            return null;
        }
        static void Ask(IntPtr h, Guid g, uint op, Action<IntPtr, int> read) { uint size; IntPtr d; if (WlanQueryInterface(h, ref g, op, IntPtr.Zero, out size, out d, IntPtr.Zero) != 0) return; try { read(d, (int)size); } finally { WlanFreeMemory(d); } }
    }

    // La prova completa: dice se il problema e il PC, il Wi-Fi, il router o la linea.
    public class NetTest
    {
        public NetLink Now; public Series Router, Internet; public double Names; public bool Busy, Shaky, Online; public Level Level; public string Title, Detail; public string[] Steps;
        public static NetTest Run(CancellationToken token)
        {
            NetTest t; try { t = new NetTest { Now = Net.Current() }; } catch (NetworkInformationException) { throw new Friendly("Windows non mi fa leggere la rete."); } if (t.Now == null) { t.Level = Level.Problem; t.Title = "Il PC non è collegato a internet"; t.Detail = "Controlla il cavo o il Wi-Fi, poi riprova."; return t; }
            long bytes = Net.BytesIn(t.Now.Index); var clock = Stopwatch.StartNew(); var world = IPAddress.Parse("1.1.1.1"); var gw = t.Now.Gateway;
            var a = Task.Run(() => gw == null ? new Series() : Net.Series(gw, 60, 220, 128, token)); var b = Task.Run(() => Net.Series(world, 60, 220, 128, token)); var o = Task.Run(() => Net.Online()); var d = Task.Run(() => Net.Names());
            Task.WaitAll(new Task[] { a, b, o, d }, token); token.ThrowIfCancellationRequested(); t.Router = a.Result; t.Internet = b.Result; t.Online = o.Result; t.Names = d.Result;
            var end = Net.Current(); if (end == null || end.Index != t.Now.Index) throw new Friendly("Durante la prova il collegamento è cambiato. Rifalla tra un attimo.");
            // Un solo punto non basta per dare un giudizio cattivo: se va male si riprova con un altro.
            if (t.Internet.Good == 0 || Poor(t.Internet, 80, 30)) { var second = Net.Series(IPAddress.Parse("8.8.8.8"), 24, 200, 128, token); token.ThrowIfCancellationRequested(); if (t.Internet.Good == 0) { if (second.Good > 0) t.Internet = second; } else if (second.Good > 0 && !Poor(second, 80, 30)) t.Shaky = true; } // il secondo punto addolcisce il giudizio, ma i numeri misurati restano
            double mbps = (Net.BytesIn(t.Now.Index) - bytes) * 8 / 1e6 / clock.Elapsed.TotalSeconds; t.Busy = mbps > 8; t.Judge(); return t;
        }
        // Vero quando le misure verso quel punto non vanno bene per giocare.
        static bool Poor(Series s, double average, double jitter) { return s.Good > 0 && (s.Lost >= 2 || s.Average > average || s.Jitter > jitter); }
        public void Judge()
        {
            bool wifi = Now.Kind == NetKind.Wifi, seen = Router.Good > 0, bad = Internet.Good == 0 || Poor(Internet, 80, 30); string busy = Busy ? " Durante la prova questo PC stava scaricando: ferma i download e rifalla." : "";
            if (Now.Kind == NetKind.Vpn) { Level = Level.Info; Title = "Hai una VPN accesa"; Detail = "Il traffico fa un giro più lungo, quindi la prova non dice com'è la tua linea. Spegni la VPN, se puoi, e riprova."; return; }
            // Molti router rispondono male a questi segnali anche quando lavorano bene: contano solo se va male anche il resto.
            // Si accusa il tratto in casa solo se spiega quello che si vede verso internet.
            if (!Shaky && seen && bad && Poor(Router, wifi ? 20 : 6, wifi ? 12 : 5) && (Internet.Good == 0 ? Router.Good * 2 < Router.Sent : Internet.Lost - (double)Router.Lost * Internet.Sent / Router.Sent < 2 && Internet.Average - Router.Average <= 80 && Internet.Jitter - Router.Jitter <= 30))
            {
                Level = Level.Advice; Title = wifi ? "Il problema è tra il PC e il router: è il Wi-Fi" : "Il problema è tra il PC e il router"; Detail = "I ritardi nascono già prima di uscire di casa." + busy;
                Steps = wifi ? new[] { "Se puoi, collega il PC al router con un cavo: per giocare è la cosa che cambia di più.", "Altrimenti avvicina il PC o il router, e tieni il router in alto, lontano da TV, metallo e microonde.", "Se il router ha due reti, usa quella a 5 GHz quando sei vicino e quella a 2,4 GHz quando sei lontano.", "Spegni e riaccendi il router, aspetta due minuti e rifai la prova." } : new[] { "Stacca e riattacca bene il cavo da tutte e due le parti.", "Prova un altro cavo, Cat 5e o migliore, e un'altra presa del router.", "Spegni e riaccendi il router, aspetta due minuti e rifai la prova." }; return;
            }
            if (Internet.Good == 0) { Level = seen ? Level.Advice : Level.Info; bool up = Names >= 0 && Online; Title = up ? "Questa rete blocca la prova" : seen ? "Il router risponde, ma internet no" : "La prova non riceve risposte"; Detail = up ? "Internet funziona, ma qui non posso misurarla. Succede in scuole, hotel e con alcuni router: non è un guasto." : "Può essere un guasto della linea. Spegni e riaccendi il router; se non torna, chiama il tuo operatore. Se sei in hotel o a scuola apri il browser: forse prima devi accedere."; return; }
            if (!Shaky && !seen && Poor(Internet, 80, 30))
            {
                Level = Level.Advice; Title = "La rete è lenta o instabile"; string home = wifi ? "il Wi-Fi" : Now.Kind == NetKind.Mobile ? "il telefono" : "il collegamento in casa";
                Detail = (Now.Kind == NetKind.Line ? "Il PC è collegato direttamente alla linea, quindi non so dire se è il cavo o la linea." : (Now.Kind == NetKind.Mobile ? "Passi dal telefono" : "Il router non risponde alla prova") + ", quindi non so dire se è " + home + " o la linea.") + busy;
                Steps = new[] { wifi ? "Metti il PC vicino al router, o collegalo con un cavo, e rifai la prova: se migliora era il Wi-Fi." : Now.Kind == NetKind.Mobile ? "Sposta il telefono dove prende meglio, vicino a una finestra, e rifai la prova." : "Prova un altro cavo e un'altra presa, poi rifai la prova.", "Chiedi se qualcuno sta scaricando o guardando film, e rifai la prova quando ha finito.", Now.Kind == NetKind.Mobile ? "Se succede sempre, prova con un'altra rete." : "Spegni e riaccendi il router, o il modem, e aspetta due minuti." }; return;
            }
            if (!Shaky && Poor(Internet, 80, 30)) { Level = Level.Advice; Title = "Fino al router va bene: il ritardo nasce dopo"; Detail = "È la linea, oppure qualcuno in casa sta scaricando o guardando video. Se in casa hai due router, può essere anche il secondo." + busy; Steps = new[] { "Chiedi se qualcuno sta scaricando o guardando film, e rifai la prova quando ha finito.", "Rifai la prova a ore diverse: la sera le linee sono più cariche.", "Spegni e riaccendi il router.", "Se succede sempre, chiama il tuo operatore e racconta questi numeri." }; return; }
            if (Names < 0 || Names > 300) { Level = Level.Advice; Title = "La rete è veloce, ma i siti si aprono lenti"; Detail = Names < 0 ? "La rubrica che trova gli indirizzi dei siti (DNS) non risponde." : "La rubrica che trova gli indirizzi dei siti (DNS) è lenta. Nei giochi non cambia il ping."; Steps = new[] { "Spegni e riaccendi il router, aspetta due minuti e rifai la prova.", "Se resta così, chiedi al tuo operatore: di solito è un loro problema temporaneo." }; return; }
            if (Shaky || Internet.Average > 40 || Internet.Jitter > 15 || Internet.Lost == 1) { Level = Level.Info; Title = "La rete va, con qualche incertezza"; Detail = "Per giocare va bene quasi sempre. Rifai la prova la sera, quando la linea è più carica." + busy; return; }
            Level = Level.Ok; Title = "La tua rete va bene"; Detail = "Se un gioco va a scatti solo quando qualcuno in casa scarica, rifai la prova proprio in quel momento." + busy;
        }
    }

    public partial class MainUi
    {
        NetTest netTest; bool testing; CancellationTokenSource netStop;
        async void Network()
        {
            int v = visit; var p = NewPage("Rete e Wi-Fi", "Capisco se il problema è il PC, il Wi-Fi o la linea. La password del router non mi serve e non te la chiedo.");
            var top = Card(p, null); var place = new StackPanel(); top.Children.Add(place); Action draw = null; ProgressBar bar = null;
            draw = () =>
            {
                place.Children.Clear();
                if (testing) { Row(place, "Prova in corso…", "Di solito dura 15 secondi, di più se la rete ha problemi. Non scaricare niente nel frattempo.", Btn("Ferma", "Ghost", () => { if (netStop != null) netStop.Cancel(); })); bar = new ProgressBar { Style = S("Bar"), IsIndeterminate = false, Maximum = 14, Margin = Gap(0, 0, 0, 16) }; AutomationProperties.SetName(bar, "Avanzamento della prova"); place.Children.Add(bar); if (!Calm) bar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 14, TimeSpan.FromSeconds(14))); return; }
                if (netTest == null) { Row(place, "Com'è la tua rete adesso?", "Mando piccoli segnali al tuo router e a due punti su internet, di Cloudflare e Google, e cerco tre siti nella rubrica dei nomi. Come ogni sito vedono il tuo indirizzo internet, nient'altro. Pesa meno di una foto.", Btn("Prova la rete", "Primary", () => RunTest())); return; }
                var t = netTest; var look = Look[t.Level]; Row(place, Icon(look[0], 18, look[1]), t.Title, t.Detail, Side(t.Steps == null ? null : Btn("Cosa fare", "Primary", () => Steps(t.Title, null, t.Steps, null, null)), Btn("Riprova", "Ghost", () => RunTest())));
                if (t.Router == null) return; Func<Series, string> say = s => s.Good == 0 ? "non risponde al saluto" : (s.Average < 1 ? "meno di 1" : s.Average.ToString("0", It)) + " ms" + (s.Lost > 0 ? ", persi " + s.Lost + " su " + s.Sent : ", nessuno perso");
                Row(place, "Fino al router", t.Router.Good == 0 ? "Il router non risponde a questi segnali: è normale per molti modelli." : "Più è basso, meglio è. Con il cavo di solito è meno di 3. Se internet va bene, un numero alto qui non conta.", T(say(t.Router), 14, "Text", true)); Row(place, "Fino a internet", "È un punto vicino. Il ping che vedi nel gioco dipende anche da dove si trova il server.", T(say(t.Internet), 14, "Text", true));
                Row(place, "Stabilità", "Quanto cambia il ritardo da un momento all'altro. Sotto 15 è buona.", T(t.Internet.Good == 0 ? "non misurata" : t.Internet.Jitter.ToString("0", It) + " ms", 14, "Text", true));
            };
            netDraw = () => { if (v == visit) draw(); }; draw();

            var now = Card(p, "Il tuo collegamento"); Row(now, "Guardo…", null, null); var info = await Load(() => { var n = Net.Current(); return Tuple.Create(n, n != null && n.Kind == NetKind.Wifi ? WifiInfo.Read() : null, n != null && n.Kind == NetKind.Wifi && Net.FreeCablePort(), n != null && n.Kind == NetKind.Cable && n.Bits > 0 && n.Bits <= 100000000 && Net.CanGigabit(n)); });
            if (v != visit) return; now.Children.Clear(); var c = info.Item1; var w = info.Item2;
            if (c == null) { Row(now, "Nessun collegamento", "Adesso il PC non è collegato a internet.", Btn("Apri Rete", "Ghost", () => Launch("ms-settings:network"))); AirRow(now, v, null); }
            else
            {
                Row(now, c.KindName, c.Kind == NetKind.Vpn ? "Il traffico fa un giro più lungo. Per giocare prova a spegnerla, se non ti serve per lavoro." : c.Kind == NetKind.Line ? "Il PC si collega da solo alla linea, con nome e password." : c.Bits <= 0 ? "Windows non mi dice a che velocità va." : "Velocità tra il PC e il " + (c.Kind == NetKind.Mobile ? "telefono" : "router") + ": " + Net.Speed(c.Bits) + "." + (info.Item4 ? " È bassa per questa scheda: di solito è il cavo, provane uno Cat 5e o migliore." : ""), null);
                if (w != null) Row(now, "Segnale " + (w.Dbm == 0 ? "non leggibile" : w.Strength), w.Dbm == 0 ? "Windows non me lo fa leggere." : w.Say + (w.Band == 2 && w.Links < 2 ? " Se il router ha anche la rete a 5 GHz e sei vicino, è più veloce." : ""), Btn("Apri Wi-Fi", "Ghost", () => Launch("ms-settings:network-wifi")));
                AirRow(now, v, w); if (info.Item3) Row(now, "C'è anche la presa per il cavo", "Se riesci a tirare un cavo fino al router, i giochi online diventano più stabili di qualsiasi regolazione.", null);
            }
            var help = Card(p, "Migliorare il router"); bool open = c != null && c.Kind != NetKind.Vpn && Net.Home(c.Gateway);
            Row(help, "Guida al router, un passo alla volta", "Ti dico cosa guardare e cosa cambiare. La password la scrivi solo tu, nella pagina del router.", Btn("Apri la guida", "Ghost", () => Steps("Il router, un passo alla volta", "Falla solo sulla rete di casa tua. Prima di cambiare qualcosa fai una foto alla pagina: così puoi tornare indietro.", new[]
            {
                open ? "Si apre nel browser la pagina del tuo router, all'indirizzo " + c.Gateway + ". Nome e password di solito sono sull'etichetta sotto il router." : "Apri il browser e scrivi l'indirizzo che trovi sull'etichetta sotto il router. Lì di solito ci sono anche nome e password.", "Se il browser mostra un avviso di sicurezza, fermati: controlla che l'indirizzo sia quello " + (open ? "scritto qui sopra" : "dell'etichetta") + " e che tu sia sulla rete di casa tua.",
                "Cerca “Aggiornamento” o “Firmware”: se c'è una versione nuova, installala. Non spegnere il router finché non ha finito.", "Alla voce sicurezza del Wi-Fi scegli WPA2 e WPA3 insieme, oppure WPA2. Mai WEP e mai rete aperta.", "Per la rete a 2,4 GHz " + (airBest > 0 ? "metti il canale " + airBest + ": adesso è quello con meno vicini." : "lascia il canale automatico, oppure prova 1, 6 o 11.") + " Se c'è la larghezza del canale scegli 20 MHz: va un po' più piano ma si disturba meno.", "Se la password per entrare nel router è ancora quella di fabbrica, cambiala e scrivila su un foglio.", "Metti il router in alto e al centro della casa, lontano da TV, metallo e microonde."
            }, open ? "http://" + c.Gateway + "/" : null, "Apri la pagina del router")));
            FullRow(help, v, open ? c.Gateway.ToString() : null);
            Row(help, "Quanto è veloce la linea?", "Si apre il sito di Misura Internet, il progetto pubblico italiano. Usa molti dati: non farlo mentre qualcuno gioca o con il telefono come modem.", Btn("Apri il sito", "Ghost", () => Launch("https://misurainternet.it/misura-speedtest/")));
            var myths = Card(p, "Cose che non cambiano il ping"); Row(myths, "Cambiare DNS", "Può far aprire prima le pagine web, ma nella partita il ping resta uguale.", null); Row(myths, "I programmi “booster”", "Spesso peggiorano la rete. Se ne hai uno e la rete va male, prova a spegnerlo.", null);
        }
        // La linea piena: si riempie prima scaricando, poi mandando. Si puo fermare, e si ferma da sola se si cambia pagina o si apre un gioco.
        bool filling;
        void FullRow(Panel card, int v, string router)
        {
            Line full = null; Button go = null, stop = null, fix = null; CancellationTokenSource halt = null; const string about = "Scarico per finta fino a 100 MB da Cloudflare, poi ne mando al massimo 20 fatti a caso, mai i tuoi file. Intanto guardo quanto sale il ritardo: dura circa venti secondi. Non farlo con il telefono come modem, e non mentre giochi.";
            fix = Btn("Cosa fare", "Primary", () => Steps("Il ritardo sale con la linea piena", "Il rimedio vero è nel router: può tenere un po' di posto libero per il gioco. Io non lo tocco: ogni marca è diversa, e la password la scrivi solo tu.", FullLine.Router(router), router == null ? null : "http://" + router + "/", "Apri la pagina del router")); fix.Visibility = Visibility.Collapsed;
            stop = Btn("Ferma", "Ghost", () => { if (halt != null) halt.Cancel(); }); stop.Visibility = Visibility.Collapsed;
            go = Btn("Prova", "Ghost", async () =>
            {
                if (testing || filling) { Say("Aspetta che finisca l'altra prova.", null); return; } filling = true; go.IsEnabled = false; full.Title.Text = "Guardo se si può fare adesso…"; FullLine.Result r = null; string[] s; fix.Visibility = Visibility.Collapsed; // la prima volta cerca i giochi: su un disco lento ci vuole un attimo
                try
                {
                    bool game = playing; s = await Task.Run(() => FullLine.Why(game)); if (v != visit) return;
                    if (s == null)
                    {
                        halt = new CancellationTokenSource(); var token = halt.Token; go.Visibility = Visibility.Collapsed; stop.Visibility = Visibility.Visible; full.Info.Text = about; // via il risultato di prima
                        var t = Task.Run(() => FullLine.Run(token, x => Win.Dispatcher.BeginInvoke(new Action(() => { if (halt != null && !halt.IsCancellationRequested) full.Title.Text = x; }))));
                        bool begun = false; for (int i = 1; !t.IsCompleted; i++) { await Task.WhenAny(t, Task.Delay(300)); begun = begun || playing || Round.Busy || Turbo.Elsewhere || i % 7 == 0 && await Task.Run(() => FullLine.Gaming()); if (v != visit || begun) halt.Cancel(); }
                        r = await t; s = r.Stopped && begun ? FullLine.Not(true, null, false) : FullLine.Say(r); Store.Log("Prova della linea piena: " + s[0] + ". " + s[1]);
                    }
                }
                catch (Exception e) { s = new[] { "Non sono riuscito a provare", Plain(e) }; }
                finally { filling = false; if (halt != null) halt.Cancel(); halt = null; go.IsEnabled = true; go.Visibility = Visibility.Visible; stop.Visibility = Visibility.Collapsed; }
                if (v != visit) return; full.Title.Text = s[0]; full.Info.Text = s[1]; if (FullLine.Bad(r)) fix.Visibility = Visibility.Visible;
            });
            full = Row(card, "Il ritardo sale se qualcuno scarica o manda file?", about, Side(fix, stop, go));
        }
        Action netDraw;
        async Task RunTest()
        {
            if (testing) return; if (filling) { Say("Aspetta che finisca l'altra prova.", null); return; } testing = true; netStop = new CancellationTokenSource(); var token = netStop.Token; if (netDraw != null) netDraw(); Say("Provo la rete: circa 15 secondi.", null);
            try { netTest = await Task.Run(() => NetTest.Run(token)); Store.Log("Prova della rete: " + netTest.Title); Say("Prova finita: " + netTest.Title + ".", netTest.Level == Level.Ok ? (bool?)true : null); }
            catch (OperationCanceledException) { Say("Prova fermata.", null); }
            finally { testing = false; if (netDraw != null) netDraw(); }
        }
    }
}
