using System;
using System.Collections.Generic;
using System.Linq;

namespace OkCapoApp
{
    // I trucchi lasciati nel registro da altri programmi o da vecchie guide.
    // Si rimettono con un clic solo i quattro che OkCapo capisce per certo. Tutto il resto si dice e basta, e non si tocca mai.
    public static class Leftover
    {
        public const string Mark = "resti|";
        internal const string Session = @"SYSTEM\CurrentControlSet\Control\Session Manager", Memory = Session + @"\Memory Management", Kernel = Session + @"\kernel", Video = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", Priority = @"SYSTEM\CurrentControlSet\Control\PriorityControl", Desktop = @"SOFTWARE\Microsoft\Windows\Dwm";
        // Normal = quello di fabbrica (null vuol dire che la voce non c'e). Tricks = i valori del trucco, e nessun altro.
        internal class Row { public string Id, Key, Name, Short, Title, Why; public object Factory; public int Normal; public int[] Tricks; public int Points; }
        internal static readonly Row[] Rows =
        {
            new Row { Id = Mark + "blocco-video", Short = "Ripresa della scheda video dopo un blocco", Key = Video, Name = "TdrLevel", Factory = null, Normal = 3, Tricks = new[] { 0, 1, 2 }, Points = 3, Title = "Windows non fa ripartire la scheda video se si blocca", Why = "Un programma o una guida ha spento questo aiuto: al primo blocco il PC si ferma o esce la schermata blu, invece di riprendersi da solo. Microsoft dice di non toccarlo." },
            new Row { Id = Mark + "cache", Short = "Memoria usata da PC e non da server", Key = Memory, Name = "LargeSystemCache", Factory = 0, Normal = 0, Tricks = new[] { 1 }, Points = 1, Title = "La memoria è impostata come su un server", Why = "È una voce di vecchie guide: dice a Windows di tenersi più memoria per i file. Su un PC per giocare di fabbrica è spenta." },
            new Row { Id = Mark + "nucleo", Short = "Memoria di Windows com'è di fabbrica", Key = Memory, Name = "DisablePagingExecutive", Factory = 0, Normal = 0, Tricks = new[] { 1 }, Points = 0, Title = "Windows è costretto a restare tutto in memoria", Why = "È una voce di vecchie guide. Occupa un po' di memoria e non ho trovato una prova seria che aiuti nei giochi. Di fabbrica è spenta." },
            new Row { Id = Mark + "orologio", Short = "Orologio di Windows com'è di fabbrica", Key = Kernel, Name = "GlobalTimerResolutionRequests", Factory = null, Normal = 0, Tricks = new[] { 1 }, Points = 0, Title = "Qualcuno ha cambiato l'orologio di Windows", Why = "L'ha chiesto un programma o una guida per “abbassare il ritardo”. Il PC può riposarsi di meno, e non ho trovato una prova seria che aiuti nei giochi." }
        };
        static Mod AsMod(Row r)
        {
            var s = Slot.Reg("HKLM", r.Key, r.Name, r.Factory, r.Factory, true); s.Is = v => v == null || v is int && (int)v == r.Normal;
            s.Allowed = v => v == null || v is int && ((int)v == r.Normal || r.Tricks.Contains((int)v)); // anche la parte con i permessi accetta solo questi
            return new Mod { Id = r.Id, Group = "Prestazioni", Title = r.Short, Info = r.Why + " Rimette il valore di fabbrica: vale dal prossimo riavvio.", Reboot = true, Slots = new[] { s } };
        }
        public static Mod Find(string id) { var r = Rows.FirstOrDefault(x => x.Id == id); return r == null ? null : AsMod(r); }

