# Report setup guidato host/CA e verifica — issue #23

- **Data:** 19/12/2026
- **Issue:** #23 — setup guidato host/CA, script Pi e verifica post-installazione
- **Branch:** `fase-3/setup-guidato-host-ca`
- **PR:** #32 — check CI verdi (Safety and tools, Core tests Ubuntu, Host build and tests Windows, Widget compatibility)
- **Stato:** **completata e verificata sul PC Windows e sul Raspberry Pi reali** (19/12/2026, output sanitizzati senza token, chiavi private o certificati privati). Test automatici, harness TLS locale e check CI verdi.

## 1. Modifiche

- `host/InstallerCertificates.ps1`: generazione CA locale (RSA 3072, SHA-256, 3650 giorni) e certificato server (RSA 2048, SAN `IP:<IP ascolto>`, EKU `serverAuth`, 397 giorni); validazione PEM/DER, chiave/certificato, firma, SAN, scadenze; piano idempotente (`created`, `kept`, `renewed-server`, `rotated-ca`) con rinnovo automatico del server entro 30 giorni/cambio IP e rotazione CA entro 90 giorni o su `-RotateCa`; export del solo `ca.crt` pubblico (predefinito `%ProgramData%\HomeCanvasPcStats\ca.crt`, personalizzabile con `-ExportCaTo`) con divieto di sovrascrivere `ca.key`/`server.key`/config/token; riepilogo finale con URL, scadenze, percorso CA, comandi esatti `scp`/`ssh`, nota DHCP/IP firewall, comandi di aggiornamento regola, rinnovo, rotazione e verifica, senza mai accettare o stampare il token.
- `host/InstallerCommon.ps1`: ACL con opzione `-ExcludeService` (chiave CA accessibile solo a SYSTEM/Administrators), scrittura atomica con ACL applicata al file temporaneo prima della sostituzione, funzioni comuni caricate anche dai test.
- `host/InstallerVerify.ps1`: verifica servizio Windows/account/percorso, regola firewall esatta (TCP/porta/programma/Private/IP PC/IP esatto pannello), validità certificati/CA e corrispondenza `ca.crt` esportato, `GET /v1/health` via HTTPS con verifica TLS ancorata alla CA locale e al certificato server installato (nessun callback permissivo), gestione token (`200` con token disponibile, `401` con `WWW-Authenticate: Bearer` se il token non è disponibile, rifiuto token errato) e messaggi azionabili senza segreti.
- `host/install.ps1`: modalità gestita predefinita (CA/server automatici), `-ExportCaTo`, `-RenewCertificate`, `-RotateCa`, `-PanelUser`, riepilogo finale, verifica automatica post-installazione e modalità `-Verify`; conservata la modalità avanzata con certificato esterno. Nessun download/installazione PawnIO, nessuna modifica all'ACL del device o a HVCI. Token stampato una sola volta e assente da file, metadati e riepilogo.
- `tools/install-panel-ca.sh`: script Pi idempotente; rifiuta file con chiavi private o certificati non CA/scaduti, installa solo il certificato pubblico in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` (root:root 0644, sostituzione atomica), esegue `update-ca-certificates`, verifica con `openssl verify` contro il bundle di sistema, riavvia `homecanvas.service` utente se presente e stampa esito chiaro.
- `tools/test_install_panel_ca.sh`: test Linux (CI) che verifica rifiuto di chiave privata/non CA, installazione, fiducia nel bundle di sistema, idempotenza, assenza di file duplicati/temporanei/chiavi private e ripristino del trust store.
- `.github/workflows/check.yml`: aggiunto il passo `The panel CA installer is idempotent and safe` nel job `safety`.
- `host/tests/installer-scripts.tests.ps1`: test automatici estesi a 16 casi (inclusi metadati idempotenti tra creazione e reinstallazione).
- `.gitattributes`: `*.sh text eol=lf` per evitare che un checkout Windows converta gli script Pi in CRLF; emerso durante la prova reale (`env: 'bash\r'`).
- Correzioni emerse dalla verifica reale: scadenze in `install.json` normalizzate al secondo (reinstallazione byte per byte idempotente, prima cambiava solo la formattazione dei millisecondi) e parsing delle componenti RSA con byte iniziale zero correttamente riallineato prima di `ImportParameters`.
- `README.md`: documentati setup guidato, comandi Pi, `-Verify`, rinnovo/rotazione, export CA, ACL e nota DHCP/IP firewall.

## 2. Verifiche automatiche eseguite localmente (19/12/2026)

| Verifica | Esito |
|---|---|
| `host/tests/installer-scripts.tests.ps1` (Windows PowerShell 5.1) | **16/16 PASS** |
| Roundtrip 120 chiavi RSA 1024 con componente a byte iniziale zero (verifica mirata parser/ImportParameters) | **PASS** |
| `dotnet test host/HomeCanvasPcStats.Tests/...` (Core) | **192/192 PASS** |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/...` (Windows) | **25/25 PASS** |
| `host/build.ps1` pubblicazione self-contained single-file `win-x64` | **PASS**, un solo `HomeCanvasPcStats.exe` |
| `bash -n tools/install-panel-ca.sh` e `tools/test_install_panel_ca.sh` | **PASS** |
| `tools/test_install_panel_ca.sh` su Ubuntu (CI PR #32, job `Safety and tools`) | **PASS** |
| CI PR #32: `Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility` | **PASS** (il job `Publish the catalogue` e' saltato come previsto sulle PR) |

Copertura dei test PowerShell: generazione/validazione CA e certificato server con SAN IP, rifiuto SAN/chiave errati, export solo pubblico e blocco sovrascrittura `ca.key`, idempotenza byte per byte, rinnovo server senza cambiare CA, rotazione CA, cambio IP/SAN, scadenze automatiche, CA/server corrotti, ACL `-ExcludeService`, contenuto minimo del riepilogo (URL, CA, `scp`/`ssh`, DHCP, rinnovo/rotazione/`-Verify`) e assenza del token da file, metadati, riepilogo e output di verifica, flusso di verifica con esiti e messaggi azionabili.

Verifiche manuali locali aggiuntive (materiale temporaneo fuori dal repository e rimosso):
- Certificati generati dalle funzioni: `openssl verify -CAfile ca.crt server.crt` → `OK`; chiavi PKCS#8 valide; chiave pubblica del server corrispondente; SAN `IP:192.168.1.213`; CA `CA:TRUE`/`keyCertSign`; server `CA:FALSE`/`serverAuth`.
- Harness HTTPS temporaneo su `192.168.1.213` con CA/certificato di test: `Invoke-HostHealthRequest` ha superato i casi `200` senza token, `401` atteso con token richiesto e non disponibile, `200` con token valido e ha rifiutato token errato, certificato del listener diverso da `server.crt`, SAN IP errato e porta chiusa; nessun token è comparso in output o messaggi. Le chiavi temporanee sono state rimosse.

## 3. Verifica manuale sul PC/Pi reale — PASS (19/12/2026)

Ambiente: PC `SIMONE` (`192.168.1.213`, rete Ethernet privata, IP prenotato via DHCP), Pi `raspi-canvas` (`192.168.1.221`, utente SSH `semos`), PowerShell amministratore sul PC. Output sanitizzati: il valore del token non e' stato trascritto in questo report ne' nei file del repository.

### 3.1 Installazione iniziale (PC)

Comando: `.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -PanelUser semos -GenerateToken`.

- Generati CA locale e certificato server con SAN `IP:192.168.1.213`; scadenze iniziali CA `2036-12-16 13:49 UTC`, server `2028-01-20 13:49 UTC`.
- Token mostrato una sola volta (valore censurato).
- Verifica post-installazione `OK`: servizio `HomeCanvasPcStats` in esecuzione con `NT SERVICE\HomeCanvasPcStats`; regola firewall `HomeCanvasPcStats HTTPS` ristretta a TCP/8765, profilo Private, `192.168.1.213`, IP pannello `192.168.1.221`; certificati/CA validi; `GET /v1/health` via HTTPS con verifica TLS e CA `HTTP 200, token accettato, versione 0.1.0`.
- Riepilogo stampato con URL `https://192.168.1.213:8765/v1/stats`, `C:\ProgramData\HomeCanvasPcStats\ca.crt`, comandi `scp`/`ssh` esatti, nota prenotazione DHCP per l'IP del pannello, comandi di aggiornamento regola, rinnovo server, rotazione CA e `-Verify`; nessun token nel riepilogo.
- ACL verificate: `ca.key` solo `NT AUTHORITY\SYSTEM` e `BUILTIN\Administrators` (FullControl), **senza** service SID; `ca.crt`, `server.crt`, `server.key`, `token.json`, `config.json`, `install.json` con SYSTEM/Administrators FullControl e `NT SERVICE\HomeCanvasPcStats` ReadAndExecute.
- Contenuti verificati: `config.json` = `listenAddress=192.168.1.213`, `port=8765`, `tokenRequired=true`; `token.json` solo campi `algorithm`, `salt`, `hash`; `ca.crt` pubblico senza `PRIVATE KEY`; `install.json` con metadati non segreti e scadenze.

### 3.2 Reinstallazione idempotente e `-Verify`

- Reinstallazione senza `-GenerateToken`: CA e certificato conservati, **nessun token stampato**, verifica `OK` con `HTTP 401 atteso senza token` (il token in chiaro non e' memorizzato sul PC). La prima prova ha evidenziato che cambiava solo la formattazione dei millisecondi in `install.json`: corretto nel codice (scadenze normalizzate al secondo) e riprovato; dopo l'allineamento, due reinstallazioni consecutive hanno dato `File cambiati dopo reinstallazione: nessuno` su tutti i file (`ca.crt`, `ca.key`, `server.crt`, `server.key`, `config.json`, `token.json`, `install.json`).
- `-Verify -PanelIp 192.168.1.221`: tutti i controlli `[OK]`, uscita `0` (`HTTP 401 atteso senza token`).
- `-Verify -PanelIp 192.168.1.222` (IP pannello errato): uscita `1` con `[FAIL] Regola firewall ... IP del pannello atteso 192.168.1.222, trovato 192.168.1.221` e comando di ricreazione; gli altri controlli restano `[OK]`.
- Servizio fermato (`Stop-Service HomeCanvasPcStats`): `-Verify` esce `1` con `[FAIL] Servizio ... non in esecuzione` e listener non raggiungibile; riavviato il servizio, `-Verify` esce `0` con tutti `[OK]`.

### 3.3 Installazione CA sul Pi

- Prima dell'installazione, `curl` dal Pi verso `https://192.168.1.213:8765/v1/health`: rifiuto TLS `unable to get local issuer certificate` (CA non ancora attendibile).
- Primo tentativo di esecuzione dello script fallito per fine riga CRLF sullo script copiato da Windows (`env: 'bash\r'`); nessuna modifica al trust store. Corretto il repository con `.gitattributes` (`*.sh text eol=lf`) e ricopiato lo script LF.
- Prima esecuzione di `tools/install-panel-ca.sh /tmp/pfmonitor-ca.crt`: cert pubblico installato in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` (`root:root 0644`, 1448 byte), `update-ca-certificates` `1 added, 0 removed`, `openssl verify` contro il bundle di sistema `OK`, `HomeCanvas riavviato: homecanvas.service attivo.`, esito finale `OK`.
- Seconda esecuzione: `0 added, 0 removed`, `openssl verify` `OK`, HomeCanvas riavviato/attivo, esito `OK` (idempotente, nessun duplicato).
- Verifiche dal Pi: file presente `root root 1448`, `openssl verify -CAfile /etc/ssl/certs/ca-certificates.crt ...` `OK`, `systemctl --user is-active homecanvas.service` `active`; `curl https://192.168.1.213:8765/v1/health` senza token `HTTP=401` (TLS accettato con la CA di sistema). Nessuna chiave privata trasferita o salvata sul Pi.

### 3.4 Rinnovo certificato server (`-RenewCertificate`)

- Hash prima/dopo: `ca.crt` invariato (`True`), `ca.key` invariata (`True`), `server.crt` rinnovato (`True`), `server.key` rinnovata (`True`).
- Output: `Certificato server rinnovato con la CA locale esistente ...; nessuna azione richiesta sul Pi.`, scadenza server `2028-01-20 13:59 UTC`, verifica post-installazione `OK` (`HTTP 401 atteso senza token`), nota di riepilogo `Certificato server rinnovato con la stessa CA: nessuna modifica necessaria sul Pi.`, nessuna riga `Token:`.
- Dal Pi con la stessa CA: `curl .../v1/health` continua a rispondere `HTTP=401` senza azioni sul trust store.

### 3.5 Rotazione CA (`-RotateCa`)

- Hash prima/dopo: `ca.crt`, `ca.key`, `server.crt`, `server.key` tutti cambiati (`True`); nuove scadenze CA `2036-12-16 14:00 UTC`, server `2028-01-20 14:00 UTC`; verifica post-installazione PC `OK` (`HTTP 401 atteso senza token`), nota `CA locale nuova o ruotata` nel riepilogo.
- Dal Pi con la vecchia CA: `curl .../v1/health` rifiutato a livello TLS (`curl: (35) TLS connect error ...`, `HTTP=000`, nessuna risposta applicativa).
- Copiato il nuovo `ca.crt` sul Pi ed eseguito `install-panel-ca.sh`: cert sostituito in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt`, `update-ca-certificates` `0 added, 0 removed` (bundle rigenerato sul file locale sostituito), `openssl verify` `OK`, `HomeCanvas riavviato: homecanvas.service attivo.`, esito `OK`.
- Dal Pi: `curl .../v1/health` di nuovo `HTTP=401`; sul PC `-Verify -PanelIp 192.168.1.221` uscita `0` con `OK`.

### 3.6 Integrità e assenza di segreti

- `Win32_DeviceGuard`: `VirtualizationBasedSecurityStatus = 2`, `SecurityServicesRunning = {2}` (HVCI/VBS attivi).
- Security descriptor del device `ROOT\PAWNIO\0000`: valore letto dopo le prove coerente con la security descriptor predefinita documentata in Fase 0; nessuna modifica eseguita da installer o script.
- Event Log Application, provider `HomeCanvasPcStats`: nessuna voce di errore.
- Nessun token stampato da reinstallazioni, rinnovo, rotazione o `-Verify`; nessun token in `config.json`, `install.json`, `token.json`, riepilogo o evidenze.
- Stato finale lasciato installato e funzionante (servizio `Running`, HomeCanvas `active`, CA corrente sul Pi) per le verifiche successive; per la rimozione usare `uninstall.ps1 -RemoveData` e rimuovere la CA dal Pi come in `docs/fase-3-report.md`.

Nessuna modifica a PawnIO, alla security descriptor del device o a HVCI è stata eseguita.
