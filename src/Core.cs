using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: System.Reflection.AssemblyTitle("OkCapo")]
[assembly: System.Reflection.AssemblyProduct("OkCapo")]
[assembly: System.Reflection.AssemblyDescription("Controlla il PC e lo migliora, un passo alla volta.")]
[assembly: System.Reflection.AssemblyCompany("OkCapo")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 OkCapo. Programma libero, licenza GPL 3.0. github.com/okcapo-app/OkCapo")]
[assembly: System.Reflection.AssemblyVersion("5.3.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("5.3.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace OkCapoApp
{
    // Un errore da mostrare cosi com'e: frase intera, scritta per chi usa l'app.
    public class Friendly : Exception { public Friendly(string message) : base(message) { } }
    public class Denied : Friendly { public Denied(string message) : base(message) { } } // la persona ha detto di no alla conferma di Windows
    public class Slow : Friendly { public Slow() : base("Windows non ha risposto in tempo. Se la modifica arriva lo stesso, la trovi in Cronologia e da lì la puoi annullare.") { } }

    public static class Values
    {
        public static bool Same(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null; if (a.GetType() != b.GetType()) return false;
            var m = a as string[]; if (m != null) return m.SequenceEqual((string[])b, StringComparer.OrdinalIgnoreCase); var x = a as byte[]; var y = b as byte[];
            if (x != null || y != null) return x != null && y != null && x.SequenceEqual(y);
            return string.Equals(Convert.ToString(a, CultureInfo.InvariantCulture), Convert.ToString(b, CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        }
        public static string Encode(object v)
        {
            if (v == null) return "vuoto\t";
            if (v is int) return "numero\t" + ((int)v).ToString(CultureInfo.InvariantCulture);
            if (v is string) return "testo\t" + Uri.EscapeDataString((string)v);
            if (v is byte[]) return "byte\t" + Convert.ToBase64String((byte[])v);
            if (v is string[]) return "righe\t" + string.Join("|", ((string[])v).Select(Uri.EscapeDataString).ToArray());
            throw new Friendly("Questo valore di Windows è di un tipo che non conosco: per sicurezza non lo tocco.");
        }
        public static object Decode(string type, string text)
        {
            switch (type)
            {
                case "vuoto": return null;
                case "numero": return int.Parse(text, CultureInfo.InvariantCulture);
                case "testo": return Uri.UnescapeDataString(text);
                case "byte": return Convert.FromBase64String(text);
                case "righe": return text.Length == 0 ? new string[0] : text.Split('|').Select(Uri.UnescapeDataString).ToArray();
            }
            throw new FormatException("tipo sconosciuto");
        }
    }

    // Quello che c'era prima di una modifica, e quello che ci ha messo OkCapo.
    public class Kept
    {
        public string Id, Slot;
        public object Orig, Ours;
        public bool KnowsOurs = true;
        public DateTime When;
    }

    // Il taccuino di OkCapo. Ogni scrittura e protetta: due copie dell'app non si pestano i piedi
    // e se manca la corrente a meta resta valido il file di prima.
    public static class Store
    {
        public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OkCapo");
        static string FilePath { get { return Path.Combine(Dir, "valori-prima.txt"); } }
        static readonly object gate = new object();
        // Il nome con cui finestra e guardiano si riconoscono. Nelle prove ogni copia ha il suo, cosi non si disturbano.
        public static string Shared(string name)
        {
#if PROVA
            name += "-" + (Dir ?? "").ToLowerInvariant().Aggregate(17, (a, c) => unchecked(a * 31 + c)).ToString("x8", CultureInfo.InvariantCulture);
#endif
            return @"Local\" + name;
        }

        static T Locked<T>(Func<T> work)
        {
            lock (gate)
                using (var m = new Mutex(false, Shared("OkCapoTaccuino")))
                {
                    bool mine;
                    try { mine = m.WaitOne(8000); } catch (AbandonedMutexException) { mine = true; }
                    if (!mine) throw new Friendly("Un'altra finestra di OkCapo sta scrivendo. Riprova tra poco.");
                    try { return work(); } finally { m.ReleaseMutex(); }
                }
        }
        static List<string> odd = new List<string>(); // righe che non si leggono: si conservano cosi come sono
        static List<Kept> Load()
        {
            var l = new List<Kept>(); odd = new List<string>(); string from = File.Exists(FilePath) ? FilePath : FilePath + ".copia";
            if (!File.Exists(from)) return l;
            foreach (var line in File.ReadAllLines(from, Encoding.UTF8))
            {
                var p = line.Split('\t');
                if (p.Length != 7) { if (line.Trim('\0', ' ').Length > 0) odd.Add(line); continue; }
                try
                {
                    var k = new Kept { Id = Uri.UnescapeDataString(p[0]), Slot = Uri.UnescapeDataString(p[1]), Orig = Values.Decode(p[2], p[3]), KnowsOurs = p[4] != "?", When = DateTime.Parse(p[6], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) };
                    if (k.KnowsOurs) k.Ours = Values.Decode(p[4], p[5]);
                    l.Add(k);
                }
                catch (FormatException) { odd.Add(line); }
                catch (OverflowException) { odd.Add(line); }
            }
            return l;
        }
        static void Save(List<Kept> all)
        {
            WriteSafely(FilePath, string.Concat(all.Select(k => Uri.EscapeDataString(k.Id) + "\t" + Uri.EscapeDataString(k.Slot) + "\t" + Values.Encode(k.Orig) + "\t" + (k.KnowsOurs ? Values.Encode(k.Ours) : "?\t") + "\t" + k.When.ToString("o", CultureInfo.InvariantCulture) + "\r\n").Concat(odd.Select(x => x + "\r\n")).ToArray()), true);
        }
        public static void WriteSafely(string path, string text) { WriteSafely(path, text, false); }
        public static void WriteSafely(string path, string text, bool copy) { WriteSafely(path, new UTF8Encoding(false).GetBytes(text), copy); }
        public static void WriteSafely(string path, byte[] data) { WriteSafely(path, data, false); }
        public static void WriteSafely(string path, byte[] data, bool copy)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".nuovo"; bool whole = false;
            try
            {
                using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { f.Write(data, 0, data.Length); f.Flush(true); }
                whole = true; for (int i = 0; ; i++) try { if (File.Exists(path)) File.Replace(tmp, path, copy ? path + ".copia" : null); else File.Move(tmp, path); return; } catch (IOException) { if (i >= 20) throw; Thread.Sleep(50); }
            }
            catch (Exception)
            {
                // Disco pieno o file occupato: vicino al file vero non si lascia l'avanzo, che pero resta se il file vero non c'e piu.
                if (!whole || File.Exists(path)) try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                throw;
            }
        }

        public static List<Kept> All() { return Locked(() => Load()); }
        public static Kept Find(string id, string slot) { return All().FirstOrDefault(k => k.Id == id && k.Slot == slot); }
        public static void Update(IEnumerable<Kept> keep, IEnumerable<Kept> forget)
        {
            var add = keep.ToList(); var drop = forget.ToList();
            if (add.Count == 0 && drop.Count == 0) return;
            Locked(() =>
            {
                var all = Load();
                all.RemoveAll(k => add.Concat(drop).Any(x => x.Id == k.Id && x.Slot == k.Slot));
                all.AddRange(add); Save(all); return 0;
            });
        }
        public static void Forget(string id) { Locked(() => { var all = Load(); if (all.RemoveAll(k => k.Id == id) > 0) Save(all); return 0; }); }

        public static void Log(string text)
        {
            try
            {
                Locked(() =>
                {
                    Directory.CreateDirectory(Dir); var f = Path.Combine(Dir, "registro.txt");
                    // Il diario non deve crescere per sempre.
                    if (File.Exists(f) && new FileInfo(f).Length > 512 * 1024) WriteSafely(f, string.Join("\r\n", File.ReadAllLines(f, Encoding.UTF8).Reverse().Take(1500).Reverse().ToArray()) + "\r\n");
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\t" + text.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ") + "\r\n", new UTF8Encoding(false));
                    return 0;
                });
            }
            catch (Exception) { /* il diario non deve mai fermare una modifica o un annullamento */ }
        }
        public static List<string[]> ReadLog(int max)
        {
            var f = Path.Combine(Dir, "registro.txt");
            if (!File.Exists(f)) return new List<string[]>();
            return Locked(() => File.ReadAllLines(f, Encoding.UTF8)).Reverse().Select(x => x.Split(new[] { '\t' }, 2)).Where(p => p.Length == 2).Take(max).ToList();
        }

        // Preferenze semplici: una riga "nome=valore". Un = dentro il nome (la cartella di un gioco) si scrive %3D, se no la riga si taglia nel posto sbagliato.
        static string PrefPath { get { return Path.Combine(Dir, "preferenze.txt"); } }
        static Dictionary<string, string> Prefs()
        {
            var d = new Dictionary<string, string>();
            if (File.Exists(PrefPath)) foreach (var x in File.ReadAllLines(PrefPath, Encoding.UTF8)) { int i = x.IndexOf('='); if (i > 0) d[x.Substring(0, i).Replace("%3D", "=")] = Uri.UnescapeDataString(x.Substring(i + 1)); }
            return d;
        }
        public static string Pref(string name, string fallback) { return Locked(() => { string v; return Prefs().TryGetValue(name, out v) ? v : fallback; }); }
        public static void SetPref(string name, string value)
        {
            Locked(() =>
            {
                var d = Prefs(); if (value == null) d.Remove(name); else d[name] = value;
                WriteSafely(PrefPath, string.Concat(d.Select(x => x.Key.Replace("=", "%3D") + "=" + Uri.EscapeDataString(x.Value) + "\r\n").ToArray())); return 0;
            });
        }
    }

    public static class Reg
    {
        public static RegistryKey Root(string hive)
        {
            #if PROVA
            // Nelle prove si scrive in un registro finto, mai in quello vero.
            if (Environment.GetEnvironmentVariable("OKCAPO_REGISTRO") == "finto") using (var u = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64)) return u.CreateSubKey(@"Software\OkCapoProva\" + hive);
#endif
            return RegistryKey.OpenBaseKey(hive == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64);
        }
        public static object Get(string hive, string key, string name)
        {
            using (var r = Root(hive)) using (var k = r.OpenSubKey(key)) return k == null ? null : k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }
        public static int Int(string hive, string key, string name, int missing)
        {
            try { var v = Get(hive, key, name); return v is int ? (int)v : missing; } catch (SecurityException) { return missing; } catch (UnauthorizedAccessException) { return missing; }
        }
        // Per le modifiche: accetta solo i tipi che OkCapo sa rimettere esattamente com'erano.
        public static object GetStrict(string hive, string key, string name)
        {
            using (var r = Root(hive)) using (var k = r.OpenSubKey(key))
            {
                if (k == null) return null;
                var v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v == null) return null;
                var kind = k.GetValueKind(name);
                if (kind != RegistryValueKind.DWord && kind != RegistryValueKind.String && kind != RegistryValueKind.Binary && kind != RegistryValueKind.MultiString) throw new Friendly("Questo valore di Windows è di un tipo che non conosco: per sicurezza non lo tocco.");
                return v;
            }
        }
        public static string[] Names(string hive, string key)
        {
            using (var r = Root(hive)) using (var k = r.OpenSubKey(key)) return k == null ? new string[0] : k.GetValueNames();
        }
        public static string[] SubKeys(string hive, string key)
        {
            using (var r = Root(hive)) using (var k = r.OpenSubKey(key)) return k == null ? new string[0] : k.GetSubKeyNames();
        }
        public static bool Exists(string hive, string key) { using (var r = Root(hive)) using (var k = r.OpenSubKey(key)) return k != null; }
        public static void Set(string hive, string key, string name, object value)
        {
            using (var r = Root(hive))
            {
                if (value == null)
                {
                    using (var k = r.OpenSubKey(key, true)) if (k != null) k.DeleteValue(name, false);
                    return;
                }
                using (var k = r.CreateSubKey(key))
                    k.SetValue(name, value, value is int ? RegistryValueKind.DWord : value is byte[] ? RegistryValueKind.Binary : value is string[] ? RegistryValueKind.MultiString : RegistryValueKind.String);
            }
        }
    }

    // Un singolo valore: come si legge, come si scrive, quando e "acceso".
    public class Slot
    {
        public string Id;
        public bool Machine; // riguarda tutto il PC: serve la conferma di Windows
        public Func<object> Get;
        public Action<object> Put;
        public Func<object, bool> Is;
        public object On, Off;
        public Func<object, object, bool> Like = Values.Same; // due letture che valgono lo stesso
        public Func<object, bool> Allowed = v => true; // cosa puo scrivere la parte con i permessi

        public static Slot Reg(string hive, string key, string name, object on, object off, bool missingIsOn)
        {
            return new Slot
            {
                Id = hive + "\\" + key + "\\" + name, Machine = hive == "HKLM", On = on, Off = off,
                Get = () => OkCapoApp.Reg.GetStrict(hive, key, name),
                Put = v => OkCapoApp.Reg.Set(hive, key, name, v),
                Is = v => v == null ? missingIsOn : Values.Same(v, on),
                Allowed = v => v == null || v.GetType() == (on ?? off).GetType()
            };
        }
        static string Text(object v) { if (v != null && !(v is string)) throw new Friendly("Questo valore di Windows è di un tipo che non conosco: per sicurezza non lo tocco."); return (string)v ?? ""; }
        // Una voce dentro un testo del tipo "A=1;B=0;": si legge e si cambia solo la sua.
        public static Slot Pair(string hive, string key, string name, string item, string on, string off)
        {
            Func<string[]> parts = () => Text(OkCapoApp.Reg.GetStrict(hive, key, name)).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            Func<string, bool> mine = p => p.StartsWith(item + "=", StringComparison.OrdinalIgnoreCase);
            return new Slot
            {
                Id = hive + "\\" + key + "\\" + name + "#" + item, Machine = hive == "HKLM", On = on, Off = off,
                Get = () => parts().Where(mine).Select(p => p.Substring(item.Length + 1)).FirstOrDefault(),
                Put = v =>
                {
                    var l = parts().ToList(); int at = l.FindIndex(p => mine(p));
                    if (at >= 0) { if (v == null) l.RemoveAt(at); else l[at] = item + "=" + v; }
                    else if (v != null) l.Add(item + "=" + v);
                    OkCapoApp.Reg.Set(hive, key, name, l.Count == 0 ? null : string.Join(";", l.ToArray()) + ";");
                },
                Is = v => Values.Same(v, on),
                Allowed = v => v == null || v is string && ((string)v).Length < 16 && ((string)v).IndexOf(';') < 0
            };
        }
    }

    public class Write { public Mod Mod; public int Index; public object Value; public Slot Slot { get { return Mod.Slots[Index]; } } }

    // Una modifica annullabile. Interruttori, programmi all'avvio, schermi e grafica dei giochi passano tutti da qui.
    public class Mod
    {
        static readonly object turn = new object();
        static T Alone<T>(Func<T> work)
        {
            if (!Monitor.TryEnter(turn, 3000)) throw new Friendly("Sto ancora finendo la modifica di prima. Se Windows ti chiede una conferma, guarda nella barra in basso: forse lampeggia lì.");
            try { return work(); } finally { Monitor.Exit(turn); }
        }
        public string Id, Group, Title, Info, Beware;
        public bool Reboot, SignOut;
        public bool Repair;              // si propone solo se qualcuno l'ha messa in un modo insolito
        public Slot[] Slots;
        public Action Before, After;
        public Func<Pc, string> Unfit;   // null = adatta a questo PC, altrimenti il perche
        public Func<Pc, string> Suggest; // null = non consigliata, altrimenti il perche
        public bool Admin { get { return Slots.Any(s => s.Machine); } }

        public bool IsOn() { return Slots.All(s => s.Is(s.Get())); }
        public bool Touched { get { return Store.All().Any(k => k.Id == Id); } }

        static bool StillOurs(Kept k, Slot s, object cur) { return k.KnowsOurs ? s.Like(k.Ours, cur) : s.Is(cur); }

        // Il passaggio da come sono i valori adesso a come devono diventare, con la strada per tornare indietro.
        class Change
        {
            public Mod T; public object[] Cur, Orig, Next; List<Kept> before; readonly List<int> put = new List<int>();
            public int LeftAlone; public readonly HashSet<int> Stay = new HashSet<int>();
            IEnumerable<int> All { get { return Enumerable.Range(0, T.Slots.Length); } }
            Kept Bare(int i) { return new Kept { Id = T.Id, Slot = T.Slots[i].Id }; }
            public List<Write> Writes { get { return All.Where(i => !Values.Same(Cur[i], Next[i])).Select(i => new Write { Mod = T, Index = i, Value = Next[i] }).ToList(); } }
            // Prima si annota, poi si tocca: anche se il PC si spegne a meta, si sa come tornare indietro.
            public void Note()
            {
                before = Store.All().Where(k => k.Id == T.Id).ToList();
                Store.Update(All.Where(i => !Values.Same(Orig[i], Next[i])).Select(i => new Kept { Id = T.Id, Slot = T.Slots[i].Id, Orig = Orig[i], Ours = Next[i], When = DateTime.Now }), new Kept[0]);
            }
            public void Put(Write w) { put.Add(w.Index); w.Slot.Put(w.Value); }
            public bool Took() { return Writes.All(w => w.Slot.Like(w.Slot.Get(), w.Value)); }
            // Torna true se tutto e di nuovo come prima.
            public bool Back()
            {
                foreach (var i in put) try { if (!Values.Same(T.Slots[i].Get(), Cur[i])) T.Slots[i].Put(Cur[i]); } catch (Exception) { }
                var keep = new List<Kept>(); var drop = new List<Kept>(); bool clean = true;
                foreach (var i in All)
                {
                    object now; try { now = T.Slots[i].Get(); } catch (Exception) { clean = false; continue; }
                    if (!Values.Same(now, Cur[i])) { clean = false; continue; }
                    var k = before.FirstOrDefault(x => x.Slot == T.Slots[i].Id); if (k != null) keep.Add(k); else drop.Add(Bare(i));
                }
                Store.Update(keep, drop); return clean;
            }
            public void Settle()
            {
                Store.Update(new Kept[0], All.Where(i => !Stay.Contains(i) && Values.Same(Orig[i], Next[i])).Select(Bare));
                if (T.After != null && Writes.Count > 0) try { T.After(); } catch (Exception e) { Store.Log("Avviso: " + T.Title + ": " + e.Message); }
            }
        }

        Change PlanSet(bool on)
        {
            if (Before != null) Before();
            int n = Slots.Length; var c = new Change { T = this, Cur = Slots.Select(s => s.Get()).ToArray(), Orig = new object[n], Next = new object[n] };
            for (int i = 0; i < n; i++)
            {
                // Se nel frattempo qualcuno l'ha cambiata a mano, il punto di partenza e quello nuovo.
                var k = Store.Find(Id, Slots[i].Id);
                c.Orig[i] = k != null && StillOurs(k, Slots[i], c.Cur[i]) ? k.Orig : c.Cur[i];
            }
            bool wasOn = Enumerable.Range(0, n).All(i => Slots[i].Is(c.Orig[i]));
            for (int i = 0; i < n; i++)
            {
                var s = Slots[i]; var cur = c.Cur[i]; if (s.Machine && !s.Allowed(cur)) throw new Friendly("Questo valore di Windows è di un tipo che non conosco: per sicurezza non lo tocco.");
                c.Next[i] = on ? (s.Is(cur) ? cur : s.On) : !wasOn ? c.Orig[i] : s.Is(cur) ? s.Off : cur;
            }
            return c;
        }
        // I valori cambiati da altri dopo OkCapo restano come sono.
        Change PlanRestore(bool anyway)
        {
            if (Before != null) Before();
            var cur = Slots.Select(s => s.Get()).ToArray(); var c = new Change { T = this, Cur = cur, Orig = (object[])cur.Clone(), Next = (object[])cur.Clone() };
            for (int i = 0; i < Slots.Length; i++)
            {
                var k = Store.Find(Id, Slots[i].Id); if (k == null) continue;
                if (anyway || Values.Same(cur[i], k.Orig) || StillOurs(k, Slots[i], cur[i])) c.Next[i] = c.Orig[i] = k.Orig; else { c.LeftAlone++; c.Stay.Add(i); }
            }
            c.LeftAlone += Store.All().Count(k => k.Id == Id && Slots.All(s => s.Id != k.Slot)); // annotate da un altra versione: non si perdono
            return c;
        }
        // Tutto o niente: se un pezzo non riesce, si torna indietro anche sugli altri.
        static void Commit(List<Change> cs)
        {
            foreach (var c in cs) c.Note();
            try
            {
                bool admin = Native.IsAdmin(); var machine = cs.SelectMany(c => c.Writes).Where(w => w.Slot.Machine).ToList();
                if (machine.Count > 0 && !admin) Elevated.Write(machine);
                foreach (var c in cs) foreach (var w in c.Writes) if (admin || !w.Slot.Machine) c.Put(w);
                foreach (var c in cs) if (!c.Took()) throw new Friendly("Windows non ha tenuto la modifica “" + c.T.Title + "”.");
            }
            catch (Slow) { throw; } // puo ancora riuscire: la nota resta
            catch (Exception e)
            {
                bool clean = true; foreach (var c in cs) if (!c.Back()) clean = false;
                if (!clean) throw new Friendly(e.Message.TrimEnd('.') + ". Una parte è rimasta cambiata: la trovi in Cronologia e da lì la puoi annullare.");
                throw;
            }
            foreach (var h in cs.SelectMany(c => c.Writes).Select(w => w.Slot.Machine ? "HKLM" : "HKCU").Distinct()) try { using (var r = OkCapoApp.Reg.Root(h)) r.Flush(); } catch (Exception) { }
            foreach (var c in cs) c.Settle();
        }

        public void Set(bool on)
        {
            Alone(() => { Commit(new List<Change> { PlanSet(on) }); return 0; });
            Mind(Id, on ? null : Taken); Store.Log((on ? "Fatto: " : "Annullato: ") + Title);
        }
        // Quello che la persona ha tolto non torna da solo: il controllo lo propone ancora, ma senza la spunta.
        internal const string Taken = "tolta", Refused = "rifiutata";
        internal static void Mind(string id, string why) { string k = "lascia|" + id; if (Store.Pref(k, "") != (why ?? "")) Store.SetPref(k, why); }
        internal static string Minded(string id) { return Store.Pref("lascia|" + id, ""); }
        // Torna quanti valori sono rimasti com'erano perche cambiati da altri nel frattempo.
        public int Restore() { return Restore(false); }
        // anyway = la persona ha detto di rimettere il valore di prima anche se nel frattempo era cambiato.
        public int Restore(bool anyway)
        {
            return Alone(() => { var c = PlanRestore(anyway); Commit(new List<Change> { c }); if (c.LeftAlone == 0) Store.Forget(Id); Mind(Id, Taken); Store.Log((c.LeftAlone == 0 ? "Rimesso com'era: " : "Rimesso in parte: ") + Title); return c.LeftAlone; });
        }

        public class Report { public List<string> Done = new List<string>(), Failed = new List<string>(); public int LeftAlone; }
        // Accende o annulla piu cose insieme senza fermarsi al primo intoppo, e racconta com'e andata davvero.
        // Quelle che riguardano tutto il PC passano con una sola conferma di Windows.
        public static Report Many(IEnumerable<Mod> tweaks, bool restore, Action<string> now) { return Alone(() => ManyNow(tweaks, restore, now)); }
        static Report ManyNow(IEnumerable<Mod> tweaks, bool restore, Action<string> now)
        {
            var r = new Report(); var list = tweaks.ToList(); bool admin = Native.IsAdmin();
            foreach (var t in list.Where(t => admin || !t.Admin))
            {
                if (now != null) now(t.Title);
                try { if (restore) r.LeftAlone += t.Restore(); else t.Set(true); r.Done.Add(t.Title); } catch (Exception e) { r.Failed.Add(t.Title + ": " + e.Message); }
            }
            var plans = new List<Change>();
            foreach (var t in list.Where(t => !admin && t.Admin)) try { plans.Add(restore ? t.PlanRestore(false) : t.PlanSet(true)); } catch (Exception e) { r.Failed.Add(t.Title + ": " + e.Message); }
            if (plans.Count == 0) return r;
            if (now != null) now(plans.Count == 1 ? plans[0].T.Title : plans.Count + " modifiche per tutto il PC");
            try
            {
                Commit(plans);
                foreach (var c in plans) { if (restore && c.LeftAlone == 0) Store.Forget(c.T.Id); Mind(c.T.Id, restore ? Taken : null); r.LeftAlone += c.LeftAlone; Store.Log((restore ? "Rimesso com'era: " : "Fatto: ") + c.T.Title); r.Done.Add(c.T.Title); }
            }
            catch (Exception e)
            {
                foreach (var c in plans)
                {
                    bool ok; try { ok = c.Writes.Count > 0 && c.Took(); } catch (Exception) { ok = false; }
                    if (!ok) { if (e is Denied && !restore) Mind(c.T.Id, Refused); r.Failed.Add(c.T.Title + ": " + e.Message); continue; }
                    if (restore && c.LeftAlone == 0) Store.Forget(c.T.Id); Mind(c.T.Id, restore ? Taken : null); r.Done.Add(c.T.Title);
                }
            }
            return r;
        }
    }

    // La parte con i permessi di amministratore e volutamente minuscola: scrive solo valori che
    // stanno nel catalogo di OkCapo, non legge e non scrive file. In piu riavvia nel BIOS, con un comando fisso, e conta gli FPS.
    public static class Elevated
    {
        public const int Cancelled = 1223; public static IntPtr Owner; // la finestra di OkCapo: senza, la conferma di Windows puo aprirsi nascosta
        // Una conferma di Windows sola: insieme alle modifiche si puo dare anche il permesso della misura. With = a chi. No = la persona ha detto di no.
        internal static string With; internal static bool No;
        public static void Write(List<Write> writes)
        {
            string with = With; With = null;
#if PROVA
            if (Environment.GetEnvironmentVariable("OKCAPO_REGISTRO") == "nega") { No = true; throw new Denied("Hai annullato la conferma di Windows: questa modifica non è stata fatta."); }
            if (Environment.GetEnvironmentVariable("OKCAPO_REGISTRO") == "finto") { foreach (var w in writes) w.Slot.Put(w.Value); return; }
            throw new Friendly("Prova: qui non si scrive nel registro vero.");
#else
            var args = writes.Select(w => Convert.ToBase64String(Encoding.UTF8.GetBytes(Uri.EscapeDataString(w.Mod.Id) + "\t" + w.Index.ToString(CultureInfo.InvariantCulture) + "\t" + Values.Encode(w.Value)))).ToArray();
            Run((with == null ? "scrivi " : "insieme " + with + " ") + string.Join(" ", args));
#endif
        }
        public static void Run(string args)
        {
            int code;
            try
            {
                var si = new ProcessStartInfo(typeof(Elevated).Assembly.Location, "--admin " + args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden, ErrorDialog = Owner != IntPtr.Zero, ErrorDialogParentHandle = Owner };
                using (var p = Process.Start(si)) { if (!p.WaitForExit(120000)) throw new Slow(); code = p.ExitCode; }
            }
            catch (Win32Exception e)
            {
                if (e.NativeErrorCode == Cancelled) { No = true; throw new Denied("Hai annullato la conferma di Windows: questa modifica non è stata fatta."); }
                throw new Friendly("Windows non mi ha dato il permesso: " + e.Message);
            }
            if (code == 5) throw new Friendly("Windows ha rifiutato la modifica anche con il permesso. Forse il PC è gestito da una scuola o da un'azienda.");
            if (code != 0) throw new Friendly("La modifica non è riuscita (codice " + code + "). Ho lasciato tutto com'era.");
        }
        // Avvia la parte con i permessi e non aspetta che finisca: serve a misurare gli FPS mentre si gioca.
        public static Process Begin(string args)
        {
            try { return Process.Start(new ProcessStartInfo(typeof(Elevated).Assembly.Location, "--admin " + args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden, ErrorDialog = Owner != IntPtr.Zero, ErrorDialogParentHandle = Owner }); }
            catch (Win32Exception e) { throw new Friendly(e.NativeErrorCode == Cancelled ? "Hai annullato la conferma di Windows: gli FPS non si misurano e i servizi restano accesi." : "Windows non mi ha dato il permesso: " + e.Message); }
        }
        public static int AdminMain(string[] a)
        {
            try
            {
                if (!Native.IsAdmin()) return 87; if (a.Length == 3 && a[1] == "bios" && a[2] == "apri") return Bios.Restart(); if (a.Length >= 3 && a.Length <= 4 && a[1] == "misura") return Permit.Admin(a[2], a.Length == 4 ? a[3] : null); if (a.Length == 4 && a[1] == "gioco" && (a[3] == "fps" || a[3] == "pausa" || a[3] == "fps+pausa")) return FrameTrace.Serve(a[2], a[3].StartsWith("fps"), a[3].EndsWith("pausa"));
                if (a.Length >= 4 && a[1] == "insieme") { if (!Permit.Person(a[2])) return 87; try { Permit.Admin("dai", a[2]); } catch (Exception) { } a = new[] { a[0], "scrivi" }.Concat(a.Skip(3)).ToArray(); } // se il permesso non riesce le modifiche si fanno lo stesso: chi ha chiesto lo riprova
                if (a.Length < 3 || a[1] != "scrivi" || a.Length > 200) return 87;
                var todo = new List<Write>();
                foreach (var x in a.Skip(2))
                {
                    var p = Encoding.UTF8.GetString(Convert.FromBase64String(x)).Split('\t');
                    var t = Catalog.Find(Uri.UnescapeDataString(p[0])); int i = int.Parse(p[1], CultureInfo.InvariantCulture);
                    if (t == null || i < 0 || i >= t.Slots.Length) return 87;
                    var v = Values.Decode(p[2], p[3]);
                    if (!t.Slots[i].Machine || !t.Slots[i].Allowed(v)) return 87;
                    todo.Add(new Write { Mod = t, Index = i, Value = v });
                }
                var undo = new List<Write>();
                try { foreach (var w in todo) { undo.Add(new Write { Mod = w.Mod, Index = w.Index, Value = w.Slot.Get() }); w.Slot.Put(w.Value); } }
                catch (Exception) { foreach (var w in Enumerable.Reverse(undo)) try { w.Slot.Put(w.Value); } catch (Exception) { } throw; }
                return 0;
            }
            catch (UnauthorizedAccessException) { return 5; }
            catch (SecurityException) { return 5; }
            catch (Exception) { return 1; }
        }
    }

    public static class Native
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint GetFinalPathNameByHandleW(Microsoft.Win32.SafeHandles.SafeFileHandle h, StringBuilder path, uint size, uint flags);
        // La cartella vera, quando quella indicata e un collegamento verso un altro disco.
        public static string RealFolder(string folder)
        {
            try { using (var h = CreateFileW(folder, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero)) { if (h.IsInvalid) return folder; var b = new StringBuilder(2048); uint n = GetFinalPathNameByHandleW(h, b, 2048, 0); string s = b.ToString(); return n == 0 || n >= 2048 || !s.StartsWith(@"\\?\") || s.StartsWith(@"\\?\UNC\") ? folder : s.Substring(4); } }
            catch (Exception) { return folder; }
        }
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buffer, ref uint size);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint p, int[] v, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint ms, out IntPtr res);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

        [StructLayout(LayoutKind.Sequential)]
        class MemStatus { public int Length = 64; public int Load; public long Total, Free, TotalPage, FreePage, TotalVirt, FreeVirt, Ext; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MemStatus m);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Entry { public int size, usage, pid; public IntPtr heap; public int module, threads, parent, pri, flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string exe; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref Entry e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref Entry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        public static string ActivePlan()
        {
            IntPtr p;
            if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) throw new Friendly("Non riesco a leggere il piano energetico.");
            try { return ((Guid)Marshal.PtrToStructure(p, typeof(Guid))).ToString(); } finally { LocalFree(p); }
        }
        public static bool PlanExists(string guid) { var g = new Guid(guid); uint n = 0; return PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, null, ref n) == 0 && n > 2; }
        public static string PlanName(string guid)
        {
            var g = new Guid(guid); uint n = 0;
            if (PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, null, ref n) != 0 || n < 2) return null;
            var b = new byte[n]; return PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, ref n) == 0 ? Encoding.Unicode.GetString(b).TrimEnd('\0') : null;
        }
        public static void SetPlan(string guid)
        {
            var g = new Guid(guid); uint rc = PowerSetActiveScheme(IntPtr.Zero, ref g);
            if (rc != 0) throw new Friendly("Windows non ha accettato il piano energetico (codice " + rc + ").");
        }
        public static void ApplyMouse()
        {
#if PROVA
            if (Environment.GetEnvironmentVariable("OKCAPO_REGISTRO") == "finto") return; // le prove non toccano il mouse vero
#endif
            Func<string, int> read = n => { int x; return int.TryParse(Convert.ToString(Reg.Get("HKCU", @"Control Panel\Mouse", n)), out x) ? x : 0; };
            SystemParametersInfo(4, 0, new[] { read("MouseThreshold1"), read("MouseThreshold2"), read("MouseSpeed") }, 2);
        }
        // Quanto aspetta un tasto premuto prima di ripetersi, e quanto in fretta. Legge il registro e lo fa valere subito.
        public static void ApplyKeyboard()
        {
#if PROVA
            if (Environment.GetEnvironmentVariable("OKCAPO_REGISTRO") == "finto") return; // le prove non toccano la tastiera vera
#endif
            Func<string, int, uint> read = (n, normal) => { int x; return (uint)(int.TryParse(Convert.ToString(Reg.Get("HKCU", @"Control Panel\Keyboard", n)), out x) && x >= 0 && x <= 31 ? x : normal); };
            SpiPlain(0x17, Math.Min(3u, read("KeyboardDelay", 1)), IntPtr.Zero, 2); SpiPlain(0x0B, read("KeyboardSpeed", 31), IntPtr.Zero, 2);
        }
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")] static extern bool SpiPlain(uint action, uint n, IntPtr v, uint flags);
        [StructLayout(LayoutKind.Sequential)] struct Keys2 { public int Size, Flags; }
        [StructLayout(LayoutKind.Sequential)] struct Keys6 { public int Size, Flags, Wait, Delay, Repeat, Bounce; }
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")] static extern bool SpiKeys(uint action, int size, ref Keys2 v, uint flags);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")] static extern bool SpiFilter(uint action, int size, ref Keys6 v, uint flags);
        // Fa valere subito quello che c'e scritto nel registro per Tasti permanenti, Segnali acustici e Filtro tasti. Tocca solo la scorciatoia (4) e la sua conferma (8).
        public static void ApplyKeys()
        {
#if PROVA
            if (Environment.GetEnvironmentVariable("OKCAPO_REGISTRO") == "finto") return; // le prove non toccano la tastiera vera
#endif
            Func<string, int> read = n => { int x; return int.TryParse(Convert.ToString(Reg.Get("HKCU", @"Control Panel\Accessibility\" + n, "Flags")), out x) ? x : -1; };
            Action<string, uint> two = (n, get) => { int want = read(n); var k = new Keys2 { Size = 8 }; if (want >= 0 && SpiKeys(get, 8, ref k, 0) && (k.Flags & 1) == 0) { k.Flags = k.Flags & ~12 | want & 12; SpiKeys(get + 1, 8, ref k, 0); } };
            two("StickyKeys", 0x3A); two("ToggleKeys", 0x34); int f = read("Keyboard Response"); var q = new Keys6 { Size = 24 }; if (f >= 0 && SpiFilter(0x32, 24, ref q, 0) && (q.Flags & 1) == 0) { q.Flags = q.Flags & ~12 | f & 12; SpiFilter(0x33, 24, ref q, 0); }
        }
        public static void Broadcast(string area)
        {
#if PROVA
            if (Environment.GetEnvironmentVariable("OKCAPO_REGISTRO") == "finto") return;
#endif
            IntPtr r; SendMessageTimeout(new IntPtr(0xffff), 0x1A, IntPtr.Zero, area, 2, 1000, out r); }

        static long lastIdle, lastTotal;
        public static int CpuLoad()
        {
            long i, k, u; GetSystemTimes(out i, out k, out u);
            long total = k + u, dt = total - lastTotal, di = i - lastIdle; bool first = lastTotal == 0; lastTotal = total; lastIdle = i;
            return first || dt <= 0 ? 0 : Math.Max(0, Math.Min(100, (int)Math.Round(100.0 * (dt - di) / dt)));
        }
        public static void Memory(out long total, out long free) { var m = new MemStatus(); GlobalMemoryStatusEx(m); total = m.Total; free = m.Free; }
        public static int Build { get { int b; int.TryParse(Convert.ToString(Reg.Get("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber")), out b); return b; } }
        public static bool IsAdmin() { using (var id = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); }

        // Finestre vere (visibili e con un titolo) dei processi indicati.
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder t, int size);
        public static string TitleOf(IntPtr h) { var b = new StringBuilder(256); GetWindowTextW(h, b, 256); return b.ToString(); }
        public static List<IntPtr> Windows(ICollection<int> pids)
        {
            var l = new List<IntPtr>();
            EnumWindows((h, x) => { int pid; GetWindowThreadProcessId(h, out pid); if (pids.Contains(pid) && IsWindowVisible(h) && GetWindowTextLength(h) > 0) l.Add(h); return true; }, IntPtr.Zero);
            return l;
        }
        public static void AskToClose(IntPtr window) { PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero); }

        public static Dictionary<int, int> Parents()
        {
            var d = new Dictionary<int, int>(); var h = CreateToolhelp32Snapshot(2, 0);
            if (h == new IntPtr(-1)) return d;
            try { var e = new Entry(); e.size = Marshal.SizeOf(typeof(Entry)); if (Process32FirstW(h, ref e)) do { d[e.pid] = e.parent; } while (Process32NextW(h, ref e)); }
            finally { CloseHandle(h); }
            return d;
        }
        // Vero se c'e un gioco o un video a schermo intero, o una presentazione: in quel caso OkCapo sta zitto.
        public static bool DoNotDisturb() { int s; return SHQueryUserNotificationState(out s) == 0 && s != 5 && s != 0; }
    }
}
