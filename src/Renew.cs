using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace OkCapoApp
{
    // L'aggiornamento. Parte dal pulsante, oppure da solo se la persona ha detto si: allora lo fa il guardiano, a finestra chiusa. Mai mentre si gioca.
    // 1. Legge dalla pagina di OkCapo un foglietto con versione, misura e impronta, firmato da chi fa OkCapo.
    // 2. Controlla la firma con la chiave pubblica scritta qui sotto. Quella che firma sta solo sul PC di chi fa OkCapo, chiusa da Windows.
    // 3. Scarica lo zip, lo confronta con il foglietto prima ancora di aprirlo, tira fuori il programma e confronta anche quello.
    // 4. Apre la copia nuova, che aspetta la chiusura di questa e si mette al suo posto.
    // Se un passaggio non torna si ferma, e la copia che c'e resta com'e. Una versione uguale o piu vecchia non si mette mai.
    public static class Renew
    {
        internal sealed class Sheet { public Version V; public int Zip, Exe; public string ZipSum, ExeSum; }
        internal class Late : Friendly { public Late(string m) : base(m) { } } // uscita ma non ancora firmata
        internal sealed class Away : Friendly { public Away(string m) : base(m) { } } // manca internet
        internal sealed class Copy { public string File, Sum; public Version V; }
        public const string Place = "https://raw.githubusercontent.com/okcapo-app/OkCapo/main/aggiornamento.txt";
        internal static string Pack(Version v) { return "https://github.com/okcapo-app/OkCapo/releases/download/v" + v.ToString(2) + "/OkCapo.zip"; }
        const string Public = "qmaiGg+T3UgS3yhNnPqbTZiwRVxP5Yh7miikl8TI25z+wVMB+3dNXQzLBPoCtpYq7TLasxrAhoQx3AkTzdhbgw=="; // chiave pubblica, curva P-256. Vuota = niente aggiornamento con un clic: si apre la pagina, come prima
#if PROVA
        internal static Func<Version, Copy> Mock; internal static string Key = Public; internal static bool Pretend; internal static Func<string, int, byte[]> Get = (u, n) => { throw new WebException("le prove non vanno su internet"); };
#else
        const string Key = Public; const bool Pretend = false; static readonly Func<string, int, byte[]> Get = Web;
#endif
        // Chi si costruisce una copia sua non se la fa sostituire da quella pubblicata. La copia con la pagina in piu si riconosce da qui, anche dal guardiano che non apre la finestra.
#if PROVA
        internal static bool Off;
#else
        internal static bool Off = typeof(Renew).Assembly.GetType("OkCapoApp.MainUi+Totals") != null;
#endif
        public static bool Ready { get { return Key.Length > 0 && !Off && (Pretend || Installer.RunningInstalled); } }

        const string Torn = "Mi fermo: l'aggiornamento non è quello firmato da chi fa OkCapo. La tua resta com'è. Non scaricarla nemmeno a mano, e avvisa chi te l'ha data.";
        const int Most = 30 << 20; // oltre questa misura non e OkCapo

        // ---- il foglietto ------------------------------------------------------------
        // Una forma sola, riga per riga. La firma vale per tutto quello che la precede.
        static readonly Regex Shape = new Regex(@"\AOKCAPO AGGIORNAMENTO 1\nversione ([1-9][0-9]?\.[0-9]{1,2})\nzip ([1-9][0-9]{0,7}) ([0-9a-f]{64})\nprogramma ([1-9][0-9]{0,7}) ([0-9a-f]{64})\nfirma ([A-Za-z0-9+/]{86}==)\n\z", RegexOptions.CultureInvariant);
        internal static Sheet Read(byte[] page, string key)
        {
            if (page == null || page.Length > 1000 || page.Any(b => b > 126)) return null;
            string t = Encoding.ASCII.GetString(page); var m = Shape.Match(t); if (!m.Success) return null;
            if (!Signed(Encoding.ASCII.GetBytes(t.Substring(0, m.Groups[6].Index - "firma ".Length)), Convert.FromBase64String(m.Groups[6].Value), key)) return null;
            Func<int, int> n = i => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture); var s = new Sheet { V = Version.Parse(m.Groups[1].Value), Zip = n(2), ZipSum = m.Groups[3].Value, Exe = n(4), ExeSum = m.Groups[5].Value };
            return s.Zip > Most || s.Exe > Most ? null : s;
        }
        // ECDSA P-256 con SHA-256, fatta da Windows. La chiave e il punto X e Y, 64 byte.
        static bool Signed(byte[] text, byte[] sign, string key)
        {
            var xy = Convert.FromBase64String(key); if (xy.Length != 64 || sign.Length != 64) return false;
            var blob = new byte[] { 0x45, 0x43, 0x53, 0x31, 32, 0, 0, 0 }.Concat(xy).ToArray();
            using (var k = CngKey.Import(blob, CngKeyBlobFormat.EccPublicBlob)) using (var e = new ECDsaCng(k)) { e.HashAlgorithm = CngAlgorithm.Sha256; return e.VerifyData(text, sign); }
        }
        static string Sum(byte[] b) { using (var h = new SHA256Cng()) return Hex(h.ComputeHash(b)); }
        static string Hex(byte[] b) { return string.Concat(b.Select(x => x.ToString("x2", CultureInfo.InvariantCulture)).ToArray()); }

        // ---- scaricare ---------------------------------------------------------------
        // Solo cifrato e solo da GitHub, anche quando la pagina rimanda altrove. Al massimo "most" byte, piu uno per accorgersi se sono troppi. Niente = la pagina non c'e.
        internal static bool Home(Uri u) { return u.Scheme == "https" && u.IsDefaultPort && u.UserInfo.Length == 0 && (u.Host == "github.com" || u.Host.EndsWith(".githubusercontent.com", StringComparison.Ordinal)); }
        internal static byte[] Web(string url, int most)
        {
            var clock = Stopwatch.StartNew(); var at = new Uri(url); ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            for (int hop = 0; hop < 5; hop++)
            {
                if (!Home(at)) throw new WebException("la pagina rimanda fuori da GitHub");
                var r = (HttpWebRequest)WebRequest.Create(at); r.Timeout = r.ReadWriteTimeout = 15000; r.AllowAutoRedirect = false; r.UserAgent = "OkCapo"; r.KeepAlive = false;
                try
                {
                    using (var a = (HttpWebResponse)r.GetResponse())
                    {
                        int code = (int)a.StatusCode; if (code == 301 || code == 302 || code == 303 || code == 307 || code == 308) { if (!Uri.TryCreate(at, a.Headers["Location"] ?? "", out at)) throw new WebException("rimando senza indirizzo"); continue; }
                        if (code != 200) throw new WebException("risposta " + code);
                        using (var s = a.GetResponseStream()) using (var o = new MemoryStream())
                        {
                            var b = new byte[65536]; int n; while (o.Length <= most && (n = s.Read(b, 0, Math.Min(b.Length, most + 1 - (int)o.Length))) > 0) { o.Write(b, 0, n); if (clock.Elapsed.TotalSeconds > 180) throw new WebException("troppo lenta"); }
                            return o.ToArray();
                        }
                    }
                }
                catch (WebException e) { var a = e.Response as HttpWebResponse; if (a == null) throw; bool none = a.StatusCode == HttpStatusCode.NotFound; a.Close(); if (none) return null; throw; }
            }
            throw new WebException("troppi rimandi");
        }

        // Scarica e controlla la versione annunciata. Torna la copia pronta da aprire, oppure spiega perche si e fermata.
        internal static Copy Fetch(Version told)
        {
#if PROVA
            if (Mock != null) return Mock(told);
#endif
            string late = "La " + told.ToString(2) + " è appena uscita e non è ancora pronta per aggiornarsi da qui. Riprova più tardi.";
            try
            {
                var page = Get(Place, 1000); if (page == null) throw new Late(late); var s = Read(page, Key); if (s == null) throw new Friendly(Torn);
                if (s.V < told || !(s.V > Latest.Mine)) throw new Late(late);
                var zip = Get(Pack(s.V), s.Zip); if (zip == null) throw new Late(late); if (zip.Length != s.Zip || Sum(zip) != s.ZipSum) throw new Friendly(Torn);
                return Put(Unpack(zip, s), s);
            }
            catch (WebException e) { Store.Log("ERRORE aggiornamento: " + e.Message); throw new Away("Non riesco a scaricarla. Controlla internet e riprova: la tua resta com'è."); }
            catch (IOException e) { Store.Log("ERRORE aggiornamento: " + e.Message); throw new Friendly("Non sono riuscita a scaricarla. Controlla internet e lo spazio sul disco, poi riprova: la tua resta com'è."); }
            catch (UnauthorizedAccessException e) { Store.Log("ERRORE aggiornamento: " + e.Message); throw new Friendly("Windows non mi lascia salvare la versione nuova. La tua resta com'è."); }
        }
        // Lo zip e gia quello firmato: qui si prende solo il programma, che deve essere uno e uguale a quello scritto nel foglietto.
        internal static byte[] Unpack(byte[] zip, Sheet s)
        {
            try
            {
                using (var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
                {
                    var l = z.Entries.Where(e => e.FullName == "OkCapo.exe").ToList(); if (l.Count != 1 || l[0].Length != s.Exe) throw new Friendly(Torn);
                    var b = new byte[s.Exe]; int at = 0, n; using (var i = l[0].Open()) while (at < b.Length && (n = i.Read(b, at, b.Length - at)) > 0) at += n; if (at != b.Length || Sum(b) != s.ExeSum) throw new Friendly(Torn); return b;
                }
            }
            catch (InvalidDataException) { throw new Friendly(Torn); }
        }

        // ---- la copia nuova ----------------------------------------------------------
        internal static string Folder { get { return Path.Combine(Store.Dir, "aggiornamento"); } }
        static Copy Put(byte[] exe, Sheet s)
        {
            if (!Clean()) throw new Friendly("Sto ancora finendo l'aggiornamento di prima. Riprova tra un momento."); Directory.CreateDirectory(Folder); string f = Path.Combine(Folder, "OkCapo.exe");
            using (var o = new FileStream(f, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { o.Write(exe, 0, exe.Length); o.Flush(true); }
            var v = FileVersionInfo.GetVersionInfo(f); if (v.FileMajorPart != s.V.Major || v.FileMinorPart != s.V.Minor) { Clean(); throw new Friendly(Torn); }
            return new Copy { File = f, Sum = s.ExeSum, V = s.V };
        }
        // Toglie la cartella di passaggio. No = qualcosa e ancora aperto.
        internal static bool Clean()
        {
            try { var d = new DirectoryInfo(Folder); if (!d.Exists) return true; if ((d.Attributes & FileAttributes.ReparsePoint) != 0) { d.Delete(); return true; } File.Delete(Path.Combine(Folder, "OkCapo.exe")); d.Delete(true); return true; } // prima il programma: se e ancora aperto non si tocca il resto, che puo servire per tornare indietro
            catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        // Apre la copia nuova tenendola ferma: tra l'ultimo controllo e l'apertura nessuno la puo cambiare. Se non resta aperta, qui non si chiude niente.
        internal static void Open(Copy c, bool hush = false)
        {
            try
            {
                using (var hold = new FileStream(c.File, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    using (var h = new SHA256Cng()) if (Hex(h.ComputeHash(hold)) != c.Sum) throw new Friendly(Torn); int me; using (var p = Process.GetCurrentProcess()) me = p.Id;
                    using (var p = Process.Start(new ProcessStartInfo(c.File, (hush ? Hush : "--aggiorna") + " " + me.ToString(CultureInfo.InvariantCulture)) { UseShellExecute = false, WorkingDirectory = Folder })) if (p.WaitForExit(2000)) throw new Friendly("La versione nuova non è partita. La tua resta com'è.");
                }
            }
            catch (Win32Exception e) { Store.Log("ERRORE aggiornamento: " + e.Message); throw new Friendly("Windows non ha lasciato aprire la versione nuova. La tua resta com'è, e le protezioni lasciale accese."); }
            catch (IOException e) { Store.Log("ERRORE aggiornamento: " + e.Message); throw new Friendly("Non riesco ad aprire la versione nuova. La tua resta com'è."); }
        }

        // ---- da sola -----------------------------------------------------------------
        // La fa il guardiano, solo se la persona ha detto si, con gli stessi controlli del pulsante e senza finestre.
        // Aspetta sei ore da quando la versione si vede: se fosse sbagliata c'e il tempo di ritirarla, e il foglietto si rilegge subito prima di metterla.
        // Tre tentativi andati male e smette: resta l'avviso con il pulsante. Internet che manca e firma non ancora pronta non contano.
        internal const string Hush = "--aggiorna-zitta"; const string Tries = "da-sola-prove"; const int Enough = 3;
        static int Tried(Version v, out DateTime last)
        {
            last = default(DateTime); var p = Store.Pref(Tries, "").Split('|'); int n; if (p.Length != 3 || p[0] != v.ToString(2) || !int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out n)) return 0;
            DateTime.TryParse(p[2], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out last); return n;
        }
        static void Count(Version v, int n) { Store.SetPref(Tries, v.ToString(2) + "|" + n.ToString(CultureInfo.InvariantCulture) + "|" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)); }
        // Ci pensa da sola? Allora l'avviso col pulsante non serve. Se non ci riesce, o la firma non arriva, l'avviso torna.
        internal static bool Minds(Version v) { DateTime x; return Latest.Self && Ready && Guard.Enabled && !Latest.Stale && Tried(v, out x) < Enough; }
        internal static Version Due(DateTime now)
        {
            var v = Latest.Newer; if (v == null || !Latest.Self || !Ready || !Guard.Enabled) return null; DateTime last; int n = Tried(v, out last);
            if (n >= Enough || last != default(DateTime) && last <= now && now - last < TimeSpan.FromHours(3)) return null; return Latest.Since(now) >= TimeSpan.FromHours(6) ? v : null;
        }
        [StructLayout(LayoutKind.Sequential)] struct Input { public int Size; public uint At; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input i);
        static bool Still(int seconds) { var i = new Input { Size = Marshal.SizeOf(typeof(Input)) }; return GetLastInputInfo(ref i) && unchecked((uint)Environment.TickCount - i.At) >= seconds * 1000; }
#if PROVA
        const string Seen = @"Local\OkCapoFinestraProva"; // la finestra vera, se e aperta, non cambia le prove
#else
        const string Seen = @"Local\OkCapoFinestra";
#endif
        static bool Shown() { Mutex m; if (!Mutex.TryOpenExisting(Seen, out m)) return false; m.Dispose(); return true; }
        // Il momento giusto: finestra chiusa, nessun gioco, niente a schermo intero, connessione senza limiti, nessuno al PC da tre minuti.
        internal static Func<bool> Window = Shown, Free = () => !Window() && !FullScreen.Busy() && Still(180) && !FullLine.Gaming() && !FullLine.Metered();
        // Si = la copia nuova e partita, e tra un attimo ferma questo guardiano per mettersi al suo posto.
        internal static bool Alone(Func<bool> calm)
        {
            var v = Due(DateTime.UtcNow); if (v == null || !calm() || !Free()) return false; string was = Store.Pref(Tries, null); DateTime last; int n = Tried(v, out last); Count(v, n + 1);
            try { var c = Fetch(v); if (!calm() || !Free()) { Store.SetPref(Tries, was); return false; } Store.Log("Mi aggiorno da sola alla " + c.V.ToString(2)); Open(c, true); return true; }
            catch (Late) { Count(v, n); } catch (Away) { Count(v, n); } catch (Friendly e) { Store.Log("Non mi sono aggiornata da sola: " + e.Message); } return false;
        }

        // ---- dall'altra parte: qui gira gia la copia nuova -----------------------------
        internal const string Before = "aggiornata-da";
        // Da sola: il guardiano nuovo deve accendersi e restare acceso.
        static bool Stays() { for (int i = 0; i < 60 && !Guard.Running; i++) Thread.Sleep(250); if (!Guard.Running) return false; Thread.Sleep(4000); return Guard.Running; }
#if PROVA
        static bool Show() { File.WriteAllText(Path.Combine(Installer.Dir, "aperta.txt"), Installer.Exe); return !File.Exists(Path.Combine(Installer.Dir, "non-si-apre.txt")); } static void Tell(string t) { File.WriteAllText(Path.Combine(Installer.Dir, "detto.txt"), t, Encoding.UTF8); }
#else
        // Si = dopo quattro secondi e ancora aperta, o si e chiusa bene da sola.
        static bool Show() { try { using (var p = Process.Start(new ProcessStartInfo(Installer.Exe) { UseShellExecute = false, WorkingDirectory = Installer.Dir })) return !p.WaitForExit(4000) || p.ExitCode == 0; } catch (Win32Exception e) { Store.Log("ERRORE aggiornamento: " + e.Message); return false; } }
        [MethodImpl(MethodImplOptions.NoInlining)] static void Tell(string t) { System.Windows.Forms.MessageBox.Show(t, "OkCapo", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Information); }
#endif
        public static int Finish(string[] a)
        {
            int old; if (a.Length != 2 || !int.TryParse(a[1], NumberStyles.None, CultureInfo.InvariantCulture, out old) || Installer.RunningInstalled) return 87; bool hush = a[0] == Hush;
            Action<string> tell = hush ? t => Store.Log("Non mi sono aggiornata da sola: " + t.Replace("\n", " ")) : new Action<string>(Tell); Func<bool> show = hush ? Stays : new Func<bool>(Show);
            var there = Installer.Version; if (there == null || !(Latest.Mine > there)) return 87; // mai uguale, mai indietro, mai dove non era installata
            if (hush) { if (!Guard.Enabled || Window()) return 1; } // il guardiano lo ferma l'installazione, qui sotto
            else try { using (var p = Process.GetProcessById(old)) if (string.Equals(Game.PathOf(old), Installer.Exe, StringComparison.OrdinalIgnoreCase) && !p.WaitForExit(60000)) { tell("La finestra di prima è ancora aperta: non ho aggiornato niente. Chiudila e riprova."); return 1; } }
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (Win32Exception) { } // gia chiusa
            // La copia di prima si mette via: se la nuova non si apre, si torna indietro.
            string bad = null, back = Path.Combine(Folder, "prima.exe"); try { Directory.CreateDirectory(Folder); File.Copy(Installer.Exe, back, true); } catch (Exception e) { Store.Log("ERRORE aggiornamento: " + e.Message); tell("Non ho aggiornato OkCapo, resta la versione di prima: non riesco a metterne via una copia."); if (!hush) show(); return 1; }
            for (int i = 0; ; i++) try { Installer.Install(); break; } catch (Exception e) { Store.Log("ERRORE aggiornamento: " + e.Message); if (e is Friendly && i < 4) { Thread.Sleep(1500); continue; } bad = e is Friendly ? e.Message : "Qualcosa non è andato."; break; }
            if (bad == null)
            {
                try { if (!hush || Store.Pref(Before, "").Length == 0) Store.SetPref(Before, there.ToString(2) + (hush ? "+" : "")); } catch (Exception e) { Store.Log("ERRORE aggiornamento: " + e.Message); } Store.Log("Aggiornata: dalla " + there.ToString(2) + " alla " + Latest.Mine.ToString(2));
                if (show()) return 0; bad = "La versione nuova non si apre su questo PC."; if (hush) try { Count(Latest.Mine, Enough); } catch (Exception) { }
            }
            try { Installer.Restore(back); } catch (Exception e) { Store.Log("ERRORE aggiornamento: " + e.Message); tell("Non riesco a rimettere la versione di prima. Scarica OkCapo dalla pagina ufficiale: profilo e modifiche restano.\n\n" + bad); return 1; }
            try { Store.SetPref(Before, null); } catch (Exception) { } tell("Non ho aggiornato OkCapo, resta la versione di prima.\n\n" + bad); if (!hush) show(); return 1;
        }
        // Dopo l'apertura toglie la copia di passaggio, appena si libera.
        internal static void Tidy() { for (int i = 0; i < 40 && !Clean(); i++) Thread.Sleep(500); }
        // Alla prima apertura dopo l'aggiornamento: la frase da dire, una volta sola.
        internal static string Done()
        {
            string was = Store.Pref(Before, ""); if (was.Length > 0) Store.SetPref(Before, null);
            bool self = was.EndsWith("+", StringComparison.Ordinal); was = was.TrimEnd('+'); if (was.Length == 0 || was == Latest.Mine.ToString(2)) return null;
            return self ? "Mentre la finestra era chiusa mi sono aggiornata da sola, dalla " + was + " alla " + Latest.Mine.ToString(2) + "." : "Fatto: sei passato dalla " + was + " alla " + Latest.Mine.ToString(2) + ".";
        }
    }
}
