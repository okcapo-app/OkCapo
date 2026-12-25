using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OkCapoApp
{
    // Dove i negozi segnano i giochi installati. Qui si legge e basta. Regola: ogni gioco si guarda da solo, cosi uno rovinato non fa sparire gli altri,
    // e vale solo se la sua cartella c'e davvero: i negozi lasciano segnati anche giochi tolti da mesi.
    internal static class Shops
    {
        internal static string Hive = "HKLM", Wow = @"SOFTWARE\WOW6432Node", Plain = @"SOFTWARE"; internal static string[] Homes, Disks; // le prove ci mettono un registro e dischi finti
        internal static Func<string, bool> Listed = Registered;
        const string Removal = @"\Microsoft\Windows\CurrentVersion\Uninstall";
        internal static readonly List<string> Skipped = new List<string>(); // gioco e perche non e nell'elenco: serve a capire quando ne manca uno
        internal static void Skip(string shop, string what, string why) { string s = shop + ": " + what + ", " + why; lock (Skipped) if (Skipped.Count < 80 && !Skipped.Contains(s)) Skipped.Add(s); }
        static string Text(string key, string name) { try { return Convert.ToString(Reg.Get(Hive, key, name), CultureInfo.InvariantCulture) ?? ""; } catch (Exception) { return ""; } }
        static string[] Keys(string key) { try { return Reg.SubKeys(Hive, key); } catch (Exception) { return new string[0]; } }
        static string Clean(string s) { return Regex.Replace(s ?? "", "[™®©]", "").Trim(); }
        internal static string Tidy(string path) { path = (path ?? "").Trim().Trim('"').Replace('/', '\\'); if (path.StartsWith(@"\\?\")) path = path.Substring(4); return path.Length > 3 ? path.TrimEnd('\\') : path; }
        static string Slug(string s) { return Regex.Replace(s.ToLowerInvariant(), @"[^\w\-\. ]", "").Trim(); }
        static bool Within(string file, string folder) { try { return Path.GetFullPath(file).StartsWith(Path.GetFullPath(folder).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; } }
        static List<Game> Each(string shop, IEnumerable<string> ids, Func<string, Game> read)
        {
            var l = new List<Game>(); foreach (var id in ids) try { var g = read(id); if (g != null) l.Add(g); } catch (Exception e) { Skip(shop, id, "non si legge (" + e.GetType().Name + ")"); } return l;
        }
        static IEnumerable<string> Drives() { return Disks ?? DriveInfo.GetDrives().Where(d => { try { return d.DriveType == DriveType.Fixed && d.IsReady; } catch (Exception) { return false; } }).Select(d => d.RootDirectory.FullName).ToArray(); }

        // ---- Steam
        static readonly string[] NotGames = { "228980", "431960", "250820", "1070560", "1391110", "1493710", "1628350", "2180100", "2348590", "2805730", "3658110" };
        internal static string Shared(string file) { using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd(); } // Steam tiene aperti i suoi file: si leggono lo stesso
        static string Opener(string command) { var m = Regex.Match(command ?? "", "^\\s*\"?(.*?\\\\steam\\.exe)", RegexOptions.IgnoreCase); return m.Success ? Path.GetDirectoryName(Tidy(m.Groups[1].Value)) : ""; }
        // Dove sta Steam. Lo si chiede a tutti quelli che lo sanno: basta che risponda uno. Solo se non lo sa nessuno si guarda nelle cartelle solite.
        internal static List<string> SteamHomes()
        {
            var l = new List<string>(); if (Homes != null) l.AddRange(Homes); else
            {
                Action<Func<string>> add = f => { try { var s = Tidy(f()); if (s.Length > 0) l.Add(s); } catch (Exception) { } };
                add(() => Convert.ToString(Reg.Get("HKCU", @"Software\Valve\Steam", "SteamPath"))); add(() => Path.GetDirectoryName(Tidy(Convert.ToString(Reg.Get("HKCU", @"Software\Valve\Steam", "SteamExe")))));
                add(() => Text(Wow + @"\Valve\Steam", "InstallPath")); add(() => Text(Plain + @"\Valve\Steam", "InstallPath")); add(() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
                add(() => Opener(Text(Plain + @"\Classes\steam\Shell\Open\Command", ""))); add(() => Opener(Convert.ToString(Reg.Get("HKCU", @"Software\Classes\steam\Shell\Open\Command", "")))); add(() => Path.GetDirectoryName(Tidy(Text(Wow + Removal + @"\Steam", "UninstallString"))));
            }
            l = l.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if (l.Count > 0) return l;
            return Drives().SelectMany(d => new[] { "Steam", @"Program Files (x86)\Steam", @"Program Files\Steam", @"Games\Steam", @"Giochi\Steam" }.Select(x => Path.Combine(d, x))).Where(x => File.Exists(Path.Combine(x, "steam.exe"))).ToList();
        }
        // Le cartelle dove Steam mette i giochi: quella sua e quelle scelte su altri dischi. Steam le scrive in due file, e a volte solo in uno.
        internal static List<string> SteamLibraries()
        {
            var l = new List<string>();
            foreach (var home in SteamHomes())
            {
                l.Add(home); foreach (var f in new[] { @"steamapps\libraryfolders.vdf", @"config\libraryfolders.vdf" }) try
                    {
                        var p = Path.Combine(home, f); if (!File.Exists(p)) continue; var t = Shared(p);
                        l.AddRange(Regex.Matches(t, "\"(?:path|\\d+)\"\\s+\"([A-Za-z]:[^\"]*)\"", RegexOptions.IgnoreCase).Cast<Match>().Select(m => Tidy(m.Groups[1].Value.Replace(@"\\", @"\")))); // il secondo modo e quello dei file vecchi
                    }
                    catch (Exception e) { Skip("Steam", "elenco dei dischi", "non si legge (" + e.GetType().Name + ")"); }
            }
            foreach (var k in Keys(Plain + Removal).Where(x => x.StartsWith("Steam App ", StringComparison.OrdinalIgnoreCase))) // anche Windows segna i giochi di Steam, ognuno con la sua cartella
            {
                string w = Tidy(Text(Plain + Removal + "\\" + k, "InstallLocation")); int at = w.LastIndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase); if (at > 1) l.Add(w.Substring(0, Math.Max(at, 3)));
            }
            return l.Where(x => { try { return Directory.Exists(Path.Combine(x, "steamapps")); } catch (Exception) { return false; } }).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        internal static List<Game> Steam()
        {
            var diary = new StringBuilder(); // quando si e giocato l'ultima volta, per mettere davanti i giochi veri
            foreach (var home in SteamHomes()) try { var users = Path.Combine(home, "userdata"); if (Directory.Exists(users)) foreach (var f in Directory.GetDirectories(users).Select(u => Path.Combine(u, @"config\localconfig.vdf")).Where(f => File.Exists(f) && new FileInfo(f).Length < 20 << 20).Take(8)) diary.Append(Shared(f)); } catch (Exception) { }
            string days = diary.ToString(); var cards = SteamLibraries().SelectMany(x => { try { return Directory.GetFiles(Path.Combine(x, "steamapps"), "appmanifest_*.acf"); } catch (Exception) { return new string[0]; } });
            return Each("Steam", cards, f =>
            {
                string t = Shared(f);
                Func<string, string> v = k => Regex.Match(t, "\"" + k + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase).Groups[1].Value; string id = v("appid"), dir = v("installdir"), name = v("name").Trim();
                if (!Regex.IsMatch(id, @"^\d+$")) id = Regex.Match(Path.GetFileName(f), @"\d+").Value; if (name.Length == 0) name = dir; if (dir.Length == 0 || id.Length == 0) { Skip("Steam", id + " " + name, "scheda incompleta"); return null; }
                if (NotGames.Contains(id) || name.StartsWith("Steamworks") || name.StartsWith("Proton ") || name.StartsWith("Steam Linux")) return null;
                string folder = Path.Combine(Path.GetDirectoryName(f), "common", dir); int state; bool told = int.TryParse(v("StateFlags"), out state);
                if (!Directory.Exists(folder)) { Skip("Steam", name, "cartella mancante"); return null; } if (told && (state & 4) == 0 && Art.MainExe(folder) == null) { Skip("Steam", name, "non ancora installato"); return null; } // 4 = installato; durante un aggiornamento manca, ma il programma c'e
                long at = 0, x; foreach (Match m in Regex.Matches(days, "\"" + id + "\"\\s*\\{[^{}]*?\"LastPlayed\"\\s+\"(\\d{9,10})\"")) if (long.TryParse(m.Groups[1].Value, out x)) at = Math.Max(at, x);
                long size; long.TryParse(v("SizeOnDisk"), out size);
                return new Game { Size = size, Last = at == 0 ? "" : new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(at).ToLocalTime().ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture), Id = "steam:" + id, Title = Clean(name), Source = "Steam", Folder = folder, Launch = "steam://rungameid/" + id };
            });
        }

        // ---- Xbox e Game Pass. Ogni disco ha un file nascosto con le cartelle scelte, e ogni gioco la sua carta d'identita.
        internal static List<string> XboxHomes()
        {
            var l = new List<string>(); foreach (var d in Drives()) try
                {
                    l.Add(Path.Combine(d, "XboxGames")); var f = Path.Combine(d, ".GamingRoot"); if (!File.Exists(f) || new FileInfo(f).Length > 64 << 10) continue; var b = File.ReadAllBytes(f);
                    if (b.Length > 8 && b[0] == 'R' && b[1] == 'G' && b[2] == 'B' && b[3] == 'X') foreach (var s in Encoding.Unicode.GetString(b, 8, (b.Length - 8) & ~1).Split('\0')) if (s.Length > 0 && !Path.IsPathRooted(s) && s.IndexOf("..", StringComparison.Ordinal) < 0) l.Add(Path.Combine(d, s));
                }
                catch (Exception) { }
            return l.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        // Il nome di famiglia di un programma dello Store: il nome piu una sigla che Windows ricava da chi lo pubblica.
        internal static string Family(string name, string publisher)
        {
            byte[] h; using (var s = SHA256.Create()) h = s.ComputeHash(Encoding.Unicode.GetBytes(publisher)); var bits = string.Concat(h.Take(8).Select(x => Convert.ToString(x, 2).PadLeft(8, '0')).ToArray()).PadRight(65, '0');
            return name + "_" + new string(Enumerable.Range(0, 13).Select(i => "0123456789abcdefghjkmnpqrstvwxyz"[Convert.ToInt32(bits.Substring(i * 5, 5), 2)]).ToArray());
        }
        // Installato per chi usa il PC adesso, non rimasto li da un vecchio Windows. Se Windows non lo dice, si crede alla cartella.
        static bool Registered(string name)
        {
            try { var l = Reg.SubKeys("HKCU", @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"); return l.Length == 0 || l.Any(x => x.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase)); } catch (Exception) { return true; }
        }
        internal static List<Game> Xbox()
        {
            return Each("Xbox", XboxHomes().SelectMany(x => { try { return Directory.GetDirectories(x); } catch (Exception) { return new string[0]; } }), dir =>
            {
                string root = Path.Combine(dir, "Content"); if (!Directory.Exists(root)) root = dir; var card = Path.Combine(root, "MicrosoftGame.config"); if (!File.Exists(card)) return null;
                var d = new XmlDocument { XmlResolver = null }; using (var r = XmlReader.Create(card, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4 << 20 })) d.Load(r);
                Func<string, string, string> at = (node, what) => { var n = d.SelectSingleNode("//*[local-name()='" + node + "']/@" + what); return n == null ? "" : n.Value; }; string name = at("Identity", "Name"), by = at("Identity", "Publisher"), title = Clean(at("ShellVisuals", "DefaultDisplayName"));
                if (name.Length == 0 || by.Length == 0 || name == "Microsoft.4297127D64EC6") return null; if (title.Length == 0 || title.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase)) title = Path.GetFileName(dir); // quello escluso e il Minecraft Launcher, che ha gia il suo posto
                var exes = d.SelectNodes("//*[local-name()='Executable']").Cast<XmlNode>().Where(n => { var dev = n.Attributes["IsDevOnly"]; return dev == null || dev.Value != "true"; }).Select(n => n.Attributes["Name"] == null ? "" : n.Attributes["Name"].Value).Where(n => n.Length > 0).ToList();
                if (!exes.Any(n => File.Exists(Path.Combine(root, n)))) { Skip("Xbox", title, "non ancora installato"); return null; } if (!Listed(name)) { Skip("Xbox", title, "cartella rimasta da un altro Windows"); return null; }
                string app = "Game"; try { var m = Regex.Match(File.ReadAllText(Path.Combine(root, "appxmanifest.xml")), "<Application\\s[^>]*?\\bId=\"([\\w\\.\\-]+)\""); if (m.Success) app = m.Groups[1].Value; } catch (Exception) { }
                return new Game { Id = "xbox:" + name.ToLowerInvariant(), Title = title, Source = "Xbox", Folder = root, Pack = name, Family = Family(name, by), Launch = @"shell:AppsFolder\" + Family(name, by) + "!" + app };
            });
        }

        // ---- gli altri negozi, dal registro di Windows
        internal static List<Game> Ubisoft()
        {
            return Each("Ubisoft", Keys(Wow + @"\Ubisoft\Launcher\Installs"), id =>
            {
                string folder = Tidy(Text(Wow + @"\Ubisoft\Launcher\Installs\" + id, "InstallDir")), title = Clean(Text(Wow + Removal + @"\Uplay Install " + id, "DisplayName")); if (title.Length == 0) title = Path.GetFileName(folder);
                if (!Real("Ubisoft", title, folder) || !Regex.IsMatch(id, @"^\d+$")) return null; return new Game { Id = "ubisoft:" + id, Title = title, Source = "Ubisoft", Folder = folder, Launch = "uplay://launch/" + id + "/0" };
            });
        }
        internal static List<Game> Gog()
        {
            return Each("GOG", Keys(Wow + @"\GOG.com\Games"), id =>
            {
                string k = Wow + @"\GOG.com\Games\" + id, folder = Tidy(Text(k, "path")), title = Clean(Text(k, "gameName")), exe = Tidy(Text(k, "exe")); if (Text(k, "dependsOn").Length > 0) return null; // e un'aggiunta di un altro gioco
                if (exe.Length > 0 && !Path.IsPathRooted(exe)) exe = Path.Combine(folder, exe); if (!Real("GOG", title, folder)) return null; if (!File.Exists(exe) || !Within(exe, folder)) exe = Art.MainExe(folder);
                return new Game { Id = "gog:" + Slug(id), Title = title.Length > 0 ? title : Path.GetFileName(folder), Source = "GOG", Folder = folder, Launch = exe };
            });
        }
        internal static List<Game> Rockstar()
        {
            return Each("Rockstar", Keys(Wow + @"\Rockstar Games").Where(x => !Regex.IsMatch(x, "Launcher|Social Club|SDK", RegexOptions.IgnoreCase)), name =>
            {
                string folder = Tidy(Text(Wow + @"\Rockstar Games\" + name, "InstallFolder")); if (folder.Length == 0 || !Real("Rockstar", name, folder)) return null; bool two = Regex.IsMatch(name + "|" + folder, @"V Enhanced|\\GTAV Enhanced", RegexOptions.IgnoreCase); bool five = Regex.IsMatch(name, "^(Grand Theft Auto V|GTA ?V)", RegexOptions.IgnoreCase);
                var play = Directory.GetFiles(folder, "Play*.exe").FirstOrDefault(); string title = five ? "Grand Theft Auto V" + (two ? " Enhanced" : "") : Clean(name); return new Game { Id = "rockstar:" + Slug(title), Title = title, Source = "Rockstar", Folder = folder, Launch = play ?? Art.MainExe(folder) };
            });
        }
        static IEnumerable<string> Removals() { return new[] { Wow, Plain }.Distinct().SelectMany(b => Keys(b + Removal).Select(k => b + Removal + "\\" + k)); }
        internal static List<Game> Blizzard()
        {
            return Each("Battle.net", Removals(), k =>
            {
                var m = Regex.Match(Text(k, "UninstallString"), @"Blizzard Uninstaller\.exe.*--uid=([\w\.\-]+)", RegexOptions.IgnoreCase); if (!m.Success || Regex.IsMatch(m.Groups[1].Value, @"^(battle\.net|agent)$", RegexOptions.IgnoreCase)) return null;
                string folder = Tidy(Text(k, "InstallLocation")), title = Clean(Text(k, "DisplayName")), icon = Tidy(Text(k, "DisplayIcon").Split(',')[0]); if (!Real("Battle.net", title, folder)) return null;
                return new Game { Id = "battlenet:" + m.Groups[1].Value.ToLowerInvariant(), Title = title, Source = "Battle.net", Folder = folder, Launch = icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(icon) && Within(icon, folder) ? icon : "battlenet://" };
            });
        }
        internal static List<Game> Ea()
        {
            return Each("EA", Removals(), k =>
            {
                if (Text(k, "UninstallString").IndexOf(@"\EAInstaller\", StringComparison.OrdinalIgnoreCase) < 0) return null; string folder = Tidy(Text(k, "InstallLocation")), title = Clean(Text(k, "DisplayName")); if (!Real("EA", title, folder)) return null;
                // Il programma giusto lo dice il gioco: con alcuni va aperto prima l'antitrucchi.
                string exe = null; try { foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(folder, @"__Installer\installerdata.xml")), "<launcher\\b.*?</launcher>", RegexOptions.Singleline)) { if (Regex.IsMatch(m.Value, @"<trial>\s*1\s*</trial>")) continue; var p = Regex.Match(m.Value, @"<filePath>\s*(?:\[[^\]]*\])?\\?([^<]+?)\s*</filePath>").Groups[1].Value; var full = p.Length == 0 ? "" : Path.Combine(folder, p.Replace("&amp;", "&")); if (full.Length > 0 && File.Exists(full) && Within(full, folder)) { exe = full; break; } } } catch (Exception) { }
                return new Game { Id = "ea:" + Slug(title), Title = title, Source = "EA", Folder = folder, Launch = exe ?? Art.MainExe(folder) };
            });
        }
        // I giochi dell'app EA li apre l'app EA. Aprire il file del gioco salta i suoi passaggi, e il suo antitrucchi si ferma con "Security Violation": capitato a un amico il 25/12/2026, solo partendo da OkCapo.
        internal class Way { public string Go; public bool Hand; } // Hand = si apre solo l'app: Gioca lo preme la persona
        internal static Way ByEa(Game g)
        {
            if (g == null || string.IsNullOrEmpty(g.Folder) || g.Launch == null || !g.Launch.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null; string sheet = Path.Combine(g.Folder, @"__Installer\installerdata.xml");
            // Un gioco aggiunto a mano puo essere di EA; se e preso su Steam o Epic ci pensa il suo negozio.
            if (g.Source != "EA" && !((g.Id ?? "").StartsWith("mio:", StringComparison.Ordinal) && File.Exists(sheet) && g.Folder.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) < 0 && !Directory.Exists(Path.Combine(g.Folder, ".egstore")))) return null;
            string link = Program(Text(Plain + @"\Classes\origin2\shell\open\command", "")), ids = "", app = link ?? EaApp();
            if (app == null) { bool guard = true; try { guard = Directory.EnumerateFileSystemEntries(g.Folder, "EAAntiCheat*").Any(); } catch (Exception) { } if (!guard) return null; throw new Friendly("Parte solo dall'app EA, e qui non la trovo: aprilo da lì."); }
            try { ids = string.Join(",", Regex.Matches(File.ReadAllText(sheet), @"<contentID>\s*([\w.\-:]{2,80})\s*</contentID>", RegexOptions.IgnoreCase).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().Take(20).ToArray()); } catch (Exception) { }
            return link != null && ids.Length > 0 ? new Way { Go = "origin2://game/launch?offerIds=" + ids } : new Way { Go = app, Hand = true };
        }
        static string Program(string command) { var m = Regex.Match(command ?? "", "^\\s*(?:\"([^\"]+\\.exe)\"|(\\S+\\.exe))", RegexOptions.IgnoreCase); string p = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value; try { return p.Length > 0 && Path.IsPathRooted(p) && File.Exists(p) ? p : null; } catch (Exception) { return null; } }
        static string EaApp()
        {
            foreach (var b in new[] { Plain, Wow }) foreach (var n in new[] { "LauncherAppPath", "DesktopAppPath", "ClientPath" }) { var p = Program("\"" + Tidy(Text(b + @"\Electronic Arts\EA Desktop", n)) + "\""); if (p != null) return p; }
            return Hive == "HKLM" ? Program("\"" + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Electronic Arts\EA Desktop\EA Desktop\EALauncher.exe") + "\"") : null;
        }
        static bool Real(string shop, string title, string folder)
        {
            if (folder.Length > 3 && Path.IsPathRooted(folder) && Directory.Exists(folder) && Art.MainExe(folder) != null) return true; Skip(shop, title.Length > 0 ? title : folder, "segnato dal negozio ma non c'è più"); return false;
        }

        // Dopo "Ricontrolla": cosa si dice, e cosa resta scritto nel diario di questo PC per capire perche un gioco manca.
        internal static string Note(ICollection<Game> l)
        {
            string[] out_; lock (Skipped) out_ = Skipped.Where(x => !x.EndsWith(")") && !x.EndsWith("scheda incompleta")).Select(x => x.Substring(x.IndexOf(": ", StringComparison.Ordinal) + 2)).Select(x => x.Substring(0, Math.Max(0, x.LastIndexOf(", ", StringComparison.Ordinal)))).Where(x => x.Length > 0).Distinct().ToArray();
            return "Ho ricontrollato: " + (l.Count == 1 ? "un gioco installato." : l.Count + " giochi installati.") + (out_.Length > 0 ? " Segnati dai negozi ma non installati: " + string.Join(", ", out_.Take(4).ToArray()) + (out_.Length > 4 ? " e altri " + (out_.Length - 4) : "") + "." : "") + (l.Any(g => g.Source == "Steam") ? "" : SteamHomes().Count == 0 ? " Steam qui non lo trovo." : " Steam c'è, ma non vedo suoi giochi installati.") + " Se ne manca uno, premi Aggiungi.";
        }
        internal static IEnumerable<string> Diary(ICollection<Game> l)
        {
            yield return "Giochi trovati: " + string.Join(", ", l.GroupBy(g => g.Source).Select(g => g.Key + " " + g.Count()).ToArray()) + ". Steam: " + SteamHomes().Count + " posti, " + SteamLibraries().Count + " cartelle di giochi"; string[] s; lock (Skipped) s = Skipped.ToArray(); foreach (var x in s) yield return "Non in elenco, " + x;
        }
        // Cambia quando si installa o si toglie qualcosa: solo date e nomi, costa pochi millesimi.
        internal static string Stamp()
        {
            var b = new StringBuilder(); Action<Func<string>> add = f => { try { b.Append(f()).Append('|'); } catch (Exception) { b.Append("?|"); } };
            var libs = SteamLibraries(); foreach (var x in libs) add(() => string.Join(",", new DirectoryInfo(Path.Combine(x, "steamapps")).GetFiles("appmanifest_*.acf").Select(f => f.Name + f.LastWriteTimeUtc.Ticks).ToArray())); foreach (var x in libs) add(() => Directory.GetLastWriteTimeUtc(Path.Combine(x, @"steamapps\common")).Ticks.ToString());
            foreach (var x in XboxHomes().Concat(new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\Versions") }).Concat(Drives().SelectMany(d => new[] { Path.Combine(d, @"Program Files\Epic Games"), Path.Combine(d, "Epic Games") }))) add(() => Directory.Exists(x) ? Directory.GetLastWriteTimeUtc(x).Ticks.ToString() : "-");
            foreach (var k in new[] { @"\Ubisoft\Launcher\Installs", @"\GOG.com\Games", @"\Rockstar Games", Removal }) add(() => string.Join(",", Keys(Wow + k))); add(() => string.Join(",", Keys(Plain + Removal))); add(() => FiveM.Installed.ToString()); return b.ToString();
        }
    }
}
