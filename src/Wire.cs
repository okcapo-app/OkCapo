using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

namespace OkCapoApp
{
    // Un momento in cui la rete e andata male, e dove si e fermata.
    public class Hole { public double At, Seconds; public string Cause = ""; public bool Cut = true; } // Cut = i segnali si sono persi; altrimenti erano solo lenti

    // Come e andata la rete in una partita. Sono numeri verso internet, non verso il server del gioco: quello puo avere guai suoi.
    public class NetStory
    {
        static readonly CultureInfo In = CultureInfo.InvariantCulture, It = CultureInfo.GetCultureInfo("it-IT");
        public string State = ""; // bene, buchi, lenta, muta, vpn
        public NetKind Kind = NetKind.Other; public double Ping, Jitter, Lost, Minutes; public List<Hole> Holes = new List<Hole>();
        public bool Bad { get { return State == "buchi" || State == "lenta"; } }
        public bool Loud { get { return State == "lenta" || State == "buchi" && (Holes.Count >= 3 || Holes.Sum(h => h.Seconds) >= 6); } } // abbastanza da dirlo con una nuvoletta
        string Place { get { return Kind == NetKind.Wifi ? "il Wi-Fi" : Kind == NetKind.Mobile ? "il telefono" : "il collegamento con il router"; } }
        // La causa che pesa di piu, contando i secondi.
        public string Main { get { return Holes.Count == 0 ? "" : Holes.GroupBy(h => h.Cause).OrderByDescending(g => g.Sum(h => h.Seconds)).First().Key; } }
        string Numbers { get { string lost = Lost.ToString("0.#", It); return "Ritardo tipico " + Ping.ToString("0", It) + " ms, " + (lost == "1" ? "perso 1 segnale su cento." : "persi " + lost + " segnali su cento."); } }
        static string Times(int n) { return n == 1 ? "una volta" : n + " volte"; }
        List<Hole> Chief { get { string m = Main; return Holes.Where(h => h.Cause == m).ToList(); } } // il titolo conta solo quelli della causa che dice
        static string Name(string cause) { switch (cause) { case "pc": return "si è bloccato il PC"; case "staccato": return "è caduto il collegamento"; case "casa": return "era il tratto fino al router"; case "scarico": return "questo PC occupava la rete"; case "linea": return "era la linea"; case "cambio": return "il PC ha cambiato rete"; } return "non so dove"; }
        public string Title
        {
            get
            {
                switch (State)
                {
                    case "bene": return "La rete è stata stabile"; case "muta": return "Non sono riuscito a misurare la rete"; case "vpn": return "Avevi una VPN accesa"; case "lenta": return Ping > 100 ? "La rete era lenta per tutta la partita" : "La rete perdeva dei segnali";
                }
                var l = Chief; string t = Times(l.Count), did = l.Any(h => h.Cut) ? "La rete è saltata " : "La rete ha rallentato ";
                switch (Main) { case "pc": return "Il PC si è bloccato " + t + ", non la rete"; case "staccato": return "Il PC ha perso il collegamento " + t; case "casa": return did + t + ": era " + Place; case "scarico": return "La rete ha rallentato " + t + ": era questo PC che la occupava"; case "linea": return did + t + ": era la linea"; case "cambio": return "Il PC ha cambiato rete " + t; }
                return did + t;
            }
        }
        public string Detail
        {
            get
            {
                if (State == "bene") return Numbers + " Se il gioco ti ha buttato fuori, di solito era il server.";
                if (State == "muta") return "Non mi è tornata quasi nessuna risposta. Se internet andava, è questa rete che blocca i miei segnali: succede in scuole e hotel. Se non andava, spegni e riaccendi il router."; if (State == "vpn") return "Il traffico fa un giro più lungo, quindi non posso dire com'è la tua linea.";
                if (State == "lenta") return Numbers + (Ping > 100 ? " Ogni comando arriva al server in ritardo." : " Qualche comando può non arrivare al server.");
                var rest = Holes.Where(h => h.Cause != Main).GroupBy(h => h.Cause).Select(g => Times(g.Count()) + " " + Name(g.Key)).ToArray(); string more = rest.Length == 0 ? "" : " Poi: " + string.Join(", ", rest) + ".";
                return string.Join(", ", Chief.OrderByDescending(h => h.Seconds).Take(3).OrderBy(h => h.At).Select(h => "al minuto " + ((int)h.At / 60).ToString(In) + ":" + ((int)h.At % 60).ToString("00", In) + " per " + (h.Seconds < 1.5 ? "un secondo" : h.Seconds.ToString("0", It) + " secondi")).ToArray()).Up() + "." + more + " " + Numbers;
            }
        }
        public string Then
        {
            get
            {
                if (State == "lenta") return Kind == NetKind.Wifi ? "Prova con il cavo, o più vicino al router. Se resta così è la linea." : Kind == NetKind.Mobile ? "Metti il telefono dove prende meglio, vicino a una finestra. Se resta così, è la sua rete." : "Chiudi scaricamenti e film in casa. Se resta così, è la linea: chiama il tuo operatore."; if (State != "buchi") return "";
                switch (Main)
                {
                    case "pc": return "Troppi programmi insieme, o un pezzo che si ferma: fai il controllo del PC.";
                    case "staccato": return Kind == NetKind.Wifi ? "Il Wi-Fi si è staccato: avvicina il PC al router o usa il cavo." : "Stacca e riattacca bene il cavo da tutte e due le parti, o provane un altro.";
                    case "casa": return Kind == NetKind.Wifi ? "Il cavo è la cosa che cambia di più. Altrimenti avvicinati al router e usa la rete a 5 GHz." : Kind == NetKind.Mobile ? "Il PC non sentiva il telefono: se usi il cavetto, provane un altro o cambia presa USB." : "Prova un altro cavo e un'altra presa del router, poi spegnilo e riaccendilo.";
                    case "scarico": return "In quei momenti scaricava o inviava tanto. Metti in pausa aggiornamenti, scaricamenti e copie online mentre giochi. Se era il gioco che caricava le cose del server, è normale.";
                    case "cambio": return "Quando il PC passa dal cavo al Wi-Fi, o accendi o spegni una VPN, il server può buttarti fuori. Mentre giochi usa un collegamento solo.";
                    case "linea": return Kind == NetKind.Mobile ? "Il collegamento col telefono andava bene, internet no: mettilo dove prende meglio, vicino a una finestra." : "Fino al router andava tutto bene. Chiedi se qualcuno in casa stava scaricando; se succede spesso, chiama il tuo operatore e racconta questi numeri.";
                }
                if (Kind == NetKind.Line) return "Il PC è collegato direttamente alla linea, quindi non so dire se era il cavo o la linea."; return "Il tuo router non rispondeva ai miei segnali, quindi non so dire se era " + Place + " o la linea.";
            }
        }
        public string Text { get { return string.Join("|", new[] { State, Kind.ToString(), Ping.ToString("0", In), Jitter.ToString("0", In), Lost.ToString("0.##", In), Minutes.ToString("0.#", In), string.Join(";", Holes.Select(h => h.At.ToString("0", In) + "," + h.Seconds.ToString("0.#", In) + "," + h.Cause + "," + (h.Cut ? "1" : "0")).ToArray()) }); } }
        public static NetStory Parse(string s)
        {
            var p = (s ?? "").Split('|'); if (p.Length != 7) return null; var n = new NetStory { State = p[0] }; if (!new[] { "bene", "buchi", "lenta", "muta", "vpn" }.Contains(n.State) || !Enum.TryParse(p[1], out n.Kind) || !Num(p[2], out n.Ping) || !Num(p[3], out n.Jitter) || !Num(p[4], out n.Lost) || !Num(p[5], out n.Minutes)) return null;
            foreach (var x in p[6].Split(';')) { var h = x.Split(','); double a, b; if (h.Length == 4 && Num(h[0], out a) && Num(h[1], out b)) n.Holes.Add(new Hole { At = a, Seconds = b, Cause = h[2], Cut = h[3] != "0" }); } return n.State == "buchi" && n.Holes.Count == 0 ? null : n;
        }
        static bool Num(string s, out double d) { return double.TryParse(s, NumberStyles.Float, In, out d) && d >= 0 && d < 1e7; }
    }

