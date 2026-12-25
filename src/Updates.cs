using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace OkCapoApp
{
    public class UpdateItem { public string Title, Info; }

    // Cosa Windows sa gia di dover aggiornare. Si chiede solo a Windows, senza cercare su internet.
    public class Updates
    {
        public Level Level; public string Title, Detail; public List<UpdateItem> Pending = new List<UpdateItem>(), Optional = new List<UpdateItem>();
        const string Definitions = "e0789628-ce08-4437-be74-2495b842f43b"; // gli elenchi dei virus: arrivano da soli, piu volte al giorno
        static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
        public static void Forget() { lock (gate) kept = null; } // dopo "Controlla adesso" la risposta vecchia non vale piu
        static readonly object gate = new object(); static Updates kept; static DateTime at;

        // La risposta vale cinque minuti: scansione e pagina Aggiornamenti usano la stessa.
        public static Updates Read()
        {
            lock (gate)
            {
                if (kept != null && DateTime.Now - at < TimeSpan.FromMinutes(5)) return kept; Updates u = null;
                var t = new Thread(() => { var x = new Updates(); try { x.Ask(); } catch (COMException e) { x.NotSure(e.ErrorCode); } catch (Exception e) { x.NotSure(0); Store.Log("ERRORE aggiornamenti: " + e.GetType().Name + ": " + e.Message); } u = x; }) { IsBackground = true }; t.SetApartmentState(ApartmentState.MTA); t.Start();
                if (!t.Join(35000) || u == null) { u = new Updates(); u.NotSure(0); return u; } if (u.Level != Level.Unknown) { kept = u; at = DateTime.Now; } return u;
            }
        }
        void NotSure(int code) { Level = Level.Unknown; Title = "Aggiornamenti non verificabili adesso"; Detail = "Windows non mi ha risposto" + (code != 0 ? " (codice " + code.ToString("X8") + ")" : "") + ". Controlla tu con Windows Update."; Pending.Clear(); Optional.Clear(); }

        void Ask()
        {
            if (Reg.Int("HKLM", @"SYSTEM\CurrentControlSet\Services\wuauserv", "Start", 3) == 4) { Level = Level.Problem; Title = "Gli aggiornamenti di Windows sono spenti"; Detail = "Qualcuno o qualche programma li ha disattivati: il PC non riceve più protezioni. Rimettili con lo stesso programma, oppure fatti aiutare."; return; }
            dynamic ses = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session", true)); ses.ClientApplicationID = "OkCapo"; dynamic q = ses.CreateUpdateSearcher(); q.Online = false; dynamic res = q.Search("IsInstalled=0 and IsHidden=0"); int rc = (int)res.ResultCode; if (rc != 2 && rc != 3) { NotSure(0); return; }
            int n = (int)res.Updates.Count;
            for (int i = 0; i < n; i++)
            {
                dynamic u = res.Updates.Item(i); bool defs = false; dynamic cats = u.Categories; for (int c = 0; c < (int)cats.Count; c++) if (string.Equals((string)cats.Item(c).CategoryID, Definitions, StringComparison.OrdinalIgnoreCase)) defs = true; if (defs) continue;
                bool driver = (int)u.Type == 2, choice = driver || (bool)u.BrowseOnly; try { if ((int)u.DeploymentAction == 4) choice = true; } catch (Exception) { } var x = new UpdateItem { Title = (string)u.Title, Info = driver ? "Driver." : (bool)u.IsDownloaded ? "Già scaricato: manca solo l'installazione." : "Da scaricare." }; (choice ? Optional : Pending).Add(x);
            }
            DateTime? last = null; try { dynamic au = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.AutoUpdate", true)); object d = au.Results.LastSearchSuccessDate; if (d is DateTime && ((DateTime)d).Year > 2000) last = DateTime.SpecifyKind((DateTime)d, DateTimeKind.Utc).ToLocalTime(); } catch (Exception) { }
            string when = last == null ? "" : " Ultimo controllo di Windows: " + last.Value.ToString("d MMMM yyyy", It) + "."; DateTime until;
            bool paused = DateTime.TryParse(Convert.ToString(Reg.Get("HKLM", @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesExpiryTime")), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out until) && until > DateTime.UtcNow;
            if (paused && until > DateTime.UtcNow.AddDays(60)) { Level = Level.Advice; Title = "Gli aggiornamenti sono fermi per molto tempo"; Detail = "Qualcuno o qualche programma li ha messi in pausa fino al " + until.ToLocalTime().ToString("d MMMM yyyy", It) + ": intanto il PC non riceve protezioni. Apri Windows Update e premi “Riprendi aggiornamenti”." + when; }
            else if (Pending.Count > 0) { Level = Level.Advice; Title = Pending.Count == 1 ? "C'è un aggiornamento di Windows da installare" : "Ci sono " + Pending.Count + " aggiornamenti di Windows da installare"; Detail = "Installali quando non stai giocando: può servire un riavvio." + when; }
            else if (paused) { Level = Level.Info; Title = "Gli aggiornamenti sono in pausa"; Detail = "Ripartono da soli il " + until.ToLocalTime().ToString("d MMMM", It) + "." + when; }
            else if (last != null && (DateTime.Now - last.Value).TotalDays > 14) { Level = Level.Info; Title = "Windows non cerca aggiornamenti da un po'"; Detail = "Se il PC è stato spento è normale. Premi “Controlla adesso”." + when; }
            else if (last == null) { Level = Level.Unknown; Title = "Non so quando Windows ha cercato aggiornamenti"; Detail = "Non ne risultano da installare, ma non riesco a leggere la data dell'ultimo controllo. Premi “Controlla adesso”."; }
            else { Level = Level.Ok; Title = "Nessun aggiornamento importante in attesa"; Detail = (Optional.Count > 0 ? (Optional.Count == 1 ? "Ce n'è uno facoltativo" : "Ce ne sono " + Optional.Count + " facoltativi") + ", non urgenti." : "Windows non segnala niente da installare.") + when; }
        }
        public static bool RebootWaiting()
        {
            if (Reg.Exists("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired") || Reg.Exists("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")) return true;
            try { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.SystemInfo", true)); return (bool)s.RebootRequired; } catch (Exception) { return false; }
        }
    }
}
