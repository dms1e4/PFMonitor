# Guida utente — installazione e uso del widget HomeCanvas “PC stats”

Questa guida accompagna passo passo dall'installazione all'uso del widget **PC stats** (`dms1e4_pc_stats`) di PFMonitor: il widget mostra su un pannello HomeCanvas (Raspberry Pi) utilizzo e temperatura di CPU e GPU di un PC Windows della stessa rete locale.

- **Versione di riferimento:** HomeCanvas `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14), host `0.1.0`, wizard `PFMonitor.Setup.exe` `0.1.0` (versione file `0.1.0.0`), widget `dms1e4_pc_stats` `0.4.0`, schema JSON `1`, pacchetto privato `PFMonitor-0.1.0-private.zip`.
- **Stato:** guida utente multi-dispositivo finalizzata nella Fase 6 (#27) e aggiornata con il wizard Windows guidato (#39), il pacchetto privato (`docs/package.md`) e i risultati della validazione end-to-end (#26). Per l'utente finale il percorso principale del lato PC è il wizard `PFMonitor.Setup.exe` (sezione 2); i comandi manuali delle sezioni 3–6 restano il riferimento sottostante, l'automazione e il fallback per troubleshooting. Il percorso wizard e la guida sono stati verificati sul PC target e sul Pi reali il 20–21/12/2026 (evidenze in [`docs/fase-5-wizard-report.md`](fase-5-wizard-report.md) e [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md); pacchetto privato in [`docs/package.md`](package.md) e [`docs/fase-6-package-report.md`](fase-6-package-report.md)). La versione inglese è prevista in #28.
- **Ambito:** rete locale privata. Il servizio non usa cloud, non ha storico e non espone comandi di controllo; offre solo `GET /v1/health` e `GET /v1/stats` in HTTPS.

> **Nota sui segreti:** token, chiavi private, certificati privati e password SSH non vanno mai scritti in screenshot, log, chat, issue o repository. Nei comandi qui sotto i segnaposto `<...>` vanno sostituiti con i propri valori; `<TOKEN_GENERATO>` non è un token reale.

## 1. Ruoli dei dispositivi e come sono collegati

| Dispositivo | Ruolo | Cosa deve avere |
|---|---|---|
| **PC Windows** | Host: servizio `HomeCanvasPcStats` che legge CPU/GPU e risponde in HTTPS sulla porta `8765`. | Windows 10/11 x64, PowerShell, privilegi di amministratore (UAC) per wizard/`install.ps1`/`-Verify`/`uninstall.ps1`, connessione stabile alla LAN privata. Il percorso principale è il wizard `PFMonitor.Setup.exe`; serve .NET SDK 10 solo se si compila l'host o il wizard dai sorgenti. |
| **Raspberry Pi** | Pannello HomeCanvas e server dell'editor; conserva la configurazione del widget e la CA pubblica del PC. | HomeCanvas 2.1.1+14 avviato, accesso SSH dal PC (utente e password o chiave), `sudo` sul Pi per installare la CA. |
| **Schermo/touch del pannello** | Serve fisicamente per attivare “Widgets written in Dart”, leggere il codice di accesso all'editor e vedere il tile. Non serve una tastiera sul Pi. | Schermo e touch funzionanti; accesso a **Settings**. |
| **Browser di un PC o telefono** | Apre l'editor HomeCanvas, carica il Custom widget e configura il tile. | Browser moderno collegato alla stessa rete privata; accesso al file del widget (sul PC oppure trasferito sul telefono). |
| **Router / rete privata** | Prenotazioni DHCP per PC e Pi; nessun port forwarding. | Rete IPv4 privata (`10/8`, `172.16/12` o `192.168/16`), PC e Pi sulla stessa LAN senza isolamento client. |

Schema del percorso:

```text
Browser (PC o telefono) --http://<IP_PI>:8090--> Raspberry Pi con HomeCanvas
Raspberry Pi (HomeCanvas) --HTTPS /v1/stats /v1/health--> PC Windows (porta 8765)
PC Windows --scp/ssh (solo per installare la CA pubblica)--> Raspberry Pi
```

Il traffico del widget va dal pannello al PC. La regola firewall del PC accetta **solo** l'IP esatto del Pi, sul profilo **Private**, TCP/`8765`, per il solo programma del servizio. Non esiste alcun fallback HTTP, nessuna apertura alla subnet e nessun port forwarding.

### 1.1 Segnaposto usati nella guida

Sostituire i valori con quelli della propria rete. Gli esempi tra parentesi sono quelli usati nella verifica reale del 19/12/2026.

| Segnaposto | Significato | Esempio |
|---|---|---|
| `<IP_PC>` | IPv4 privato stabile del PC Windows | `192.168.1.213` |
| `<IP_PI>` | IPv4 privato stabile del Raspberry Pi | `192.168.1.221` |
| `<UTENTE_PI>` | Utente SSH del Raspberry Pi | `pi` (oppure `semos` nell'ambiente di prova) |
| `<UTENTE_WINDOWS>` | Utente del PC Windows | il proprio nome utente |
| `<PORTA>` | Porta HTTPS dell'host; predefinita `8765` | `8765` |
| `<TOKEN_GENERATO>` | Token mostrato una sola volta da `install.ps1 -GenerateToken` o dal wizard (campo mascherato con copia) | non trascriverlo in file o evidenze |
| `C:\PFMonitor` | Cartella del repository/pacchetto privato sul PC | adattare se diversa |
| `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` | Wizard Windows guidato pubblicato dal pacchetto/`host\build-wizard.ps1` | percorso del pacchetto |

## 2. Percorso consigliato: wizard Windows guidato (`PFMonitor.Setup.exe`)

Per l'utente finale il percorso principale del **lato PC** è il wizard Windows `PFMonitor.Setup.exe` (issue #39). È un piccolo programma con elevazione UAC che riusa gli stessi script già verificati del pacchetto (`host\install.ps1`, `host\Installer*.ps1`, `host\InstallerVerify.ps1`, `host\uninstall.ps1`, `tools\install-panel-ca.sh`) senza duplicare né allentare le regole di sicurezza. Il wizard non scarica nulla, non include PawnIO nel pacchetto e non installa PawnIO senza consenso esplicito e verifica dell'artefatto. La dashboard HomeCanvas resta lo strumento per installare e configurare il widget.

I comandi manuali delle sezioni 3–6 restano il riferimento sottostante, l'automazione e il fallback per troubleshooting. Il wizard non modifica la visibilità del repository, non apre porte diverse da quella ristretta all'IP esatto del Pi, non usa HTTP, non disabilita la verifica TLS, non eleva il servizio a `LocalSystem`/amministratore e non tocca HVCI o la blocklist dei driver.

### 2.1 Avviare il wizard e verificare i prerequisiti

1. Ottenere il pacchetto privato `PFMonitor-0.1.0-private.zip` solo dal proprietario/checkout privato, verificarne lo SHA-256 e la cartella estratta (sezione 3.3) e copiarlo/estrarlo in una cartella come `C:\PFMonitor\PFMonitor-0.1.0` (i percorsi di questa guida usano `C:\PFMonitor` come radice del pacchetto estratto: adattarli se si sceglie un'altra cartella). Avviare con doppio clic `C:\PFMonitor\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` (oppure `PFMonitor.Setup.exe --root C:\PFMonitor`): Windows chiede l'elevazione UAC; il wizard verifica di avere i privilegi di amministratore.
2. Nella pagina **Benvenuto e prerequisiti** il wizard controlla:
   - presenza di `host\install.ps1`, `host\uninstall.ps1`, `host\InstallerCommon.ps1`, `host\InstallerCertificates.ps1`, `host\InstallerPawnio.ps1`, `host\InstallerVerify.ps1`, `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe` e `tools\install-panel-ca.sh`;
   - versione (`HomeCanvasPcStats --version`, attesa `HomeCanvasPcStats 0.1.0`) e SHA-256 dell'eseguibile host, da confrontare con `SHA256SUMS.txt`/`verify-package.ps1` del pacchetto (l'host non è firmato Authenticode dal progetto; la fiducia resta nella provenienza privata e nel checksum verificato);
   - presenza di OpenSSH Client (`ssh.exe`/`scp.exe`) per l'installazione guidata della CA sul Pi;
   - presenza del device PawnIO `ROOT\PAWNIO\0000` (solo informativa: non installa nulla);
   - stato di `install.json` e del servizio se l'host è già configurato.
   Se manca un file obbligatorio il pulsante **Avanti** resta disabilitato e il messaggio indica l'azione (usare il pacchetto completo oppure eseguire `host\build.ps1`). **Rileggi prerequisiti, rete e stato host** aggiorna la pagina.
3. La pagina **Configurazione** (sezione 2.2) rileva gli indirizzi IPv4 privati attivi e il profilo di rete. Il profilo del PC deve essere **Private**: se è `Public`, il wizard mostra il messaggio azionabile con il comando da eseguire (`Set-NetConnectionProfile -InterfaceIndex <INDICE> -NetworkCategory Private`, vedi sezione 3.1) e non permette di proseguire finché la rete non è privata. Il wizard non modifica il profilo di rete né il router e non configura port forwarding.

### 2.2 Configurazione rete, IP e utente SSH

Compilare i campi della pagina **Configurazione** (le stesse regole di `install.ps1` sono applicate prima di ogni passo):

| Campo | Cosa inserire | Messaggi/azioni |
|---|---|---|
| **IP del pannello (Raspberry Pi)** | IPv4 privato esatto del Pi (es. `192.168.1.221`). È l'unico IP autorizzato dal firewall del PC: mantenerlo stabile con prenotazione DHCP. | Obbligatorio, solo `10/8`, `172.16/12` o `192.168/16`, senza porta/percorso; deve essere diverso dall'IP del PC. |
| **IP del PC (ascolto)** | Uno degli IP privati attivi rilevati, scelto dalla lista (o digitato). Se il PC ha più IP privati attivi il wizard chiede di scegliere quello della rete del Pi. | Se non è un IP privato attivo: messaggio azionabile; se l'adattatore non è attivo o il profilo non è `Private`: errore con indicazione per correggere. |
| **Utente SSH del Pi** | Utente per `scp`/`ssh` (default `pi`, oppure `semos` se usato sul proprio Pi). | Solo lettere, cifre, punto, trattino o underscore. |
| **Porta HTTPS** | Default `8765` (1–65535). Usarla anche nell'opzione `Address` del widget. | Se la porta è già occupata da un altro programma il wizard lo segnala: chiuderlo oppure scegliere un'altra porta. |
| **Genera un nuovo token** | Predefinito se non esiste `token.json`: genera un token casuale mostrato una sola volta, mascherato, con copia. Deselezionare per conservare un token esistente nelle reinstallazioni/aggiornamenti. | Se il token esiste già viene conservato e non ristampato; per ruotarlo usare Manutenzione → Ruota token (sezione 2.7). |

Il riquadro errori distingue rete non privata, IP multipli/non rilevato, porta occupata e campi non validi; **Ricontrolla rete e porta** rilegge lo stato del PC. **Avanti** si abilita solo con configurazione valida e preflight superato.

### 2.3 Scelta PawnIO (esplicita, nessun download)

La pagina **Scelta PawnIO** mette davanti a due scelte chiare, comprensibili e reversibili:

1. **Installa PawnIO (per la temperatura CPU).** Spiegazione breve e non allarmistica: PawnIO è un driver di terze parti open source e firmato digitalmente, usato da LibreHardwareMonitor per leggere i sensori della CPU; non è un programma malevolo, ma è un driver di terze parti che richiede consenso esplicito, privilegi di amministratore e verifica dell'artefatto. Sono mostrati i riferimenti ufficiali:
   - repository ufficiale PawnIO: <https://github.com/namazso/PawnIO>
   - wiki LibreHardwareMonitor — PawnIO: <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO>
   - dati verificati in Fase 0: PawnIO **2.2.0**, SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, versione file `2.2.0.0`, firma Authenticode `namazso.eu` (evidenze in `docs/fase-0-report.md` e `docs/fase-3-pawnio-acl-report.md`; per una versione diversa dalla 2.2.0 serve nuova verifica/approvazione).

   Procedura: scaricare l'installer ufficiale `PawnIO_setup.exe` **dall'utente** dalla fonte ufficiale (il wizard non lo scarica e non lo include nel pacchetto), sceglierlo con **Sfoglia...** e premere **Verifica artefatto**. Il wizard calcola hash SHA-256 e versione del file e legge la firma Authenticode: se hash, versione o firma/firmatario non corrispondono, il file **non viene eseguito** e la pagina mostra i motivi con l'azione. Solo se la verifica ha esito positivo si abilita **Installa PawnIO (con conferma)...**: un dialogo mostra file, hash, versione e firmatario e chiede conferma esplicita (predefinito **No**) prima di eseguire l'installer ufficiale. Dopo l'installazione, l'ACL del device `ROOT\PAWNIO\0000` viene applicata da `install.ps1` al passo successivo (accesso completo solo a SYSTEM, Administrators e `NT SERVICE\HomeCanvasPcStats`; nessuna ACE per utenti interattivi/`Users`/`Everyone`/`Authenticated Users`/`INTERACTIVE`); il wizard non modifica HVCI né la blocklist dei driver.

2. **Continua senza PawnIO.** Il widget funziona regolarmente per CPU %, GPU % e temperatura GPU; la temperatura CPU resterà `n/d` con codice `cpu_temp_unavailable` finché PawnIO non viene installato. La scelta non è un errore bloccante: si può cambiare in seguito dalla pagina Manutenzione oppure installando PawnIO separatamente (sezione 3.4) e rieseguendo installazione/verifica.

Se il device PawnIO è già presente, il wizard lo segnala: scegliendo **Continua senza PawnIO** non viene installato nulla e `install.ps1` applicherà/verificherà comunque l'ACL ristretta al service account. **Avanti** si abilita scegliendo **Continua senza PawnIO** oppure dopo aver completato l'installazione di PawnIO dal wizard (verifica e conferma incluse). Se dopo l'installazione dell'ACL `cpu.temp` resta `n/d`, usare **Manutenzione → Riavvia device PawnIO e servizio** (sezione 2.7) oppure riavviare il PC.

### 2.4 Installazione/aggiornamento host, token e verifica

Nella pagina **Installa o aggiorna host Windows**:

1. Controllare il riepilogo (parametri di `install.ps1`, scelta PawnIO, token) e premere **Installa / aggiorna host**; confermare il dialogo. Il wizard esegue `host\install.ps1` con i privilegi amministrativi già elevati del wizard: servizio Windows `HomeCanvasPcStats` con account virtuale non amministratore `NT SERVICE\HomeCanvasPcStats`, regola firewall `HomeCanvasPcStats HTTPS` (TCP/porta/programma/profilo Private/IP esatto del Pi), CA locale e certificato server con SAN `IP:<IP_PC>` ed export del solo `ca.crt` pubblico, token se richiesto, ACL PawnIO se il device è presente, verifica post-installazione automatica (`GET /v1/health` in HTTPS con verifica TLS ancorata a CA e certificato locali).
2. L'output viene mostrato nel riquadro **Output sanitizzato**; il riquadro **Verifica post-installazione (leggibile)** riporta le righe `[OK]`, `[WARN]`, `[FAIL]`/`ERRORE:` e l'esito. Un `[WARN]` per il device PawnIO assente è normale se si è scelto di non installarlo e non rende fallita la verifica. In caso di errore (rete non privata, IP multipli, porta occupata, servizio non avviato, certificati non validi, token rifiutato, host non raggiungibile, ecc.) il wizard mostra i messaggi azionabili prodotti dagli script: correggere e riprovare. **Esegui verifica (-Verify)** ripete la sola verifica senza modificare la configurazione.
3. **Address widget**: il wizard mostra `https://<IP_PC>:<PORTA>` con **Copia Address** (senza `/v1/stats`: il widget aggiunge il percorso).
4. **Token**: se è stato generato un nuovo token, il wizard lo estrae dall'output in memoria e lo mostra **solo** nel campo mascherato con **Copia token**. Il valore non compare nel log sanitizzato, nel riepilogo, in file o in messaggi; chiudendo il wizard non è più recuperabile (usare Manutenzione → Ruota token). Se non è stato generato (token esistente conservato o scelta senza token), il campo resta vuoto: usare il token esistente oppure ruotarlo. Non inserire il token in screenshot, chat, file o repository; HomeCanvas lo salva in chiaro nella propria configurazione.
5. Se l'host era già installato, `install.json` precompila la configurazione; una reinstallazione/aggiornamento senza token conserva CA, certificati e token esistenti (idempotente). Se dopo un'installazione riuscita si modifica un campo di configurazione, occorre eseguire di nuovo **Installa / aggiorna host** (o la verifica) prima di proseguire.

