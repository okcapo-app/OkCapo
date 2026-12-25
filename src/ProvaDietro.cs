#if PROVA
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace OkCapoApp
{
    // La prova con il browser vero gira su una scrivania di Windows a parte, che nessuno vede: niente finestre, niente domande e niente pulsanti nella barra davanti a chi sta usando il PC.
    static class Backstage
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr safety);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr d);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Start { public int Size; public string A, Desktop, Title; public int X, Y, W, H, Cx, Cy, Fill, Flags; public short Show, B; public IntPtr C, In, Out, Err; }
        [StructLayout(LayoutKind.Sequential)] struct Made { public IntPtr Process, Thread; public int Pid, Tid; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessW(string app, StringBuilder line, IntPtr p, IntPtr t, bool inherit, uint flags, IntPtr env, string dir, ref Start s, out Made m);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, int code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        const string Mark = "OKCAPO_DIETRO";

        // I browser veri sempre. OKCAPO_DIETRO=prova manda di la anche gli altri gruppi: serve a provare questa strada con i programmi finti.
        public static bool Needed(string group) { string now = Environment.GetEnvironmentVariable(Mark); return now != "si" && (now == "prova" || group.StartsWith("chrome") || group == "edge"); }
        public static int Run(string[] a)
        {
            string name = "OkCapoProva" + Process.GetCurrentProcess().Id; var d = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); if (d == IntPtr.Zero) { Console.WriteLine("La scrivania a parte non si apre: la prova vera non si fa."); return 3; }
            try
            {
                Environment.SetEnvironmentVariable(Mark, "si"); var s = new Start { Desktop = "WinSta0\\" + name }; s.Size = Marshal.SizeOf(typeof(Start)); Made m; var line = new StringBuilder("\"" + Process.GetCurrentProcess().MainModule.FileName + "\""); foreach (var x in a) line.Append(" \"" + x.TrimEnd('\\') + "\"");
                if (!CreateProcessW(null, line, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null, ref s, out m)) { Console.WriteLine("La prova non parte: " + Marshal.GetLastWin32Error()); return 4; }
                int code = 5; if (WaitForSingleObject(m.Process, 150000) != 0) { TerminateProcess(m.Process, 5); Sweepers(a[1]); } else GetExitCodeProcess(m.Process, out code); CloseHandle(m.Thread); CloseHandle(m.Process); return code;
            }
            finally { CloseDesktop(d); }
        }
        // Prova finita male: un browser su una scrivania che non si vede non lo chiuderebbe piu nessuno. Solo quelli con la cartella di questa prova.
        static void Sweepers(string folder)
        {
            string mine = System.IO.Path.Combine(System.IO.Path.GetFullPath(folder), "browser-"); foreach (var n in new[] { "chrome", "msedge" }) foreach (var p in Process.GetProcessesByName(n)) using (p) { var l = Door.LineOf(p.Id); if (l != null && l.IndexOf(mine, StringComparison.OrdinalIgnoreCase) >= 0) try { p.Kill(); } catch (Exception) { } }
        }
    }
}
#endif
