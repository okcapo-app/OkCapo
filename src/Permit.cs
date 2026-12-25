using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace OkCapoApp
{
    // La misura senza conferma. Windows la lascia fare solo a un amministratore: qui, una volta sola e con il suo si, si da a questa persona
    // un permesso stretto: aprire la misura di OkCapo e accendere tre tipi di eventi, quelli delle immagini. Niente altro, e si toglie del tutto.
    public static class Permit
    {
        const uint Own = 0x4A1, One = 0x80; // provati il 25/12/2026: con meno di cosi Windows rifiuta
        static readonly Guid[] Graphics = { FrameTrace.Dxgi, FrameTrace.D3d9, FrameTrace.Kernel };
        const string Key = @"SYSTEM\CurrentControlSet\Control\WMI\Security";
        [DllImport("advapi32.dll")] static extern int EventAccessControl(ref Guid g, uint op, byte[] sid, uint rights, [MarshalAs(UnmanagedType.U1)] bool allow);
        [DllImport("advapi32.dll")] static extern int EventAccessQuery(ref Guid g, byte[] buffer, ref uint size);
        [DllImport("advapi32.dll")] static extern int EventAccessRemove(ref Guid g);

        public static bool On { get { return Store.Pref("misura-libera", "") == "si"; } }
        // Funziona davvero? 0 = si, altrimenti il codice di Windows.
        public static int Test() { try { using (new FrameTrace()) return 0; } catch (Win32Exception e) { return e.NativeErrorCode; } }
        public static void Give()
        {
            Change("misura dai " + Me()); int e = Test(); if (e == 0) { Store.SetPref("misura-libera", "si"); Store.Log("Acceso: misura senza conferma"); return; }
            Change("misura togli"); throw new Friendly("Su questo PC non funziona (codice " + e + "). Ho rimesso tutto com'era: la misura chiede la conferma come prima.");
        }
        // Il permesso chiesto insieme alle altre modifiche: qui si guarda solo se funziona. Se no si toglie, come in Give.
        internal static string Who { get { return Me(); } } internal static Func<int> Tester = Test;
        internal static void Settle()
        {
            int e = Tester(); if (e == 0) { Store.SetPref("misura-libera", "si"); Store.SetPref("misura-fps", "si"); Store.Log("Acceso: misura senza conferma"); return; }
            // Toglierlo chiede un'altra conferma. Un no qui riguarda solo il permesso: le modifiche di prima sono gia fatte.
            try { Change("misura togli"); } catch (Denied) { Elevated.No = false; throw new Friendly("Su questo PC non funziona (codice " + e + "), e il permesso è rimasto. Per toglierlo premi “Misura ogni partita da sola” in Mentre giochi e di' sempre Sì."); } throw new Friendly("Su questo PC non funziona (codice " + e + "). Ho rimesso tutto com'era: la misura chiede la conferma come prima.");
        }
        public static void Take() { Change("misura togli"); Store.SetPref("misura-libera", null); Store.Log("Spento: misura senza conferma"); }
        static string Me() { using (var i = WindowsIdentity.GetCurrent()) return i.User.Value; }
        static void Change(string args)
        {
#if PROVA
            throw new Friendly("Prova: qui non si cambiano i permessi.");
#else
            Elevated.Run(args);
#endif
        }

        // ---- la parte da amministratore ----
        static bool Ruled(Guid g) { using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = b.OpenSubKey(Key)) return k != null && k.GetValue(g.ToString()) != null; }
        static List<string> Rules(Guid g)
        {
            uint n = 0; EventAccessQuery(ref g, null, ref n); if (n == 0) return new List<string>(); var b = new byte[n]; int e = EventAccessQuery(ref g, b, ref n); if (e != 0) throw new Win32Exception(e);
            var d = new RawSecurityDescriptor(b, 0).DiscretionaryAcl; return d == null ? new List<string>() : d.Cast<GenericAce>().Select(x => { var c = x as CommonAce; return c == null ? "?" + x.AceType : c.AceQualifier + "|" + (uint)c.AccessMask + "|" + c.SecurityIdentifier.Value; }).ToList();
        }
        internal static bool Person(string sid) { return sid != null && Regex.IsMatch(sid, @"^S-1-(5-21|12-1)(-\d{1,10}){4}$"); } // solo persone: mai Everyone, gruppi o servizi
        // Le regole di prima piu, al massimo, i nostri permessi: se c'e altro l'ha messo qualcun altro e non si tocca.
        internal static bool OnlyOurs(List<string> rules, List<string> normal, uint rights) { return normal.All(rules.Contains) && rules.All(r => { if (normal.Contains(r)) return true; var p = r.Split('|'); return p.Length == 3 && p[0] == "AccessAllowed" && p[1] == rights.ToString() && Person(p[2]); }); }
        public static int Admin(string what, string who)
        {
            bool give = what == "dai"; if (!give && what != "togli" || give && !Person(who)) return 87; var normal = Rules(Guid.NewGuid()); if (normal.Count == 0) return 13;
            var all = new[] { FrameTrace.Session }.Concat(Graphics).ToList(); var had = all.Where(Ruled).ToList(); foreach (var g in had) if (!OnlyOurs(Rules(g), normal, g == FrameTrace.Session ? Own : One)) return 3;
            if (!give) return had.Select(g => { var x = g; return EventAccessRemove(ref x); }).DefaultIfEmpty(0).Max();
            var id = new SecurityIdentifier(who); var sid = new byte[id.BinaryLength]; id.GetBinaryForm(sid, 0); var added = new List<Guid>(); int bad = 0;
            foreach (var g in all)
            {
                uint r = g == FrameTrace.Session ? Own : One; string mine = "AccessAllowed|" + r + "|" + who; if (Rules(g).Contains(mine)) continue; var x = g; if (!had.Contains(g)) added.Add(g);
                bad = EventAccessControl(ref x, 2, sid, r, true); if (bad == 0) { var now = Rules(g); if (!now.Contains(mine) || !normal.All(now.Contains)) bad = 13; } if (bad != 0) break;
            }
            if (bad != 0) foreach (var g in added) { var x = g; EventAccessRemove(ref x); } return bad;
        }
    }

    // Una partita misurata: la stessa strada per la finestra e per il guardiano.
    public class Session : IDisposable
    {
        readonly FpsMeter meter; readonly Witness eye; readonly Brake brake = new Brake(); readonly Game game; volatile ICollection<int> pids; Proof proof; // proof = la prova da sola, gira mentre si gioca
        public static bool Wanted(Game g) { return g != null && !g.IsRiot && Permit.On && Store.Pref("misura-fps", "") == "si"; }
        Session(Game g, ICollection<int> p) { game = g; pids = p; meter = new FpsMeter { Quiet = true, Only = x => pids.Contains(x) && Hush.Front() == x, Field = Field.For(g), Dress = Eras.Wear(g.Id) }; eye = new Witness { Game = () => pids }; }
        // Solo se si puo senza chiedere niente: il guardiano non fa mai comparire conferme.
        public static Session Begin(Game g, ICollection<int> p)
        {
            if (!Wanted(g)) return null; var s = new Session(g, p); try { s.meter.Start(); s.eye.Start(); s.proof = Proof.For(g, s.meter, () => s.pids, () => Proof.Capped(s.meter, s.brake)); s.proof.Start(); return s; } catch (Exception e) { Store.Log("Guardiano, misura non partita: " + e.Message); s.Dispose(); return null; }
        }
        public void Look(ICollection<int> p) { if (p.Count > 0) pids = p; if (meter.Field != null) meter.Field.Read(); if (pids.Contains(Hush.Front())) brake.Look(); }
        public string End() { if (proof != null) proof.Leave(); try { var r = Keep(meter, brake, eye, game, Turbo.Mine); if (r == null) return null; if (proof != null && proof.Mixed) Matches.Mix(r.When); var j = StutterReport.Load(game.Id); return r.Average.ToString("0") + " FPS di media" + (Left.Load(r) == null ? ", " : " in partita, ") + r.Low.ToString("0") + " nei momenti peggiori. " + (j == null ? "" : j.Title + ".") + (proof == null ? "" : proof.Told); } finally { Dispose(); } }
        public void Dispose() { if (proof != null) proof.Leave(); eye.Dispose(); meter.Dispose(); }
        // Prima la partita corta spariva in silenzio: adesso resta scritto quando, e la pagina Gioca lo dice.
        static void Short(Game g, double seconds, bool menu) { Store.Log("Partita troppo corta per la misura: " + g.Title + ", " + seconds.ToString("0") + " secondi buoni su 60" + (menu ? ", il resto era menu" : "")); Store.SetPref("corta|" + g.Id, DateTime.Now.ToString("yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture) + (menu ? "m" : "")); }
        public static bool WasShort(string id) { return Store.Pref("corta|" + id, "").Length > 0; }
        public static bool WasMenu(string id) { return Store.Pref("corta|" + id, "").EndsWith("m", StringComparison.Ordinal); } // aperto a lungo, ma quasi solo nel menu
        // Tira le somme e le salva. null = partita troppo corta.
        public static FpsResult Keep(FpsMeter m, Brake b, Witness eye, Game g, bool boost)
        {
            // Se il gioco scrive quando si e in partita si conta solo quella: niente menu e niente caricamenti. Se no, tutto tranne i primi secondi.
            var cut = m.Field == null ? null : m.Field.End(); FpsResult r = null; double whole = m.Total; if (cut != null) { m.Within = cut.Match; m.Warm = cut.Warm; r = m.Result(null, 0); if (r == null || r.Seconds < 60) { m.Within = null; m.Warm = Drop.Warm; if (cut.Sure) { Short(g, r == null ? 0 : r.Seconds, whole >= 90); return null; } cut = null; } }
            if (cut == null) r = m.Result(null, 20); else b.Only(cut.Match); if (r == null || r.Seconds < 60) { Short(g, r == null ? 0 : r.Seconds, false); return null; } Store.SetPref("corta|" + g.Id, null); int[] hz; try { hz = Displays.All().Select(s => s.Hz).ToArray(); } catch (Friendly) { hz = new int[0]; }
            r.Game = g.Id; r.Boost = boost; r.Card = b.Card; r.State = Brake.Judge(r.Card, r.Average, hz); r.Trouble = b.Trouble; if (r.Trouble.Length == 0 && eye != null) r.Trouble = eye.Trouble; Matches.Add(r); Matches.Purely(r, cut != null); var dress = Eras.Played(r.Game, m.Dress); Eras.Add(r, dress.Print); if (r.Game == Ladder.Id) Ladder.After(r, dress); var path = m.Path(cut == null ? 20 : 0); if (cut == null) Left.Forget(g.Id); else Left.Save(g.Id, r.When, Math.Max(0, whole - r.Seconds), path == null ? new List<double>() : path.Cuts); if (path != null) { path.Save(g.Id); if (eye != null) eye.Explain(path.Drops, m.Warm); Drop.Save(g.Id, path.Drops); } else Trail.Forget(g.Id); Store.SetPref("corrente|" + g.Id, r.State == "scheda" && b.Tight >= 50 ? b.Tight.ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
            if (eye != null) { DateTime first; var big = m.Pauses(out first); if (cut != null) first = new DateTime(2020, 1, 1).AddSeconds(cut.First); StutterReport.From(big, first, r.Seconds, 1000 / r.Average, eye.Judge, m.Warm).Save(g.Id); }
            Store.Log("Partita misurata: " + g.Title + (cut == null ? "" : ", solo in partita, fuori " + Math.Max(0, whole - r.Seconds).ToString("0") + " secondi") + ", " + r.Average.ToString("0") + " FPS di media, " + r.Low.ToString("0") + " nei momenti peggiori" + (r.Tiny > 0 ? ", " + r.Tiny.ToString("0") + " nello 0,1% più lento" : "")); return r;
        }
    }
}
