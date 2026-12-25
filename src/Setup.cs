using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace OkCapoApp
{
    // Mette OkCapo in un posto fisso con i collegamenti, solo se la persona lo chiede. Niente permessi speciali.
    public static class Installer
    {
        const string Entry = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OkCapo";
#if PROVA
        static readonly string Mock = Environment.GetEnvironmentVariable("OKCAPO_INSTALLA"); // le prove installano in una cartella loro
#else
        const string Mock = null;
#endif
        public static string Dir { get { return !string.IsNullOrEmpty(Mock) ? Mock : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "OkCapo"); } }
        public static string Exe { get { return Path.Combine(Dir, "OkCapo.exe"); } }
        static string Me { get { return typeof(Installer).Assembly.Location; } }
        static string[] Links { get { return !string.IsNullOrEmpty(Mock) ? new[] { Path.Combine(Mock, "OkCapo.lnk") } : new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory }.Select(f => Path.Combine(Environment.GetFolderPath(f), "OkCapo.lnk")).ToArray(); } }

        public static bool IsInstalled { get { return File.Exists(Exe) && Reg.Exists("HKCU", Entry); } }
        public static bool RunningInstalled { get { return string.Equals(Path.GetFullPath(Me), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase); } }

        // Aperta da un altra cartella, e non uguale a quella installata: si puo mettere al suo posto.
        public static bool Different { get { try { return IsInstalled && !RunningInstalled && !File.ReadAllBytes(Me).SequenceEqual(File.ReadAllBytes(Exe)); } catch (Exception) { return false; } } }

        // La versione della copia installata, o niente se non si legge.
#if PROVA
        internal static Version Fake; public static Version Version { get { if (string.IsNullOrEmpty(Mock) || !File.Exists(Exe)) return Fake; var v = FileVersionInfo.GetVersionInfo(Exe); return new Version(v.FileMajorPart, v.FileMinorPart); } } // le prove non guardano la copia vera
#else
        public static Version Version { get { try { if (!IsInstalled) return null; var v = FileVersionInfo.GetVersionInfo(Exe); return v.FileMajorPart > 0 ? new Version(v.FileMajorPart, v.FileMinorPart) : null; } catch (Exception) { return null; } } }
