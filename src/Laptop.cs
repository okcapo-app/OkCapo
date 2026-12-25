using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace OkCapoApp
{
    // I portatili: a batteria, o con la modalita silenziosa, danno molto meno. Si guarda e si dice: la modalita la cambia il programma di chi l'ha costruito.
    public static class Juice
    {
        [StructLayout(LayoutKind.Sequential)] struct Now { public byte Ac, Flag, Percent, Saver; public int Life, Full; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Now s);
        // 0 = attaccato o PC fisso, 1 = a batteria, 2 = attaccato ma con il risparmio energia acceso.
        public static Func<int> Read = () => { Now s; return !GetSystemPowerStatus(out s) || s.Flag == 255 || (s.Flag & 128) != 0 ? 0 : s.Ac == 0 ? 1 : s.Saver == 1 ? 2 : 0; };
        // Quanta carica c'e, da 0 a 100. -1 = non si sa, o non e un portatile.
        public static Func<int> Charge = () => { Now s; return !GetSystemPowerStatus(out s) || s.Flag == 255 || (s.Flag & 128) != 0 || s.Percent > 100 ? -1 : s.Percent; };
        // Attaccato alla corrente, ma la batteria e scesa lo stesso: il caricatore non tiene il passo.
        internal static bool Weak(int before, int after) { return before >= 0 && after >= 0 && (before - after >= 5 || after < 25 && before - after >= 2); }
        public static int State { get { try { return Read(); } catch (Exception) { return 0; } } }
        public static string Title(int s) { return s == 3 ? "Il caricatore non bastava" : s == 1 ? "Stai andando a batteria" : "Il risparmio energia è acceso"; }
        public static string Why(int s) { return s == 3 ? "Eri attaccato alla corrente, ma mentre giocavi la batteria è scesa: il portatile chiede più di quanto riceve, e quando è bassa rallenta. Usa il caricatore originale, attaccato al muro e non al monitor. Su molti Acer la modalità più veloce si spegne sotto il 40%: comincia con la batteria carica." : s == 1 ? "A batteria il portatile abbassa processore e scheda video: gli FPS scendono molto. Attacca il suo caricatore." : "Windows tiene il processore più basso. Spegnilo quando giochi: si trova cliccando sulla batteria, vicino all'orologio."; }
        public static string Maker { get { try { return (Reg.Get("HKLM", @"HARDWARE\DESCRIPTION\System\BIOS", "SystemManufacturer") as string ?? "").Trim(); } catch (Exception) { return ""; } } }
        // Il programma ufficiale di ogni marca. Se non si conosce si resta sul generico, senza inventare nomi.
        public static string Mode(string maker)
        {
            Func<string, bool> of = x => (maker ?? "").IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0;
            if (of("ASUS")) return "Apri Armoury Crate (o MyASUS) e scegli “Prestazioni” o “Turbo”."; if (of("LENOVO")) return "Apri Lenovo Vantage e scegli la modalità “Prestazioni”. Su molti modelli si cambia anche con i tasti Fn e Q."; if (of("HP") || of("Hewlett")) return "Apri OMEN Gaming Hub, se il tuo modello ce l'ha, e scegli “Prestazioni”.";
            if (of("Alienware") || of("Dell")) return "Apri Alienware Command Center, o l'app Dell del tuo modello, e scegli “Prestazioni”."; if (of("Micro-Star") || of("MSI")) return "Apri MSI Center e scegli “Prestazioni estreme”."; if (of("Acer")) return "Apri NitroSense o PredatorSense e scegli “Prestazioni”.";
            if (of("GIGABYTE") || of("AORUS")) return "Apri Gigabyte Control Center e scegli la modalità per i giochi."; if (of("Razer")) return "Apri Razer Synapse e scegli “Prestazioni”."; return "Cerca il programma del produttore e scegli la modalità “Prestazioni”, non “Silenzioso”.";
        }
        public static string[] Steps(string maker)
        {
            return new[] { "Gioca con il caricatore originale attaccato. Quelli piccoli, da telefono, non bastano.", Mode(maker), "Se nello stesso programma trovi “GPU dedicata”, “MUX” o “Ultimate”, provala: lo schermo parla direttamente con la scheda potente. Di solito dà qualche FPS in più, chiede un riavvio e consuma più batteria. Prima tieni a portata il PIN di Windows e la chiave di BitLocker: dopo il cambio il PC può chiederli.", "Alza un po' il retro del portatile: le prese d'aria sotto devono respirare." };
        }
    }
    public static partial class Scanner
    {
        static Finding LaptopReady(Pc pc) { int s = Juice.State; if (pc.Laptop && s == 0) try { if (MatchCard.All().Any(m => m.Drain > 0 && m.To > DateTime.Now.AddDays(-14))) s = 3; } catch (Exception) { } return LaptopSays(pc.Laptop, s, Juice.Maker); }
        internal static Finding LaptopSays(bool laptop, int state, string maker)
        {
            if (!laptop) return Ok("Alimentazione", "È un PC fisso: ha sempre tutta la corrente."); if (state != 0) return Advice(0, Juice.Title(state), Juice.Why(state)).How(Juice.Steps(maker));
            return Info("Il portatile è attaccato alla corrente", "Per giocare scegli anche la modalità “Prestazioni” del produttore: cambia più di qualsiasi impostazione di Windows.").How(Juice.Steps(maker));
        }
    }
}