    // Mentre si gioca manda due segnali piccoli ogni due secondi, uno al router e uno su internet. Dopo si capisce se uno scatto veniva dal PC, da casa o dalla linea.
    // Parte spento, lo accende la persona. Con i giochi Riot mai.
    public sealed class Wire : IDisposable
    {
        public class Beat { public DateTime At; public double Home = Unasked, World = -1, Down, Up, Late; public bool Linked = true, Moved; } // -1 = nessuna risposta. World e gia il migliore di due punti
        public const double Unasked = -2; // al router non si e chiesto: non e una risposta mancata
        public static bool On { get { return Store.Pref("rete-partita", "") == "si"; } set { Store.SetPref("rete-partita", value ? "si" : null); } }
        public static bool Wanted(Game g) { return g != null && !g.IsRiot && On; }
        const int Every = 2000, Wait = 1000; internal static IPAddress First = IPAddress.Parse("1.1.1.1"), Second = IPAddress.Parse("8.8.8.8"); // si cambiano solo nelle prove
        readonly List<Beat> beats = new List<Beat>(); readonly ManualResetEvent stop = new ManualResetEvent(false); NetKind kind = NetKind.Other; Thread t;
        public void Start() { t = new Thread(Look) { IsBackground = true }; t.Start(); }
        public List<Beat> Beats { get { lock (beats) return beats.ToList(); } }
        static double Answer(Task<PingReply> r) { try { return r.Status == TaskStatus.RanToCompletion && r.Result.Status == IPStatus.Success ? r.Result.RoundtripTime : -1; } catch (Exception) { return -1; } }
        static Task<PingReply> Ask(Ping p, IPAddress to, byte[] data) { try { return p.SendPingAsync(to, Wait, data); } catch (Exception) { return null; } }
        static void Settle(params Task[] l) { foreach (var x in l) if (x != null) try { x.Wait(Wait + 3000); } catch (AggregateException) { } }
        const double Fine = 100; // sotto questi millesimi nessun giudizio e cattivo; sopra si sente anche il secondo punto
        static bool Slow(double ms) { return ms < 0 || ms > Fine; }
        void Look()
        {
            NetLink link = null; DateTime asked = DateTime.MinValue; long down = 0, up = 0; int mute = 0, turn = 0, deaf = 0; uint road = 0; IPAddress one = First, two = Second; var data = new byte[32]; var clock = Stopwatch.StartNew(); double due = 0, last = 0;
            using (var a = new Ping()) using (var b = new Ping()) using (var c = new Ping())
                while (!stop.WaitOne(0))
                {
                    double begun = clock.Elapsed.TotalMilliseconds;
                    try
                    {
                        // Il collegamento si rilegge ogni mezzo minuto, e subito quando sembra caduto.
                        uint now0; bool moved = false; if (Net.Best("1.1.1.1", out now0) && now0 != 0) { moved = road != 0 && now0 != road; road = now0; if (moved) link = null; } // dal cavo al Wi-Fi, o una VPN che si accende
                        Beat prev; lock (beats) prev = beats.LastOrDefault(); if (link == null || prev != null && prev.World < 0 || (DateTime.Now - asked).TotalSeconds > 30) { NetLink n = null; try { n = Net.Current(); } catch (NetworkInformationException) { } if (n != null && (link == null || n.Index != link.Index)) { mute = 0; down = Net.BytesDown(n.Index); up = Net.BytesOut(n.Index); last = clock.Elapsed.TotalMilliseconds; } link = n; asked = DateTime.Now; if (n != null) lock (beats) kind = n.Kind; }
                        var s = new Beat { At = DateTime.Now, Linked = link != null, Moved = moved, Late = due > 0 ? Math.Max(0, (begun - due) / 1000) : 0 };
                        if (link != null)
                        {
                            // Il traffico si legge prima dei segnali: un segnale perso allunga il giro, e dopo i conti verrebbero gonfiati.
                            double read = clock.Elapsed.TotalMilliseconds, sec = (read - last) / 1000;
                            if (sec > 0.5) { long d2 = Net.BytesDown(link.Index), u2 = Net.BytesOut(link.Index); if (last > 0) { s.Down = Math.Max(0, (d2 - down) * 8 / 1e6 / sec); s.Up = Math.Max(0, (u2 - up) * 8 / 1e6 / sec); } down = d2; up = u2; last = read; }
                            var gw = link.Gateway; bool home = gw != null && !gw.Equals(IPAddress.Any) && gw.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && (mute < 10 || ++turn % 15 == 0); var h = home ? Ask(a, gw, data) : null; var w = Ask(b, one, data); Settle(h, w); if (h != null) s.Home = Answer(h); if (w != null) s.World = Answer(w);
                            if (home) mute = s.Home >= 0 ? 0 : s.World >= 0 ? mute + 1 : mute; // un router che non risponde mai, mentre internet va, si disturba solo ogni tanto
                            if (Slow(s.World)) // forse era solo quel punto: si chiede a un altro e vale la risposta migliore
                            {
                                var z = Ask(c, two, data); Settle(z); double m = z == null ? -1 : Answer(z); bool lost = s.World < 0; if (m >= 0 && (lost || m < s.World)) s.World = m;
                                if (lost && m >= 0) { if (++deaf >= 5) { var x = one; one = two; two = x; deaf = 0; } } // una rete che blocca il primo punto: si comincia dall'altro
                            }
                            else deaf = 0;
                        }
                        lock (beats) { beats.Add(s); if (beats.Count > 20000) beats.RemoveRange(0, 1000); }
                    }
                    catch (Exception) { link = null; }
                    double now = clock.Elapsed.TotalMilliseconds; int rest = (int)Math.Max(200, Every - (now - begun)); due = now + rest; if (stop.WaitOne(rest)) return;
                }
        }
        public NetStory End() { Dispose(); if (t != null) t.Join(6000); NetKind k; lock (beats) k = kind; return Judge(Beats, k); }
        public void Dispose() { stop.Set(); } // senza aspettare: chi chiude il PC non deve attendere una risposta della rete