#endif

        [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);
        public static void Install()
        {
            bool guard = Guard.Enabled;
            if (!RunningInstalled)
            {
                Guard.Stop(); Directory.CreateDirectory(Dir); string tmp = Exe + ".nuovo";
                try { File.Copy(Me, tmp, true); File.SetAttributes(tmp, FileAttributes.Normal); Swap(tmp); }
                catch (Exception e) { try { File.Delete(tmp); } catch (Exception) { } if (guard && File.Exists(Exe)) try { Guard.Start(); } catch (Exception) { } if (e is UnauthorizedAccessException || e is IOException && ((e.HResult & 0xFFFF) == 32 || (e.HResult & 0xFFFF) == 33)) throw new Friendly("La copia installata di OkCapo è aperta. Chiudila e riprova."); if (e is IOException) throw new Friendly("Non riesco a copiare OkCapo. Guarda se c'è spazio sul disco e riprova."); throw; }
            }
            var v = typeof(Installer).Assembly.GetName().Version;
            foreach (var x in new Dictionary<string, object> { { "DisplayName", "OkCapo" }, { "DisplayVersion", v.Major + "." + v.Minor }, { "Publisher", "OkCapo" }, { "DisplayIcon", Exe }, { "InstallLocation", Dir }, { "InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) }, { "UninstallString", "\"" + Exe + "\" --rimuovi" }, { "EstimatedSize", (int)(new FileInfo(Exe).Length / 1024) }, { "NoModify", 1 }, { "NoRepair", 1 } }) Reg.Set("HKCU", Entry, x.Key, x.Value);
            foreach (var l in Links) try { if (Path.IsPathRooted(l)) Shortcut(l); } catch (Exception e) { Store.Log("ERRORE collegamento: " + e.Message); } // un collegamento che non si crea non ferma il resto
            Store.Log("Installato nel menu Start e sul desktop"); try { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch (Exception) { } if (guard) try { Guard.Start(); } catch (System.ComponentModel.Win32Exception e) { Store.Log("ERRORE guardiano non riacceso: " + e.Message); } // cosi Windows ridisegna subito l'icona nuova
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileExW(string from, string to, uint how);
        // Mette la copia nuova al posto della vecchia in un gesto solo: anche se salta la corrente c'e sempre una delle due, intera. Prima aspetta che la vecchia sia chiusa.
        static void Swap(string fresh)
        {
            if (!File.Exists(Exe)) { File.Move(fresh, Exe); return; }
            File.SetAttributes(Exe, FileAttributes.Normal); for (int i = 0; ; i++) try { using (File.Open(Exe, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) break; } catch (Exception e) { if (i >= 20 || !(e is IOException || e is UnauthorizedAccessException)) throw; Thread.Sleep(100); }
            using (var f = new FileStream(fresh, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) f.Flush(true); // prima tutto sul disco, poi lo scambio
            for (int i = 0; !MoveFileExW(fresh, Exe, 1 | 8); i++) { int e = Marshal.GetLastWin32Error(); if (e != 5 && e != 32) throw new IOException("scambio non riuscito, " + new System.ComponentModel.Win32Exception(e).Message); if (i >= 30) throw new UnauthorizedAccessException("scambio non riuscito: il file e in uso"); Thread.Sleep(100); }
        }
        // Rimette una copia di prima, tenuta da parte dall'aggiornamento.
        internal static void Restore(string back)
        {
            if (File.Exists(Exe) && File.ReadAllBytes(Exe).SequenceEqual(File.ReadAllBytes(back))) return; bool guard = Guard.Enabled; Guard.Stop(); string tmp = Exe + ".nuovo"; File.Copy(back, tmp, true); Swap(tmp);
            var v = Version; if (v != null) Reg.Set("HKCU", Entry, "DisplayVersion", v.ToString(2)); if (guard) try { Guard.Start(); } catch (System.ComponentModel.Win32Exception) { }
        }
        // Toglie guardiano, collegamenti e copia. Il profilo e l'elenco delle modifiche restano, per poterle ancora annullare.
        public static void Remove()
        {
            Guard.Disable(); if (Permit.On) try { Permit.Take(); } catch (Exception e) { Store.Log("ERRORE permesso della misura non tolto: " + e.Message); }
            if (!RunningInstalled && File.Exists(Exe)) try { File.SetAttributes(Exe, FileAttributes.Normal); File.Delete(Exe); } catch (Exception e) { if (e is IOException || e is UnauthorizedAccessException) throw new Friendly("La copia installata di OkCapo è aperta. Chiudila e riprova."); throw; }
            foreach (var l in Links) try { File.Delete(l); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            using (var r = Reg.Root("HKCU")) r.DeleteSubKeyTree(Entry, false); Store.Log("Disinstallato"); if (RunningInstalled) return;
            try { if (Directory.Exists(Dir) && !Directory.EnumerateFileSystemEntries(Dir).Any()) Directory.Delete(Dir); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        // Un programma non puo cancellare se stesso mentre e aperto: l'ultimo gesto resta alla persona.
        public static void ShowLeftover() { try { using (Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + Dir + "\"") { UseShellExecute = true })) { } } catch (Exception e) { Store.Log("ERRORE " + e.Message); } }

        // Da "App installate" di Windows.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int RemoveMain()
        {
            int n = Store.All().Select(k => k.Id).Distinct().Count();
            string t = "Tolgo il guardiano, i collegamenti e la copia installata." + (Permit.On ? " Windows ti chiede una conferma: serve a togliere il permesso della misura." : "") + (n > 0 ? "\n\n" + (n == 1 ? "C'è una modifica ancora attiva: resta com'è." : "Ci sono " + n + " modifiche ancora attive: restano come sono.") + " Per annullarle premi No, apri OkCapo e vai in Cronologia." : "") + "\n\nIl profilo, le partite e i valori di prima restano nella cartella %LOCALAPPDATA%\\OkCapo. Se la cancelli, le modifiche ancora attive non si possono più annullare.\n\nDisinstallo OkCapo?";
            if (System.Windows.Forms.MessageBox.Show(t, "OkCapo", System.Windows.Forms.MessageBoxButtons.YesNo, System.Windows.Forms.MessageBoxIcon.Question, System.Windows.Forms.MessageBoxDefaultButton.Button2) != System.Windows.Forms.DialogResult.Yes) return 0;
            try { Remove(); System.Windows.Forms.MessageBox.Show(RunningInstalled ? "Quasi finito. Adesso ti apro la cartella: metti “OkCapo” nel Cestino." : "OkCapo è stato tolto.", "OkCapo"); if (RunningInstalled) ShowLeftover(); return 0; }
            catch (Exception e) { System.Windows.Forms.MessageBox.Show(e is Friendly ? e.Message : "Qualcosa non è andato: " + e.Message, "OkCapo"); return 1; }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, IntPtr d, uint f); void GetIDList(out IntPtr p); void SetIDList(IntPtr p);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr h, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
        static void Shortcut(string file)
        {
            var o = new ShellLink(); try { var l = (IShellLinkW)o; l.SetPath(Exe); l.SetWorkingDirectory(Dir); l.SetIconLocation(Exe, 0); l.SetDescription("Controlla il PC e lo migliora"); ((IPersistFile)o).Save(file, true); } finally { Marshal.ReleaseComObject(o); }
        }
    }

    // Il rapporto da mandare a chi aiuta: componenti e risultati, senza nomi di persone, indirizzi o numeri di serie.
    public static class Reports
    {
        public static string Text(ScanResult r)
        {
            var s = new StringBuilder(); var it = CultureInfo.GetCultureInfo("it-IT"); s.AppendLine("RAPPORTO DI OKCAPO").AppendLine(r.When.ToString("d MMMM yyyy, HH:mm", it)).AppendLine("Fatto con OkCapo " + Latest.Mine.ToString(2)).AppendLine();
            s.AppendLine("Voto: " + r.Score + " su 100. " + r.Word + ".").AppendLine("È il punteggio di OkCapo, non di Microsoft.").AppendLine(); var pc = r.Pc;
            s.AppendLine("IL PC").AppendLine("Windows: " + (pc.Win11 ? "11" : "10") + ", build " + pc.Build + "." + pc.Ubr).AppendLine("Processore: " + pc.Cpu).AppendLine("Memoria: " + pc.RamGb + " GB"); Safe(() => { var all = System.Diagnostics.Process.GetProcesses(); foreach (var p in all) p.Dispose(); s.AppendLine("Processi aperti adesso: " + all.Length); });
            Safe(() => { foreach (var c in pc.Cards) s.AppendLine("Scheda video: " + c.Name + (string.IsNullOrEmpty(c.Driver) ? "" : ", driver " + c.Driver)); }); Safe(() => { foreach (var d in pc.Disks.Where(d => !d.Usb)) s.AppendLine("Disco: " + d.Name + ", " + (d.Size / 1e9).ToString("0", it) + " GB"); }); Safe(() => { foreach (var x in pc.Screens) s.AppendLine("Schermo: " + x.Name + ", " + x.Width + "x" + x.Height + " a " + x.Hz + " Hz"); });
            var words = new Dictionary<Level, string> { { Level.Problem, "DA SISTEMARE" }, { Level.Advice, "CONSIGLI" }, { Level.Info, "DA SAPERE" }, { Level.Unknown, "NON VERIFICATO" }, { Level.Ok, "A POSTO" } };
            foreach (var w in words) { var l = r.Findings.Where(f => f.Level == w.Key).ToList(); if (l.Count == 0) continue; s.AppendLine().AppendLine(w.Value); foreach (var f in l) s.AppendLine("- [" + f.Area + "] " + f.Title + (string.IsNullOrEmpty(f.Detail) ? "" : ": " + f.Detail)); }
            Safe(() => { var k = Store.All().Select(x => x.Id).Distinct().ToList(); if (k.Count == 0) return; s.AppendLine().AppendLine("CAMBIATO DA OKCAPO"); foreach (var id in k) { Mod m = null; try { m = Catalog.Find(id); } catch (Exception) { } s.AppendLine("- " + (m == null ? "una modifica che non c'è più" : m.Title)); } });
            Safe(() => { var l = Learn.Rows(Game.Recent()); if (l.Count == 0) return; s.AppendLine().AppendLine("GIOCHI DA IMPARARE"); foreach (var x in l) s.AppendLine("- " + x); });
            return Hide(s.ToString());
        }
        // L'ultima pulizia, uguale per tutto quello che puo uscire da qui: ne il nome di chi usa il PC ne quello del PC.
        internal static string Hide(string t)
        {
            string user = Environment.UserName, box = Environment.MachineName; if (user.Length > 2) t = Replace(t, user, "(utente)"); if (box.Length > 3) t = Replace(t, box, "(questo PC)"); return t;
        }
        static void Safe(Action a) { try { a(); } catch (Exception) { } }
        static string Replace(string t, string what, string with) { return System.Text.RegularExpressions.Regex.Replace(t, @"(?<!\w)" + System.Text.RegularExpressions.Regex.Escape(what) + @"(?!\w)", with, System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
    }

    public static class Program
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool SetDllDirectoryW(string s);
        [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint f);
        [DllImport("kernel32.dll")] static extern bool SetProcessMitigationPolicy(int policy, ref uint value, IntPtr size);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr t, int c, out int v, int n, out int r);
        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)] static extern bool WTSQuerySessionInformationW(IntPtr s, int session, int c, out IntPtr p, out int n);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);

        // Le librerie si prendono solo da Windows, mai dalla cartella dei download o dalla rete.
        static void Harden(bool admin)
        {
            Action<int, uint> set = (p, v) => { try { SetProcessMitigationPolicy(p, ref v, new IntPtr(4)); } catch (EntryPointNotFoundException) { } };
            // La 10 passa ai programmi aperti da qui: mai nella finestra, o i giochi perdono le mod.
            SetDllDirectoryW(""); if (!admin) return; set(10, 7); set(6, 1);
            set(16, 1); try { SetDefaultDllDirectories(0x800); } catch (EntryPointNotFoundException) { }
        }
        [STAThread]
        public static int Main(string[] a)
        {
            string what = a.Length > 0 ? a[0] : "";
#if PROVA
            Harden(what == "--admin" || Environment.GetEnvironmentVariable("OKCAPO_DURO") == "si"); // le prove girano anche con le protezioni della parte da amministratore
#else
            Harden(what == "--admin");
#endif
#if PROVA
            var dir = Environment.GetEnvironmentVariable("OKCAPO_DATI"); if (!string.IsNullOrEmpty(dir)) Store.Dir = dir;
#endif
            switch (what) { case "--admin": return Elevated.AdminMain(a); case "--guardiano": return Guard.GuardMain(a.Length > 1 && a[1] == "dopo"); case "--rimuovi": return Installer.RemoveMain(); }
#if PROVA
            if (what.StartsWith("--prova-", StringComparison.Ordinal)) return Prova.Run(a);
#endif
            string no = WrongAccount(); if (no != null) { Box(no); return 2; } if (what == "--aggiorna") return Renew.Finish(a); int done;
            bool mine; using (var m = new Mutex(true, @"Local\OkCapoFinestra", out mine)) using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\OkCapoMostra"))
            {
                if (!mine) { if (Older()) { Box("OkCapo è già aperta, ed è la versione vecchia. Chiudi la sua finestra e apri di nuovo questa: ti chiederà se aggiornare."); return 0; } AllowSetForegroundWindow(-1); show.Set(); return 0; } try { done = Window(show, null); } finally { m.ReleaseMutex(); }
            }
            Tally.Goodbye(); return done;
        }
        // Questa copia e piu nuova di quella installata, e aperta adesso c'e proprio quella vecchia?
        static bool Older()
        {
            try { var v = Installer.Version; if (v == null || Installer.RunningInstalled || !(Latest.Mine > v)) return false; } catch (Exception) { return false; }
            foreach (var p in Process.GetProcessesByName("OkCapo")) using (p) try { if (p.MainWindowHandle != IntPtr.Zero && string.Equals(Game.PathOf(p.Id), Installer.Exe, StringComparison.OrdinalIgnoreCase)) return true; } catch (Exception) { } return false;
        }
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        [MethodImpl(MethodImplOptions.NoInlining)] static void Box(string t) { System.Windows.Forms.MessageBox.Show(t, "OkCapo", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Information); }

        // Aperto come amministratore cambierebbe le impostazioni della persona sbagliata: meglio il doppio clic normale.
        internal static string WrongAccount()
        {
            using (var id = WindowsIdentity.GetCurrent())
            {
                int type, n; if (!GetTokenInformation(id.Token, 18, out type, 4, out n)) type = 1;
                if (type == 2) return "OkCapo è stato aperto come amministratore.\n\nChiudilo e aprilo con un doppio clic normale: quando serve il permesso, lo chiede da solo."; IntPtr p;
                if (WTSQuerySessionInformationW(IntPtr.Zero, -1, 5, out p, out n)) { string user = Marshal.PtrToStringUni(p); WTSFreeMemory(p); if (!string.IsNullOrEmpty(user) && !id.Name.EndsWith("\\" + user, StringComparison.OrdinalIgnoreCase)) return "OkCapo è stato aperto con un altro account di Windows.\n\nAprilo con un doppio clic normale dal tuo account."; }
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int Window(EventWaitHandle show, Action<MainUi> ready)
        {
            var app = new System.Windows.Application(); Action<string, Exception> note = (w, e) => Store.Log("ERRORE " + w + ": " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { var x = e.ExceptionObject as Exception; if (x != null) note("grave", x); try { if (MainUi.Trial != null) Displays.Revert(MainUi.Trial); } catch (Exception) { } try { Precedence.Stop(); } catch (Exception) { } };
            TaskScheduler.UnobservedTaskException += (s, e) => { note("in sottofondo", e.Exception); e.SetObserved(); };
            var ui = new MainUi(); MainUi.Renewed = n => ui = n; app.DispatcherUnhandledException += (s, e) => { note("nella finestra", e.Exception); var c = e.Exception as COMException;
                if (c != null && c.ErrorCode == unchecked((int)0x88980406)) { try { Turbo.Stop(); } catch (Exception) { } Box("La scheda video ha avuto un problema e OkCapo non può più disegnare la finestra. Chiudilo e riaprilo."); Environment.Exit(1); }
                e.Handled = true; ui.Trouble(e.Exception); };
            app.SessionEnding += (s, e) => ui.leaving = true; // il PC si spegne: mai trattenerlo
            // Se si apre una seconda volta, viene avanti questa finestra.
            var wait = ThreadPool.RegisterWaitForSingleObject(show, (o, late) => app.Dispatcher.BeginInvoke(new Action(ui.Front)), null, -1, false);
            if (ready != null) ready(ui);
            try { return app.Run(ui.Win); } finally { wait.Unregister(null); }
        }
    }
}
