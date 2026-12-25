using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    // Un gioco che si e chiuso da solo: dove si e fermato, per quello che Windows o FiveM hanno scritto. Si legge dopo, a gioco chiuso: nel gioco non si entra.
    public class Crash
    {
        static readonly CultureInfo In = CultureInfo.InvariantCulture, It = CultureInfo.GetCultureInfo("it-IT");
        public DateTime When; public string Module = "", Code = "", Kind = "gioco"; // video, disco, memoria, sopra, avvio, fivem, gioco, fermo, spento, blu
        // I programmi che si mettono sopra al gioco, riconosciuti dal loro pezzo.
        static readonly string[][] Over = { new[] { "gameoverlayrenderer", "la finestra di Steam sopra al gioco" }, new[] { "discordhook", "la finestra di Discord sopra al gioco" }, new[] { "discord_hook", "la finestra di Discord sopra al gioco" }, new[] { "rtsshooks", "RivaTuner (MSI Afterburner)" }, new[] { "nvspcap", "la registrazione di NVIDIA" }, new[] { "owutils", "Overwolf" }, new[] { "owclient", "Overwolf" }, new[] { "medal", "Medal" }, new[] { "graphics-hook", "la cattura di OBS" }, new[] { "eosovrh", "la finestra di Epic sopra al gioco" }, new[] { "reshade", "ReShade" } };
        static readonly Regex Card = new Regex(@"^(nvwgf2um|nvlddmkm|nvoglv|nvgpucomp|nvd3dum|nvldumd|nvcuda|nvngx|nvrtum|nvppex|ati(o6axx|oglxx|dxx|cfx|u|g)|amdxx|amdxc|amdvlk|amdkmdag|amdgfx|igd|igc|igvk|igxe|ig\d+icd|media_bin|d3d1[0-2]|dxgi|d3dscache|vulkan-1)", RegexOptions.IgnoreCase);
        static readonly Regex Ros = new Regex(@"^(FiveM_ROS|legitimacy|ros-patches|socialclub|RockstarService|Launcher\.exe)", RegexOptions.IgnoreCase), Cfx = new Regex(@"^(citizen|CitizenFX|CoreRT|nui-|rage-|gta-|net[-.]|v8|libcef|libnode|scripting|scrbind|conhost-|glue|adhesive|svadhesive|FiveM(?!_ROS)|devcon|asi-|font-|ros-)", RegexOptions.IgnoreCase);
        // Da un nome di file e un codice al tipo di guaio. Il codice conta solo quando dice una cosa precisa.
        public static string Sort(string module, string code, bool five)
        {
            string m = module ?? "", c = Clean(code);
            if (c == "c0000006" || c == "c0000102" || c == "c0000185") return "disco"; if (c == "c0000017" || c == "c000012d" || c == "c000009a" || c == "e0000008") return "memoria"; if (c.StartsWith("887a", StringComparison.Ordinal)) return "video";
            if (Over.Any(o => m.StartsWith(o[0], StringComparison.OrdinalIgnoreCase))) return "sopra"; if (Card.IsMatch(m)) return "video"; if (five && Ros.IsMatch(m)) return "avvio"; if (five && Cfx.IsMatch(m)) return "fivem"; return "gioco";
        }
        static string Clean(string code) { string c = (code ?? "").Trim().ToLowerInvariant(); if (c.StartsWith("0x", StringComparison.Ordinal)) c = c.Substring(2); return Regex.IsMatch(c, "^[0-9a-f]{1,8}$") ? c.PadLeft(8, '0') : ""; }
        string Top { get { var o = Over.FirstOrDefault(x => Module.StartsWith(x[0], StringComparison.OrdinalIgnoreCase)); return o == null ? "un programma sopra al gioco" : o[1]; } }
        public bool Whole { get { return Kind == "spento" || Kind == "blu"; } } // si e fermato tutto il PC
        public string At { get { return When.Date == DateTime.Today ? "alle " + When.ToString("HH:mm", In) : (When.Day == 8 || When.Day == 11 ? "l'" : "il ") + When.ToString("d MMMM", It) + " alle " + When.ToString("HH:mm", In); } }
        public string Title(string game)
        {
            switch (Kind) { case "spento": return "Il PC si è spento di colpo " + At; case "blu": return "Schermata blu " + At; case "avvio": return game + " si è fermato mentre si apriva, " + At; case "fermo": return game + " si è bloccato " + At; } return game + " si è chiuso da solo " + At;
        }
        // Windows non dice in quale pezzo, o dice solo un pezzo suo che usano tutti: allora non si accusa nessuno.
        bool Blind { get { return (Kind == "gioco" || Kind == "fivem") && (Module.Length == 0 || Regex.IsMatch(Module, @"^(unknown$|ntdll|kernelbase|kernel32|ucrtbase|msvcp|vcruntime)", RegexOptions.IgnoreCase)); } }
        internal const string Button = "pulsante";
        public string Why
        {
            get
            {
                if (Blind) return "Non si capisce quale pezzo l'ha fermato: può essere il gioco, una mod, un programma sopra al gioco o un pezzo del PC.";
                switch (Kind)
                {
                    case "video": return "Si è fermato nella parte che parla con la scheda video.";
                    case "disco": return "Windows non è riuscito a leggere un pezzo del gioco dal disco."; case "memoria": return "Era finita la memoria del PC."; case "sopra": return "Si è fermato dentro " + Top + ".";
                    case "avvio": return "Si è fermato il pezzo che controlla il tuo account Rockstar, prima di entrare in partita."; case "fivem": return "Si è fermato in un pezzo di FiveM: di solito è FiveM stesso o qualcosa del server.";
                    case "fermo": return "Non rispondeva più e Windows l'ha chiuso."; case "spento": return Code == Button ? "Risulta premuto a lungo il pulsante di accensione." : "È mancata la corrente, il PC si è protetto o qualcuno ha tenuto premuto il pulsante. Windows non sa dire quale."; case "blu": return "Windows si è fermato per un errore di un driver o di un pezzo" + (Code.Length > 0 ? " (codice " + Code + ")" : "") + ".";
                }
                return "Si è fermato dentro il gioco: può essere un suo errore, una mod o un aggiornamento.";
            }
        }
        // times = quante volte e successo di recente per lo stesso motivo. Una volta sola non vuol dire niente.
        public string Then(int times)
        {
            bool again = times >= 2; string once = "Una volta può capitare. "; if (Blind) return again ? "Riprova senza mod e senza programmi sopra al gioco. Se continua, fai il controllo del PC." : once.Trim();
            switch (Kind)
            {
                case "video": return again ? "È già successo: se hai spinto la scheda video, rimettila normale. Poi aggiorna il driver, o torna a quello di prima se è cominciato dopo un aggiornamento." : once + "Se si ripete, guarda il driver e la temperatura della scheda video.";
                case "disco": return "Controlla la salute dei dischi nel controllo del PC, e fai verificare i file del gioco dal suo negozio."; case "memoria": return "Chiudi il browser e i programmi più grossi prima di giocare." + (Code == "e0000008" ? " Si è fermata la parte di FiveM che disegna i menu del server: ogni tanto riempie la memoria. Con schede AMD qualche giocatore l'ha visto spesso, ma FiveM non l'ha confermato. Riavviare FiveM ogni paio d'ore aiuta." : ""); case "sopra": return again ? "Spegni quella funzione e riprova." : once + "Se si ripete, spegni quella funzione.";
                case "avvio": return again ? "Chiudi FiveM, apri il Rockstar Launcher, controlla di essere dentro col tuo account e riprova." : "Di solito basta riaprire FiveM."; case "fivem": return again ? "Prova un altro server: se lì va bene, di solito è il server. Se succede ovunque, aggiorna FiveM." : once + "Se succede sempre sullo stesso server, di solito è il server.";
                case "fermo": return again ? "Guarda la memoria libera e la salute del disco nel controllo del PC." : once.Trim(); case "spento": return Code == Button ? "Se l'hai fatto perché era tutto bloccato e succede ancora, guarda il driver e la temperatura della scheda video." : "Se succede di nuovo mentre giochi, controlla cavo e presa, togli la polvere e fai guardare l'alimentatore."; case "blu": return "Se si ripete, pensa a cosa hai installato o cambiato poco prima.";
            }
            return again ? "Fai verificare i file del gioco dal suo negozio, e togli le mod se ne usi." : once.Trim();
        }
        public string Text { get { return When.ToString("yyyyMMddHHmmss", In) + "|" + Kind + "|" + Regex.Replace(Module, @"[|\t\r\n]", " ") + "|" + Regex.Replace(Code, @"[|\t\r\n]", " "); } }
        static readonly string[] Kinds = { "video", "disco", "memoria", "sopra", "avvio", "fivem", "gioco", "fermo", "spento", "blu" };
        public static Crash Parse(string s) { var p = (s ?? "").Split('|'); DateTime d; return p.Length == 4 && Kinds.Contains(p[1]) && DateTime.TryParseExact(p[0], "yyyyMMddHHmmss", In, DateTimeStyles.None, out d) ? new Crash { When = d, Kind = p[1], Module = p[2], Code = p[3] } : null; }

        // ---- dove si legge ------------------------------------------------------------------------------
        internal static string Span(DateTime from, DateTime to) { return "TimeCreated[@SystemTime>='" + from.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", In) + "' and @SystemTime<='" + to.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", In) + "']"; }
        // I pezzi di contorno (il browser dentro al gioco, chi manda le segnalazioni) si chiudono senza che il gioco se ne accorga.
        static readonly Regex Helper = new Regex(@"cef|chrome|helper|service|bootstrap|webengine|redist|dump|crash|report|launcher|setup|install|unins|easyanticheat|battleye|beservice|update|overlay", RegexOptions.IgnoreCase);
        public static List<Crash> Between(Game g, DateTime from, DateTime to)
        {
            var l = new List<Crash>(); if (g == null || g.IsRiot) return l; bool five = g.Source == "FiveM"; if (five) l.AddRange(Dumps(FiveM.Crashes, from, to));
            foreach (var e in Logs.Read("Application", "*[System[(Provider[@Name='Application Error'] and EventID=1000 or Provider[@Name='Application Hang'] and EventID=1002) and " + Span(from, to) + "]]", 200))
            {
                bool hang = e.Id == 1002; if (e.Data.Count < 7 || !Mine(g, e.Data[0], e.Data.FirstOrDefault(x => x.IndexOf(":\\", StringComparison.Ordinal) == 1 && x.EndsWith(e.Data[0], StringComparison.OrdinalIgnoreCase)))) continue;
                l.Add(hang ? new Crash { When = e.When, Kind = "fermo" } : new Crash { When = e.When, Module = e.Data[3], Code = Clean(e.Data[6]), Kind = Sort(e.Data[3], e.Data[6], five) });
                if (five) { var k = l[l.Count - 1]; bool ros = e.Data[0].StartsWith("FiveM_ROS", StringComparison.OrdinalIgnoreCase); if (ros && k.Kind != "disco" && k.Kind != "memoria") k.Kind = "avvio"; else if (!ros && (k.Kind == "avvio" || k.Kind == "gioco")) k.Kind = "fivem"; }
            }
            l = l.OrderBy(x => x.When).ToList(); for (int i = l.Count - 1; i > 0; i--) if ((l[i].When - l[i - 1].When).TotalSeconds < 90) { if (Rank(l[i]) > Rank(l[i - 1])) l[i - 1] = l[i]; l.RemoveAt(i); } // la stessa chiusura puo essere scritta due volte
            if (l.Count > 0 && l.Any(x => x.Kind == "gioco" || x.Kind == "fivem" || x.Kind == "fermo")) { var gpu = Black(from, to); var full = Full(from, to); foreach (var c in l.Where(x => x.Kind == "gioco" || x.Kind == "fivem" || x.Kind == "fermo")) if (gpu.Any(t => Math.Abs((t - c.When).TotalSeconds) < 60)) c.Kind = "video"; else if (full.Any(t => c.When >= t.AddSeconds(-30) && (c.When - t).TotalMinutes < 5)) c.Kind = "memoria"; }
            return l;
        }
        static int Rank(Crash c) { return c.Kind == "avvio" && c.Module.Length == 0 ? -1 : c.Kind == "fermo" ? 0 : c.Module.Length == 0 || c.Module.Equals("unknown", StringComparison.OrdinalIgnoreCase) ? 1 : c.Kind == "gioco" ? 2 : 3; }
        internal static bool Mine(Game g, string exe, string path)
        {
            if (string.IsNullOrEmpty(exe)) return false; if (g.Source == "FiveM" && exe.StartsWith("FiveM_ROS", StringComparison.OrdinalIgnoreCase)) return true; if (Helper.IsMatch(exe)) return false; if (g.Source == "FiveM") return exe.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase); if (g.Source == "Roblox") return exe.StartsWith("RobloxPlayer", StringComparison.OrdinalIgnoreCase); if (g.Source == "Minecraft") return Regex.IsMatch(exe, @"^(javaw?|Minecraft\.Windows)\.exe$", RegexOptions.IgnoreCase);
            return path != null && !string.IsNullOrEmpty(g.Folder) && path.StartsWith(Native.RealFolder(g.Folder).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }
        // Quando la scheda video si e bloccata, e quando Windows ha finito la memoria.
        static List<DateTime> Black(DateTime from, DateTime to) { return Logs.Read("System", "*[System[(Provider[@Name='Display'] and EventID=4101 or Provider[@Name='nvlddmkm'] and (EventID=153 or EventID=13 or EventID=14)) and " + Span(from, to) + "]]", 100).Select(e => e.When).ToList(); }
        static List<DateTime> Full(DateTime from, DateTime to) { return Logs.Read("System", "*[System[Provider[@Name='Microsoft-Windows-Resource-Exhaustion-Detector'] and EventID=2004 and " + Span(from, to) + "]]", 100).Select(e => e.When).ToList(); }
        // Fra quell'ora e la riaccensione il PC si e spento bene, e andato a dormire o si e acceso piu di una volta: allora non e successo mentre si giocava.
        static bool Between(DateTime last, DateTime back)
        {
            string when = Span(last, back); var l = Logs.Read("System", "*[System[(Provider[@Name='User32'] and EventID=1074 or Provider[@Name='EventLog'] and EventID=6006 or Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=42 or EventID=506) or Provider[@Name='Microsoft-Windows-Kernel-Boot'] and EventID=27) and " + when + "]]", 50); return l.Any(e => e.Id != 27) || l.Count > 1;
        }
        // Il PC si e spento di colpo dopo quell'ora? Prima volta che Windows lo scrive, alla riaccensione.
        public static Crash Dead(DateTime last)
        {
            foreach (var e in Logs.Read("System", "*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41 and " + Span(last.AddMinutes(-2), DateTime.Now.AddMinutes(5)) + "]]", 50).OrderBy(e => e.When))
            {
                string z; if (Between(last, e.When) || e.Named.TryGetValue("ConnectedStandbyInProgress", out z) && z == "true" || e.Named.TryGetValue("SleepInProgress", out z) && z.Length > 0 && z != "0" && z != "false") return null; // dormiva
                string c, v; long n; bool blue = e.Named.TryGetValue("BugcheckCode", out c) && long.TryParse(c, NumberStyles.Integer, In, out n) && n != 0;
                bool held = e.Named.TryGetValue("LongPowerButtonPressDetected", out v) && v == "true" || e.Named.TryGetValue("PowerButtonTimestamp", out v) && v.Length > 1; return new Crash { When = last, Kind = blue ? "blu" : "spento", Code = blue ? "0x" + long.Parse(c, In).ToString("X", In) : held ? Button : "" };
            }
            return null;
        }

        // ---- i file che FiveM lascia quando si chiude da solo ------------------------------------------------
        public static List<Crash> Dumps(string folder, DateTime from, DateTime to)
        {
            var l = new List<Crash>(); if (!Directory.Exists(folder)) return l;
            foreach (var f in new DirectoryInfo(folder).GetFiles("*.dmp").Where(f => f.LastWriteTime >= from && f.LastWriteTime <= to).OrderByDescending(f => f.LastWriteTime).Take(40)) { Crash c = null; try { c = Dump(f.FullName); } catch (IOException) { } catch (UnauthorizedAccessException) { } if (c != null && c.Kind == "contorno") continue; if (c == null) c = new Crash { Kind = "fivem" }; c.When = f.LastWriteTime; l.Add(c); } return l;
        }
        // Da ogni file servono solo tre cose: il codice, il pezzo che si e fermato, e se il gioco vero era partito. Il resto non si legge.
        internal static Crash Dump(string path)
        {
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new BinaryReader(s))
            {
                long size = s.Length; Func<long, int, bool> go = (at, need) => { if (at < 0 || need < 0 || at > size - need) return false; s.Position = at; return true; };
                if (!go(0, 32) || r.ReadUInt32() != 0x504D444D) return null; r.ReadUInt32(); uint streams = r.ReadUInt32(), dir = r.ReadUInt32(); if (streams == 0 || streams > 256) return null; long ex = 0, mods = 0;
                for (uint i = 0; i < streams; i++) { if (!go(dir + 12L * i, 12)) return null; uint type = r.ReadUInt32(); r.ReadUInt32(); uint at = r.ReadUInt32(); if (type == 6) ex = at; else if (type == 4) mods = at; }
                if (ex == 0 || !go(ex + 8, 32)) return null; uint code = r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt64(); ulong where = r.ReadUInt64(); string module = "", main = "";
                if (mods != 0 && go(mods, 4))
                {
                    uint n = r.ReadUInt32(); if (n > 4096) return null;
                    for (uint i = 0; i < n; i++)
                    {
                        if (!go(mods + 4 + 108L * i, 24)) break; ulong start = r.ReadUInt64(); uint len = r.ReadUInt32(); r.ReadUInt64(); uint name = r.ReadUInt32(); if (!go(name, 4)) continue; uint chars = r.ReadUInt32(); if (chars == 0 || chars > 2048 || !go(name + 4L, (int)chars)) continue;
                        string full = Encoding.Unicode.GetString(r.ReadBytes((int)chars)), file = full.Substring(full.LastIndexOfAny(new[] { '\\', '/' }) + 1); if (i == 0) main = file; if (where >= start && where - start < len) module = file;
                    }
                }
                // Il primo pezzo dell'elenco e il programma stesso: solo quelli con quel nome controllano l'account.
                // Il browser dentro FiveM puo cadere senza che il gioco se ne accorga: non e una chiusura.
                string hex = code.ToString("x8", In), kind = Sort(module, hex, true); Func<string, bool> has = x => main.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0;
                if (has("GameRuntime") || main.Length > 0 && !has("FiveM_ROS") && !main.Equals("FiveM.exe", StringComparison.OrdinalIgnoreCase) && !has("GTAProcess") && !has("GameProcess") && (module.StartsWith("libcef", StringComparison.OrdinalIgnoreCase) || module.StartsWith("nvwgf2", StringComparison.OrdinalIgnoreCase) || hex == "e0000008")) return new Crash { Kind = "contorno" };
                if (main.StartsWith("FiveM_ROS", StringComparison.OrdinalIgnoreCase) && kind != "disco" && kind != "memoria") kind = "avvio"; else if (kind == "avvio" || kind == "gioco") kind = "fivem"; return new Crash { Module = module, Code = hex, Kind = kind };
            }
        }
    }
}
