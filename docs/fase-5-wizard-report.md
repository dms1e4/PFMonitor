# Report Fase 5 — Wizard Windows guidato (#39)

- **Data:** 20/12/2026
- **Issue:** #39 — wizard Windows guidato per installazione host, CA pubblica sul Pi e scelta PawnIO
- **Branch:** `fase-5/wizard-installazione-windows`
- **Stato:** implementazione, test automatici, pubblicazione self-contained, guida e documentazione completati; **verifica manuale end-to-end eseguita il 20/12/2026 su PC Windows e Raspberry Pi reali** con installazione pulita, CA sul Pi via OpenSSH, widget Custom, manutenzione e disinstallazione/reinstallazione. Correzione UI emersa dalla prova manuale (testo token non più troncato) inclusa. Unico limite ambientale documentato: il test visivo sul pannello con PawnIO disabilitato/assente richiede un riavvio del PC (device in attesa di riavvio per un'operazione precedente), tracciato per #26; l'host in quello stato è stato verificato con `--once` (`cpu.temp: null`, `cpu_temp_unavailable`). Follow-up #43 (download guidato PawnIO) e #44 (icona tray/stato in background). Nessun segreto è stato trascritto.

## 1. Obiettivo e vincoli mantenuti

Il wizard è il percorso principale per il lato PC: guida prerequisiti, rete/IP privati, porta, utente SSH, scelta PawnIO, installazione/aggiornamento host, CA pubblica sul Pi via OpenSSH, verifica finale, passi HomeCanvas e manutenzione. Riusa gli script già verificati (`host/install.ps1`, `host/InstallerCommon.ps1`, `host/InstallerCertificates.ps1`, `host/InstallerPawnio.ps1`, `host/InstallerVerify.ps1`, `host/uninstall.ps1`, `tools/install-panel-ca.sh`) invocandoli senza copiare la loro logica e senza allentare le garanzie:

- solo HTTPS con verifica TLS; nessun fallback HTTP, bypass TLS o port forwarding;
- firewall ristretto a TCP/porta/programma/profilo Private/IP esatto del Pi; nessuna apertura alla subnet;
- servizio con account virtuale non amministratore `NT SERVICE\HomeCanvasPcStats`; nessun `LocalSystem`;
- ACL PawnIO limitata al solo device `ROOT\PAWNIO\0000` e al SID del service account, con ripristino in disinstallazione; nessuna modifica a HVCI o blocklist driver;
- nessun download o inclusione di PawnIO: l'utente sceglie l'installer ufficiale, il wizard verifica hash SHA-256, versione file e firma Authenticode, chiede conferma esplicita e offre l'alternativa senza PawnIO (`cpu.temp: n/d`/`cpu_temp_unavailable`);
- token mostrato una sola volta mascherato con pulsante di copia, custodito solo in memoria, mai scritto in log/file/riepiloghi; password SSH/sudo digitate nella finestra interattiva OpenSSH e non salvate; verso il Pi solo `ca.crt` pubblico e `tools/install-panel-ca.sh`.

## 2. Modifiche

- `host/PFMonitor.Setup.Core/` (`net10.0`, testabile anche su Linux):
  - `InputValidation.cs`: stesse regole di `install.ps1` per IPv4 privato, porta 1–65535, utente SSH e indirizzi distinti.
  - `NetworkPreflight.cs`: rete non privata con comando `Set-NetConnectionProfile` azionabile, IP privati multipli/non attivi, porta occupata.
  - `OutputParser.cs`: interpretazione di `install.ps1`, `-Verify`, `uninstall.ps1`, `--rotate-token` e output CA; riconoscimento `[OK]`/`[WARN]`/`[FAIL]`/`ERRORE:`; estrazione token una sola volta e sanitizzazione di righe, errori e log; rimozione del rumore PowerShell.
  - `TokenVault.cs`: custodia in memoria del token, mascheramento, copia solo su azione esplicita, nessun `ToString`/file.
  - `PackageLocator.cs` / `SetupPaths`: ricerca della radice del pacchetto da eseguibile/cartella corrente, file obbligatori/opzionali, percorsi standard, parsing di `install.json`, guardia che ammette solo un certificato pubblico PEM (rifiuta `ca.key`, `server.key`, `server.crt`, chiavi private, file multipli).
  - `CommandBuilder.cs`: costruzione degli argomenti di `install.ps1`/`-Verify`/`-RenewCertificate`/`-RotateCa`/`uninstall.ps1`/`--rotate-token`, comandi `pnputil`/`Restart-Service`, comandi `scp`/`ssh` esatti con `ssh -t`, script console ASCII temporaneo per OpenSSH (solo percorsi/IP/utente pubblici, nessun segreto).
  - `PawnIoPolicy.cs` / `SummaryBuilder.cs`: riferimenti ufficiali PawnIO/LibreHardwareMonitor, dati verificati Fase 0 (2.2.0, SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, versione `2.2.0.0`, firma `namazso.eu`), spiegazione non allarmistica, alternativa senza PawnIO, testi HomeCanvas senza token.
- `host/PFMonitor.Setup/` (`net10.0-windows`, WinForms, `PFMonitor.Setup.exe` self-contained single-file, manifest `requireAdministrator`):
  - `WindowsProbe.cs`: rilevamento IP privati/profili di rete, occupazione porta (con distinzione del proprio servizio), stato host/servizio, hash/versione host, lettura firma Authenticode via `Get-AuthenticodeSignature` solo su file scelto dall'utente, esecuzione installer solo dopo verifica e conferma, apertura browser.
  - `ProcessRunner.cs`: esecuzione PowerShell/PnPutil/servizio con output UTF-8 catturato in memoria; finestra console separata per OpenSSH interattivo.
  - `WizardForm.cs`: pagine guidate in italiano — prerequisiti, configurazione con preflight, scelta PawnIO con link ufficiali/verifica/conferma, installazione/verifica host con Address e Token mascherato copiabile, CA pubblica sul Pi con percorso pubblico e comandi fallback + azione OpenSSH, verifica finale/passi HomeCanvas, manutenzione (`-Verify`, `--rotate-token`, `-RenewCertificate`, `-RotateCa`, riavvio device/servizio, `uninstall.ps1` con `-RemoveData` e doppia conferma). Tutto l'output mostrato è sanitizzato con `TokenVault.Redact`.
  - Correzione UI post-prova manuale (20/12/2026): i suggerimenti sul token nelle pagine installazione, verifica finale e manutenzione erano troncati a destra; spostati a tutta larghezza sotto il campo Token con test che misura il testo più lungo (`TextRenderer.MeasureText`) e fallisce se tagliato.
- `host/build-wizard.ps1`: pubblicazione self-contained single-file `win-x64` del wizard con stampa di versione file e SHA-256.
- Test:
  - `host/PFMonitor.Setup.Core.Tests/`: 64 test su validazione, preflight, parsing output/errori/token, `TokenVault`, comandi install/verify/rinnovo/rotazione/disinstallazione, comandi CA (solo file pubblici, nessuna chiave privata, `ssh -t`), politica PawnIO, riepilogo senza token, locator percorsi, `install.json`, guardia CA.
  - `host/PFMonitor.Setup.Tests/` (`net10.0-windows`): 7 test su probe Windows (snapshot rete, hash/firma Authenticode, porta occupata, ispezione pacchetto) e costruzione del form STA, incluso il controllo anti-troncamento dei suggerimenti token dopo la correzione UI.
  - `host/tests/installer-scripts.tests.ps1`: aggiunto controllo di sintassi di `build-wizard.ps1` e test statico del wizard (progetto, manifest UAC, riuso comandi, nessun download/`LocalSystem`/trascrizione, token mai scritto/stampato, nessun artefatto PawnIO nel pacchetto).
- CI `.github/workflows/check.yml`: test Core wizard nel job `core`; test Core su Windows, test probe/form wizard e pubblicazione single-file wizard nel job `host`.
- Documentazione: `docs/install.md` aggiornata con il percorso wizard come principale (sezione 2) e comandi manuali come fallback (sezioni 3–6, 9, 11, 12); `README.md` aggiornato con stato, struttura, comandi di verifica, uso del wizard e sicurezza.

## 3. Verifiche automatiche eseguite localmente (20/12/2026)

| Verifica | Esito |
|---|---|
| `dotnet test host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj -c Release` | **64/64 PASS** |
| `dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release` | **7/7 PASS** |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **19/19 PASS** |
| `dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release` | **PASS** (invariato) |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release` | **PASS** (invariato) |
| `dotnet build host/PFMonitor.Setup/PFMonitor.Setup.csproj -c Release` | **PASS**, 0 avvisi/errori |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1` | **PASS**, un solo `PFMonitor.Setup.exe` self-contained single-file `win-x64`, versione file `0.1.0.0` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1` (dopo correzione UI, 20/12/2026) | **PASS**, SHA-256 locale `c8af86c5a4560ab8aa9db10d4ba8640dc77d9e6dc876dbeb5885ea735660eea3` (artefatto non committato) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1` | **PASS** (invariato) |

Copertura test principale: validazione IP/porta/utente; preflight rete `Private`/`Public`, IP multipli/non rilevati, porta occupata; parsing `[OK]`/`[WARN]`/`[FAIL]`/`ERRORE:` e rumore PowerShell; token estratto una sola volta, assente da righe/log/riepiloghi/`ToString`, copia solo da `TokenVault`; comandi `install.ps1`/`-Verify`/`-RenewCertificate`/`-RotateCa`/`uninstall.ps1`/`--rotate-token`; comandi Pi con soli `ca.crt` + `install-panel-ca.sh`, `ssh -t` e rifiuto di percorsi `ca.key`/`server.key`/script errati; guardia file CA pubblica; verifica PawnIO (hash, versione, firma, firmatario, assenza di download); locator pacchetto e metadati `install.json`; probe Windows (rete, porta occupata, hash/firma Authenticode di file di sistema, ispezione pacchetto); costruzione del form WinForms in thread STA.

## 4. Verifica manuale end-to-end — esito (20/12/2026)

Eseguita sul PC Windows reale (`192.168.1.213`, rete `Private`, utente non amministratore con conferma UAC) e sul Raspberry Pi reale (`192.168.1.221`, HomeCanvas 2.1.1+14, utente SSH `semos`), con il pacchetto locale e il wizard aggiornato (SHA-256 `c8af86c5a4560ab8aa9db10d4ba8640dc77d9e6dc876dbeb5885ea735660eea3`, versione file `0.1.0.0`). Stato di partenza ripulito con `host\uninstall.ps1 -RemoveData` (dati precedenti rimossi, servizio e regola firewall assenti, ACL PawnIO ripristinata alla security descriptor predefinita, device PawnIO già installato e presente). Evidenze solo sanificate: nessun token, password, chiave privata o certificato privato trascritto.

### 4.1 Percorso principale con PawnIO/ACL

- **Installazione pulita:** wizard con prerequisiti `OK`, configurazione `192.168.1.221` / `192.168.1.213` / `semos` / `8765`, scelta **Continua senza PawnIO** (device già presente: nessuna installazione PawnIO dal wizard), `install.ps1 ... -GenerateToken` con nuovo token mostrato solo nel campo mascherato e nel log sanitizzato come `Token: [TOKEN_MASCHERATO: mostrato una sola volta nel campo Token, non salvato]`. Verifica post-installazione:
  - `[OK] Servizio Windows 'HomeCanvasPcStats' in esecuzione con account NT SERVICE\HomeCanvasPcStats.`
  - `[OK] Regola firewall 'HomeCanvasPcStats HTTPS' ristretta a TCP/8765, profilo Private, 192.168.1.213, IP pannello 192.168.1.221.`
  - `[OK] ACL device PawnIO ristretta a SYSTEM, Administrators e account del servizio S-1-5-80-2177239043-3911656559-2594163737-2174476129-3088589985.`
  - `[OK] Certificati locali validi per 192.168.1.213; CA pubblica in C:\ProgramData\HomeCanvasPcStats\ca.crt.`
  - `[OK] GET /v1/health su https://192.168.1.213:8765 con verifica TLS e CA: HTTP 200, token accettato, versione 0.1.0.`
  - Address mostrato: `https://192.168.1.213:8765`.
- **Correzione utente SSH:** primo tentativo con utente SSH rimasto al default `pi`; individuato dal log (`-PanelUser pi`), corretto in `semos` dalla pagina Configurazione senza rigenerare il token. La reinstallazione ha conservato CA/certificati/token, non ha ristampato il token e ha verificato `OK` con `HTTP 401 atteso senza token, autenticazione Bearer attiva`. Con `semos` i comandi `scp`/`ssh` generati sono corretti.
- **CA pubblica sul Pi:** azione **Installa CA sul Pi (OpenSSH)...** completata con codice 0; nella finestra `OK: certificato pubblico CA installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store aggiornato e catena verificata con openssl verify.` e `HomeCanvas riavviato: homecanvas.service attivo.`.
- **Widget Custom:** installato `exports/dms1e4_pc_stats_custom.dart` da browser, aggiunto il tile **PC stats**, impostati Address `https://192.168.1.213:8765` e Token copiato dal wizard (mai trascritto), **Save to panel**. Sul pannello CPU %, GPU %, temperatura GPU e temperatura CPU sono numerici e coerenti.
- **Controlli indipendenti:** porta `8765` in ascolto solo su `192.168.1.213`; HTTP in chiaro non risponde; HTTPS senza CA fidata rifiutato da `curl` (exit 60). La verifica completa è ripetuta dal wizard (`-Verify`) con esito `OK`.

### 4.2 Scelta PawnIO e prova negativa

- **Continua senza PawnIO** selezionato e portato a termine sia in installazione pulita sia in reinstallazione; con device presente l'ACL viene applicata da `install.ps1` e `cpu.temp` è numerico.
- **Verifica negativa artefatto PawnIO:** scelto un eseguibile volutamente errato (`HomeCanvasPcStats.exe`) in **Scelta PawnIO** → **Verifica artefatto**: il wizard segnala hash/versione/firma non corrispondenti, lascia disabilitato **Installa PawnIO (con conferma)...** e non esegue il file.
- **Percorso senza PawnIO accessibile:** eseguito `HomeCanvasPcStats.exe --once` con l'utente normale (senza ACL del device) → `cpu.usage` numerico, `gpu.usage`/`gpu.temp` numerici, `cpu.temp: null`, `issues: ["cpu_temp_unavailable"]`. Il widget mostra `n/d` con nota `cpu_temp_unavailable` ed è coperto dai test Flutter dedicati.

### 4.3 Manutenzione, disinstallazione e reinstallazione

- **Verifica (-Verify):** `OK` su servizio, firewall, ACL PawnIO, certificati/CA e health (`HTTP 401 atteso` senza token disponibile nella sessione).
- **Ruota token (--rotate-token):** nuovo token solo in memoria/mascherato con copia; aggiornato il tile in HomeCanvas e il widget torna a mostrare i valori (token precedente invalidato).
- **Rinnova certificato server:** certificato rinnovato con la stessa CA, nessuna azione sul Pi; breve timeout sul pannello durante il riavvio del servizio, poi valori di nuovo corretti; verifica `OK`.
- **Ruota CA e certificato (-RotateCa):** nuova CA/certificato; wizard propone la pagina CA, nuova installazione di `ca.crt` sul Pi con OpenSSH (codice 0). Prima del nuovo `ca.crt` il pannello non si fida del nuovo TLS (atteso); dopo l'installazione e il riavvio di HomeCanvas il widget torna a mostrare i valori. Verifica `OK`.
- **Riavvia device PawnIO e servizio:** su questo PC `pnputil /restart-device "ROOT\PAWNIO\0000"` risponde che il device è in attesa di riavvio del sistema per un'operazione precedente e che il comando non è supportato in questo stato; il wizard non esegue `Restart-Service`, mostra il messaggio azionabile (riavviare il PC oppure eseguire i comandi da PowerShell amministratore) e il widget resta funzionante con temperatura CPU numerica. Il percorso di successo di `pnputil /restart-device` + `Restart-Service` era già verificato sul target in #22 (`docs/fase-3-pawnio-acl-report.md`); su questo PC serve un riavvio del sistema per completare l'operazione pendente.
- **Disinstallazione senza `-RemoveData`:** rimossi servizio e regola firewall, ACL PawnIO ripristinata alla security descriptor predefinita, dati lasciati in `C:\ProgramData\HomeCanvasPcStats`, PawnIO non disinstallato; il widget va in timeout (atteso). Riaprendo il wizard, i campi risultano precompilati e **Genera un nuovo token** è deselezionato: la reinstallazione conserva CA/certificati/token esistenti, riapplica l'ACL PawnIO, non stampa alcun token e verifica `OK`; il widget torna a funzionare senza modificare Address/Token.
- **Disinstallazione con `-RemoveData`:** doppia conferma (inclusa conferma definitiva irreversibile); rimossi servizio, regola firewall e dati, ACL PawnIO ripristinata, PawnIO non disinstallato.
- **Installazione finale da stato pulito con wizard aggiornato:** nuova CA e nuovo token, health `HTTP 200` con token accettato, CA pubblica reinstallata sul Pi con OpenSSH (codice 0), `-Verify` finale `OK`, tile aggiornato con il nuovo Token e valori numerici ripristinati.

### 4.4 Limite documentato e follow-up

- **Test visivo senza PawnIO sul pannello:** non eseguito in questa sessione perché Windows segnala il device PawnIO in attesa di riavvio per un'operazione precedente (`Disable-PnpDevice` → errore generico; `pnputil /disable-device "ROOT\PAWNIO\0000"` → exit 50, device in attesa di riavvio). Il device è rimasto `Avviato/OK` e il widget funzionante. Su decisione dell'utente (20/12/2026) #39 si chiude con questo limite documentato; la verifica visiva sul pannello con PawnIO disabilitato/assente, il riavvio del PC e il percorso di successo di **Riavvia device PawnIO e servizio** restano tracciati per #26. Il comportamento lato host (`cpu.temp: null` + `cpu_temp_unavailable`) e i test del widget (`n/d`) sono già verificati.
- **Difetto UI corretto:** il suggerimento accanto al Token era troncato a destra; corretto e verificato visivamente dall'utente ("ora è completo") dopo la ricompilazione.
- **Follow-up aperti:** #43 download guidato di PawnIO dal repository ufficiale solo dopo consenso esplicito e con verifica obbligatoria hash/versione/firma; #44 indicatore dello stato del servizio in background/icona tray di Windows. Stato attuale documentato in `docs/install.md` (sezione 2.9): il servizio non mostra icona nell'area di notifica e lo stato si verifica da Servizi Windows, `Get-Service HomeCanvasPcStats` o wizard Manutenzione → Verifica.

Nessun token, password SSH/sudo, chiave privata o certificato privato è stato trascritto in questo report, nei log, nella PR o nella issue.
