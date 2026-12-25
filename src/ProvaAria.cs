#if PROVA
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OkCapoApp
{
    // Il Wi-Fi: elenchi finti per la diagnosi, poi la scheda vera di questo PC, solo guardata.
    static class ProvaAria
    {
        static Air.Net_ N(string name, int mhz, int dbm) { return new Air.Net_ { Name = name, Mhz = mhz, Dbm = dbm }; }
        static Air Of(params Air.Net_[] near) { return new Air { Card = true, Radio = true, Linked = true, Seen = true, Mine = "casa", Near = near.ToList() }; }
        static WifiInfo On(int mhz, int links) { return new WifiInfo { Mhz = mhz, Dbm = -55, Links = links }; }
        public static void Run(Action<string, bool> check)
        {
            // --- antenne
            var deaf = new Air { Card = true, Radio = true, Seen = true }; check("aria: scheda accesa e zero reti = antenne", deaf.Judge(null) == Air.Case.Deaf);
            check("aria: se Windows non lascia guardare non do la colpa alle antenne", new Air { Card = true, Radio = true }.Judge(null) == Air.Case.Fine);
            check("aria: Wi-Fi spento o modalità aereo non è un guasto", new Air { Card = true, Seen = true }.Judge(null) == Air.Case.Fine); check("aria: niente scheda, niente da dire", new Air().Judge(null) == Air.Case.Fine);
            Func<int[], Air.Case> alone = l => new Air { Card = true, Radio = true, Seen = true, Near = l.Select((x, i) => N("r" + i, 5220, x)).ToList() }.Judge(null);
            check("aria: una sola rete che si sente appena = antenne (visto su un PC vero)", alone(new[] { -93 }) == Air.Case.Deaf); check("aria: una rete che si sente, le antenne vanno", alone(new[] { -80 }) == Air.Case.Fine); check("aria: tante reti deboli, le antenne vanno", alone(new[] { -88, -90, -91 }) == Air.Case.Fine);
            check("aria: sul fisso parlo di antenne da avvitare, sul portatile no", Air.Say(Air.Case.Deaf, false)[1].Contains("avvitano") && !Air.Say(Air.Case.Deaf, true)[1].Contains("avvitano"));
            // --- errori della scheda
            check("aria: quattro errori non bastano, cinque sì", new Air { Card = true, Errors = 4 }.Judge(null) == Air.Case.Fine && new Air { Card = true, Errors = 5 }.Judge(null) == Air.Case.Broken);
            // --- rete lenta e veloce
            var both = Of(N("casa", 2437, -50), N("casa", 5180, -60)); check("aria: 2,4 con la 5 GHz della stessa rete che si sente bene", both.Judge(On(2437, 1)) == Air.Case.Slow); check("aria: se sei già a 5 GHz tutto bene", both.Judge(On(5180, 1)) == Air.Case.Fine);
            check("aria: con il Wi-Fi 7 e più bande insieme non dico niente", both.Judge(On(2437, 2)) == Air.Case.Fine); check("aria: la 5 GHz debole non si consiglia", Of(N("casa", 2437, -50), N("casa", 5180, -72)).Judge(On(2437, 1)) == Air.Case.Fine);
            check("aria: la 5 GHz di un vicino non è la tua", Of(N("casa", 2437, -50), N("vicino", 5180, -50)).Judge(On(2437, 1)) == Air.Case.Fine); check("aria: rete senza nome, non indovino", new Air { Card = true, Radio = true, Linked = true, Seen = true, Mine = "", Near = both.Near }.Judge(On(2437, 1)) == Air.Case.Fine);
            check("aria: fra due punti veloci scelgo il più forte", Of(N("casa", 2437, -50), N("casa", 5180, -66), N("casa", 5500, -58)).Faster.Mhz == 5500);
            // --- canale affollato
            Func<int, Air> crowd = n => { var a = Of(N("casa", 2437, -50)); for (int i = 0; i < n; i++) a.Near.Add(N("v" + i, 2442, -60)); return a; };
            check("aria: tre vicini no, quattro sì", crowd(3).Judge(On(2437, 1)) == Air.Case.Fine && crowd(4).Judge(On(2437, 1)) == Air.Case.Crowded); check("aria: i canali lontani non disturbano", crowd(6).Judge(On(2412, 1)) == Air.Case.Fine);
            var weak = Of(N("casa", 2437, -50)); for (int i = 0; i < 9; i++) weak.Near.Add(N("v" + i, 2437, -88)); check("aria: i vicini che si sentono appena non contano", weak.Judge(On(2437, 1)) == Air.Case.Fine);
            var same = Of(N("casa", 2437, -50)); for (int i = 0; i < 9; i++) same.Near.Add(N("casa", 2437, -60)); check("aria: i ripetitori di casa tua non sono vicini", same.Judge(On(2437, 1)) == Air.Case.Fine);
            var row = Of(N("casa", 2437, -50)); for (int i = 0; i < 5; i++) row.Near.Add(N("v" + i, i < 4 ? 2437 : 2412, -60)); check("aria: consiglio il canale con meno vicini", row.Better(2437) == 11 && Air.Say(Air.Case.Crowded, false, 11)[1].Contains("canale 11")); check("aria: se cambiare serve a poco non lo dico", crowd(1).Better(2437) == 0 && !Air.Say(Air.Case.Crowded, false)[1].Contains("canale"));
            check("aria: canale per il router solo se so qual è la tua rete", row.Free == 11 && new Air { Near = row.Near }.Free == 0 && Of(N("casa", 2437, -50)).Free == 0);
            // --- canali
            check("aria: canali giusti", N("", 2437, -1).Channel == 6 && N("", 2484, -1).Channel == 14 && N("", 5180, -1).Channel == 36 && N("", 5955, -1).Channel == 1);
            // --- permesso di Windows
            check("aria: senza il permesso Posizione non guardo", !Air.MayLook("Deny", "Allow", "Allow", 26100) && !Air.MayLook("", "", "", 26300) && !Air.MayLook("Allow", "Prompt", "Allow", 26300) && !Air.MayLook("Allow", "Allow", "Deny", 26300) && Air.MayLook("Allow", "Allow", "Allow", 26300) && Air.MayLook("", "", "", 19045));
            // --- lettura dell'elenco di Windows
            check("aria: elenco letto bene", Listed(3, 3, false)); check("aria: elenco più corto di quanto dice, lo scarto", Listed(3, 1, false)); check("aria: valori impossibili scartati", Listed(3, 3, true));
            var t = Air.Target(new byte[] { 1, 2, 3, 4, 5, 6 }); check("aria: bersaglio di 20 byte per Windows", t.Length == 20 && t[0] == 0x80 && t[1] == 1 && t[2] == 20 && t[4] == 1 && t[8] == 1 && t[12] == 1 && t[17] == 6);
            // --- parole: mai promesse sulla velocità, mai il nome della rete
            foreach (Air.Case c in Enum.GetValues(typeof(Air.Case))) foreach (var lap in new[] { false, true }) { var s = Air.Say(c, lap); if (s != null) check("aria: parole a posto, " + c, s.Length == 2 && !s[1].Contains("casa,") && !s[1].Contains("%") && s[0].Length < 60); }
            // --- la scheda vera di questo PC, solo guardata
            var watch = System.Diagnostics.Stopwatch.StartNew(); var real = Air.Look(true); check("aria: lo sguardo vero dura meno di otto secondi (" + watch.ElapsedMilliseconds + " ms)", watch.ElapsedMilliseconds < 8000);
            check("aria: questo PC: scheda " + real.Card + ", accesa " + real.Radio + ", collegata " + real.Linked + ", elenco letto " + real.Seen + ", reti " + real.Near.Count + ", errori " + real.Errors + " -> " + real.Judge(WifiInfo.Read()), true);
            // --- in partita. Spento finché non è provato con il Wi-Fi collegato
            Air.Begin(); check("aria: in partita resta spento finché non è provato", Air.Holding == Air.Proven); Air.End();
            Air.Hold(); check("aria: si prende", Air.Holding); Air.Hold(); check("aria: due volte di fila non fa danni", Air.Holding); Air.End(); check("aria: si lascia", !Air.Holding); Air.End(); check("aria: lasciare due volte non fa danni", !Air.Holding);
            var was = Air.State(); if (was[0] < 0) { check("aria: Wi-Fi non collegato, la prova vera in partita resta DA FARE", true); return; }
            var signal = Air.Signal; try
            {
                Air.Signal = () => -50; Air.Hold(); Thread.Sleep(1500); var on = Air.State(); check("aria: VERO in partita: modalità gioco " + on[0] + ", ricerca " + on[1], on[0] == 1 && on[1] == 0); Air.End(); Thread.Sleep(800); var off = Air.State(); check("aria: VERO dopo: tutto come prima", off[0] == was[0] && off[1] == was[1]);
                Air.Signal = () => -80; Air.Hold(); Thread.Sleep(1500); on = Air.State(); check("aria: VERO con segnale basso lascio cercare", on[1] == 1); Air.End();
            }
            finally { Air.End(); Air.Signal = signal; }
        }
        // Un elenco come quello di Windows, scritto a mano in memoria.
        static bool Listed(int says, int holds, bool bad)
        {
            int size = 8 + holds * 360; var p = Marshal.AllocHGlobal(size); try
            {
                for (int i = 0; i < size; i++) Marshal.WriteByte(p, i, 0); Marshal.WriteInt32(p, 0, size); Marshal.WriteInt32(p, 4, says);
                for (int i = 0; i < holds; i++) { var e = IntPtr.Add(p, 8 + i * 360); var n = Encoding.UTF8.GetBytes("rete" + i); Marshal.WriteInt32(e, n.Length); Marshal.Copy(n, 0, IntPtr.Add(e, 4), n.Length); Marshal.WriteByte(e, 40, (byte)(10 + i)); Marshal.WriteInt32(e, 56, bad && i == 0 ? 12 : -50 - i); Marshal.WriteInt32(e, 92, bad && i == 1 ? 900000 : i == 2 ? 5180000 : 2412000); }
                var l = Air.Parse(p); if (says != holds) return l.Count == 0; if (bad) return l.Count == 1 && l[0].Mhz == 5180; return l.Count == 3 && l[1].Dbm == -51 && l[2].Band == 5 && l[2].Mac[0] == 12 && l[0].Name == Convert.ToBase64String(Encoding.UTF8.GetBytes("rete0"));
            }
            finally { Marshal.FreeHGlobal(p); }
        }
    }
}
#endif
