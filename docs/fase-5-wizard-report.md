# Report Fase 5 — Wizard Windows guidato (#39)

- **Data:** 20/12/2026
- **Issue:** #39 — wizard Windows guidato per installazione host, CA pubblica sul Pi e scelta PawnIO
- **Branch:** `fase-5/wizard-installazione-windows`
- **Stato:** implementazione, test automatici, pubblicazione self-contained, guida e documentazione completati. La prova manuale end-to-end su PC Windows e Raspberry Pi puliti (con e senza PawnIO, con consenso e con rifiuto, CA da installare sul Pi) resta da eseguire come validazione finale #26/#39 e non è stata dichiarata superata in questo report. Nessun segreto è stato trascritto.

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
- `host/build-wizard.ps1`: pubblicazione self-contained single-file `win-x64` del wizard con stampa di versione file e SHA-256.
- Test:
  - `host/PFMonitor.Setup.Core.Tests/`: 64 test su validazione, preflight, parsing output/errori/token, `TokenVault`, comandi install/verify/rinnovo/rotazione/disinstallazione, comandi CA (solo file pubblici, nessuna chiave privata, `ssh -t`), politica PawnIO, riepilogo senza token, locator percorsi, `install.json`, guardia CA.
  - `host/PFMonitor.Setup.Tests/` (`net10.0-windows`): 7 test su probe Windows (snapshot rete, hash/firma Authenticode, porta occupata, ispezione pacchetto) e costruzione del form STA.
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
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1` | **PASS** (invariato) |

Copertura test principale: validazione IP/porta/utente; preflight rete `Private`/`Public`, IP multipli/non rilevati, porta occupata; parsing `[OK]`/`[WARN]`/`[FAIL]`/`ERRORE:` e rumore PowerShell; token estratto una sola volta, assente da righe/log/riepiloghi/`ToString`, copia solo da `TokenVault`; comandi `install.ps1`/`-Verify`/`-RenewCertificate`/`-RotateCa`/`uninstall.ps1`/`--rotate-token`; comandi Pi con soli `ca.crt` + `install-panel-ca.sh`, `ssh -t` e rifiuto di percorsi `ca.key`/`server.key`/script errati; guardia file CA pubblica; verifica PawnIO (hash, versione, firma, firmatario, assenza di download); locator pacchetto e metadati `install.json`; probe Windows (rete, porta occupata, hash/firma Authenticode di file di sistema, ispezione pacchetto); costruzione del form WinForms in thread STA.

## 4. Verifica manuale end-to-end — da completare (#26)

Le prove che richiedono interazione UAC/GUI su PC e Raspberry Pi puliti non sono state eseguite in questa sede e restano il criterio di accettazione manuale della issue #39 e il copione di #26:

1. PC Windows pulito senza PawnIO → wizard, scelta **Continua senza PawnIO**, installazione/verifica host OK, `cpu.temp: n/d` con `cpu_temp_unavailable`, Address/Token copiati, CA pubblica installata sul Pi con OK/riavvio HomeCanvas, verifica finale OK.
2. PC Windows pulito con PawnIO → scelta **Installa PawnIO**, verifica di `PawnIO_setup.exe` 2.2.0 (hash/versione/firma), conferma esplicita, installazione, ACL applicata da `install.ps1`, `cpu.temp` numerico; prova negativa con file/hash/firma errati e con rifiuto della conferma (nessuna installazione).
3. Riavvio device/servizio se `cpu.temp` resta `n/d`; manutenzione: `--rotate-token`, `-RenewCertificate`, `-RotateCa` + ripetizione CA sul Pi, `-Verify`, disinstallazione con e senza `-RemoveData` e ripristino ACL PawnIO predefinita.
4. Raccolta di evidenze sanificate (senza token, password, chiavi private o certificati privati) e aggiornamento esito issue/PR.
