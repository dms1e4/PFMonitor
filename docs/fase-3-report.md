# Report Fase 3 — servizio Windows, API HTTPS e installazione sicura

- **Data:** 19/12/2026
- **Issue:** #20 — `[Fase 3] Implementare servizio Windows, TLS e installazione sicura`
- **PR:** #31 — branch `fase-3/servizio-tls-installer`
- **Stato:** verificato sul PC e sul Raspberry Pi reali; evidenze sanificate (nessun token, password, chiave privata o certificato privato).
- **Ambito:** base di servizio, TLS, token, installer/uninstaller e firewall di #20. La temperatura CPU via ACL PawnIO resta in #22; generazione guidata CA/export, `-Verify` e script Pi restano in #23; il widget resta in #21/#24.

## 1. Esito

**PASS.** Tutti i criteri funzionali di #20 sono stati verificati sul target. Il budget di working set di 40 MB non è stato raggiunto dal servizio definitivo; il 19/12/2026 l'utente ha **approvato esplicitamente il budget rivisto** descritto nella sezione 8.

| Area | Esito |
|---|---|
| Servizio Windows senza GUI, avvio automatico, account virtuale non amministratore | **PASS** |
| ACL minime su installazione, configurazione, token, certificato e chiave | **PASS** |
| Firewall solo TCP/porta/programma/Private/IP esatto del pannello; blocco da altro host LAN | **PASS** |
| HTTPS obbligatorio, TLS 1.2/1.3, nessun listener HTTP | **PASS** |
| CA sconosciuta e SAN/IP errato rifiutati dal client; SAN errato rifiutato anche all'avvio dell'host | **PASS** |
| Soli `GET /v1/health` e `GET /v1/stats`, health senza hostname/dati hardware, `401/404/405` | **PASS** |
| Token opzionale: hash salato, rotazione atomica immediata senza riavvio, stampa unica | **PASS** |
| Nessun token in configurazione, `token.json`, bundle, output di reinstallazione o Event Log | **PASS** |
| Reinstall idempotente e uninstaller idempotente e selettivo | **PASS** |
| PawnIO, relativa Security del device e HVCI/VBS invariati | **PASS** |
| Budget risorse | CPU e idle **PASS**; working set ≤40 MB **non raggiunto**, budget rivisto approvato dall'utente |

Al termine delle verifiche il PC è stato ripulito: servizio, regola firewall, directory di installazione, dati di test e certificati temporanei sono stati rimossi. Lo stato finale del PC è quello precedente all'installazione; l'installazione definitiva resta compito del setup guidato di #23.

## 2. Ambiente e materiale di test

- PC host `SIMONE`, IP privato `192.168.1.213`, rete Ethernet Privata; Pi `raspi-canvas`, IP `192.168.1.221`; stesso ambiente di [`docs/fase-0-report.md`](fase-0-report.md).
- Certificati di test **temporanei** generati con OpenSSL: una CA di test e un certificato server PEM con SAN `IP:192.168.1.213`, EKU `serverAuth`, RSA 2048; un secondo certificato con SAN `IP:192.168.1.222` per i test negativi. Chiavi private temporanee create fuori dal repository e rimosse a fine verifica.
- Token di test generato dall'installer e ruotato con la CLI; mai trascritto in questo report, nei file di evidenza o nel repository.

## 3. Servizio, account e ACL

