using System;
using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace OkCapoApp
{
    // Guarda se nella pagina ufficiale c'e una versione piu nuova, al massimo una volta al giorno. Lo dice e basta:
    // scaricare e installare e compito di Renew.cs, al clic o da sola se la persona ha detto si. Chiede solo "qual e l'ultima versione?", senza dire niente di questo PC.
    public static class Latest
    {
        public const string Page = "https://github.com/okcapo-app/OkCapo/releases/latest";
        // "" = mai detto alla persona: finche non lo sa non parte nessuna richiesta. "si" o "no" = la sua scelta.
        public static string Wish { get { return Store.Pref("versione-avviso", ""); } set { Store.SetPref("versione-avviso", value); } }
        public static bool On { get { return Wish == "si"; } }
        // Si aggiorna da sola? "" = mai chiesto, "si" o "no" = la sua scelta. Senza l'avviso acceso non vale.
        public static string Alone { get { return Store.Pref("versione-da-sola", ""); } set { Store.SetPref("versione-da-sola", value); } }
        public static bool Self { get { return On && Alone == "si"; } }
        public static Version Mine { get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor); } }

        // La pagina risponde con l'indirizzo dell'ultima versione. Vale solo se e esattamente la nostra pagina con due numeri: tutto il resto si ignora.
        internal static Version Read(string place)
        {
            var m = Regex.Match(place ?? "", @"\Ahttps://github\.com/okcapo-app/OkCapo/releases/tag/v([0-9]{1,2})\.([0-9]{1,2})\z"); return m.Success ? new Version(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) : null;
        }
        static Version Known { get { var m = Regex.Match(Store.Pref("versione-nuova", ""), @"\A([0-9]{1,2})\.([0-9]{1,2})\z"); return m.Success ? new Version(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) : null; } }
        public static Version Newer { get { if (!On) return null; var v = Known; return v != null && v > Mine ? v : null; } }

#if PROVA
        internal static Func<string> Ask = () => null; // le prove non vanno su internet
#else
        internal static Func<string> Ask = Web;
