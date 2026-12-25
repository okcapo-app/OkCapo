# Privacy di OkCapo

*English below.*

**In breve: OkCapo lavora sul tuo PC e non manda i tuoi dati a nessuno.** Una volta al giorno chiede a GitHub qual è l'ultima versione, se lasci la spunta. Se lasci accesa la voce "Foto dei giochi", chiede ai negozi ufficiali le copertine che mancano. Un conteggio anonimo esiste, ma è spento finché non lo accendi tu.

## Cosa resta sul tuo PC
Il profilo (nickname e password, conservata come impronta e non in chiaro), i risultati dei controlli, le partite misurate, com'è andata ogni partita (durata, rete, quali programmi hanno usato internet se la rete andava male, se il gioco si è chiuso da solo, con quale scheda video, quale driver, quale versione di Windows e una sigla che dice solo se le voci di grafica del gioco erano le stesse), il diario del PC (velocità della memoria, quanta ne vede Windows, Resizable BAR), l'elenco delle modifiche, le foto dei giochi e il registro stanno in `%LOCALAPPDATA%\OkCapo`. Non vengono mandati a nessuno.

Se scegli tu una foto per un gioco, OkCapo ne tiene una copia piccola in quella cartella: la foto non esce dal PC. Il pulsante "Copia per OkCapo", nella pagina di un gioco che OkCapo non conosce, mette negli appunti una riga con il nome del gioco e quello delle sue voci di grafica. Non manda niente: decidi tu se incollarla e a chi.

**Il Rapporto.** Il pulsante "Rapporto" mette negli appunti e sul desktop un testo con i componenti, i programmi, i giochi, le ultime otto partite misurate, se usi il cavo o il Wi-Fi e gli errori che OkCapo si è scritta negli ultimi 14 giorni. Toglie il nome dell'account, quello del PC, le cartelle e gli indirizzi. Non parte da solo: lo mandi tu, a chi vuoi.

**I diari dei giochi.** Per contare gli FPS solo in partita, OkCapo legge il file di testo che alcuni giochi scrivono da soli nelle tue cartelle (Rocket League, Fortnite, Fall Guys, Roblox, FiveM e giochi fatti con Unreal). Prende solo gli orari e se la mappa è un menu. In quei file ci sono anche nomi e indirizzi di gioco: OkCapo li salta, non li salva e non li manda. Lo fa solo se misuri gli FPS, e mai con i giochi Riot.

**Mouse, tastiera e schermi.** OkCapo legge da Windows quali hai, come sono collegati e quante volte al secondo il mouse parla al PC. Durante il controllo, se la sua finestra è davanti, conta quanti movimenti manda il mouse: non dove va, e non legge i tasti che premi. Se hai un mouse Logitech prende il nome del modello dal file di G HUB, e nient'altro. Resta tutto sul tuo PC.

**Il Wi-Fi.** Per capire perché va piano, OkCapo guarda quante reti ci sono intorno, su che canale e quanto si sentono. Nelle versioni nuove di Windows 11 lo fa solo se hai già dato il permesso Posizione, e non lo chiede. I nomi delle reti servono un attimo per riconoscere la tua: non li mostra, non li salva e non li manda.

**Come cancellare tutto.** Disinstallare OkCapo non tocca questi file. Per toglierli: 1) annulla le modifiche dalla Cronologia, perché senza questi file non si può più; 2) se avevi acceso "Conta anche me", spegnilo, così viene cancellato anche quello che era stato mandato; 3) disinstalla e chiudi OkCapo; 4) apri una cartella qualsiasi, scrivi in alto `%LOCALAPPDATA%`, premi Invio e metti la cartella OkCapo nel Cestino.

## Il conteggio anonimo (spento finché non lo accendi)
Nella pagina di ingresso c'è una spunta, "Conta anche me", che parte vuota. Se la metti, OkCapo manda a `conteggio.okcapo.workers.dev` (un servizio di Cloudflare, con i dati conservati in Europa) solo:

- un numero a caso, creato apposta e non legato al PC;
- la versione di OkCapo;
- se esiste un profilo (sì o no, mai il nickname);
- il giorno e i minuti d'uso.

Il servizio non conserva indirizzi internet e tiene spenti i suoi registri. Come ogni sito, Cloudflare vede l'indirizzo internet nel momento del collegamento. I dati si cancellano dopo 13 mesi. Se cambi idea, spegni la voce in Impostazioni: quello che era stato mandato viene cancellato.

