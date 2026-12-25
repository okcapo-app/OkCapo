// OkCapo - la prova della linea piena: quanto sale il ritardo quando in casa qualcuno scarica, e quanto quando qualcuno manda file.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OkCapoApp
{
    // Parte solo se la persona preme il tasto. Scarica dati senza significato e ne manda altri fatti a caso qui: mai un file della persona.
    public static class FullLine
    {
        public const int DownPiece = 25000000, UpPiece = 5000000, Pieces = 4; // al massimo 100 MB scaricati e 20 mandati
        internal static int DownTime = 10, UpTime = 8, Wait = 6000; const int High = 30; // secondi, secondi e millesimi: le prove li accorciano. Da 30 millesimi in piu nel gioco si sente
        internal static string From = "https://speed.cloudflare.com/__down?bytes=", To = "https://speed.cloudflare.com/__up"; // le prove mettono un sito finto su questo PC
        public class Result { public double Calm, Busy = -1, Mbit; public bool Refused, TooFast, Stopped; public Result Up; public double Rise { get { return Busy - Calm; } } }

        static double Middle(List<double> l) { if (l.Count == 0) return -1; l.Sort(); return l[l.Count / 2]; }
        internal static Func<Ping, double> Beat = p => { try { var r = p.Send(IPAddress.Parse("1.1.1.1"), 1000, new byte[32]); return r.Status == IPStatus.Success ? r.RoundtripTime : 1000; } catch (Exception) { return -1; } };
        static double Quiet(Ping p, int times, CancellationToken stop) { var l = new List<double>(); Beat(p); for (int i = 0; i < times && !stop.IsCancellationRequested; i++) { double b = Beat(p); if (b >= 0) l.Add(b); stop.WaitHandle.WaitOne(150); } return Middle(l); }

        // Un verso della linea che si riempie. Some = almeno un pezzo e andato bene; Full = fermati noi, perche il tempo era finito.
        class Flow { public long Bytes; public double Began = -1, Ended; public volatile bool End, No, Some, Full; public volatile HttpWebRequest Now; public readonly Stopwatch Clock = Stopwatch.StartNew(); public void Add(int n) { if (Began < 0) Began = Clock.Elapsed.TotalSeconds; Bytes += n; } }
        static HttpWebRequest Ask(string where) { var q = (HttpWebRequest)WebRequest.Create(where); q.UserAgent = "OkCapo"; q.Timeout = Wait; q.ReadWriteTimeout = Wait; q.AllowAutoRedirect = false; return q; }
        static void Down(Flow f, CancellationToken stop)
        {
            var b = new byte[65536];
            for (int k = 0; k < Pieces && f.Clock.Elapsed.TotalSeconds < DownTime - 2 && !stop.IsCancellationRequested; k++)
            {
                var q = Ask(From + DownPiece.ToString(CultureInfo.InvariantCulture)); f.Now = q;
                using (var a = (HttpWebResponse)q.GetResponse()) using (var s = a.GetResponseStream())
                {
                    if (a.StatusCode != HttpStatusCode.OK) { f.No = !f.Some; return; } int n; while ((n = s.Read(b, 0, b.Length)) > 0) { f.Add(n); if (f.Bytes >= 1000000) f.Some = true; if (f.Clock.Elapsed.TotalSeconds > DownTime || stop.IsCancellationRequested || f.Bytes > (long)DownPiece * Pieces) { f.Full = true; q.Abort(); return; } }
                }
            }
        }
        static void Send(Flow f, CancellationToken stop)
        {
            var b = new byte[65536]; using (var luck = new RNGCryptoServiceProvider()) luck.GetBytes(b);
            for (int k = 0; k < Pieces && f.Clock.Elapsed.TotalSeconds < UpTime && !stop.IsCancellationRequested; k++)
            {
                // Senza queste due righe .NET terrebbe tutto in memoria prima di mandarlo, e il conto sarebbe falso.
                var q = Ask(To); q.Method = "POST"; q.ContentType = "text/plain;charset=UTF-8"; q.ContentLength = UpPiece; q.AllowWriteStreamBuffering = false; q.ServicePoint.Expect100Continue = false; f.Now = q;
                using (var s = q.GetRequestStream())
                    for (int left = UpPiece, at = 0; left > 0;)
                    {
                        if (f.Clock.Elapsed.TotalSeconds > UpTime || stop.IsCancellationRequested) { f.Full = true; q.Abort(); return; }
                        int n = Math.Min(left, 16384); s.Write(b, at, n); f.Add(n); left -= n; at = (at + n) % b.Length;
                    }
                using (var a = (HttpWebResponse)q.GetResponse()) if (a.StatusCode != HttpStatusCode.OK) { f.No = !f.Some; return; } f.Some = true;
            }
        }
        // Riempie un verso e intanto guarda il ritardo.
        static Result Fill(Ping p, double calm, Action<Flow, CancellationToken> work, int limit, CancellationToken stop)
        {
            var r = new Result { Calm = calm }; var busy = new List<double>(); var f = new Flow();
            var t = Task.Run(() => { try { work(f, stop); } catch (Exception) { if (!f.Some && !f.Full) f.No = true; } finally { f.Ended = f.Clock.Elapsed.TotalSeconds; f.End = true; } });
            while (!f.End && !stop.IsCancellationRequested && f.Clock.Elapsed.TotalSeconds < limit + 4) { double b = Beat(p); if (b >= 0 && f.Began >= 0 && f.Clock.Elapsed.TotalSeconds > f.Began + 0.4) busy.Add(b); stop.WaitHandle.WaitOne(100); }
            bool stuck = !f.End && !stop.IsCancellationRequested; var q = f.Now; if (!f.End && q != null) try { q.Abort(); } catch (Exception) { }
            t.Wait(3000); r.Stopped = stop.IsCancellationRequested; r.Refused = f.No || stuck && !f.Some || f.Bytes == 0; r.Mbit = f.Began < 0 ? 0 : f.Bytes * 8 / 1e6 / Math.Max(0.05, (f.End ? f.Ended : f.Clock.Elapsed.TotalSeconds) - f.Began);
            r.TooFast = !r.Refused && !r.Stopped && busy.Count < 5; if (!r.TooFast) r.Busy = Middle(busy); return r;
        }
        // tell = a che punto e, da dire alla persona.
        public static Result Run(CancellationToken stop, Action<string> tell)
        {
            using (var p = new Ping())
            {
                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch (NotSupportedException) { }
                tell("Guardo il ritardo a linea libera…"); double calm = Quiet(p, 12, stop); if (stop.IsCancellationRequested) return new Result { Stopped = true }; if (calm < 0 || calm >= 1000) return new Result { Calm = calm, Refused = true };
                tell("Adesso scarico…"); var r = Fill(p, calm, Down, DownTime, stop); if (r.Refused || r.Stopped) return r; // se il servizio dice di no non si insiste
                // Prima di mandare si aspetta che la linea si svuoti. Vale il ritardo piu basso dei due: se intanto qualcuno scarica, quello di adesso e gia alto.
                stop.WaitHandle.WaitOne(1200); double again = Quiet(p, 6, stop); if (stop.IsCancellationRequested) { r.Stopped = true; return r; }
                tell("Adesso mando dati a caso…"); r.Up = Fill(p, again >= 0 ? Math.Min(calm, again) : calm, Send, UpTime, stop); r.Stopped = r.Up.Stopped; return r;
            }
        }

        static string N(double v) { return v.ToString("0", CultureInfo.GetCultureInfo("it-IT")); }
        static bool Sent(Result u) { return u != null && !u.Refused && (u.TooFast || u.Busy >= 0); }
        // Il ritardo sale abbastanza da sentirsi: allora serve la guida al router.
        internal static bool Bad(Result r) { return r != null && !r.Stopped && !r.Refused && (!r.TooFast && r.Busy >= 0 && r.Rise >= High || Sent(r.Up) && !r.Up.TooFast && r.Up.Rise >= High); }
        internal static string[] Say(Result r)
        {
            if (r.Stopped) return new[] { "Prova fermata", "Quando vuoi la rifai." }; if (r.Refused || r.Busy < 0 && !r.TooFast) return new[] { "Non sono riuscito a provare", "Il servizio non ha risposto. Riprova fra qualche minuto." };
            var u = r.Up; bool sent = Sent(u), down = !r.TooFast && r.Rise >= High, up = sent && !u.TooFast && u.Rise >= High;
            string n = r.TooFast ? "Scaricando va a " + N(r.Mbit) + " Mbit al secondo: non riesco a riempirla." : "Da " + N(r.Calm) + " a " + N(r.Busy) + " millesimi mentre scaricavo" + (sent && !u.TooFast ? ", da " + N(u.Calm) + " a " + N(u.Busy) + " mentre mandavo." : ".");
            if (u != null) n += !sent ? " Mandando non sono riuscito a provare: il servizio non ha risposto." : u.TooFast ? " Mandando va a " + N(u.Mbit) + " Mbit al secondo: non riesco a riempirla." : r.TooFast ? " Da " + N(u.Calm) + " a " + N(u.Busy) + " millesimi mentre mandavo." : "";
            if (!down && !up)
            {
                if (r.TooFast && sent && u.TooFast) n = "Va a " + N(r.Mbit) + " Mbit al secondo scaricando e a " + N(u.Mbit) + " mandando.";
                if (r.TooFast && (!sent || u.TooFast)) return new[] { "La tua linea è troppo veloce per riempirla", n + " È difficile che qualcuno in casa ti rovini la partita." };
                return new[] { r.TooFast ? "Il ritardo resta basso" : "Anche con la linea piena il ritardo resta basso", n + (u != null && !sent ? " Per scaricare va bene così." : " Va bene così.") };
            }
            string then = down && up ? "Mentre giochi ferma download, copie nel cloud e dirette, anche degli altri in casa." : down ? "Mentre giochi ferma gli aggiornamenti e i download, anche degli altri in casa." : "Succede quando partono foto, video, copie nel cloud o una diretta. Mentre giochi mettili in pausa, anche sui telefoni di casa.";
            return new[] { down && up ? "Con la linea piena il tuo ritardo sale" : down ? "Quando qualcuno scarica, il tuo ritardo sale" : "Quando qualcuno manda file, il tuo ritardo sale", n + " " + then + " Per risolvere davvero si guarda il router." };
        }

        // ---- quando non si fa
        [ComImport, Guid("DCB00008-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICost { [PreserveSig] int GetCost(out uint cost, IntPtr where); }
        // Windows sa se la rete e "a consumo", per esempio con il telefono usato come modem. Se non risponde vale no.
        public static bool Metered() { object m = null; try { m = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"))); uint c; return ((ICost)m).GetCost(out c, IntPtr.Zero) == 0 && Paid(c); } catch (Exception) { return false; } finally { if (m != null) Marshal.ReleaseComObject(m); } }
        internal static Func<bool, string[]> Why = Real; // le prove ne mettono uno finto
        static string[] Real(bool playing) { NetLink n; try { n = Net.Current(); } catch (Exception) { n = new NetLink { Kind = NetKind.Other }; } return Not(playing || Gaming(), n, Metered()); }
        // Un gioco con la finestra aperta, anche se OkCapo non lo sta seguendo: il guardiano puo essere spento. Lontano dalla finestra: guarda tutti i programmi aperti.
        internal static Func<bool> Gaming = () =>
        {
            if (Round.Busy || Turbo.Elsewhere) return true;
            try
            {
                int here; using (var me = Process.GetCurrentProcess()) here = me.SessionId; var l = Game.PidsOf("minecraft");
                foreach (var p in Process.GetProcesses()) using (p) try { if (p.SessionId == here && Plays(p.ProcessName, Game.PathOf(p.Id))) l.Add(p.Id); } catch (Exception) { } // chiuso proprio adesso
                return l.Count > 0 && Native.Windows(l).Count > 0;
            }
            catch (Exception) { return false; }
        };
        internal static bool Plays(string name, string path) { return Regex.IsMatch(name ?? "", @"^(FiveM|RedM|RobloxPlayer|Minecraft\.Windows|FortniteClient|RocketLeague|cs2$)", RegexOptions.IgnoreCase) || Game.IsHome(path); }
        internal static bool Paid(uint cost) { return (cost & 6) != 0; } // 2 = a quota, 4 = si paga quanto si usa
        // Perche adesso non si puo fare. null = si puo.
        internal static string[] Not(bool game, NetLink link, bool metered)
        {
            if (game) return new[] { "C'è un gioco aperto", "La prova riempie la linea e ti rovinerebbe la partita. Falla quando hai finito." };
            if (link == null) return new[] { "Il PC non è collegato a internet", "Controlla il cavo o il Wi-Fi, poi riprova." };
            return link.Kind == NetKind.Mobile || metered ? new[] { "Con questa rete non la faccio", "Passi dal telefono, o da una rete che Windows segna “a consumo”: la prova userebbe fino a 120 MB dei tuoi dati." } : null;
        }
        // La guida: cosa cercare nel router. OkCapo non lo tocca.
        internal static string[] Router(string address)
        {
            return new[] {
                (address != null ? "Si apre nel browser la pagina del tuo router, all'indirizzo " + address + "." : "Apri il browser e scrivi l'indirizzo che trovi sull'etichetta sotto il router.") + " Prima di cambiare qualcosa fai una foto alla pagina: così puoi tornare indietro.",
                "Cerca una voce che si chiama “SQM”, “CAKE”, “fq_codel” o “QoS intelligente”. Se trovi solo “QoS” può essere un'altra cosa, e non servire.",
                "Accendila. Se ti chiede la velocità, scrivi circa il 90% di quella vera della tua linea, sia per scaricare sia per mandare: la trovi con “Quanto è veloce la linea?”.",
                "Rifai questa prova. I download saranno un po' più lenti: è il prezzo. Se il ritardo non cambia, rimetti com'era.",
                "Se il tuo router non ha quella voce, resta il modo semplice: mentre giochi, download e copie nel cloud in pausa, anche sugli altri PC e telefoni di casa." };
        }
    }
}
