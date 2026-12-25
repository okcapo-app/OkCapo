using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace OkCapoApp
{
    // La potenza vera dei componenti: misurata, non letta sulla scatola.
    public static class Force
    {
        // Quanti miliardi di colpi al secondo fa davvero un nucleo. Somme e confronti in fila, ognuno aspetta quello prima: su tutti i processori di oggi ogni passo vale un colpo.
        static long a1 = 0x1234567890ABCDE, b1 = 0x7F4A7C15F39CC060, c1 = 0x2545F4914F6CDD1D, d1 = 0x5851F42D4C957F2D, end;
        public static double Ghz()
        {
            double best = 0; var t = new Thread(() =>
            {
                const int N = 10000000; for (int turn = 0; turn < 14; turn++) { var w = Stopwatch.StartNew(); end = Chain(end + turn, a1, b1, c1, d1, N); double s = w.Elapsed.TotalSeconds; if (s > 0) best = Math.Max(best, N * 12.0 / s / 1e9); }
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; t.Start(); return t.Join(8000) && best > 0.3 && best < 9 ? best : 0;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static long Chain(long x, long a, long b, long c, long d, int n) { for (int i = 0; i < n; i++) { x += a; x ^= b; x += c; x ^= d; x += b; x ^= a; x += d; x ^= c; x += a; x ^= c; x += b; x ^= d; } return x; }
        // La velocita di base scritta dal produttore.
        public static double Rated() { try { var v = Reg.Get("HKLM", @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz"); return v == null ? 0 : Convert.ToInt32(v) / 1000.0; } catch (Exception) { return 0; } }
        // I modelli che non accelerano mai: per loro la velocita di base e gia tutta.
        public static bool Flat(string cpu) { return Regex.IsMatch(cpu ?? "", @"i3-[2-8]\d{3}|\bFX\b|Pentium|Celeron|Athlon|Atom|\bN\d{2,3}\b|\bA\d{1,2}-|Core\(TM\)2|Phenom|i3 CPU|Xeon", RegexOptions.IgnoreCase); }
        // "fermo" = non supera la velocita di base; "piano" = nemmeno ci arriva; "" = va bene o non si sa.
        public static string Judge(double real, double rated, string cpu) { if (real <= 0 || rated < 1 || rated > 7) return "?"; return real < rated * 0.9 ? "piano" : real <= rated * 1.02 && !Flat(cpu) ? "fermo" : ""; }

        // Quanta memoria della scheda video il processore vede tutta insieme (Resizable BAR). 256 MB = spento.
        // Solo gli indirizzi di quella scheda: nell'elenco completo ci sono anche quelli dei ponti della scheda madre, che sono piu grandi.
        public static long Window(string device, bool nvidia) { long n = nvidia ? Gpu.Bar() : 0; return n > 0 ? n : PciLink.Widest(device); }
        // Le coppie processore e scheda video per cui i produttori lo prevedono. Nel dubbio si tace.
        public static bool Fits(string cpu, string id, string card)
        {
            var m = Regex.Match(id ?? "", @"Family (\d+)"); int family = m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
            bool brain = (id ?? "").StartsWith("AMD", StringComparison.OrdinalIgnoreCase) ? family >= 25 : Regex.IsMatch(cpu ?? "", @"i[3579]-1[0-4]\d{3}|Core.{0,6}Ultra", RegexOptions.IgnoreCase);
            return brain && Regex.IsMatch(card ?? "", @"RTX\s*(30|40|50)\d\d|RX\s*(6[4-9]|7[4-9]|90)\d\d|\bArc\b", RegexOptions.IgnoreCase);
        }
        public static string CpuId { get { return Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? ""; } }

        // La strada ufficiale per portare la scheda video oltre il normale: la fa il produttore, non OkCapo.
        public static string[] Tuning(string card)
        {
            if (Regex.IsMatch(card ?? "", "NVIDIA|GeForce|RTX|GTX", RegexOptions.IgnoreCase)) return new[] { "NVIDIA ha una regolazione automatica: prova la tua scheda da sola, in 10-20 minuti, e la porta un po' più su. Dice che non danneggia la scheda e non toglie la garanzia. Nell'app NVIDIA apri Sistema, poi Prestazioni, e accendi la regolazione automatica. Se poi un gioco si chiude da solo, spegnila.", "https://www.nvidia.com/it-it/software/nvidia-app/" };
            if (Regex.IsMatch(card ?? "", "AMD|Radeon", RegexOptions.IgnoreCase)) return new[] { "AMD ha una regolazione automatica dentro AMD Software: apri Prestazioni, poi la parte di regolazione (“Tuning”). Prova prima “Undervolt GPU”: scalda meno e di solito tiene meglio la velocità. Se non la trovi, la tua scheda non la prevede. Se poi un gioco si chiude da solo, torna a “Default”.", "https://www.amd.com/en/products/software/adrenalin.html" };
            return null;
        }

        // Sui PC con due schede video: dice a Windows di usare quella potente per questo gioco. E la stessa scelta di Impostazioni, Schermo, Grafica.
        const string Prefs = @"Software\Microsoft\DirectX\UserGpuPreferences";
        static readonly Regex Real = new Regex(@"^[A-Za-z]:\\[^/:*?""<>|]+\.exe$", RegexOptions.IgnoreCase);
        static string[] Listed(string game) { return Store.Pref("programmi|" + game, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Where(p => p.Length < 240 && Real.IsMatch(p)).ToArray(); }
        // Il programma del gioco: quello rimasto davanti piu a lungo mentre si giocava. Le finestre di avvio durano poco e vengono dopo. Vuoto = non si sa ancora.
        public static string Main(string game) { return Listed(game).FirstOrDefault() ?? ""; }
        static readonly Dictionary<string, int> fronts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        internal static void Seen(string game, string path)
        {
            if (game == "fivem" || string.IsNullOrEmpty(path) || path.Length >= 240 || !Real.IsMatch(path)) return; int n; fronts.TryGetValue(path, out n); fronts[path] = ++n; if (n < 3) return;
            var old = Listed(game); var l = fronts.Where(x => x.Value >= 3).OrderByDescending(x => x.Value).Select(x => x.Key).Concat(old.Where(File.Exists)).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToArray(); if (!l.SequenceEqual(old)) Store.SetPref("programmi|" + game, string.Join("|", l));
        }
        static bool? two; static int looks, lastPid; static string watched, lastPath; static DateTime when; static readonly List<int> votes = new List<int>();
        // Una scheda integrata e una dedicata insieme: solo li si puo sbagliare scheda.
        public static bool Two { get { if (two == null) try { var c = Gpu.Chips(); two = c.Any(x => x.Integrated) && c.Any(x => !x.Integrated); } catch (Exception) { two = false; } return two.Value; } }
        // Ogni tanto, mentre si gioca: con quale scheda disegna il gioco. Si guarda da fuori, come fa Gestione attivita.
        public static void Watch(Game g, ICollection<int> pids)
        {
            if (g == null || pids == null || pids.Count == 0 || g.Source == "Riot") return; // con i giochi Riot non si guarda niente
            try
            {
                int front = Hush.Front(); lock (votes)
                {
                    // Un altro gioco, o lo stesso riaperto: si ricomincia da capo.
                    var now = DateTime.UtcNow; if (watched != g.Id || Math.Abs((now - when).TotalSeconds) > 90) Fresh(g.Id); when = now; if (!pids.Contains(front)) return;
                    if (front != lastPid) { lastPath = Game.PathOf(front); lastPid = front; } Seen(g.Id, lastPath); if (!Two || ++looks % 4 != 0 || votes.Count >= 12) return;
                }
                int side = Gpu.Side(new[] { front }); lock (votes) Vote(g.Id, side);
            }
            catch (Exception) { }
        }
        internal static void Fresh(string game) { watched = game; looks = lastPid = 0; votes.Clear(); fronts.Clear(); }
        // Tre volte la stessa risposta, poi lo si crede: un attimo solo non vuol dire niente.
        internal static void Vote(string id, int side) { if (side < 0) return; votes.Add(side); if (votes.Count >= 3 && votes.Skip(votes.Count - 3).All(x => x == side)) Store.SetPref("scheda-debole|" + id, side == 1 ? "si" : null); }
        public static bool Wrong(string id) { return Store.Pref("scheda-debole|" + id, "") == "si"; }
        public static void Settle(string id) { Store.SetPref("scheda-debole|" + id, null); lock (votes) votes.Clear(); }
        static List<string> Paths(string id)
        {
            var l = new List<string>(); if (id == "fivem") try { if (Directory.Exists(Drs.FiveMFolder)) l.AddRange(Directory.GetFiles(Drs.FiveMFolder, "FiveM*GTAProcess.exe").Take(40)); } catch (Exception) { }
            else l.AddRange(Listed(id));
            // Quelli gia cambiati restano nell'elenco anche se il gioco ha cambiato cartella: senza, non si potrebbero piu rimettere com'erano.
            string start = "HKCU\\" + Prefs + "\\", tail = "#GpuPreference"; foreach (var k in Store.All().Where(k => k.Id == "scheda-forte|" + id && k.Slot.StartsWith(start, StringComparison.Ordinal) && k.Slot.EndsWith(tail, StringComparison.Ordinal))) { string p = k.Slot.Substring(start.Length, k.Slot.Length - start.Length - tail.Length); if (Real.IsMatch(p) && !l.Contains(p, StringComparer.OrdinalIgnoreCase)) l.Add(p); } return l;
        }
        public static Mod Strong(string id, string title)
        {
            var l = Paths(id); if (l.Count == 0) return null; return new Mod { Id = "scheda-forte|" + id, Group = "Giochi", Title = title + " usa la scheda video potente", Info = "Dice a Windows di usare sempre la scheda dedicata per questo gioco. È la stessa scelta di Impostazioni, Schermo, Grafica. Vale dalla prossima volta che lo apri.", Slots = l.Select(p => Slot.Pair("HKCU", Prefs, p, "GpuPreference", "2", "0")).ToArray() };
        }
        public static Mod Find(string id) { if (!id.StartsWith("scheda-forte|", StringComparison.Ordinal)) return null; string g = id.Substring(13); var x = Game.Recent().FirstOrDefault(y => y.Id == g); return Strong(g, x == null ? "Il gioco" : x.Title); }
    }
}
