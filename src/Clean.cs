using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace OkCapoApp
{
    public class CleanResult { public long Bytes; public int Files, Skipped; }

    // Una cartella di file che si ricreano da soli. OkCapo cancella solo dentro queste, mai altrove.
    public class CleanTarget
    {
        public string Id, Title, Info;
        public string[] Roots = new string[0], Busy = new string[0];
        public int OlderThanDays;
        public bool Suggested; // proposta gia scelta: non toglie niente di utile

        static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static readonly string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        static readonly string Low = Path.Combine(Path.GetDirectoryName(Local.TrimEnd('\\')), "LocalLow");

        public static List<CleanTarget> All()
        {
            Func<string, string> at = p => Path.Combine(Local, p); Func<string, string> ro = p => Path.Combine(Roaming, p); bool five = FiveM.Installed;
            return new List<CleanTarget>
            {
                new CleanTarget { Id = "temp", Title = "File temporanei vecchi", Roots = new[] { at("Temp") }, OlderThanDays = 7, Suggested = true,
                    Info = "Avanzi di programmi e installazioni, solo se fermi da più di 7 giorni. Se hai salvato qualcosa aprendolo da una mail o da uno zip, spostalo prima in Documenti." + (five ? " Non pulire poco prima di un controllo di un server FiveM: può sembrare che nascondi qualcosa." : "") },
                new CleanTarget { Id = "crash", Title = "Rapporti di errore", Roots = new[] { at("CrashDumps"), at(@"Microsoft\Windows\WER\ReportArchive"), at(@"Microsoft\Windows\WER\ReportQueue") }, OlderThanDays = 7, Suggested = !five,
                    Info = "Resti dei programmi che si sono bloccati. Servono solo a chi li ripara. Tolgo quelli più vecchi di 7 giorni." + (five ? " Se un server FiveM ti controlla il PC, meglio lasciarli." : "") },
                new CleanTarget { Id = "fivem", Title = "Cache di FiveM", Busy = new[] { "FiveM" }, Roots = new[] { at(@"FiveM\FiveM.app\data\server-cache-priv") },
                    Info = "I file dei server che hai visitato. Si riscaricano: il primo ingresso in ogni server sarà più lento. Non svuotarla poco prima di un controllo dello staff: può sembrare che nascondi qualcosa." },
                new CleanTarget { Id = "schede", Title = "Cache della scheda video", Roots = new[] { at(@"NVIDIA\DXCache"), at(@"NVIDIA\GLCache"), Path.Combine(Low, @"NVIDIA\DXCache"), Path.Combine(Low, @"NVIDIA\PerDriverVersion\DXCache"), at(@"AMD\DxCache"), at(@"AMD\DxcCache"), at(@"AMD\GLCache"), at(@"AMD\VkCache"), Path.Combine(Low, @"Intel\ShaderCache"), at("D3DSCache") },
                    Info = "Per giocare conviene tenerla: evita gli scatti. Toglila solo se un gioco ha problemi grafici. Si ricrea da sola, e finché non si riforma i giochi scattano un po'." },
                new CleanTarget { Id = "discord", Title = "Cache di Discord", Busy = new[] { "Discord" }, Roots = new[] { ro(@"discord\Cache"), ro(@"discord\Code Cache"), ro(@"discord\GPUCache") },
                    Info = "Immagini e pezzi di chat già visti. Si riscaricano quando servono." },
                new CleanTarget { Id = "capcut", Title = "Cache di CapCut", Busy = new[] { "CapCut" }, Roots = new[] { at(@"CapCut\User Data\Cache") },
                    Info = "I progetti restano. Effetti, scritte e musiche usati nei progetti vanno riscaricati da CapCut: serve internet, e qualcuno potrebbe non esserci più." }
            };
        }
        // Le cartelle di Claude contengono lavori in corso: mai entrarci.
        static bool Protected(string dirName) { return dirName.StartsWith("claude", StringComparison.OrdinalIgnoreCase); }

        IEnumerable<string> SafeRoots()
        {
            foreach (var root in Roots)
            {
                var full = Path.GetFullPath(root).TrimEnd('\\');
                var home = new[] { Local, Roaming, Low }.FirstOrDefault(b => full.StartsWith(b.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
                if (home == null || full.Length < home.Length + 4) throw new Friendly("Cartella non prevista: non la tocco.");
                if (!Directory.Exists(full)) continue;
                // Se la cartella, o una di quelle sopra, e un collegamento verso un altro posto, si lascia stare.
                bool link = false;
                for (var d = new DirectoryInfo(full); d != null && d.FullName.Length > home.TrimEnd('\\').Length; d = d.Parent) if ((d.Attributes & FileAttributes.ReparsePoint) != 0) link = true;
                if (!link) yield return full;
            }
        }
        bool Old(FileSystemInfo f)
        {
            if (OlderThanDays == 0) return true;
            var limit = DateTime.UtcNow.AddDays(-OlderThanDays);
            return f.LastWriteTimeUtc < limit && f.CreationTimeUtc < limit;
        }
        void Walk(Action<FileInfo> onFile, List<DirectoryInfo> dirs)
        {
            foreach (var root in SafeRoots().ToList())
            {
                var st = new Stack<DirectoryInfo>(); st.Push(new DirectoryInfo(root.StartsWith(@"\\") ? @"\\?\UNC\" + root.Substring(2) : @"\\?\" + root)); // nomi strani e percorsi lunghi: si prende proprio quel file, non un quasi omonimo
                while (st.Count > 0)
                {
                    FileSystemInfo[] items; var here = st.Pop();
                    try { here.Refresh(); if ((here.Attributes & FileAttributes.ReparsePoint) != 0) continue; items = here.GetFileSystemInfos(); } catch (Exception) { continue; }
                    foreach (var e in items)
                    {
                        if ((e.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        var d = e as DirectoryInfo;
                        if (d != null) { if (!Protected(d.Name)) { st.Push(d); if (dirs != null) dirs.Add(d); } }
                        else if (Old(e)) onFile((FileInfo)e);
                    }
                }
            }
        }
        public CleanResult Measure()
        {
            var r = new CleanResult();
            Walk(f => { try { r.Bytes += f.Length; r.Files++; } catch (Exception) { } }, null);
            return r;
        }
        public string BusyWith
        {
            get { foreach (var b in Busy) foreach (var p in Process.GetProcesses()) using (p) if (p.ProcessName.StartsWith(b, StringComparison.OrdinalIgnoreCase)) return b; return null; }
        }
        public CleanResult Clean(Action<CleanResult> progress)
        {
            var b = BusyWith; if (b != null) throw new Friendly("Prima chiudi " + b + ", poi riprova.");
            var r = new CleanResult(); var dirs = new List<DirectoryInfo>(); var sw = Stopwatch.StartNew();
            Walk(f =>
            {
                try { long n = f.Length; using (new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.None)) { } if (f.IsReadOnly) f.IsReadOnly = false; f.Delete(); r.Bytes += n; r.Files++; } catch (Exception) { r.Skipped++; }
                if (progress != null && sw.ElapsedMilliseconds > 250) { progress(r); sw.Restart(); }
            }, dirs);
            foreach (var d in dirs.OrderByDescending(x => x.FullName.Length)) { try { if (Old(d)) d.Delete(false); } catch (Exception) { } }
            Store.Log("Pulizia: " + Title + ", liberati " + r.Bytes / 1048576 + " MB (" + r.Files + " file, " + r.Skipped + " in uso)");
            return r;
        }
    }
}
