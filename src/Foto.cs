using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OkCapoApp
{
    // Le immagini che il programma di Epic ha gia sul disco. Si aprono solo questi due elenchi e le immagini: mai le cartelle dell'account.
    internal static class Epico
    {
        internal static string Home; // le prove ci mettono una cartella finta
        class Card { public string Title = "", Tall, TallAt, Wide, WideAt; }
        static readonly object gate = new object(); static string installsMark, cardsMark; static List<string[]> installs = new List<string[]>(); static Dictionary<string, Card> cards = new Dictionary<string, Card>();
        static string Root()
        {
            if (Home != null) return Home; string p = ""; try { p = Shops.Tidy(Convert.ToString(Reg.Get("HKCU", @"Software\Epic Games\EpicGamesLauncher", "AppDataPath"), CultureInfo.InvariantCulture)); } catch (Exception) { }
            return p.Length > 3 && Path.IsPathRooted(p) && Directory.Exists(p) ? p : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "com.epicgames.eglv2");
        }
        static string Mark(string f) { var i = new FileInfo(f); return i.Exists && i.Length < 24L << 20 ? f + "|" + i.Length + "|" + i.LastWriteTimeUtc.Ticks : null; }
        static Dictionary<string, object> Json(string t) { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(t) as Dictionary<string, object>; }
        internal static string Say(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }
        // Cartella, numero nel catalogo, nome per avviarlo. Nel file ogni riga e un aggiornamento: di ogni gioco conta l'ultima.
        static List<string[]> Installs()
        {
            lock (gate)
            {
                var f = Path.Combine(Root(), "installations.jsonl"); string m = null; try { m = Mark(f); } catch (Exception) { } if (m == null) return new List<string[]>(); if (m == installsMark) return installs; var last = new Dictionary<string, Dictionary<string, object>>();
                foreach (var row in Shops.Shared(f).Split('\n')) { if (row.Trim().Length < 2) continue; try { var j = Json(row); string id = Say(j, "installationId"); if (id.Length > 0) last[id] = j; } catch (Exception) { } } // una riga a meta non rovina le altre
                installs = last.Values.Where(j => Say(j, "deleted") != "True" && Say(j, "complete") == "True" && Say(j, "namespace") != "ue" && Say(j, "dir").Length > 3).Select(j => new[] { Shops.Tidy(Say(j, "dir")), Say(j, "itemId"), Say(j, "artifactId") }).Where(x => Directory.Exists(x[0])).ToList(); installsMark = m; return installs;
            }
        }
        static Dictionary<string, Card> Cards()
        {
            lock (gate)
            {
                var f = Path.Combine(Root(), @"cache\prod\catalog-cache.json"); string m = null; try { m = Mark(f); } catch (Exception) { } if (m == null) return new Dictionary<string, Card>(); if (m == cardsMark) return cards; var l = new Dictionary<string, Card>(); object o; var all = Json(Shops.Shared(f)); var items = all != null && all.TryGetValue("items", out o) ? o as Dictionary<string, object> : null;
                if (items != null) foreach (var x in items)
                    {
                        var box = x.Value as Dictionary<string, object>; var it = box != null && box.TryGetValue("item", out o) ? o as Dictionary<string, object> : null; if (it == null) continue; var c = new Card { Title = Say(it, "title") }; var pics = it.TryGetValue("keyImages", out o) ? o as object[] : null;
                        if (pics != null) foreach (var p in pics.OfType<Dictionary<string, object>>()) { string kind = Say(p, "type"), md5 = Say(p, "md5"), url = Say(p, "url"); if (kind == "DieselGameBoxTall") { c.Tall = md5; c.TallAt = url; } else if (kind == "DieselGameBox") { c.Wide = Foto.Sha(url); c.WideAt = url; } } l[x.Key] = c;
                    }
                cards = l; cardsMark = m; return cards;
            }
        }
        static string[] Of(Game g) { string f = Shops.Tidy(g.Folder ?? ""); return f.Length == 0 ? null : Installs().FirstOrDefault(x => string.Equals(x[0], f, StringComparison.OrdinalIgnoreCase)); }
        static Card CardOf(Game g) { try { var i = Of(g); Card c; return i != null && Cards().TryGetValue(i[1], out c) ? c : null; } catch (Exception) { return null; } }
        // Il nome con cui Epic avvia il gioco. null = si resta come prima.
        internal static string App(string folder) { try { var i = Of(new Game { Folder = folder }); return i != null && Regex.IsMatch(i[2], @"^[\w\-]{1,80}$") ? i[2] : null; } catch (Exception) { return null; } }
        internal static string Title(Game g) { var c = CardOf(g); return c == null ? "" : c.Title; }
        // Gli indirizzi ufficiali delle due immagini, scritti nel catalogo che Epic ha gia su questo PC.
        internal static string[] Links(Game g) { var c = CardOf(g); return new[] { c == null ? null : c.TallAt, c == null ? null : c.WideAt }; }
        internal static void Into(Spots p, Game g)
        {
            var c = CardOf(g); if (c == null) return; string root = Path.Combine(Root(), "images"); if (Regex.IsMatch(c.Tall ?? "", "^[0-9a-fA-F]{32}$")) p.Cover.Add(Path.Combine(root, c.Tall + ".jpg")); if (c.Wide != null) p.Wide.Add(Path.Combine(root, "heroes", c.Wide + ".jpg"));
        }
    }

    // Le copertine che Battle.net tiene nella sua cartella provvisoria. La cartella Account non si apre mai.
    internal static class Bnet
    {
        internal static string Home; static Dictionary<string, string> known; static string knownFor; static readonly object gate = new object();
        static string Root { get { return Home ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Battle.net\Cache"); } }
        internal static void Into(Spots p, string uid) { string f; lock (gate) { if (known == null || knownFor != Root) { known = Read(); knownFor = Root; } if (known.TryGetValue(uid, out f)) p.Cover.Add(f); } }
        static string Pic(string hash) { if (!Regex.IsMatch(hash ?? "", "^[0-9a-f]{32}$")) return null; var f = Path.Combine(Root, hash.Substring(0, 2), hash.Substring(2, 2), hash); return File.Exists(f) ? f : null; }
        // Ogni gioco ha la sua scheda: i nomi con cui si installa e la copertina. Vale la scheda piu recente che ha davvero l'immagine sul disco.
        static Dictionary<string, string> Read()
        {
            var l = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var clock = Stopwatch.StartNew(); if (!Directory.Exists(Root)) return l;
            foreach (var f in new DirectoryInfo(Root).GetDirectories().Where(d => d.Name.Length == 2).SelectMany(d => d.GetDirectories()).SelectMany(d => d.GetFiles()).Where(f => f.Length > 100 && f.Length < 200 << 10).OrderByDescending(f => f.LastWriteTimeUtc).Take(4000))
            {
                if (clock.ElapsedMilliseconds > 4000) break;
                try
                {
                    using (var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64)) if (s.ReadByte() != '{') continue; var t = Shops.Shared(f.FullName); if (t.IndexOf("\"installs\"", StringComparison.Ordinal) < 0) continue;
                    var j = new JavaScriptSerializer { MaxJsonLength = 1 << 20 }.DeserializeObject(t) as Dictionary<string, object>; var ids = Foto.At(j, "installs") as Dictionary<string, object>; var all = Foto.At(j, "products") as object[]; if (ids == null || all == null) continue; var pics = new List<KeyValuePair<bool, string>>();
                    foreach (var x in all) { string art = Foto.At(x, "base", "key_art") as string, file = art == null ? null : Pic(Foto.At(j, "files", "itIT", art, "hash") as string) ?? Pic(Foto.At(j, "files", "default", art, "hash") as string); if (file != null) pics.Add(new KeyValuePair<bool, string>((Foto.At(x, "base", "name") as string ?? "").IndexOf("CLASSIC", StringComparison.OrdinalIgnoreCase) >= 0, file)); } // World of Warcraft e quello classico stanno nella stessa scheda
                    foreach (var id in ids.Keys) { if (l.ContainsKey(id) || pics.Count == 0) continue; bool old = id.IndexOf("classic", StringComparison.OrdinalIgnoreCase) >= 0; var y = pics.Where(q => q.Key == old).ToList(); l[id] = (y.Count > 0 ? y : pics)[0].Value; }
                }
                catch (Exception) { } // una scheda rovinata non ferma le altre
            }
            return l;
        }
    }

    // Le foto dei giochi che su questo PC non ci sono. Ordine: quella scelta dalla persona, quelle gia sul PC, quella gia scaricata, il negozio ufficiale, l'icona.
    // Si chiede solo a sei indirizzi scritti qui, una foto alla volta, mai con un gioco aperto e mai prima che la persona l'abbia saputo.
    internal static class Foto
    {
        internal const string Says = "Metto le foto ai tuoi giochi. Prima uso quelle già sul PC; se una manca la prendo dal negozio ufficiale. Puoi spegnerlo quando vuoi.";
        internal static readonly string[] Sites = { "shared.fastly.steamstatic.com", "cdn1.epicgames.com", "displaycatalog.mp.microsoft.com", "store-images.s-microsoft.com", "api.gog.com", "images.gog-statics.com" };
        internal static readonly string[][] Stores = { new[] { "steam", "Steam" }, new[] { "epic", "Epic" }, new[] { "microsoft", "Microsoft" }, new[] { "gog", "GOG" } };
        const int Big = 4 << 20, Small = 1 << 20, Whole = 30000; internal static int Wait = 8000; internal static long Cap = 60L << 20; const int Again = 7; // giorni prima di richiedere una foto che non c'era

        // ---- la scelta della persona. "" = non l'ha ancora vista: non parte nessuna richiesta. "vista" = l'ha vista e non ha risposto: si comincia dall'apertura dopo.
        static bool fresh;
        internal static string Wish { get { return Store.Pref("foto", ""); } set { Store.SetPref("foto", value); } }
        internal static bool On { get { string w = Wish; return w == "si" || w == "vista" && !fresh; } }
        internal static bool Ask { get { string w = Wish; return w == "" || w == "vista" && fresh; } }
        internal static bool Lit { get { string w = Wish; return w == "si" || w == "vista"; } } // come si vede l'interruttore in Impostazioni
        internal static void Seen() { if (Wish == "") { fresh = true; Wish = "vista"; } }
#if PROVA
        internal static void Reopen() { fresh = false; Anew(); }
#endif
        internal static bool From(string store) { return Store.Pref("foto-da|" + store, "") != "no"; }
        internal static void From(string store, bool on) { Store.SetPref("foto-da|" + store, on ? "" : "no"); if (on) Retry(); }
        // Riacceso qualcosa: le foto che non c'erano si richiedono subito, senza aspettare i sette giorni.
        internal static void Retry() { Anew(); foreach (var f in Files(false)) if (f.Name.IndexOf("-no.txt", StringComparison.Ordinal) > 0) try { f.Delete(); } catch (Exception) { } }

        // ---- le foto sul disco. Il nome del file e una sigla: non dice che gioco e.
        internal static string Dir { get { return Path.Combine(Store.Dir, "foto"); } }
        internal static string Sha(string s) { using (var h = SHA1.Create()) return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(s ?? "")).Select(b => b.ToString("x2")).ToArray()); }
        internal static string Kept(string id, bool wide) { return Path.Combine(Dir, Sha(id) + (wide ? "-l.jpg" : "-c.jpg")); }
        internal static string Mine(string id, bool wide) { return Path.Combine(Dir, Sha(id) + (wide ? "-mia-l.jpg" : "-mia-c.jpg")); }
        static string Tried(string id) { return Path.Combine(Dir, Sha(id) + "-no.txt"); }
        internal static bool IconOnly(string id) { return Store.Pref("foto-icona|" + id, "") == "si"; }
        internal static bool Changed(string id) { return IconOnly(id) || File.Exists(Mine(id, false)); }
        static readonly Regex Got = new Regex(@"^[0-9a-f]{40}-(c\.jpg|l\.jpg|no\.txt)(\.nuovo)?$");
        static FileInfo[] Files(bool all) { try { return Directory.Exists(Dir) ? new DirectoryInfo(Dir).GetFiles().Where(f => all || Got.IsMatch(f.Name)).ToArray() : new FileInfo[0]; } catch (Exception) { return new FileInfo[0]; } }
        internal static long Weight { get { return Files(false).Sum(f => f.Length); } }
        internal static int Count { get { return Files(false).Count(f => f.Name.EndsWith(".jpg")); } }
        // Solo quelle scaricate da OkCapo: le foto scelte dalla persona restano.
        internal static int Clear() { int n = 0; foreach (var f in Files(false)) try { bool pic = f.Name.EndsWith(".jpg"); f.Delete(); if (pic) n++; } catch (IOException) { } catch (UnauthorizedAccessException) { } Anew(); return n; }
        // I giochi Riot non si cercano da nessuna parte, neanche se arrivano da un altro negozio o li ha aggiunti la persona.
        internal static bool Riot(Game g) { return g == null || g.IsRiot || Regex.IsMatch(Regex.Replace(g.Title ?? "", @"[\s™®©:]", ""), "^(VALORANT|LeagueofLegends|TeamfightTactics|LegendsofRuneterra|2XKO)", RegexOptions.IgnoreCase) || Regex.IsMatch((g.Folder ?? "") + "|" + (g.Launch ?? ""), @"\\Riot (Games|Client)(\\|\||$)", RegexOptions.IgnoreCase); }
        static bool Skips(Game g) { return Riot(g) || g.Id == "fivem" || g.Id.StartsWith("minecraft") || IconOnly(g.Id); }
        internal static void Into(Spots p, string id) { p.Cover.Add(Kept(id, false)); p.Wide.Add(Kept(id, true)); }
        internal static int Missing(Game g) { if (Skips(g)) return 0; int m = Art.Missing(g); return File.Exists(Mine(g.Id, false)) ? m & ~1 : m; } // 1 = la copertina, 2 = quella larga

        // ---- i giochi che su Steam ci sono, anche se qui arrivano da un altro negozio. Vale solo il nome identico: mai "somiglia a".
        static readonly string[] Table =
        {
            "252950 rocket league", "1097150 fall guys|fall guys: ultimate knockout", "381210 dead by daylight", "2399830 ark: survival ascended|ark survival ascended", "526870 satisfactory", "1285190 borderlands 4", "870780 control|control ultimate edition", "945360 among us", "291550 brawlhalla", "2437170 smite 2", "2767030 marvel rivals", "2073850 the finals", "3513350 wuthering waves", "3564740 where winds meet", "2507950 delta force", "2139460 once human", "3551340 football manager 26", "3472040 nba 2k26", "990080 hogwarts legacy", "1091500 cyberpunk 2077", "292030 the witcher 3: wild hunt|the witcher 3", "1808500 arc raiders", "1085660 destiny 2", "230410 warframe", "1407200 world of tanks", "236390 war thunder",
            "271590 grand theft auto v|grand theft auto v legacy", "3240220 grand theft auto v enhanced", "1174180 red dead redemption 2", "1404210 red dead online",
            "1172470 apex legends", "2807960 battlefield 6", "3028330 battlefield redsec|redsec", "1517290 battlefield 2042", "1238810 battlefield v", "1238840 battlefield 1", "1238860 battlefield 4", "3405690 ea sports fc 26|fc 26", "2669320 ea sports fc 25|fc 25", "2195250 ea sports fc 24|fc 24", "1222670 the sims 4", "3354750 skate.", "1237970 titanfall 2", "1426210 it takes two", "2001120 split fiction", "1774580 star wars jedi: survivor", "1237950 star wars battlefront ii", "1846380 need for speed unbound", "1222680 need for speed heat",
            "359550 tom clancy's rainbow six siege|tom clancy's rainbow six siege x|rainbow six siege", "2221490 tom clancy's the division 2|the division 2", "2698940 the crew motorfest", "304390 for honor", "2225070 trackmania", "2369390 far cry 6", "2208920 assassin's creed valhalla", "812140 assassin's creed odyssey", "3035570 assassin's creed mirage", "3159330 assassin's creed shadows", "2840770 avatar: frontiers of pandora", "2853730 skull and bones",
            "1938090 call of duty|call of duty: warzone|call of duty hq", "2357570 overwatch|overwatch 2", "2344520 diablo iv", "2536520 diablo ii: resurrected|diablo ii resurrected", "4435490 call of duty: modern warfare 4",
            "1551360 forza horizon 5", "2483190 forza horizon 6", "1172620 sea of thieves", "1240440 halo infinite", "1623730 palworld", "1672970 minecraft dungeons", "578080 pubg: battlegrounds|playerunknown's battlegrounds", "252490 rust", "1086940 baldur's gate 3", "1665460 efootball"
        };
        // I giochi piu nuovi hanno un indirizzo loro: copertina e immagine larga.
        static readonly string[] Newer =
        {
            "3513350 7e9a8e28de4ee160563b127ad5aa794a81b5d408/library_capsule_2x.jpg 9347fb4ac15d97524fec465b4d550a3078e14471/library_hero.jpg", "3551340 834e08ae1ca124e7c439f933ff2bf73e612664aa/library_capsule_2x.jpg beff6e0339dd85cad29b97ba4bded5b5966aaf5d/library_hero.jpg", "3472040 bebd889b3d90330de84453f42c4dfd525a9ea06f/library_600x900_2x.jpg 70b51b8393d7c948891d09471b2ce6e68b7b374e/library_hero.jpg",
            "3028330 edd8b509bf6a4570064b05f1b7f199a0f2de6adb/library_capsule_2x.jpg d59996207c76518e8abf51ca06a9317fbbdecce6/library_hero.jpg", "3405690 3e62e7456809a5cf182104711ed7465762d3b5fb/library_capsule_2x.jpg d32943b4fdbf90b6541c3fbfe2b7cda9c33e8e6e/library_hero.jpg", "3354750 8dd654efd195e289b91d1d3afe1cbb24123fe6b5/library_capsule_2x.jpg ff42e64f8beaf975b7f33323ee6c48d664c3e9c5/library_hero.jpg",
            "4435490 c71bc2cb60e440d1a0d2435d0c06c4d4a4050edf/library_capsule_2x.jpg 4138eadd1bb476b0499f6ee7690aba461fdf179c/library_hero.jpg", "2536520 e36657ec80e83a1265b0cb3073e3cb6246443314/library_capsule_2x.jpg a06b367f20fae83aa5d7d533dae5ee9385dde866/library_hero.jpg", "2483190 711e39803402def82a90e1f31578c64744f952f3/library_capsule_2x.jpg 3eeb9970d8a8b6634d114b43e0edba78a7ee1eb6/library_hero.jpg"
        };
        static readonly Dictionary<string, string> numbers = Table.SelectMany(x => { int at = x.IndexOf(' '); return x.Substring(at + 1).Split('|').Select(n => new[] { n, x.Substring(0, at) }); }).ToDictionary(x => x[0], x => x[1]);
        internal static IEnumerable<string> Known { get { return numbers.Values.Distinct(); } }
        internal static string Plain(string t) { return Regex.Replace(Regex.Replace(t ?? "", "[™®©\u2122]", "").Replace('\u2019', '\''), @"\s+", " ").Trim().ToLowerInvariant(); }
        // Il numero di Steam di un gioco. null = non si sa, e non si tira a indovinare.
        internal static string Number(Game g)
        {
            if (g == null || Skips(g) || g.Id == "roblox") return null; if (g.Id.StartsWith("steam:")) { string s = g.Id.Substring(6); return Regex.IsMatch(s, @"^\d{1,12}$") ? s : null; } if (g.Id == "ubisoft:635") return "359550";
            string n; if (g.Id.StartsWith("epic:") && numbers.TryGetValue(Plain(Epico.Title(g)), out n)) return n; return numbers.TryGetValue(Plain(g.Title), out n) ? n : null;
        }

        // ---- a chi si chiede, in ordine
        internal class Source { internal string Store, Ask; internal readonly List<string> Cover = new List<string>(), Wide = new List<string>(); internal Action<Source, object> Read; }
        internal static List<Source> Where(Game g)
        {
            var l = new List<Source>(); if (Skips(g)) return l;
            Source late = null; if (g.Id.StartsWith("epic:")) { var u = Epico.Links(g); if (!string.IsNullOrEmpty(u[0])) { var s = new Source { Store = "epic" }; s.Cover.AddRange(Sized(u[0], "480&h=640")); l.Add(s); } if (!string.IsNullOrEmpty(u[1])) { late = new Source { Store = "epic" }; late.Wide.AddRange(Sized(u[1], "1600&h=900")); } } // la larga di Epic ha il nome scritto sopra: prima quella di Steam, che non ce l'ha
            string ask = null; const string shop = "https://displaycatalog.mp.microsoft.com/v7.0/products", tail = "&market=IT&languages=it-it";
            if (g.Id == "roblox") ask = shop + "?bigIds=9NBLGGGZM6WM" + tail; else if (g.Id.StartsWith("xbox:") && Regex.IsMatch(g.Family ?? "", @"^[A-Za-z0-9\.\-]{3,60}_[0-9a-z]{13}$")) ask = shop + "/lookup?alternateId=PackageFamilyName&Value=" + g.Family + tail + "&fieldsTemplate=browse";
            if (ask != null) l.Add(new Source { Store = "microsoft", Ask = ask, Read = Microsoft }); var gog = Regex.Match(g.Id, @"^gog:(\d{1,12})$"); if (gog.Success) l.Add(new Source { Store = "gog", Ask = "https://api.gog.com/v2/games/" + gog.Groups[1].Value + "?locale=it-IT", Read = Gog });
            string n = Number(g); if (n != null) { string at = "https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/" + n + "/"; var s = new Source { Store = "steam" }; var own = Newer.FirstOrDefault(x => x.StartsWith(n + " ")); if (own != null) { var p = own.Split(' '); s.Cover.Add(at + p[1]); s.Wide.Add(at + p[2]); } else { s.Cover.Add(at + "library_600x900_2x.jpg"); s.Cover.Add(at + "library_600x900.jpg"); s.Wide.Add(at + "library_hero.jpg"); } l.Add(s); } // per qualche gioco esiste solo la copertina piccola
            if (late != null) l.Add(late); return l;
        }
        // Epic la manda gia della misura giusta: pesa dieci volte meno. Se non lo fa, si chiede quella intera.
        static string[] Sized(string url, string w) { return url.IndexOf('?') >= 0 ? new[] { url } : new[] { url + "?w=" + w + "&resize=1&quality=medium", url }; }
        internal static object At(object o, params object[] way)
        {
            foreach (var w in way) { var d = o as Dictionary<string, object>; var a = o as object[]; if (w is string && d != null) { if (!d.TryGetValue((string)w, out o)) return null; } else if (w is int && a != null && (int)w < a.Length) o = a[(int)w]; else return null; } return o;
        }
        static void Microsoft(Source s, object j)
        {
            var one = At(j, "Products", 0) ?? At(j, "Product"); var pics = At(one, "LocalizedProperties", 0, "Images") as object[]; if (pics == null) return; Func<string, string> of = kind => { var p = pics.FirstOrDefault(x => string.Equals(At(x, "ImagePurpose") as string, kind, StringComparison.OrdinalIgnoreCase)); var u = p == null ? null : At(p, "Uri") as string; return string.IsNullOrEmpty(u) ? null : u.StartsWith("//") ? "https:" + u : u; };
            string c = of("Poster"), w = of("SuperHeroArt"); if (c != null) s.Cover.Add(c + "?w=600&h=900&q=80&format=jpg"); if (w != null) s.Wide.Add(w + "?w=1600&format=jpg");
        }
        static void Gog(Source s, object j) { string c = At(j, "_links", "boxArtImage", "href") as string, w = At(j, "_links", "galaxyBackgroundImage", "href") as string; if (!string.IsNullOrEmpty(c)) s.Cover.Add(c); if (!string.IsNullOrEmpty(w)) s.Wide.Add(w); }

        // ---- la richiesta: cifrata, solo ai siti qui sopra, senza biscotti, senza seguire rimandi e senza dire chi chiede
        internal class Reply { internal byte[] Body; internal string Why = ""; internal bool Dead; } // Dead = internet non risponde: ci si ferma qui
        internal static bool Allowed(Uri u) { return u.Scheme == "https" && u.Port == 443 && u.UserInfo.Length == 0 && Array.IndexOf(Sites, u.Host) >= 0; }
        internal static bool Picture(byte[] b) { return b != null && b.Length >= 4 && (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF || b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47); }
