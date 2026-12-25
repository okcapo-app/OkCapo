# Privacy di OkCapo

*English below.*

**In breve: OkCapo lavora sul tuo PC e non manda i tuoi dati a nessuno.** Una volta al giorno chiede a GitHub qual è l'ultima versione, se lasci la spunta. Un conteggio anonimo esiste, ma è spento finché non lo accendi tu.

## Cosa resta sul tuo PC
Il profilo (nickname e password, conservata come impronta e non in chiaro), i risultati dei controlli, le partite misurate, com'è andata ogni partita (durata, rete, quali programmi hanno usato internet se la rete andava male, se il gioco si è chiuso da solo), il diario del PC (velocità della memoria, quanta ne vede Windows, Resizable BAR), l'elenco delle modifiche e il registro stanno in `%LOCALAPPDATA%\OkCapo`. Non vengono mandati a nessuno.

**Come cancellare tutto.** Disinstallare OkCapo non tocca questi file. Per toglierli: 1) annulla le modifiche dalla Cronologia, perché senza questi file non si può più; 2) se avevi acceso "Conta anche me", spegnilo, così viene cancellato anche quello che era stato mandato; 3) disinstalla e chiudi OkCapo; 4) apri una cartella qualsiasi, scrivi in alto `%LOCALAPPDATA%`, premi Invio e metti la cartella OkCapo nel Cestino.

## Il conteggio anonimo (spento finché non lo accendi)
Nella pagina di ingresso c'è una spunta, "Conta anche me", che parte vuota. Se la metti, OkCapo manda a `conteggio.okcapo.workers.dev` (un servizio di Cloudflare, con i dati conservati in Europa) solo:

- un numero a caso, creato apposta e non legato al PC;
- la versione di OkCapo;
- se esiste un profilo (sì o no, mai il nickname);
- il giorno e i minuti d'uso.

Il servizio non conserva indirizzi internet e tiene spenti i suoi registri. Come ogni sito, Cloudflare vede l'indirizzo internet nel momento del collegamento. I dati si cancellano dopo 13 mesi. Se cambi idea, spegni la voce in Impostazioni: quello che era stato mandato viene cancellato.

## Quando OkCapo usa internet
- **Versione nuova**, una volta al giorno se lasci accesa la voce "Avvisami quando esce una versione nuova" (si sceglie all'inizio e si cambia in Impostazioni): OkCapo chiede a `github.com/okcapo-app/OkCapo` qual è l'ultima versione. Non dice quale hai tu, né niente del tuo PC. Come ogni sito, GitHub vede il tuo indirizzo internet.
- **Aggiornamento**, solo se premi "Aggiorna": OkCapo scarica da GitHub (`raw.githubusercontent.com`, `github.com` e l'archivio dei file di GitHub) il foglietto firmato e lo zip della versione nuova, meno di 1 MB. Non manda niente del tuo PC. Come ogni sito, GitHub vede il tuo indirizzo internet.
- **Controllo del PC**: una decina di piccoli segnali al tuo router, per vedere se risponde. Non manda niente ad altri siti.
- **Prova della rete**, solo se premi il pulsante: piccoli segnali al tuo router e a due punti su internet (Cloudflare e Google), e tre nomi di siti cercati nella rubrica dei nomi. Chi li riceve vede il tuo indirizzo internet, come per ogni sito.
- **"Il ritardo sale se qualcuno scarica?"**, solo se premi il pulsante: scarica dati senza significato da Cloudflare (`speed.cloudflare.com`), al massimo 100 MB e per dieci secondi, e intanto misura il ritardo verso Cloudflare. I dati si buttano subito. Cloudflare vede il tuo indirizzo internet.
- **Rete durante la partita**, solo se accendi "Guarda anche la rete" (parte spenta): mentre giochi, ogni due secondi, un segnale piccolissimo al tuo router e uno a Cloudflare, e a Google se il primo non risponde bene. Dentro non c'è niente di tuo. Chi li riceve vede il tuo indirizzo internet, come per ogni sito. I risultati restano sul tuo PC. Con i giochi Riot non parte mai.
- **Pagine ufficiali** (per esempio NVIDIA, AMD, Intel, Misura Internet): si aprono nel tuo browser solo se premi il pulsante.

---

# OkCapo privacy policy

**In short: OkCapo works on your PC and sends your data to nobody.** Once a day it asks GitHub for the latest version number, unless you clear that box. An anonymous usage count exists, but it stays off until you turn it on.

**Stays on your PC:** profile (nickname and hashed password), check results, measured matches, how each match went (length, network, which programs used the internet when the network was bad, crashes), a small PC diary (memory speed, memory size seen by Windows, Resizable BAR), list of changes and log, all in `%LOCALAPPDATA%\OkCapo`.

**Anonymous count (off by default, opt-in):** the sign-up page has an empty check box. If you tick it, OkCapo sends to `conteggio.okcapo.workers.dev` (hosted on Cloudflare, data stored in Europe) only: a random number made for this purpose, the app version, whether a profile exists, the day and the minutes of use. The service does not store IP addresses and its logs are turned off; like any host, Cloudflare sees the IP address while the connection is open. Data is deleted after 13 months. You can turn it off in Settings at any time, and what was sent is deleted.

**New version check (a box shown during setup, can be turned off in Settings):** once a day OkCapo asks `github.com/okcapo-app/OkCapo` which version is the latest. It does not say which one you have or anything about your PC. Like any site, GitHub sees your IP address.

**Update (only when you press "Aggiorna"):** OkCapo downloads the signed update sheet and the new zip from GitHub (`raw.githubusercontent.com`, `github.com` and GitHub's file storage), less than 1 MB, checks the signature and the hashes, and replaces the installed copy. Nothing about your PC is sent. Like any site, GitHub sees your IP address.

**Deleting everything:** uninstalling keeps these files. Undo your changes from the History page first (it is impossible without them), turn off the anonymous count if you had turned it on, uninstall and close OkCapo, then move the folder `%LOCALAPPDATA%\OkCapo` to the Recycle Bin.

**Other network use:** the PC check also sends about a dozen tiny signals to your router to see if it answers; it contacts no other site. The network test runs only when you press its button (small signals to your router, Cloudflare and Google, and three DNS lookups). The loaded-line test runs only when you press its button: it downloads up to 100 MB of meaningless data from `speed.cloudflare.com` for at most ten seconds and throws it away. The in-match network check is off by default: if you turn it on, while you play OkCapo sends one tiny signal every two seconds to your router and one to Cloudflare (and to Google when the first one does not answer well); they carry nothing about you, and results stay on your PC. Vendor pages open in your browser only when you press a button.
