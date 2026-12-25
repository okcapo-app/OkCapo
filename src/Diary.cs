// OkCapo - il diario del PC (se qualcosa torna indietro da solo), chi occupava la linea, e il rimedio giusto dopo una partita.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace OkCapoApp
{
    // Ogni tanto segna poche cose del PC che contano nei giochi. Se una peggiora da sola lo dice: succede dopo un aggiornamento del BIOS o di Windows.
    // Resta tutto in un file su questo PC.
    public static class Slide
    {
        public class Fall { public string Key, Title, Info; }
        static readonly CultureInfo In = CultureInfo.InvariantCulture; static readonly object gate = new object();
        static string FilePath { get { return Path.Combine(Store.Dir, "diario-pc.txt"); } }
        // Quello che c'e adesso. Una voce che non si legge manca, e una voce che manca non vuol dire niente.
        public static Func<Dictionary<string, long>> Now = Photo;
        static Dictionary<string, long> Photo()
        {
            var d = new Dictionary<string, long>(); Action<string, Func<long>> put = (k, f) => { try { long v = f(); if (v > 0) d[k] = v; } catch (Exception) { } };
            put("memoria", () => { var s = Stick.All().Where(x => x.Now > 0).ToList(); return s.Count == 0 ? 0 : s.Min(x => x.Now); }); put("finestra", () => { long w = Bios.Wide() >> 20; return w > 300 || w > 0 && Bios.WorthBar() ? w : 0; }); // dove accenderlo non serve non si dice nemmeno che si e spento
            put("banchi", () => { long kb = new Pc().Ram; return kb >> 30; }); return d;
        }
        class Line_ { public string Key; public long Good, Maybe; } // Good = il valore buono; Maybe = quello peggiore visto una volta sola, da ricontrollare
        static List<Line_> Load() { try { return File.Exists(FilePath) ? File.ReadAllLines(FilePath, Encoding.UTF8).Select(x => x.Split('\t')).Where(p => p.Length == 3).Select(p => { long a, b; return long.TryParse(p[1], out a) && long.TryParse(p[2], out b) ? new Line_ { Key = p[0], Good = a, Maybe = b } : null; }).Where(x => x != null).ToList() : new List<Line_>(); } catch (IOException) { return new List<Line_>(); } }
        static void Save(List<Line_> l) { Store.WriteSafely(FilePath, string.Concat(l.Select(x => x.Key + "\t" + x.Good.ToString(In) + "\t" + x.Maybe.ToString(In) + "\r\n").ToArray())); }
        static bool Worse(string key, long good, long now) { return key == "finestra" ? good > 300 && now <= 300 : key == "banchi" ? now < good * 0.8 : now < good * 0.93; }
        // Guarda e si segna. Per dire che qualcosa e peggiorato servono due letture uguali in due accensioni o due giri diversi.
        public static List<Fall> Look()
        {
            lock (gate)
            {
                var l = Load(); var now = Now(); var fell = new List<Fall>();
                foreach (var x in now)
                {
                    var o = l.FirstOrDefault(y => y.Key == x.Key); if (o == null) { l.Add(new Line_ { Key = x.Key, Good = x.Value }); continue; }
                    if (!Worse(x.Key, o.Good, x.Value)) { o.Maybe = 0; if (x.Value > o.Good) o.Good = x.Value; continue; }
                    if (o.Maybe == x.Value) fell.Add(Say(x.Key, o.Good, x.Value)); else o.Maybe = x.Value;
                }
                Save(l); foreach (var f in fell) if (Store.Pref("diario-detto|" + f.Key, "") != f.Title) { Store.SetPref("diario-detto|" + f.Key, f.Title); Store.Log(f.Title); } return fell;
            }
        }
        // Il guardiano: ogni quattro ore, e poco dopo quando c'e un dubbio da ricontrollare.
        static DateTime next = DateTime.MinValue;
        public static void Turn() { var t = DateTime.UtcNow; if (t < next && next - t < TimeSpan.FromHours(5)) return; next = t.AddHours(4); Look(); lock (gate) if (Load().Any(x => x.Maybe > 0 && Store.Pref("diario-detto|" + x.Key, "") != Say(x.Key, x.Good, x.Maybe).Title)) next = t.AddMinutes(9); }
        // Le cose peggiorate e gia confermate, senza rileggere il PC.
        public static List<Fall> Fallen() { lock (gate) return Load().Where(x => x.Maybe > 0 && Worse(x.Key, x.Good, x.Maybe) && Store.Pref("diario-detto|" + x.Key, "") == Say(x.Key, x.Good, x.Maybe).Title).Select(x => Say(x.Key, x.Good, x.Maybe)).ToList(); }
        // La persona l'ha voluto cosi: il valore di adesso diventa quello buono.
        public static void Accept(string key) { lock (gate) { var l = Load(); var o = l.FirstOrDefault(x => x.Key == key); if (o == null || o.Maybe == 0) return; o.Good = o.Maybe; o.Maybe = 0; Save(l); Store.SetPref("diario-detto|" + key, null); } }
        internal static Fall Say(string key, long good, long now)
        {
            if (key == "memoria") return new Fall { Key = key, Title = "La memoria è tornata più lenta", Info = "Andava a " + good + " e adesso va a " + now + ". Di solito succede dopo un aggiornamento del BIOS o un avvio andato male: la voce XMP o EXPO si è spenta da sola." };
            if (key == "finestra") return new Fall { Key = key, Title = "Resizable BAR si è spento", Info = "Prima era acceso. Di solito succede dopo un aggiornamento del BIOS, che rimette le voci di fabbrica." };
            return new Fall { Key = key, Title = "Windows vede meno memoria di prima", Info = "Ne vedeva " + good + " GB e adesso " + now + ". Un banco può essersi mosso: a PC spento e staccato dalla corrente, toglili e rimettili bene." };
        }
    }

    // Chi ha usato internet in un certo periodo. E il conto che Windows tiene gia per la pagina "Utilizzo dati": non si guarda cosa passa, solo quanto.
    public static class Eaters
    {
        public class Eater { public string Name; public long Bytes; }
        static Type Of(string name) { return Type.GetType("Windows.Networking.Connectivity." + name + ", Windows.Networking.Connectivity, ContentType=WindowsRuntime"); }
        public static Func<DateTime, DateTime, List<Eater>> Read = Ask;
        static List<Eater> Ask(DateTime from, DateTime to)
        {
            var l = new List<Eater>(); var info = Of("NetworkInformation"); if (info == null) return l; object net = info.GetMethod("GetInternetConnectionProfile").Invoke(null, null); if (net == null) return l;
            var wait = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089").GetType("System.WindowsRuntimeSystemExtensions").GetMethods().First(m => m.Name == "AsTask" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
            object op = Of("ConnectionProfile").GetMethod("GetAttributedNetworkUsageAsync").Invoke(net, new[] { new DateTimeOffset(from), (object)new DateTimeOffset(to), Activator.CreateInstance(Of("NetworkUsageStates")) }); var kind = Of("AttributedNetworkUsage");
            var t = (Task)wait.MakeGenericMethod(typeof(IReadOnlyList<>).MakeGenericType(kind)).Invoke(null, new[] { op }); if (!t.Wait(8000)) return l;
            foreach (var x in (IEnumerable)t.GetType().GetProperty("Result").GetValue(t, null)) { Func<string, object> v = n => kind.GetProperty(n).GetValue(x, null); string id = (v("AttributionId") as string ?? "").Replace('/', '\\'); l.Add(new Eater { Name = id.Substring(id.LastIndexOf('\\') + 1), Bytes = (long)Math.Min(long.MaxValue / 4, (ulong)v("BytesReceived") + (ulong)v("BytesSent")) }); } return l;
        }
        // I due programmi che hanno usato di piu la linea durante la partita, gioco escluso. Vuoto = nessuno di pesante, o Windows non lo dice.
        public static string During(DateTime from, DateTime to, Func<string, bool> game)
        {
            try
            {
                var l = Read(from, to).Where(x => x.Name.Length > 0 && !game(x.Name) && !x.Name.StartsWith("OkCapo", StringComparison.OrdinalIgnoreCase)).GroupBy(x => Pretty(x.Name)).Select(g => new Eater { Name = g.Key, Bytes = g.Sum(x => x.Bytes) }).Where(x => x.Bytes >= Math.Max(100L << 20, (long)((to - from).TotalMinutes * (3L << 20)))).OrderByDescending(x => x.Bytes).Take(2).ToList();
                return string.Join(", ", l.Select(x => x.Name + " " + (x.Bytes >= 1L << 30 ? (x.Bytes / 1073741824.0).ToString("0.0", CultureInfo.GetCultureInfo("it-IT")) + " GB" : (x.Bytes >> 20) + " MB")).ToArray());
            }
            catch (Exception) { return ""; }
        }
        // Il gioco si riconosce anche dal titolo: le app dello Store hanno un nome tutto loro.
        internal static bool Named(string program, string title) { Func<string, string> bare = s => new string((s ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant(); string t = bare(title); return t.Length >= 4 && bare(program).Contains(t); }
        internal static string Pretty(string file)
        {
            string n = file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? file.Substring(0, file.Length - 4) : file; int cut = n.IndexOf('_'); if (cut > 2 && n.Length - cut > 8) n = n.Substring(0, cut);
            if (n.Equals("svchost", StringComparison.OrdinalIgnoreCase) || n.Equals("system", StringComparison.OrdinalIgnoreCase)) return "Windows"; n = new string(n.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '.').Take(40).ToArray()); return n.Length == 0 ? "Un programma" : char.ToUpperInvariant(n[0]) + n.Substring(1);
        }
    }

    // La prova della linea piena: quanto sale il ritardo quando qualcuno in casa scarica. Parte solo se la persona preme il tasto.
    public static class FullLine
    {
        public const string From = "https://speed.cloudflare.com/__down?bytes="; public class Result { public double Calm, Busy, Mbit; public bool Refused, TooFast; }
        static double Middle(List<double> l) { if (l.Count == 0) return -1; l.Sort(); return l[l.Count / 2]; }
        static double Beat(Ping p) { try { var r = p.Send(IPAddress.Parse("1.1.1.1"), 1000, new byte[32]); return r.Status == IPStatus.Success ? r.RoundtripTime : 1000; } catch (Exception) { return -1; } }
        public static Result Run(CancellationToken stop)
        {
            var r = new Result(); var calm = new List<double>(); var busy = new List<double>();
            using (var p = new Ping())
            {
                Beat(p); for (int i = 0; i < 12 && !stop.IsCancellationRequested; i++) { double b = Beat(p); if (b >= 0) calm.Add(b); Thread.Sleep(150); } r.Calm = Middle(calm); if (r.Calm < 0 || r.Calm >= 1000) { r.Refused = true; return r; }
                long got = 0; bool end = false, no = false; var clock = Stopwatch.StartNew();
                var down = Task.Run(() =>
                {
                    try
                    {
                        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                        for (int k = 0; k < 4 && clock.Elapsed.TotalSeconds < 8 && !stop.IsCancellationRequested; k++) // al massimo 100 MB, e mai piu di dieci secondi
                        {
                            var q = (HttpWebRequest)WebRequest.Create(From + "25000000"); q.UserAgent = "OkCapo"; q.Timeout = 6000; q.ReadWriteTimeout = 6000; q.AllowAutoRedirect = false;
                            using (var a = (HttpWebResponse)q.GetResponse()) using (var s = a.GetResponseStream()) { if (a.StatusCode != HttpStatusCode.OK) { no = true; return; } var b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { Interlocked.Add(ref got, n); if (clock.Elapsed.TotalSeconds > 10 || stop.IsCancellationRequested) { q.Abort(); return; } } }
                        }
                    }
                    catch (Exception) { no = Interlocked.Read(ref got) < 1000000; } finally { end = true; }
                });
                while (!end && !stop.IsCancellationRequested) { double b = Beat(p); if (b >= 0 && clock.ElapsedMilliseconds > 700) busy.Add(b); Thread.Sleep(100); }
                double sec = clock.Elapsed.TotalSeconds; down.Wait(3000); r.Refused = no; r.Mbit = got * 8 / 1e6 / Math.Max(0.1, sec); r.TooFast = !no && busy.Count < 5; r.Busy = Middle(busy); return r;
            }
        }
        internal static string[] Say(Result r)
        {
            if (r.Refused || r.Busy < 0 && !r.TooFast) return new[] { "Non sono riuscito a provare", "Il servizio non ha risposto. Riprova fra qualche minuto." }; if (r.TooFast) return new[] { "La tua linea è troppo veloce per riempirla", "Con " + r.Mbit.ToString("0", CultureInfo.GetCultureInfo("it-IT")) + " Mbit al secondo è difficile che qualcuno in casa ti rovini la partita." };
            double up = r.Busy - r.Calm; string n = "Da " + r.Calm.ToString("0") + " a " + r.Busy.ToString("0") + " millesimi mentre scaricavo.";
            if (up < 30) return new[] { "Anche con la linea piena il ritardo resta basso", n + " Va bene così." };
            return new[] { "Quando qualcuno scarica, il tuo ritardo sale", n + " Mentre giochi ferma gli aggiornamenti e i download, anche degli altri in casa. Se il router ha una voce “QoS” o “SQM”, accendila: serve proprio a questo." };
        }
    }

    public partial class MainUi
    {
        // Un solo rimedio giusto per ogni guaio visto in partita. null = si puo solo spiegare.
        Button Cure(string trouble, string game)
        {
            if (trouble == "ram") return Btn("Vedi quali chiudere", "Ghost", () => Go("mentre")); if (trouble == "risparmio") return Btn("Apri Batteria", "Ghost", () => Launch("ms-settings:batterysaver"));
            if (trouble == "freno-processore") return PlanBrake.Why() == null ? null : Fixer("Togli il freno", () => PlanBrake.AsMod());
            if (trouble == "memoria" && game == "fivem") { Mod m = null; try { m = FiveM.Lighter(); } catch (Exception) { } return m == null ? null : Fixer("Abbassa le texture di un gradino", FiveM.Lighter); } return null;
        }
        Button Fixer(string text, Func<Mod> which)
        {
            return Btn(text, "Ghost", async () => { try { string said = await Task.Run(() => { var m = which(); if (m == null) return null; m.Set(true); return m.Title; }); if (said == null) { Say("È già sistemato.", true); return; } changed = true; Go(Here); Say("Fatto: " + said + ". Si annulla da Altro, Cronologia.", true); } catch (Exception e) { Say(Plain(e), false); } });
        }
    }
}