- Servizio `HomeCanvasPcStats`: stato `Running`, avvio `Auto`, `PathName` `"C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe" --service`.
- Account: `NT SERVICE\HomeCanvasPcStats` (account virtuale). Processo `HomeCanvasPcStats.exe` di proprietà `NT SERVICE\HomeCanvasPcStats`; il service SID `S-1-5-80-2177239043-3911656559-2594163737-2174476129-3088589985` non è membro di `Administrators`; nessun uso di `LocalSystem`, `LocalService` o `NetworkService`.
- DACL del servizio: solo SYSTEM e Administrators (`D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)`). È presente una SACL di audit preesistente per `Everyone`, senza diritti di accesso.
- ACL delle cartelle e dei file (eredità disabilitata, solo ACE esplicite):
  - `C:\Program Files\HomeCanvasPcStats\` e `HomeCanvasPcStats.exe`: SYSTEM/Administrators controllo completo, service SID lettura/esecuzione.
  - `C:\ProgramData\HomeCanvasPcStats\`, `config.json`, `server.crt`, `server.key`, `token.json`: SYSTEM/Administrators controllo completo, service SID lettura/esecuzione; nessuna ACE per `Users`, `Everyone`, `Authenticated Users` o `INTERACTIVE`.
  - `C:\ProgramData\HomeCanvasPcStats\bundle\`: SYSTEM/Administrators controllo completo, service SID `Modify` (solo estrazione single-file); nessun altro accesso.
- `config.json`: `listenAddress` `192.168.1.213`, `port` `8765`, `tokenRequired` `true`. `token.json`: solo `algorithm` `sha256-salted`, `salt` e `hash`; nessun token in chiaro.
- **PawnIO e HVCI:** Security del device `ROOT\PAWNIO\0000` invariata prima/dopo installazione, reinstall, rotazione, disinstallazione e pulizia; HVCI/VBS attivo (`SecurityServicesRunning = 2`).

## 4. Firewall e raggiungibilità

- Una sola regola `HomeCanvasPcStats HTTPS`: `Enabled=True`, `Direction=Inbound`, `Action=Allow`, `Protocol=TCP`, `LocalPort=8765`, `Program=C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe`, `Profile=Private`, `LocalAddress=192.168.1.213`, `RemoteAddress=192.168.1.221`, `EdgeTraversalPolicy=Block`; nessun `Any`, nessun profilo pubblico.
- Dal PC (client TLS con CA di test): endpoint raggiungibile e risposte corrette.
- Dal Pi (`192.168.1.221`): richiesta HTTPS con la CA di test accettata a livello TLS e `401 Unauthorized` atteso senza token; catena e IP verificati (`Verify return code: 0 (ok)`).
- Da un secondo host della stessa LAN (telefono): apertura di `https://192.168.1.213:8765/v1/health` in caricamento fino a timeout, senza avviso di certificato né risposta del servizio → traffico bloccato dal firewall.
- HTTP in chiaro: dal PC e dal Pi nessuna risposta HTTP (connessione chiusa / `Empty reply from server`).

## 5. TLS e API

