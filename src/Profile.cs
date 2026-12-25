using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;

namespace OkCapoApp
{
    // Il profilo di chi usa OkCapo: nickname, password e le risposte alle tre domande.
    // Sta solo su questo PC. Della password si conserva un'impronta, mai la password.
    public static class Profile
    {
        const int Rounds = 210000;
        public static readonly string[] Uses = { "gioco", "lavoro", "creo", "misto" };
        public static readonly string[] AllWants = { "fps", "comandi", "avvio", "spazio", "pubblicita", "silenzio" };

        public static bool Exists { get { return Store.Pref("nick", "").Length > 0; } }
        public static string Nick { get { return Store.Pref("nick", ""); } }
        public static bool StayIn { get { return Store.Pref("resta", "1") == "1"; } set { Store.SetPref("resta", value ? "1" : "0"); } }
        public static bool Finished { get { return Store.Pref("domande", "") == "fatte"; } set { Store.SetPref("domande", value ? "fatte" : null); } }

        public static string Use { get { return Store.Pref("uso", "misto"); } set { Store.SetPref("uso", value); } }
        public static HashSet<string> Wants { get { return Read("vuole"); } set { Write("vuole", value); } }
        public static HashSet<string> Plays { get { return Read("gioca"); } set { Write("gioca", value); } }
        public static bool Gamer { get { return Use == "gioco" || Use == "misto"; } }
        static HashSet<string> Read(string n) { return new HashSet<string>(Store.Pref(n, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)); }
        static void Write(string n, IEnumerable<string> v) { Store.SetPref(n, string.Join("|", v.Select(x => x.Replace("|", " ")).ToArray())); }

        // Torna null se va bene, altrimenti cosa correggere.
        public static string Problem(string nick, string password)
        {
            nick = (nick ?? "").Trim();
            if (nick.Length < 2) return "Scrivi un nickname di almeno 2 lettere.";
            if (nick.Length > 24) return "Il nickname può avere al massimo 24 lettere.";
            if (nick.Any(char.IsControl)) return "Il nickname contiene caratteri che non posso usare.";
            if ((password ?? "").Length < 4) return "La password deve avere almeno 4 caratteri.";
            return null;
        }
        public static void Create(string nick, string password, bool stay)
        {
            var bad = Problem(nick, password); if (bad != null) throw new Friendly(bad);
            var salt = new byte[16]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(salt);
            Store.SetPref("giri", Rounds.ToString(CultureInfo.InvariantCulture));
            Store.SetPref("sale", Convert.ToBase64String(salt)); Store.SetPref("impronta", Convert.ToBase64String(Print(password, salt, Rounds)));
            StayIn = stay; Store.SetPref("nick", nick.Trim());
        }
        static byte[] Print(string password, byte[] salt, int rounds) { using (var k = new Rfc2898DeriveBytes(password, salt, rounds, HashAlgorithmName.SHA256)) return k.GetBytes(32); }
        public static bool Check(string password)
        {
            try
            {
                var want = Convert.FromBase64String(Store.Pref("impronta", "")); if (want.Length != 32) return false;
                var got = Print(password ?? "", Convert.FromBase64String(Store.Pref("sale", "")), int.Parse(Store.Pref("giri", "0"), CultureInfo.InvariantCulture));
                int diff = 0; for (int i = 0; i < 32; i++) diff |= want[i] ^ got[i]; return diff == 0;
            }
            catch (FormatException) { return false; }
            catch (ArgumentException) { return false; }
        }
        // Password dimenticata: si rifa il profilo. Le modifiche annullabili non si perdono, stanno in un altro file.
        public static void Reset() { foreach (var x in new[] { "nick", "sale", "impronta", "giri", "resta", "domande", "uso", "vuole", "gioca" }) Store.SetPref(x, null); }
    }
}
