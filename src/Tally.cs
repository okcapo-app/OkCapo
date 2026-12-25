using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace OkCapoApp
{
    // Il conteggio anonimo. Esiste solo per chi ha risposto si alla domanda.
    // Esce soltanto: un numero a caso creato apposta, la versione, se c'e un profilo, il giorno e i minuti d'uso.
    // Mai nickname, password, nome del PC o risultati dei controlli. Chi cambia idea viene cancellato anche dall'altra parte.
    public static class Tally
    {
        // Vuoto = il conteggio non esiste: OkCapo non lo chiede e non manda niente.
        const string Address = "https://conteggio.okcapo.workers.dev";
        const string DayForm = "yyyy-MM-dd"; const int KeepDays = 35;
        static readonly object gate = new object(); static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static string Site
        {
            get
            {
#if PROVA
                return Environment.GetEnvironmentVariable("OKCAPO_CONTA") ?? "";
#else
                return Address;
#endif
            }
        }
        public static bool Possible { get { return Site.Length > 0; } }
        public static bool Asked { get { return Store.Pref("conta", "").Length > 0; } }
        public static bool On { get { return Possible && Store.Pref("conta", "") == "si"; } }

        class DayUse { public string Day; public int Seconds, Sent; public int Minutes { get { return Math.Min(1440, (Seconds + 30) / 60); } } }
        static List<DayUse> Read()
        {
            var l = new List<DayUse>();
            foreach (var x in Store.Pref("conta-giorni", "").Split('|'))
            {
                var p = x.Split(':'); int s, m; DateTime d;
                if (p.Length == 3 && DateTime.TryParseExact(p[0], DayForm, Inv, DateTimeStyles.None, out d) && int.TryParse(p[1], NumberStyles.None, Inv, out s) && int.TryParse(p[2], NumberStyles.AllowLeadingSign, Inv, out m)) l.Add(new DayUse { Day = p[0], Seconds = s, Sent = m });
            }
            return l;
        }
        static void Write(List<DayUse> l) { Store.SetPref("conta-giorni", l.Count == 0 ? null : string.Join("|", l.Select(x => x.Day + ":" + x.Seconds.ToString(Inv) + ":" + x.Sent.ToString(Inv)).ToArray())); }

        public static void Answer(bool yes)
        {
            lock (gate)
            {
                if (yes)
                {
                    if (Store.Pref("conta-numero", "").Length != 32) { var b = new byte[16]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); Store.SetPref("conta-numero", BitConverter.ToString(b).Replace("-", "").ToLowerInvariant()); }
                    Store.SetPref("conta", "si"); Used(0); return;
                }
                Store.SetPref("conta", "no"); string id = Store.Pref("conta-numero", "");
                if (id.Length == 32) { string old = Store.Pref("conta-cancella", ""); Store.SetPref("conta-cancella", old.Length == 0 ? id : old + "|" + id); }
                Store.SetPref("conta-numero", null); Store.SetPref("conta-giorni", null);
            }
        }
        // Aggiunge tempo d'uso a oggi. Con zero segna soltanto che oggi l'app e stata aperta.
        public static void Used(int seconds)
        {
            if (!On) return;
            lock (gate)
            {
                string today = DateTime.Now.ToString(DayForm, Inv), old = DateTime.Now.AddDays(-KeepDays).ToString(DayForm, Inv); var l = Read(); l.RemoveAll(x => string.CompareOrdinal(x.Day, old) < 0);
                var d = l.FirstOrDefault(x => x.Day == today); if (d == null) l.Add(d = new DayUse { Day = today, Sent = -1 }); else if (seconds == 0) return;
                d.Seconds = Math.Min(86400, d.Seconds + seconds); Write(l);
            }
        }
        // Manda quello che manca. Si puo ripetere senza contare due volte: ogni giorno porta il totale, non l'aggiunta.
        public static bool Send()
        {
            if (!Possible) return true;
            foreach (var id in Store.Pref("conta-cancella", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Post("{\"cancella\":true,\"id\":\"" + id + "\"}")) return false;
                lock (gate) Store.SetPref("conta-cancella", Rest(id));
            }
            if (!On) return true; string me = Store.Pref("conta-numero", ""); if (me.Length != 32) return true;
            var v = Assembly.GetExecutingAssembly().GetName().Version; string today = DateTime.Now.ToString(DayForm, Inv); List<DayUse> todo; lock (gate) todo = Read();
            foreach (var d in todo.Where(x => x.Minutes != x.Sent))
            {
                int m = d.Minutes;
                if (!Post("{\"id\":\"" + me + "\",\"v\":\"" + v.Major.ToString(Inv) + "." + v.Minor.ToString(Inv) + "\",\"p\":" + (Profile.Exists ? "1" : "0") + ",\"d\":\"" + d.Day + "\",\"m\":" + m.ToString(Inv) + "}")) return false;
                lock (gate) { if (Store.Pref("conta-numero", "") != me) return true; var l = Read(); var x = l.FirstOrDefault(y => y.Day == d.Day); if (x != null) { x.Sent = m; l.RemoveAll(y => y.Day != today && y.Sent == y.Minutes); Write(l); } }
            }
            return true;
        }
        static string Rest(string gone) { var l = Store.Pref("conta-cancella", "").Split('|').Where(x => x.Length > 0 && x != gone).ToArray(); return l.Length == 0 ? null : string.Join("|", l); }

        static bool Post(string json) { int code; return Talk("POST", "/conta", json, null, out code) != null; }
        // Un solo indirizzo, cifrato, senza biscotti e senza seguire deviazioni. Se non risponde si riprova un'altra volta, in silenzio.
        internal static string Talk(string method, string path, string body, string key, out int code)
        {
            code = 0; Uri u; if (!Uri.TryCreate(Site + path, UriKind.Absolute, out u) || !(u.Scheme == "https" || u.IsLoopback)) return null;
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; // senza dirlo, un programma fatto cosi userebbe una cifratura vecchia
                var r = (HttpWebRequest)WebRequest.Create(u); r.Method = method; r.Timeout = r.ReadWriteTimeout = 8000; r.AllowAutoRedirect = false; r.UserAgent = "OkCapo"; r.KeepAlive = false; r.ServicePoint.Expect100Continue = false;
                if (key != null) r.Headers["Authorization"] = "Bearer " + key;
                if (body != null) { var b = Encoding.UTF8.GetBytes(body); r.ContentType = "application/json"; r.ContentLength = b.Length; using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); }
                using (var a = (HttpWebResponse)r.GetResponse()) { code = (int)a.StatusCode; if (code < 200 || code > 299) return null; using (var t = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) { var buf = new char[262144]; int n = t.ReadBlock(buf, 0, buf.Length); return new string(buf, 0, n); } }
            }
            catch (WebException e) { var a = e.Response as HttpWebResponse; if (a != null) { code = (int)a.StatusCode; a.Close(); } return null; }
            catch (IOException) { return null; }
            catch (ProtocolViolationException) { return null; }
        }
        // Alla chiusura la finestra sparisce subito; il programma aspetta al massimo un paio di secondi.
        public static void Goodbye() { if (On || Store.Pref("conta-cancella", "").Length > 0) { var t = new Thread(() => { try { Send(); } catch (Exception e) { Store.Log("ERRORE conteggio: " + e.Message); } }) { IsBackground = true }; t.Start(); t.Join(2500); } }

        [StructLayout(LayoutKind.Sequential)] struct Input { public uint Size, Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input i);
        internal static bool SomeoneThere() { var i = new Input { Size = 8 }; return GetLastInputInfo(ref i) && unchecked((uint)Environment.TickCount - i.Time) < 180000; }
    }

    public partial class MainUi
    {
        DispatcherTimer counting;
        // La spunta nella pagina di ingresso: parte vuota, e chi non la mette usa l'app lo stesso.
        CheckBox CountTick(Panel p)
        {
            if (!Tally.Possible) return null;
            var t = T("Conta anche me: chi ha fatto OkCapo riceve solo un numero a caso, la versione, che ho un profilo e quanto la uso. Niente nomi.", 12.5, "Muted", false); t.TextWrapping = TextWrapping.Wrap;
            var c = new CheckBox { Style = S("Tick"), Content = t, IsChecked = Tally.On, Margin = Gap(0, 12, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(c, t.Text); p.Children.Add(c); return c;
        }
        void StartCounting()
        {
            if (counting != null || !Tally.Possible) return; int tick = 0; Tally.Used(0); SendCount();
            counting = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            counting.Tick += (s, e) => { if (Win.IsActive && Win.WindowState != WindowState.Minimized && Tally.SomeoneThere()) Tally.Used(30); if (++tick % 40 == 0) SendCount(); }; counting.Start();
        }
        static void SendCount() { Task.Run(() => { try { Tally.Send(); } catch (Exception e) { Store.Log("ERRORE conteggio: " + e.Message); } }); }
        void CountRow(Panel card)
        {
            if (!Tally.Possible) return;
            Row(card, "Conta anche me", "Manda a chi ha fatto OkCapo solo un numero a caso, la versione, se hai un profilo, i giorni e i minuti d'uso. Se lo spegni, cancello anche quello che avevo mandato.", Toggle("Conta anche me", Tally.On, on => { Tally.Answer(on); Tally.Send(); return null; }, () => Tally.On, on => on ? "Grazie: da oggi ti conto." : "Non ti conto più."));
        }
    }
}
