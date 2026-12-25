# OkCapo

**Controlla il tuo PC, ti dice come sta e lo migliora, un passo alla volta.** Gratis, per Windows 10 e 11, in italiano.

*[English summary below](#english-summary).*

![La pagina principale di OkCapo, con dati di esempio](immagini/pagina-principale.png)

## Scarica

**[Scarica OkCapo](https://github.com/okcapo-app/OkCapo/releases/latest/download/OkCapo.zip)** (file zip, meno di 1 MB). Poi: clic destro sul file, "Estrai tutto", e apri `OkCapo.exe`.

- **Windows può mostrare un avviso**, perché l'app non è ancora firmata. Se l'hai scaricata da questa pagina: "Ulteriori informazioni", poi "Esegui comunque".
- **Se Windows la blocca del tutto** (Controllo intelligente delle app, modalità S) o l'antivirus dice che è un virus, non aprirla e lascia le protezioni accese. Se vuoi, segnalalo nella pagina [Issues](https://github.com/okcapo-app/OkCapo/issues).
- Le novità di ogni versione sono in [NOVITA.md](NOVITA.md).

## Cosa fa

- **Controlla:** più di sessanta controlli su componenti, Windows, salute, rete, giochi, mouse, tastiera e schermi. Mentre controlla guarda e basta, non cambia niente.
- **Migliora:** propone le modifiche che servono a quel PC e spiega ognuna in parole semplici. Se scegli "Pensa a tutto tu" le fa da sola, e ricontrolla ogni settimana quando nessuno usa il PC. Altrimenti decidi tu quali fare. Si cambia in Impostazioni.
- **Torna indietro:** prima di cambiare un'impostazione scrive com'era. Dalla pagina Cronologia si rimette tutto a posto, una voce alla volta o insieme.
- **Aiuta quando giochi:** mette in silenzio i programmi in sottofondo e, se vuoi, chiude quelli che scegli tu. Quando esci li rimette normali.
- **Prepara la scheda video:** se vuoi, imposta il driver NVIDIA per un gioco solo e, sui PC con due schede, fa usare quella potente. Si annulla.
- **Guarda le impostazioni dei giochi:** le legge e dice cosa cambiare e perché. Cambia i file solo di FiveM e Minecraft, se premi tu il pulsante, e si annulla.
- **Mette le foto ai giochi:** usa quelle già sul PC e, se vuoi, prende dal negozio ufficiale quelle che mancano. Puoi anche sceglierne una tua.
- **Misura:** conta gli FPS veri, nei giochi che lo permettono solo in partita e non nei menu, dice cosa frena il gioco, trova gli scatti e spiega il motivo probabile dei cali. Il ritardo dei comandi è una stima, e lo dice.
- **Spiega cosa è andato storto:** se un gioco si chiude da solo, se il PC si spegne mentre giochi o, se accendi "Guarda anche la rete", quando la rete salta: dopo ti dice cosa è stato, per quello che si può sapere.
- **Pulisce:** cancella solo file che i programmi rifanno da soli. Questi non tornano, e l'app lo dice prima.
- **Prova la rete:** dice se il problema è il PC, il Wi-Fi o la linea. Riconosce da sola antenne che mancano, scheda che si blocca, rete lenta e canale affollato. Non chiede mai la password del router.

## Cosa non fa

- Non spegne antivirus, firewall, aggiornamenti o altre protezioni, e non consiglia di farlo.
- Non "pulisce il registro", non "libera la RAM" e non promette miracoli. Se il PC è già a posto, lo dice.
- Non installa altri programmi, non mostra pubblicità e non si aggiorna mai di nascosto: lo fa da sola solo se le hai detto di sì, e alla prima apertura te lo dice. Altrimenti ti avvisa e parte solo se premi "Aggiorna".
- Non entra nei giochi e non tocca antitrucchi, antivirus e i servizi di Windows che i server di gioco possono controllare.
- Non cerca punti deboli da sfruttare. Sulla sicurezza legge solo lo stato che Windows stesso dichiara, per esempio se l'antivirus è acceso.

## Cosa cambia nel PC

All'inizio OkCapo ti chiede se deve pensare a tutto lei, e prima ti dice cosa farà. Se dici di sì fa da sola solo quello che si può annullare: non cancella file, non toglie giochi e non rimette una modifica che hai tolto. Se scegli tu, la prima volta ogni modifica parte solo dopo la tua conferma. Se nella lista lasci la spunta su "D'ora in poi fallo da solo", dopo i controlli successivi OkCapo fa da sola quelle che ti proporrebbe già scelte. Quelle che valgono per tutto il PC passano anche dalla conferma di Windows. L'elenco completo, con i valori esatti, è in [`src/Catalog.cs`](src/Catalog.cs). Le voci della scheda video sono in [`src/Driver.cs`](src/Driver.cs) e [`src/Force.cs`](src/Force.cs), quelle del piano energetico in [`src/Brakes.cs`](src/Brakes.cs). La risoluzione dello schermo e dei giochi non viene mai cambiata.

## Come si installa e come si toglie

Si apre `OkCapo.exe`. Prima del primo controllo c'è una spunta, già messa, "Installa OkCapo e accendila col PC": se la lasci, OkCapo si copia in una cartella fissa, si mette nel menu Start e sul desktop e si accende col PC, con una piccola icona vicino all'orologio e senza finestre. Se la togli non installa niente. Si cambia quando vuoi da Impostazioni.

Dalla 4.9 può aggiornarsi da sola: te lo chiede una volta, si cambia in Impostazioni, e lo fa solo a finestra chiusa, senza giochi aperti e quando nessuno sta usando il PC. Aspetta almeno sei ore da quando vede la versione nuova. Se la nuova non parte, rimette quella di prima. La volta dopo si apre sulla pagina "Novità", che dice cosa cambia in ogni versione.

Per aggiornarlo a mano, dalla 4.6 in poi, basta un clic: quando OkCapo ti avvisa che c'è una versione nuova, premi "Aggiorna". La scarica da qui, controlla la firma e l'impronta, si mette al posto della vecchia e si riapre. Il foglietto firmato è [`aggiornamento.txt`](aggiornamento.txt), il controllo è in [`src/Renew.cs`](src/Renew.cs). La chiave che firma non è su GitHub: anche se qualcuno entrasse in questa pagina, OkCapo non installerebbe con un clic una versione non firmata. In questo passaggio Windows non mostra l'avviso blu, perché il file non arriva dal browser.

Se hai una versione più vecchia, o non hai installato OkCapo, scarica quella nuova, chiudi la finestra di OkCapo e aprila: chiede lei se mettersi al posto di quella vecchia.

Per toglierlo: Impostazioni di OkCapo, poi "Disinstalla", oppure App installate di Windows. Se non l'hai installato basta cancellare la cartella. Prima, se vuoi, annulla le modifiche dalla Cronologia. Il profilo e le partite restano sul PC: [PRIVACY.md](PRIVACY.md) spiega come toglierli.

## Privacy

OkCapo non manda i tuoi dati a nessuno. Una volta al giorno chiede a questa pagina qual è l'ultima versione: è una spunta all'inizio, e si spegne in Impostazioni. Se lasci accesa la voce "Foto dei giochi", chiede ai negozi ufficiali le copertine che non trova sul PC: il negozio vede quale gioco è stato chiesto e, come ogni sito, il tuo indirizzo internet. Mai il tuo nome. C'è anche un conteggio anonimo, spento finché non lo accendi tu. Tutto è spiegato in [PRIVACY.md](PRIVACY.md).

## Code signing policy

**Stato: le versioni pubblicate non sono ancora firmate.** Il progetto chiede la firma gratuita per i progetti aperti offerta da SignPath.io, con certificato di SignPath Foundation. Questa pagina verrà aggiornata se la richiesta viene accettata.

- Ogni versione da firmare viene costruita da GitHub Actions partendo da questo codice, mai da un PC privato.
- Autore, revisore e responsabile delle firme: chi possiede questo repository.
- Ogni firma viene approvata a mano.
- Privacy: [PRIVACY.md](PRIVACY.md).

## Costruirlo da soli

Serve solo Windows: usa il compilatore già presente nel sistema e non scarica niente.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
powershell -ExecutionPolicy Bypass -File pacchetto.ps1
```

Il programma finisce in `pronto`, lo zip in `per-gli-amici`. Con `build.ps1 -Prova` si costruisce la versione per le prove, che lavora su dati finti.

## Licenza

[GPL 3.0](LICENSE). I caratteri Barlow e IBM Plex Mono hanno la loro licenza, SIL Open Font License, in [`src/caratteri`](src/caratteri).

Le immagini e i nomi dei giochi sono dei loro proprietari. OkCapo non è collegata a Steam, Epic, Microsoft, Riot, Rockstar o altri, e non è approvata da loro. Dentro OkCapo non ci sono immagini di giochi.

---

## English summary

OkCapo is a free, open source PC check-up tool for Windows 10 and 11, with an Italian interface.

- Runs more than sixty read-only checks on hardware, Windows, health, network and games.
- Suggests a small set of settings changes, explains each one and applies only what the user confirms. Previous values are saved first, and every settings change can be undone from the History page. Deleted cache files cannot be restored, and the app says so.
- On request it sets two NVIDIA driver options for a single game, and picks the powerful GPU on PCs with two; both can be undone. It never overclocks.
- While you play, it quiets background programs and restores them afterwards. It reads game settings and explains what to change; it only writes the files of FiveM and Minecraft, on request, and that can be undone. It never enters game processes and never touches anti-cheats.
- After a match it explains what went wrong, as far as it can be known: game crashes (from the Windows event log and FiveM's own crash files, read only after the fact), sudden power-offs and, only if you turn it on, network drops.
- Starts with Windows (tray icon only) unless the user clears the box shown during setup.
- Never disables antivirus, firewall, updates or other protections. Bundles no other software, shows no ads and never updates itself behind your back: it does so by itself only if you agreed (asked once, can be turned off in Settings), with its window closed and no game running, after checking the signature. Otherwise it tells you when a new version is out and installs it only when you press "Aggiorna".
- Reads only the security status that Windows itself reports (for example, whether the antivirus is on). It does not scan for or exploit vulnerabilities.
- Uninstall from the app's Settings page or from Windows "Installed apps".
- Sends no personal data. Once a day it asks this GitHub page for the latest version number (a check box shown during setup, can be turned off). If the "Foto dei giochi" box is left on, it asks the official stores (Steam, Epic, Microsoft, GOG) for game covers it does not find on the PC; the store sees which game was requested and the IP address, nothing else. An anonymous usage count is opt-in: see [PRIVACY.md](PRIVACY.md).
- Game names and pictures belong to their owners. OkCapo is not affiliated with or endorsed by Steam, Epic, Microsoft, Riot, Rockstar or others, and ships no game pictures.

**Code signing policy:** releases are **not signed yet**. The project is applying for free code signing provided by SignPath.io, certificate by SignPath Foundation. Releases to be signed are built by GitHub Actions from this repository. Author, reviewer and approver: the repository owner. Privacy policy: [PRIVACY.md](PRIVACY.md).
