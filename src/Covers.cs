using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OkCapoApp
{
    // Dove stanno le immagini di un gioco su questo PC, dalla migliore: copertina, larga, larga ma piccola, nome disegnato.
    internal class Spots { internal readonly List<string> Cover = new List<string>(), Wide = new List<string>(), Thin = new List<string>(); internal string Logo; internal bool Spoken; } // Spoken = chi l'ha fatta ci mette sempre il nome del gioco: Epic lo chiede a tutti, e Roblox fa lo stesso

    // Le immagini dei giochi. Prima quelle che ogni gioco ha gia messo su questo PC, poi quelle prese dal negozio ufficiale (Foto.cs): dentro OkCapo non ce n'e nessuna, perche sono dei loro autori.
    public class Art
    {
        public BitmapSource Scene, Cover, Logo, Face; public Color Tint = Amber; // Scene = larga, Cover = in piedi, Logo = il nome disegnato
        public bool Titled, Own, Named; // Titled = la copertina ha gia il nome scritto dentro; Own = l'ha scelta la persona; Named = il nome sta anche nell'immagine larga
        internal bool Speaks { get { return Scene != null ? Named : Cover != null && Titled; } } // l'immagine grande dice gia come si chiama il gioco: non si riscrive accanto
        public static readonly Color Amber = Color.FromRgb(0xF0, 0xA6, 0x3C);
        static readonly Dictionary<string, Art> seen = new Dictionary<string, Art>();
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }

        // In memoria resta una sola immagine larga, quella del gioco scelto: tutte insieme occuperebbero piu di 60 MB, proprio quelli che servono al gioco.
        static Art last; static string lastId;
        public static void Forget() { lock (seen) { seen.Clear(); last = null; lastId = null; } }
        // Una foto sola e cambiata: le altre restano in memoria.
        internal static void Drop(string id) { lock (seen) { seen.Remove(id); if (lastId == id) { last = null; lastId = null; } } }
        public static Art Of(Game g) { return Of(g, false); }
        public static Art Of(Game g, bool wide)
        {
            if (g == null) return new Art(); lock (seen) { Art a; if (wide && last != null && lastId == g.Id) return last; if (!wide && seen.TryGetValue(g.Id, out a)) return a; }
            var n = new Art(); try { if (Foto.IconOnly(g.Id)) { } else if (g.Id == "fivem") Cfx(n); else if (g.Id.StartsWith("minecraft")) Craft(n); else Fill(n, On(g), wide); } catch (Exception e) { Store.Log("Immagini di " + g.Title + " non lette: " + e.Message); }
            if (!Foto.IconOnly(g.Id)) { var own = File_(Foto.Mine(g.Id, false), 330); if (own != null) { n.Cover = own; n.Own = true; n.Titled = false; var big = wide ? File_(Foto.Mine(g.Id, true), 1600) : null; if (big != null) { n.Scene = big; n.Named = false; } } } // quella scelta dalla persona vince su tutte
            if (n.Cover == null && n.Scene != null) n.Cover = Cut(n.Scene, 0.35, 0, 0.3); if (n.Cover == null) try { n.Face = IconOf(g.Launch != null && g.Launch.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(g.Launch) ? g.Launch : MainExe(g.Folder)); if (n.Face == null && g.Id == "minecraft") n.Face = Cube(); } catch (Exception) { }
            if (g.Id != "fivem" && !g.Id.StartsWith("minecraft") && (n.Cover ?? n.Face) != null) n.Tint = Lively(n.Cover ?? n.Face); var small = new Art { Cover = n.Cover, Logo = n.Logo, Face = n.Face, Tint = n.Tint, Titled = n.Titled, Own = n.Own }; lock (seen) { seen[g.Id] = small; if (!wide) return small; last = n; lastId = g.Id; } return n;
        }
        static void Fill(Art a, Spots p, bool wide)
        {
            a.Cover = First(p.Cover, 330); a.Titled = a.Cover != null; if (wide || a.Cover == null) { a.Scene = First(p.Wide, 1600); if (a.Scene != null) a.Named = p.Spoken && a.Scene.PixelWidth < a.Scene.PixelHeight * 2.2; else { a.Scene = First(p.Thin, 1600); a.Named = a.Scene != null; } } var logo = File_(p.Logo, 640); if (logo != null) a.Logo = Trim(logo);
        }
        static BitmapSource First(IEnumerable<string> files, int width) { foreach (var f in files) { var b = File_(f, width); if (b != null) return b; } return null; } // una che non si apre (AVIF) si salta senza dire niente
        // Dei giochi Riot non si cerca niente. Per quelli di altri negozi si guarda anche se la foto c'e gia nella cartella di Steam.
        internal static Spots On(Game g)
        {
            var p = new Spots { Spoken = g != null && (g.Id.StartsWith("epic:") || g.Id == "roblox") }; if (Foto.Riot(g)) return p; Action<Action> safe = a => { try { a(); } catch (Exception) { } }; string n = null; safe(() => n = Foto.Number(g));
            if (g.Id.StartsWith("epic:")) safe(() => Epico.Into(p, g)); if (g.Id.StartsWith("battlenet:")) safe(() => Bnet.Into(p, g.Id.Substring(10))); if (n != null) safe(() => { var s = new Spots(); Steam(s, n); p.Cover.AddRange(s.Cover); p.Wide.InsertRange(0, s.Wide); p.Thin.AddRange(s.Thin); p.Logo = s.Logo; }); Foto.Into(p, g.Id); return p; // le larghe di Steam sono senza nome: vengono prima
        }
        // Cosa manca davvero: 1 = la copertina, 2 = quella larga. Conta solo una foto che si apre.
        internal static int Missing(Game g) { var p = On(g); return (First(p.Cover, 48) == null ? 1 : 0) | (First(p.Wide, 48) == null ? 2 : 0); }
        // Senza una copertina si usa l'icona grande del programma del gioco.
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint PrivateExtractIconsW(string file, int index, int w, int h, IntPtr[] icons, uint[] ids, uint n, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        // Il Minecraft dello Store si avvia senza un programma da guardare: la sua icona sta nella cartella del launcher.
        static BitmapSource Cube() { return Shops.XboxHomes().Select(h => Path.Combine(h, @"Minecraft Launcher\Content")).Select(d => File_(Path.Combine(d, "SmallLogo.altform-unplated_targetsize-256.png"), 256) ?? IconOf(Path.Combine(d, "Minecraft.exe"))).FirstOrDefault(b => b != null); }
        static BitmapSource IconOf(string exe)
        {
            if (exe == null || !File.Exists(exe)) return null; var h = new IntPtr[1]; if (PrivateExtractIconsW(exe, 0, 256, 256, h, new uint[1], 1, 0) != 1 || h[0] == IntPtr.Zero) return null;
            try { var s = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(h[0], System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s; } finally { DestroyIcon(h[0]); }
        }
        // Il programma principale di una cartella: il piu grande, senza installatori e antitrucchi.
        public static string MainExe(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null; var places = new List<string> { folder }; try { foreach (var d in Directory.GetDirectories(folder).Take(60)) { places.Add(d); places.Add(Path.Combine(d, "Win64")); places.Add(Path.Combine(d, @"Binaries\Win64")); } } catch (UnauthorizedAccessException) { }
            return places.Where(Directory.Exists).SelectMany(d => { try { return Directory.GetFiles(d, "*.exe"); } catch (Exception) { return new string[0]; } }).Where(f => !Regex.IsMatch(Path.GetFileName(f), "crash|setup|install|redist|unins|anticheat|EOS|EAC|BEService|launcher|helper|update", RegexOptions.IgnoreCase)).Select(f => new FileInfo(f)).OrderByDescending(f => f.Length).Select(f => f.FullName).FirstOrDefault();
        }
        // Mai piu grande di quanto serve: una copertina a grandezza piena occuperebbe decine di MB di memoria.
        static BitmapSource Load(Stream s, int width)
        {
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = width; b.StreamSource = s; b.EndInit(); b.Freeze(); return b;
        }
        static BitmapSource File_(string path, int width) { if (path == null || !File.Exists(path) || new FileInfo(path).Length > 40L << 20) return null; try { using (var s = new MemoryStream(File.ReadAllBytes(path))) return Load(s, width); } catch (Exception) { return null; } }
        // Una macchia di colori presa dall'immagine: dietro alla foto intera riempie il resto della testata. Pesa pochi byte.
        internal static BitmapSource Haze(BitmapSource s) { BitmapSource c = new TransformedBitmap(s, new ScaleTransform(9.0 / s.PixelWidth, 5.0 / s.PixelHeight)); c = new WriteableBitmap(new FormatConvertedBitmap(c, PixelFormats.Bgr24, null, 0)); c.Freeze(); return c; }
        // Una foto arrivata da fuori: prima si guarda quanto e grande senza aprirla, poi si apre gia rimpicciolita. Mai ingrandita.
        internal static BitmapSource Decode(byte[] all, int width, int most)
        {
            int w, h; using (var s = new MemoryStream(all)) { var f = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0]; w = f.PixelWidth; h = f.PixelHeight; } if (w < 1 || h < 1 || w > most || h > most) throw new InvalidDataException("misure"); using (var s = new MemoryStream(all)) return Load(s, Math.Min(w, width));
        }
        // Le foto del telefono sono spesso coricate, con scritto dentro come girarle.
        internal static BitmapSource Upright(BitmapSource b, byte[] all)
        {
            int turn = 0; try { using (var s = new MemoryStream(all)) { var m = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0].Metadata as BitmapMetadata; object o = m == null ? null : m.GetQuery("/app1/ifd/{ushort=274}"); int k = o == null ? 1 : Convert.ToInt32(o); turn = k == 3 ? 180 : k == 6 ? 90 : k == 8 ? 270 : 0; } } catch (Exception) { } if (turn == 0) return b; var t = new TransformedBitmap(b, new RotateTransform(turn)); t.Freeze(); return t;
        }
        // Il pezzo centrale con la forma chiesta (larghezza divisa altezza). In una foto in piedi si tiene un po' piu in alto: li di solito c'e il soggetto.
        internal static BitmapSource Middle(BitmapSource s, double shape, int width)
        {
            int w = s.PixelWidth, h = s.PixelHeight, cw = Math.Max(1, Math.Min(w, (int)Math.Round(h * shape))), ch = Math.Max(1, Math.Min(h, (int)Math.Round(cw / shape))); BitmapSource c = new CroppedBitmap(s, new System.Windows.Int32Rect((w - cw) / 2, (int)((h - ch) * 0.35), cw, ch)); if (cw > width) c = new TransformedBitmap(c, new ScaleTransform((double)width / cw, (double)width / cw)); c = new FormatConvertedBitmap(c, PixelFormats.Bgr24, null, 0); c = new WriteableBitmap(c); c.Freeze(); return c;
        }
        static BitmapSource Zipped(string zip, Func<ZipArchiveEntry, bool> which, int width)
        {
            if (zip == null || !File.Exists(zip)) return null;
            using (var f = new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var z = new ZipArchive(f, ZipArchiveMode.Read))
            {
                var e = z.Entries.FirstOrDefault(which); if (e == null || e.Length <= 0 || e.Length > 40L << 20) return null; var m = new MemoryStream(); using (var s = e.Open()) { var buf = new byte[65536]; int n; while ((n = s.Read(buf, 0, buf.Length)) > 0) { m.Write(buf, 0, n); if (m.Length > 40L << 20) return null; } } m.Position = 0; return Load(m, width);
            }
        }
        static void Cfx(Art a) { a.Scene = Zipped(Path.Combine(Local, @"FiveM\FiveM.app\citizen\ui-big.zip"), e => Regex.IsMatch(e.FullName, @"^app/assets/bgstory[-\w]*\.jpg$"), 1600); if (a.Scene != null) a.Cover = Cut(a.Scene, 0.42, 0.16, 0.30); }
        // Un pezzo in piedi (2:3) di un'immagine larga: x e larghezza in parti dell'originale.
        static BitmapSource Cut(BitmapSource s, double x, double y, double w)
        {
            int pw = (int)(s.PixelWidth * w), ph = Math.Min((int)(pw * 1.45), s.PixelHeight), px = (int)(s.PixelWidth * x), py = Math.Min((int)(s.PixelHeight * y), s.PixelHeight - ph); if (px + pw > s.PixelWidth) px = s.PixelWidth - pw; BitmapSource c = new CroppedBitmap(s, new System.Windows.Int32Rect(px, Math.Max(0, py), pw, ph)); if (pw > 330) c = new TransformedBitmap(c, new ScaleTransform(330.0 / pw, 330.0 / pw)); c = new WriteableBitmap(c); c.Freeze(); return c;
        }
        static void Craft(Art a)
        {
            foreach (var root in new[] { Path.Combine(Roaming, ".minecraft"), Path.Combine(Roaming, "PrismLauncher") })
            {
                var dir = Path.Combine(root, @"assets\indexes"); if (a.Scene != null || !Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "*.json").OrderByDescending(f => { int n; return int.TryParse(Path.GetFileNameWithoutExtension(f), out n) ? n : 0; }).Take(3))
                {
                    var t = File.ReadAllText(f, Encoding.UTF8); Func<int, BitmapSource> side = i => { var m = Regex.Match(t, "\"minecraft/textures/gui/title/background/panorama_" + i + "\\.png\"\\s*:\\s*\\{\\s*\"hash\"\\s*:\\s*\"([0-9a-f]{40})\""); return m.Success ? File_(Path.Combine(root, "assets", "objects", m.Groups[1].Value.Substring(0, 2), m.Groups[1].Value), 1024) : null; };
                    a.Scene = side(3); var c = side(1); if (c != null) a.Cover = Cut(c, 0.17, 0, 0.66); if (a.Scene != null) break;
                }
            }
            a.Tint = Color.FromRgb(0x8C, 0xC1, 0x52); var jars = new List<string>(); var v = Path.Combine(Roaming, @".minecraft\versions"); if (Directory.Exists(v)) jars.AddRange(Directory.GetDirectories(v).Select(d => Path.Combine(d, Path.GetFileName(d) + ".jar"))); var lib = Path.Combine(Roaming, @"PrismLauncher\libraries\com\mojang\minecraft"); if (Directory.Exists(lib)) jars.AddRange(Directory.GetFiles(lib, "*client.jar", SearchOption.AllDirectories));
            foreach (var j in jars.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).Take(4)) { try { a.Logo = Zipped(j, e => e.FullName == "assets/minecraft/textures/gui/title/minecraft.png", 1024); } catch (InvalidDataException) { } if (a.Logo != null) { a.Logo = Trim(a.Logo); break; } }
        }
        // Toglie il vuoto attorno a un nome disegnato, altrimenti non si allinea con il resto.
        static BitmapSource Trim(BitmapSource s)
        {
            var c = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = c.PixelWidth, h = c.PixelHeight, l = w, t = h, r = -1, b = -1; var px = new byte[w * h * 4]; c.CopyPixels(px, w * 4, 0);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[(y * w + x) * 4 + 3] > 24) { if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > b) b = y; } if (r < l || b < t) return null; var k = new CroppedBitmap(c, new System.Windows.Int32Rect(l, t, r - l + 1, b - t + 1)); k.Freeze(); return k;
        }
        // Steam a volte mette la lingua o la misura nel nome del file: prima quella italiana, poi quella senza lingua, poi le altre.
        static void Steam(Spots p, string app)
        {
            if (!Regex.IsMatch(app, @"^\d{1,12}$")) return; var dir = Shops.SteamHomes().Select(h => Path.Combine(h, @"appcache\librarycache", app)).FirstOrDefault(Directory.Exists); if (dir == null) return;
            var all = Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories).Where(f => f.IndexOf("blur", StringComparison.OrdinalIgnoreCase) < 0).ToList(); Func<string, IEnumerable<string>> pick = shape => all.Select(f => new { F = f, M = Regex.Match(Path.GetFileName(f), shape, RegexOptions.IgnoreCase) }).Where(x => x.M.Success).OrderBy(x => { string t = Regex.Replace(x.M.Groups[2].Value.ToLowerInvariant(), "_2x", ""); return (t == "_italian" ? 0 : t.Length == 0 ? 1 : 2) * 2 + (Regex.IsMatch(x.M.Groups[1].Value, "^(capsule|)$", RegexOptions.IgnoreCase) ? 1 : 0); }).Select(x => x.F);
            p.Wide.AddRange(pick(@"^library_(hero)((?:_[a-z0-9_]+)?)\.(?:jpg|png)$").Take(3)); p.Thin.AddRange(pick(@"^(library_|)header((?:_[a-z0-9_]+)?)\.jpg$").Take(3)); p.Cover.AddRange(pick(@"^library_(600x900|capsule)((?:_[a-z0-9_]+)?)\.(?:jpg|png)$").Take(3)); if (p.Logo == null) p.Logo = pick(@"^(logo)((?:_[a-z0-9_]+)?)\.png$").FirstOrDefault();
        }
        // Il colore piu vivo della copertina, portato alla stessa luce per tutti: sopra ci va una scritta scura.
        static Color Lively(BitmapSource s)
        {
            var small = new FormatConvertedBitmap(new TransformedBitmap(s, new ScaleTransform(28.0 / s.PixelWidth, 40.0 / s.PixelHeight)), PixelFormats.Bgra32, null, 0); int w = small.PixelWidth, h = small.PixelHeight; var px = new byte[w * h * 4]; small.CopyPixels(px, w * 4, 0); var bins = new double[24];
            for (int i = 0; i < px.Length; i += 4) { if (px[i + 3] < 128) continue; double b = px[i] / 255.0, g = px[i + 1] / 255.0, r = px[i + 2] / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min; if (d < 0.18 || max < 0.25) continue; double hue = max == r ? ((g - b) / d + 6) % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4; bins[(int)(hue * 4) % 24] += d * d; }
            double top = bins.Max(); if (top < 6) return Amber; double at = (Array.IndexOf(bins, top) + 0.5) / 24 * 360; return Hsl(at, 0.74, at > 200 && at < 290 ? 0.74 : 0.62);
        }
        static Color Hsl(double h, double s, double l)
        {
            double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2; double r = 0, g = 0, b = 0; if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; } else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
        }
    }
}
