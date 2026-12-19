# Report Fase 3 — ACL PawnIO e temperatura CPU (#22)

- **Data:** 19/12/2026
- **Issue:** #22 — `[Fase 3][Follow-up Fase 0] Abilitare la temperatura CPU con ACL PawnIO ristretta all'account del servizio`
- **Branch:** `fase-3/pawnio-acl-temp-cpu`
- **PR:** #35 — check CI verdi (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility`)
- **Stato:** implementazione, test automatici e verifica sul PC target completati; nessuna modifica a HVCI, driver o installazione di PawnIO.

## 1. Modifiche

- `host/InstallerPawnio.ps1`: nuova gestione PowerShell 5.1 dell'ACL del device `ROOT\PAWNIO\0000` (`HKLM\SYSTEM\CurrentControlSet\Enum\ROOT\PAWNIO\0000`, valore `Security` `REG_BINARY`):
  - SDDL minimale `D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;<SID-service-account>)` con il solo SID del service account virtuale aggiunto a SYSTEM e Administrators; nessuna ACE per `Users`, `Everyone`, `Authenticated Users` o `INTERACTIVE`.
  - conversione SDDL → security descriptor binario tramite `ConvertStringSecurityDescriptorToSecurityDescriptorW` e conversione inversa con `RawSecurityDescriptor` per la verifica.
  - `Set-PawnIoAcl`: applicazione idempotente (se già conforme non riscrive), verifica di lettura dopo la scrittura, stato `device-missing` se il device non è presente.
  - `Restore-PawnIoAcl`: ripristino idempotente della security descriptor predefinita `D:P(A;;GA;;;SY)(A;;GA;;;BA)`.
  - `Get-PawnIoAclCheck`: esito `ok`, `warning` (device PawnIO assente: `cpu.temp` resta `n/d`) o `failed` (ACL non conforme/assente, con messaggio azionabile).
