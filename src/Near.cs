using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace OkCapoApp
{
    // Si chiude la finestra mentre si gioca: OkCapo resta accesa vicino all'orologio, finisce il suo lavoro, dice com'e andata e poi si chiude da sola.
    public partial class MainUi
    {
        internal bool leaving; WF.NotifyIcon near; DispatcherTimer bye; internal static double ByeSeconds = 15; internal Action Goodbye;
        internal bool Near { get { return near != null; } }
        // true = la finestra si nasconde invece di chiudersi.
        bool StayNear()
        {
            if (leaving || !playing || near != null) return false; WF.NotifyIcon n;
            try
            {
                var menu = new WF.ContextMenu(new[] { new WF.MenuItem("Apri OkCapo", (s, e) => Front()) { DefaultItem = true }, new WF.MenuItem("-"), new WF.MenuItem("Smetti e chiudi", async (s, e) => { await StopPlaying(); Leave(); }) });
                n = new WF.NotifyIcon { Icon = Tray.Load(), Text = "OkCapo: sto seguendo la partita", ContextMenu = menu, Visible = true }; n.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) Front(); }; n.BalloonTipClicked += (s, e) => Front();
            }
            catch (Exception e) { Plain(e); return false; } // senza icona non si potrebbe piu riaprire: allora si chiude come sempre
            near = n; Win.Hide(); Rest(); Toast("Resto accesa vicino all'orologio e continuo a lavorare. Quando finisci di giocare ti dico com'è andata."); return true;
        }
        // A finestra nascosta la pagina e le immagini si lasciano andare: quella memoria serve al gioco. Quando la finestra torna, la pagina si rifa.
        bool resting;
        void Rest() { resting = true; visit++; page.Child = null; faces.Clear(); band = null; if (!lowering) { lowerTell = null; lowerDone = null; } /* la fascia dei processi si tirava dietro tutta la pagina, copertine comprese */ Art.Forget(); Task.Delay(1500).ContinueWith(t => { if (resting) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); } }); }
        internal void Wake() { if (!resting) return; resting = false; Go(Here); }
        void Toast(string t)
        {
#if !PROVA
            if (near != null) try { near.ShowBalloonTip(10000, "OkCapo", t, WF.ToolTipIcon.Info); } catch (Exception e) { Plain(e); }
#endif
        }
        // La partita e finita con la finestra chiusa: si dice com'e andata, poi OkCapo se ne va. Il guardiano, se e acceso, resta.
        void FinishNear(string text)
        {
            if (near == null) return; near.Text = "OkCapo: partita finita"; Toast(text); if (bye != null) bye.Stop(); bye = new DispatcherTimer { Interval = TimeSpan.FromSeconds(ByeSeconds) };
            bye.Tick += (s, e) => { bye.Stop(); if (near == null) return; if (playing) return; Leave(); }; bye.Start();
        }
        internal void ComeBack() { if (bye != null) bye.Stop(); var n = near; near = null; if (n != null) { n.Visible = false; n.Dispose(); } }
        internal void Leave() { leaving = true; ComeBack(); if (Goodbye != null) Goodbye(); else Win.Close(); }
    }
}
