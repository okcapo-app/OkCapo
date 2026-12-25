#if PROVA
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace OkCapoApp
{
    // Un sito finto su questo PC: conta quanto riceve e quanto manda, e sa anche rispondere male, tacere o andare piano. Su internet non va niente.
    class FakeSite : IDisposable
    {
        readonly TcpListener door = new TcpListener(IPAddress.Loopback, 0); volatile bool shut; public int Down = 200, Up = 200, UpPause = 20, DownPause = 15, Later = 200; // Later = cosa risponde dal secondo pezzo in poi
        public bool Mute; // Mute = prende tutto e non risponde mai
        public long Given, Taken; public int Posts, Gets, Now; public string Head = ""; public byte[] First; // Now: 1 = sta mandando, 2 = sta ricevendo
        public string Address { get { return "http://127.0.0.1:" + ((IPEndPoint)door.LocalEndpoint).Port; } }
        public FakeSite() { door.Start(); new Thread(() => { while (!shut) try { var c = door.AcceptTcpClient(); new Thread(() => { try { using (c) Serve(c.GetStream()); } catch (Exception) { } }) { IsBackground = true }.Start(); } catch (Exception) { } }) { IsBackground = true }.Start(); }
        static string Line(Stream s) { var b = new StringBuilder(); int c; while ((c = s.ReadByte()) >= 0 && c != '\n') if (c != '\r') b.Append((char)c); return c < 0 && b.Length == 0 ? null : b.ToString(); }
        void Serve(NetworkStream s)
        {
            for (string line; !string.IsNullOrEmpty(line = Line(s));)
            {
                long size = 0; string head = line, h; while (!string.IsNullOrEmpty(h = Line(s))) { head += "\n" + h; if (h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) size = long.Parse(h.Substring(15)); } bool post = line.StartsWith("POST"); var big = new byte[1 << 20];
                if (!post)
                {
                    int code = Interlocked.Increment(ref Gets) > 1 && Later != 200 ? Later : Down; long want = long.Parse(Regex.Match(line, @"bytes=(\d+)").Groups[1].Value); if (code != 200) want = 0; Say(s, code, want); Now = 1; try { while (want > 0 && !shut) { int n = (int)Math.Min(want, big.Length); s.Write(big, 0, n); want -= n; Interlocked.Add(ref Given, n); Thread.Sleep(DownPause); } } finally { Now = 0; } continue;
                }
                Interlocked.Increment(ref Posts); Head = head; Now = 2; try { int piece = 1 << 18; while (size > 0 && !shut) { int n = s.Read(big, 0, (int)Math.Min(size, piece)); if (n <= 0) return; if (First == null) First = big.Take(Math.Min(n, 4096)).ToArray(); size -= n; if (Interlocked.Add(ref Taken, n) % (1 << 18) < n) Thread.Sleep(UpPause); } while (Mute && !shut) Thread.Sleep(50); } finally { Now = 0; } Say(s, Up, 0);
            }
        }
        static void Say(Stream s, int code, long size) { var b = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + " X\r\nContent-Length: " + size + "\r\n\r\n"); s.Write(b, 0, b.Length); }
        public void Dispose() { shut = true; door.Stop(); }
    }

    public partial class MainUi
    {
        // La linea piena, con un sito e un ritardo finti: scaricando, mandando, quando il sito dice di no, quando tace, quando la linea e lenta.
        async Task LineTour(Photos f)
        {
            string from = FullLine.From, to = FullLine.To; var gaming = FullLine.Gaming; var beat = FullLine.Beat; var why = FullLine.Why; int dt = FullLine.DownTime, ut = FullLine.UpTime, wait = FullLine.Wait;
            f.Check("linea piena: si parla solo con Cloudflare, in modo cifrato", from == "https://speed.cloudflare.com/__down?bytes=" && to == "https://speed.cloudflare.com/__up" && FullLine.UpPiece * FullLine.Pieces == 20000000 && FullLine.DownPiece * FullLine.Pieces == 100000000);
            Func<double, double, bool, bool, FullLine.Result> one = (calm, busy, no, fast) => new FullLine.Result { Calm = calm, Busy = busy, Refused = no, TooFast = fast, Mbit = 312 }; Func<FullLine.Result, FullLine.Result, FullLine.Result> two = (down, up) => { down.Up = up; return down; };
            var cases = new[] {
                Tuple.Create("sale solo mandando", two(one(12, 20, false, false), one(12, 240, false, false)), "Quando qualcuno manda file", true), Tuple.Create("sale solo scaricando", two(one(12, 90, false, false), one(12, 20, false, false)), "Quando qualcuno scarica", true),
                Tuple.Create("sale in tutti e due", two(one(12, 90, false, false), one(12, 240, false, false)), "Con la linea piena il tuo", true), Tuple.Create("resta basso", two(one(12, 20, false, false), one(12, 25, false, false)), "Anche con la linea piena", false),
                Tuple.Create("troppo veloce in tutti e due", two(one(5, -1, false, true), one(5, -1, false, true)), "La tua linea è troppo veloce", false), Tuple.Create("veloce a scaricare, sale mandando", two(one(5, -1, false, true), one(5, 80, false, false)), "Quando qualcuno manda file", true),
                Tuple.Create("veloce a scaricare, basso mandando", two(one(5, -1, false, true), one(5, 9, false, false)), "Il ritardo resta basso", false), Tuple.Create("mandando non risponde", two(one(12, 20, false, false), one(12, -1, true, false)), "Anche con la linea piena", false),
                Tuple.Create("scaricando sale, mandando non risponde", two(one(12, 90, false, false), one(12, -1, true, false)), "Quando qualcuno scarica", true), Tuple.Create("fermata", new FullLine.Result { Stopped = true }, "Prova fermata", false), Tuple.Create("sito muto", one(12, -1, true, false), "Non sono riuscito a provare", false) };
            foreach (var c in cases) { var t = FullLine.Say(c.Item2); f.Note("linea, " + c.Item1 + ": " + t[0] + " | " + t[1]); f.Check("linea piena: " + c.Item1, t[0].StartsWith(c.Item3) && FullLine.Bad(c.Item2) == c.Item4 && !t[1].Contains("-1") && t[1].Contains("Per risolvere") == c.Item4 && (!c.Item1.Contains("mandando non risponde") || t[1].Contains("Mandando non sono riuscito"))); }
            f.Check("linea piena: troppo veloce, i due numeri in una frase sola", FullLine.Say(cases[4].Item2)[1].StartsWith("Va a 312 Mbit al secondo scaricando e a 312 mandando."));
            f.Check("linea piena: senza risultato niente guida", !FullLine.Bad(null)); f.Check("linea piena: niente parole vietate, e la guida non promette", cases.SelectMany(c => FullLine.Say(c.Item2)).Concat(FullLine.Router("192.168.1.1")).Concat(FullLine.Router(null)).All(w => !Regex.IsMatch(w, "risoluzion|garanti|sicuramente|OpenWrt", RegexOptions.IgnoreCase)) && FullLine.Router(null)[1].Contains("non servire") && FullLine.Router("192.168.1.1")[0].Contains("192.168.1.1"));
            var cable = new NetLink { Kind = NetKind.Cable }; f.Check("linea piena: non si fa giocando, senza rete, dal telefono o a consumo", FullLine.Not(true, cable, false) != null && FullLine.Not(false, null, false) != null && FullLine.Not(false, new NetLink { Kind = NetKind.Mobile }, false) != null && FullLine.Not(false, cable, true) != null && FullLine.Not(false, cable, false) == null && FullLine.Not(false, new NetLink { Kind = NetKind.Wifi }, false) == null);
            f.Check("linea piena: rete a consumo letta giusta", !FullLine.Paid(0) && !FullLine.Paid(1) && FullLine.Paid(2) && FullLine.Paid(4) && FullLine.Paid(0x10002) && !FullLine.Paid(0x40001)); var clock = System.Diagnostics.Stopwatch.StartNew(); bool meter0 = await Task.Run(() => FullLine.Metered()); f.Note("questa rete e a consumo: " + meter0 + ", in " + clock.ElapsedMilliseconds + " ms"); f.Check("linea piena: la domanda a Windows e veloce", clock.ElapsedMilliseconds < 3000);

            clock.Restart(); bool open = await Task.Run(() => FullLine.Gaming()); long first = clock.ElapsedMilliseconds; clock.Restart(); await Task.Run(() => FullLine.Gaming()); f.Note("gioco aperto su questo PC: " + open + ", in " + first + " ms e poi " + clock.ElapsedMilliseconds + " ms"); f.Check("linea piena: cercare un gioco aperto e veloce", first < 6000 && clock.ElapsedMilliseconds < 1000);
            f.Check("linea piena: i giochi si riconoscono dal nome, gli altri programmi no", new[] { "FiveM", "FiveM_b3258_GTAProcess", "RobloxPlayerBeta", "cs2", "FortniteClient-Win64-Shipping" }.All(n => FullLine.Plays(n, null)) && new[] { "explorer", "chrome", "RobloxStudioBeta", "cs2helper", "vgtray", "steam", "", null }.All(n => !FullLine.Plays(n, @"C:\Windows\x.exe")));

            try
            {
                FullLine.Gaming = () => true; f.Check("linea piena: con un gioco aperto non parte, anche se OkCapo non lo segue", (await Task.Run(() => why(false)) ?? new[] { "" })[0].StartsWith("C'è un gioco aperto")); FullLine.Gaming = () => false;
                Func<FakeSite, CancellationToken, List<string>, Task<FullLine.Result>> run = (site, stop, said) => { FullLine.From = site.Address + "/__down?bytes="; FullLine.To = site.Address + "/__up"; FullLine.Beat = p => { Thread.Sleep(4); return site.Now == 1 ? 60 : site.Now == 2 ? 200 : 12; }; return Task.Run(() => FullLine.Run(stop, x => { lock (said) said.Add(x); })); };
                using (var site = new FakeSite())
                {
                    var said = new List<string>(); var r = await run(site, CancellationToken.None, said); f.Note("sito finto: calmo " + r.Calm + ", scaricando " + r.Busy + " a " + r.Mbit.ToString("0") + " Mbit, mandando " + (r.Up == null ? "?" : r.Up.Busy + " a " + r.Up.Mbit.ToString("0") + " Mbit") + "; dati " + site.Given + " e " + site.Taken);
                    f.Check("linea finta: i due ritardi si vedono", r.Calm == 12 && r.Busy == 60 && r.Up != null && r.Up.Calm == 12 && r.Up.Busy == 200 && !r.Refused && !r.Up.Refused); f.Check("linea finta: mai piu di 100 MB scaricati e 20 mandati", site.Given == 100000000 && site.Taken == 20000000 && site.Gets == 4 && site.Posts == 4); f.Check("linea finta: dice a che punto e", said.Count == 3 && said[2].Contains("a caso"));
                    f.Check("linea finta: manda dati a caso e niente della persona", site.First != null && site.First.Distinct().Count() > 200 && site.Head.StartsWith("POST /__up HTTP/1.1") && site.Head.Contains("Content-Length: 5000000") && !site.Head.Contains("Expect:") && !Regex.IsMatch(site.Head.Replace("User-Agent: OkCapo", ""), "Cookie|Authorization|Referer|" + Regex.Escape(Environment.UserName) + "|" + Regex.Escape(Environment.MachineName), RegexOptions.IgnoreCase));
                }
                using (var site = new FakeSite { Down = 429 }) { var r = await run(site, CancellationToken.None, new List<string>()); f.Check("linea finta: il sito dice basta, non si insiste", r.Refused && r.Up == null && site.Gets == 1 && site.Posts == 0 && FullLine.Say(r)[0].StartsWith("Non sono riuscito")); }
                foreach (int code in new[] { 302, 429 }) using (var site = new FakeSite { Later = code, DownPause = 60 }) { var r = await run(site, CancellationToken.None, new List<string>()); f.Check("linea finta: dice basta dopo il primo pezzo (" + code + "), quello gia misurato resta buono", !r.Refused && r.Busy == 60 && site.Gets == 2 && r.Up != null && !r.Up.Refused); }
                using (var site = new FakeSite { Up = 403 }) { var r = await run(site, CancellationToken.None, new List<string>()); f.Check("linea finta: rifiuta solo l'invio, lo scarico resta buono", !r.Refused && r.Busy == 60 && r.Up != null && r.Up.Refused && site.Posts == 1 && FullLine.Say(r)[0].StartsWith("Quando qualcuno scarica")); }
                FullLine.Wait = 1500; using (var site = new FakeSite { Mute = true }) { clock.Restart(); var r = await run(site, CancellationToken.None, new List<string>()); f.Check("linea finta: prende tutto e non risponde, non si resta appesi: " + clock.ElapsedMilliseconds + " ms", r.Up != null && r.Up.Refused && clock.ElapsedMilliseconds < 20000 && site.Posts == 1); } FullLine.Wait = wait;
                FullLine.UpTime = 2; using (var site = new FakeSite { UpPause = 400 }) { var r = await run(site, CancellationToken.None, new List<string>()); f.Check("linea finta: lenta a mandare, ci si ferma al tempo giusto e il conto vale: " + site.Taken, r.Up != null && !r.Up.Refused && r.Up.Busy == 200 && site.Taken < 5000000 && site.Posts == 1); } FullLine.UpTime = ut;
                using (var site = new FakeSite()) using (var halt = new CancellationTokenSource()) { var said = new List<string>(); var t = run(site, halt.Token, said); for (int i = 0; i < 200 && site.Given == 0; i++) await Task.Delay(50); halt.Cancel(); clock.Restart(); var r = await t; long at = clock.ElapsedMilliseconds; await Task.Delay(500); f.Check("linea finta: fermata a meta, si ferma subito: " + at + " ms", r.Stopped && r.Up == null && at < 4000 && site.Given < 100000000 && site.Posts == 0); }
                int port; { var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); } FullLine.From = "http://127.0.0.1:" + port + "/__down?bytes="; FullLine.To = "http://127.0.0.1:" + port + "/__up"; FullLine.Beat = p => 12; var off = await Task.Run(() => FullLine.Run(CancellationToken.None, x => { })); f.Check("linea finta: sito che non c'e", off.Refused && off.Up == null); FullLine.Beat = p => -1; off = await Task.Run(() => FullLine.Run(CancellationToken.None, x => { })); f.Check("linea finta: senza internet non parte niente", off.Refused && off.Up == null && FullLine.Say(off)[0].StartsWith("Non sono riuscito"));

                // ---- la pagina
                Func<string, Button> find = n => { var l = new List<Button>(); Buttons(page.Child, l); return l.LastOrDefault(b => n.Equals(b.Content) && b.IsVisible); }; Func<string> all = () => { var l = new List<TextBlock>(); Buttons(page.Child, l); return string.Join("\n", l.Where(t => t.IsVisible).Select(t => t.Text).ToArray()); }; Action<Button> press = b => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Inside(false); await Quiet(); Go("rete"); await Quiet(); await Task.Delay(1500); string text = all(); f.Check("pagina rete: dice quanto scarica, quanto manda e che non sono file suoi", text.Contains("100 MB") && text.Contains("massimo 20") && text.Contains("mai i tuoi file"));
                FullLine.Why = g => { Thread.Sleep(600); return FullLine.Not(g, new NetLink { Kind = NetKind.Mobile }, false); }; var go = find("Prova"); if (go != null) press(go); await Task.Delay(200); f.Check("pagina rete: mentre controlla lo dice, e il tasto e fermo", go != null && !go.IsEnabled && all().Contains("Guardo se si può fare")); for (int i = 0; i < 60 && filling; i++) await Task.Delay(50); await Task.Delay(100); f.Check("pagina rete: dal telefono non parte", go != null && all().Contains("Con questa rete non la faccio") && find("Prova") != null && find("Prova").IsEnabled && !filling); FullLine.Why = g => null;
                using (var site = new FakeSite())
                {
                    var t = run(site, new CancellationToken(true), new List<string>()); await t; go = find("Prova"); press(go); for (int i = 0; i < 100 && !all().Contains("Adesso scarico"); i++) await Task.Delay(50); f.Check("pagina rete: durante la prova si puo fermare", find("Ferma") != null && find("Prova") == null && filling && all().Contains("massimo 20") && !all().Contains("Passi dal telefono")); await f.Shot("97-linea-durante");
                    for (int i = 0; i < 400 && filling; i++) await Task.Delay(50); await Quiet(); f.Check("pagina rete: il risultato e la guida", all().Contains("Con la linea piena il tuo ritardo sale") && find("Cosa fare") != null && find("Prova") != null); find("Cosa fare").BringIntoView(); await Task.Delay(300); await f.Shot("97-linea-risultato");
                    press(find("Cosa fare")); await Asked(); await f.Shot("97-linea-guida"); f.Check("pagina rete: la guida si apre", asking != null); Answer(false); await Quiet();
                    long gave = site.Given; press(find("Prova")); for (int i = 0; i < 200 && site.Given == gave; i++) await Task.Delay(50); press(find("Ferma")); for (int i = 0; i < 100 && filling; i++) await Task.Delay(50); f.Check("pagina rete: Ferma ferma davvero", !filling && all().Contains("Prova fermata") && find("Prova") != null);
                    gave = site.Given; int posts = site.Posts; bool opened = false; FullLine.Gaming = () => opened; FullLine.UpTime = 30; site.UpPause = 400; press(find("Prova")); for (int i = 0; i < 200 && site.Given == gave; i++) await Task.Delay(50); opened = true; for (int i = 0; i < 100 && filling; i++) await Task.Delay(50); f.Check("pagina rete: se si apre un gioco si ferma da sola e lo dice", !filling && all().Contains("C'è un gioco aperto") && find("Prova") != null && find("Ferma") == null && site.Posts - posts < 4); FullLine.Gaming = () => false; FullLine.UpTime = ut; site.UpPause = 20;
                    gave = site.Given; press(find("Prova")); for (int i = 0; i < 200 && site.Given == gave; i++) await Task.Delay(50); Go("gioca"); for (int i = 0; i < 100 && filling; i++) await Task.Delay(50); f.Check("pagina rete: se si cambia pagina si ferma da sola", !filling && site.Given - gave < 100000000);
                }
            }
            finally { FullLine.From = from; FullLine.To = to; FullLine.Gaming = gaming; FullLine.Beat = beat; FullLine.Why = why; FullLine.DownTime = dt; FullLine.UpTime = ut; FullLine.Wait = wait; }
        }
    }
}
#endif