- TLS 1.2 e TLS 1.3 accettati; il listener è configurato solo per TLS 1.2/1.3 (nessun listener HTTP). CA sconosciuta rifiutata (`unable to get local issuer certificate`); SAN/IP errato rifiutato dal client (`IP address mismatch`).
- Certificato con SAN `192.168.1.222` copiato temporaneamente sul target: il servizio non si avvia; ripristinato il certificato corretto il servizio riparte e le ACL restano ristrette.
- `GET /v1/health` con token: `200`, `Content-Type: application/json; charset=utf-8`, `Cache-Control: no-store`, corpo esatto `{"status":"ok","version":"0.1.0"}`, nessun hostname o dato hardware.
- `GET /v1/stats` con token: `200`, JSON schema 1 valido; campione rilevato: `host=SIMONE`, `cpu.usage` numerico, `cpu.temp=null` con `issues=["cpu_temp_unavailable"]` (comportamento previsto fino a #22), GPU con nome, utilizzo, temperatura e `tempKind=core`.
- Senza token o con token errato su entrambi gli endpoint: `401`, `WWW-Authenticate: Bearer`, corpo `{"error":"unauthorized"}`. Percorso sconosciuto e query string: `404`; `POST`: `405` con `Allow: GET`.
- `--version` e `--once` funzionano; `--once` produce JSON schema 1 senza token; argomento sconosciuto esce con codice `2`.
- Rotazione token: `--rotate-token` (elevato) esce `0`, stampa solo il nuovo token una sola volta; il token precedente viene rifiutato subito (`401`) e il nuovo accettato (`200`) con lo stesso PID del servizio (nessun riavvio). `token.json` resta privo del token in chiaro e mantiene l'ACL ristretta.

## 6. Segreti e log

- Il token compare una sola volta nell'output dell'installazione con `-GenerateToken`; la reinstallazione senza `-GenerateToken` non lo stampa e non lo scrive in alcun file.
- Ricerca dei token di test in `config.json`, `token.json`, contenuto e nomi del bundle, output di reinstallazione ed Event Log: nessuna occorrenza.
- Event Log applicativo: una voce generica in corrispondenza del test di avvio con certificato SAN errato, priva di token, header o chiavi.
- Evidenze e script di verifica sono rimasti fuori dal repository; certificati e chiavi private di test sono stati rimossi da PC e Pi.

## 7. Idempotenza, disinstallazione e pulizia

- **Reinstallazione** (seconda esecuzione di `install.ps1` senza `-GenerateToken` e senza certificati): esce `0`, non stampa token, conserva byte per byte `token.json`, `server.crt`, `server.key`, `config.json`, mantiene token valido, ACL ristrette, servizio `Running` e una sola regola firewall.
- **Disinstallazione** (quattro esecuzioni consecutive):
  1. senza `-RemoveData`: rimuove servizio, regola, eseguibile e directory di installazione; conserva `ProgramData\HomeCanvasPcStats`;
  2. senza `-RemoveData` di nuovo: esce `0`, nessun residuo, dati ancora conservati;
  3. con `-RemoveData`: rimuove anche `ProgramData\HomeCanvasPcStats`;
  4. con `-RemoveData` di nuovo: esce `0`, stato pulito.
- Nessuna regola firewall estranea o servizio estraneo modificato (confronto dei nomi prima/dopo: 613 regole e 295 servizi estranei invariati sul target). PawnIO Security e HVCI invariati anche dopo la pulizia.
- Stato finale verificato: nessun servizio `HomeCanvasPcStats`, nessuna regola `HomeCanvasPcStats HTTPS`, nessuna directory in `Program Files` o `ProgramData`, nessun certificato di test residuo.

## 8. Risorse misurate e budget rivisto

Misure sul servizio reale `HomeCanvasPcStats.exe` (account virtuale, pubblicazione self-contained single-file `win-x64`, ReadyToRun, Workstation GC), con client TLS dal PC:

| Voce | Misurato | Budget rivisto | Esito |
|---|---:|---:|---|
| Working set a riposo (60 s, nessuna richiesta) | media **61,85 MB** (min 61,24, max 62,47); private bytes 17,47 MB | working set ≤ 80 MB; private bytes ≤ 25 MB | **ok** |
| Working set in polling ogni 2 s (60 s, 30 richieste) | media **65,90 MB** (min 62,84, max 69,08); private bytes 19,39 MB | working set ≤ 80 MB; private bytes ≤ 25 MB | **ok** |
| CPU a riposo | 0,000% capacità totale (0,0000 s in 60,30 s) | ≈ 0 | **ok** |
| CPU media in polling | **0,191%** capacità totale (2,2915% di un core; 1,3750 s in 60,00 s) | < 0,5% della capacità totale | **ok** |
| Latenza `/v1/stats` in polling | media 72,1 ms (min 53,4 ms, max 421,4 ms); 30/30 risposte `200` | — | **ok** |

- **Decisione dell'utente (19/12/2026):** il budget originale di working set ≤ 40 MB non è raggiunto dal servizio definitivo; l'utente ha accettato il budget rivisto: **working set ≤ 80 MB, private bytes ≤ 25 MB**, mantenendo CPU media < 0,5% della capacità totale al polling ogni 2 s e CPU ≈ 0 a riposo.
- Il servizio usa un listener HTTPS/1.1 minimale su `SslStream` invece di Kestrel (il probe Fase 0 misurava 77–84 MB di working set e 24–27 MB di private bytes); i private bytes del servizio sono 17–19 MB, mentre il working set include le pagine mappate del runtime self-contained/ReadyToRun e di LHM. Trimming e NativeAOT restano esclusi dal piano per la v1.

## 9. Test automatici e CI

- `host/HomeCanvasPcStats.Tests`: 192 test Core verdi (anche su Ubuntu in CI).
- `host/HomeCanvasPcStats.Host.Tests`: 25 test host Windows verdi (TLS, certificati, API, parser, CLI).
- `host/tests/installer-scripts.tests.ps1`: 8 test PowerShell verdi (config, token, ACL, firewall, scrittura atomica, sintassi e vincoli statici).
- `host/build.ps1`: pubblicazione self-contained single-file `win-x64` verificata; un solo `HomeCanvasPcStats.exe`.
- CI della PR #31: `Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)` (inclusi test installer e publish single-file) e `Widget compatibility (HomeCanvas app-ref)` verdi.

## 10. Follow-up

- **#22:** temperatura CPU con ACL del device PawnIO ristretta al solo service SID; richiede conferma esplicita dell'utente prima di modificare la security descriptor e prima di rimuovere `cpu_temp_unavailable`/`cpu.temp: null`.
- **#23:** generazione guidata di CA locale e certificato server, export del solo certificato pubblico, `tools/install-panel-ca.sh`, riepilogo con comandi `scp`/`ssh`, `-Verify` post-installazione.
- **#21/#24:** widget completo, cache, stati di errore, onboarding e variante Custom widget single-file.
- Il repository resta privato; nessuna release pubblica, modifica di visibilità o PR al catalogo HomeCanvas.
