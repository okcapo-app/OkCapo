# Privacy di OkCapo

*English below.*

**In breve: OkCapo lavora sul tuo PC e di suo non manda niente.** L'unica cosa che può uscire è un conteggio anonimo, e solo se metti tu la spunta.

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
- **Prova della rete**, solo se premi il pulsante: piccoli segnali al tuo router e a due punti su internet (Cloudflare e Google), e tre nomi di siti cercati nella rubrica dei nomi. Chi li riceve vede il tuo indirizzo internet, come per ogni sito.
- **Pagine ufficiali** (per esempio NVIDIA, AMD, Intel, Misura Internet): si aprono nel tuo browser solo se premi il pulsante.

---

# OkCapo privacy policy

**In short: OkCapo works on your PC and sends nothing on its own.** The only thing that can leave the PC is an anonymous usage count, and only if you tick the box yourself.

**Stays on your PC:** profile (nickname and hashed password), check results, measured matches, list of changes and log, all in `%LOCALAPPDATA%\OkCapo`.

**Anonymous count (off by default, opt-in):** the sign-up page has an empty check box. If you tick it, OkCapo sends to `conteggio.okcapo.workers.dev` (hosted on Cloudflare, data stored in Europe) only: a random number made for this purpose, the app version, whether a profile exists, the day and the minutes of use. The service does not store IP addresses and its logs are turned off; like any host, Cloudflare sees the IP address while the connection is open. Data is deleted after 13 months. You can turn it off in Settings at any time, and what was sent is deleted.

**Other network use:** the network test runs only when you press its button (small signals to your router, Cloudflare and Google, and three DNS lookups). Vendor pages open in your browser only when you press a button.