#endif
        static DateTime tried; static readonly object gate = new object();
        // Una richiesta riuscita al giorno; se non riesce si riprova dopo tre ore.
        public static void Look()
        {
            if (!On) return;
            lock (gate)
            {
                DateTime last, now = DateTime.UtcNow; if (DateTime.TryParse(Store.Pref("versione-guardata", ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out last) && last <= now && now - last < TimeSpan.FromHours(20)) return;
                if (tried != default(DateTime) && now >= tried && now - tried < TimeSpan.FromHours(3)) return; tried = now;
                Fetch(now);
            }
        }
        static Version Fetch(DateTime now)
        {
            string at = Ask(); if (at == null) return null; Store.SetPref("versione-guardata", now.ToString("o", CultureInfo.InvariantCulture)); var v = Read(at); if (v != null) { if (!v.Equals(Known)) Store.SetPref("versione-vista", now.ToString("o", CultureInfo.InvariantCulture)); Store.SetPref("versione-nuova", v.ToString(2)); } return v;
        }
        // Subito, perche la persona ha premuto "Cerca adesso": vale anche con l'avviso spento. null = GitHub non ha risposto.
        public static Version Search() { lock (gate) { tried = DateTime.UtcNow; return Fetch(tried); } }
        // Quando si e guardato l'ultima volta. MinValue = mai.
        public static DateTime Seen { get { DateTime d; return DateTime.TryParse(Store.Pref("versione-guardata", ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out d) && d <= DateTime.UtcNow ? d.ToLocalTime() : DateTime.MinValue; } }
        // Uscita da piu di tre giorni e ancora senza firma: di solito si firma in pochi minuti. Allora si torna alla pagina, o chi ha OkCapo resterebbe fermo.
        internal static bool Stale { get { DateTime at; return DateTime.TryParse(Store.Pref("versione-vista", ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at) && DateTime.UtcNow - at > TimeSpan.FromDays(3); } }
        // Da quanto si vede la versione nuova. Se l'ora del PC e tornata indietro si riparte da adesso.
        internal static TimeSpan Since(DateTime now)
        {
            DateTime at; if (DateTime.TryParse(Store.Pref("versione-vista", ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at) && at <= now) return now - at;
            Store.SetPref("versione-vista", now.ToString("o", CultureInfo.InvariantCulture)); return TimeSpan.Zero;
        }
        internal static void Forget() { lock (gate) tried = default(DateTime); }
        // Niente = nessuna risposta, si riprova piu tardi. Una risposta qualsiasi, anche strana, vale come la richiesta di oggi.
        // Solo l'intestazione, cifrata, senza biscotti e senza seguire la deviazione: il corpo della pagina non serve.
        internal static string Web()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; var r = (HttpWebRequest)WebRequest.Create(Page); r.Method = "HEAD"; r.Timeout = r.ReadWriteTimeout = 8000; r.AllowAutoRedirect = false; r.UserAgent = "OkCapo"; r.KeepAlive = false;
                using (var a = (HttpWebResponse)r.GetResponse()) return (int)a.StatusCode == 302 ? a.Headers["Location"] ?? "" : "";
            }
            catch (WebException e) { if (e.Response == null) return null; e.Response.Close(); return ""; }
            catch (System.IO.IOException) { return null; }
            catch (ProtocolViolationException) { return null; }
        }
    }

    public partial class MainUi
    {
        // Sopra il nome, nel menu: compare solo quando c'e una versione nuova.
        UIElement Fresh()
        {
            var v = Latest.Newer; if (v == null) return null; var col = new StackPanel { Margin = Gap(0, 8, 0, 8) }; var i = Icon("\uE896", 21, "Now"); i.HorizontalAlignment = HorizontalAlignment.Center; col.Children.Add(i);
            col.Children.Add(new TextBlock { Text = "Nuova " + v.ToString(2), FontSize = 14, Foreground = B("Now"), Margin = Gap(0, 7, 0, 0), MaxWidth = 84, HorizontalAlignment = HorizontalAlignment.Center });
            var b = Btn("", "Riga", () => Offer(v)); b.Padding = Gap(2, 0, 2, 0); b.Content = col; b.HorizontalContentAlignment = HorizontalAlignment.Center; AutomationProperties.SetName(b, "È uscita OkCapo " + v.ToString(2) + ", scaricala"); return b;
        }
        bool searching;
        // Il pulsante "Cerca adesso" nelle Impostazioni.
        async Task Search()
        {
            if (searching) return; searching = true; Say("Chiedo a GitHub qual è l'ultima versione…", null); Version v; try { v = await Task.Run(() => Latest.Search()); } finally { searching = false; } ShowWho(); if (Here == "impostazioni" || Here == "storia") { double at = scroll.VerticalOffset; Go(Here); scroll.ScrollToVerticalOffset(at); }
            if (v == null) Say("GitHub non mi ha risposto. Controlla internet e riprova tra poco.", false); else if (v > Latest.Mine) { Say("È uscita OkCapo " + v.ToString(2) + ".", true); await Offer(v); } else Say("Hai già l'ultima: OkCapo " + Latest.Mine.ToString(2) + ".", true);
        }
        async Task Offer(Version v)
        {
            if (Renew.Ready) await Refresh(v); else await ByHand(v, "Tu hai la " + Latest.Mine.ToString(2) + ".");
        }
        async Task ByHand(Version v, string why)
        {
            if (await Ask("È uscita OkCapo " + v.ToString(2), why + " Ti apro la pagina ufficiale e chiudo questa finestra. Scarica lo zip, estrailo e apri OkCapo.exe: ti chiederà lei se mettersi al posto di questa. Profilo, modifiche e partite restano.", "Apri la pagina", false, "Non ora")) { Launch(Latest.Page); Win.Close(); } // con questa finestra aperta la copia nuova non partirebbe
        }
        // Con un clic. Mentre si gioca no: fermerebbe il guardiano che tiene il PC preparato.
        async Task Refresh(Version v)
        {
            if (playing || ending || Turbo.Elsewhere) { Say("Stai giocando: aggiorno OkCapo quando hai finito.", null); return; }
            if (!await Ask("Aggiorno OkCapo alla " + v.ToString(2) + "?", "Tu hai la " + Latest.Mine.ToString(2) + ". La scarico da GitHub, meno di 1 MB, controllo la firma di chi fa OkCapo e la metto al posto di questa. La finestra si chiude e si riapre da sola. Profilo, modifiche e partite restano.", "Aggiorna", false, "Non ora")) return;
            if (Busy()) return; if (playing || ending || Turbo.Elsewhere) { Say("Stai giocando: aggiorno OkCapo quando hai finito.", null); return; } working = renewing = true; Say("Scarico e controllo la versione nuova…", null); bool late = false;
            try
            {
                var c = await Task.Run(() => Renew.Fetch(v)); if (playing || ending || Turbo.Elsewhere) { Say("Stai giocando: aggiorno OkCapo quando hai finito.", null); return; } // il gioco puo essere partito intanto
                await Task.Run(() => Renew.Open(c));
            }
            catch (Renew.Late e) { Say(e.Message, null); late = Latest.Stale; if (!late) return; } catch (Friendly e) { Say(e.Message, false); return; } finally { working = renewing = false; }
            if (late) await ByHand(v, "La " + v.ToString(2) + " è uscita da qualche giorno, ma non si può aggiornare con un clic."); else Win.Close();
        }
        bool renewing; // sto aggiornando: intanto non si parte a giocare
        // Chi aveva gia OkCapo sceglie qui, prima della prima richiesta. Se chiude senza rispondere si richiede la volta dopo.
        async Task MayLook()
        {
            if (asking != null) return; bool fresh = Latest.Wish.Length == 0, can = Renew.Ready && Latest.Alone.Length == 0; if (!fresh && !(can && Latest.On)) return; bool yes;
            if (can) yes = await Ask("Mi aggiorno da sola?", "Una volta al giorno guardo la pagina di OkCapo su GitHub. Se c'è una versione nuova la scarico da lì, controllo la firma di chi fa OkCapo e la metto al posto di questa: solo a finestra chiusa e mai mentre giochi. Profilo, modifiche e partite restano. Non mando niente del tuo PC: GitHub vede solo il tuo indirizzo internet, come ogni sito. Si cambia quando vuoi in Impostazioni.", "Sì, fai da sola", false, fresh ? "No, grazie" : "No, avvisami soltanto");
            else yes = await Ask("Ti avviso quando esce una versione nuova?", "Una volta al giorno guardo la pagina di OkCapo su GitHub e, se è uscita, te lo dico. Se aggiornare lo decidi tu. Non mando niente del tuo PC: GitHub vede solo il tuo indirizzo internet, come ogni sito. Si cambia quando vuoi in Impostazioni.", "Sì, avvisami", false, "No, grazie");
            if (can) Latest.Alone = yes ? "si" : "no"; if (fresh) Latest.Wish = yes ? "si" : "no"; if (yes) await Task.Run(() => LookForNew());
        }
        // Fuori dal filo della finestra. Se c'e una novita compare il pulsante nel menu.
        void LookForNew() { try { var had = Latest.Newer; Latest.Look(); if (!Equals(had, Latest.Newer)) Win.Dispatcher.BeginInvoke(new Action(ShowWho)); } catch (Exception e) { Plain(e); } }
        // Aperta da una cartella e piu nuova di quella installata: si offre di prenderne il posto, con un pulsante.
        async Task Replace()
        {
            var old = Installer.Version; if (Installer.RunningInstalled || old == null || !(Latest.Mine > old)) return;
            if (!await Ask("Metto la " + Latest.Mine.ToString(2) + " al posto della " + old.ToString(2) + "?", "Su questo PC è installata OkCapo " + old.ToString(2) + ". Questa è più nuova. Profilo, modifiche e partite restano.", "Aggiorna", false, "Non ora")) return;
            if (Busy()) return; working = true; Say("Aggiorno OkCapo…", null); try { await Task.Run(() => Installer.Install()); } finally { working = false; } Say("Fatto: adesso hai OkCapo " + Latest.Mine.ToString(2) + ". La apri dal desktop o dal menu Start.", true);
        }
    }
}