### 2.5 CA pubblica sul Pi e apertura HomeCanvas

La pagina **Installa la CA pubblica sul Raspberry Pi** mostra:

- il percorso del solo certificato pubblico `ca.crt` (da `install.json` oppure `C:\ProgramData\HomeCanvasPcStats\ca.crt`), le scadenze e l'indirizzo dell'editor `http://<IP_PI>:8090`;
- i comandi `scp`/`ssh` esatti, copiabili con **Copia comandi** (inclusa la variante `ssh -t ...` quando `sudo` richiede un terminale) come fallback;
- il pulsante **Installa CA sul Pi (OpenSSH)...** che, dopo verifica che il file sia un singolo certificato pubblico (nessuna chiave privata, nessun `server.crt`/`ca.key`/`server.key`) e dopo conferma, apre una finestra PowerShell interattiva ed esegue gli stessi comandi: copia **solo** `ca.crt` pubblico e `tools\install-panel-ca.sh`, poi esegue lo script sul Pi con `ssh -t` per consentire l'eventuale password di `sudo`. Le password SSH e `sudo` vengono digitate nella finestra e **non vengono salvate** dal wizard. `ca.key`, `server.key` e `server.crt` non vengono mai trasferiti.

Esito atteso nella finestra (e mostrato dal wizard a codice 0): `OK: certificato pubblico CA installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store aggiornato e catena verificata con openssl verify.` e `HomeCanvas riavviato: homecanvas.service attivo.`. **Al termine lo script chiede `Premere INVIO per chiudere questa finestra`: premere INVIO nella finestra OpenSSH per chiuderla e tornare al wizard**, che resta in attesa finché la finestra non viene chiusa. Se il servizio systemd utente non esiste lo script stampa `riavvio di HomeCanvas saltato`: in tal caso riavviare HomeCanvas da **Settings → System → Restart** sul pannello oppure con il comando SSH della sezione 6. In caso di errore (password, SSH, `sudo`, rete) riprovare oppure usare i comandi copiabili. **Aggiorna** rilegge `ca.crt`/`install.json`; **Apri HomeCanvas** apre `http://<IP_PI>:8090` nel browser. Con certificato server esterno (`managedCa=false` in `install.json`) il wizard mostra un messaggio dedicato e non genera comandi automatici: va installata sul Pi la CA che ha firmato il certificato esterno.

### 2.6 Verifica finale e configurazione del widget

La pagina **Verifica finale e configurazione HomeCanvas** mostra **Address** e **Token** (mascherato, con **Copia token**), l'ultimo esito di verifica con **Esegui verifica (-Verify)**, il riepilogo copiabile **senza token** (**Copia riepilogo**) e i passi per HomeCanvas (l'etichetta esatta dell'`app-ref` è **Widgets written in Dart**; se il pannello usa un'altra lingua può comparire tradotta):

1. Sul **pannello fisico** toccare Settings (ingranaggio) → Display → Dashboard e attivare **Widgets written in Dart** (sezione 7.1). L'editor non può attivarlo.
2. Aprire `http://<IP_PI>:8090` dal browser di un PC o telefono sulla stessa rete (pulsante **Apri HomeCanvas**) e accedere con il codice temporaneo mostrato sul pannello (sezione 7.2).
3. Installare il widget: nella prova locale Fase 5 usare **Custom widgets → Upload a widget** e caricare `exports\dms1e4_pc_stats_custom.dart` (sezione 7.4); dopo #29, con repository pubblico, usare **Add-ons → Third-party libraries → dms1e4/PFMonitor** (sezione 7.8).
4. Nel Dashboard aggiungere una pagina di prova, scegliere **Home lab → PC stats** (sezione 7.5) e nel pannello Widget impostare **Address** = `https://<IP_PC>:<PORTA>`, **Token** (se l'host lo richiede; incollare quello mostrato dal wizard), quindi **Save to panel** (sezione 7.6).
5. Verificare sul pannello CPU %, GPU % e temperatura GPU; la temperatura CPU è numerica con PawnIO/ACL attiva oppure `n/d` con nota `cpu_temp_unavailable` senza PawnIO, senza falso allarme (sezione 7.7).

### 2.7 Manutenzione dal wizard

La pagina **Manutenzione** è disponibile dopo l'installazione (richiede `install.json` e l'host configurato) e riusa i comandi esistenti:

