# Report setup guidato host/CA e verifica — issue #23

- **Data:** 19/12/2026
- **Issue:** #23 — setup guidato host/CA, script Pi e verifica post-installazione
- **Branch:** `fase-3/setup-guidato-host-ca`
- **PR:** #32 — check CI verdi (Safety and tools, Core tests Ubuntu, Host build and tests Windows, Widget compatibility)
- **Stato:** implementazione, verifiche automatiche/locali e check CI completati con esito positivo; **verifica manuale sul PC/Pi reale ancora da eseguire** (la sessione di sviluppo non era elevata e non aveva accesso SSH al Pi). Evidenze sanificate: nessun token, chiave privata o certificato privato.

## 1. Modifiche

- `host/InstallerCertificates.ps1`: generazione CA locale (RSA 3072, SHA-256, 3650 giorni) e certificato server (RSA 2048, SAN `IP:<IP ascolto>`, EKU `serverAuth`, 397 giorni); validazione PEM/DER, chiave/certificato, firma, SAN, scadenze; piano idempotente (`created`, `kept`, `renewed-server`, `rotated-ca`) con rinnovo automatico del server entro 30 giorni/cambio IP e rotazione CA entro 90 giorni o su `-RotateCa`; export del solo `ca.crt` pubblico (predefinito `%ProgramData%\HomeCanvasPcStats\ca.crt`, personalizzabile con `-ExportCaTo`) con divieto di sovrascrivere `ca.key`/`server.key`/config/token; riepilogo finale con URL, scadenze, percorso CA, comandi esatti `scp`/`ssh`, nota DHCP/IP firewall, comandi di aggiornamento regola, rinnovo, rotazione e verifica, senza mai accettare o stampare il token.
- `host/InstallerCommon.ps1`: ACL con opzione `-ExcludeService` (chiave CA accessibile solo a SYSTEM/Administrators), scrittura atomica con ACL applicata al file temporaneo prima della sostituzione, funzioni comuni caricate anche dai test.
- `host/InstallerVerify.ps1`: verifica servizio Windows/account/percorso, regola firewall esatta (TCP/porta/programma/Private/IP PC/IP esatto pannello), validità certificati/CA e corrispondenza `ca.crt` esportato, `GET /v1/health` via HTTPS con verifica TLS ancorata alla CA locale e al certificato server installato (nessun callback permissivo), gestione token (`200` con token disponibile, `401` con `WWW-Authenticate: Bearer` se il token non è disponibile, rifiuto token errato) e messaggi azionabili senza segreti.
- `host/install.ps1`: modalità gestita predefinita (CA/server automatici), `-ExportCaTo`, `-RenewCertificate`, `-RotateCa`, `-PanelUser`, riepilogo finale, verifica automatica post-installazione e modalità `-Verify`; conservata la modalità avanzata con certificato esterno. Nessun download/installazione PawnIO, nessuna modifica all'ACL del device o a HVCI. Token stampato una sola volta e assente da file, metadati e riepilogo.
- `tools/install-panel-ca.sh`: script Pi idempotente; rifiuta file con chiavi private o certificati non CA/scaduti, installa solo il certificato pubblico in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` (root:root 0644, sostituzione atomica), esegue `update-ca-certificates`, verifica con `openssl verify` contro il bundle di sistema, riavvia `homecanvas.service` utente se presente e stampa esito chiaro.
- `tools/test_install_panel_ca.sh`: test Linux (CI) che verifica rifiuto di chiave privata/non CA, installazione, fiducia nel bundle di sistema, idempotenza, assenza di file duplicati/temporanei/chiavi private e ripristino del trust store.
- `.github/workflows/check.yml`: aggiunto il passo `The panel CA installer is idempotent and safe` nel job `safety`.
- `host/tests/installer-scripts.tests.ps1`: test automatici estesi a 15 casi.
- `README.md`: documentati setup guidato, comandi Pi, `-Verify`, rinnovo/rotazione, export CA, ACL e nota DHCP/IP firewall.

## 2. Verifiche automatiche eseguite localmente (19/12/2026)

| Verifica | Esito |
|---|---|
| `host/tests/installer-scripts.tests.ps1` (Windows PowerShell 5.1) | **15/15 PASS** |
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

## 3. Verifica manuale sul PC/Pi reale (da completare)

Non eseguita in questa sessione perché il processo non era elevato (UAC attivo) e non era disponibile una chiave SSH per il Pi. Procedura da registrare con output sanitizzati:

1. Sul PC Windows, PowerShell amministratore, dalla radice del repository dopo `host\build.ps1`:
   ```powershell
   .\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -PanelUser pi -GenerateToken
   ```
   Verificare: riepilogo con URL `https://192.168.1.213:8765/v1/stats`, percorso `C:\ProgramData\HomeCanvasPcStats\ca.crt`, comandi `scp`/`ssh`, nota DHCP; verifica post-installazione `OK` (servizio, firewall, certificati, `/v1/health` 200 con token); token mostrato una sola volta e assente da `config.json`, `install.json`, riepilogo, Event Log e file di test; `ca.key` non leggibile dal service SID; ACL `ca.key` solo SYSTEM/Administrators; PawnIO/HVCI invariati.
2. Rieseguire lo stesso comando senza `-GenerateToken`: certificati e `ca.crt` invariati byte per byte, token precedente ancora valido, verifica `OK` con `401` atteso senza token; una sola regola firewall.
3. Copiare `ca.crt` e `tools/install-panel-ca.sh` sul Pi con i comandi `scp`/`ssh` del riepilogo ed eseguire lo script due volte: `PFMonitor` CA presente in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt`, `openssl verify` `OK`, `homecanvas.service` riavviato/attivo, seconda esecuzione idempotente; nessuna chiave privata sul Pi.
4. Provare `install.ps1 -Verify -PanelIp 192.168.1.221`, il rifiuto con `-PanelIp` errato, `-RenewCertificate` (CA invariata, riavvio servizio) e `-RotateCa` (nuova CA, nuovo `ca.crt` da reinstallare sul Pi); ripulire con `uninstall.ps1 -RemoveData` e ripristinare il trust store del Pi come in `docs/fase-3-report.md`.
5. La CI della PR #32 e' verde (incluso il test Linux dello script Pi nel job `safety`); allegare alla PR le evidenze sanificate della verifica manuale prima del merge e del `Closes #23`.

Nessuna modifica a PawnIO, alla security descriptor del device o a HVCI è stata eseguita.