        internal static Func<string, string, object> Read = (key, name) => Reg.GetStrict("HKLM", key, name); // le prove ne mettono uno che non risponde
        // Quello che c'e scritto: null se manca. odd = c'e, ma non e un numero normale. blind = quante voci Windows non fa leggere: non e la stessa cosa di "non c'e".
        static int? Number(string key, string name, out bool odd, ref int blind)
        {
            odd = false; object v; try { v = Read(key, name); } catch (Friendly) { odd = true; return null; } catch (Exception) { blind++; return null; }
            if (v is int) return (int)v; odd = v != null; return null;
        }
        // kind: "sistema" = un clic, "consiglio" = lo sistema la persona, "sapere" = si dice e basta, "boh" = Windows non lo fa leggere.
        internal class Found { public string Kind, Id, Title, Why; public int Points; }
        internal static List<Found> Look()
        {
            var l = new List<Found>(); bool odd; int blind = 0;
            foreach (var r in Rows)
            {
                var v = Number(r.Key, r.Name, out odd, ref blind); if (v == null && !odd || v == r.Normal) continue;
                if (v != null && r.Tricks.Contains(v.Value)) l.Add(new Found { Kind = "sistema", Id = r.Id, Title = r.Title, Why = r.Why, Points = r.Points });
                else l.Add(new Found { Kind = "sapere", Title = "Un valore di Windows che non capisco", Why = "La voce “" + r.Name + "” ha un valore insolito. Non so chi l'ha messo né perché, quindi non lo tocco." });
            }
            // Le difese del processore: Microsoft (KB4073119) le spegne con 1 e 3, e con gli altri numeri di quella pagina le accende. Su un numero diverso si tace. Senza la maschera non conta. OkCapo non le scrive mai.
            int? over = Number(Memory, "FeatureSettingsOverride", out odd, ref blind), mask = Number(Memory, "FeatureSettingsOverrideMask", out odd, ref blind);
            if ((over == 1 || over == 3) && mask != null && (over.Value & mask.Value) != 0) l.Add(new Found { Kind = "consiglio", Points = 2, Title = "Qualcuno ha spento delle difese del processore", Why = "Sono le difese contro Spectre e Meltdown. Senza, il PC è più scoperto, e sui processori nuovi può perfino andare più piano. OkCapo non le tocca." });
            var wait = Number(Video, "TdrDelay", out odd, ref blind);
            if (wait != null && wait != 2) l.Add(new Found { Kind = "sapere", Title = "L'attesa per la scheda video è stata cambiata", Why = (wait > 0 && wait <= 3600 ? "Windows adesso aspetta " + (wait == 1 ? "un secondo" : wait + " secondi") + ", di fabbrica sono 2" : "C'è un numero insolito, di fabbrica sono 2 secondi") + ". Alcuni programmi di grafica 3D lo chiedono: se ne usi uno, lascialo così. Per i giochi non serve." });
            var turn = Number(Priority, "Win32PrioritySeparation", out odd, ref blind);
            if (turn != null && turn != 2 && turn != 38 && turn != 24) l.Add(new Found { Kind = "sapere", Title = "Il turno dei programmi è stato cambiato", Why = "È la voce “Win32PrioritySeparation”: adesso vale " + turn + ", di fabbrica 2. Non ho trovato una prova seria che aiuti nei giochi. Se l'ha messa un programma, annullala da lì." });
            // Spegne i piani separati dello schermo. C'e chi lo mette apposta contro gli sfarfallii: si dice, non si propone di toglierlo.
            if (Number(Desktop, "OverlayTestMode", out odd, ref blind) == 5) l.Add(new Found { Kind = "sapere", Title = "Qualcuno ha spento un aiuto di Windows per lo schermo", Why = "È la voce “OverlayTestMode”. Si usa contro gli sfarfallii: se te li ha tolti, lasciala così. Se invece l'hai messa per avere più FPS, i giochi in finestra possono avere un po' più di ritardo." });
            if (blind > 0) l.Add(new Found { Kind = "boh", Title = "Trucchi lasciati da altri", Why = blind == 1 ? "Windows non mi fa leggere uno dei valori: quello non l'ho controllato." : "Windows non mi fa leggere " + blind + " valori: quelli non li ho controllati." });
            return l;
        }
        internal static readonly string[] Undo = { "Se l'ha fatto un programma, aprilo e usa il suo comando per annullare.", "Se hai seguito una guida, cerca lì come si torna indietro.", "Se non te lo ricordi, chiedi a chi ti ha sistemato il PC. Poi riavvia." };
    }

    public static partial class Scanner
    {
        // managed = PC di una scuola o di un'azienda: si dice, ma non si propone di cambiarlo.
        internal static List<Finding> Leftovers(bool managed)
        {
            return Leftover.Look().Select(x => x.Kind == "boh" ? Unknown(x.Title, x.Why) : x.Kind == "sapere" || managed ? Info(x.Title, x.Why + (managed ? " Il PC è gestito da una scuola o da un'azienda: chiedi a loro." : "")) : x.Kind == "sistema" ? Advice(x.Points, x.Title, x.Why).Do(x.Id, "Rimetti di fabbrica") : Advice(x.Points, x.Title, x.Why).How(Leftover.Undo)).ToList();
        }
    }
}