## Quando OkCapo usa internet
- **Versione nuova**, una volta al giorno se lasci accesa la voce "Avvisami quando esce una versione nuova" (si sceglie all'inizio e si cambia in Impostazioni), o quando premi "Cerca adesso": OkCapo chiede a `github.com/okcapo-app/OkCapo` qual è l'ultima versione. Non dice quale hai tu, né niente del tuo PC. Come ogni sito, GitHub vede il tuo indirizzo internet.
- **Aggiornamento**, se premi "Aggiorna" o se hai detto a OkCapo di aggiornarsi da sola (si sceglie all'inizio, anche con "Pensa a tutto tu", e si cambia in Impostazioni, "Aggiornati da sola"): OkCapo scarica da GitHub (`raw.githubusercontent.com`, `github.com` e l'archivio dei file di GitHub) il foglietto firmato e lo zip della versione nuova, meno di 1 MB. Non manda niente del tuo PC. Come ogni sito, GitHub vede il tuo indirizzo internet.
- **Foto dei giochi**, se lasci accesa la voce "Foto dei giochi" (si sceglie all'inizio e si cambia in Impostazioni): OkCapo usa prima le immagini già presenti sul tuo PC. Se una manca, la chiede al negozio ufficiale (Steam, Epic, Microsoft o GOG), una alla volta, e la conserva in `%LOCALAPPDATA%\OkCapo\foto`, al massimo 60 MB. Il negozio vede quale gioco è stato chiesto e, come ogni sito, il tuo indirizzo internet. OkCapo non manda il tuo nome, il tuo account né altro del tuo PC. Per i giochi Riot non chiede niente. Non chiede niente mentre giochi, né se Windows dice che la rete è a consumo. In Impostazioni puoi spegnere un negozio solo o tutti, e cancellare le foto scaricate. Gli indirizzi sono solo questi: `shared.fastly.steamstatic.com`, `cdn1.epicgames.com`, `displaycatalog.mp.microsoft.com`, `store-images.s-microsoft.com`, `api.gog.com`, `images.gog-statics.com`.
- **Controllo del PC**: una decina di piccoli segnali al tuo router, per vedere se risponde. Non manda niente ad altri siti.
- **Prova della rete**, solo se premi il pulsante: piccoli segnali al tuo router e a due punti su internet (Cloudflare e Google), e tre nomi di siti cercati nella rubrica dei nomi. Chi li riceve vede il tuo indirizzo internet, come per ogni sito.
- **"Il ritardo sale se qualcuno scarica o manda file?"**, solo se premi il pulsante: scarica dati senza significato da Cloudflare (`speed.cloudflare.com`), al massimo 100 MB e per dieci secondi; poi ne manda altri fatti a caso da OkCapo, al massimo 20 MB e per otto secondi. Intanto misura il ritardo verso Cloudflare. Non manda mai i tuoi file. I dati scaricati si buttano subito. Cloudflare vede il tuo indirizzo internet. La prova non parte se OkCapo vede un gioco aperto, o se Windows dice che la rete è quella del telefono o a consumo. Un telefono usato come Wi-Fi Windows può non riconoscerlo: lì non farla.
- **Rete durante la partita**, solo se accendi "Guarda anche la rete" (parte spenta): mentre giochi, ogni due secondi, un segnale piccolissimo al tuo router e uno a Cloudflare, e a Google se il primo non risponde bene. Dentro non c'è niente di tuo. Chi li riceve vede il tuo indirizzo internet, come per ogni sito. I risultati restano sul tuo PC. Con i giochi Riot non parte mai.
- **Pagine ufficiali** (per esempio NVIDIA, AMD, Intel, Misura Internet): si aprono nel tuo browser solo se premi il pulsante.

---

# OkCapo privacy policy

**In short: OkCapo works on your PC and sends your data to nobody.** Once a day it asks GitHub for the latest version number, unless you clear that box. If you leave "Foto dei giochi" (game pictures) on, it asks the official stores for missing covers. An anonymous usage count exists, but it stays off until you turn it on.

**Stays on your PC:** profile (nickname and hashed password), check results, measured matches, how each match went (length, network, which programs used the internet when the network was bad, crashes, graphics card, driver and Windows version at that time, and a short code that only tells whether the game's graphics options were the same), a small PC diary (memory speed, memory size seen by Windows, Resizable BAR), list of changes, game pictures and log, all in `%LOCALAPPDATA%\OkCapo`. A picture you choose yourself for a game is copied there and never leaves the PC. The "Copia per OkCapo" button only puts one line on the clipboard (the game's name and the names of its graphics options); it sends nothing.

**Game logs:** to count FPS only while you are in a match, OkCapo reads the text log that some games write by themselves in your own folders (Rocket League, Fortnite, Fall Guys, Roblox, FiveM and Unreal games). It takes only the times and whether the map is a menu. Those files also hold in-game names and addresses: OkCapo skips them, does not save them and does not send them. It does this only if you measure FPS, and never for Riot games.

**Mouse, keyboard and displays:** OkCapo reads from Windows which ones you have, how they are connected and how many times per second the mouse reports. During the check, while its window is in front, it counts how many movements the mouse sends: not where it goes, and it does not read the keys you press. For Logitech mice it takes the model name from the G HUB file, and nothing else. It all stays on your PC.

**Wi-Fi:** to find out why it is slow, OkCapo looks at how many networks are around, on which channel and how strong they are. On recent Windows 11 versions it does so only if you have already allowed Location, and it never asks. Network names are used for a moment to recognise yours: they are not shown, saved or sent.

**Anonymous count (off by default, opt-in):** the sign-up page has an empty check box. If you tick it, OkCapo sends to `conteggio.okcapo.workers.dev` (hosted on Cloudflare, data stored in Europe) only: a random number made for this purpose, the app version, whether a profile exists, the day and the minutes of use. The service does not store IP addresses and its logs are turned off; like any host, Cloudflare sees the IP address while the connection is open. Data is deleted after 13 months. You can turn it off in Settings at any time, and what was sent is deleted.

**New version check (part of the "keep yourself updated" box shown during setup, can be turned off in Settings), or when you press "Cerca adesso":** once a day OkCapo asks `github.com/okcapo-app/OkCapo` which version is the latest. It does not say which one you have or anything about your PC. Like any site, GitHub sees your IP address.

**Game pictures (a box shown during setup, can be turned off in Settings):** OkCapo first uses pictures already on your PC. If one is missing, it asks the official store (Steam, Epic, Microsoft or GOG) and keeps it in `%LOCALAPPDATA%\OkCapo\foto`, 60 MB at most. The store sees which game was requested and, like any site, your IP address. No name, account or other PC data is sent. Nothing is requested for Riot games, while you play, or on a connection Windows marks as metered. The only addresses used are `shared.fastly.steamstatic.com`, `cdn1.epicgames.com`, `displaycatalog.mp.microsoft.com`, `store-images.s-microsoft.com`, `api.gog.com` and `images.gog-statics.com`.

**Update (when you press "Aggiorna", or by itself if you said yes to the box shown during setup; can be turned off in Settings):** OkCapo downloads the signed update sheet and the new zip from GitHub (`raw.githubusercontent.com`, `github.com` and GitHub's file storage), less than 1 MB, checks the signature and the hashes, and replaces the installed copy. Nothing about your PC is sent. Like any site, GitHub sees your IP address.

**Deleting everything:** uninstalling keeps these files. Undo your changes from the History page first (it is impossible without them), turn off the anonymous count if you had turned it on, uninstall and close OkCapo, then move the folder `%LOCALAPPDATA%\OkCapo` to the Recycle Bin.

**Other network use:** the PC check also sends about a dozen tiny signals to your router to see if it answers; it contacts no other site. The network test runs only when you press its button (small signals to your router, Cloudflare and Google, and three DNS lookups). The loaded-line test runs only when you press its button: it downloads up to 100 MB of meaningless data from `speed.cloudflare.com` for at most ten seconds and throws it away, then sends up to 20 MB of random data made by OkCapo, never your files, for at most eight seconds. It does not start while OkCapo sees a game open, or when Windows marks the connection as mobile or metered. The in-match network check is off by default: if you turn it on, while you play OkCapo sends one tiny signal every two seconds to your router and one to Cloudflare (and to Google when the first one does not answer well); they carry nothing about you, and results stay on your PC. Vendor pages open in your browser only when you press a button.
