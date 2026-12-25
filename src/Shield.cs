using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // BattlEye, l'antitrucchi di tanti giochi, consiglia di tenere spenta la bassa latenza NVIDIA: puo far chiudere programmi che non c'entrano (battleye.com, domande frequenti).
    // Lo si riconosce dai soli NOMI nella cartella del gioco: nessun file viene aperto e l'antitrucchi non viene toccato.
    public static class Shield
    {
        const int Deep = 5, Folders = 4000, Millis = 1000;
        internal static readonly Regex Riot = new Regex("^(Riot (Games|Client)|VALORANT|League ?of ?Legends|2XKO)$", RegexOptions.IgnoreCase); // un gioco aggiunto a mano puo stare nella stessa cartella: li non si entra
        static readonly Dictionary<string, KeyValuePair<int, bool>> known = new Dictionary<string, KeyValuePair<int, bool>>(StringComparer.OrdinalIgnoreCase);
        // I giochi Riot non si guardano mai. FiveM parte senza BattlEye anche se GTA V ce l'ha nella sua cartella.
        public static bool BattlEye(Game g)
        {
            if (g == null || g.IsRiot || g.Source == "FiveM" || g.Source == "Roblox" || g.Source == "Minecraft" || string.IsNullOrEmpty(g.Folder)) return false;
            string exe = Force.Main(g.Id), key = g.Folder + "|" + exe; int now = Environment.TickCount; KeyValuePair<int, bool> k;
            lock (known) if (known.TryGetValue(key, out k) && unchecked((uint)(now - k.Key)) < 600000) return k.Value;
            bool yes = Look(Native.RealFolder(g.Folder), exe); lock (known) known[key] = new KeyValuePair<int, bool>(now, yes); return yes;
        }
        // La bassa latenza c'e e non l'ha messa OkCapo. Se c'e il nostro appunto non si puo dire "non l'ho messa io".
        internal static bool ByHand(string game, Nv nv) { return nv != null && nv.Queued && Store.Find("nvidia|" + game, "coda") == null; }
        internal static bool Look(string folder, string exe)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return false; string root = folder.TrimEnd((char)92), at = "";
                // Prima accanto al programma del gioco e risalendo: quasi sempre sta li, e si trova subito anche nei giochi enormi.
                try { at = string.IsNullOrEmpty(exe) ? "" : Path.GetDirectoryName(exe) ?? ""; } catch (ArgumentException) { } catch (PathTooLongException) { }
                for (int i = 0; i < 8 && at.Length >= root.Length && (at + (char)92).StartsWith(root + (char)92, StringComparison.OrdinalIgnoreCase); i++) { if (Directory.Exists(at) && Here(at)) return true; at = Path.GetDirectoryName(at) ?? ""; }
                if (root.Length <= 2) return false; // un disco intero non e la cartella di un gioco
                var clock = Stopwatch.StartNew(); int seen = 0; var line = new Queue<KeyValuePair<string, int>>(); line.Enqueue(new KeyValuePair<string, int>(root, 0));
                while (line.Count > 0 && seen++ < Folders && clock.ElapsedMilliseconds < Millis)
                {
                    var x = line.Dequeue();
                    try { if (Here(x.Key)) return true; if (x.Value < Deep) foreach (var d in new DirectoryInfo(x.Key).EnumerateDirectories()) if ((d.Attributes & FileAttributes.ReparsePoint) == 0 && !Riot.IsMatch(d.Name)) line.Enqueue(new KeyValuePair<string, int>(d.FullName, x.Value + 1)); }
                    catch (UnauthorizedAccessException) { } catch (IOException) { }
                }
            }
            catch (UnauthorizedAccessException) { } catch (IOException) { }
            return false;
        }
        static bool Here(string dir) { return Path.GetFileName(dir).Equals("BattlEye", StringComparison.OrdinalIgnoreCase) || Directory.Exists(Path.Combine(dir, "BattlEye")) || Directory.EnumerateFiles(dir, "BEService*.exe").Any(); }

        // ---- un antitrucchi qualsiasi -----------------------------------------------------------------
        static readonly Regex GuardDir = new Regex("^(BattlEye|EasyAntiCheat(_EOS)?|EAAntiCheat|AntiCheatExpert|GameGuard|XIGNCODE|EQU8|FACEIT|PunkBuster)$|AntiCheat", RegexOptions.IgnoreCase), GuardFile = new Regex(@"^(start_protected_game\.exe|EasyAntiCheat.*|BEService.*\.exe|BEClient.*\.dll|EAAntiCheat.*|ACE-.*\.(sys|dll)|GameGuard\.des|x3\.xem|equ8.*|mhyprot.*|HoYoKProtect\.sys)$", RegexOptions.IgnoreCase);
        // C'e un antitrucchi? true = si; false = ho visto tutta la cartella e non c'e; null = non ho potuto vedere tutto. Si guardano solo i NOMI. "null" non vuol mai dire "va bene".
        public static bool? Guarded(Game g)
        {
            if (g == null || g.IsRiot || string.IsNullOrEmpty(g.Folder)) return null; if (g.Source == "FiveM" || g.Source == "Roblox") return true; if (g.Source == "Minecraft") return false; string root; long date; try { root = Native.RealFolder(g.Folder); if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return null; date = Directory.GetLastWriteTimeUtc(root).Ticks; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
            string key = "guardia|" + g.Id, sign = date.ToString(System.Globalization.CultureInfo.InvariantCulture), old = Store.Pref(key, ""); if (old == "si " + sign) return true; if (old == "no " + sign) return false; var yes = Guarded(root, 5000); if (yes != null) Store.SetPref(key, (yes == true ? "si " : "no ") + sign); return yes; // finche la cartella non cambia la risposta resta quella
        }
        internal static bool? Guarded(string root, int millis)
        {
            root = root.TrimEnd((char)92); if (root.Length <= 2 || !Directory.Exists(root)) return null; bool whole = true; var clock = Stopwatch.StartNew(); var line = new Queue<string>(); line.Enqueue(root);
            while (line.Count > 0)
            {
                if (clock.ElapsedMilliseconds >= millis) return null; string at = line.Dequeue();
                try
                {
                    foreach (var x in new DirectoryInfo(at).EnumerateFileSystemInfos())
                    {
                        bool dir = (x.Attributes & FileAttributes.Directory) != 0; if ((dir ? GuardDir : GuardFile).IsMatch(x.Name)) return true; if (!dir) continue; if ((x.Attributes & FileAttributes.ReparsePoint) != 0 || Riot.IsMatch(x.Name)) whole = false; else line.Enqueue(x.FullName);
                    }
                }
                catch (UnauthorizedAccessException) { whole = false; } catch (IOException) { whole = false; }
            }
            return whole ? (bool?)false : null;
        }

        // ---- le frasi per la persona
        const string Who = "BattlEye, l'antitrucchi di questo gioco, ";
        public static string Off(string title) { return "Togli la bassa latenza NVIDIA da " + title; }
        public const string OffWhy = "L'aveva messa OkCapo, per tenere in coda una sola immagine. " + Who + "consiglia di tenerla spenta: può far chiudere programmi che non c'entrano. Il resto rimane com'è.";
        public const string One = "Una voce del Pannello di controllo NVIDIA, solo per questo gioco: la scheda resta alla velocità piena invece di rallentare quando può. La bassa latenza NVIDIA qui non la metto: " + Who + "consiglia di tenerla spenta.";
        // L'ha accesa la persona, o vale per tutti i giochi: OkCapo dice dove si toglie e non la tocca.
        public static readonly string[] Yours = { "La bassa latenza NVIDIA è accesa in questo gioco", Who + "consiglia di tenerla spenta: può far chiudere programmi che non c'entrano. Non l'ho messa io, quindi non la tocco. Si spegne dal Pannello di controllo NVIDIA, Gestisci impostazioni 3D, Modalità a bassa latenza." };
        // Il consiglio della pagina Input lag. mine = la bassa latenza la mette OkCapo: vero se e gia accesa, falso se si puo accendere; null = qui OkCapo non puo.
        // Dove puo farlo OkCapo non si manda la persona nel pannello: per FiveM nascerebbe un profilo suo, e il nostro non si potrebbe piu usare. Per gioco e non per tutti: una scelta generale varrebbe anche con BattlEye.
        public static string Lag(bool guarded, bool? mine)
        {
            return "Nei giochi che ce l'hanno accendi NVIDIA Reflex o AMD Anti-Lag. " + (guarded ? "La Modalità a bassa latenza di NVIDIA qui lasciala spenta: " + Who + "la sconsiglia." : mine == true ? "Qui la bassa latenza di NVIDIA è già accesa: nel pannello non devi toccare niente." : mine == false ? "Qui la bassa latenza di NVIDIA la metto io: accendi “Scheda video pronta” nelle impostazioni del gioco." : "Negli altri, con NVIDIA: Pannello di controllo, Gestisci impostazioni 3D, Impostazioni programma, scegli il gioco e metti Modalità a bassa latenza su Attivato.") + " Se a frenare è il processore non cambia niente.";
        }
        internal static string[] Words() { return new[] { Off("Prova"), OffWhy, One, Yours[0], Yours[1], Lag(true, null), Lag(false, null), Lag(false, true), Lag(false, false) }; } // per la prova che legge tutte le frasi
    }
}
