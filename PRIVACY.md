# Privacy di OkCapo

*English below.*

**In breve: OkCapo lavora sul tuo PC e non manda i tuoi dati a nessuno.** Una volta al giorno chiede a GitHub qual è l'ultima versione, se lasci la spunta. Un conteggio anonimo esiste, ma è spento finché non lo accendi tu.

## Cosa resta sul tuo PC
Il profilo (nickname e password, conservata come impronta e non in chiaro), i risultati dei controlli, le partite misurate, l'elenco delle modifiche e il diario stanno in `%LOCALAPPDATA%\OkCapo`. Non vengono mandati a nessuno.

## Il conteggio anonimo (spento finché non lo accendi)
Nella pagina di ingresso c'è una spunta, "Conta anche me", che parte vuota. Se la metti, OkCapo manda a `conteggio.okcapo.workers.dev` (un servizio di Cloudflare, con i dati conservati in Europa) solo:

- un numero a caso, creato apposta e non legato al PC;
- la versione di OkCapo;
- se esiste un profilo (sì o no, mai il nickname);
- il giorno e i minuti d'uso.

Il servizio non conserva indirizzi internet e tiene spenti i suoi registri. Come ogni sito, Cloudflare vede l'indirizzo internet nel momento del collegamento. I dati si cancellano dopo 13 mesi. Se cambi idea, spegni la voce in Impostazioni: quello che era stato mandato viene cancellato.

## Quando OkCapo usa internet
- **Versione nuova**, una volta al giorno se lasci accesa la voce "Avvisami quando esce una versione nuova" (si sceglie all'inizio e si cambia in Impostazioni): OkCapo chiede a `github.com/okcapo-app/OkCapo` qual è l'ultima versione. Non dice quale hai tu, né niente del tuo PC. Come ogni sito, GitHub vede il tuo indirizzo internet.
- **Prova della rete**, solo se premi il pulsante: piccoli segnali al tuo router e a due punti su internet (Cloudflare e Google), e tre nomi di siti cercati nella rubrica dei nomi. Chi li riceve vede il tuo indirizzo internet, come per ogni sito.
- **Pagine ufficiali** (per esempio NVIDIA, AMD, Intel, Misura Internet): si aprono nel tuo browser solo se premi il pulsante.

---

# OkCapo privacy policy

**In short: OkCapo works on your PC and sends your data to nobody.** Once a day it asks GitHub for the latest version number, unless you clear that box. An anonymous usage count exists, but it stays off until you turn it on.

**Stays on your PC:** profile (nickname and hashed password), check results, measured matches, list of changes and log, all in `%LOCALAPPDATA%\OkCapo`.

**Anonymous count (off by default, opt-in):** the sign-up page has an empty check box. If you tick it, OkCapo sends to `conteggio.okcapo.workers.dev` (hosted on Cloudflare, data stored in Europe) only: a random number made for this purpose, the app version, whether a profile exists, the day and the minutes of use. The service does not store IP addresses and its logs are turned off; like any host, Cloudflare sees the IP address while the connection is open. Data is deleted after 13 months. You can turn it off in Settings at any time, and what was sent is deleted.

**New version check (a box shown during setup, can be turned off in Settings):** once a day OkCapo asks `github.com/okcapo-app/OkCapo` which version is the latest. It does not say which one you have or anything about your PC. Like any site, GitHub sees your IP address.

**Other network use:** the network test runs only when you press its button (small signals to your router, Cloudflare and Google, and three DNS lookups). Vendor pages open in your browser only when you press a button.
