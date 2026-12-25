using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // Un momento in cui gli FPS sono scesi, e il motivo piu probabile per quello che si vede da fuori.
    public class Drop
    {
        public double At, Fps, Much, Span = 1; public DateTime When; public string Cause = "";
        static readonly CultureInfo In = CultureInfo.InvariantCulture, It = CultureInfo.GetCultureInfo("it-IT");
        // I momenti peggiori di una partita: al massimo tre, lontani fra loro e ben sotto la media. Ogni voce: durata, immagini, ora.
        public const double Warm = 180; // senza sapere quando comincia la partita, i primi tre minuti sono anche caricamenti
        public static List<Drop> Find(IList<double[]> seconds, double warm = Warm)
        {
            var l = new List<Drop>(); double time = seconds.Sum(x => x[0]), usual = time <= 0 ? 0 : seconds.Sum(x => x[1]) / time, at = 0; if (time < 60 || usual < 10) return l; var all = new List<Drop>();
            foreach (var x in seconds) { if (x.Length > 2 && x[0] > 0.2 && x[1] / x[0] < usual * 0.75) all.Add(new Drop { At = at + x[0] / 2, Fps = x[1] / x[0], Span = x[0], When = Epoch.AddSeconds(x[2]) }); at += x[0]; }
            // Il peggiore e quello segnato sul grafico. Dopo di lui i caricamenti dei primi minuti non contano.
            foreach (var d in all.OrderBy(d => d.Fps)) { if (l.Count == 3) break; if (l.Count > 0 && d.At < warm) continue; if (l.All(o => Math.Abs(o.At - d.At) > 20)) l.Add(d); } return l;
        }
        static readonly DateTime Epoch = new DateTime(2020, 1, 1); public static double Clock(DateTime d) { return (d - Epoch).TotalSeconds; }
        static string Size(double mb) { return mb >= 1000 ? (mb / 1024).ToString("0.0", It) + " GB" : mb.ToString("0", It) + " MB"; }
        static string Who(string c) { return c.Substring(c.IndexOf(':') + 1); }
        public string Minute { get { return ((int)At / 60).ToString(In) + ":" + ((int)At % 60).ToString("00", In); } }
        public bool Clear { get { return Cause.Length > 0 && Cause != "gioco"; } }
        public string Why
        {
            get
            {
                if (Cause.StartsWith("programma:")) return "in quel momento lavorava " + Who(Cause) + ", con il " + Much.ToString("0", It) + "% del processore";
                if (Cause.StartsWith("disco:")) return Who(Cause) + " stava usando tanto il disco";
                switch (Cause)
                {
                    case "memoria": return "la memoria del PC era quasi finita, restavano " + Size(Much); case "freno": return "Windows teneva il processore al " + Much.ToString("0", It) + "% della velocità, di solito per il caldo"; case "lento": return "il disco rispondeva piano";
                    case "carica": return "il gioco stava caricando dal disco"; case "fuori": return "eri appena rientrato nel gioco da un'altra finestra"; case "inizio": return "era l'inizio della partita, e il gioco stava ancora caricando";
                }
                return "nel PC non ho visto niente di strano: di solito è il gioco o il server";
            }
        }
        // Cosa fare, se c'e qualcosa da fare.
        public string Then
        {
            get
            {
                bool work = Cause.StartsWith("programma:"), disk = Cause.StartsWith("disco:"); if (work || disk)
                {
                    string n = Who(Cause); if (n == "l'antivirus") return "Lascialo finire prima di giocare, non spegnerlo."; if (n == "Windows") return disk ? "Può essere un aggiornamento: lascialo finire prima di giocare." : "Se succede spesso, riavvia il PC prima di giocare.";
                    if (Hush.Keeps(n)) return "Non chiuderlo: serve al PC o al gioco."; if (Shop(n)) return "Guarda se sta scaricando o aggiornando qualcosa, e mettilo in pausa mentre giochi."; return work ? "Se succede spesso, chiudilo prima di giocare." : "Se succede spesso, fermalo mentre giochi.";
                }
                if (Cause == "memoria") return "Chiudi il browser e i programmi più grossi prima di giocare."; if (Cause == "freno") return "Pulisci ventole e prese d'aria."; if (Cause == "lento") return "Se succede spesso, guarda la salute del disco nel controllo del PC."; return "";
            }
        }
        // Negozi di giochi e programmi per parlare: non si invita a chiuderli, il gioco o gli amici potrebbero servirsene.
        static readonly Regex Shops = new Regex(@"^(steam|epic|eos|eadesktop|eabackground|ealocal|origin|ubisoft|upc|uplay|galaxy|gog|battle\.net|agent$|riot|xbox|gamingservices|minecraftlauncher|prism|playnite|discord|teamspeak|ts3|skype|teams|ms-teams|zoom|whatsapp|telegram|mumble|guilded)", RegexOptions.IgnoreCase);
        public static bool Shop(string name) { return Shops.IsMatch(name ?? ""); }
        static string Clean(string s) { return Regex.Replace(s ?? "", "[\t\r\n]", " "); }
        public static void Save(string game, List<Drop> l) { Store.SetPref("cali|" + game, l == null || l.Count == 0 ? null : string.Join("\n", l.Select(d => d.Fps.ToString("0", In) + "\t" + d.At.ToString("0", In) + "\t" + d.Much.ToString("0", In) + "\t" + Clean(d.Cause)).ToArray())); }
        public static List<Drop> Load(string game)
        {
            var l = new List<Drop>(); foreach (var x in Store.Pref("cali|" + game, "").Split('\n')) { var p = x.Split('\t'); double a, b, c; if (p.Length == 4 && double.TryParse(p[0], NumberStyles.Float, In, out a) && double.TryParse(p[1], NumberStyles.Float, In, out b) && double.TryParse(p[2], NumberStyles.Float, In, out c) && a >= 0 && b >= 0) l.Add(new Drop { Fps = a, At = b, Much = c, Cause = p[3] }); } return l;
        }
    }

    // Due numeri del disco che Windows tiene gia: quanto ci mette a rispondere, e quante pagine di memoria sta rileggendo. Leggerli non pesa.
    sealed class Pulse : IDisposable
    {
        [DllImport("pdh.dll", CharSet = CharSet.Unicode), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhOpenQueryW(string source, IntPtr user, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhAddEnglishCounterW(IntPtr q, string path, IntPtr user, out IntPtr c);
        [DllImport("pdh.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhCloseQuery(IntPtr q);
        [StructLayout(LayoutKind.Explicit, Size = 16)] struct Value { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double Number; }
        [DllImport("pdh.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int PdhGetFormattedCounterValue(IntPtr c, uint form, IntPtr type, out Value v);
        IntPtr q, wait, pages;
        public Pulse()
        {
            try { if (PdhOpenQueryW(null, IntPtr.Zero, out q) != 0) { q = IntPtr.Zero; return; } if (PdhAddEnglishCounterW(q, @"\PhysicalDisk(_Total)\Avg. Disk sec/Transfer", IntPtr.Zero, out wait) != 0) wait = IntPtr.Zero; if (PdhAddEnglishCounterW(q, @"\Memory\Pages Input/sec", IntPtr.Zero, out pages) != 0) pages = IntPtr.Zero; PdhCollectQueryData(q); }
            catch (DllNotFoundException) { q = IntPtr.Zero; }
        }
        static double Get(IntPtr c) { Value v; return c != IntPtr.Zero && PdhGetFormattedCounterValue(c, 0x200, IntPtr.Zero, out v) == 0 && v.Status <= 1 && !double.IsNaN(v.Number) && !double.IsInfinity(v.Number) ? Math.Max(0, v.Number) : 0; }
        public void Read(Witness.Shot s) { if (q == IntPtr.Zero || PdhCollectQueryData(q) != 0) return; s.Wait = Get(wait); s.Pages = Get(pages); }
        public void Dispose() { if (q != IntPtr.Zero) PdhCloseQuery(q); q = IntPtr.Zero; }
    }
}
