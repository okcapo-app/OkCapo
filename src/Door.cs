using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace OkCapoApp
{
    // La porta: come si esce da un programma senza perdere niente, e come ci si rientra trovando le stesse cose.
    public static class Door
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder t, int size);
        [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int what);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint how);
        [StructLayout(LayoutKind.Sequential)] struct Wall { public int Size, A, B, C, D, E, F, G, H; public uint Flags; }
        [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr m, ref Wall w);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out int v, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr h, int what, IntPtr buf, int len, out int need);

        // La voce Esci del menu di Chrome (IDC_EXIT). E un numero interno di Chrome, uguale dalla 120 alla 159: ricontrollarlo prima di ogni uscita di OkCapo
        // in chrome/app/chrome_command_ids.h, e rifare la prova vera (foto.sh, gruppi chrome1, chrome2 e chrome3). Vale solo per Chrome.
        public const int Exit = 34031;
        // Altri browser si chiamano chrome.exe anche loro, e quel numero li puo voler dire un'altra cosa: si manda solo al Chrome di Google, riconosciuto dalla sua cartella.
        internal static Func<string, bool> Real = path => Regex.IsMatch(path ?? "", @"\\Google\\Chrome[^\\]*\\Application\\chrome\.exe$", RegexOptions.IgnoreCase);
        internal static bool Google(ICollection<int> pids) { return pids.All(id => Real(Game.PathOf(id))); }
        // I messaggi partono solo da qui: le prove ci mettono un controllo in piu.
        internal static Func<IntPtr, uint, int, bool> Send = (h, msg, w) => PostMessageW(h, msg, (IntPtr)w, IntPtr.Zero);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtrW(IntPtr h, int what);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint which);
        // A quale finestra chiedere di uscire: una normale. I riquadri che stanno sempre sopra (il video staccato, l'assistente) sono in cima all'elenco ma la voce Esci non la sentono, e Chrome resterebbe aperto senza un perche.
        internal static IntPtr Plain(IEnumerable<IntPtr> windows) { return windows.OrderBy(h => (GetWindowLongPtrW(h, -16).ToInt64() & 0x20000) != 0 && (GetWindowLongPtrW(h, -20).ToInt64() & 8) == 0 && GetWindow(h, 4) == IntPtr.Zero ? 0 : 1).First(); }
        // Una finestra che si vede ma non risponde ai clic ne ha una domanda davanti: "Vuoi uscire dal sito?", "Salva con nome". Chi aspetta una risposta non si tocca.
        // Visto dal vivo: un secondo Esci mentre Chrome sta gia chiedendo chiude le altre finestre, e se poi la persona annulla le pagine sono perse.
        internal static bool Asks(ICollection<int> pids) { return Native.Windows(pids).Any(h => !IsWindowEnabled(h)); }
        internal static string ClassOf(IntPtr h) { var b = new StringBuilder(256); GetClassNameW(h, b, 256); return b.ToString(); }
        internal static int PidOf(IntPtr h) { int pid; GetWindowThreadProcessId(h, out pid); return pid; }

        // Chi c'era: numero e ora di nascita, perche Windows ridà i numeri ad altri.
        internal static Dictionary<int, long> Born(ICollection<int> pids) { var all = Busy.Photo(); var d = new Dictionary<int, long>(); foreach (var id in pids) { Busy.One o; if (all.TryGetValue(id, out o)) d[id] = o.Born; } return d; }
        // Quanti di quelli ci sono ancora. Chi nel frattempo si e riaperto da solo non conta: non si insegue.
        internal static int Left(Dictionary<int, long> was) { if (was.Count == 0) return 0; var all = Busy.Photo(); return was.Count(x => { Busy.One o; return all.TryGetValue(x.Key, out o) && o.Born == x.Value; }); }

        internal static void Kill(Dictionary<int, long> was) { var all = Busy.Photo(); foreach (var x in was) { Busy.One o; if (all.TryGetValue(x.Key, out o) && o.Born == x.Value) try { using (var p = Process.GetProcessById(x.Key)) p.Kill(); } catch (Exception) { } } }

        // Chrome tutto intero: una sola richiesta a una sola finestra, e ci pensa lui a salvare tutte le finestre di tutti i profili. Mai due volte, mai a forza.
        // Torna vero solo se se n'e andato. asking = sta chiedendo qualcosa alla persona, e forse si chiudera dopo.
        internal static bool Leave(HeavyApp a, out bool asking)
        {
            asking = false; var pids = a.Pids(); if (Asks(pids) || !Google(pids)) return false; var was = Born(pids); bool sent = false;
            // Di solito e uno solo: due se c'e anche una versione di prova di Chrome. Se e aperto come amministratore Windows non fa passare il messaggio, e resta aperto.
            foreach (var one in Native.Windows(pids).Where(h => ClassOf(h) == "Chrome_WidgetWin_1").GroupBy(PidOf)) if (Send(Plain(one), 0x0111, Exit)) sent = true;
            if (!sent) return false; var clock = Stopwatch.StartNew(); while (clock.ElapsedMilliseconds < 12000) { if (Left(was) == 0) return true; Thread.Sleep(250); }
            asking = Native.Windows(a.Pids()).Count > 0; return !asking; // le finestre sono sparite tutte: sta solo finendo di spegnersi
        }

        // Un browser aperto da un altro programma con una cartella tutta sua non e quello della persona: non si tocca, perche non sapremmo riaprirlo uguale.
        static readonly Regex Hired = new Regex(@"--(user-data-dir|headless|remote-debugging-(port|pipe))\b", RegexOptions.IgnoreCase);
        internal static HashSet<int> Strange(ICollection<int> pids)
        {
            var l = new HashSet<int>(); if (pids.Count == 0) return l; var up = Native.Parents(); var known = new Dictionary<int, bool>();
            foreach (var id in pids)
            {
                int top = id, p; for (int i = 0; i < 12 && up.TryGetValue(top, out p) && p != top && pids.Contains(p); i++) top = p; bool odd;
                if (!known.TryGetValue(top, out odd)) { string line = LineOf(top) ?? ""; known[top] = odd = Hired.IsMatch(line) && line.IndexOf("--type=", StringComparison.OrdinalIgnoreCase) < 0; } if (odd) l.Add(id);
            }
            return l;
        }
        // Con quali parole e stato avviato un programma. Si chiede a Windows, il programma non se ne accorge. null = non si sa.
        internal static string LineOf(int pid)
        {
            var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null; var b = Marshal.AllocHGlobal(66000);
            try { int n; if (NtQueryInformationProcess(h, 60, b, 66000, out n) != 0) return null; var s = Marshal.ReadIntPtr(b, 8); return s == IntPtr.Zero ? null : Marshal.PtrToStringUni(s, (ushort)Marshal.ReadInt16(b, 0) / 2); } finally { Marshal.FreeHGlobal(b); CloseHandle(h); }
        }

        // Il nome con cui la finestra sta nella barra di Windows. Le app di Chrome (YouTube Music, WhatsApp web e simili) hanno il loro, e dopo la chiusura non tornano: visto dal vivo.
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { [PreserveSig] int Count(out uint n); [PreserveSig] int At(uint i, out Key k); [PreserveSig] int Get(ref Key k, out Thing v); }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Key { public Guid Kind; public uint Id; }
        [StructLayout(LayoutKind.Sequential)] struct Thing { public ushort Type, A, B, C; public IntPtr Text, More; }
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid what, out IStore s);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Thing v);
        internal static string BarName(IntPtr h)
        {
            IStore s = null; try { var what = typeof(IStore).GUID; if (SHGetPropertyStoreForWindow(h, ref what, out s) != 0 || s == null) return ""; var k = new Key { Kind = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 }; Thing v; if (s.Get(ref k, out v) != 0) return ""; string t = v.Type == 31 && v.Text != IntPtr.Zero ? Marshal.PtrToStringUni(v.Text) : ""; PropVariantClear(ref v); return t; }
            catch (Exception) { return ""; } finally { if (s != null) Marshal.ReleaseComObject(s); }
        }
        internal static bool Lone(IntPtr h) { return Regex.IsMatch(BarName(h), @"^[^.]+\._"); }

        // La finestra si vede su uno schermo che non e quello principale? Quelle ridotte a icona, o su un altro desktop di Windows, non le sta guardando nessuno.
        internal static Func<IntPtr, bool> Aside = h =>
        {
            int hid; if (GetSystemMetrics(80) < 2 || !IsWindowVisible(h) || IsIconic(h) || DwmGetWindowAttribute(h, 14, out hid, 4) == 0 && hid != 0) return false;
            var m = MonitorFromWindow(h, 0); if (m == IntPtr.Zero) return false; var w = new Wall { Size = Marshal.SizeOf(typeof(Wall)) }; return !GetMonitorInfoW(m, ref w) || (w.Flags & 1) == 0;
        };

        // Le parole con cui si riapre stanno solo qui dentro: dal foglio dei programmi chiusi si prende il percorso, e mai il resto.
        static readonly Dictionary<string, string> Words = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "chrome", "--restore-last-session" }, { "msedge", "--restore-last-session" }, { "brave", "--restore-last-session" }, { "opera", "--restore-last-session" }, { "Spotify", "--minimized" }, { "Signal", "--start-in-tray" }
        };
        // Con piu profili Chrome all'avvio chiede "Chi sta usando Chrome?" e le pagine non tornano (visto dal vivo con la 159). Se pero gli si dà anche una pagina da aprire non lo chiede, e rimette le finestre di tutti i profili.
        // La pagina e nostra, sta sul PC e si chiude da sola appena aperta. Se non si riesce a scriverla (disco pieno) il browser si riapre lo stesso.
        static string Hello() { try { var p = Path.Combine(Store.Dir, "riaperto.html"); Store.WriteSafely(p, "<!doctype html><html lang=\"it\"><meta charset=\"utf-8\"><title>OkCapo</title><body style=\"font:18px sans-serif;margin:40px\">Ho riaperto le tue pagine. Puoi chiudere questa scheda.<script>window.close()</script>"); return " \"" + new Uri(p).AbsoluteUri + "\""; } catch (Exception e) { Store.Log("Pagina di riapertura non scritta: " + e.Message); return ""; } }
        // Dove il browser tiene l'elenco dei suoi profili: ...\Google\Chrome\Application\chrome.exe -> ...\Google\Chrome\User Data. Si contano e basta.
        internal static Func<string, string> State = path => { var m = Regex.Match(path, @"\\([^\\]+\\[^\\]+)\\Application\\[^\\]+\.exe$", RegexOptions.IgnoreCase); return m.Success ? Path.Combine(Local(), m.Groups[1].Value, "User Data", "Local State") : null; };
        static bool Crowded(string path)
        {
            var file = State(path); if (file == null || !File.Exists(file)) return false;
            try { object p, all; var d = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(File.ReadAllText(file, Encoding.UTF8)); return d.TryGetValue("profile", out p) && p is Dictionary<string, object> && ((Dictionary<string, object>)p).TryGetValue("info_cache", out all) && all is Dictionary<string, object> && ((Dictionary<string, object>)all).Count > 1; } catch (Exception) { return true; }
        }
        internal static Func<string> Local = () => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        // Da dove si rientra: programma e parole. Discord cambia cartella a ogni aggiornamento, quindi si passa dal suo avvio, che resta sempre allo stesso posto.
        internal static string[] Way(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path), words; if (!Words.TryGetValue(name, out words)) words = "";
            if (name.Equals("Discord", StringComparison.OrdinalIgnoreCase)) { string home = Path.Combine(Local(), "Discord"), main = Path.Combine(home, "Discord.exe"), up = Path.Combine(home, "Update.exe"); if (path.StartsWith(home + "\\", StringComparison.OrdinalIgnoreCase)) { if (File.Exists(main)) return new[] { main, "" }; if (File.Exists(up)) return new[] { up, "--processStart Discord.exe" }; } }
            return new[] { path, Pages(path) && Crowded(path) ? words + Hello() : words };
        }
        internal static Action<string, string> Run = (exe, words) => { using (Process.Start(new ProcessStartInfo(exe, words) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) })) { } };
        // I browser che sanno rimettere le pagine di prima.
        internal static bool Pages(string path) { string s; return Words.TryGetValue(Path.GetFileNameWithoutExtension(path) ?? "", out s) && s == "--restore-last-session"; }
    }
}
