using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace OkCapoApp
{
    // Le impostazioni NVIDIA di un gioco solo, le stesse del Pannello di controllo NVIDIA. Funzioni e numeri pubblicati da NVIDIA (github.com/NVIDIA/nvapi).
    // Non si entra nel gioco: si scrive nell'elenco del driver, e si puo togliere tutto.
    public static class Drs
    {
        public const uint Power = 0x1057EB71, Queue = 0x007BA09E; const int SettingVer = 0x13020, AppVer = 0x13008, ProfileVer = 0x11014, Missing = -160, NoProgram = -166;
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern IntPtr Query(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Plain();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Make(out IntPtr s);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int One(IntPtr s);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Two(IntPtr s, IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Three(IntPtr s, IntPtr p, IntPtr data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int New(IntPtr s, IntPtr data, out IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int App(IntPtr s, IntPtr name, out IntPtr p, IntPtr app);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Get_(IntPtr s, IntPtr p, uint id, IntPtr setting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Id_(IntPtr s, IntPtr p, uint id);
        static T F<T>(uint id) where T : class { var p = Query(id); if (p == IntPtr.Zero) throw new EntryPointNotFoundException(); return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T; }
        static void Must(int code) { if (code != 0) throw new Friendly("Il driver NVIDIA non ha accettato la modifica (codice " + code + "). Non è cambiato niente."); }

        // Un lavoro sull'elenco del driver: si apre, si legge o si cambia, si salva solo alla fine. Se qualcosa va storto non si salva niente.
        sealed class Desk : IDisposable
        {
            public IntPtr S; readonly IntPtr big = Marshal.AllocHGlobal(24576), name = Marshal.AllocHGlobal(4096);
            public Desk()
            {
                try { if (F<Plain>(0x0150E828)() != 0 || F<Make>(0x0694D52E)(out S) != 0) { S = IntPtr.Zero; throw new EntryPointNotFoundException(); } if (F<One>(0x375DBD6B)(S) != 0) throw new EntryPointNotFoundException(); }
                catch (Exception) { Dispose(); throw; }
            }
            IntPtr Blank(int version) { for (int i = 0; i < 24576; i += 4) Marshal.WriteInt32(big, i, 0); Marshal.WriteInt32(big, version); return big; }
            void Write(IntPtr p, int at, string s) { if (s.Length > 200) throw new Friendly("Il nome di un programma è troppo lungo per il driver."); var c = s.ToCharArray(); Marshal.Copy(c, 0, IntPtr.Add(p, at), c.Length); Marshal.WriteInt16(p, at + c.Length * 2, 0); }
            // Il profilo a cui il driver assegna questo programma. Zero = nessuno.
            public IntPtr Of(string exe)
            {
                Write(name, 0, exe); IntPtr p; int e = F<App>(0xEEE566B2)(S, name, out p, Blank(AppVer)); if (e == 0) return p; if (e == NoProgram || e == Missing || e == -163 || e == -182) return IntPtr.Zero; throw new Friendly("Il driver NVIDIA non risponde come mi aspetto (codice " + e + ").");
            }
            public string Name(IntPtr p, out bool theirs, out int settings) { Must(F<Three>(0x61CD6FD6)(S, p, Blank(ProfileVer))); theirs = Marshal.ReadInt32(big, 4104) != 0; settings = Marshal.ReadInt32(big, 4112); return Marshal.PtrToStringUni(IntPtr.Add(big, 4)); }
            // Il valore scritto per quel profilo; null = nessuno, decide il driver.
            public uint? Read(IntPtr p, uint id, out uint? factory)
            {
                factory = null; int e = F<Get_>(0x73BF8338)(S, p, id, Blank(SettingVer)); if (e == Missing) return null; Must(e); if (Marshal.ReadInt32(big, 4104) != 0) throw new Friendly("Il driver NVIDIA usa un tipo di valore che non conosco: per sicurezza non lo tocco.");
                if (Marshal.ReadInt32(big, 4116) != 0) factory = unchecked((uint)Marshal.ReadInt32(big, 4120)); int where = Marshal.ReadInt32(big, 4108); return where == 0 ? unchecked((uint)Marshal.ReadInt32(big, 8220)) : (uint?)null; // un valore che viene dalle impostazioni generali non e del gioco
            }
            public void Put(IntPtr p, uint id, uint v) { Blank(SettingVer); Marshal.WriteInt32(big, 4100, unchecked((int)id)); Marshal.WriteInt32(big, 8220, unchecked((int)v)); Must(F<Three>(0x577DD202)(S, p, big)); }
            public void Factory(IntPtr p, uint id) { int e = F<Id_>(0x53F0381E)(S, p, id); if (e != 0 && e != Missing) Must(e); }
            public void Drop(IntPtr p, uint id) { int e = F<Id_>(0xE4A26362)(S, p, id); if (e != 0 && e != Missing) Must(e); }
            public void Remove(IntPtr p) { Must(F<Two>(0x17093206)(S, p)); }
            public IntPtr Find(string profile) { Write(name, 0, profile); IntPtr p = IntPtr.Zero; var f = F<New>(0x7E4A9A0B); return f(S, name, out p) == 0 ? p : IntPtr.Zero; }
            public IntPtr Create(string profile) { Blank(ProfileVer); Write(big, 4, profile); Marshal.WriteInt32(big, 4100, 1); IntPtr p; Must(F<New>(0xCC176068)(S, big, out p)); return p; }
            public void Add(IntPtr p, string exe) { Blank(AppVer); Write(big, 8, exe); Write(big, 8 + 4096, exe); Must(F<Three>(0x4347A9DE)(S, p, big)); }
            public void Save() { Must(F<One>(0xFCBC7E14)(S)); }
            public void Dispose() { try { if (S != IntPtr.Zero) F<One>(0xDAD9CFF8)(S); } catch (Exception) { } S = IntPtr.Zero; Marshal.FreeHGlobal(big); Marshal.FreeHGlobal(name); }
        }
        static readonly object gate = new object();
        // null = scheda non NVIDIA o driver che non risponde.
        [ThreadStatic] static Desk open; // l'elenco gia aperto da Together, solo per leggere
        static T Try<T>(Func<Desk, T> work, T otherwise) { lock (gate) try { if (open != null) return work(open); using (var d = new Desk()) return work(d); } catch (DllNotFoundException) { return otherwise; } catch (EntryPointNotFoundException) { return otherwise; } catch (BadImageFormatException) { return otherwise; } }
        // Tante letture in fila con l'elenco aperto una volta sola: aprirlo costa circa un sesto di secondo.
        public static T Together<T>(Func<T> work)
        {
            lock (gate)
            {
                if (open != null) return work(); try { open = new Desk(); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } catch (BadImageFormatException) { }
                try { return work(); } finally { if (open != null) open.Dispose(); open = null; }
            }
        }
        static T Look<T>(Func<Desk, T> work) { lock (gate) return open != null ? work(open) : Do(work); }
        // Chi scrive apre sempre un elenco suo: una scrittura andata male non deve restare a meta in quello usato per leggere.
        static T Do<T>(Func<Desk, T> work) { lock (gate) try { T r; using (var d = new Desk()) r = work(d); if (open != null) { open.Dispose(); open = null; open = new Desk(); } return r; } catch (DllNotFoundException) { throw new Friendly("Il driver NVIDIA non c'è più."); } catch (EntryPointNotFoundException) { throw new Friendly("Il driver NVIDIA non risponde: riprova dopo aver riavviato il PC."); } }

        const string Mine = "OkCapo - "; // cosi si riconosce anche nel Pannello di controllo NVIDIA
        // Il programma che disegna FiveM cambia nome a ogni versione del gioco: si prendono tutti quelli che ci sono.
        public static string FiveMFolder = Path.Combine(Path.GetDirectoryName(FiveM.Exe), "FiveM.app", "data", "cache", "subprocess");
        public static Func<string, List<string>> Own = Draws; // i giochi a cui il profilo lo crea OkCapo; le prove ne mettono uno finto
        static List<string> Draws(string id)
        {
            if (id != "fivem") return null; var l = new List<string>(); l.Add("FiveM_GTAProcess.exe");
            try { if (Directory.Exists(FiveMFolder)) l.AddRange(Directory.GetFiles(FiveMFolder, "FiveM*GTAProcess.exe").Select(Path.GetFileName)); } catch (Exception) { } return l.Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToList();
        }
        static bool Ours(Desk d, IntPtr p) { bool theirs; int n; return d.Name(p, out theirs, out n).StartsWith(Mine, StringComparison.Ordinal) && !theirs; }
        // Questo programma sta gia in un profilo di altri: della persona, o di NVIDIA.
        static bool Else(Desk d, string exe) { var p = d.Of(exe); return p != IntPtr.Zero && !Ours(d, p); }
        // Il profilo che vale per questo gioco. Per quelli che crea OkCapo conta solo il suo: i profili di altri non si toccano. whole = copre tutti i suoi programmi; mine = l'ha creato OkCapo.
        static IntPtr Seat(Desk d, bool own, IList<string> exes, out bool whole, out bool mine)
        {
            whole = mine = false; bool theirs; int n;
            if (!own) { foreach (var x in exes) { var p = d.Of(x); if (p == IntPtr.Zero) continue; d.Name(p, out theirs, out n); if (!theirs) continue; whole = true; return p; } return IntPtr.Zero; }
            var all = exes.Select(d.Of).ToList(); foreach (var p in all.Where(x => x != IntPtr.Zero).Distinct()) if (Ours(d, p)) { mine = true; whole = all.All(x => x == p); return p; } return IntPtr.Zero;
        }
        static Friendly Taken() { return new Friendly("Nel Pannello di controllo NVIDIA hai già impostazioni tue per questo gioco, in un altro profilo: per non fare confusione non le tocco."); }
        // Un profilo nostro senza piu niente dentro sparisce.
        static void Tidy(Desk d, IntPtr p) { bool theirs; int left; d.Name(p, out theirs, out left); if (left == 0 && Ours(d, p)) d.Remove(p); }
        // I programmi del gioco dentro al nostro profilo: FiveM ne scarica uno nuovo per ogni versione, e deve valere anche per quello.
        static Slot Crew(string title, IList<string> exes)
        {
            return new Slot
            {
                Id = "programmi", On = "tutti", Off = null, Is = v => "tutti".Equals(v), Allowed = v => false, Like = (x, y) => Values.Same(x, y) || "tutti".Equals(x) && "alcuni".Equals(y) || "alcuni".Equals(x) && "tutti".Equals(y) || y == null, // annullando, il profilo resta se la persona ci ha messo dentro altre voci sue
                Get = () => Look<object>(d => { bool whole, mine; var p = Seat(d, true, exes, out whole, out mine); return whole ? "tutti" : mine ? "alcuni" : null; }),
                Put = v => Do<object>(d =>
                {
                    bool whole, mine; var p = Seat(d, true, exes, out whole, out mine); if (!"tutti".Equals(v)) { if (mine) { Tidy(d, p); d.Save(); } return null; } if (whole) return null; if (exes.Any(x => Else(d, x))) throw Taken();
                    if (p == IntPtr.Zero) { p = d.Find(Mine + title); if (p == IntPtr.Zero) p = d.Create(Mine + title); } foreach (var x in exes) { var q = d.Of(x); if (q == IntPtr.Zero) d.Add(p, x); else if (q != p) throw Taken(); } d.Save(); return null;
                })
            };
        }
        static Slot Item(bool own, IList<string> exes, string slot, uint setting, int on)
        {
            return new Slot
            {
                Id = slot, On = on, Off = null, Is = v => Values.Same(v, on), Allowed = v => false,
                Like = (x, y) => Values.Same(x, y) || x is int && y == null && Look(d => { bool whole, mine; var p = Seat(d, own, exes, out whole, out mine); uint? fac; return p != IntPtr.Zero && d.Read(p, setting, out fac) != null && fac != null && fac.Value == unchecked((uint)(int)x); }), // un driver nuovo ha aggiunto il suo valore di fabbrica dove prima non c'era niente
                Get = () => Look<object>(d => { bool whole, mine; var p = Seat(d, own, exes, out whole, out mine); if (p == IntPtr.Zero) return null; uint? fac; var v = d.Read(p, setting, out fac); return v == null ? null : (object)unchecked((int)v.Value); }),
                Put = v => Do<object>(d =>
                {
                    bool whole, mine, theirs; int left; var p = Seat(d, own, exes, out whole, out mine); if (p == IntPtr.Zero) { if (v == null) return null; throw Taken(); } d.Name(p, out theirs, out left); uint? fac; d.Read(p, setting, out fac);
                    if (v == null) { if (theirs) d.Factory(p, setting); else d.Drop(p, setting); Tidy(d, p); } else { uint want = unchecked((uint)Convert.ToInt32(v)); if (fac != null && fac.Value == want) d.Factory(p, setting); else d.Put(p, setting, want); } d.Save(); return null;
                })
            };
        }
        // Nomi che hanno tanti programmi diversi: il profilo trovato potrebbe essere di un altro gioco.
        static readonly System.Text.RegularExpressions.Regex Vague = new System.Text.RegularExpressions.Regex(@"^(java|unins|setup|install|vc_?redist|dotnet|dxsetup|unity|crash|easyanticheat|battleye|be(service|client)|steam|epic|ue4prereq|ueprereq|start_protected|nw\.|chrome|msedge|firefox|electron|hl2|ue4game|unrealgame|python|cmd\.|powershell)|launcher|crash|report|cef|webengine|webhelper|subprocess|helper|^(game|client|main|app|start|play|bin|server|updater?|helper|config|settings|benchmark|editor)(64|32)?\.exe$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static string[] Kept(string id) { var p = Store.Pref("nvidia-gioco|" + id, "").Split('|'); return p.Length == 2 ? p : new[] { "", "" }; }
        // La modifica per un gioco; null = qui non si puo (altra marca, gioco senza profilo NVIDIA).
        public static Mod For(string id, string title, IList<string> programs) { return For(id, title, programs, null); }
        // guarded = il gioco ha BattlEye? Si chiede solo se serve: guardare la cartella costa.
        static Mod For(string id, string title, IList<string> programs, Func<bool> guarded)
        {
            // Per gli altri giochi conta un programma solo: quello visto davanti mentre si giocava, se NVIDIA lo conosce. Si scrive quale: cosi si annulla anche se il gioco non c'e piu.
            var ours = Own(id); bool own = ours != null, had = Store.All().Any(k => k.Id == "nvidia|" + id); var kept = Kept(id); string known = null, called = ""; List<string> exes;
            if (own) exes = Try(d => { var free = ours.Where(x => !Else(d, x)).ToList(); return free.Count == ours.Count || had ? free : null; }, null);
            else
            {
                var maybe = had && kept[1].Length > 0 ? new List<string> { kept[1] } : (programs ?? new string[0]).Where(x => !string.IsNullOrEmpty(x) && x.Length <= 200 && !Vague.IsMatch(x.Substring(x.LastIndexOf('\\') + 1))).ToList();
                if (maybe.Count > 0) known = Try(d => { bool whole, mine, theirs; int n; foreach (var x in maybe) { var p = Seat(d, false, new[] { x }, out whole, out mine); if (p != IntPtr.Zero) { called = d.Name(p, out theirs, out n); return x; } } return null; }, null); exes = known == null ? null : new List<string> { known };
            }
            if (exes == null || exes.Count == 0) return null;
            string who = called.Length > 0 ? " Per NVIDIA questo gioco è “" + called + "”." : "";
            var made = new Mod { Before = () => { if (!own) Store.SetPref("nvidia-gioco|" + id, title.Replace('|', ' ') + "|" + known); }, Id = "nvidia|" + id, Group = "Giochi", Title = "Scheda video pronta per " + title, Info = "Due voci del Pannello di controllo NVIDIA, solo per questo gioco: la scheda resta alla velocità piena invece di rallentare quando può e, nei giochi DirectX 11 come FiveM, tiene in coda una sola immagine invece di più." + who,
                Slots = (own ? new[] { Crew(title, exes) } : new Slot[0]).Concat(new[] { Item(own, exes, "potenza", Power, 1), Item(own, exes, "coda", Queue, 1) }).ToArray() };
            return !own && guarded != null && guarded() ? Guarded(made, title, who) : made;
        }
        // Con BattlEye la voce "una immagine in coda" non si mette. Se l'aveva messa OkCapo si propone di toglierla: torna il valore che c'era prima, e il resto non si muove. Se c'e per scelta di altri non la si tocca.
        internal static Mod Guarded(Mod m, string title, string who)
        {
            var queue = m.Slots.First(s => s.Id == "coda"); var rest = m.Slots.Where(s => s != queue).ToArray(); var k = Store.Find(m.Id, "coda"); m.Info = Shield.One + who; if (k == null) { m.Slots = rest; return m; }
            var now = queue.Get(); var like = queue.Like; Func<object, bool> off = v => !Values.Same(v, 1) || like(v, null); // se 1 e il valore di fabbrica di NVIDIA non c'e niente da togliere
            queue.Is = off; if (off(now)) { queue.On = queue.Off = now; return m; } // gia tolta da qualcuno: resta solo l'appunto da chiudere
            queue.On = queue.Off = Values.Same(k.Orig, 1) ? null : k.Orig; foreach (var s in rest) { s.On = s.Off = s.Get(); s.Is = v => true; } m.Title = Shield.Off(title); m.Info = Shield.OffWhy; return m;
        }
        // Vero se questa modifica serve a togliere la bassa latenza messa da una versione vecchia di OkCapo, e non l'ha ancora fatto.
        internal static bool Sheds(Mod m) { var q = m == null ? null : m.Slots.FirstOrDefault(s => s.Id == "coda"); return q != null && !Values.Same(q.On, 1) && !q.Is(q.Get()); }
        // Chi l'ha gia accesa la tiene accesa anche per i programmi che FiveM ha scaricato dopo.
        public static bool Follow(Mod m) { if (m == null || !m.Touched || m.Slots[0].Id != "programmi" || !"alcuni".Equals(m.Slots[0].Get())) return false; try { m.Slots[0].Put("tutti"); return true; } catch (Friendly) { return false; } }
        // FiveM ha gia un profilo che non e nostro: si lascia com'e, e lo si dice.
        public static bool Busy(string id) { var ours = Own(id); return ours != null && Try(d => ours.Any(x => Else(d, x)), false); }
        internal static int Profiles() { return Try(d => { int n; return F<Num>(0x1DAE4FBC)(d.S, out n) == 0 ? n : -1; }, -1); }
#if PROVA
        // Le prove fanno quello che farebbe una persona dal Pannello di controllo NVIDIA: una voce in piu nel profilo finto. v = null la toglie.
        internal static void Wipe(string title) { if (title != "Prova finta") return; Do(d => { var p = d.Find(Mine + title); if (p != IntPtr.Zero) { d.Remove(p); d.Save(); } return 0; }); } // un avanzo di prove interrotte
        internal static void Poke(string title, uint setting, uint? v) { Do(d => { var p = d.Find(Mine + title); if (p == IntPtr.Zero) return 0; if (v == null) { d.Drop(p, setting); Tidy(d, p); } else d.Put(p, setting, v.Value); d.Save(); return 0; }); }
#endif
        internal static bool Exists(string title) { return Try(d => d.Find(Mine + title) != IntPtr.Zero, false); }
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Num(IntPtr s, out int n);
        public static bool Here { get { return File.Exists(Path.Combine(Environment.SystemDirectory, "nvapi64.dll")); } } // senza il driver NVIDIA non serve guardare le cartelle dei giochi
        public static Mod For(Game g) { return g == null || g.IsRiot ? null : For(g.Id, g.Title, new[] { Force.Main(g.Id) }, () => Shield.BattlEye(g)); }
        // Per la Cronologia: si annulla tutta la modifica, non una voce sola. BattlEye qui non conta, e la cartella del gioco non si guarda.
        public static Mod Find(string id) { if (!id.StartsWith("nvidia|", StringComparison.Ordinal)) return null; string which = id.Substring(7); var g = Game.Recent().FirstOrDefault(x => x.Id == which); if (g != null && !g.IsRiot) return For(g.Id, g.Title, new[] { Force.Main(g.Id) }); return For(which, which == "fivem" ? "FiveM" : Kept(which)[0].Length > 0 ? Kept(which)[0] : "un gioco tolto", null); }
    }
}
