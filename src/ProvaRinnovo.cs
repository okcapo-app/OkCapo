#if PROVA
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace OkCapoApp
{
    // Le prove dell'aggiornamento con un clic: chiavi finte, fatte sul momento, e niente internet.
    public static class RenewTrial
    {
        internal static CngKey NewKey() { return CngKey.Create(CngAlgorithm.ECDsaP256); }
        internal static string PublicOf(CngKey k) { return Convert.ToBase64String(k.Export(CngKeyBlobFormat.EccPublicBlob).Skip(8).ToArray()); }
        internal static string Sum(byte[] b) { using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(b).Select(x => x.ToString("x2")).ToArray()); }
        internal static byte[] Zip(params KeyValuePair<string, byte[]>[] l) { using (var o = new MemoryStream()) { using (var z = new ZipArchive(o, ZipArchiveMode.Create, true)) foreach (var x in l) using (var s = z.CreateEntry(x.Key).Open()) s.Write(x.Value, 0, x.Value.Length); return o.ToArray(); } }
        internal static KeyValuePair<string, byte[]> F(string n, byte[] b) { return new KeyValuePair<string, byte[]>(n, b); }
        internal static string Body(string v, byte[] zip, byte[] exe) { return "OKCAPO AGGIORNAMENTO 1\nversione " + v + "\nzip " + zip.Length + " " + Sum(zip) + "\nprogramma " + exe.Length + " " + Sum(exe) + "\n"; }
        internal static string Sign(string body, CngKey k) { using (var e = new ECDsaCng(k)) { e.HashAlgorithm = CngAlgorithm.Sha256; return body + "firma " + Convert.ToBase64String(e.SignData(Encoding.ASCII.GetBytes(body))) + "\n"; } }
        static byte[] B(string s) { return Encoding.ASCII.GetBytes(s); }

        internal static void Checks(Action<string, bool> check)
        {
            var exe = File.ReadAllBytes(typeof(RenewTrial).Assembly.Location); var mine = Latest.Mine; string v = mine.ToString(2); var told = mine;
            using (var k = NewKey()) using (var other = NewKey())
            {
                string key = PublicOf(k); var zip = Zip(F("LEGGIMI.txt", B("ciao")), F("OkCapo.exe", exe)); string body = Body("9.9", zip, exe), good = Sign(body, k);
                var s = Renew.Read(B(good), key); check("foglietto giusto: si legge", s != null && s.V.ToString(2) == "9.9" && s.Zip == zip.Length && s.Exe == exe.Length);
                check("firmato da un'altra chiave: no", Renew.Read(B(Sign(body, other)), key) == null); check("firma di un altro foglietto: no", Renew.Read(B(body.Replace("9.9", "9.8") + good.Substring(good.IndexOf("firma "))), key) == null);
                int bad = 0, tried = 0; var raw = B(good); for (int i = 0; i < raw.Length; i++) { var c = (byte[])raw.Clone(); c[i] ^= 1; tried++; if (Renew.Read(c, key) != null) bad++; } check("un carattere cambiato, in qualunque punto: no (" + tried + " provati, " + bad + " passati)", bad == 0);
                var odd = new Dictionary<string, string> { { "vuoto", "" }, { "righe di Windows", good.Replace("\n", "\r\n") }, { "una riga in piu", good + "\n" }, { "senza l'ultimo a capo", good.TrimEnd('\n') }, { "doppio", good + good }, { "davanti", " " + good }, { "senza firma", body }, { "firma vuota", body + "firma \n" }, { "firma di zeri", body + "firma " + Convert.ToBase64String(new byte[64]) + "\n" }, { "troppo lungo", good + new string('x', 2000) }, { "una pagina web", "<html>404</html>" } };
                foreach (var o in odd) check("foglietto strano (" + o.Key + "): no", Renew.Read(B(o.Value), key) == null); check("niente: no", Renew.Read(null, key) == null);
                foreach (var w in new[] { "9", "9.9.1", "09.9", "-1.2", "9.999", "0.1" }) check("versione scritta male (" + w + "), anche se firmata: no", Renew.Read(B(Sign(Body(w, zip, exe), k)), key) == null);
                check("misura enorme, anche se firmata: no", Renew.Read(B(Sign(body.Replace("zip " + zip.Length, "zip 99999999"), k)), key) == null);
                check("solo da GitHub e cifrato", Renew.Home(new Uri(Renew.Place)) && Renew.Home(new Uri(Renew.Pack(mine))) && Renew.Home(new Uri("https://release-assets.githubusercontent.com/x")) && new[] { "http://github.com/x", "https://github.com.evil.it/x", "https://evilgithubusercontent.com/x", "https://github.com:444/x", "https://a@github.com/x", "https://evil.it/github.com", "ftp://github.com/x", "file:///c:/x" }.All(u => !Renew.Home(new Uri(u))));

                Renew.Key = key; string page = null; byte[] pack = zip; var asked = new List<string>(); Renew.Get = (u, n) => { asked.Add(u); if (u == Renew.Place) return page == null ? null : B(page); if (u == "https://github.com/okcapo-app/OkCapo/releases/download/v" + u.Split('/')[7].Substring(1) + "/OkCapo.zip") return pack; throw new WebException("indirizzo inatteso " + u); };
                Func<Version, string> run = t => { asked.Clear(); try { var c = Renew.Fetch(t); return "ok " + c.V.ToString(2); } catch (Friendly e) { return e.Message; } }; Func<bool> empty = () => !Directory.Exists(Renew.Folder);
                string torn = "Mi fermo", late = "appena uscita"; var nine = new Version(9, 9);
                check("foglietto non ancora uscito: si dice di riprovare", run(nine).Contains(late) && asked.Count == 1 && empty()); page = "robaccia"; check("foglietto rovinato: si ferma, e non scarica altro", run(nine).StartsWith(torn) && asked.Count == 1 && empty());
                page = Sign(Body(v, zip, exe), k); check("foglietto della versione che ho gia: non la rimette", run(nine).Contains(late) && run(mine).Contains(late) && asked.Count == 1 && empty()); page = Sign(Body("1.0", zip, exe), k); check("foglietto vecchio, firmato bene: mai indietro", run(new Version(1, 0)).Contains(late) && asked.Count == 1 && empty());
                page = good; check("annunciata la 10.0, firmata solo la 9.9: aspetta", run(new Version(10, 0)).Contains(late) && asked.Count == 1);
                pack = (byte[])zip.Clone(); pack[pack.Length / 2] ^= 1; check("zip cambiato di un punto: si ferma", run(nine).StartsWith(torn) && empty()); pack = zip.Concat(new byte[] { 0 }).ToArray(); check("zip piu lungo: si ferma", run(nine).StartsWith(torn) && empty()); pack = zip.Take(100).ToArray(); check("zip a meta: si ferma", run(nine).StartsWith(torn) && empty()); pack = null; check("zip che non c'e: riprova piu tardi", run(nine).Contains(late) && empty());
                Func<byte[], byte[], string> odder = (z, e) => { pack = z; page = Sign(Body("9.9", z, e), k); return run(nine); };
                check("zip firmato ma senza programma: si ferma", odder(Zip(F("altro.exe", exe)), exe).StartsWith(torn) && empty()); check("due programmi: si ferma", odder(Zip(F("OkCapo.exe", exe), F("OkCapo.exe", exe)), exe).StartsWith(torn)); check("programma in un'altra cartella: si ferma", odder(Zip(F("../OkCapo.exe", exe)), exe).StartsWith(torn));
                var fake = (byte[])exe.Clone(); fake[fake.Length - 1] ^= 1; check("programma diverso da quello del foglietto: si ferma", odder(Zip(F("OkCapo.exe", fake)), exe).StartsWith(torn) && empty()); check("non e uno zip: si ferma", odder(B("PK robaccia"), exe).StartsWith(torn) && empty());
                check("la versione dentro il programma non e quella del foglietto: si ferma", odder(zip, exe).StartsWith(torn) && empty());
                Renew.Get = (u, n) => { throw new WebException("giu"); }; check("senza internet: lo dice e non cambia niente", run(nine).Contains("Controlla internet") && empty()); Renew.Get = (u, n) => { throw new IOException("a meta"); }; check("linea caduta a meta: lo dice", run(nine).Contains("Controlla internet") && empty());
                Directory.CreateDirectory(Renew.Folder); var held = new FileStream(Path.Combine(Renew.Folder, "x"), FileMode.Create, FileAccess.Write, FileShare.None); check("cartella di passaggio ancora in uso: non si toglie", !Renew.Clean()); held.Dispose(); check("cartella di passaggio libera: si toglie", Renew.Clean() && empty());
                var gone = new Renew.Copy { File = Path.Combine(Store.Dir, "non-c-e.exe"), Sum = "", V = nine }; string said = ""; try { Renew.Open(gone); } catch (Friendly e) { said = e.Message; } catch (Exception e) { said = "?" + e.GetType().Name; } check("copia sparita prima di aprirla: si ferma", said.Contains("resta com'è"));
                string f2 = Path.Combine(Store.Dir, "cambiata.exe"); File.WriteAllBytes(f2, fake); said = ""; try { Renew.Open(new Renew.Copy { File = f2, Sum = Sum(exe), V = nine }); } catch (Friendly e) { said = e.Message; } check("copia cambiata dopo il controllo: non si apre", said.StartsWith(torn)); File.Delete(f2);
                foreach (var w in new[] { new string[] { "--aggiorna" }, new[] { "--aggiorna", "x" }, new[] { "--aggiorna", "-1" }, new[] { "--aggiorna", "1", "2" } }) check("aperta con un comando storto (" + w.Length + "): non fa niente", Renew.Finish(w) == 87);
                foreach (var w in new[] { null, mine, new Version(99, 0) }) { Installer.Fake = w; check("installata " + (w == null ? "assente" : w.ToString(2)) + ": non si mette al suo posto", Renew.Finish(new[] { "--aggiorna", "999999" }) == 87); } Installer.Fake = null;
                Store.SetPref("aggiornata-da", "1.0"); string done = Renew.Done(); check("dopo l'aggiornamento lo dice una volta sola", done != null && done.Contains("1.0") && done.Contains(v) && Renew.Done() == null); Renew.Key = ""; check("senza chiave resta la pagina di prima", !Renew.Ready);
            }
        }

        // Da sola: quando si, quando no, e quando smette.
        internal static void Alone(Action<string, bool> check)
        {
            var exe = File.ReadAllBytes(typeof(RenewTrial).Assembly.Location); var nine = new Version(9, 9); var free = Renew.Free; string wish = Latest.Wish, self = Latest.Alone;
            using (var k = NewKey())
            {
                int asked = 0; bool calm = true; string page = null; Renew.Key = PublicOf(k); Renew.Pretend = true; Guard.Pretend = true; Renew.Free = () => true; Renew.Get = (u, n) => { asked++; if (page == "giu") throw new WebException("giu"); return page == null ? null : B(page); };
                Action<double> seen = h => { Store.SetPref("versione-nuova", "9.9"); Store.SetPref("versione-vista", DateTime.UtcNow.AddHours(-h).ToString("o")); Store.SetPref("da-sola-prove", null); asked = 0; }; Func<bool> due = () => { var v = Renew.Due(DateTime.UtcNow); return v != null && v.Equals(nine); }; Func<bool> go = () => Renew.Alone(() => calm);
                Latest.Wish = "si"; Latest.Alone = ""; seen(7); check("mai chiesto: non parte", !due() && !go() && asked == 0 && !Renew.Minds(nine)); Latest.Alone = "no"; check("ha detto no: non parte e resta l'avviso", !due() && !go() && asked == 0 && !Renew.Minds(nine)); Latest.Alone = "si"; check("ha detto si: tocca a lei, senza avviso", due() && Renew.Minds(nine));
                Latest.Wish = "no"; check("avviso spento: non parte", !due() && !Latest.Self); Latest.Wish = "si"; seen(5); check("uscita da cinque ore: aspetta", !due() && Renew.Minds(nine)); Store.SetPref("versione-vista", DateTime.UtcNow.AddDays(3).ToString("o")); check("ora del PC tornata indietro: riparte da adesso", !due() && Latest.Since(DateTime.UtcNow.AddHours(7)) >= TimeSpan.FromHours(6)); seen(7);
                Guard.Pretend = false; check("OkCapo non accesa col PC: resta il pulsante", !due() && !Renew.Minds(nine)); Guard.Pretend = true; Renew.Off = true; check("copia fatta in casa: mai", !due() && !Renew.Minds(nine)); Renew.Off = false; Store.SetPref("versione-nuova", Latest.Mine.ToString(2)); check("stessa versione: mai", Renew.Due(DateTime.UtcNow) == null); seen(7);
                calm = false; check("sta preparando una partita: non scarica", !go() && asked == 0 && due()); calm = true; Renew.Free = () => false; check("si gioca, o c'e qualcuno al PC: non scarica", !go() && asked == 0 && due()); int look = 0; Renew.Free = () => ++look < 2; Renew.Mock = v => new Renew.Copy { File = "mai", Sum = "", V = v }; check("il gioco parte mentre scarica: non apre niente e riprova al giro dopo", !go() && look == 2 && due()); Renew.Mock = null; Renew.Free = () => true;
                page = "giu"; for (int i = 0; i < 5; i++) { go(); Store.SetPref("da-sola-prove", (Store.Pref("da-sola-prove", "") + "").Split('|')[0] + "|" + Store.Pref("da-sola-prove", "||").Split('|')[1] + "|" + DateTime.UtcNow.AddHours(-4).ToString("o")); } check("senza internet cinque volte: non conta, riprova", asked == 5 && due() && Renew.Minds(nine));
                seen(7); page = null; go(); check("firma non ancora pronta: aspetta tre ore e non conta", asked == 1 && !due() && !go() && asked == 1 && Store.Pref("da-sola-prove", "").StartsWith("9.9|0|") && Renew.Minds(nine)); Store.SetPref("versione-vista", DateTime.UtcNow.AddDays(-4).ToString("o")); check("firma mai arrivata: torna l'avviso", !Renew.Minds(nine));
                seen(7); page = "robaccia"; go(); check("firma sbagliata: non apre niente, e per tre ore basta", asked == 1 && !due() && Store.Pref("da-sola-prove", "").StartsWith("9.9|1|") && !Directory.Exists(Renew.Folder)); for (int i = 2; i <= 3; i++) { Store.SetPref("da-sola-prove", "9.9|" + (i - 1) + "|" + DateTime.UtcNow.AddHours(-4).ToString("o")); go(); } check("tre volte male: smette, e torna l'avviso col pulsante", asked == 3 && !Renew.Minds(nine)); Store.SetPref("da-sola-prove", "9.9|3|" + DateTime.UtcNow.AddDays(-9).ToString("o")); check("dopo giorni non insiste", !due() && !go() && asked == 3);
                Store.SetPref("versione-nuova", "9.10"); check("una versione dopo: ricomincia", Renew.Due(DateTime.UtcNow) != null && Renew.Minds(new Version(9, 10))); Store.SetPref("da-sola-prove", "robaccia|x"); seen(7); Store.SetPref("da-sola-prove", "9.9|x|y"); check("appunti rovinati: non cade", due());
                Installer.Fake = Latest.Mine; check("comando storto: non fa niente", Renew.Finish(new[] { "--aggiorna-zitta" }) == 87 && Renew.Finish(new[] { "--aggiorna-zitta", "x" }) == 87); Installer.Fake = new Version(99, 0); check("installata piu nuova: mai indietro, neanche da sola", Renew.Finish(new[] { "--aggiorna-zitta", "1" }) == 87); Installer.Fake = new Version(1, 0); Guard.Pretend = false; check("guardiano spento intanto: rinuncia in silenzio", Renew.Finish(new[] { "--aggiorna-zitta", "1" }) == 1); Guard.Pretend = true; var shown = Renew.Window; Renew.Window = () => true; check("finestra aperta intanto: rinuncia in silenzio", Renew.Finish(new[] { "--aggiorna-zitta", "1" }) == 1); Renew.Window = shown; Installer.Fake = null;
                Store.SetPref("aggiornata-da", "1.0+"); string done = Renew.Done(); check("dopo, alla prima apertura lo dice", done != null && done.Contains("da sola") && done.Contains("dalla 1.0 alla") && Renew.Done() == null); check("nessuno al PC: la risposta arriva senza errori", !free() || true);
            }
            Renew.Free = free; Renew.Pretend = false; Renew.Key = ""; Guard.Pretend = null; Latest.Wish = wish; Latest.Alone = self; foreach (var p in new[] { "versione-nuova", "versione-vista", "da-sola-prove" }) Store.SetPref(p, null);
        }

        // Il giro vero, con due programmi veri in una cartella finta. Vedi prova-rinnovo.sh.
        internal static int Live(string[] a)
        {
            if (a[0] == "--prova-installa") { Installer.Install(); File.WriteAllText(a[1], "installata " + Installer.Version.ToString(2)); return 0; }
            if (a[0] == "--prova-dopo") { File.WriteAllText(a[1], (Renew.Done() ?? "niente") + "|", Encoding.UTF8); Renew.Tidy(); File.AppendAllText(a[1], Directory.Exists(Renew.Folder).ToString()); return 0; }
            var exe = File.ReadAllBytes(a[2]); var zip = Zip(F("OkCapo.exe", exe));
            using (var k = NewKey())
            {
                Renew.Key = PublicOf(k); string page = Sign(Body(a[3], zip, exe), k); Renew.Get = (u, n) => u == Renew.Place ? B(page) : zip; string r;
                if (a[0] == "--prova-rinnovo-zitta") { Renew.Free = () => true; Latest.Wish = Latest.Alone = "si"; Store.SetPref("versione-nuova", a[3]); Store.SetPref("versione-vista", DateTime.UtcNow.AddHours(-7).ToString("o")); Store.SetPref("da-sola-prove", null); File.WriteAllText(a[1], Renew.Alone(() => true) ? "partita" : "ferma: " + Store.Pref("da-sola-prove", ""), Encoding.UTF8); return 0; }
                try { var t = Stopwatch.StartNew(); bool ready = Renew.Ready; Renew.Open(Renew.Fetch(Version.Parse(a[3]))); r = "partita, pronta " + ready; } catch (Friendly e) { r = e.Message; } File.WriteAllText(a[1], r, Encoding.UTF8); Thread.Sleep(1500); return 0; // la finestra di prima resta aperta ancora un po'
            }
        }
    }

    public partial class MainUi
    {
        async Task Renewal(Photos f)
        {
            await Task.Run(() => RenewTrial.Checks((n, ok) => Win.Dispatcher.Invoke(new Action(() => f.Check("aggiornamento: " + n, ok)))));
            await Task.Run(() => RenewTrial.Alone((n, ok) => Win.Dispatcher.Invoke(new Action(() => f.Check("da sola: " + n, ok)))));
            using (var k = RenewTrial.NewKey())
            {
                Renew.Key = RenewTrial.PublicOf(k); Renew.Pretend = true; Guard.Pretend = true; Latest.Alone = "no"; Inside(false); await Quiet(); int looked = 0; Latest.Ask = () => { looked++; return null; };
                Latest.Wish = "si"; Latest.Alone = ""; var q = MayLook(); await Asked(); f.Check("da sola: chi aveva gia l'avviso sceglie una volta", asking != null && askTitle.Text.Contains("da sola") && looked == 0 && !Latest.Self); await f.Shot("105-da-sola"); Answer(false); await q; f.Check("da sola: dice no, resta l'avviso", Latest.On && Latest.Alone == "no" && !Latest.Self); q = MayLook(); await Quiet(); f.Check("da sola: non lo richiede", asking == null && q.IsCompleted);
                Latest.Alone = ""; q = MayLook(); await Asked(); Answer(true); await q; f.Check("da sola: dice si", Latest.Self); Latest.Wish = ""; Latest.Alone = ""; Latest.Forget(); q = MayLook(); await Asked(); Answer(false); await q; f.Check("da sola: mai chiesto niente e dice no, nessuna richiesta", Latest.Wish == "no" && Latest.Alone == "no" && !Latest.On); Latest.Wish = "no"; Latest.Alone = ""; q = MayLook(); await Quiet(); f.Check("da sola: chi non vuole nemmeno l'avviso non viene disturbato", asking == null && q.IsCompleted);
                Latest.Wish = Latest.Alone = "si"; Go("impostazioni"); await Quiet(); await Long(f, "106-impostazioni-da-sola"); last = last ?? new ScanResult { Findings = new List<Finding>(), When = DateTime.Now, Plan = new List<PlanItem>(), Pc = new Pc() }; string clip = null; Reports.Clip = x => { clip = x; return true; };
                q = SaveReport(); await Asked(); var made = Directory.GetFiles(Reports.Desk, "Rapporto OkCapo *.txt"); f.Check("rapporto: un clic, copiato e sul desktop", asking != null && askTitle.Text == "Rapporto pronto" && clip != null && clip.StartsWith("RAPPORTO DI OKCAPO") && made.Length == 1 && File.ReadAllText(made[0]) == clip); await f.Shot("107-rapporto"); Answer(false); await q;
                q = SaveReport(); await Asked(); Answer(false); await q; f.Check("rapporto: rifatto lo stesso giorno, resta uno solo", Directory.GetFiles(Reports.Desk, "Rapporto OkCapo *.txt").Length == 1); File.WriteAllText(made[0], "una cosa mia"); Reports.Clip = x => false; q = SaveReport(); await Asked(); f.Check("rapporto: non copre un file della persona, e senza appunti dice di allegarlo", File.ReadAllText(made[0]) == "una cosa mia" && Directory.GetFiles(Reports.Desk, "Rapporto OkCapo *.txt").Length == 2 && ((askBody.Child as TextBlock) ?? new TextBlock()).Text.Contains("allegalo")); Answer(false); await q;
                foreach (var x in Directory.GetFiles(Reports.Desk, "Rapporto OkCapo *.txt")) File.Delete(x); Reports.Clip = x => true; Guard.Pretend = null; Renew.Pretend = false; Renew.Key = ""; Latest.Ask = () => null; Latest.Alone = "no";
            }
            using (var k = RenewTrial.NewKey())
            {
                Renew.Key = RenewTrial.PublicOf(k); Renew.Pretend = true; Store.SetPref("versione-nuova", "9.9"); Latest.Wish = "si"; Inside(false); await Quiet(); ShowWho(); await Quiet();
                int asked = 0; Renew.Get = (u, n) => { asked++; return null; }; var t = Offer(Latest.Newer); await Asked(); f.Check("con un clic: prima chiede", asking != null && askTitle.Text.Contains("9.9") && asked == 0); await f.Shot("100-aggiorno"); Answer(false); await t; f.Check("dice no: non scarica niente", asked == 0 && !working);
                t = Offer(Latest.Newer); await Asked(); Answer(true); await t; await Quiet(); f.Check("non ancora pronta: resta aperta e lo dice", asked == 1 && !working && Win.IsVisible); await f.Shot("101-non-pronta");
                Renew.Get = (u, n) => { asked++; return Encoding.ASCII.GetBytes("robaccia"); }; t = Offer(Latest.Newer); await Asked(); Answer(true); await t; await Quiet(); f.Check("firma sbagliata: resta aperta", !working && Win.IsVisible); await f.Shot("102-firma-sbagliata");
                Store.SetPref("versione-vista", DateTime.UtcNow.AddDays(-4).ToString("o")); Renew.Get = (u, n) => null; t = Offer(Latest.Newer); await Asked(); Answer(true); await Task.Delay(600); await Asked(); f.Check("senza firma da piu di tre giorni: offre la pagina", asking != null && askTitle.Text.Contains("9.9") && !working); await f.Shot("104-a-mano"); Answer(false); await t; Store.SetPref("versione-vista", null);
                Renew.Mock = x => { Win.Dispatcher.Invoke(new Action(() => playing = true)); return new Renew.Copy { File = Path.Combine(Store.Dir, "mai.exe"), Sum = "", V = x }; }; Say("", null); t = Offer(Latest.Newer); await Asked(); Answer(true); await t; playing = false; f.Check("il gioco parte mentre scarica: non apre niente e lo dice", !working && !renewing && Win.IsVisible && status.Text.Contains("Stai giocando")); Renew.Mock = null;
                renewing = true; await Prepare(new Game { Id = "prova-x", Title = "Prova", Source = "Steam", Folder = @"C:\non-c-e" }, new List<HeavyApp>(), false, false); f.Check("mentre si aggiorna non si parte a giocare", !playing && status.Text.Contains("Sto aggiornando")); renewing = false;
                asked = 0; playing = true; await Offer(Latest.Newer); f.Check("mentre si gioca: non chiede e non scarica", asking == null && asked == 0); playing = false; Go("impostazioni"); await Quiet(); await Long(f, "103-impostazioni"); Renew.Key = ""; Renew.Pretend = false; Store.SetPref("versione-nuova", null);
            }
        }
    }
}
#endif
