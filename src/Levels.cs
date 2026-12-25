using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // I livelli di sicurezza di Windows 11, dalla pagina ufficiale "Windows 11 release information": il numero dopo la versione dice il mese dell'ultimo aggiornamento.
    public static class Levels
    {
        class Step { public int Ubr; public string Month; }
        // Le versioni 24H2, 25H2 e 26H2 hanno lo stesso numero ogni mese.
        static readonly Step[] Common =
        {
            new Step { Ubr = 7623, Month = "gennaio 2026" }, new Step { Ubr = 7840, Month = "febbraio 2026" }, new Step { Ubr = 8037, Month = "marzo 2026" }, new Step { Ubr = 8246, Month = "aprile 2026" }, new Step { Ubr = 8457, Month = "maggio 2026" }, new Step { Ubr = 8655, Month = "giugno 2026" },
            new Step { Ubr = 8875, Month = "luglio 2026" }, new Step { Ubr = 9168, Month = "agosto 2026" }, new Step { Ubr = 9445, Month = "settembre 2026" }, new Step { Ubr = 9711, Month = "ottobre 2026" }, new Step { Ubr = 9974, Month = "novembre 2026" }
        };
        static bool Shared(int build) { return build == 26100 || build == 26200 || build == 26300; }
        // Il livello di novembre 2026: chi sta sotto e indietro di sicuro, anche quando questa app sara vecchia.
        public static bool Behind(int build, int ubr) { int floor = build == 28000 ? 3501 : Shared(build) ? 9974 : 0; return ubr > 0 && ubr < floor; }
        // Il mese dell'ultimo aggiornamento di sicurezza che c'e. null = prima del 2026, o una versione di cui non ho la tabella.
        public static string Stuck(int build, int ubr) { if (!Shared(build)) return null; var s = Common.LastOrDefault(x => x.Ubr <= ubr); return s == null ? null : s.Month; }
        internal static readonly string[] Steps = { "Apri Windows Update e premi “Controlla aggiornamenti”.", "Se ne trova, installali e scegli Riavvia. Poi controlla ancora, finché non ne trova più.", "Se dice che è tutto a posto ma qui resta indietro, apri “Cronologia aggiornamenti” e guarda se uno non è riuscito: con quel numero si trova la soluzione, oppure fatti aiutare." };
    }

    // Le correzioni di sicurezza del driver NVIDIA, dai suoi bollettini. Sotto quella versione mancano di sicuro.
    public static class Holes
    {
        // Le schede piu vecchie hanno un ramo a parte (58x): anche li c'e il suo minimo. Un ramo che non conosco non si giudica.
        internal static string For(string vendor, string card, string driver)
        {
            if (vendor != "NVIDIA" || !Regex.IsMatch(driver ?? "", @"^\d{3}\.\d\d$")) return null; double v = double.Parse(driver, CultureInfo.InvariantCulture); bool old = Regex.IsMatch(card ?? "", @"GTX\s*(7[45]|9|10)\d\d?\b|TITAN\s*(V|X)", RegexOptions.IgnoreCase);
            string min = old ? (v >= 570 && v < 582.53 ? "582.53" : null) : v >= 590 && v < 596.36 ? "596.36" : null; if (min == null) return null;
            return "NVIDIA ha chiuso dei buchi di sicurezza a maggio 2026: serve almeno il " + min + ". Prendilo dalla pagina ufficiale o dall'app NVIDIA.";
        }
    }
}