| Azione | Cosa esegue / effetto |
|---|---|
| **Verifica (-Verify)** | `host\install.ps1 -Verify -PanelIp ... -ListenAddress ... -Port ...`; controlla servizio, firewall, ACL PawnIO (`[OK]`/`[WARN]`/`[FAIL]`), certificati/CA e `/v1/health` in HTTPS con verifica TLS; nessun token stampato. |
| **Ruota token (--rotate-token)** | `HomeCanvasPcStats.exe --rotate-token` (conferma): genera un nuovo token casuale, invalida subito il precedente senza riavvio e lo mostra solo mascherato con copia; aggiornare subito l'opzione **Token** del tile. Se il token non è configurato il messaggio indica di usare `install.ps1 -GenerateToken` o di reinstallare con **Genera un nuovo token**. |
| **Rinnova certificato server** | `install.ps1 ... -RenewCertificate`: rinnova il solo certificato server con la stessa CA, senza azioni sul Pi e senza modificare il token; verifica finale inclusa. |
| **Ruota CA e certificato (-RotateCa)** | `install.ps1 ... -RotateCa` (conferma): rigenera CA e certificato server. Dopo la rotazione occorre **ripetere l'installazione della CA pubblica sul Pi** dalla pagina CA (o con i comandi `scp`/`ssh`): il wizard propone di aprirla. Finché il trust store del Pi non viene aggiornato e HomeCanvas riavviato, il pannello rifiuta il TLS. |
| **Riavvia device PawnIO e servizio** | `pnputil /restart-device "ROOT\PAWNIO\0000"` e `Restart-Service HomeCanvasPcStats`; serve se dopo l'ACL `cpu.temp` resta `n/d`; in alternativa riavviare il PC. Se `pnputil` segnala che il device è in attesa di riavvio del sistema per un'operazione precedente, il wizard non esegue il riavvio del servizio e indica di riavviare il PC. Se il device non è rilevato il wizard lo segnala. |
| **Disinstalla host (uninstall.ps1)** | `host\uninstall.ps1` (conferma): rimuove servizio e sola regola firewall `HomeCanvasPcStats HTTPS`, ripristina la security descriptor predefinita del device PawnIO (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`) e **non disinstalla PawnIO**. La casella `-RemoveData` richiede una seconda conferma esplicita e irreversibile: elimina anche `C:\ProgramData\HomeCanvasPcStats` (CA, chiavi, certificati, configurazione e hash del token). Dopo la rimozione seguire la sezione 11.3 per rimuovere la CA pubblica dal Pi e la sezione 11.1 per il widget. |

### 2.8 Se qualcosa va storto nel wizard

| Sintomo | Azione |
|---|---|
| File obbligatori mancanti / host exe assente | Usare il pacchetto privato completo oppure pubblicare l'host con `host\build.ps1` (sezione 4); verificare l'hash del pacchetto (sezione 3.3). |
| Rete non privata | Impostare il profilo `Private` (sezione 3.1) o eseguire il comando `Set-NetConnectionProfile` mostrato; poi **Ricontrolla rete e porta**. |
| Più IP privati / IP non rilevato | Selezionare nella lista l'IP del PC sulla stessa rete del Pi; se l'IP non compare verificare adattatore/rete o indicare l'IP corretto. |
| Porta occupata | Chiudere il programma che occupa la porta o scegliere un'altra porta (e usarla in **Address** del widget). |
| Installazione o verifica non riuscite | Leggere `[FAIL]`/`ERRORE:` nel riquadro di verifica e nel log sanitizzato: i messaggi di `install.ps1`/`-Verify` indicano il comando o l'azione (servizio, firewall, certificati, ACL PawnIO, token/401, porta, rete). |
| Errore TLS/CA nel pannello | Ripetere l'installazione della CA pubblica dal wizard (o i comandi `scp`/`ssh`), verificare output `OK:` e riavvio HomeCanvas; controllare che l'indirizzo del widget coincida con il SAN `IP:<IP_PC>`. |
| OpenSSH non trovato | Attivare OpenSSH Client da Funzionalità facoltative di Windows oppure eseguire i comandi copiabili da un altro PC con OpenSSH. |
| Verifica PawnIO non riuscita (hash/versione/firma/firmatario) | Non eseguire il file: scaricare l'installer ufficiale PawnIO 2.2.0 dalla fonte ufficiale e ripetere la verifica; per versioni diverse serve nuova verifica/approvazione. |
| `cpu.temp` resta `n/d` dopo PawnIO | Usare Manutenzione → **Riavvia device PawnIO e servizio** oppure riavviare il PC; controllare che `-Verify` mostri `[OK] ACL device PawnIO...` (non `[FAIL]`). Se `pnputil` segnala il device in attesa di riavvio del sistema, riavviare il PC. Senza PawnIO `n/d` è il comportamento previsto. |
| Serve sapere se il servizio sta girando in background | Il servizio non mostra icona nell'area di notifica: vedere la sezione 2.9; un indicatore tray è tracciato nel follow-up #44. |
| Token perso o configurazione cambiata | Usare Manutenzione → **Ruota token** e aggiornare subito il tile; dopo una modifica dei campi di configurazione eseguire di nuovo **Installa / aggiorna host**. |
| Certificati in scadenza | **Rinnova certificato server** (nessuna azione sul Pi) oppure **Ruota CA** e poi ripetere la CA pubblica sul Pi. |

Per i dettagli dei comandi sottostanti, del troubleshooting esteso e della disinstallazione manuale fare riferimento alle sezioni 3–13.

### 2.9 Stato del servizio in background

Il servizio `HomeCanvasPcStats` gira in background come servizio Windows e **non mostra attualmente un'icona nell'area di notifica**: chiudendo il wizard il servizio continua a funzionare senza finestre visibili. Per verificare subito che sia in esecuzione:

- **Servizi Windows:** `Win+R` → `services.msc` → voce `HomeCanvasPcStats` con stato **In esecuzione** (account `NT SERVICE\HomeCanvasPcStats`);
- **PowerShell:** `Get-Service HomeCanvasPcStats` (oppure `sc.exe query HomeCanvasPcStats` da PowerShell amministratore);
- **Wizard:** pagina **Manutenzione → Verifica (-Verify)** oppure la verifica finale, che controllano servizio, firewall, ACL, certificati e `/v1/health`.

Il widget sul pannello mostra un errore di timeout/host irraggiungibile se il servizio è fermo o il PC è spento. Un indicatore di stato/icona tray nell'area di notifica di Windows è tracciato come follow-up #44 (non incluso in #39).

## 3. Preparare rete, pacchetto e prerequisiti

### 3.1 Rete privata e indirizzi stabili (prenotazione DHCP)

1. Sul router, nella stessa rete privata del PC e del Pi, creare due **prenotazioni DHCP**: una per il MAC del PC (es. `<IP_PC>`) e una per il MAC del Pi (es. `<IP_PI>`). Non usare indirizzi pubblici, VPN o reti guest con isolamento client.
2. Non configurare port forwarding dal router verso il PC o verso la porta `8090` del Pi.
3. Sul PC, in PowerShell, controllare la rete e l'indirizzo IPv4:

   ```powershell
   Get-NetConnectionProfile | Format-Table Name,InterfaceAlias,NetworkCategory
   Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -ne '127.0.0.1' } | Format-Table InterfaceAlias,IPAddress,PrefixLength
   ```

   Il profilo della rete del PC deve essere **`Private`**. Se è `Public`, aprirlo nelle impostazioni di Windows (`Impostazioni → Rete e Internet → ... → Profilo di rete → Privata`) oppure, da PowerShell amministratore, usare l'indice di interfaccia mostrato dal comando precedente:

   ```powershell
   Set-NetConnectionProfile -InterfaceIndex <INDICE> -NetworkCategory Private
   ```

   Se il PC ha più indirizzi IPv4 privati attivi, `install.ps1` richiede `-ListenAddress <IP_PC>`; in ogni caso è consigliato indicarlo sempre.
4. L'indirizzo del Pi si trova nel router (prenotazione DHCP) oppure sul pannello: **Impostazioni (ingranaggio) → Display → Dashboard → “Arrange it in a browser”** mostra l'indirizzo dell'editor (es. `http://192.168.1.221:8090`).
5. Dal PC verificare l'accesso SSH al Pi (al primo collegamento confermare l'impronta del server e digitare la password; uscire con `exit`):

   ```powershell
   ssh <UTENTE_PI>@<IP_PI>
   ```

   Sul PC devono essere disponibili `ssh` e `scp` (OpenSSH Client, incluso in Windows 10/11 o attivabile tra le funzionalità opzionali di Windows).

### 3.2 Prerequisiti software

- **PC Windows:** PowerShell 5.1 o superiore; privilegi di amministratore per il wizard, `install.ps1`, `-Verify` e `uninstall.ps1`. Per compilare l'host o il wizard dai sorgenti serve **.NET SDK 10** (`dotnet --version` deve riportare `10.x`); se il pacchetto contiene già `HomeCanvasPcStats.exe` e `PFMonitor.Setup.exe` non serve.
- **Raspberry Pi:** HomeCanvas 2.1.1+14 funzionante; utente SSH con `sudo`; `openssl` e `curl` presenti (lo script CA verifica `openssl` e termina con un messaggio chiaro se manca).
- **Browser:** PC o telefono sulla stessa rete privata, in grado di aprire `http://<IP_PI>:8090` e di selezionare il file `dms1e4_pc_stats_custom.dart`.
- **File del pacchetto/repository privato:** il pacchetto privato `PFMonitor-0.1.0-private.zip` va verificato (sezione 3.3) ed estratto in `C:\PFMonitor` (stessa struttura del repository: radice `PFMonitor-0.1.0\`). Devono esistere almeno:
  - `VERSION`, `SHA256SUMS.txt`, `THIRD-PARTY-NOTICES.md` e `licenses\`;
  - `host\install.ps1`, `host\build.ps1`, `host\build-wizard.ps1`, `host\uninstall.ps1` e gli altri file di `host\`;
  - `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe` e `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe`;
  - `host\artifacts\packages\HomeCanvasPcStats-0.1.0-win-x64.zip` (ZIP self-contained dell'host, contiene `HomeCanvasPcStats.exe`);
  - `tools\install-panel-ca.sh` e `tools\verify-package.ps1`;
  - `exports\dms1e4_pc_stats_custom.dart`.
  Il pacchetto **non contiene** PawnIO (`PawnIO_setup.exe` o altri binari PawnIO), token, chiavi private o certificati: se questi file sono presenti il pacchetto è alterato o sbagliato e va rifiutato.

### 3.3 Verificare provenienza, versione e checksum del pacchetto

Il repository `dms1e4/PFMonitor` è **privato** in Fase 6: non esistono release pubbliche né aggiornamenti automatici. Usare solo il pacchetto privato `PFMonitor-0.1.0-private.zip` fornito dal proprietario o dal checkout privato autorizzato. **Non esiste aggiornamento automatico:** host, wizard e servizio non scaricano aggiornamenti; ogni nuova versione (incluse correzioni e patch di sicurezza del runtime .NET) va fornita come nuovo pacchetto, verificata con il nuovo SHA-256 e installata con il wizard o i comandi manuali. Il **checksum rileva corruzioni o modifiche** rispetto al valore atteso, ma **non sostituisce la fiducia nella provenienza**: l'hash vale solo se il valore di riferimento arriva da una fonte attendibile e separata (il proprietario del pacchetto); host e wizard non sono firmati Authenticode dal progetto. Dettagli e procedura completa in [`docs/package.md`](package.md).

1. Se il pacchetto è accompagnato dal file `.sha256` (o da un valore SHA-256 fornito separatamente), calcolare l'impronta dell'archivio e confrontarla esattamente (64 caratteri esadecimali; maiuscole/minuscole indifferenti):

   ```powershell
   Get-FileHash -Algorithm SHA256 .\PFMonitor-0.1.0-private.zip
   Get-Content .\PFMonitor-0.1.0-private.zip.sha256
   ```

   In alternativa con `sha256sum` (Git Bash/Linux): `sha256sum -c PFMonitor-0.1.0-private.zip.sha256`. In caso di differenza **non estrarre e non installare**: richiedere di nuovo il pacchetto dalla fonte privata.

2. Estrarre l'archivio in una cartella nuova e pulita (ad esempio `C:\PFMonitor\PFMonitor-0.1.0`), quindi verificare l'intero contenuto con lo script del pacchetto (non richiede privilegi di amministratore e non modifica nulla):

   ```powershell
   cd C:\PFMonitor\PFMonitor-0.1.0
   powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
   ```

   Lo script controlla `VERSION` (`0.1.0`), tutte le impronte in `SHA256SUMS.txt` (inclusi assenza di file mancanti o aggiunti), la presenza di host, wizard, ZIP host, script, widget, guide e licenze, l'assenza di PawnIO/segreti/file vietati, il fine riga LF di `tools\install-panel-ca.sh`, `HomeCanvasPcStats.exe --version` (`HomeCanvasPcStats 0.1.0`), la versione file del wizard (`0.1.0.0`) e la coincidenza tra `HomeCanvasPcStats.exe` e l'eseguibile nello ZIP self-contained. Stampa versione e SHA-256 di host, wizard e ZIP host e termina con `OK: pacchetto PFMonitor 0.1.0 verificato.`. In alternativa `python3 tools\build_package.py --verify .` verifica la cartella o l'archivio con gli stessi criteri. In caso di errore non procedere.

3. Per controllare a mano versione e hash degli eseguibili (confrontandoli con l'output di `verify-package.ps1` e con `SHA256SUMS.txt`):

   ```powershell
   .\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe --version
   [System.Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path .\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe)).FileVersion
   Get-FileHash -Algorithm SHA256 .\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe
   Get-FileHash -Algorithm SHA256 .\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe
   Get-FileHash -Algorithm SHA256 .\host\artifacts\packages\HomeCanvasPcStats-0.1.0-win-x64.zip
   ```

   L'output di `--version` atteso è `HomeCanvasPcStats 0.1.0`; la versione file del wizard è `0.1.0.0`; gli hash devono corrispondere a `SHA256SUMS.txt` e all'output di `verify-package.ps1`. Lo ZIP self-contained dell'host contiene un solo file `HomeCanvasPcStats.exe` con lo stesso hash dell'eseguibile in `host\artifacts\publish\win-x64\`.

### 3.4 PawnIO: installazione separata, consenso e temperatura CPU

La temperatura CPU richiede il driver di terze parti **PawnIO**. L'installer di PFMonitor **non scarica e non installa PawnIO** e non disabilita HVCI né la blocklist dei driver. Il percorso consigliato per la scelta è il wizard (sezione 2.3); questa sezione resta il riferimento manuale/fallback. Senza PawnIO il servizio funziona regolarmente e il widget mostra:

- CPU %, GPU %, temperatura GPU funzionanti;
- temperatura CPU `n/d` con nota `cpu_temp_unavailable · temperatura CPU n/d (PawnIO/ACL non disponibile).`

La scelta di installare PawnIO è dell'utente e richiede **consenso esplicito**. La versione verificata in Fase 0 è **PawnIO 2.2.0** (`PawnIO_setup.exe`), con questi dati di riferimento:

- SHA-256: `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`
- versione file: `2.2.0.0`
- firma Authenticode valida, firmatario `namazso.eu` (`CN=namazso.eu, O=namazso`), autorità `GLOBALTRUST 2015 CODESIGNING 1`.

Procedura se si intende installare PawnIO:

1. Ottenere `PawnIO_setup.exe` **solo dalla fonte ufficiale** del progetto PawnIO; non usare copie di terzi. Posizionarsi nella cartella che contiene il file e verificare:

   ```powershell
   Get-FileHash -Algorithm SHA256 .\PawnIO_setup.exe
   (Get-Item .\PawnIO_setup.exe).VersionInfo | Format-List FileVersion,ProductVersion
   Get-AuthenticodeSignature .\PawnIO_setup.exe | Format-List Status,StatusMessage,SignerCertificate
   ```

   Attendersi l'hash indicato sopra, `FileVersion : 2.2.0.0`, `Status : Valid` e il firmatario `namazso.eu`. Se hash, versione o firma non corrispondono, **fermarsi e non eseguire il file**.
2. Dopo aver verificato l'artefatto, eseguire `PawnIO_setup.exe` (doppio clic e conferma UAC) e completare l'installazione solo con il proprio consenso.
3. Eseguire `install.ps1` come amministratore (sezione 5.1, senza `-GenerateToken` se il token esiste già): applica in modo idempotente l'ACL del device `ROOT\PAWNIO\0000` ristretta a SYSTEM, Administrators e al solo account virtuale del servizio (`NT SERVICE\HomeCanvasPcStats`). Attendere `ACL device PawnIO aggiornata...` e `[OK] ACL device PawnIO ristretta...` in `-Verify`.
4. Se dopo l'ACL la temperatura CPU resta `n/d`, riavviare il device e il servizio da PowerShell amministratore:

   ```powershell
   pnputil /restart-device "ROOT\PAWNIO\0000"
   Restart-Service HomeCanvasPcStats
   ```

   In alternativa riavviare il PC. Verificare poi che il widget mostri un valore numerico per la CPU.

Se non si vuole installare PawnIO, saltare questa sezione e continuare: `cpu.temp: n/d` è il comportamento previsto e non blocca le altre metriche. Non allargare manualmente l'ACL del device e non elevare il servizio a `LocalSystem` o amministratore.

## 4. Preparare l'eseguibile dell'host sul PC Windows

Se il pacchetto contiene già `C:\PFMonitor\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe`, verificarlo con il checksum (sezione 3.3) e passare alla sezione 5 (oppure avviare il wizard, sezione 2).

Se si parte dai sorgenti (richiede .NET SDK 10), in PowerShell nella cartella del repository:

```powershell
cd C:\PFMonitor
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\build.ps1
```

Output atteso:

```text
Pubblicazione completata: C:\PFMonitor\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe
```

Nella cartella `host\artifacts\publish\win-x64\` viene prodotto un unico file `HomeCanvasPcStats.exe` self-contained. Verificarne versione e impronta SHA-256 (sezione 3.3) prima di installarlo.

Per pubblicare anche il wizard Windows guidato (self-contained single-file `win-x64`):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\build-wizard.ps1
```

