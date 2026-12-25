using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace OkCapoApp
{
    // L'aspetto di OkCapo che non sta in Ui.xaml: le tinte delle famiglie, i disegnini, i segni di stato, il marchio e le scritte che si muovono.

    // Chi in Windows ha spento le animazioni non ne vede nemmeno qui: tutto arriva subito al suo posto.
    // Dalle Impostazioni si puo decidere solo per OkCapo: "si" sempre, "no" mai, vuoto come Windows.
    public static class Moto
    {
        static string scelta;
        public static bool Fermo { get { if (scelta == null) scelta = Store.Pref("animazioni", ""); return scelta == "no" || scelta != "si" && !SystemParameters.ClientAreaAnimation; } }
        public static void Scegli(bool si) { string v = si == SystemParameters.ClientAreaAnimation ? "" : si ? "si" : "no"; Store.SetPref("animazioni", v); scelta = v; }
    }

    // Il colore di fondo. La grafica e disegnata in verde; gli altri colori hanno la stessa luminosita, quindi si leggono uguale.
    public static class Tema
    {
        public static readonly string[] Nomi = { "nero", "blu", "verde", "grafite", "prugna" }; // il primo e quello di partenza
        static readonly Dictionary<string, string> Tavole = new Dictionary<string, string>
        {
            { "nero", "07231A>0A0B0D 0B2D21>0F1113 0F3628>15181B 113B2C>1A1D21 12281E>15181B 184D39>1D2125 184D3A>0F1113 1D4B39>26292E 1D5742>24272B 28664E>2B2F34 357A61>565B62 699F88>5F646B 6FA68E>7C8189 8FBFA9>9A9DA3 9DB5A8>9A9DA3 4F8069>5A5F66 B3CABD>A3A6AC CBDDD2>C9CACB CFE0D5>D5D6D6 051A12>050607 06190F>08090B F7F2E6>ECEBE6 FF8B3D>F0A63C FFA262>FFBE62 E8752A>D98F25 231003>15110A BFE9C9>8FDCAE" },
            { "blu", "07231A>111D34 0B2D21>162542 0F3628>1C2D4E 113B2C>1F3255 12281E>172337 184D39>29416E 1D4B39>2B4068 1D5742>304A7A 28664E>3B588D 357A61>4A6AA5 699F88>7592C5 6FA68E>7B99CD 8FBFA9>99B3E3 9DB5A8>A1AFC9 4F8069>5A74A4 B3CABD>B6C4DD CBDDD2>CDD8ED CFE0D5>D1DCEF 051A12>0B1528 06190F>0A1427 184D3A>29416E" },
            { "grafite", "07231A>1B1E21 0B2D21>23262B 0F3628>2A2E34 113B2C>2E3338 12281E>202326 184D39>3D434A 1D4B39>3C4148 1D5742>464C54 28664E>535962 357A61>646C76 699F88>8C929B 6FA68E>9299A2 8FBFA9>ADB3BB 9DB5A8>ABAEB3 4F8069>6E747C B3CABD>C0C4C8 CBDDD2>D5D8DB CFE0D5>D9DBDE 051A12>131619 06190F>121518 184D3A>3D434A" },
            { "prugna", "07231A>291624 0B2D21>341D2E 0F3628>3E2437 113B2C>44273C 12281E>2E1C29 184D39>59344E 1D4B39>56344C 1D5742>643C58 28664E>744867 357A61>8A587B 699F88>AD82A0 6FA68E>B588A7 8FBFA9>CCA4C0 9DB5A8>BDA7B5 4F8069>8D6581 B3CABD>D2BCCA CBDDD2>E3D2DD CFE0D5>E6D5E0 051A12>1F0F1A 06190F>1E0E1A 184D3A>59344E" }
        };
        static string nome; static Dictionary<string, string> ora;
        static Dictionary<string, string> Tavola(string n) { string v; return Tavole.TryGetValue(n, out v) ? v.Split(' ').ToDictionary(x => x.Substring(0, 6), x => x.Substring(7)) : new Dictionary<string, string>(); }
        public static string Nome { get { if (nome == null) { if (Store.Pref("grafica", "") != "4") { try { Store.SetPref("grafica", "4"); Store.SetPref("colore", null); } catch (Exception) { } } nome = Store.Pref("colore", Nomi[0]); // con la grafica nuova si parte tutti dal nero, poi ognuno sceglie
                if (!Nomi.Contains(nome)) nome = Nomi[0]; } return nome; } }
        public static void Scegli(string n) { Store.SetPref("colore", n); nome = n; ora = null; Album.Rifai(); Segno.Rifai(); }
        static string Muta(string rgb) { if (ora == null) ora = Tavola(Nome); string v; return ora.TryGetValue(rgb, out v) ? v : rgb; }
        public static string Vesti(string xaml) { return System.Text.RegularExpressions.Regex.Replace(xaml, "#(D9)?([0-9A-F]{6})\"", m => "#" + m.Groups[1].Value + Muta(m.Groups[2].Value) + "\""); }
        public static Color Di(int rgb) { return Tinte.Da(Convert.ToInt32(Muta(rgb.ToString("X6")), 16)); }
        // Un colore di un altro tema, per i quadratini da scegliere.
        public static Color Campione(string n, int rgb) { string v; return Tinte.Da(Tavola(n).TryGetValue(rgb.ToString("X6"), out v) ? Convert.ToInt32(v, 16) : rgb); }
    }

    // Ogni famiglia di controlli ha una tinta sua, tutte della stessa forza e tutte dalla parte fredda.
    // Giallo, rosso e arancio restano fuori apposta: vogliono dire consiglio, problema e "premi qui".
    public static class Tinte
    {
        static readonly Dictionary<string, Color> famiglie = new Dictionary<string, Color>
        {
            { "Componenti", Da(0x8AD1C3) }, { "Windows", Da(0xACC0F2) }, { "Sicurezza", Da(0xB3CB97) }, { "Salute", Da(0xE8ADC6) }, { "Rete", Da(0x8DCBE7) }, { "Giochi", Da(0xCEB4E7) }, { "Periferiche", Da(0x9FD4B4) }
        };
        public static readonly Color Neutra = Da(0xCFD6C6), Carta = Da(0xF7F2E6); public static Color Notte { get { return Tema.Di(0x0B2D21); } }
        public static Color Da(int rgb) { return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); }
        public static Color Di(string famiglia) { Color c; return famiglia != null && famiglie.TryGetValue(famiglia, out c) ? c : Neutra; }
        public static Color Mix(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
        public static Brush Pieno(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        public static Pen Tratto(Color c, double w, PenLineCap cap) { var p = new Pen(Pieno(c), w) { StartLineCap = cap, EndLineCap = cap, LineJoin = cap == PenLineCap.Round ? PenLineJoin.Round : PenLineJoin.Miter }; p.Freeze(); return p; }
    }

    // I disegnini. Sono scritti in un modo cortissimo, su un quadrato di 48: tono, forma, misure.
    // Toni: t la tinta, s la stessa in ombra, h la stessa in luce, n il verde notte, w il bianco.
    // Forme: r rettangolo (x y largo alto raggio), c cerchio (x y raggio), p sagoma piena, l tratto (spessore, percorso), g sagoma ripetuta in tondo (quante volte, percorso).
    public static class Album
    {
        static readonly Dictionary<string, string> fogli = new Dictionary<string, string>
        {
            { "processore", "s l 2.6 M16,4 V44 M24,4 V44 M32,4 V44 M4,16 H44 M4,24 H44 M4,32 H44;t r 9 9 30 30 3;n r 15 15 18 18 1.5;h r 19 19 10 10 1;h c 12.2 12.2 1.3" },
            { "memoria", "s p M5,29 H22 V35 H5 Z M25,29 H43 V35 H25 Z;t r 3 13 42 18 2;n r 7 17 6.5 9 .8;n r 16 17 6.5 9 .8;n r 25.5 17 6.5 9 .8;n r 34.5 17 6.5 9 .8;n l 1.4 M9,32 V35 M13,32 V35 M17,32 V35 M29,32 V35 M33,32 V35 M37,32 V35" },
            { "video", "s p M10,30 H33 V39 H10 Z;h r 2.5 9 3.4 32 1;t r 6 12 39.5 21 2.5;n c 16.5 22.5 7.6;n c 34.5 22.5 7.6;s g 3 M0,0 C-3,-3 -1.5,-6.4 2,-6.4 C3,-3.6 2.4,-1.4 0,0 Z @16.5,22.5;s g 3 M0,0 C-3,-3 -1.5,-6.4 2,-6.4 C3,-3.6 2.4,-1.4 0,0 Z @34.5,22.5;h c 16.5 22.5 1.7;h c 34.5 22.5 1.7;n l 1.4 M14,36 V39 M18,36 V39 M22,36 V39 M26,36 V39" },
            { "disco", "t r 8 4 32 40 3.5;n c 24 20 12.5;s c 24 20 9.6;h c 24 20 3;h l 2.8 M34.5,38 L27.6,26.4;n c 34.5 38 3.1;h c 34.5 38 1.5;n l 1.8 M13,38 H21" },
            { "schermo", "s p M20,34 H28 L30,42 H18 Z;s r 14 40.5 20 3 1.2;t r 3 5 42 30 3;n r 6.5 8.5 35 23 1.2;t l 2.4 M11,25.5 L18,18 L23,22 L30,14 L37,19" },
            { "scudo", "t p M24,3.5 L41,9.5 V23 C41,33 34.5,40.5 24,44.5 C13.5,40.5 7,33 7,23 V9.5 Z;s p M24,3.5 L41,9.5 V23 C41,33 34.5,40.5 24,44.5 Z;w l 3.8 M15.8,24.2 L21.8,30.2 L32.8,18" },
            { "modem", "h l 2.6 M15.2,13.6 A12.4,12.4 0 0 1 32.8,13.6 M19.2,18.6 A6.8,6.8 0 0 1 28.8,18.6;h c 24 23 2;s l 2.8 M9.5,31 V15 M38.5,31 V15;t r 4 29 40 13 3;n c 11 35.5 1.7;n c 16.5 35.5 1.7;n l 2.2 M27,35.5 H37" },
            { "controller", "t p M14,12 H34 C40.5,12 43.5,19 45,29.5 C46,37 41,39.6 37.2,36.2 L31.6,31 H16.4 L10.8,36.2 C7,39.6 2,37 3,29.5 C4.5,19 7.5,12 14,12 Z;n l 3.2 M11.4,21 H18.6 M15,17.4 V24.6;n c 32 23.6 2;n c 36 19 2;s p M21,12 H27 V16 H21 Z" },
            { "ventola", "t r 5 5 38 38 5;n c 24 24 16.4;t g 5 M0,0 C-1.4,-5 -1,-11.6 3.4,-14.6 C8.2,-13.4 10.6,-10.4 10.4,-7.6 C6.4,-7.4 2.6,-5 0,0 Z @24,24;h c 24 24 3.6;s c 9.6 9.6 1.5;s c 38.4 9.6 1.5;s c 9.6 38.4 1.5;s c 38.4 38.4 1.5" },
            { "cestino", "s l 2.8 M18.5,9.5 V5.6 H29.5 V9.5;t p M10.5,17 H37.5 L35.4,41 A3,3 0 0 1 32.4,43.8 H15.6 A3,3 0 0 1 12.6,41 Z;s r 7 9.5 34 5.4 1.5;n l 2.4 M18.6,22.5 L19.4,38 M24,22.5 V38 M29.4,22.5 L28.6,38" },
            { "orologio", "t c 24 24 20;n c 24 24 15.6;t l 2 M24,10.6 V13 M24,35 V37.4 M10.6,24 H13 M35,24 H37.4;h l 3 M24,15.6 V24 L30.4,28.4" },
            { "finestra", "t r 3 6 42 36 3.5;s p M6.5,6 H41.5 A3.5,3.5 0 0 1 45,9.5 V14 H3 V9.5 A3.5,3.5 0 0 1 6.5,6 Z;h c 8.6 10 1.4;h c 13 10 1.4;n r 7 18 13 20 1.2;n r 23 18 18 8 1.2;n r 23 29 18 9 1.2" },
            { "salute", "t p M24,43 C10,33 3.5,26 3.5,17 C3.5,10 8.6,5.6 14.4,5.6 C18.6,5.6 22,7.8 24,11.4 C26,7.8 29.4,5.6 33.6,5.6 C39.4,5.6 44.5,10 44.5,17 C44.5,26 38,33 24,43 Z;n l 3 M8.6,23.5 H16.6 L20.6,16.5 L26,31 L29.6,23.5 H39.4" },
            { "accensione", "t c 24 24 20;n l 3.8 M24,12 V23.4 M16.4,16.6 A11,11 0 1 0 31.6,16.6" },
            { "pacco", "h p M20.2,4 H27.8 V17 H35.4 L24,29 L12.6,17 H20.2 Z;t p M4,28 H15 L18,33 H30 L33,28 H44 V40.5 A3,3 0 0 1 41,43.5 H7 A3,3 0 0 1 4,40.5 Z;s r 4 38 40 5.5 2.6" },
            { "levette", "s l 3 M11,5 V43 M24,5 V43 M37,5 V43;t r 5 11 12 9 2;t r 18 27 12 9 2;t r 31 15 12 9 2;n l 1.8 M8.4,15.5 H13.6 M21.4,31.5 H26.6 M34.4,19.5 H39.6" },
            { "ingranaggio", "t g 8 M-4,-21 H4 L5.4,-12 H-5.4 Z @24,24;t c 24 24 15.4;n c 24 24 7;s c 24 24 3" },
            { "tessera", "t r 3 9 42 30 3.5;n c 15 20 4.4;n p M7.6,33.4 C7.6,28.4 10.6,26.2 15,26.2 S22.4,28.4 22.4,33.4 Z;n l 2.4 M28,18.5 H39 M28,25 H39 M28,31.5 H34" },
            { "campana", "s c 24 38.4 4.8;h c 24 6 2.6;t p M24,6.4 C32,6.4 36,12.4 36,20 V27.6 L40.6,35 H7.4 L12,27.6 V20 C12,12.4 16,6.4 24,6.4 Z;n l 2.4 M17.6,26 V20 C17.6,16.4 19,13.6 21.4,12.4" },
            { "tavolozza", "t p M24,5 C12,5 4,13.2 4,24 C4,35 12.6,43 23,43 C27,43 28.4,40.4 27.4,37.4 C26.4,34.2 28.4,31.4 32,31.4 H37 C41.6,31.4 44,28 44,23 C44,12.6 35,5 24,5 Z;n c 13.4 23.4 3.1;n c 18.6 14.6 3.1;n c 28.6 12.8 3.1;h c 36.6 19.4 3.1" },
            { "diario", "t r 9 4 32 40 3;s p M12,4 H17 V44 H12 A3,3 0 0 1 9,41 V7 A3,3 0 0 1 12,4 Z;n l 2.4 M22.5,13.5 H35.5 M22.5,20.5 H35.5 M22.5,27.5 H30" },
            { "lucchetto", "s l 4.4 M15.4,23 V14.6 A8.6,8.6 0 0 1 32.6,14.6 V23;t r 8 20.5 32 23.5 3.5;n c 24 30 3.2;n l 3 M24,30 V36.6" },
            { "batteria", "s r 41 19 4.6 10 1.4;t r 3 13 38.5 22 3.5;n r 7 17 30.5 14 1.4;h r 9 19 17 10 .8" },
            { "termometro", "t l 11.4 M24,10 V31;t c 24 35.6 8.8;n l 4.6 M24,11 V34;n c 24 35.6 5.2;h l 2.4 M24,21 V35;h c 24 35.6 3;s l 2.4 M35,11 H40 M35,18 H38 M35,25 H40" },
            { "cavo", "h r 16.5 4 15 9 1;t r 13 11.5 22 17 2.5;s p M17.5,28.5 H30.5 L28,35 H20 Z;s l 4 M24,35 V38 C24,42 28,43.6 34,43.6;n l 2 M19,16.5 V23.5 M24,16.5 V23.5 M29,16.5 V23.5" },
            { "programmi", "t r 5 5 17 17 2.5;s r 26 5 17 17 2.5;s r 5 26 17 17 2.5;t r 26 26 17 17 2.5" },
            { "foto", "t r 3 8 42 32 3;n r 6.5 11.5 35 25 1.2;h c 15.4 19.4 3.6;t p M6.5,35.3 L18,25 L25.5,31.5 L31.5,26 L41.5,35.3 V37 H6.5 Z" },
            { "foglio", "t p M11.6,4 H29.6 L40,14.4 V41.4 A2.6,2.6 0 0 1 37.4,44 H11.6 A2.6,2.6 0 0 1 9,41.4 V6.6 A2.6,2.6 0 0 1 11.6,4 Z;s p M29.6,4 L40,14.4 H29.6 Z;n l 2.4 M15.6,21.5 H33 M15.6,28.5 H33 M15.6,35.5 H26" },
            { "mirino", "t c 24 24 17.6;n c 24 24 13.6;t l 3.4 M24,3.5 V15 M24,33 V44.5 M3.5,24 H15 M33,24 H44.5;h c 24 24 2.4" },
            { "mouse", "t r 12.5 4 23 40 11.5;s p M24,4 A11.5,11.5 0 0 1 35.5,15.5 V20 H24 Z;n l 2 M24,4 V20 M12.5,20 H35.5;h r 22 9 4 8 2" },
            { "tastiera", "t r 3 12 42 25 3;n r 7 16 5 4.6 .9;n r 14 16 5 4.6 .9;n r 21 16 5 4.6 .9;n r 28 16 5 4.6 .9;n r 35 16 6 4.6 .9;n r 7 22.6 7 4.6 .9;n r 16 22.6 5 4.6 .9;n r 23 22.6 5 4.6 .9;n r 30 22.6 11 4.6 .9;h r 14 29.2 20 4.4 .9;n r 7 29.2 5 4.4 .9;n r 36 29.2 5 4.4 .9" },
            { "megafono", "s p M12,29 H19.5 L22,41 H14.6 Z;t p M7,17.5 H15 L33,7.5 V39.5 L15,29.5 H7 A2,2 0 0 1 5,27.5 V19.5 A2,2 0 0 1 7,17.5 Z;h l 3 M38.6,17.4 A8,8 0 0 1 38.6,29.6" },
            { "chiave", "t p M43,12.4 A11.4,11.4 0 0 1 28,26.8 L15.4,39.6 A4.9,4.9 0 0 1 8.4,32.6 L21.2,20 A11.4,11.4 0 0 1 35.6,5 L28.8,11.8 L30.2,17.8 L36.2,19.2 Z;n c 12.2 35.8 1.9" },
            { "tachimetro", "t p M3.6,30.5 A20.4,20.4 0 1 1 44.4,30.5 V36 A3,3 0 0 1 41.4,39 H6.6 A3,3 0 0 1 3.6,36 Z;n l 2.4 M10,30 H13 M14,19.6 L16.2,21.8 M24,15.4 V18.4 M38,30 H35;h l 3.6 M24,31 L33,20.6;n c 24 31 4.2;h c 24 31 1.6" }
        };
        // Quale disegno e quale famiglia: per i titoli dei gruppi e per i controlli.
        static readonly Dictionary<string, string> titoli = new Dictionary<string, string>
        {
            { "Aspetto", "tavolozza|Salute" },
            { "Prestazioni", "tachimetro|Giochi" }, { "Windows più pulito", "finestra|Windows" }, { "Periferiche", "mouse|Periferiche" }, { "Giochi che non apri da tanto", "controller|Giochi" }, { "Meno processi", "processore|Componenti" }, { "Controlli dei server", "scudo|Windows" }, { "Processi aperti", "programmi|Windows" }, { "Si fanno dalle Impostazioni di Windows", "ingranaggio|Windows" }, { "Quello che OkCapo non fa, e perché", "scudo|Sicurezza" },
            { "Programmi aperti da chiudere", "programmi|Windows" }, { "Restano accesi da soli", "accensione|Windows" }, { "Memoria e BIOS", "memoria|Componenti" }, { "Mentre giochi", "tachimetro|Giochi" }, { "Potenza sbloccata", "processore|Giochi" }, { "Partita in corso", "controller|Giochi" }, { "I tuoi FPS", "tachimetro|Salute" }, { "La pagella", "foglio|Salute" }, { "Quando si è chiuso da solo", "programmi|Salute" }, { "Impostazioni del gioco", "levette|Giochi" }, { "Profilo massimi FPS", "tachimetro|Giochi" }, { "Grafica di FiveM", "video|Giochi" }, { "Il tuo collegamento", "modem|Rete" }, { "Migliorare il router", "chiave|Rete" }, { "Cose che non cambiano il ping", "foglio|Rete" },
            { "Con gli strumenti di Windows", "finestra|Windows" }, { "Windows", "finestra|Windows" }, { "Facoltativi", "pacco|Windows" }, { "Scheda video", "video|Componenti" }, { "Programmi", "programmi|Windows" }, { "Cambiate adesso", "levette|" }, { "Diario", "diario|" },
            { "Guardiano", "campana|Sicurezza" }, { "OkCapo su questo PC", "schermo|Windows" }, { "Profilo", "tessera|" }, { "Cosa esce dal tuo PC", "lucchetto|Sicurezza" }, { "Foto dei giochi", "foto|Giochi" }, { "Componenti", "processore|Componenti" }, { "Sicurezza", "scudo|Sicurezza" }, { "Salute", "salute|Salute" }, { "Rete", "modem|Rete" }, { "Giochi", "controller|Giochi" },
            { "Quanto la usano", "tessera|" }, { "Persone al giorno", "tessera|" }, { "Tempo d'uso al giorno", "orologio|" }, { "Versioni", "pacco|" }, { "La tua chiave", "lucchetto|Sicurezza" },
            { "pagina:Migliora", "levette|Windows" }, { "pagina:Gioca", "controller|Giochi" }, { "pagina:Rete e Wi-Fi", "modem|Rete" }, { "pagina:Avvio", "accensione|Windows" }, { "pagina:Pulizia", "cestino|Componenti" }, { "pagina:Aggiornamenti", "pacco|Windows" }, { "pagina:Cronologia", "orologio|" }, { "pagina:I trucchi dei tweaker: cosa è vero", "chiave|Giochi" }, { "Su questo PC", "schermo|Windows" }, { "Questi servono davvero", "tachimetro|Giochi" }, { "Non ho trovato una prova seria che servano", "foglio|Windows" }, { "Meglio lasciarli stare", "scudo|Sicurezza" }, { "pagina:Impostazioni", "ingranaggio|" }, { "pagina:Novità", "megafono|Windows" }, { "pagina:Amministratore", "tessera|" }
        };
        static readonly Dictionary<string, string> controlli = new Dictionary<string, string>
        {
            { "memoria", "memoria" }, { "velocita-memoria", "memoria" }, { "canali", "memoria" }, { "scheda", "video" }, { "slot", "video" }, { "finestra-video", "video" }, { "portatile", "batteria" }, { "velocita-vera", "processore" }, { "freno-processore", "termometro" }, { "driver-video", "video" }, { "cavo-schermo", "cavo" }, { "schermi", "schermo" }, { "disco-windows", "disco" }, { "salute-dischi", "disco" }, { "spazio", "disco" }, { "batteria", "batteria" }, { "temperature", "termometro" }, { "dispositivi", "cavo" },
            { "aggiornamenti", "pacco" }, { "riavvio", "accensione" }, { "acceso", "accensione" }, { "trim", "disco" }, { "avvio", "accensione" }, { "pulizia", "cestino" }, { "pesanti", "programmi" }, { "paging", "memoria" }, { "servizi", "ingranaggio" }, { "avvio-protetto", "lucchetto" }, { "tpm", "processore" }, { "integrita", "memoria" },
            { "spegnimenti", "accensione" }, { "schermate-blu", "schermo" }, { "blocchi-video", "video" }, { "errori-disco", "disco" }, { "programmi-bloccati", "programmi" }, { "collegamento", "cavo" }, { "vpn", "lucchetto" }, { "giochi-disco", "disco" }, { "mod-energia", "tachimetro" }, { "mouse", "mouse" }, { "tastiera", "tastiera" }, { "mod-tastiera", "tastiera" }, { "mod-tasti", "tastiera" }, { "mod-usb-sveglio", "cavo" }, { "giochi-fermi", "controller" }, { "mod-mouse", "mouse" }, { "mod-suggerimenti", "megafono" },
            { "gioco", "controller|Giochi" }, { "lavoro", "foglio|Windows" }, { "creo", "foto|Salute" }, { "misto", "programmi|Componenti" }, { "fps", "tachimetro|Giochi" }, { "comandi", "mouse|Componenti" }, { "@avvio", "accensione|Windows" }, { "@spazio", "disco|Componenti" }, { "pubblicita", "megafono|Windows" }, { "silenzio", "ventola|Componenti" }
        };
        public static Disegno Titolo(string testo, double lato) { return Fai(titoli, testo, lato); }
        public static Disegno Scelta(string id, double lato) { return Fai(controlli, controlli.ContainsKey("@" + id) ? "@" + id : id, lato); }
        static Disegno Fai(Dictionary<string, string> d, string chiave, double lato) { string s; if (chiave == null || !d.TryGetValue(chiave, out s) || s.IndexOf('|') < 0) return null; var p = s.Split('|'); return new Disegno(p[0], p[1], lato); }
        public static Disegno Controllo(string id, string famiglia, double lato)
        {
            string s = null; if (id != null) controlli.TryGetValue(id, out s); if (s == null || s.IndexOf('|') >= 0) { titoli.TryGetValue(famiglia ?? "", out s); s = (s ?? "ingranaggio|").Split('|')[0]; }
            return new Disegno(s, famiglia, lato);
        }

        static readonly Dictionary<string, Drawing> pronti = new Dictionary<string, Drawing>(); public static void Rifai() { pronti.Clear(); }
        public static Drawing Prendi(string nome, string famiglia)
        {
            Drawing d; string k = nome + "|" + famiglia; if (pronti.TryGetValue(k, out d)) return d;
            Color t = Tinte.Di(famiglia); var g = new DrawingGroup();
            using (var c = g.Open())
            {
                c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 48, 48)); // tiene fermo il quadrato
                foreach (var riga in fogli[nome].Split(';'))
                {
                    var p = riga.Split(new[] { ' ' }, 3); string resto = p[2];
                    Color col = p[0] == "t" ? t : p[0] == "s" ? Tinte.Mix(t, Tinte.Notte, 0.42) : p[0] == "h" ? Tinte.Mix(t, Tinte.Carta, 0.62) : p[0] == "n" ? Tinte.Notte : Tinte.Carta; var b = Tinte.Pieno(col);
                    if (p[1] == "r") { var v = Numeri(resto); c.DrawRoundedRectangle(b, null, new Rect(v[0], v[1], v[2], v[3]), v[4], v[4]); }
                    else if (p[1] == "c") { var v = Numeri(resto); c.DrawEllipse(b, null, new Point(v[0], v[1]), v[2], v[2]); }
                    else if (p[1] == "p") c.DrawGeometry(b, null, Geometry.Parse(resto));
                    else if (p[1] == "l") { int i = resto.IndexOf(' '); c.DrawGeometry(null, Tinte.Tratto(col, Num(resto.Substring(0, i)), PenLineCap.Round), Geometry.Parse(resto.Substring(i + 1))); }
                    else if (p[1] == "g")
                    {
                        int i = resto.IndexOf(' '), a = resto.IndexOf('@'), n = int.Parse(resto.Substring(0, i), CultureInfo.InvariantCulture); var o = resto.Substring(a + 1).Split(','); var f = Geometry.Parse(resto.Substring(i + 1, a - i - 1));
                        c.PushTransform(new TranslateTransform(Num(o[0]), Num(o[1]))); for (int j = 0; j < n; j++) { c.PushTransform(new RotateTransform(360.0 * j / n)); c.DrawGeometry(b, null, f); c.Pop(); } c.Pop();
                    }
                }
            }
            g.Freeze(); pronti[k] = g; return g;
        }
        static double Num(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
        static double[] Numeri(string s) { return s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Num).ToArray(); }
        public static IEnumerable<string> Nomi { get { return fogli.Keys; } }
    }

    // Un disegnino, con lo stato in un angolo quando serve.
    public class Disegno : FrameworkElement
    {
        public readonly string Nome, Famiglia; Level? stato; Brush fondo;
        public Disegno(string nome, string famiglia, double lato) { Nome = nome; Famiglia = famiglia; Width = Height = lato; IsHitTestVisible = false; }
        public Disegno Con(Level s, Brush sfondo) { stato = s; fondo = sfondo; InvalidateVisual(); return this; }
        protected override void OnRender(DrawingContext d)
        {
            double k = ActualWidth / 48; d.PushTransform(new ScaleTransform(k, k)); d.DrawDrawing(Album.Prendi(Nome, Famiglia)); d.Pop();
            if (stato == null) return; double r = 9; var c = new Point(ActualWidth - 3, ActualHeight - 3);
            d.DrawEllipse(fondo, null, c, r + 2.5, r + 2.5); Segno.Traccia(d, c, r, stato.Value);
        }
    }

    // Il segno di stato: forma e segno diversi per ognuno, cosi si capisce anche senza colori.
    public class Segno : FrameworkElement
    {
        static Dictionary<Level, Color> colori; public static void Rifai() { colori = null; }
        public static Dictionary<Level, Color> Colori { get { return colori ?? (colori = new Dictionary<Level, Color> { { Level.Ok, Tinte.Da(0xD9F2DF) }, { Level.Info, Tema.Di(0xCFE0D5) }, { Level.Advice, Tinte.Da(0xF9CC4A) }, { Level.Problem, Tinte.Da(0xFF7F70) }, { Level.Unknown, Tema.Di(0x9DB5A8) }, { Level.Running, Tinte.Da(0xFF8B3D) }, { Level.Waiting, Tema.Di(0x4F8069) } }); } }
        readonly Level stato;
        public Segno(Level s, double lato) { stato = s; Width = Height = lato; IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext d) { Traccia(d, new Point(ActualWidth / 2, ActualHeight / 2), ActualWidth / 2, stato); }
        public static void Traccia(DrawingContext d, Point c, double r, Level s)
        {
            var col = Colori[s]; var b = Tinte.Pieno(col); var ink = Tema.Di(0x06190F); double k = r / 10; d.PushTransform(new TranslateTransform(c.X, c.Y)); d.PushTransform(new ScaleTransform(k, k));
            if (s == Level.Ok) { d.DrawEllipse(b, null, new Point(), 9.6, 9.6); Riga(d, ink, 2.6, "M-4.6,0.4 L-1.4,3.6 L4.8,-3.4"); }
            else if (s == Level.Problem) { Forma(d, b, "M-4,-9.6 H4 L9.6,-4 V4 L4,9.6 H-4 L-9.6,4 V-4 Z"); Riga(d, ink, 2.6, "M-3.4,-3.4 L3.4,3.4 M3.4,-3.4 L-3.4,3.4"); }
            else if (s == Level.Advice) { Forma(d, b, "M-1.7,-8.8 A2,2 0 0 1 1.7,-8.8 L9.8,6.2 A2,2 0 0 1 8.1,9.2 H-8.1 A2,2 0 0 1 -9.8,6.2 Z"); Riga(d, ink, 2.4, "M0,-3.4 V2"); d.DrawEllipse(Tinte.Pieno(ink), null, new Point(0, 5.9), 1.45, 1.45); }
            else if (s == Level.Info) { d.DrawEllipse(null, Tinte.Tratto(col, 1.9, PenLineCap.Flat), new Point(), 8.6, 8.6); d.DrawEllipse(b, null, new Point(0, -4), 1.45, 1.45); Riga(d, col, 2.3, "M0,-0.4 V4.6"); }
            else if (s == Level.Unknown) { var p = new Pen(b, 1.9) { DashStyle = new DashStyle(new[] { 1.9, 1.65 }, 0) }; d.DrawEllipse(null, p, new Point(), 8.6, 8.6); Riga(d, col, 2.1, "M-2.6,-2.4 A2.7,2.7 0 1 1 1.2,0 C0.3,0.5 0,0.9 0,1.8"); d.DrawEllipse(b, null, new Point(0, 4.9), 1.35, 1.35); }
            else if (s == Level.Running) d.DrawEllipse(b, null, new Point(), 4.4, 4.4);
            else d.DrawEllipse(null, Tinte.Tratto(col, 1.9, PenLineCap.Flat), new Point(), 4, 4);
            d.Pop(); d.Pop();
        }
        static void Riga(DrawingContext d, Color c, double w, string g) { d.DrawGeometry(null, Tinte.Tratto(c, w, PenLineCap.Round), Geometry.Parse(g)); }
        static void Forma(DrawingContext d, Brush b, string g) { d.DrawGeometry(b, null, Geometry.Parse(g)); }
    }

    // Le parti che il marchio e il quadrante hanno in comune: la tacca e la spunta.
    public static class Anello
    {
        public static void Tacca(DrawingContext d, Brush b, Pen p, Point c, double angolo, double dentro, double fuori, double largo)
        {
            d.PushTransform(new RotateTransform(angolo * 180 / Math.PI + 90, c.X, c.Y)); double r = Math.Min(largo / 2, Math.Max(0.6, largo * 0.22));
            d.DrawRoundedRectangle(b, p, new Rect(c.X - largo / 2, c.Y - fuori, largo, Math.Max(0.1, fuori - dentro)), r, r); d.Pop();
        }
        // Un alone corto attorno alla tacca appena accesa. Si vede solo durante la scansione.
        public static void Alone(DrawingContext d, Color col, Point c, double angolo, double dentro, double fuori, double largo, double forza)
        {
            for (int i = 3; i >= 1; i--) { var b = Tinte.Pieno(Color.FromArgb((byte)(25 * forza), col.R, col.G, col.B)); double g = largo * 0.42 * i; Tacca(d, b, null, c, angolo, dentro - g, fuori + g, largo + 2 * g); }
        }
        public static void Spunta(DrawingContext d, Brush b, Point c, double raggio, double quanto, double peso = 0.2)
        {
            if (quanto <= 0) return; var p = new[] { new Point(-0.50, 0.03), new Point(-0.15, 0.37), new Point(0.50, -0.38) }; double uno = (p[1] - p[0]).Length, due = (p[2] - p[1]).Length, fatto = Math.Min(1, quanto) * (uno + due);
            var g = new StreamGeometry(); Func<Point, Point> a = q => new Point(c.X + q.X * raggio, c.Y + q.Y * raggio);
            using (var s = g.Open()) { s.BeginFigure(a(p[0]), false, false); s.LineTo(a(p[0] + (p[1] - p[0]) * Math.Min(1, fatto / uno)), true, false); if (fatto > uno) s.LineTo(a(p[1] + (p[2] - p[1]) * ((fatto - uno) / due)), true, false); }
            g.Freeze(); d.DrawGeometry(null, new Pen(b, raggio * peso) { LineJoin = PenLineJoin.Miter, StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, g);
        }
        // La spunta del marchio: il braccio lungo esce dal varco lasciato dalle tacche in alto a destra.
        static Brush oro; public static Brush Oro { get { if (oro == null) { oro = new LinearGradientBrush(Tinte.Da(0xFFC05A), Tinte.Da(0xF08A1E), 90); oro.Freeze(); } return oro; } }
        public static bool Varco(double angolo) { double x = (angolo * 180 / Math.PI + 45) % 360; if (x < 0) x += 360; return x < 38 || x > 322; }
        public static void Firma(DrawingContext d, Point c, double r, double quanto, double peso)
        {
            if (quanto <= 0) return; var p = new[] { new Point(-0.46, 0.02), new Point(-0.08, 0.38), new Point(0.76, -0.62) }; double uno = (p[1] - p[0]).Length, due = (p[2] - p[1]).Length, fatto = Math.Min(1, quanto) * (uno + due);
            var g = new StreamGeometry(); Func<Point, Point> a = q => new Point(c.X + q.X * r, c.Y + q.Y * r);
            using (var s = g.Open()) { s.BeginFigure(a(p[0]), false, false); s.LineTo(a(p[0] + (p[1] - p[0]) * Math.Min(1, fatto / uno)), true, false); if (fatto > uno) s.LineTo(a(p[1] + (p[2] - p[1]) * ((fatto - uno) / due)), true, false); }
            g.Freeze(); d.DrawGeometry(null, new Pen(Oro, r * peso) { LineJoin = PenLineJoin.Miter, StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, g);
        }
        public static double Dolce(double k) { k = Math.Max(0, Math.Min(1, k)); return 1 - Math.Pow(1 - k, 3); }
    }

    // Il marchio: un anello di tacche con la spunta. Fermo quando non succede niente; durante la scansione gira e si accende con i controlli veri.
    public class Marchio : FrameworkElement
    {
        readonly int n; readonly Color spenta; double giro, accese, meta, spunta; bool lavora, viva; TimeSpan prima; double daGiro, daSpunta, t;
        public Marchio(double lato, int tacche, Color spenta) { n = tacche; this.spenta = spenta; Width = Height = lato; IsHitTestVisible = false; accese = meta = n; spunta = 1; Unloaded += (s, e) => Ferma(); Loaded += (s, e) => { if (lavora) Muovi(); }; }
        public void Lavora(int fatti, int tutti) { if (!lavora) { lavora = true; accese = 0; spunta = 0; } meta = tutti == 0 ? 0 : (double)n * fatti / tutti; if (Moto.Fermo) { accese = meta; InvalidateVisual(); } else Muovi(); }
        public void Finito(bool bene) { if (!lavora) return; lavora = false; meta = n; daGiro = giro; daSpunta = bene ? 0 : 1; t = 0; if (Moto.Fermo) { giro = 0; accese = n; spunta = 1; InvalidateVisual(); } else Muovi(); }
        // Si compone una volta sola, all'apertura; nelle domande le tacche accese dicono a che punto sei.
        public void Componi() { if (Moto.Fermo) return; accese = 0; meta = n; spunta = 0; daSpunta = 0; giro = daGiro = -0.9; t = -0.15; Muovi(); }
        public void Parte(double da, double a) { spunta = 0; daSpunta = 1; meta = n * a; accese = Moto.Fermo ? meta : n * da; parte = true; InvalidateVisual(); if (!Moto.Fermo) Muovi(); } bool parte;
        void Muovi() { if (viva) return; viva = true; prima = TimeSpan.Zero; CompositionTarget.Rendering += Passo; }
        void Ferma() { if (!viva) return; viva = false; CompositionTarget.Rendering -= Passo; }
        void Passo(object s, EventArgs e)
        {
            var ora = ((RenderingEventArgs)e).RenderingTime; if (prima == TimeSpan.Zero) { prima = ora; return; } double dt = Math.Min(0.05, (ora - prima).TotalSeconds); if (dt <= 0) return; prima = ora;
            if (accese < meta) accese = Math.Min(meta, accese + dt * n * (lavora ? 0.9 : 1.8)); bool basta;
            if (lavora) { giro = (giro + dt * 0.9) % (2 * Math.PI); basta = false; }
            else if (parte) basta = accese >= meta;
            else { t += dt; double fine = daGiro > Math.PI ? 2 * Math.PI : 0; giro = daGiro + (fine - daGiro) * Anello.Dolce(t / 0.7); spunta = Math.Max(daSpunta, Anello.Dolce((t - 0.35) / 0.4)); basta = t > 0.8 && accese >= meta; if (basta) giro = 0; }
            InvalidateVisual(); if (basta) Ferma();
        }
        protected override void OnRender(DrawingContext d)
        {
            double r = Math.Min(ActualWidth, ActualHeight) / 2; var c = new Point(ActualWidth / 2, ActualHeight / 2); var on = Tinte.Carta; double largo = 2 * Math.PI * r / n * (n > 16 ? 0.48 : 0.44), lungo = r * (n > 16 ? 0.19 : 0.26);
            for (int i = 0; i < n; i++)
            {
                double k = Math.Max(0, Math.Min(1, accese - i)), a = 2 * Math.PI * i / n - Math.PI / 2 + giro; if (lavora && k > 0 && k < 1 && r > 60) Anello.Alone(d, on, c, a, r - lungo, r, largo, 1 - k);
                var col = Tinte.Mix(spenta, on, k); if (spunta > 0 && Anello.Varco(2 * Math.PI * i / n - Math.PI / 2)) { if (spunta >= 1) continue; col.A = (byte)(255 * (1 - spunta)); } // le tacche in alto a destra fanno posto alla spunta
                Anello.Tacca(d, Tinte.Pieno(col), null, c, a, r - lungo, r, largo);
            }
            Anello.Firma(d, c, r, spunta, n > 16 ? 0.21 : 0.27);
        }
    }

    // L'andamento dell'ultimo minuto, sempre da 0 a 100 cosi le misure si confrontano fra loro. Il punto arancio e adesso.
    public class Andamento : FrameworkElement
    {
        readonly IList<double> v; readonly Brush sotto, linea; public Andamento(IList<double> valori, Brush riga, Brush area) { v = valori; linea = riga; sotto = area; IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth - 4, h = ActualHeight - 5; if (w < 20 || h < 8) return; const int n = 30; double y0 = h + 3; d.DrawRectangle(sotto, null, new Rect(0, y0, w, 1)); if (v.Count == 0) return;
            Func<int, Point> p = i => new Point(w - (v.Count - 1 - i) * w / (n - 1), y0 - 1 - (h - 2) * Math.Max(0, Math.Min(100, v[i])) / 100); int da = Math.Max(0, v.Count - n);
            if (v.Count - da > 1)
            {
                var l = new StreamGeometry(); using (var y = l.Open()) { y.BeginFigure(p(da), false, false); for (int i = da + 1; i < v.Count; i++) y.LineTo(p(i), true, true); }
                l.Freeze(); d.DrawGeometry(null, new Pen(linea, 1.75) { LineJoin = PenLineJoin.Round }, l);
            }
            d.DrawEllipse(Tinte.Pieno(Tinte.Da(0xFF8B3D)), null, p(v.Count - 1), 2.8, 2.8);
        }
    }

    // Le scritte che si muovono: una volta sola, sotto il secondo, e senza far aspettare chi legge.
    public static class Scritte
    {
        // Il titolo sale al suo posto, una riga dopo l'altra.
        public static void RigaPerRiga(TextBlock t)
        {
            if (Moto.Fermo) return; t.Opacity = 0;
            t.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                t.Opacity = 1; var pezzi = new List<int>(); var inizio = t.ContentStart; t.UpdateLayout(); // chiedere ContentStart rifa i conti: le righe si sanno solo dopo
                try { var riga = inizio.GetLineStartPosition(0); while (riga != null) { pezzi.Add(inizio.GetOffsetToPosition(riga)); int saltate; riga = riga.GetLineStartPosition(1, out saltate); if (saltate == 0) break; } } catch (Exception) { return; } var parole = t.Inlines.FirstInline as Run; if (pezzi.Count == 0 || parole == null) return;
                var col = ((SolidColorBrush)t.Foreground).Color; var tutti = new TextEffectCollection(); var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                for (int i = 0; i < pezzi.Count; i++)
                {
                    var su = new TranslateTransform(0, 18); var b = new SolidColorBrush(col) { Opacity = 0 }; var dopo = TimeSpan.FromMilliseconds(110 * i); int fine = i + 1 < pezzi.Count ? pezzi[i + 1] : 100000;
                    tutti.Add(new TextEffect(su, b, null, pezzi[i], fine - pezzi[i]));
                    var a1 = new DoubleAnimation(18, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = ease, BeginTime = dopo }; var a2 = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)) { BeginTime = dopo };
                    if (i == pezzi.Count - 1) a1.Completed += (s, e) => parole.TextEffects = null; su.BeginAnimation(TranslateTransform.YProperty, a1); b.BeginAnimation(Brush.OpacityProperty, a2);
                }
                parole.TextEffects = tutti;
            }));
        }
    }
    // Il controllo in corso, scritto come da tastiera: si riscrive solo la parte che cambia, e chi arriva dopo non aspetta.
    public class Battuta
    {
        readonly TextBlock t; string meta = "", dopo; double scritte, ferma; bool viva; TimeSpan prima;
        public Battuta(TextBlock testo) { t = testo; t.Unloaded += (s, e) => Ferma(); }
        public void Scrivi(string s)
        {
            if (viva) { dopo = s; return; } if (s != meta) Comincia(s);
        }
        void Comincia(string s)
        {
            int uguali = 0; while (uguali < s.Length && uguali < t.Text.Length && s[uguali] == t.Text[uguali]) uguali++; meta = s; scritte = uguali; ferma = 0;
            if (Moto.Fermo) { t.Text = s; return; } if (!viva) { viva = true; prima = TimeSpan.Zero; CompositionTarget.Rendering += Passo; }
        }
        void Ferma() { if (!viva) return; viva = false; CompositionTarget.Rendering -= Passo; }
        void Passo(object o, EventArgs e) 
        {
            var ora = ((RenderingEventArgs)e).RenderingTime; if (prima == TimeSpan.Zero) prima = ora; double dt = (ora - prima).TotalSeconds; prima = ora; scritte += dt * 110; int n = Math.Min(meta.Length, (int)scritte); t.Text = meta.Substring(0, n);
            if (n < meta.Length) return; ferma += dt; if (ferma < 0.16) return; // un attimo per leggerla: quelle arrivate nel frattempo si saltano, resta l'ultima
            string s = dopo; dopo = null; if (s != null && s != meta) Comincia(s); else Ferma();
        }
    }
}