- `host/InstallerCommon.ps1`: carica `InstallerPawnio.ps1` condiviso da installer, uninstaller e test.
- `host/install.ps1`: dopo la configurazione e la verifica dell'account virtuale del servizio applica `Set-PawnIoAcl -ServiceSid $serviceSid` e stampa l'esito (ACL aggiornata, già configurata, oppure device assente senza bloccare l'installazione). Non scarica e non installa PawnIO.
- `host/uninstall.ps1`: dopo l'eventuale arresto del servizio e prima della rimozione ripristina l'ACL predefinita del device PawnIO (`Restore-PawnIoAcl`); non disinstalla PawnIO, non tocca altre regole o servizi.
- `host/InstallerVerify.ps1`: `-Verify` (e la verifica automatica post-installazione) controlla l'ACL PawnIO: `[OK]` conforme, `[WARN]` device assente, `[FAIL]` ACL non conforme con comando per correggere.
- `host/tests/installer-scripts.tests.ps1`: test SDDL/security descriptor binario, rifiuto dei SID vietati (`Users`, `Everyone`, `Authenticated Users`, `INTERACTIVE`), roundtrip, applicazione idempotente e ripristino su chiave temporanea, service account virtuale non amministratore, verifica `[OK]`/`[WARN]`/`[FAIL]`.
- `README.md`, `docs/api.md`, `PIANO_PC_STATS.md`, `AGENTS.md`: comportamento corrente di `cpu.temp`/`cpu_temp_unavailable`, prerequisiti PawnIO/ACL, deroga esplicita e limitata, comandi di installazione/disinstallazione e stato issue. Nessuna modifica al codice C# dell'host: il campionamento LHM e il codice `cpu_temp_unavailable` restano invariati e il codice `issues` scompare quando la temperatura è disponibile.

## 2. Verifiche automatiche (19/12/2026)

| Verifica | Esito |
|---|---|
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **18/18 PASS** |
| `dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release` | **192/192 PASS** |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release` | **25/25 PASS** |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1` | **PASS** pubblicazione self-contained single-file `win-x64` |
| CI PR #35 (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility`) | **PASS** |

Test PowerShell aggiunti: `ACL PawnIO SDDL minimale e security descriptor binario` e `ACL PawnIO applica idempotente e ripristina su chiave temporanea`, più mock e casi `[OK]`/`[WARN]`/`[FAIL]` nel flusso `Invoke-PostInstallVerification`.

## 3. Verifica reale sul PC target (19/12/2026) — PASS

Ambiente: PC `SIMONE` (`192.168.1.213`, rete Ethernet privata), Pi `raspi-canvas` (`192.168.1.221`, utente SSH `semos`), PowerShell elevato. Output sanitizzato in `C:\Users\zimos\AppData\Local\Temp\opencode\issue22-verify.log` (nessun token, chiave privata o certificato privato). Durante la lettura di `/v1/stats` il token è stato ruotato solo in memoria per la richiesta e il `token.json` originale è stato ripristinato prima di ogni fine verifica; nessun valore del token è stato stampato o salvato.

### 3.1 Stato iniziale

- HVCI/VBS: `VBS=2; SecurityServicesRunning=2` (attivo).
- Servizio `HomeCanvasPcStats`: `Running`, account `NT SERVICE\HomeCanvasPcStats`.
- Device PawnIO `ROOT\PAWNIO\0000` presente; SDDL `D:P(A;;GA;;;SY)(A;;GA;;;BA)` (predefinita).

### 3.2 Installazione, applicazione ACL e temperatura CPU

- `install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -PanelUser semos`: CA/certificato esistenti conservati, ACL aggiornata a `D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;S-1-5-80-2177239043-3911656559-2594163737-2174476129-3088589985)`, verifica post-installazione `OK` con `[OK] ACL device PawnIO ristretta a SYSTEM, Administrators e account del servizio ...` e `GET /v1/health` `HTTP 401 atteso senza token, autenticazione Bearer attiva`.
- Immediatamente dopo la prima scrittura dell'ACL il servizio già avviato ha continuato a riportare `cpu.temp: null` con `cpu_temp_unavailable` (l'oggetto device in memoria non aveva ancora riletto la security descriptor). Il riavvio del device con `pnputil /restart-device "ROOT\PAWNIO\0000"` (uscita `0`) e il riavvio del servizio hanno reso effettiva l'ACL: questo è il comportamento documentato (può essere necessario riavviare il device o il PC).
- `GET /v1/stats` dopo il riavvio del device: `HTTP 200` con `cpu.temp: 33` °C, `cpu.usage: 9,09`, `gpu.temp: 50`, `issues: []` (nessun `cpu_temp_unavailable`).
- Riferimento elevato `HomeCanvasPcStats.exe --once` nello stesso periodo: `cpu.temp: 35` °C, `issues: []` (differenza di 2 °C tra campioni a distanza di pochi secondi, coerente con la variabilità del sensore e con i valori elevati di Fase 0 di 37–38 °C; HWiNFO non è installato sul target e Task Manager non espone la temperatura CPU via interfaccia programmabile).
- Lettura non elevata di controllo dello stesso PC (utente interattivo `zimos` con token UAC filtrato, quindi senza privilegi di amministratore attivi): `CreateFileW` su `\\?\GLOBALROOT\Device\PawnIO` → errore Win32 `5` (`ERROR_ACCESS_DENIED`); `HomeCanvasPcStats.exe --once` non elevato → `cpu.temp: null`, `issues: ["cpu_temp_unavailable"]`. Nessun accesso per utenti standard diversi dal service account.

### 3.3 Idempotenza, reversibilità e stato finale

- Seconda esecuzione di `install.ps1`: messaggio `ACL device PawnIO gia' configurata per SYSTEM, Administrators e NT SERVICE\HomeCanvasPcStats`; SDDL invariato; `File dati cambiati dopo reinstallazione: nessuno` (hash SHA-256 di `ca.crt`, `ca.key`, `server.crt`, `server.key`, `config.json`, `token.json`, `install.json` invariati); verifica post-installazione `OK`.
- `uninstall.ps1` senza `-RemoveData`: stampa `ACL device PawnIO ripristinata alla security descriptor predefinita`; SDDL riletto `D:P(A;;GA;;;SY)(A;;GA;;;BA)`; servizio rimosso; dati lasciati in `C:\ProgramData\HomeCanvasPcStats`; PawnIO non disinstallato.
- Reinstallazione finale `install.ps1`: ACL riapplicata, servizio `Running`, verifica post-installazione `OK`; `GET /v1/stats` `HTTP 200` con `cpu.temp: 35` °C, `issues: []`; HVCI finale `VBS=2; SecurityServicesRunning=2`.
- Stato finale lasciato installato e funzionante; token originale ripristinato; nessuna modifica a HVCI, driver o installazione PawnIO oltre all'ACL del solo device `ROOT\PAWNIO\0000`.