Output atteso:

```text
Pubblicazione wizard completata: C:\PFMonitor\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe
Versione file wizard: 0.1.0.0; SHA-256: <impronta>
```

Il wizard non incorpora PawnIO né segreti; per l'uso del pacchetto verificare anche l'hash di `PFMonitor.Setup.exe` fornito dal pacchetto/CI. Se il pacchetto contiene già `PFMonitor.Setup.exe`, non serve compilarlo.

Per preparare il pacchetto privato completo (sorgenti, host, wizard, ZIP self-contained dell'host, `VERSION`, `SHA256SUMS.txt`, avvisi/licenze e documentazione) dopo aver pubblicato host e wizard:

```powershell
python3 tools\build_package.py --out dist
```

Il comando crea `dist\PFMonitor-0.1.0-private.zip` e `dist\PFMonitor-0.1.0-private.zip.sha256`, verifica automaticamente il pacchetto estratto e stampa versione e SHA-256 di host, wizard, ZIP host e archivio. `dist\` e `host\artifacts\` non vanno committati. Maggiori dettagli in [`docs/package.md`](package.md).

## 5. Installare l'host sul PC Windows

**Percorso manuale (fallback, automazione e troubleshooting).** Per l'utente finale il percorso principale è il wizard (sezione 2); i comandi seguenti restano il riferimento sottostante e il fallback.

Aprire **PowerShell come amministratore**, portarsi in `C:\PFMonitor` e usare i comandi seguenti. La porta predefinita è `8765`; se è occupata si può scegliere un'altra porta con `-Port <PORTA>` sia in `install.ps1` sia in `-Verify`, ricordandosi di usare lo stesso numero nell'opzione `Address` del widget.

### 5.1 Prima installazione (token consigliato come difesa aggiuntiva)

```powershell
cd C:\PFMonitor
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -GenerateToken
```

Parametri:

- `-PanelIp <IP_PI>`: IP esatto del pannello autorizzato dal firewall (obbligatorio).
- `-ListenAddress <IP_PC>`: IP privato del PC su cui ascolta il servizio e incluso nel certificato server (SAN `IP:<IP_PC>`). Se il PC ha un solo IP privato attivo può essere omesso, ma è consigliato indicarlo.
- `-PanelUser <UTENTE_PI>`: utente SSH del Pi usato nei comandi `scp`/`ssh` stampati nel riepilogo (default `pi`).
- `-GenerateToken`: genera un token casuale mostrato **una sola volta** e lo richiede su `/v1/health` e `/v1/stats`. È una difesa aggiuntiva consigliata; senza questo parametro l'API non richiede token e l'opzione `Token` del widget resta vuota. Se il token esiste già, omettere `-GenerateToken` per conservarlo.

Output atteso (valori e date dipendono dalla rete; il token non va copiato qui):

```text
Generati CA locale e certificato server con SAN IP:<IP_PC>.
Scadenze certificati: CA <data futura> UTC; server <data futura> UTC.
Nuovo token generato: viene mostrato una sola volta, conservarlo ora.
Token: <TOKEN_GENERATO>
ACL device PawnIO aggiornata: accesso completo solo a SYSTEM, Administrators e NT SERVICE\HomeCanvasPcStats; riavviare il PC se cpu.temp resta n/d.
[OK] Servizio Windows 'HomeCanvasPcStats' in esecuzione con account NT SERVICE\HomeCanvasPcStats.
[OK] Regola firewall 'HomeCanvasPcStats HTTPS' ristretta a TCP/8765, profilo Private, <IP_PC>, IP pannello <IP_PI>.
[OK] ACL device PawnIO ristretta a SYSTEM, Administrators e account del servizio S-1-5-80-....
[OK] Certificati locali validi per <IP_PC>; CA pubblica in C:\ProgramData\HomeCanvasPcStats\ca.crt.
[OK] GET /v1/health su https://<IP_PC>:8765 con verifica TLS e CA: HTTP 200, token accettato, versione 0.1.0.
Verifica post-installazione completata: OK.
Riepilogo installazione HomeCanvasPcStats:
  URL widget (HTTPS): https://<IP_PC>:8765/v1/stats
  Verifica salute: https://<IP_PC>:8765/v1/health
  Pannello autorizzato dal firewall: <IP_PI> (profilo Private, solo TCP/8765)
  Certificato pubblico CA da copiare sul Pi: C:\ProgramData\HomeCanvasPcStats\ca.crt
  Scadenza CA: <data>; scadenza certificato server: <data>
  Comandi per installare la CA sul Pi (eseguire da un altro computer con OpenSSH):
    scp "C:\ProgramData\HomeCanvasPcStats\ca.crt" <UTENTE_PI>@<IP_PI>:/tmp/pfmonitor-ca.crt
    scp "C:\PFMonitor\tools\install-panel-ca.sh" <UTENTE_PI>@<IP_PI>:/tmp/install-panel-ca.sh
    ssh <UTENTE_PI>@<IP_PI> "chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt"
  IP del pannello: mantenere <IP_PI> stabile con una prenotazione DHCP, perche' la regola firewall e' limitata a questo IP.
  ...
Installazione completata.
```

Casi particolari da riconoscere nell'output:

- **PawnIO assente o ACL non ancora applicata:** al posto della riga `ACL device PawnIO aggiornata` compare `ATTENZIONE: device PawnIO non rilevato (ROOT\PAWNIO\0000): cpu.temp restera' n/d finche' PawnIO non viene installato separatamente con consenso esplicito e install.ps1 non viene rieseguito per applicare l'ACL.` e in verifica `[WARN] Device PawnIO non rilevato...`. È normale se non si installa PawnIO; `cpu.temp` resta `n/d`. Se PawnIO è stato appena installato seguire la sezione 3.4.
- **Token:** salvare `<TOKEN_GENERATO>` in un gestore di password fino a quando non viene incollato nel widget (sezione 7.6). Non compare nel riepilogo né in file di log; sul PC resta solo l'hash salato in `C:\ProgramData\HomeCanvasPcStats\token.json`.
- **File e percorsi:** il certificato pubblico della CA è `C:\ProgramData\HomeCanvasPcStats\ca.crt`. Nella stessa cartella si trovano `ca.key`, `server.key` e `server.crt`: sono materiale privato con ACL ristrette a SYSTEM/Administrators (la chiave CA non è leggibile dal servizio) e non vanno mai copiati sul Pi, in screenshot o nel repository. Trasferire solo `ca.crt`.
- **Rete non privata o IP multipli:** se lo script segnala che la rete non è `Private`, correggere la sezione 3.1; se non riesce a determinare l'IP del PC, indicare `-ListenAddress <IP_PC>`.
- **Errore:** lo script termina con errore e codice diverso da zero; leggere il messaggio `[FAIL]`/`ERRORE` e correggere prima di proseguire.

### 5.2 Reinstallazione, aggiornamento o applicazione ACL dopo PawnIO

Rieseguire lo stesso comando **senza** `-GenerateToken`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI>
```

Output atteso: `CA locale e certificato server esistenti conservati...` (oppure `Certificato server rinnovato...` se cambia l'IP o il certificato è in scadenza), nessuna riga `Token:`, `ACL device PawnIO aggiornata...` o `gia' configurata`, verifica `HTTP 401 atteso senza token, autenticazione Bearer attiva (token non disponibile in questa verifica).` se il token è richiesto, oppure `HTTP 200` se non lo è, e `Verifica post-installazione completata: OK.`.

Non usare `-GenerateToken` su una reinstallazione di routine: sostituisce il token esistente, invalida subito quello precedente e obbliga ad aggiornare il widget (sezione 9.3).

### 5.3 Esportare solo il certificato pubblico della CA in un percorso comodo (opzionale)

Il percorso predefinito `C:\ProgramData\HomeCanvasPcStats\ca.crt` è già utilizzabile con `scp`. Se si preferisce un percorso visibile, ad esempio sul Desktop:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -ExportCaTo C:\Users\<UTENTE_WINDOWS>\Desktop\pfmonitor-ca.crt
```

Il riepilogo e `-Verify` usano quel percorso. Anche in questo caso viene esportato **solo** il certificato pubblico `ca.crt`.

## 6. Installare la CA pubblica sul Raspberry Pi via SSH

**Percorso manuale (fallback, automazione e troubleshooting).** Il wizard (sezione 2.5) esegue gli stessi comandi in una finestra OpenSSH guidata e mostra il percorso di `ca.crt`; i comandi seguenti restano il riferimento e il fallback copiabile.

I comandi vanno eseguiti da un altro computer (tipicamente il PC Windows) con OpenSSH Client. Sono gli stessi stampati nel riepilogo di `install.ps1`; se si è usato `-ExportCaTo`, sostituire il percorso del primo `scp` con quello scelto. Trasferire **solo** `ca.crt`: lo script rifiuta file che contengono chiavi private o certificati non CA.

```powershell
scp "C:\ProgramData\HomeCanvasPcStats\ca.crt" <UTENTE_PI>@<IP_PI>:/tmp/pfmonitor-ca.crt
scp "C:\PFMonitor\tools\install-panel-ca.sh" <UTENTE_PI>@<IP_PI>:/tmp/install-panel-ca.sh
ssh <UTENTE_PI>@<IP_PI> "chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt"
```

- Al primo collegamento SSH confermare l'impronta del server e digitare la password dell'utente del Pi.
- Se `sudo` sul Pi chiede la password e il comando remoto non ha un terminale interattivo, usare `ssh -t` con lo stesso comando remoto per poter digitare la password:

  ```powershell
  ssh -t <UTENTE_PI>@<IP_PI> "chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt"
  ```

- Lo script è idempotente: una seconda esecuzione sostituisce lo stesso file senza duplicati.

Output atteso (la seconda esecuzione mostra `0 added, 0 removed`):

```text
CA pubblica da installare: /tmp/pfmonitor-ca.crt
Impronta SHA-256 CA: <impronta>
Certificato pubblico installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt (root:root 0644).
...
Verifica catena openssl: /usr/local/share/ca-certificates/pfmonitor-host-ca.crt: OK
HomeCanvas riavviato: homecanvas.service attivo.
OK: certificato pubblico CA installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store aggiornato e catena verificata con openssl verify.
```

Lo script installa il solo certificato pubblico in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt`, esegue `update-ca-certificates`, verifica la catena con `openssl verify` e riavvia `homecanvas.service` utente se presente e attivo. Se `systemctl` non è disponibile o il servizio utente non esiste, lo script lo segnala: in tal caso verificare come è avviato HomeCanvas sul proprio Pi e riavviarlo (ad esempio **Impostazioni → System → Restart** sul pannello oppure il comando SSH con `systemctl --user restart homecanvas.service` della sezione 10).

Verifiche di successo:

1. Dal PC, in PowerShell amministratore:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -Verify -PanelIp <IP_PI>
   ```

   Output atteso con `[OK]` per servizio, firewall, ACL PawnIO (o `[WARN]` se il device non è installato), certificati/CA e `/v1/health`, seguito da:

   ```text
   Verifica post-installazione completata: OK.
   ```

   Con token attivo la riga health attesa è `HTTP 401 atteso senza token, autenticazione Bearer attiva (token non disponibile in questa verifica).`; senza token è `HTTP 200, versione 0.1.0.`. In caso di errore `-Verify` esce con codice 1 e stampa righe `[FAIL]` con il comando da eseguire.

2. Dal Pi via SSH, verificare che il trust store di sistema accetti il TLS dell'host (senza inviare il token):

   ```powershell
   ssh <UTENTE_PI>@<IP_PI> "curl -sS -o /dev/null -w 'HTTP=%{http_code}\n' https://<IP_PC>:8765/v1/health"
   ```

   Output atteso: `HTTP=401` se il token è richiesto (TLS accettato; manca solo l'autenticazione) oppure `HTTP=200` se il token non è configurato. Un errore TLS (`unable to get local issuer certificate`) indica che la CA non è stata installata correttamente o che l'indirizzo non corrisponde al SAN del certificato; `HTTP=000` o timeout indica invece rete/firewall/host non raggiungibile.

## 7. Installare e configurare il widget in HomeCanvas

Le etichette dell'interfaccia sono indicate come nell'`app-ref` fissato (`9e3b440...`, HomeCanvas 2.1.1+14, lingua inglese); se il pannello o il browser usano un'altra lingua possono comparire tradotte. Nella verifica reale con interfaccia italiana le voci corrispondenti erano ad esempio **Impostazioni → Dashboard → Widget scritti in Dart**, **Widget personalizzati**, **Carica un widget**, **Salva sul pannello**, **Dimensione testo** e **Pagina 4**; le etichette delle opzioni del widget (`Address`, `Name`, `Refresh every`, `Token`) restano quelle del widget.

### 7.1 Attivare “Widgets written in Dart” sul pannello (solo touch del pannello)

Questa operazione si fa **fisicamente sul pannello**: l'editor non può attivarla.

1. Toccare l'icona **Settings** (ingranaggio) sul pannello.
2. Aprire la scheda **Display** e scorrere fino alla sezione **Dashboard** (i messaggi di HomeCanvas la chiamano brevemente “Settings → Dashboard”).
3. Attivare l'interruttore **Widgets written in Dart**. Il sottotitolo avvisa che consente all'editor di accettare widget Dart e compilarli nel pannello; lasciarlo spento quando non serve.
4. Nella stessa sezione, la voce **Arrange it in a browser** mostra l'indirizzo dell'editor, ad esempio `http://<IP_PI>:8090` (oppure il nome host `.local`). Prendere nota dell'indirizzo e dell'IP del Pi.

Se l'interruttore è spento, la pagina **Custom widgets** mostra il messaggio rosso `Widgets written in Dart are switched off. Switch them on at the panel: Settings → Dashboard → Widgets written in Dart.` e gli add-on Dart di librerie di terze parti non vengono installati.

### 7.2 Accedere all'editor dal browser con il codice del pannello

1. Dal browser di un PC o telefono sulla stessa rete aprire `http://<IP_PI>:8090` (esempio: `http://192.168.1.221:8090`). Se il pannello espone un nome host, funziona anche `http://<nome-host>.local:8090`.
2. Alla prima connessione compare la richiesta di accesso **Sign in to the panel**. Fare clic su **Show a code on the panel**.
3. Sul pannello compare una scheda con il titolo **For the dashboard editor, for two minutes** e il codice a sei cifre **Sign-in code XXX XXX**. Il codice vale due minuti e si può sbagliare al massimo cinque volte.
4. Nel browser digitare le sei cifre nel campo **Then type the code it shows** (lo spazio è facoltativo) e fare clic su **Sign in**.
5. Se il codice è scaduto o sono finiti i tentativi, ripetere **Show a code on the panel**; se il pannello risponde che è troppo presto, attendere i secondi indicati e riprovare. Il browser resta connesso per un anno; nella barra laterale **Signed in** si può fare **Sign out** o **Sign out everywhere**.

Per il resto della procedura non serve digitare nulla sul pannello: si usa il browser.

### 7.3 Scegliere il percorso: Custom widget (repository privato) oppure libreria di terze parti (#29)

| | **Custom widget single-file** (usare con repository privato) | **Libreria di terze parti** (solo dopo #29) |
|---|---|---|
| File/sorgente | `C:\PFMonitor\exports\dms1e4_pc_stats_custom.dart` | repository pubblico `dms1e4/PFMonitor`, indice sul branch `catalogue` |
| Dove si carica | editor → **Custom widgets** → **Upload a widget** | editor → **Add-ons** → **Third-party libraries** → `dms1e4/PFMonitor` |
| Disponibile ora? | **Sì**, con repository privato | **No**: HomeCanvas legge `raw.githubusercontent.com` senza autenticazione, quindi con repository privato la libreria non è leggibile |
| Etichetta di sicurezza | codice Dart caricato manualmente; richiede l'interruttore sul pannello | HomeCanvas la segna **Untested** (non verificata) e mostra l'avviso di rischio |
| Quando si prova | Fase 5–6 (#25/#26/#27) | #29, solo dopo approvazione esplicita e pubblicazione |

Entrambi i percorsi portano allo stesso tile **PC stats** (tipo `dms1e4_pc_stats`, categoria **Home lab**). Non tenere installati entrambi insieme: se il Custom widget è già installato, rimuoverlo dalla pagina Custom widgets prima di scaricare l'add-on dalla libreria (altrimenti HomeCanvas lo lascia fuori perché il tipo di widget esiste già). Finché il repository resta privato, nella pagina Add-ons la voce `dms1e4/PFMonitor` in Third-party libraries non è un guasto: usare il Custom widget e rimandare la prova della libreria a #29.

### 7.4 Caricare il Custom widget single-file e attendere la compilazione

1. Nell'editor fare clic su **Custom widgets** (barra in alto sotto “Also here”) oppure aprire direttamente `http://<IP_PI>:8090/widgets`. La pagina mostra **Custom widgets**, la sezione **Installed** e il pulsante **＋ Upload a widget**.
2. Fare clic su **＋ Upload a widget** e selezionare il file `exports\dms1e4_pc_stats_custom.dart` (sul PC: `C:\PFMonitor\exports\dms1e4_pc_stats_custom.dart`; se si usa il telefono, copiare prima il file sul telefono). Il file deve mantenere il nome in minuscolo con lettere, cifre e underscore (`dms1e4_pc_stats_custom.dart`), un solo `.dart`, dimensione sotto 256 KB (circa 85 KB). Non modificarlo.
3. La pagina mostra l'avanzamento:
   - `Checking dms1e4_pc_stats_custom.dart…`
   - `Building dms1e4_pc_stats_custom.dart into the panel — this takes a few minutes…`
   - `Restarting the panel with dms1e4_pc_stats_custom.dart…`
   - se il pannello non risponde per il riavvio: `The panel is restarting…`

   Attendere senza premere altre volte Upload: la compilazione richiede alcuni minuti e il pannello si riavvia.
4. Esito positivo atteso:
   - messaggio `dms1e4_pc_stats_custom.dart is built in and running. It is in the editor, under "Add a widget".`
   - nella lista **Installed** compare `⚙️ dms1e4_pc_stats_custom.dart` con la descrizione `Written in Dart, built into the panel`, pulsanti **Download** e **Remove**.
5. Se la compilazione fallisce, il pannello resta sulla versione precedente e la pagina mostra l'errore in rosso (`dms1e4_pc_stats_custom.dart was not installed. The panel is as it was. Fix what is below and upload it again.`). Verificare di aver usato il file integro del pacchetto e, se serve, rigenerarlo sul PC con `python3 tools/export_custom_widget.py` e ricaricarlo con lo stesso nome.

### 7.5 Aggiungere il tile su una pagina di prova

1. Tornare al **Dashboard** con `← Dashboard` (oppure `http://<IP_PI>:8090/`). Se l'editor era già aperto, ricaricare la pagina se il nuovo widget non compare ancora nella palette.
2. Nella barra dei numeri di pagina sopra l'anteprima fare clic su **+** (tooltip **Add a page**): viene creata e selezionata una nuova pagina vuota, ad esempio **Page 2**. In questo modo le pagine esistenti non vengono modificate.
3. Nel pannello laterale **Add a widget** aprire il gruppo **Home lab** e fare clic su **🖥️ PC stats** (descrizione: “CPU and GPU usage and temperatures of a Windows PC on your home network. Fits any tile from 2x2 up; 3x3 recommended.”). Il tile viene aggiunto alla pagina di prova nella prima posizione libera, dimensione predefinita 3×3 (minima 2×2), e appare selezionato.
4. Nel pannello **Widget** compaiono le opzioni del tile. Non serve ridimensionarlo per la prova; le dimensioni consigliate e i limiti pratici sono descritti qui sotto.

   **Dimensioni consigliate e comportamento del layout responsive (#46, verificato sul pannello 800×480 in #26):**

   L'orientamento (CPU e GPU affiancate oppure impilate) è scelto dalla **proporzione reale del tile** dopo padding e barra superiore del pannello, non solo dal numero di celle: sul pannello di prova 800×480 con barra superiore attiva un tile 3×3 risulta più largo che alto e mostra quindi CPU e GPU affiancate; su celle quadrate o verticali (o con un tile più alto come 3×4/2×6) le metriche sono impilate.

   | Dimensione | Uso consigliato | Comportamento |
   |---|---|---|
   | **3×3** (predefinita) | Scelta consigliata sulla pagina principale | Header compatto, percentuali e temperature leggibili; sul pannello 800×480 verificato CPU e GPU affiancate (impilate su celle quadrate/verticali). Il nome può essere ellissato con tooltip se lo spazio non basta |
   | **3×2** e **4×3** | Alternative consigliate su pagine con più tile | Su 3×2 CPU e GPU sono affiancate; su 4×3 restano affiancate con più spazio verticale |
   | **6×2**, **4×2**, **12×2** (larghe e basse) | Titoli/riepiloghi orizzontali | CPU e GPU affiancate in due colonne: percentuali, temperature e barre di utilizzo sfruttano la larghezza (verificato 6×2 sul pannello reale, titolo completo e nessun overflow) |
   | **2×4**, **2×6**, **2×8** (strette e alte) | Colonne strette del pannello | Header compatto e metriche impilate; il nome lungo va a capo o si tronca con tooltip, senza ridurre percentuali e temperature (verificato 2×6 sul pannello reale) |
   | **2×2** (minima) | Spazio ridotto | Layout compatto: percentuali e temperature restano leggibili; nomi lunghi e note possono andare a capo o troncarsi con tooltip; i messaggi di errore restano azionabili |

   - **Modificare le dimensioni e la leggibilità:** oltre a ridimensionare il tile trascinandone l'angolo nell'editor, **è consigliato modificare la dimensione del testo del tile dal pannello Widget della dashboard web** (`http://<IP_PI>:8090`), alla voce **Text size** (dimensione del testo), e poi fare clic su **Save to panel**. Non serve e non è consigliato modificare a mano i file di configurazione del Pi: la regolazione va sempre fatta dalla dashboard web. Nell'`app-ref` fissato le scelte disponibili sono `Tiny` (0,6), `Very small` (0,7), `Smaller` (0,8), `Small` (0,9), `Normal` (1,0, predefinita), `Slightly larger` (1,1), `Large` (1,25), `Larger` (1,4), `Very large` (1,6), `Huge` (1,8), `Enormous` (2,0) e `Absurd` (2,5); il widget onora l'ingrandimento fino a 1,6 dentro il tile e ricalcola il layout, quindi per un pannello visto da lontano è consigliabile abbinare al ridimensionamento del tile una **Text size** maggiore (ad esempio `Large`/`Larger`) invece di ingrandire solo il tile.
   - **Limiti massimi HomeCanvas:** nell'`app-ref` fissato (`9e3b440...`, HomeCanvas 2.1.1+14) `DashboardWidgetType` espone solo `defaultWidth`/`defaultHeight`/`minWidth`/`minHeight` (nessun `maxWidth`, `maxHeight` o vincolo di proporzione) e la griglia `DashboardGrid` è 12×8; l'editor limita il ridimensionamento alla griglia e ai minimi del widget. Il widget dichiara quindi `minWidth: 2`, `minHeight: 2`, default 3×3 e `fitsItself: true`; non è possibile impostare limiti massimi senza modificare HomeCanvas. Il layout adattivo copre tutte le proporzioni raggiungibili nella griglia 12×8, comprese 12×2 e 2×8, senza rompere i tile già configurati.
   - **Testo ingrandito:** con testo di sistema/HomeCanvas fino a 2,0 il layout ricalcola spazi e dimensioni; dentro il tile la scala del testo viene limitata a 1,6 per preservare gerarchia e leggibilità, con valori principali (percentuali/temperature) non sotto i 18 px e testi secondari non sotto i 10,5 px sul pannello. Non viene più ridotto indistintamente l'intero contenuto con `FittedBox`: nomi e messaggi lunghi usano ellissi con tooltip quando lo spazio non basta.

### 7.6 Configurare le opzioni del tile

Compilare le opzioni nel pannello **Widget** dell'editor:

| Opzione (etichetta nell'editor) | Valore | Note |
|---|---|---|
| **Address** | `https://<IP_PC>:8765` (es. `https://192.168.1.213:8765`) | Obbligatoria. Solo HTTPS, IPv4 privato e porta esplicita; nessun percorso, query o credenziali. Non scrivere `/v1/stats`: il widget lo aggiunge da solo. |
| **Name** | facoltativo, es. `PC studio` | Etichetta mostrata al posto del nome del PC riportato dall'host. Vuoto = nome del PC. |
| **Refresh every** | `2 s` (predefinito), `3 s`, `5 s` o `10 s` | Frequenza di polling di `/v1/stats` mentre il tile è visibile (default 2 s). Nessuna richiesta quando il tile è nascosto. |
| **Token** | incollare `<TOKEN_GENERATO>` se l'host richiede il token, altrimenti lasciare vuoto | Campo password mascherato. Incollare il token una sola volta; non inserirlo in screenshot, log o repository. HomeCanvas lo salva in chiaro nella propria configurazione sul Pi. Se il campo mostra già dei puntini, lasciarlo invariato per conservarlo; digitare sostituisce il valore. |

Altre opzioni di aspetto (Font, **Text size**, Only show it between, Page) sono facoltative per la verifica; per regolare le dimensioni del tile, oltre al ridimensionamento, è consigliato cambiare **Text size** dalla dashboard web (sezione 7.5).

Fare clic su **Save to panel** nella barra in alto: l'indicatore **Unsaved changes** deve diventare **Saved**. Senza questo passaggio le modifiche all'editor non arrivano al pannello.

### 7.7 Verificare il funzionamento del tile sul pannello

1. Sul pannello, dopo il salvataggio, il tile **PC stats** mostra i valori di CPU e GPU. Inizialmente può comparire `Lettura iniziale…`, poi i dati con `Aggiornato ...`; dopo un errore l'ultimo dato valido viene conservato e mostrato attenuato con la sua età.
2. Controlli attesi:
   - CPU % e GPU % variano in modo coerente con l'attività del PC;
   - temperatura GPU numerica se il sensore/driver è disponibile;
   - temperatura CPU numerica se PawnIO è installato e l'ACL è attiva; senza PawnIO compare `n/d` con la nota `cpu_temp_unavailable · temperatura CPU n/d (PawnIO/ACL non disponibile).`, senza falso allarme;
   - nessun messaggio di errore rosso.
3. Se il tile mostra un errore pur avendo un indirizzo valido, toccare **Verifica connessione** sul tile: esegue una richiesta a `GET /v1/health` con gli stessi timeout/TLS/token e mostra ad esempio `Connessione OK · host 0.1.0` (oppure l'errore specifico). Il controllo parte solo al tocco e non modifica polling o cache.
4. Se si vuole eliminare la pagina di prova: selezionare la scheda della pagina, fare clic su **Delete page N** e confermare, poi **Save to panel**. Il widget può anche essere rimosso con **Remove widget** nel pannello **Widget**.
5. Eventuali errori del tile sono descritti nella sezione 10.

### 7.8 Percorso dalla libreria di terze parti (solo dopo pubblicazione #29)

Questo percorso si prova **solo dopo** l'approvazione esplicita, la pubblicazione del repository e la verifica dell'indice pubblico in #29. Con il repository ancora privato HomeCanvas non può leggere `https://raw.githubusercontent.com/dms1e4/PFMonitor/catalogue/index.json` senza autenticazione: in Fase 5 usare il Custom widget della sezione 7.4.

Quando il repository sarà pubblico e l'indice `catalogue` sarà raggiungibile:

1. Accertarsi che sul pannello sia attivo **Settings → Display → Dashboard → Widgets written in Dart** (sezione 7.1).
2. Nell'editor aprire **Add-ons** (barra in alto, oppure `http://<IP_PI>:8090/addons`).
3. Espandere la voce **Third-party libraries**.
4. Nel campo con segnaposto `owner/name on GitHub` scrivere `dms1e4/PFMonitor`.
5. Spuntare la casella `I understand that this library is untested, and that what I install from it is at my own risk.` e fare clic su **Add library**. Attendere `Reading the library.`.
6. La libreria compare nell'elenco con il numero di add-on; **PC stats** viene mostrato tra gli add-on con l'etichetta **Untested - from dms1e4/PFMonitor** (non verificato da HomeCanvas).
7. Fare clic su **Download** sull'add-on **PC stats** (gli add-on di una libreria di terze parti si scaricano uno alla volta, non con il cestino del catalogo). Il pannello verifica, compila e si riavvia in alcuni minuti; se **Widgets written in Dart** è spento, l'add-on viene scaricato ma non installato con il messaggio `Code from another library: switch on "Widgets written in Dart" in Settings → Dashboard, on the panel, to allow it.`
8. Tornare al **Dashboard**: nella palette **Add a widget → Home lab** compare **🖥️ PC stats**, da aggiungere e configurare come nelle sezioni 7.5–7.7. Se il Custom widget con lo stesso tipo è ancora installato, rimuoverlo prima dalla pagina **Custom widgets** per evitare il messaggio `Downloaded, but not in the app: the panel already has a widget type that it brings.`

## 8. Checklist di successo

- [ ] Rete privata, profilo Windows `Private`, prenotazioni DHCP per PC e Pi; nessun port forwarding.
- [ ] **Pacchetto privato (#27):** archivio `PFMonitor-0.1.0-private.zip` ricevuto dalla fonte privata; SHA-256 dell'archivio confrontato con il file `.sha256`/valore fornito; `tools\verify-package.ps1` termina con `OK: pacchetto PFMonitor 0.1.0 verificato.`; versione host `0.1.0`, versione file wizard `0.1.0.0`, assenza di PawnIO/segreti nel pacchetto.
- [ ] **Percorso wizard (#39):** `PFMonitor.Setup.exe` avviato con UAC, prerequisiti `[OK]` (host/versione/SHA-256, script, OpenSSH), configurazione valida (IP Pi, IP PC, porta, utente SSH), scelta PawnIO esplicita — installer verificato (hash/versione/firma) e installato con conferma oppure **Continua senza PawnIO** —, installazione/verifica host `OK`, token copiato una sola volta dal campo mascherato e mai scritto in log/file/riepiloghi, CA pubblica installata sul Pi con esito `OK:` e riavvio HomeCanvas (o comandi copiabili), verifica finale `OK`, Address/Token incollati nel tile e **Save to panel**.
- [ ] **Percorso manuale (fallback):** pacchetto/checksum verificato; `HomeCanvasPcStats.exe --version` stampa `HomeCanvasPcStats 0.1.0` (o versione del pacchetto).
- [ ] `install.ps1` termina con `Installazione completata.` e `Verifica post-installazione completata: OK.`; token salvato una sola volta e in luogo sicuro.
- [ ] `ca.crt` è `C:\ProgramData\HomeCanvasPcStats\ca.crt` (o il percorso di `-ExportCaTo`), trasferito come solo file pubblico sul Pi.
- [ ] `tools/install-panel-ca.sh` termina con `OK: certificato pubblico CA installato...` e `HomeCanvas riavviato: homecanvas.service attivo.`.
- [ ] `install.ps1 -Verify -PanelIp <IP_PI>` stampa tutti `[OK]` (o `[WARN]` PawnIO se non installato) e `Verifica post-installazione completata: OK.`.
- [ ] Dal Pi `curl` a `/v1/health` restituisce `HTTP=401` (con token) o `HTTP=200` (senza token), senza errori TLS.
- [ ] Sul pannello è attivo **Widgets written in Dart**; nell'editor il Custom widget risulta `built in and running` e **Saved** dopo la configurazione del tile.
- [ ] Il tile **PC stats** sul pannello mostra CPU e GPU; `cpu.temp` è numerico con PawnIO/ACL oppure `n/d` con nota `cpu_temp_unavailable` senza PawnIO. Alla dimensione consigliata 3×3 e nelle combinazioni estreme larghe/basse (es. 6×2) e strette/alte (es. 2×6) percentuali e temperature restano leggibili senza overflow né ritagli; i tile larghi mostrano CPU e GPU affiancate. Per regolare le dimensioni, oltre al ridimensionamento del tile, è stata usata/è consigliata **Text size** dalla dashboard web (editor del tile → pannello Widget → Save to panel).
- [ ] Nessun token, chiave privata, password o certificato privato in screenshot, log, issue o repository.

## 9. Manutenzione: aggiornamenti, IP, token e certificati

### 9.1 Aggiornare l'host o il widget

- **Nessun aggiornamento automatico:** host, wizard e servizio non controllano né scaricano aggiornamenti. Ogni nuova versione (correzioni, patch di sicurezza del runtime .NET self-contained, aggiornamento di LibreHardwareMonitorLib) arriva come nuovo pacchetto privato con nuovo `VERSION` e nuovi `SHA256SUMS.txt`/`.sha256`.
- **Host:** verificare il nuovo pacchetto con lo SHA-256 e `tools\verify-package.ps1` (sezione 3.3) e sostituire la cartella del pacchetto con quella nuova (ad esempio in una cartella nuova `C:\PFMonitor\PFMonitor-<nuova versione>`); eseguire `host\build.ps1` e/o `host\build-wizard.ps1` solo se si compila dai sorgenti; rieseguire `install.ps1` come amministratore **senza** `-GenerateToken` (sezione 5.2) oppure il wizard dalla nuova cartella (pagina **Installa o aggiorna host**, senza spuntare **Genera un nuovo token** se il token esiste già). CA, certificato server e token esistenti vengono conservati se validi. La distribuzione self-contained non riceve automaticamente le patch del runtime .NET.
- **Widget:** caricare il nuovo `exports\dms1e4_pc_stats_custom.dart` dalla pagina **Custom widgets** con lo stesso nome (sostituisce la versione installata e ricompila il pannello), oppure aggiornare l'add-on dalla libreria dopo #29. L'host e il widget devono restare compatibili con lo schema `1`.

### 9.2 Cambio di IP del PC o del Pi

- **Cambia l'IP del PC (`<IP_PC>`):** aggiornare la prenotazione DHCP sul router; in PowerShell amministratore eseguire

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <NUOVO_IP_PC> -PanelUser <UTENTE_PI>
  ```

  Lo script aggiorna firewall e certificato server con il nuovo SAN usando la stessa CA (`Certificato server rinnovato...; nessuna azione richiesta sul Pi.`). Nell'editor aggiornare **Address** del tile con `https://<NUOVO_IP_PC>:8765` e **Save to panel**. Il trust store del Pi non va toccato perché la CA è la stessa.

- **Cambia l'IP del Pi (`<IP_PI>`):** aggiornare la prenotazione DHCP sul router; in PowerShell amministratore eseguire

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <NUOVO_IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI>
  ```

  La regola firewall viene aggiornata; CA e certificato server restano invariati e il widget non cambia indirizzo (continua a contattare il PC). Verificare con `-Verify -PanelIp <NUOVO_IP_PI>`. I comandi `scp`/`ssh` successivi useranno il nuovo IP del Pi.

### 9.3 Token: rotazione o token perso

- Se il token è stato perso o si sospetta sia stato esposto, da **PowerShell amministratore** sul PC (oppure dal wizard: **Manutenzione → Ruota token**, che mostra il nuovo token solo mascherato con copia):

  ```powershell
  & 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' --rotate-token
  ```

  Il comando genera un nuovo token casuale, lo mostra **una sola volta** e invalida immediatamente il precedente senza riavviare il servizio. Non disabilitare l'autenticazione modificando o cancellando a mano `token.json`: il servizio è fail-closed e può rifiutare l'avvio o rispondere `500`.
- Aggiornare subito l'opzione **Token** del tile nell'editor con il nuovo valore e **Save to panel**. Verificare con il tile o con **Verifica connessione** sul tile (`Connessione OK · host 0.1.0`).
- Se il token non è mai stato configurato, `--rotate-token` risponde `Token non configurato: usare install.ps1 -GenerateToken.`: in tal caso eseguire `install.ps1` con `-GenerateToken` per abilitarlo e aggiornare il widget.
- Reinstallare senza `-GenerateToken` conserva il token esistente ma non lo ristampa; per riottenere un token smarrito serve `--rotate-token`.

### 9.4 Rinnovo e rotazione dei certificati

- Scadenze predefinite: **CA locale 3650 giorni**, **certificato server 397 giorni**. Le scadenze compaiono nel riepilogo di `install.ps1` e in `-Verify`.
- **Rinnovo del solo certificato server** (stessa CA, nessuna azione sul Pi; dal wizard: **Manutenzione → Rinnova certificato server**): automatico se il certificato scade entro 30 giorni o se cambia l'IP/SAN del PC; si può forzare con:

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -RenewCertificate
  ```

  Output atteso: `Certificato server rinnovato con la CA locale esistente...; nessuna azione richiesta sul Pi.` e verifica `OK`. Non serve ricopiare `ca.crt` sul Pi.

- **Rotazione CA + certificato server** (automatica se la CA scade entro 90 giorni o non è valida; oppure forzata; dal wizard: **Manutenzione → Ruota CA e certificato**, poi ripetere la CA sul Pi dalla pagina dedicata):

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -RotateCa
  ```

  Dopo la rotazione **rieseguire i comandi `scp`/`ssh` della sezione 6** con il nuovo `ca.crt` stampato nel riepilogo: lo script del Pi sostituisce il certificato pubblico, aggiorna il trust store e riavvia HomeCanvas. Poi verificare dal Pi con `curl` e dal PC con `-Verify`. Senza questo passaggio il pannello rifiuta il TLS (`unable to get local issuer certificate`).

- Trasferire sempre e solo `ca.crt`: `ca.key`, `server.key` e `server.crt` restano sul PC e non vanno copiati né condivisi.

## 10. Troubleshooting

| Sintomo | Causa probabile | Soluzione verificata |
|---|---|---|
| Il tile mostra `Errore TLS/CA non attendibile: installa la CA del PC sul pannello con tools/install-panel-ca.sh.` | CA pubblica non installata sul Pi, certificato scaduto/ruotato, `HomeCanvas` non riavviato dopo l'installazione, oppure `Address` usa un IP diverso dal SAN del certificato. | Rieseguire la sezione 6 (`scp`/`ssh` con `ca.crt` corrente); controllare che lo script stampi `Verifica catena openssl: ... OK` e `HomeCanvas riavviato: homecanvas.service attivo.`. Se il servizio non c'era/era inattivo, riavviarlo con `ssh <UTENTE_PI>@<IP_PI> 'XDG_RUNTIME_DIR=/run/user/$(id -u) systemctl --user restart homecanvas.service'`. Verificare `Address` = `https://<IP_PC>:8765`; se l'IP del PC è cambiato seguire 9.2. Controllare `curl` dal Pi (sezione 6) e `-Verify` dal PC. |
| Dopo aver installato la CA il widget continua a dare errore TLS | HomeCanvas non è stato riavviato (la CA è nel trust store di sistema, ma il processo usa quello caricato all'avvio). | Riavviare HomeCanvas: lo fa `install-panel-ca.sh`; in alternativa eseguire il comando SSH con `systemctl --user restart homecanvas.service` mostrato nella sezione 10 o **Settings → System → Restart** sul pannello. Verificare con `curl` dal Pi. |
| Il tile mostra `Token errato o mancante (401): inseriscilo nelle impostazioni del tile o rigeneralo con --rotate-token.` | Token assente o errato nel tile, token ruotato, token generato due volte. | Aprire le impostazioni del tile nell'editor, incollare il token corrente nell'opzione **Token** (o lasciarlo vuoto se l'host non richiede token) e **Save to panel**. Se il token è perso, eseguire `--rotate-token` (sezione 9.3) e aggiornare il tile. |
| `--rotate-token` risponde `Token non configurato: usare install.ps1 -GenerateToken.` | L'host è stato installato senza token. | Eseguire `install.ps1 ... -GenerateToken` come amministratore, salvare il token mostrato una sola volta e inserirlo nel tile. Non modificare `token.json` a mano. |
| Il tile mostra `Host non raggiungibile: controlla PC acceso, indirizzo e regola firewall.` o `Timeout: verifica che il PC sia acceso e collegato alla stessa rete.` | PC spento/in sospensione, IP cambiato, rete del PC impostata su `Public`, firewall/regola non aggiornata, Pi e PC non sulla stessa rete privata. | Verificare che il PC sia acceso e collegato alla stessa rete; eseguire `install.ps1 -Verify -PanelIp <IP_PI>` (mostra `[FAIL]` con il comando da eseguire). Se l'IP del Pi è cambiato eseguire 9.2 con il nuovo `-PanelIp`; se è cambiato il PC eseguire 9.2 con il nuovo `-ListenAddress` e aggiornare **Address**. Controllare che il profilo sia `Private` (3.1). Non aprire il firewall alla subnet né aggiungere port forwarding. |
| Il firewall blocca un altro dispositivo della LAN (telefono, altro PC) | Comportamento **atteso**: la regola accetta solo l'IP esatto del Pi. | Nessuna azione: non allargare la regola. Verificare solo che `-Verify` riporti l'IP esatto del pannello. |
| Il tile mostra `Schema non supportato: aggiorna host e widget all'ultima versione.` | Host e widget hanno versioni incompatibili o l'host espone uno schema diverso da `1`. | Aggiornare host (sezione 9.1) e widget dallo stesso pacchetto; `--version` deve corrispondere alla versione attesa e `/v1/health` deve riportare la versione; ricaricare il Custom widget aggiornato e salvare. |
| Il tile mostra `Risposta non valida: verifica l'indirizzo dell'host e la sua versione.` o `Risposta inattesa (HTTP ...)` | Indirizzo con percorso/porta errata, host non aggiornato, risposta non compatibile con lo schema 1. | Controllare **Address** = `https://<IP_PC>:8765` senza `/v1/stats`, porta o percorso; aggiornare host e widget; eseguire `-Verify`. Il servizio espone solo `/v1/health` e `/v1/stats` in HTTPS. |
| Temperatura CPU `n/d` con nota `cpu_temp_unavailable · temperatura CPU n/d (PawnIO/ACL non disponibile).` | PawnIO non installato (scelta legittima), ACL non applicata, oppure device non ha ancora riletto l'ACL dopo l'installazione. | Con consenso: seguire la sezione 3.4 (verifica hash/firma, installazione PawnIO, `install.ps1` senza `-GenerateToken`, poi `pnputil /restart-device "ROOT\PAWNIO\0000"` + `Restart-Service HomeCanvasPcStats` o riavvio PC). `install.ps1 -Verify` deve mostrare `[OK] ACL device PawnIO...`; se manca il device mostra `[WARN]`. Senza PawnIO, `n/d` è il comportamento previsto e le altre metriche funzionano. |
| GPU o CPU % mostrano `n/d` | Sensore/driver non disponibile; CPU usage può essere `null` alla prima lettura dopo avvio/risveglio (baseline); GPU usage può usare il fallback PDH. Su sistemi con più di 64 processori l'host restituisce `cpu_usage_unavailable`. | Attendere il campione successivo; verificare i driver/hardware e `HomeCanvasPcStats.exe --once` sul PC. I valori dipendono da hardware e driver; una metrica `null` non invalida le altre. Non elevare il servizio né modificare ACL per questo. |
| Il widget mostra `Address` mancante/non valido (`Apri le impostazioni del tile e inserisci l'indirizzo HTTPS del PC...` / `Indirizzo non valido...`) | Opzione **Address** vuota o non conforme (HTTP, IP non privato, porta mancante, percorso/query). | Impostare `https://<IP_PC>:8765` (HTTPS, IPv4 privato, porta esplicita, niente `/v1/stats`) e **Save to panel**. |
| `install.ps1` si interrompe con `La rete di ... non e' impostata come Privata` | Profilo di rete Windows `Public`. | Impostare il profilo `Private` (sezione 3.1) e rieseguire `install.ps1`. |
| `install.ps1` non determina l'IP del PC o il certificato non corrisponde | Più indirizzi IPv4 privati attivi o IP cambiato. | Indicare `-ListenAddress <IP_PC>` e/o rieseguire `install.ps1` con il nuovo IP (9.2). |
| `tools/install-panel-ca.sh` rifiuta il file (`contiene una chiave privata`, `non e' una CA`, `scaduta`) | È stato copiato `ca.key`/`server.key` o un certificato non CA; CA scaduta. | Copiare solo `C:\ProgramData\HomeCanvasPcStats\ca.crt` (sezione 6). Se la CA è scaduta, eseguire `-RotateCa` sul PC e ricopiare il nuovo `ca.crt`. Non tentare di forzare il trust store a mano. |
| Upload Custom widget: messaggio rosso `Widgets written in Dart are switched off...` o add-on non installato | Interruttore Dart spento sul pannello. | Attivarlo fisicamente sul pannello (sezione 7.1) e ricaricare/riprovare. L'editor non può attivarlo. |
| Upload fallisce con errore di analisi/compilazione o file rifiutato | File modificato/troncato, nome non valido o build già in corso (`A build is already running.`). | Usare il file integro del pacchetto, nome `dms1e4_pc_stats_custom.dart`, dimensione < 256 KB; attendere la fine della build in corso e ricaricare. Il pannello conserva la build precedente in caso di errore. |
| Add-ons → Third-party libraries: `dms1e4/PFMonitor` mostra `could not be read` | Repository ancora privato in Fase 6: HomeCanvas legge `raw.githubusercontent.com` senza autenticazione. | Comportamento atteso: usare il Custom widget (sezione 7.4). La prova dalla libreria è in #29 dopo pubblicazione e approvazione esplicita. |
| Add-on dalla libreria scaricato ma non presente nell'app | `Widgets written in Dart` spento, oppure tipo `dms1e4_pc_stats` già fornito dal Custom widget installato. | Attivare l'interruttore sul pannello (sezione 7.1) oppure rimuovere il Custom widget da **Custom widgets** e riscaricare/recompilare. |
| Certificato o CA in scadenza | Avviso di scadenza nelle esecuzioni/verifica (server < 30 giorni, CA < 90 giorni). | Eseguire `-RenewCertificate` per il solo server (nessuna azione sul Pi) o `-RotateCa` per CA+server (poi ricopiare `ca.crt` sul Pi con la sezione 6). Verificare con `-Verify`. |
| Il token è visibile nell'editor? | HomeCanvas maschera il campo come password ma salva il valore in chiaro nella propria configurazione; non è una cifratura. | Non fare screenshot delle impostazioni del tile con il token; non condividere il file di configurazione di HomeCanvas; in caso di dubbio eseguire `--rotate-token` e aggiornare il tile (sezione 9.3). |
| `verify-package.ps1` segnala SHA-256 non corrispondente o file aggiunto/mancante | Archivio corrotto o modificato, estrazione incompleta, oppure file estranei copiati nella cartella del pacchetto. | Non installare: estrarre di nuovo l'archivio verificato in una cartella pulita e rieseguire `tools\verify-package.ps1`; se l'archivio non corrisponde al valore fornito dal proprietario, richiederlo di nuovo (sezione 3.3). |
| Il wizard non trova il pacchetto o dice file obbligatori mancanti | Estratto solo l'eseguibile o una cartella incompleta; il wizard va avviato dal pacchetto completo (o con `--root`). | Estrarre l'intero `PFMonitor-0.1.0-private.zip`, verificarlo con `tools\verify-package.ps1` e avviare `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` dalla cartella estratta. |

## 11. Disinstallazione e ripristino

### 11.1 Rimuovere il widget e il tile da HomeCanvas

1. Nell'editor aprire il **Dashboard**, selezionare il tile **PC stats** e **Remove widget** (o eliminare la pagina di prova con **Delete page N**), poi **Save to panel**.
2. Aprire **Custom widgets** (`http://<IP_PI>:8090/widgets`), nella riga `⚙️ dms1e4_pc_stats_custom.dart` fare clic su **Remove** e attendere la ricompilazione/riavvio (alcuni minuti). Se era stato aggiunto l'add-on dalla libreria, nella pagina **Add-ons → Third-party libraries** fare clic su **Stop reading** accanto a `dms1e4/PFMonitor`.
3. Se il token è stato usato, non è necessario rimuoverlo dalla configurazione di HomeCanvas finché il tile non esiste più; rimuovere comunque eventuali copie salvate in chiaro (screenshot, note) secondo le proprie policy.

### 11.2 Rimuovere l'host dal PC Windows

In alternativa dal wizard: **Manutenzione → Disinstalla host (uninstall.ps1)**, con conferma esplicita; la casella `-RemoveData` chiede una seconda conferma irreversibile. Per il percorso manuale, in **PowerShell amministratore** in `C:\PFMonitor`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\uninstall.ps1
```

Rimuove solo il servizio `HomeCanvasPcStats`, la regola firewall `HomeCanvasPcStats HTTPS` e l'eseguibile installato, e **ripristina la security descriptor predefinita del device PawnIO** (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`, accesso completo a SYSTEM e Administrators) rimuovendo l'ACE del service account. **Non disinstalla PawnIO** e non tocca altre regole o servizi. Senza `-RemoveData` i dati in `C:\ProgramData\HomeCanvasPcStats\` (configurazione, certificati/CA, hash del token) restano sul PC.

Per rimuovere anche tutti i dati (operazione irreversibile: il token non è recuperabile e la CA/chiave privata vengono eliminate):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\uninstall.ps1 -RemoveData
```

Output atteso: riga sull'ACL PawnIO (`ripristinata`, `gia' ...`, o `Device PawnIO non rilevato`) e `Servizio e regola firewall rimossi; ACL del device PawnIO ripristinata. Dati lasciati in C:\ProgramData\HomeCanvasPcStats (usare -RemoveData per rimuoverli). PawnIO non e' stato disinstallato.` (oppure la variante con `Servizio, regola firewall e dati rimossi...`). Se PawnIO non serve più, disinstallarlo separatamente dalle impostazioni App di Windows; non è richiesto da questa procedura.

### 11.3 Rimuovere la CA pubblica dal Raspberry Pi

Solo se non si userà più l'host (la CA è pubblica, ma è buona norma non lasciare certificati di fiducia non più necessari). Da PC con OpenSSH, tramite SSH:

```powershell
ssh <UTENTE_PI>@<IP_PI> "sudo rm -f /usr/local/share/ca-certificates/pfmonitor-host-ca.crt && sudo update-ca-certificates --fresh"
ssh <UTENTE_PI>@<IP_PI> "rm -f /tmp/pfmonitor-ca.crt /tmp/install-panel-ca.sh"
ssh <UTENTE_PI>@<IP_PI> 'XDG_RUNTIME_DIR=/run/user/$(id -u) systemctl --user restart homecanvas.service'
```

(Se `sudo` chiede la password e non c'è un terminale interattivo, usare `ssh -t` sul primo comando.) Dopo la rimozione, un `curl` dal Pi verso l'host senza CA fallirebbe con `unable to get local issuer certificate`, come previsto. In alternativa riavviare il pannello da **Settings → System → Restart**.

### 11.4 Ripristinare o reinstallare

- Se si reinstalla senza `-RemoveData`, i file esistenti in `C:\ProgramData\HomeCanvasPcStats\` vengono conservati: CA/certificato validi restano invariati, il token esistente resta richiesto ma non viene ristampato (se non si ricorda, usare `--rotate-token`; per ripartire senza token, eseguire `uninstall.ps1 -RemoveData` e reinstallare senza `-GenerateToken`). Se la CA sul Pi era stata rimossa, ricopiare `ca.crt` con la sezione 6.
- Se si reinstalla dopo `-RemoveData`, viene generata una nuova CA/certificato e, con `-GenerateToken`, un nuovo token: occorre rieseguire `tools/install-panel-ca.sh` sul Pi con il nuovo `ca.crt` e aggiornare **Address**/**Token** nel tile del widget.
- L'installazione è idempotente: due esecuzioni consecutive di `install.ps1` senza `-GenerateToken` conservano byte per byte i file validi (incluso `install.json`) e l'ACL PawnIO viene riapplicata solo se non conforme.

### 11.5 Ripristino da un pacchetto pulito

Se il PC è stato formattato, l'host è stato rimosso accidentalmente o si vuole ripartire da uno stato pulito:

1. Ottenere `PFMonitor-0.1.0-private.zip` dalla fonte privata, verificare il checksum dell'archivio e `tools\verify-package.ps1` dopo l'estrazione in una cartella nuova (sezione 3.3).
2. Se l'host è ancora installato su questo PC, disinstallarlo con il wizard (**Manutenzione → Disinstalla host**) oppure con `host\uninstall.ps1` (con `-RemoveData` solo se si vuole eliminare anche CA, chiavi, configurazione e hash del token; l'operazione è irreversibile, sezione 11.2).
3. Eseguire il wizard dalla cartella del pacchetto nuovo (sezione 2) oppure `host\install.ps1` come amministratore (sezione 5.1). Se si parte da zero o dopo `-RemoveData`, viene generata una nuova CA e, con `-GenerateToken`, un nuovo token: installare il nuovo `ca.crt` pubblico sul Pi (sezione 6) e aggiornare **Address** e **Token** del tile (sezione 7.6).
4. Se si reinstalla senza `-RemoveData` e i dati esistenti sono validi, CA/certificati/token vengono conservati; il riepilogo indica il percorso del `ca.crt` corrente. Se il Pi non ha più la CA pubblica (ad esempio dopo una reinstallazione del sistema del Pi), ricopiare `ca.crt` con la sezione 6; il token esistente non viene ristampato (se perso usare `--rotate-token`, sezione 9.3).
5. Verificare con `host\install.ps1 -Verify -PanelIp <IP_PI>` (sezione 6), con `curl` dal Pi, con il wizard (**Manutenzione → Verifica**) e dal pannello. Riferimenti: [`docs/package.md`](package.md) e [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md).

## 12. Sicurezza e limiti

- **Token:** è una difesa aggiuntiva opzionale. HomeCanvas lo maschera nell'editor ma lo **salva in chiaro** nella propria configurazione sul Pi; non va mai inserito in URL, log, screenshot, issue, chat o repository. Sul PC è conservato solo come hash salato (`token.json`, ACL ristretta); l'installer e `--rotate-token` non lo scrivono in file di riepilogo o log. Dopo una rotazione il token precedente è rifiutato subito, senza riavvio.
- **Dart di terze parti:** HomeCanvas segnala gli add-on delle librerie di terze parti come **Untested** (non verificati) e avvisa che il codice Dart installato gira sul pannello con i privilegi dell'utente del pannello e può leggere le impostazioni e le chiavi del pannello. Aggiungere solo librerie di cui si ha fiducia. Anche il Custom widget è codice Dart e richiede l'interruttore **Widgets written in Dart** attivo sul pannello; caricare solo il file integro del pacchetto e usare l'interruttore solo quando necessario.
- **Niente scorciatoie:** nessun fallback HTTP, nessun bypass della verifica TLS, nessuna regola firewall aperta alla subnet, nessun port forwarding, nessun `LocalSystem` o account amministratore per il servizio. Il servizio gira come account virtuale non amministratore `NT SERVICE\HomeCanvasPcStats`; può chiamare solo `GET /v1/health` e `GET /v1/stats` in TLS 1.2/1.3 sulla LAN.
- **PawnIO:** installazione separata con consenso esplicito e verifica di hash/firma. L'ACL del device `ROOT\PAWNIO\0000` è una deroga limitata al solo device e al solo SID del service account (oltre a SYSTEM/Administrators); nessuna ACE per utenti interattivi/`Users`/`Everyone`/`Authenticated Users`/`INTERACTIVE`. HVCI e blocklist dei driver restano attivi; `uninstall.ps1` ripristina la security descriptor predefinita.
- **Chiavi e certificati:** sul Pi va solo il certificato pubblico `ca.crt`. `ca.key` (chiave privata della CA) e `server.key` restano sul PC con ACL solo SYSTEM/Administrators e non sono leggibili dal servizio; non committarli né condividerli. La chiave privata della CA non viene mai usata dal servizio.
- **Editor HomeCanvas:** la porta `8090` è pensata per la rete locale, non va esposta su Internet. L'accesso richiede un codice mostrato sul pannello; il browser resta connesso un anno. Fare **Sign out everywhere** se si usa un dispositivo condiviso.
- **Wizard Windows (#39):** `PFMonitor.Setup.exe` richiede elevazione UAC ma riusa `host\install.ps1`, `Installer*.ps1`, `InstallerVerify.ps1`, `host\uninstall.ps1` e `tools\install-panel-ca.sh` senza duplicare né allentare le regole di sicurezza. Non scarica nulla e non include PawnIO: l'eventuale `PawnIO_setup.exe` è scelto dall'utente, verificato (hash SHA-256, versione file, firma Authenticode `namazso.eu`) e confermato esplicitamente prima dell'esecuzione; il wizard non modifica HVCI né la blocklist dei driver. Il token resta solo in memoria, mostrato mascherato con pulsante di copia, mai scritto in log/file/riepiloghi; le password SSH/sudo vengono digitate nella finestra OpenSSH e non salvate; lo script temporaneo di aiuto contiene solo percorsi/IP/utente pubblici e viene eliminato; verso il Pi vengono trasferiti solo `ca.crt` pubblico e `tools/install-panel-ca.sh` (mai `ca.key`/`server.key`/`server.crt`). Il download guidato di PawnIO dal repository ufficiale è tracciato come follow-up #43 (solo dopo consenso esplicito e con verifica obbligatoria hash/versione/firma). Il restyling grafico e UX del wizard è tracciato come follow-up #45.
- **Servizio in background:** il servizio non mostra icona nell'area di notifica; lo stato si verifica da Servizi Windows, `Get-Service HomeCanvasPcStats` o wizard (sezione 2.9). Un indicatore tray è tracciato come follow-up #44.
- **Repository e pacchetto:** `dms1e4/PFMonitor` resta privato durante l'implementazione; nessuna release pubblica, cambio di visibilità o PR al catalogo HomeCanvas senza approvazione esplicita dell'utente (#29). Il pacchetto privato `PFMonitor-0.1.0-private.zip` contiene sorgenti, host, wizard, ZIP self-contained dell'host, `VERSION`, `SHA256SUMS.txt`, avvisi/licenze e documentazione, ma **non contiene PawnIO** né segreti (`ca.key`, `server.key`, `server.crt`, `ca.crt`, token, configurazioni). La verifica del checksum è descritta in [`docs/package.md`](package.md): rileva corruzioni/modifiche rispetto al valore di riferimento ma non sostituisce la fiducia nella provenienza. Non esiste aggiornamento automatico.

## 13. Riferimenti

- [`README.md`](../README.md) — stato del progetto, comandi di sviluppo e verifica locali.
- [`docs/package.md`](package.md) — pacchetto privato `PFMonitor-0.1.0-private.zip`: contenuto, creazione, verifica, installazione e ripristino.
- [`docs/fase-6-package-report.md`](fase-6-package-report.md) — evidenze della preparazione e verifica del pacchetto privato (#27).
- [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) — avvisi/licenze di terze parti e riferimenti PawnIO (non incluso nel pacchetto).
- [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md) — validazione end-to-end su PC e Pi reali (#26).
- [`docs/fase-5-wizard-report.md`](fase-5-wizard-report.md) — implementazione, test automatici e verifica manuale del wizard Windows guidato (#39).
- [`docs/api.md`](api.md) — contratto API schema 1, errori e fake host HTTPS.
- [`PIANO_PC_STATS.md`](../PIANO_PC_STATS.md) — decisioni di progetto, fasi e criteri di accettazione.
- [`docs/fase-3-setup-report.md`](fase-3-setup-report.md) — verifica reale di CA, `install.ps1`, `-Verify` e `tools/install-panel-ca.sh`.
- [`docs/fase-3-pawnio-acl-report.md`](fase-3-pawnio-acl-report.md) — verifica reale ACL PawnIO e temperatura CPU.
- [`docs/fase-4-onboarding-report.md`](fase-4-onboarding-report.md) — messaggi del widget e export Custom widget single-file.
- [`docs/fase-4-report.md`](fase-4-report.md) — widget, cache, stati e fake host HTTPS.