        // Il giudizio. Un segnale perso da solo non conta: serve che vada male almeno due volte di fila, e che lo dicano due punti diversi.
        public static NetStory Judge(List<Beat> all, NetKind kind)
        {
            if (all.Count < 30) return null; var good = all.Where(b => b.World >= 0).ToList(); var n = new NetStory { Kind = kind, Minutes = (all[all.Count - 1].At - all[0].At).TotalMinutes }; int linked = all.Count(b => b.Linked); if (good.Count < 5) { if (linked == 0) return null; n.State = "muta"; return n; }
            n.Ping = Middle(good.Select(b => b.World)); double j = 0; for (int i = 1; i < good.Count; i++) j += Math.Abs(good[i].World - good[i - 1].World); n.Jitter = j / Math.Max(1, good.Count - 1); n.Lost = 100.0 * (linked - good.Count) / Math.Max(1, linked); var skip = new HashSet<Beat>(); // i giri da non contare: caricamento e risveglio
            if (kind == NetKind.Vpn) { n.State = "vpn"; return n; }
            // Il router vale come testimone solo se di solito risponde.
            var heard = good.Where(b => b.Home != Unasked).ToList(); var near = heard.Where(b => b.Home >= 0).Select(b => b.Home).ToList(); bool eye = near.Count >= 5 && near.Count >= heard.Count * 0.8; double usual = eye ? Middle(near) : 0, limit = Math.Max(Fine, n.Ping + 60), top = all.Max(b => b.Down), most = all.Max(b => b.Up), down = Middle(all.Select(b => b.Down)), up = Middle(all.Select(b => b.Up));
            Func<Beat, bool> bad = b => !b.Linked || b.World < 0 || b.World > limit; DateTime from = all[0].At, awake = DateTime.MinValue;
            for (int i = 0; i < all.Count; i++)
            {
                // Il PC intero si e fermato: i segnali sono partiti in ritardo. Oltre il minuto era in sospensione.
                if (i > 0 && all[i].Late >= 60) awake = all[i].At.AddSeconds(30); if (all[i].At < awake) { skip.Add(all[i]); continue; } if (all[i].Moved) n.Holes.Add(new Hole { At = (all[i].At - from).TotalSeconds, Seconds = 1, Cause = "cambio" }); // appena sveglio il PC si sta ancora ricollegando
                if (i > 0 && all[i].Late >= 3) { if (all[i].Late < 60) n.Holes.Add(new Hole { At = (all[i].At - from).TotalSeconds, Seconds = all[i].Late, Cause = "pc" }); continue; }
                if (!bad(all[i])) continue; int end = i, k = i + 1; for (; k < all.Count && k - end <= 2 && all[k].Late < 3 && !all[k].Moved; k++) if (bad(all[k])) end = k; var part = all.Skip(i).Take(end - i + 1).Where(bad).ToList();
                if (part.Count >= 2)
                {
                    int half = (part.Count + 1) / 2; var told = part.Where(b => b.Linked && b.Home != Unasked).ToList(); bool off = part.Count(b => !b.Linked) >= half, see = eye && told.Count >= half, home = see && told.Count(b => b.Home < 0 || b.Home > Math.Max(30, usual + 25)) * 2 >= told.Count, load = part.Count(b => b.Down > Math.Max(5, down * 3) && b.Down > top * 0.6 || b.Up > Math.Max(1.5, up * 3) && b.Up > most * 0.6) >= half; // chi trasmette per tutta la partita non e il colpevole di un buco solo
                    if (load && !off && (part[0].At - from).TotalSeconds < 180) { skip.UnionWith(part); i = end; continue; } // i primi tre minuti il gioco carica: e normale che occupi la rete e il PC
                    n.Holes.Add(new Hole { At = (part[0].At - from).TotalSeconds, Seconds = (part[part.Count - 1].At - part[0].At).TotalSeconds + Every / 1000.0, Cut = part.Any(b => b.World < 0), Cause = off ? "staccato" : load ? "scarico" : home ? "casa" : see ? "linea" : "forse" });
                }
                i = end;
            }
            n.Holes.RemoveAll(h => h.At < 180 && h.Cause == "pc"); var calm = all.Where(b => b.Linked && !skip.Contains(b)).ToList(); int gone = calm.Count(b => b.World < 0);
            if (calm.Count(b => b.World >= 0) >= 5) { n.Lost = 100.0 * gone / calm.Count; n.Ping = Middle(calm.Where(b => b.World >= 0).Select(b => b.World)); }
            n.State = n.Holes.Count > 0 ? "buchi" : n.Ping > 100 || n.Lost >= 3 && gone >= 5 ? "lenta" : "bene"; if (n.Holes.Count > 40) n.Holes = n.Holes.OrderByDescending(h => h.Seconds).Take(40).OrderBy(h => h.At).ToList(); return n;
        }
        static double Middle(IEnumerable<double> l) { var x = l.OrderBy(v => v).ToList(); return x.Count == 0 ? 0 : x[x.Count / 2]; }
    }

    static class Words { public static string Up(this string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], CultureInfo.GetCultureInfo("it-IT")) + s.Substring(1); } }
}
