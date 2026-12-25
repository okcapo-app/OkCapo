using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace OkCapoApp
{
    public class Manual { public string Title, Detail, Link, LinkText; }

    // Tutte le modifiche che OkCapo sa fare. Regole: si possono annullare, non toccano le protezioni,
    // e non promettono piu di quello che danno. Solo la voce di Edge usa le chiavi delle aziende ("Policies"), perche Edge non ne ha altre: lo dice prima.
    public static class Catalog
    {
        const string Cv = @"Software\Microsoft\Windows\CurrentVersion\";
        public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e", HighPlan = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", SaverPlan = "a1841308-3541-4fab-bc81-f71556f20b4a", UltraPlan = "e9a42b02-d5df-448d-aa00-03f14749eb61";
        const string BestMode = "ded574b5-45a0-4f42-8737-46345c09c238";

        [DllImport("powrprof.dll")] static extern int PowerGetUserConfiguredACPowerMode(out Guid g);
        [DllImport("powrprof.dll")] static extern int PowerSetUserConfiguredACPowerMode(ref Guid g);
        static string Mode() { Guid g; int rc = PowerGetUserConfiguredACPowerMode(out g); if (rc != 0) throw new Friendly("Windows non mi dice la modalità di risparmio energia."); return g.ToString(); }
        static void SetMode(object v)
        {
            Guid g; if (!Guid.TryParse(v as string, out g)) throw new Friendly("Modalità di risparmio energia non valida.");
            int rc = PowerSetUserConfiguredACPowerMode(ref g); if (rc != 0) throw new Friendly("Windows non ha accettato la modalità di risparmio energia (codice " + rc + ").");
        }
        public static bool HasModes { get { try { Mode(); return true; } catch (EntryPointNotFoundException) { return false; } catch (Friendly) { return false; } } }

        [StructLayout(LayoutKind.Sequential)] struct AnimationInfo { public int Size, On; }
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")] static extern bool SpiGet(uint action, uint p, out int v, uint flags);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")] static extern bool SpiSet(uint action, uint p, IntPtr v, uint flags);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")] static extern bool SpiWindow(uint action, uint p, ref AnimationInfo v, uint flags);
        static void Must(bool ok) { if (!ok) throw new Win32Exception(); }
        static Slot Animation(bool windows)
        {
            Func<object> get = () => { if (windows) { var a = new AnimationInfo { Size = 8 }; Must(SpiWindow(0x48, 8, ref a, 0)); return a.On != 0 ? 1 : 0; } int v; Must(SpiGet(0x1042, 0, out v, 0)); return v != 0 ? 1 : 0; };
            Action<object> put = v => { int x = v is int && (int)v != 0 ? 1 : 0; if (windows) { var a = new AnimationInfo { Size = 8, On = x }; Must(SpiWindow(0x49, 8, ref a, 3)); } else Must(SpiSet(0x1043, 0, new IntPtr(x), 3)); };
            return new Slot { Id = windows ? "animazioni-finestre" : "animazioni-contenuti", On = 0, Off = 1, Get = get, Put = put, Is = v => v is int && (int)v == 0 };
        }
        [DllImport("powrprof.dll")] static extern int PowerSettingAccessCheckEx(int flags, IntPtr setting, uint access);
        // Vero se e l'azienda o la scuola a decidere la modalita di risparmio energia.
        static bool PowerLocked { get { try { return PowerSettingAccessCheckEx(19, IntPtr.Zero, 0x20006) == 1260; } catch (EntryPointNotFoundException) { return false; } } }
        // Su questi processori Windows decide quali meta usare: forzarli puo togliere prestazioni nei giochi.
        internal static readonly Regex TwoHalves = new Regex(@"\b(7900X3D|7950X3D|9900X3D|9950X3D|7945HX3D|9955HX3D|9900X|9950X)\b", RegexOptions.IgnoreCase);
        static bool Fixed(string plan) { return plan == HighPlan || plan == UltraPlan || plan == SaverPlan; }
        // Piano e modalita insieme, "piano|modalita". Con i piani fissi Windows non dice la modalita vera: si segna "?".
        static string Energy() { string p = Native.ActivePlan(); return p + "|" + (Fixed(p) ? "?" : Mode()); }
        static void SetEnergy(object v)
        {
            var x = (v as string ?? "").Split('|'); Guid g; if (x.Length != 2 || !Guid.TryParse(x[0], out g)) throw new Friendly("Il piano energetico di prima non si legge.");
            if (!Native.PlanExists(x[0])) throw new Friendly("Il piano energetico di prima non c'è più.");
            if (x[1] == "?") { if (!Fixed(Native.ActivePlan())) SetMode(Guid.Empty.ToString()); Native.SetPlan(x[0]); } else { string was = Native.ActivePlan(); Native.SetPlan(x[0]); try { SetMode(x[1]); } catch (Exception) { Native.SetPlan(was); throw; } }
        }
        // Con un piano sempre al massimo non c'e niente da guadagnare, e la sospensione cambierebbe.
        public static bool AlreadyFast() { try { string p = Native.ActivePlan(); return Fixed(p) && p != SaverPlan; } catch (Friendly) { return false; } }
        static Slot EnergySlot()
        {
            string now = Balanced; try { string p = Native.ActivePlan(); if (!Fixed(p)) now = p; } catch (Friendly) { } // il piano del produttore del portatile si lascia stare
            return new Slot { Id = "energia", On = now + "|" + BestMode, Off = now + "|" + Guid.Empty, Get = () => Energy(), Put = SetEnergy, Is = v => { var x = (v as string ?? "").Split('|'); return x.Length == 2 && !Fixed(x[0]) && Values.Same(x[1], BestMode); } };
        }
        static bool Wants(string w) { return Profile.Wants.Contains(w); }

        public static List<Mod> All()
        {
            var l = new List<Mod>();
            l.Add(new Mod
            {
                Id = "energia", Group = "Prestazioni", Title = "Massime prestazioni quando è attaccato alla corrente", Info = "Usa il piano normale di Windows (Bilanciato) con la modalità “Prestazioni ottimali”. L'effetto è piccolo. Se oggi usi un altro piano, cambiano anche i minuti prima che il PC vada in sospensione: controllali in Impostazioni, Alimentazione.",
                Unfit = pc => !pc.Win11 || !HasModes ? "Qui Windows non ha questa modalità." : pc.Managed || PowerLocked ? "Lo decide chi gestisce questo PC." : TwoHalves.IsMatch(pc.Cpu ?? "") ? "Con questo processore Windows sceglie meglio da solo." : null,
                Suggest = pc => Wants("silenzio") || AlreadyFast() ? null : Wants("fps") || Wants("comandi") ? "Il processore sale subito di velocità quando serve." : null,
                Slots = new[] { EnergySlot() }
            });
            l.Add(new Mod
            {
                Id = "finestra", Group = "Prestazioni", Title = "Meno ritardo nei giochi in finestra", Info = "Un'opzione di Windows 11 per i giochi meno recenti (DirectX 10 e 11) usati in finestra o senza bordi. Vale dalla prossima volta che apri il gioco.", Beware = "Se usi l'Auto HDR lasciala accesa: funzionano insieme.",
                Unfit = pc => pc.Build < 22621 ? "Serve Windows 11 aggiornato." : null, Suggest = pc => Profile.Gamer ? "I comandi arrivano un po' prima sullo schermo." : null,
                Slots = new[] { Slot.Pair("HKCU", @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", "SwapEffectUpgradeEnable", "1", "0") }
            });
            l.Add(new Mod
            {
                Id = "modalita-gioco", Group = "Prestazioni", Title = "Modalità gioco", Repair = true, Info = "Mentre giochi Windows non installa driver, non ti chiede di riavviare e dà la precedenza al gioco. Di solito è già accesa.",
                Suggest = pc => Profile.Gamer ? "Qui è spenta: normalmente Windows la tiene accesa." : null, Slots = new[] { Slot.Reg("HKCU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, 0, true) }
            });
            l.Add(new Mod
            {
                Id = "registrazione", Group = "Prestazioni", Title = "Niente registrazione continua", Repair = true, Info = "Windows smette di registrare in continuazione gli ultimi minuti di gioco.", Beware = "Le registrazioni che avvii tu continuano a funzionare. Se usi “Registra l'accaduto” per salvare gli ultimi momenti di gioco, lascia questo interruttore spento.",
                Suggest = pc => Wants("fps") ? "Qui Windows sta registrando sempre, e la scheda video lavora anche per quello." : null, Slots = new[] { Slot.Reg("HKCU", Cv + "GameDVR", "HistoricalCaptureEnabled", 0, 1, true) }
            });
            l.Add(new Mod
            {
                Id = "suggerimenti", Group = "Windows più pulito", Title = "Meno pubblicità in Windows", SignOut = true, Info = "Meno suggerimenti nelle Impostazioni e nelle notifiche, e annunci non più su misura. Su Windows 11 la parte “Consigliati” del menu Start resta: si spegne in Impostazioni, Personalizzazione, Start. Non cambia la velocità. Qualcosa può tornare dopo un grosso aggiornamento.",
                Suggest = pc => Wants("pubblicita") ? "Me l'hai chiesto tu nelle domande." : null, Slots = Adverts()
            });
            l.Add(new Mod
            {
                Id = "animazioni", Group = "Windows più pulito", Title = "Finestre senza animazioni", Info = "Finestre e menu si aprono di colpo. Il PC sembra più pronto perché non aspetti l'animazione. Si ferma anche il logo di OkCapo, ma puoi riaccenderlo in Impostazioni.",
                Suggest = pc => pc.Weak ? "Questo PC ha poca memoria e la grafica integrata: qui si sente." : null, Slots = new[] { Animation(false), Animation(true) }
            });
            l.Add(new Mod
            {
                Id = "trasparenza", Group = "Windows più pulito", Title = "Niente trasparenze", Info = "Barra e menu diventano a tinta unita. È soprattutto una questione di gusto.",
                Suggest = pc => pc.Weak ? "Con la grafica integrata toglie un po' di lavoro." : null, After = () => Native.Broadcast("ImmersiveColorSet"), Slots = new[] { Slot.Reg("HKCU", Cv + @"Themes\Personalize", "EnableTransparency", 0, 1, false) }
            });
            l.Add(new Mod
            {
                Id = "edge", Group = "Meno processi", Title = "Edge chiuso davvero", Info = "Quando chiudi Edge si chiude tutto, e non si prepara più da solo all'avvio del PC.", Beware = "Nelle impostazioni di Edge comparirà “gestito dalla tua organizzazione”: è normale, sparisce se annulli.",
                Slots = new[] { Slot.Reg("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, 1, false), Slot.Reg("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0, 1, false) }
            });
            l.Add(Fewer.ChromeMod());
            l.Add(new Mod
            {
                Id = PlanBrake.UsbId, Group = "Periferiche", Title = "Mouse e tastiera sempre svegli", Info = "Con la corrente attaccata Windows non mette più a riposo le prese USB. Non dà FPS: evita che mouse, tastiera o cuffie si addormentino e si stacchino dopo una pausa. Se non ti è mai successo può non cambiare niente. A batteria resta com'è.",
                Unfit = pc => pc.Managed ? "Lo decide chi gestisce questo PC." : !PlanBrake.UsbKnown ? "Qui Windows non ha questa voce." : null, Suggest = pc => Profile.Gamer ? "Adesso Windows può metterle a riposo anche con la corrente attaccata." : null, Slots = PlanBrake.UsbSlots()
            });
            l.Add(new Mod
            {
                Id = "tastiera", Group = "Periferiche", Title = "Tastiera più pronta", Info = "Se tieni premuto un tasto, si ripete prima e più in fretta. Si sente quando scrivi in chat e nei menu: nei giochi i comandi restano uguali.", After = Native.ApplyKeyboard,
                Unfit = pc => KeysUsed ? "Usi i Tasti permanenti o il Filtro tasti: la lascio com'è." : null, Suggest = pc => Profile.Gamer && FactoryKeys ? "È ancora come la mette Windows di fabbrica: può rispondere prima." : null,
                Slots = new[] { Slot.Reg("HKCU", @"Control Panel\Keyboard", "KeyboardDelay", "0", "1", false), Slot.Reg("HKCU", @"Control Panel\Keyboard", "KeyboardSpeed", "31", "31", true) }
            });
            l.Add(new Mod
            {
                Id = "tasti", Group = "Periferiche", Title = "Maiusc non apre più finestre", Suggest = pc => Profile.Gamer ? "Nei giochi Maiusc si preme di continuo: con cinque colpi Windows può buttarti fuori dalla partita." : null, Info = "Se premi Maiusc cinque volte Windows apre i Tasti permanenti e può buttarti fuori dal gioco. Spengo solo questa scorciatoia, e quelle uguali di altri due tasti.", After = Native.ApplyKeys,
                Unfit = pc => KeysUsed ? "Usi i Tasti permanenti o il Filtro tasti: li lascio come sono." : null, Slots = new[] { KeySlot(0), KeySlot(1), KeySlot(2) }
            });
            l.Add(new Mod
            {
                Id = "mouse", Group = "Periferiche", Title = "Mouse senza accelerazione", Suggest = pc => Profile.Gamer ? "Negli sparatutto quasi tutti la tengono spenta. All'inizio la mira cambia: decidi tu." : null, Info = "Il puntatore fa sempre la stessa strada, che tu muova la mano piano o veloce.", Beware = "All'inizio la mira sembra diversa: servono alcuni giorni per abituarsi. Molti giochi la ignorano già da soli.", After = Native.ApplyMouse,
                Slots = new[] { Slot.Reg("HKCU", @"Control Panel\Mouse", "MouseSpeed", "0", "1", false), Slot.Reg("HKCU", @"Control Panel\Mouse", "MouseThreshold1", "0", "6", false), Slot.Reg("HKCU", @"Control Panel\Mouse", "MouseThreshold2", "0", "10", false) }
            });
            return l;
        }
        // Cinque colpi di Maiusc e Windows apre una finestra davanti al gioco. Si spegne solo la scorciatoia: la funzione per chi ne ha bisogno resta dov'e.
        static int KeyFlags(string which, int normal) { int x; return int.TryParse(Convert.ToString(Reg.Get("HKCU", @"Control Panel\Accessibility\" + which, "Flags")), out x) ? x : normal; }
        static readonly string[] KeyNames = { "StickyKeys", "ToggleKeys", "Keyboard Response" }; static readonly int[] KeyNormal = { 510, 62, 126 };
        static bool FactoryKeys { get { string d = Convert.ToString(Reg.Get("HKCU", @"Control Panel\Keyboard", "KeyboardDelay")); return d.Length == 0 || d == "1"; } } // 2 e 3 li ha scelti la persona
        internal static bool KeysUsed { get { return KeyNames.Where((n, i) => (KeyFlags(n, KeyNormal[i]) & 1) != 0).Any(); } }
        static Slot KeySlot(int i)
        {
            string on = (KeyFlags(KeyNames[i], KeyNormal[i]) & ~12).ToString(System.Globalization.CultureInfo.InvariantCulture); var s = Slot.Reg("HKCU", @"Control Panel\Accessibility\" + KeyNames[i], "Flags", on, KeyNormal[i].ToString(System.Globalization.CultureInfo.InvariantCulture), false);
            s.Is = v => { int x; return int.TryParse(Convert.ToString(v), out x) && (x & 4) == 0; }; return s;
        }
        static Slot[] Adverts()
        {
            var l = new List<Slot>(); Action<string, string> off = (key, name) => l.Add(Slot.Reg("HKCU", key, name, 0, 1, false)); string cdm = Cv + "ContentDeliveryManager";
            foreach (var n in new[] { "SilentInstalledAppsEnabled", "SystemPaneSuggestionsEnabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled" }) off(cdm, n);
            off(Cv + "UserProfileEngagement", "ScoobeSystemSettingEnabled"); off(Cv + "Privacy", "TailoredExperiencesWithDiagnosticDataEnabled"); off(Cv + "AdvertisingInfo", "Enabled");
            // Le voci in Explorer\Advanced no: Windows ne protegge alcune e rifiuterebbe tutto il gruppo.
            return l.ToArray();
        }
        // Cose che la primissima versione faceva in un altro modo: non si propongono piu, ma si possono ancora annullare.
        static Slot Only(Slot s, params int[] ok) { s.Allowed = v => v == null || v is int && ok.Contains((int)v); return s; }
        static List<Mod> Past()
        {
            return new List<Mod>
            {
                new Mod { Id = "vecchia-registrazione", Title = "Registrazione Xbox spenta del tutto", Slots = new[] { Slot.Reg("HKCU", @"System\GameConfigStore", "GameDVR_Enabled", 0, 1, false), Slot.Reg("HKCU", Cv + "GameDVR", "AppCaptureEnabled", 0, 1, false) } },
                new Mod { Id = "vecchia-condivisione", Title = "Aggiornamenti non condivisi con altri PC", Slots = new[] { Only(Slot.Reg("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0, 1, false), 0, 1, 2, 3, 99, 100) } }
            };
        }
        public static Mod Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == FiveM.Id) return FiveM.Graphics(); if (id == PlanBrake.Id) return PlanBrake.AsMod(); if (id == Reserve.Id) return Reserve.AsMod();
            if (id.StartsWith("gioco|", StringComparison.Ordinal)) return GameFile.Find(id);
            if (id.StartsWith(Leftover.Mark, StringComparison.Ordinal)) return Leftover.Find(id);
            if (id.StartsWith("nvidia|", StringComparison.Ordinal)) return Drs.Find(id);
            if (id.StartsWith("scheda-forte|", StringComparison.Ordinal)) return Force.Find(id);
            if (id.StartsWith("avvio|", StringComparison.Ordinal)) { var s = StartupItem.Find(id); return s == null ? null : s.AsMod(); }
            if (id.StartsWith("schermo|", StringComparison.Ordinal)) { var s = Displays.All().FirstOrDefault(x => "schermo|" + x.Key == id); return s == null ? null : Displays.AsMod(s); }
            return All().Concat(Past()).FirstOrDefault(m => m.Id == id);
        }

        public static List<Manual> ByHand()
        {
            return new List<Manual>
            {
                new Manual { Title = "Schermo sempre fluido (G-SYNC o FreeSync)", Detail = "Se il tuo schermo ce l'ha, si accende dal menu dello schermo e dal programma della scheda video. Toglie gli strappi nell'immagine.", Link = "ms-settings:display-advancedgraphics", LinkText = "Apri Grafica" },
                new Manual { Title = "Programmi che lavorano di nascosto", Detail = "In App installate, apri le opzioni avanzate di un'app e scegli Mai alla voce sulle attività in background.", Link = "ms-settings:appsfeatures", LinkText = "Apri App" },
                new Manual { Title = "Aggiornamenti condivisi con altri PC", Detail = "Windows può mandare pezzi di aggiornamenti ad altri computer usando la tua linea. Puoi limitarlo ai PC di casa.", Link = "ms-settings:delivery-optimization", LinkText = "Apri Ottimizzazione" },
                new Manual { Title = "Widget: nascondi meteo e notizie", Detail = "Toglie il riquadro dalla barra. Alcuni pezzi possono restare aperti, ma dormono. Spegni “Widget” nella barra delle applicazioni: Windows non lascia farlo ai programmi.", Link = "ms-settings:taskbar", LinkText = "Apri Barra" }
            };
        }
        public static List<Manual> Never()
        {
            return new List<Manual>
            {
                new Manual { Title = "Spegnere antivirus, firewall o aggiornamenti", Detail = "Lascia il PC scoperto. I giochi non vanno più veloci in modo che si noti." },
                new Manual { Title = "Spegnere l'integrità della memoria", Detail = "Protegge da driver pericolosi, e alcuni giochi online la pretendono. Da ottobre 2026 Windows 11 l'accende da solo. Può costare qualche FPS dove frena il processore, ma è una protezione vera." },
                new Manual { Title = "Pulire il registro o “liberare la RAM”", Detail = "Non danno velocità. Il primo può rompere Windows, il secondo fa scattare i giochi subito dopo." },
                new Manual { Title = "Spegnere servizi e togliere app di Windows in blocco", Detail = "I problemi arrivano settimane dopo: stampante, Store, accesso ai giochi. E spesso non si torna indietro." },
                new Manual { Title = "I trucchi per la connessione", Detail = "Nagle, “20% di banda riservata” e simili non cambiano il ping dei giochi, o lo peggiorano." },
                new Manual { Title = "Il piano energetico “Ultimate”", Detail = "Tiene il PC sempre acceso e caldo. In gioco non dà differenze che si vedono." }
            };
        }
    }

    // Un programma che parte da solo con Windows.
    public class StartupItem
    {
        public string Id, Title, Hive, Path, Advice, Locked; public bool Missing, Guarded, Half; // Guarded = un avanzo col nome di una protezione, Half = il file manca ma la sua cartella c'e: forse si sta aggiornando
        string approved, name;
        const string Cv = @"Microsoft\Windows\CurrentVersion\", Ok = @"Software\" + Cv + @"Explorer\StartupApproved\";
        internal static readonly Regex Keep = new Regex(@"SecurityHealth|Defender|Rtk|RAVCpl|RtHD|Realtek|Nahimic|Waves|Synaptics|SynTP|\bETD|Elan|Alps|igfx|NvBackend|NVIDIA|\bAMD\b|RadeonSoftware|Vanguard|vgtray|EasyAntiCheat|BattlEye|FACEIT|1Password|Bitwarden|KeePass|LastPass|Dashlane|Avast|\bAVG|Kaspersky|ESET|egui|Norton|McAfee|Bitdefender|Malwarebytes|Sophos|F-Secure|Avira|Panda|Webroot|Comodo|G ?DATA|Trend ?Micro|Emsisoft|TotalAV|Rockstar|FiveM|ESEA|NordPass|RoboForm|Enpass|Acronis|Macrium|Veeam|Backup|OneDrive|Dropbox|Google ?Drive|iCloud|NVDA|JAWS|Narrator|Tobii|Wacom|ctfmon|OkCapo", RegexOptions.IgnoreCase);
        static readonly Regex Useless = new Regex(@"Discord|Spotify|\bSteam|EpicGames|Epic Games|Opera|Teams|Skype|EADM|EA ?Desktop|EALauncher|Ubisoft|upc\.exe|Battle\.net|GalaxyClient|GOG|uTorrent|BitTorrent|qBittorrent|CCleaner|Adobe|Creative Cloud|iTunesHelper|Overwolf|WhatsApp|Telegram|Zoom|MicrosoftEdgeAutoLaunch|GoogleChromeAutoLaunch|Riot ?Client|Parsec|CapCut|CurseForge|Medal|Roblox", RegexOptions.IgnoreCase);

        public static List<StartupItem> All()
        {
            var l = new List<StartupItem>();
            AddRun(l, "HKCU", @"Software\" + Cv + "Run", "Run"); AddRun(l, "HKLM", @"SOFTWARE\" + Cv + "Run", "Run"); AddRun(l, "HKLM", @"SOFTWARE\WOW6432Node\" + Cv + "Run", "Run32");
            AddFolder(l, "HKCU", Environment.SpecialFolder.Startup); AddFolder(l, "HKLM", Environment.SpecialFolder.CommonStartup);
            return l.OrderBy(x => x.Locked != null ? 2 : x.Advice != null || x.Missing ? 0 : 1).ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        public static StartupItem Find(string id) { return All().FirstOrDefault(x => x.Id == id); }
        static void AddRun(List<StartupItem> l, string hive, string key, string kind)
        {
            foreach (var n in Reg.Names(hive, key)) { if (n.Length == 0) continue; string cmd; try { cmd = Convert.ToString(Reg.Get(hive, key, n)); } catch (Exception) { continue; } if (cmd.Trim().Length > 0) l.Add(Make(hive, kind, n, Exe(cmd), cmd)); }
        }
        static void AddFolder(List<StartupItem> l, string hive, Environment.SpecialFolder f)
        {
            var dir = Environment.GetFolderPath(f); if (dir.Length == 0 || !Directory.Exists(dir)) return;
            foreach (var x in Directory.GetFiles(dir)) { var n = System.IO.Path.GetFileName(x); if (!n.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) l.Add(Make(hive, "StartupFolder", n, x, n)); }
        }
#if PROVA
        internal static StartupItem Try(string n, string path) { return Make("HKCU", "Run", n, path, path); }
#endif
        static StartupItem Make(string hive, string kind, string n, string path, string cmd)
        {
            var s = new StartupItem { Id = "avvio|" + hive + "|" + kind + "|" + n, Hive = hive, Path = path, name = n, approved = Ok + kind }; bool rooted = false; try { rooted = path != null && path.Length > 3 && path[1] == ':'; } catch (ArgumentException) { }
            s.Missing = rooted && kind != "StartupFolder" && !File.Exists(path) && Directory.Exists(path.Substring(0, 3)); string d = null;
            if (!s.Missing && rooted && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) try { d = FileVersionInfo.GetVersionInfo(path).FileDescription; } catch (IOException) { } catch (ArgumentException) { }
            string clean = Regex.Replace(kind == "StartupFolder" ? System.IO.Path.GetFileNameWithoutExtension(n) : n, @"[_\-]?[0-9A-F]{16,}$", ""); s.Title = !string.IsNullOrWhiteSpace(d) && d.Trim().Length < 46 && !Regex.IsMatch(d, @"^(Update|Updater|Electron|Setup|Launcher|Host)$", RegexOptions.IgnoreCase) ? d.Trim() : clean;
            string all = n + " " + cmd.Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "") + " " + s.Title; int state = s.State();
            s.Guarded = s.Missing && Keep.IsMatch(all); try { s.Half = s.Missing && Directory.Exists(System.IO.Path.GetDirectoryName(path)); } catch (Exception) { s.Half = s.Missing; }
            if (Keep.IsMatch(all) && !s.Missing) s.Locked = all.IndexOf("OkCapo", StringComparison.OrdinalIgnoreCase) >= 0 ? "È il guardiano di OkCapo. Si spegne in Impostazioni." : (state & 1) == 1 ? "È spento. Di solito conviene che parta: puoi riaccenderlo da Gestione attività, App di avvio." : "Meglio che parta: serve a protezione, audio, scheda video, mouse, password o copie dei file.";
            else if (state != 2 && state != 3 && state != 6 && state != 7) s.Locked = "Lo gestisce Windows in un modo che non conosco: non lo tocco.";
            else if (Useless.IsMatch(all)) s.Advice = "Parte solo quando lo apri tu: fino ad allora non ti arrivano i suoi messaggi o avvisi. Il PC può essere pronto un po' prima.";
            return s;
        }
        // Pari = parte, dispari = spento; manca = parte. -1 = non so.
        int State() { try { var b = Reg.Get(Hive, approved, name) as byte[]; return b == null ? 2 : b.Length == 12 ? b[0] : -1; } catch (Exception) { return -1; } }
        public bool Starts { get { int s = State(); return s >= 0 && (s & 1) == 0; } }
        // Da un comando all'indirizzo del programma: con le virgolette oppure fino a ".exe".
        static string Exe(string cmd)
        {
            cmd = Environment.ExpandEnvironmentVariables(cmd).Trim(); if (cmd.StartsWith("\"")) { int e = cmd.IndexOf('"', 1); return e > 1 ? cmd.Substring(1, e - 1) : cmd.Trim('"'); }
            var m = Regex.Match(cmd, @"^(.+?\.(?:exe|com|bat|cmd|lnk|vbs))(?=\s|$)", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : cmd.Split(' ')[0];
        }
        // "Acceso" qui vuol dire: non parte piu da solo.
        public Mod AsMod()
        {
            byte[] off = { 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, on = { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }; BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(off, 4); var slot = Slot.Reg(Hive, approved, name, off, on, false);
            slot.Is = v => { var b = v as byte[]; return b != null && b.Length == 12 && (b[0] & 1) == 1; }; slot.Allowed = v => { var b = v as byte[]; return v == null || b != null && b.Length == 12 && (Locked == null || (b[0] & 1) == 0) && (b[0] == 2 || b[0] == 3 || b[0] == 6 || b[0] == 7); };
            return new Mod { Id = Id, Group = "Avvio", Title = Title + " non parte da solo", Info = Advice ?? "", Slots = new[] { slot } };
        }
    }
}