#if PROVA
        internal static Func<Uri, Uri> Toward = u => null; internal static readonly List<string> Asked = new List<string>(); // le prove non vanno su internet: rispondono da questo PC
#endif
        internal static Reply Take(string url, bool picture)
        {
            var r = new Reply(); Uri u; if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out u) || !Allowed(u)) { r.Why = "indirizzo non ammesso"; return r; } int most = picture ? Big : Small; HttpWebRequest q = null;
#if PROVA
            lock (Asked) Asked.Add(u.AbsoluteUri); u = Toward(u); if (u == null) { r.Dead = true; r.Why = "prova senza internet"; return r; }
#endif
            try
            {
                var clock = Stopwatch.StartNew(); ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; q = (HttpWebRequest)WebRequest.Create(u); q.Timeout = q.ReadWriteTimeout = Wait; q.AllowAutoRedirect = false; q.KeepAlive = false; q.Accept = picture ? "image/jpeg, image/png" : "application/json";
                using (var a = (HttpWebResponse)q.GetResponse())
                {
                    if (a.StatusCode != HttpStatusCode.OK) { r.Why = "risposta " + (int)a.StatusCode; return r; } if (a.ContentLength > most) { r.Why = "troppo grande"; q.Abort(); return r; }
                    using (var s = a.GetResponseStream()) using (var m = new MemoryStream())
                    {
                        var b = new byte[16384]; int n; bool looked = !picture;
                        while ((n = s.Read(b, 0, b.Length)) > 0)
                        {
                            m.Write(b, 0, n); string no = m.Length > most ? "troppo grande" : clock.ElapsedMilliseconds > Whole ? "troppo lenta" : null; if (!looked && m.Length >= 4) { looked = true; if (!Picture(m.GetBuffer())) no = "non è una foto"; } if (no != null) { r.Why = no; q.Abort(); return r; }
                        }
                        if (!looked) { r.Why = "non è una foto"; return r; } if (a.ContentLength >= 0 && a.ContentLength != m.Length) { r.Why = "arrivata a metà"; return r; } r.Body = m.ToArray(); return r;
                    }
                }
            }
            catch (WebException e) { var a = e.Response as HttpWebResponse; if (a != null) { r.Why = "risposta " + (int)a.StatusCode; a.Close(); } else { r.Why = "non risponde"; r.Dead = true; } }
            catch (IOException) { r.Why = "interrotta"; r.Dead = true; } catch (ProtocolViolationException) { r.Why = "risposta strana"; } catch (InvalidOperationException) { r.Why = "risposta strana"; } return r;
        }

        // ---- il lavoro in sottofondo: un gioco alla volta
        static readonly object gate = new object(); static bool busy; internal static bool Busy { get { return busy; } }
        // Quello che non e andato si ricorda per tre ore: un negozio che non risponde (c'e chi lo blocca apposta) non ferma gli altri, un gioco non si richiede ogni volta che si apre la pagina, e a disco pieno non si scarica per niente.
        static readonly Dictionary<string, DateTime> held = new Dictionary<string, DateTime>(); static readonly HashSet<string> whole = new HashSet<string>(); // whole = giochi che hanno gia tutte e due le foto: non si riaprono i file ogni volta
        static void Hold(string what) { lock (held) held[what] = DateTime.UtcNow; }
        static bool Held(string what) { DateTime t; lock (held) if (!held.TryGetValue(what, out t)) return false; var d = DateTime.UtcNow - t; return d >= TimeSpan.Zero && d < TimeSpan.FromHours(3); }
        static void Anew() { lock (held) { held.Clear(); whole.Clear(); } }
        static void Anew(string id) { lock (held) { held.Remove("gioco|" + id); held.Remove("disco"); whole.Remove(id); } }
        internal static Func<bool> Playing = () => Turbo.Mine || FullLine.Gaming(), Metered = FullLine.Metered, Linked = () => { try { return NetworkInterface.GetIsNetworkAvailable(); } catch (Exception) { return true; } };
        static bool Free(Func<bool> stop) { return On && !(stop != null && stop()) && !Playing() && !Metered(); }
        static bool Lately(string id) { try { var f = new FileInfo(Tried(id)); if (!f.Exists) return false; var d = DateTime.UtcNow - f.LastWriteTimeUtc; return d >= TimeSpan.Zero && d < TimeSpan.FromDays(Again); } catch (Exception) { return true; } }
        // got = e arrivata una foto per quel gioco. Un negozio che non risponde si riprova dopo tre ore; una foto che non c'e, dopo sette giorni.
        internal static void Look(IEnumerable<Game> games, Func<bool> stop, Action<string> got)
        {
            if (!On) return; lock (gate) { if (busy) return; busy = true; } var tale = new Tale();
            try
            {
                var all = games.ToList(); foreach (var g in all)
                {
                    if (!On || stop != null && stop() || Held("disco")) return; if (Skips(g) || Lately(g.Id) || Held("gioco|" + g.Id)) continue; lock (held) if (whole.Contains(g.Id)) continue;
                    var asks = Where(g).Where(s => From(s.Store)).ToList(); var from = asks.Where(s => !Held("negozio|" + s.Store)).ToList(); if (from.Count == 0) continue; int need = Missing(g); if (need == 0) { lock (held) whole.Add(g.Id); continue; }
                    if (!Linked() || !Free(stop)) return; if (One(g, need, from, from.Count == asks.Count, stop, all, tale) && got != null) got(g.Id);
                }
            }
            finally { lock (gate) busy = false; string t = tale.Text; if (t != null) Store.Log(t); }
        }
        // every = hanno risposto tutti: solo allora si puo dire che la foto non c'e e aspettare sette giorni.
        static bool One(Game g, int need, List<Source> from, bool every, Func<bool> stop, List<Game> all, Tale tale)
        {
            bool any = false; foreach (var s in from)
            {
                if (need == 0) break; bool mute = false;
                if (s.Ask != null)
                {
                    if (!Free(stop)) return any; var t = Take(s.Ask, false); if (t.Dead) { every = false; Hold("negozio|" + s.Store); tale.Mute.Add(s.Store); continue; } if (t.Body == null) continue;
                    try { s.Read(s, new JavaScriptSerializer { MaxJsonLength = 2 << 20 }.DeserializeObject(Encoding.UTF8.GetString(t.Body))); } catch (Exception) { continue; } // una risposta che non si capisce vale come "non ce l'ho"
                }
                foreach (int kind in new[] { 1, 2 }) if ((need & kind) != 0 && !mute) foreach (var url in (kind == 1 ? s.Cover : s.Wide).Take(2))
                        {
                            if (!Free(stop)) return any; var t = Take(url, true); if (t.Dead) { every = false; mute = true; Hold("negozio|" + s.Store); tale.Mute.Add(s.Store); break; } if (t.Body == null) continue;
                            string why = Keep(g.Id, kind == 2, t.Body, all); if (why == null) { need &= ~kind; any = true; tale.Took++; break; } if (why == Full || why == Stuck) { Hold("disco"); tale.Stop = why; return any; }
                        }
            }
            if (need == 0) return any; if (every) { tale.Lost += (need & 1) + (need >> 1); try { Store.WriteSafely(Tried(g.Id), new byte[0]); return any; } catch (Exception) { } } Hold("gioco|" + g.Id); return any;
        }
        // Nel diario una riga sola per ogni giro, in parole normali: mai il gioco e mai l'indirizzo.
        internal class Tale
        {
            internal int Took, Lost; internal string Stop; internal readonly HashSet<string> Mute = new HashSet<string>();
            internal string Text
            {
                get
                {
                    var l = new List<string>(); if (Took > 0) l.Add(Took == 1 ? "una presa" : Took + " prese"); if (Lost > 0) l.Add(Lost == 1 ? "una non trovata nei negozi" : Lost + " non trovate nei negozi"); foreach (var x in Stores) if (Mute.Contains(x[0])) l.Add(x[1] + " non risponde, ci riprovo più tardi"); if (Stop != null) l.Add(Stop); return l.Count == 0 ? null : "Foto dei giochi: " + string.Join("; ", l.ToArray());
                }
            }
        }
        internal const string Full = "lo spazio di 60 MB è finito", Stuck = "non riesco a salvarle, il disco è pieno o la cartella è bloccata";
        // Si risalva piccola: 330 per la copertina, 1600 per quella larga. null = fatto.
        internal static string Keep(string id, bool wide, byte[] data, IEnumerable<Game> all)
        {
            BitmapSource b; try { b = Art.Decode(data, wide ? 1600 : 330, 8192); } catch (Exception) { return "foto che non si apre"; } if (wide ? b.PixelWidth < b.PixelHeight * 1.2 || b.PixelWidth < 600 : b.PixelHeight < b.PixelWidth * 1.15 || b.PixelWidth < 150) return "foto della misura sbagliata"; var jpg = Jpg(b);
            try { if (!Room(jpg.Length, all)) return Full; Store.WriteSafely(Kept(id, wide), jpg); return null; } catch (IOException) { return Stuck; } catch (UnauthorizedAccessException) { return Stuck; }
        }
        static byte[] Jpg(BitmapSource b) { var e = new JpegBitmapEncoder { QualityLevel = 88 }; e.Frames.Add(BitmapFrame.Create(b)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } }
        // In tutto al massimo 60 MB. Se non bastano si tolgono le foto dei giochi che non ci sono piu; se non basta ancora, ci si ferma.
        static bool Room(long more, IEnumerable<Game> all)
        {
            long t = Files(true).Sum(f => f.Length) + more; if (t <= Cap) return true; var here = new HashSet<string>((all ?? new Game[0]).Select(g => Sha(g.Id)));
            foreach (var f in Files(false).OrderBy(f => f.LastWriteTimeUtc)) { if (t <= Cap) break; if (here.Contains(f.Name.Substring(0, 40))) continue; long n = f.Length; try { f.Delete(); t -= n; } catch (Exception) { } } return t <= Cap;
        }

        // ---- la foto scelta dalla persona: se ne fa una copia, il suo file non si tocca
        internal class Pick { internal BitmapSource Cover, Wide; }
        internal static Pick Open(string file)
        {
            const string no = "Questo file non è una foto che riesco ad aprire. Vanno bene JPG, PNG e BMP."; byte[] all; BitmapSource b; if (!Regex.IsMatch(file ?? "", @"\.(jpe?g|png|bmp)$", RegexOptions.IgnoreCase)) throw new Friendly(no);
            try { if (new FileInfo(file).Length > 20L << 20) throw new Friendly("Questa foto pesa più di 20 MB: scegline una più piccola."); using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var m = new MemoryStream()) { s.CopyTo(m); all = m.ToArray(); } } catch (IOException) { throw new Friendly("Non riesco a leggere questa foto. Se è su un telefono o nel cloud, copiala prima sul PC."); } catch (UnauthorizedAccessException) { throw new Friendly("Windows non mi fa leggere questa foto. Copiala prima in Immagini."); }
            try { b = Art.Upright(Art.Decode(all, 2000, 16000), all); } catch (Exception) { throw new Friendly(no); } if (b.PixelWidth < 150 || b.PixelHeight < 150) throw new Friendly("Questa foto è troppo piccola: ne serve una di almeno 150 punti per lato.");
            var p = new Pick { Cover = Art.Middle(b, 104.0 / 150, 330) }; if (b.PixelWidth >= 900 && b.PixelWidth >= b.PixelHeight * 1.2) p.Wide = Art.Middle(b, Math.Max(16.0 / 9, (double)b.PixelWidth / b.PixelHeight), 1600); return p; // in piedi o piccola: dietro resta l'immagine di prima
        }
        internal static void Choose(string id, Pick p) { Store.WriteSafely(Mine(id, false), Jpg(p.Cover)); if (p.Wide != null) Store.WriteSafely(Mine(id, true), Jpg(p.Wide)); else Drop(Mine(id, true)); Icon(id, false); }
        static void Drop(string f) { if (File.Exists(f)) File.Delete(f); }
        static void Icon(string id, bool on) { if (IconOnly(id) != on) Store.SetPref("foto-icona|" + id, on ? "si" : ""); Art.Drop(id); Anew(id); }
        internal static void Auto(string id) { Drop(Mine(id, false)); Drop(Mine(id, true)); Icon(id, false); }
        internal static void JustIcon(string id) { Icon(id, true); }
    }

    // I giochi che OkCapo non conosce ancora, e i nomi delle voci di grafica che non aveva mai visto. Solo nomi: mai valori, percorsi, file o account.
    internal static class Learn
    {
        const string Words = "shadow|reflect|bloom|occlusion|fog|grass|foliage|water|texture|antialias|quality|preset|vsync|lod"; const int Most = 30;
        internal static Func<Game, string[]> Levels = g => new string[0]; // i nomi dei livelli che stanno dentro il gioco, quando si sapranno leggere
        static string[] Secret { get { return new[] { Environment.UserName, Environment.MachineName, Profile.Nick }; } }
        internal static bool New(Game g) { return !Foto.Riot(g) && g.Id != "fivem" && g.Id != "roblox" && !g.Id.StartsWith("minecraft"); }
        internal static bool Unknown(Game g) { return New(g) && Voices.For(g.Id, g.Title) == null && Recipe.For(g.Id, g.Title) == null; }
        // I nomi di grafica scritti in un file di impostazioni, meno quelli che gia si leggono.
        internal static List<string> Names(string text, ICollection<string> known, params string[] secret)
        {
            var l = new List<string>(); foreach (Match m in Regex.Matches(text ?? "", "(?m)(?:^[ \\t]*|[\\s,;{\"'<(])([A-Za-z][A-Za-z0-9_.]{2,39})(?=\"?[ \\t]*[=:]|\"[ \\t]+\"|[ \\t]+value=)"))
            {
                string n = m.Groups[1].Value; if (l.Count >= 12) break; if (Regex.IsMatch(n, @"\.(png|jpe?g|tga|dds|bmp|ini|cfg|txt|json|xml|exe|dll|pak|dat|sav)$", RegexOptions.IgnoreCase)) continue; if (!Regex.IsMatch(n, "^[A-Za-z][A-Za-z0-9_.]{2,39}$") || !Regex.IsMatch(n, Words, RegexOptions.IgnoreCase) || known.Contains(n) || l.Contains(n) || Hides(n, secret)) continue; l.Add(n);
            }
            return l;
        }
        static bool Hides(string t, string[] secret) { return secret.Any(s => !string.IsNullOrEmpty(s) && s.Length > 2 && t.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0); }
        // Antitrucchi: si guardano solo i nomi dei file, nessuno si apre.
        internal static string Cheats(string folder, int millis, int deep)
        {
            if (string.IsNullOrEmpty(folder) || folder.TrimEnd((char)92).Length <= 2 || !Directory.Exists(folder)) return "non so"; var line = new Queue<KeyValuePair<string, int>>(); line.Enqueue(new KeyValuePair<string, int>(folder, 0)); var clock = Stopwatch.StartNew(); bool whole = true; int seen = 0;
            while (line.Count > 0)
            {
                if (clock.ElapsedMilliseconds > millis || ++seen > 2500) return "non so"; var at = line.Dequeue();
                try { foreach (var f in new DirectoryInfo(at.Key).EnumerateFileSystemInfos()) { if (Shield.Riot.IsMatch(f.Name)) continue; if (Regex.IsMatch(f.Name, @"^(EasyAntiCheat|start_protected_game|BattlEye|BEService|BEClient|EAAntiCheat|AntiCheatExpert|ACE-|GameGuard|PunkBuster|pbsvc|randgrid|mhyprot|HoYoKProtect|equ8|XIGNCODE|x3\.xem|NEP2|Denuvo ?Anti)", RegexOptions.IgnoreCase)) return "sì"; if ((f.Attributes & FileAttributes.Directory) != 0 && (f.Attributes & FileAttributes.ReparsePoint) == 0 && at.Value < deep) line.Enqueue(new KeyValuePair<string, int>(f.FullName, at.Value + 1)); } } catch (Exception) { whole = false; }
            }
            return whole ? "no" : "non so";
        }
        // Di un gioco aggiunto a mano si conosce solo la cartella del programma, che puo essere anche Download o Desktop: si guarda solo li accanto, e se non c'e niente non si dice "no".
        internal static string CheatsOf(Game g) { if (g.Id.StartsWith("mio:", StringComparison.Ordinal)) return Cheats(g.Folder, 900, 0) == "sì" ? "sì" : "non so"; return Shield.BattlEye(g) ? "sì" : Cheats(g.Folder, 900, 4); }
        static string Shop(Game g, string[] secret) { return g.Id.StartsWith("mio:", StringComparison.Ordinal) ? "aggiunto a mano" : g.Id.IndexOf('\\') >= 0 || g.Id.IndexOf('/') >= 0 || Hides(g.Id, secret) ? g.Source : g.Id; } // l'Id di quelli aggiunti a mano e il percorso intero: non si scrive mai
        internal static string Line(Game g, string engine, string cheats, string[] levels, int read, List<string> never, params string[] secret)
        {
            bool open = (g.Last ?? "").Length > 0 || Store.Pref("giocato|" + g.Id, "").Length > 0; var lv = (levels ?? new string[0]).Where(x => Regex.IsMatch(x ?? "", @"^[\w \-\.]{1,30}$") && !Hides(x, secret)).Take(12).ToArray();
            return Reports.Hide(Paper.Clean(g.Title, g.Id.StartsWith("mio:", StringComparison.Ordinal), secret).Replace('|', '/') + " | " + Shop(g, secret) + " | " + (string.IsNullOrEmpty(engine) ? "motore non riconosciuto" : engine) + " | aperto " + (open ? "sì" : "no") + " | antitrucchi " + cheats + " | livelli " + (lv.Length > 0 ? string.Join(", ", lv) : "non letti") + " | voci lette " + read + (never.Count > 0 ? " | mai viste: " + string.Join(", ", never.ToArray()) : ""));
        }
        internal static string Of(Game g, bool quick)
        {
            string engine = "", cheats = "non so"; if (!quick) { try { engine = Engine.Of(g).Name; } catch (Exception) { } try { cheats = CheatsOf(g); } catch (Exception) { } } int read; var never = Never(g, out read); string[] lv = null; try { lv = Levels(g); } catch (Exception) { }
            return Line(g, engine, cheats, lv, read, never, Secret);
        }
        static List<string> Never(Game g, out int read)
        {
            var l = new List<string>(); var names = new HashSet<string>(); try { foreach (var f in GameFile.For(g.Id)) { foreach (var t in f.Tunes()) names.Add(t.Name); try { var i = new FileInfo(f.File_); if (!i.Exists || i.Length > 2 << 20) continue; foreach (var n in Names(Shops.Shared(f.File_), new HashSet<string>(f.Wants.Select(w => w.Key), StringComparer.OrdinalIgnoreCase), Secret)) if (l.Count < 12 && !l.Contains(n)) l.Add(n); } catch (IOException) { } } } catch (Exception) { }
            read = names.Count; return l;
        }
        // Nel Rapporto: prima quelli giocati da poco, al massimo trenta. Dopo sei secondi si smette di guardare nelle cartelle: il resto si scrive lo stesso.
        internal static List<string> Rows(IEnumerable<Game> games) { var clock = Stopwatch.StartNew(); var l = new List<string>(); int n; foreach (var g in games.Where(New)) { if (l.Count >= Most) break; if (Unknown(g) || Never(g, out n).Count > 0) l.Add(Of(g, clock.ElapsedMilliseconds > 6000)); } return l; }
        internal const string Said = "Ho copiato il nome del gioco e delle sue voci di grafica. Non ci sono il tuo nome, il tuo PC o le tue cartelle.";
        internal static Action<string> Clip = t => Clipboard.SetText(t);
        internal static bool Copy(string t) { try { Clip(t); return true; } catch (System.Runtime.InteropServices.ExternalException) { return false; } } // gli appunti possono essere occupati da un altro programma
    }

    public partial class MainUi
    {
        readonly Dictionary<string, ToggleButton> faces = new Dictionary<string, ToggleButton>(); // le copertine che si vedono adesso
        // La copertina piccola: la foto, e il nome solo quando la foto non ce l'ha gia.
        Grid CoverBox(Game g, Art art)
        {
            var box = new Grid { Width = 104, Height = 150 }; box.Clip = new RectangleGeometry(new Rect(0, 0, 104, 150), 5, 5); var pic = new System.Windows.Shapes.Rectangle { Fill = art.Cover == null ? B("Panel") : new ImageBrush(art.Cover) { Stretch = Stretch.UniformToFill } }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); box.Children.Add(pic); if (art.Titled) return box;
            if (art.Cover == null) box.Children.Add(new Border { Height = 4, Background = Pure(art.Tint), VerticalAlignment = VerticalAlignment.Top });
            if (art.Cover == null && art.Face != null) { var i = new Image { Source = art.Face, Width = 72, Height = 72, VerticalAlignment = VerticalAlignment.Top, Margin = Gap(0, 22, 0, 0) }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); box.Children.Add(i); }
            bool drawn = g.Id.StartsWith("minecraft") && art.Logo != null && !art.Own; if (drawn) box.Children.Add(new Image { Source = art.Logo, Width = 92, Margin = Gap(0, 12, 0, 0), VerticalAlignment = VerticalAlignment.Top }); if (drawn && g.Id == "minecraft") return box;
            var t = new TextBlock { Text = g.Id == "minecraft:prism" ? "Prism" : g.Title, FontSize = 14.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = B("Text"), MaxHeight = art.Cover == null && art.Face == null ? 96 : 42 };
            box.Children.Add(art.Cover == null ? (UIElement)new Border { Padding = Gap(8, 0, 8, art.Face != null ? 10 : 0), VerticalAlignment = art.Face != null ? VerticalAlignment.Bottom : VerticalAlignment.Center, Child = t } : new Border { Background = Pure(Color.FromArgb(200, 10, 11, 13)), Padding = Gap(6, 5, 6, 6), VerticalAlignment = VerticalAlignment.Bottom, Child = t }); return box;
        }
        // Il tasto destro sulla copertina e il pulsante sotto i giochi aprono la stessa scelta.
        ContextMenu PhotoMenu(Game g)
        {
            var m = new ContextMenu(); AutomationProperties.SetName(m, "Foto di " + g.Title); m.Items.Add(new MenuItem()); var f = new FrameworkElementFactory(typeof(Border)); f.SetValue(Border.BackgroundProperty, B("Raised")); f.SetValue(Border.BorderBrushProperty, B("Edge")); f.SetValue(Border.BorderThicknessProperty, new Thickness(1)); f.SetValue(Border.CornerRadiusProperty, new CornerRadius(5)); f.SetValue(Border.PaddingProperty, new Thickness(4)); f.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter))); m.Template = new ControlTemplate(typeof(ContextMenu)) { VisualTree = f }; return m;
        }
        void PhotoItems(ContextMenu m, Game g)
        {
            m.Items.Clear(); Action<string, bool, Func<Task>> add = (text, on, go) =>
            {
                var f = new FrameworkElementFactory(typeof(Border)); f.Name = "F"; f.SetValue(Border.BackgroundProperty, Brushes.Transparent); f.SetValue(Border.CornerRadiusProperty, new CornerRadius(3)); f.SetValue(Border.PaddingProperty, new Thickness(14, 9, 22, 10)); var c = new FrameworkElementFactory(typeof(ContentPresenter)); c.SetValue(ContentPresenter.ContentSourceProperty, "Header"); f.AppendChild(c); var t = new ControlTemplate(typeof(MenuItem)) { VisualTree = f }; var hot = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true }; hot.Setters.Add(new Setter(Border.BackgroundProperty, B("Line"), "F")); t.Triggers.Add(hot);
                var i = new MenuItem { Header = text, Template = t, FontSize = 15, FontFamily = Win.FontFamily, Foreground = B(on ? "Text" : "Muted"), IsEnabled = on, Opacity = on ? 1 : 0.6 }; AutomationProperties.SetName(i, text); i.Click += async (s, e) => { try { await go(); } catch (Exception x) { Say(Plain(x), false); } }; m.Items.Add(i);
            };
            add("Scegli una foto…", true, () => PickPhoto(g)); add("Torna a quella automatica", Foto.Changed(g.Id), async () => { await Task.Run(() => Foto.Auto(g.Id)); Reshow(g); Say("È tornata la foto automatica.", true); }); add("Usa solo l'icona", !Foto.IconOnly(g.Id), async () => { await Task.Run(() => Foto.JustIcon(g.Id)); Reshow(g); Say("Uso solo l'icona. Puoi tornare indietro quando vuoi.", true); });
        }
        async Task PickPhoto(Game g)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Scegli una foto per " + g.Title, Filter = "Foto|*.jpg;*.jpeg;*.png;*.bmp" }; if (d.ShowDialog(Win) != true) return; await UsePhoto(g, d.FileName);
        }
        // Prima si vede come verrà, poi si conferma.
        async Task UsePhoto(Game g, string file)
        {
            var p = await Task.Run(() => Foto.Open(file)); var body = new StackPanel(); body.Children.Add(T("Verrà così. Ne faccio una copia: la tua foto resta dov'è e non esce dal PC.", 14.5, "Muted", false)); var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = Gap(0, 16, 0, 4) }; body.Children.Add(row); row.Children.Add(CoverBox(g, new Art { Cover = p.Cover, Own = true }));
            if (p.Wide != null) row.Children.Add(new Border { Width = 267, Height = 150, CornerRadius = new CornerRadius(5), Margin = Gap(14, 0, 0, 0), Background = new ImageBrush(p.Wide) { Stretch = Stretch.UniformToFill } }); else { var w = T("È una foto in piedi o piccola: cambia la copertina, dietro resta l'immagine di prima.", 14, "Muted", false); w.Width = 230; w.Margin = Gap(16, 0, 0, 0); w.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(w); }
            if (!await Ask("Uso questa foto per " + g.Title + "?", body, "Usa questa", false, "Annulla")) return; await Task.Run(() => Foto.Choose(g.Id, p)); Reshow(g); Say("Foto cambiata. Per tornare indietro usa “Cambia la foto”.", true);
        }
        void Reshow(Game g) { Art.Drop(g.Id); if (shown != null && shown.Id == "gioca") Redo(); }
        // Sotto i giochi: la foto e, per quelli che OkCapo non conosce, la riga da mandare a chi fa OkCapo.
        UIElement GameTools(Game g)
        {
            var row = new WrapPanel { Margin = Gap(-12, 0, 0, 0) }; Button b = null; b = Btn("Cambia la foto di " + g.Title, "Plain", () => { var m = PhotoMenu(g); PhotoItems(m, g); m.PlacementTarget = b; m.Placement = PlacementMode.Top; m.IsOpen = true; }); row.Children.Add(b); if (!Learn.Unknown(g)) return row;
            var c = Btn("Copia per OkCapo", "Plain", async () => { string t = await Task.Run(() => Learn.Of(g, false)); bool ok = Learn.Copy(t); Say(ok ? Learn.Said : "Un altro programma sta usando gli appunti: riprova tra un momento.", ok); }); c.ToolTip = "Questo gioco non lo conosco ancora. Copio il suo nome e quello delle sue voci di grafica, così puoi mandarlo a chi fa OkCapo."; row.Children.Add(c); return row;
        }
        internal static Func<Window, bool> Ahead = w => w.IsActive;
        // Chi aveva gia OkCapo lo legge qui, una volta sola e senza domande davanti. Finche non l'ha visto non parte nessuna richiesta.
        void PhotoNote(Panel to, View w, int v)
        {
            if (!Foto.Ask || !w.Lacks) return; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(T("Foto dei giochi", 16, "Text", true)); var t = T(Foto.Says, 14, "Muted", false); t.MaxWidth = 640; t.HorizontalAlignment = HorizontalAlignment.Left; words.Children.Add(t); g.Children.Add(words); var box = new Border { Child = g, Background = B("Panel"), CornerRadius = new CornerRadius(5), Padding = Gap(18, 13, 14, 14), Margin = Gap(0, 18, 0, 8) };
            var yes = Btn("Va bene", "Solid", () => { Foto.Wish = "si"; box.Visibility = Visibility.Collapsed; Say("Metto le foto che mancano.", true); Photos(w.Order); }); var no = Btn("Spegni", "Plain", () => { Foto.Wish = "no"; box.Visibility = Visibility.Collapsed; Say("Foto da internet spente. Si riaccendono in Impostazioni.", true); }); AutomationProperties.SetName(yes, "Va bene, metti le foto dei giochi"); AutomationProperties.SetName(no, "Spegni le foto dei giochi"); var two = Side(yes, no); two.Margin = Gap(20, 0, 0, 0); two.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(two, 1); g.Children.Add(two); to.Children.Add(box); int n = 0;
            // Vista = e rimasta davanti agli occhi per quattro secondi, con la finestra in primo piano.
            var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tick.Tick += (s, e) => { if (v != visit || Foto.Wish != "") { tick.Stop(); return; } bool on = false; try { if (box.IsVisible && Ahead(Win)) { double y = box.TransformToAncestor(scroll).Transform(new Point(0, 0)).Y; on = y > -12 && y + box.ActualHeight * 0.75 <= scroll.ActualHeight; } } catch (InvalidOperationException) { } n = on ? n + 1 : 0; if (n >= 4) { tick.Stop(); try { Foto.Seen(); } catch (Exception x) { Plain(x); } } }; tick.Start(); // se non si riesce a segnarlo (disco pieno) lo si rivede la volta dopo
        }
        // Le foto che mancano, dopo che la pagina si vede gia: un gioco alla volta, e per primo quello scelto. Su un filo suo, dopo tutto il resto.
        void Photos(List<Game> games)
        {
            if (!Foto.On || Foto.Busy || games == null || games.Count == 0) return; Func<bool> stop = () => playing || ending || resting || renewing;
            var t = new Thread(() => { try { Foto.Look(games, stop, id => Win.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Arrived(id)))); } catch (Exception e) { Plain(e); } finally { var d = Dispatcher.FromThread(Thread.CurrentThread); if (d != null) d.InvokeShutdown(); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "foto dei giochi" }; t.Start();
        }
        async void Arrived(string id)
        {
            try
            {
                Art.Drop(id); if (shown == null || shown.Id != "gioca" || resting) return; bool calm = !playing && !ending && !working && asking == null && pending == 0; if (id == gameId && calm) { Redo(); return; }
                ToggleButton b; if (!faces.TryGetValue(id, out b)) return; var g = b.Tag as Game; if (g == null) return; var art = await Task.Run(() => Art.Of(g)); if (faces.TryGetValue(id, out b)) { b.Content = CoverBox(g, art); b.BorderBrush = Pure(art.Tint); }
            }
            catch (Exception e) { Plain(e); }
        }
        // Impostazioni
        void PhotoCard(Panel p)
        {
            var c = Card(p, "Foto dei giochi"); StackPanel from = null; Row(c, "Prendi le foto che mancano", "Prima uso quelle già sul PC. Se mancano le scarico dal negozio ufficiale. Per i giochi Riot non chiedo niente.", Toggle("Foto dei giochi", Foto.Lit, on => { Foto.Wish = on ? "si" : "no"; if (on) Foto.Retry(); return null; }, () => Foto.Wish == "si", on => { if (from != null) from.IsEnabled = on; return on ? "Foto accese: arrivano quando apri Gioca." : "Foto da internet spente. Quelle già scaricate restano."; }));
            from = new StackPanel { Orientation = Orientation.Horizontal, IsEnabled = Foto.Lit }; foreach (var x in Foto.Stores) { string k = x[0], name = x[1]; var t = new CheckBox { Style = S("Tick"), Content = T(name, 15, "Text", false), IsChecked = Foto.From(k), Margin = Gap(from.Children.Count > 0 ? 18 : 0, 0, 0, 0) }; AutomationProperties.SetName(t, "Foto da " + name); RoutedEventHandler set = (s, e) => { bool on = t.IsChecked == true; try { Foto.From(k, on); Say(on ? "Posso chiedere le foto a " + name + "." : "A " + name + " non chiedo più niente.", true); } catch (Exception x_) { Say(Plain(x_), false); } }; t.Checked += set; t.Unchecked += set; from.Children.Add(t); }
            Row(c, "A chi posso chiederle", "Il negozio vede quale gioco è stato chiesto e il tuo indirizzo internet, come ogni sito.", from); int n = Foto.Count; Button b = null; b = Btn("Cancella le foto scaricate", "Ghost", async () => { int v = visit; double here = scroll.VerticalOffset; int gone = await Task.Run(() => Foto.Clear()); Art.Forget(); if (v == visit) { Go("impostazioni"); Stay(here, visit); } Say(gone == 0 ? "Non c'era niente da cancellare." : (gone == 1 ? "Una foto cancellata." : gone + " foto cancellate.") + (Foto.On ? " Se lasci accesa la voce “Foto dei giochi”, le riprendo quando servono." : ""), true); });
            if (n == 0) { b.IsEnabled = false; b.Tag = "fatto"; } Row(c, n == 0 ? "Nessuna foto scaricata" : n == 1 ? "Una foto scaricata" : n + " foto scaricate", (n == 0 ? "" : "Occupano " + (Foto.Weight < 104858 ? "meno di 0,1" : (Foto.Weight / 1048576.0).ToString("0.0", It)) + " MB. ") + "Al massimo 60 MB in tutto. Le foto che hai scelto tu non si cancellano da qui.", b);
        }
    }
}
