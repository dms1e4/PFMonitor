# Report Fase 0 — Fattibilità su PC Windows e Raspberry Pi

- **Data:** 18/12/2026
- **Issue:** #1 — `[Gate][Fase 0] Verificare fattibilità su PC Windows e Raspberry Pi`
- **Follow-up:** #22 — `[Fase 3][Follow-up Fase 0] Abilitare la temperatura CPU con ACL PawnIO ristretta all'account del servizio`
- **Branch:** `fase-0/fattibilita`
- **Stato:** evidenze sanificate (nessun token, password, chiave privata o certificato privato).

## 1. Esito

**GO con riserva tracciata nella issue #22.**

| Voce | Esito | Note |
|---|---|---|
| TLS con verifica standard dal client HomeCanvas/Dio reale sul Pi | **PASS** | CA di test nel trust store di sistema; CA sconosciuta e SAN errato rifiutati; nessun listener HTTP |
| Firewall e isolamento | **PASS** | Regola solo TCP/8765, programma del probe, profilo Privato, IP esatto del Pi; telefono bloccato (timeout) |
| HVCI/VBS attivo durante i test | **PASS** | `VirtualizationBasedSecurityStatus = 2`, `SecurityServicesRunning = {2}` |
| CPU usage | **PASS** | `GetSystemTimes` con delta; ok anche con account a privilegi minimi |
| GPU usage | **PASS** | Sensori LHM e fallback PDH `GPU Engine` per LUID DXGI; ok anche con account a privilegi minimi |
| Temperatura GPU | **PASS** | `GPU Core` (tempKind `core`) e `GPU Hot Spot` disponibili; ok anche con account a privilegi minimi |
| Temperatura CPU con privilegi minimi | **FAIL (previsto, differito)** | ACL predefinita del device PawnIO `D:P(A;;GA;;;SY)(A;;GA;;;BA)`: accesso negato all'account standard; `cpu.temp: null`, `issues: ["cpu_temp_unavailable"]`. Decisione utente: implementare in #22 (opzione B) |
| Budget risorse | **PARZIALE** | CPU a riposo ≈ 0%, media 0,16% della capacità totale a polling 2 s (budget <0,5% ok); working set 77–84 MB (obiettivo ≤40 MB non raggiunto dal probe temporaneo; da verificare/ottimizzare in Fase 3) |

## 2. Ambiente

### PC Windows target

- Host `SIMONE`, Windows 11 Pro 26H2, versione 10.0.26300, x64, Secure Boot attivo.
- Scheda madre ASUS PRIME H510M-A R2.0, BIOS AMI 1001 (14/12/2023).
- CPU Intel Core i5-11400F (6 core / 12 thread).
- GPU AMD Radeon RX 7600, driver 32.0.32029.2010; DXGI LUID `0x00000000_0x0000FDB4` (vendor `0x1002`, device `0x7480`); secondo adattatore DXGI `Microsoft Basic Render Driver` (software, LUID `0x00000000_0x0001171F`, escluso).
- RAM 32 GB.
- Rete: Ethernet `192.168.1.213/24`, gateway `192.168.1.254`, profilo di rete **Privato**; prenotazione DHCP dell'IP `192.168.1.213` configurata sul router.
- HVCI / VBS: abilitati in Fase 0 (richiesto riavvio); verificati attivi anche dopo l'installazione di PawnIO.
- .NET SDK 10.0.405 (runtime 10.0.16).
- Libreria sensori: **LibreHardwareMonitorLib 0.9.6** (ultima stabile su NuGet, licenza MPL-2.0, commit `3d331e3370efb858411f19511373eff65a218701`, target `net10.0`).

### PawnIO

- Installato separatamente con consenso esplicito dell'utente: **PawnIO 2.2.0** (`namazso.PawnIO`), installer ufficiale `PawnIO_setup.exe`.
- Verifiche sull'installer:
  - SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, corrispondente al manifest winget.
  - Firma Authenticode valida: signer `E=admin@namazso.eu, CN=namazso.eu, O=namazso, L=Debrecen, C=HU`, issuer `GLOBALTRUST 2015 CODESIGNING 1`, timestamp `Microsoft Public RSA Time Stamping Authority`; versione file 2.2.0.0.
  - Nota per la Fase 6: il manifest winget dichiara licenza "Proprietary (Freeware)" mentre il repository GitHub `namazso/PawnIO` è GPL-2.0; licenza e ridistribuzione dell'artefatto vanno verificate prima di includerlo in un pacchetto.
- Dopo l'installazione: driver `PawnIO` in stato Running, device `ROOT\PAWNIO\0000` presente e OK, HVCI ancora attivo, nessun riavvio richiesto.
- Security descriptor predefinita del device (`HKLM\SYSTEM\CurrentControlSet\Enum\ROOT\PAWNIO\0000` valore `Security`, `REG_BINARY`): **`D:P(A;;GA;;;SY)(A;;GA;;;BA)`**.

### Raspberry Pi (pannello)

- Raspberry Pi 4 Model B Rev 1.2, hostname `raspi-canvas`, Debian GNU/Linux 13 (trixie) aarch64, kernel 6.18.65+rpt-rpi-v8.
- IP `192.168.1.221/24` (wlan0).
- Flutter 3.50.3 (framework `493b58a7f990b9f69491a0116208c713946ece77`, engine `95122026668d749d712dbdb069255e7385e5029f`), Dart 3.14.3.
- HomeCanvas **v2.1.1** (commit `d278b1d`, tag `v2.1.1`), binario `/home/semos/homecanvas/build/linux/arm64/release/bundle/homecanvas`.
- Servizio systemd utente `homecanvas.service` (`~/.config/systemd/user/homecanvas.service`), log `/tmp/kiosk.log`; riavvio verificato con `XDG_RUNTIME_DIR=/run/user/1000 systemctl --user restart homecanvas.service` (servizio active dopo il riavvio).
- Pacchetto `ca-certificates` 20250419+deb13u1; directory `/usr/local/share/ca-certificates/` inizialmente vuota.
- Secondo host LAN per il test di isolamento: telefono `192.168.1.164` sulla stessa rete Wi-Fi.

## 3. Probe temporaneo

Probe minimale .NET 10 creato **fuori dal repository** (cartella temporanea, poi rimossa), non è lo scaffold del servizio:

- Console app + Kestrel minimale, pubblicazione self-contained single-file `win-x64`, ReadyToRun, con LibreHardwareMonitorLib 0.9.6 e `System.Diagnostics.PerformanceCounter` 10.0.16.
- Endpoint: `GET /v1/health` → `{"status":"ok","version":"0.1.0-phase0"}`; `GET /v1/stats` → schema 1; qualsiasi altro path/metodo → 404/405; solo HTTPS in ascolto su `192.168.1.213:8765`.
- Campionamento: `GetSystemTimes` con delta ~500 ms; LHM per temperature/carichi; fallback PDH `GPU Engine` filtrato per LUID DXGI e aggregato per engine fisico (somma per PID, massimo tra engine dell'adattatore).
- Certificati di test generati con OpenSSL in cartella temporanea locale: CA privata mai copiata sul Pi né committata; sul Pi è stato copiato solo il certificato pubblico della CA.

## 4. Metriche e privilegi

### Sensori rilevati (LHM 0.9.6)

- **CPU** (`11th Gen Intel Core i5-11400F`): temperature `CPU Core #1..#6`, `CPU Package`, `Core Average`, `Core Max` più `Distance to TjMax`; load per core/thread e `CPU Total`; clock/power. Senza accesso a PawnIO tutte le temperature CPU sono `null`.
- **GPU** (`AMD Radeon RX 7600`): `Temperature GPU Core` (33–35 °C a riposo), `GPU Hot Spot` (35–37 °C), `GPU Memory` (40–42 °C); `Load GPU Core`, `Load D3D 3D`, `D3D Compute 0`, `D3D Copy`, `D3D Security 1`, `D3D Timer 0`, `D3D Video Codec Engine`, `D3D Video JPEG 0`, `Load GPU Memory`; ventola, clock, tensione, potenza, memoria dedicata/condivisa.
- **PDH GPU Engine**: disponibile e leggibile anche da account standard; a riposo il massimo tra gli engine è ~0,6–1,6% (engine 3D).

### Confronto tra account

| Esecuzione | Account | Admin | PawnIO device | CPU usage | CPU temp | GPU temp/usage | PDH |
|---|---|---|---|---|---|---|---|
| Elevato (diagnostica) | `zimos` elevato | sì | accessibile | 7,6% | **37–38 °C** (`CPU Package`; `Core Average` 29,3 °C, `Core Max` 37 °C, package power 33,3 W) | 35 °C core / 0% | n.d. |
| Non elevato | `zimos` | no | `ERROR_ACCESS_DENIED` (5) | ok | `null` | ok (34–35 °C core) | ok |
| Account dedicato | `pfprobe` (solo gruppo `Users`) | no | `INVALID err=5` | ok (2,7–3,5%) | `null` | ok (35–36 °C core) | ok (max 0,6%) |
| Server HTTPS | processo `HomeCanvasPcStats.Probe.exe` di proprietà `simone\pfprobe` | no | — | ok | `null` | ok | ok |

Risposta `GET /v1/stats` con `pfprobe` (dal Pi via Dio):

```json
{"schema":1,"host":"SIMONE","time":"2026-12-18T17:21:22Z","cpu":{"name":"11th Gen Intel(R) Core(TM) i5-11400F @ 2.60GHz","usage":3.5,"temp":null},"gpu":{"name":"AMD Radeon RX 7600","usage":1,"temp":35,"tempKind":"core"},"issues":["cpu_temp_unavailable"]}
```

### Causa dell'impedimento e decisione

- L'apertura di `\\?\GLOBALROOT\Device\PawnIO` da processo non elevato restituisce `ERROR_ACCESS_DENIED` (Win32 errore 5) per l'ACL predefinita del device (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`).
- L'autore di PawnIO (namazso/PawnIO.Setup#12) conferma che esporre il device ai non amministratori è possibile modificandone la security descriptor, ma avverte che i moduli PawnIO possono eseguire operazioni pericolose (MSR, gestione energia/overclock) e che l'accesso equivale di fatto a privilegi effettivi di amministratore per gli account autorizzati.
- **Decisione dell'utente (18/12/2026):** la temperatura CPU deve essere mostrata nel widget; fino all'implementazione dell'opzione B (issue #22) resta `cpu.temp: null` con `issues: ["cpu_temp_unavailable"]` e il widget mostra "n/d". L'opzione B prevede un ACL del device PawnIO ristretto al solo SID dell'account dedicato del servizio (oltre a SYSTEM/Administrators), senza elevare il servizio a amministratore/LocalSystem. Dettagli operativi nella issue #22.

## 5. TLS e fiducia del client HomeCanvas sul Pi

### Certificati di test (temporanei, rimossi)

- CA: `CN=PFMonitor Phase 0 Test CA, O=PFMonitor Phase 0`, RSA 3072, validità 30 giorni (dal 18/12/2026 al 17/01/2027), SHA-256 `2A:07:8C:DF:79:85:E5:7E:48:64:1B:AE:D2:9B:03:39:4F:D3:3B:9D:26:7B:14:89:2F:90:61:3E:F4:2C:3A:3C`.
- Certificato server: `CN=PFMonitor Phase 0 Probe`, RSA 2048, SAN `IP:192.168.1.213`, EKU `serverAuth`, validità 14 giorni (al 01/01/2027), SHA-256 `BD:CB:9A:C1:B2:44:36:C3:6E:A6:A6:B4:92:E1:59:4C:2A:9D:58:54:FD:A2:F7:89:BD:E7:D1:5C:24:0D:FA:2C`.
- Certificato negativo per test SAN errato: SAN `IP:192.168.1.222`, firmato dalla stessa CA.
- Chiave privata della CA mantenuta solo sul PC in cartella temporanea, mai copiata sul Pi, mai committata; chiave privata del server solo sul PC e accessibile al processo del probe. Tutto rimosso a fine Fase 0.

### Procedura verificata sul Pi

1. Copia del solo certificato pubblico `ca.crt` sul Pi (`/tmp/pf-phase0-ca.crt`).
2. Installazione amministrativa: `/usr/local/share/ca-certificates/pfmonitor-phase0-ca.crt` (root:root 0644) + `update-ca-certificates` (1 added).
3. Verifica: `openssl verify -CAfile /etc/ssl/certs/ca-certificates.crt /usr/local/share/ca-certificates/pfmonitor-phase0-ca.crt` → OK.
4. Riavvio HomeCanvas: `systemctl --user restart homecanvas.service` → active.

### Esiti dei test dal Pi

| Test | Comando/client | Esito |
|---|---|---|
| CA sconosciuta (prima dell'installazione) | `curl https://192.168.1.213:8765/v1/health` | **rifiutato**: exit 60 `unable to get local issuer certificate` |
| CA sconosciuta (prima dell'installazione) | Dio 5.11.1 / `dart:io` | **rifiutato**: `CERTIFICATE_VERIFY_FAILED: unable to get local issuer certificate` |
| CA di test esplicita | `curl --cacert /tmp/pf-phase0-ca.crt` | **200** HTTP/2, body `{"status":"ok","version":"0.1.0-phase0"}` |
| Negoziazione | `openssl s_client -CAfile /tmp/pf-phase0-ca.crt` | TLSv1.3, `TLS_AES_256_GCM_SHA384`, peer `CN=PFMonitor Phase 0 Probe`, `rsa_pss_rsae_sha256` |
| CA nel trust store di sistema | `curl https://192.168.1.213:8765/v1/health` | **200** HTTP/2 |
| CA nel trust store di sistema | **Dio 5.11.1** (stesse opzioni di `httpClient()`: connect 2 s, receive 4 s, `followRedirects: false`) | `/v1/health` **200**, `/v1/stats` **200** |
| CA nel trust store di sistema | `dart:io HttpClient` | `/v1/health` **200** |
| SAN errato (cert con SAN `192.168.1.222`) | `curl` | **rifiutato**: `no alternative certificate subject name matches target ipv4 address '192.168.1.213'` |
| SAN errato | Dio / `dart:io` | **rifiutato**: `CERTIFICATE_VERIFY_FAILED: IP address mismatch` |
| HTTP in chiaro sulla porta 8765 | `curl http://...` | **nessuna risposta HTTP** (exit 52 empty reply) |
| Metodo non previsto | `POST /v1/stats` | **405** |
| Path sconosciuto | `GET /other` | **404** |
| TLS da PC con CA non attendibile | curl Windows/Schannel | **rifiutato**: `SEC_E_UNTRUSTED_ROOT` |

Il client reale sul Pi (runtime Dart 3.14.3 e Dio 5.11.1, stesse opzioni usate da HomeCanvas) accetta la CA installata nel trust store di sistema con verifica TLS standard: **nessun callback che ignori gli errori TLS, nessun fallback HTTP**.

### Note per la produzione (scadenza, rinnovo, rotazione, pulizia)

- I certificati di Fase 0 erano di test (CA 30 giorni, server 14 giorni) e sono stati rimossi.
- In produzione il certificato server deve includere il SAN con l'IP IPv4 riservato (`192.168.1.213`) e va rinnovato prima della scadenza ruotando chiave/certificato lato PC e riavviando il servizio, senza toccare il trust store del Pi.
- La rotazione della CA richiede: nuova CA, nuovo certificato server firmato dalla nuova CA, installazione del nuovo certificato pubblico sul Pi con `update-ca-certificates`, riavvio di HomeCanvas e rimozione del vecchio certificato pubblico dal Pi. La chiave privata della CA non deve mai essere usata dal servizio né copiata sul Pi o committata.
- La procedura di installazione CA sul Pi resta un passo amministrativo separato da eseguire via SSH (come in Fase 0), documentato in Fase 3.

## 6. Firewall e isolamento

Regola Windows Firewall creata per il probe:

- Nome: `PFMonitor Phase0 Probe` (Enabled, Inbound, Allow).
- Profilo: **Private** soltanto.
- Protocollo/porta: **TCP 8765** (locale), RemotePort Any.
- Programma: `C:\ProgramData\PFMonitorProbe\HomeCanvasPcStats.Probe.exe` (percorso esatto).
- LocalAddress: Any; **RemoteAddress: `192.168.1.221`** (solo IP del Pi).
- InterfaceType: Any; EdgeTraversalPolicy: Block.

Verifiche:

- Listener unico: `192.168.1.213:8765` (nessun listener su `0.0.0.0`, nessun listener HTTP).
- Dal Pi: richieste HTTPS a `/v1/health` e `/v1/stats` **funzionanti** (200) sia con probe eseguito da `zimos` non elevato sia da `pfprobe`; HTTP in chiaro rifiutato.
- Da un secondo host LAN (telefono `192.168.1.164`, stessa rete Wi-Fi): `https://192.168.1.213:8765/v1/health` → **timeout, connessione non riuscita**.
- Il ping ICMP dal Pi al PC non risponde (bloccato di default da Windows Firewall), ma non è richiesto dal contratto.

## 7. Risorse misurate

Probe self-contained single-file `win-x64` ReadyToRun con Kestrel/ASP.NET Core (non il servizio definitivo), 12 processori logici.

### Riferimento budget

| Parametro | Budget | Misurato | Esito |
|---|---|---|---|
| Working set | ≤ 40 MB | 77,4 MB a riposo; 82,4–82,9 MB medi in polling (max 84,4 MB); private bytes 24,2–27,7 MB | **oltre budget** (probe) |
| CPU media a polling 2 s | < 0,5% | **0,162%** della capacità totale (1,95% di un core) | **ok** |
| CPU a riposo | ≈ 0 | 0,078 s di CPU in 60,1 s = **0,011%** della capacità totale (0,13% di un core) | **ok** |

### Dettaglio misure

- **A riposo (60 s, nessuna richiesta):** CPU 0,0781 s; working set medio 77,40 MB (min 76,67, max 78,30); private bytes medi 24,24 MB (max 24,57); 16 thread, 749 handle.
- **Polling a periodo fisso 2,0 s (come `refresh: 2` del widget), 24 richieste `GET /v1/stats` dal Pi, probe eseguito come `pfprobe`:**
  - 24/24 risposte HTTP 200 in 48,2 s; tempo di risposta medio 0,586 s (min 0,567 s, max 0,621 s).
  - Corpo risposta medio 254 B (6.090 B totali); contatori `wlan0` del Pi: 144.731 B rx + 98.889 B tx = 243.620 B in 48,2 s (~5,05 KB/s, ~10,2 KB per richiesta includendo handshake TLS per connessione curl e traffico SSH).
  - Processo probe: 1,016 s di CPU in 52,2 s → 0,162% capacità totale (1,945% di un core); working set medio 82,44 MB (78,21–83,93); private bytes medi 27,60 MB (max 29,14).
- **Latenze lato Pi (probe come zimos, stesse caratteristiche TLS):** `/v1/health` 0,125 s la prima volta (handshake TLS ~45–50 ms + warm-up) poi ~0,050 s; `/v1/stats` a freddo 0,600 s, entro la cache 0,050 s, ricalcolo dopo 1,2 s 0,584 s.
- **Nota:** il working set supera l'obiettivo ≤40 MB. Il probe include ASP.NET Core/Kestrel e LHM in pacchetto self-contained R2R; in Fase 3 andrà misurato il servizio definitivo e valutata l'ottimizzazione (stack HTTPS più leggero, configurazione GC, dipendenze) o una revisione esplicita del budget. CPU e latenze sono largamente entro i limiti.

## 8. Pulizia e elementi mantenuti

### Rimosso

- Sul Pi: certificato pubblico della CA di test rimosso da `/usr/local/share/ca-certificates/` con `update-ca-certificates --fresh` (0 occorrenze della CA nel bundle di sistema; `curl` torna a rifiutare con `unable to get local issuer certificate`); rimossi `/tmp/pf-phase0-tls` e `/tmp/pf-phase0-ca.crt`; HomeCanvas riavviato e verificato attivo.
- Sul PC: probe temporaneo, sorgenti e certificati di test (incluse chiavi private), regola firewall `PFMonitor Phase0 Probe`, utente locale `pfprobe` e relativo profilo, cartella `C:\ProgramData\PFMonitorProbe` e file temporanei; verifica finale con lo script di pulizia elevato (utente, regola, cartelle assenti).

### Mantenuto per le fasi successive

- .NET 10 SDK 10.0.405.
- HVCI/VBS abilitato (Integrità della memoria).
- PawnIO 2.2.0 installato (driver/servizio attivo) — necessario per la issue #22 e le fasi successive.
- Profilo di rete Ethernet Privato e prenotazione DHCP `192.168.1.213` sul router.
- HomeCanvas v2.1.1 sul Pi senza modifiche al trust store (CA di test rimossa).

## 9. Decisione e follow-up

- Esito registrato nella issue #1: **GO con riserva #22**.
- Issue #22 creata con: obiettivo (temperatura CPU con privilegi minimi), impedimento riscontrato (ACL PawnIO predefinita `D:P(A;;GA;;;SY)(A;;GA;;;BA)`), decisione dell'utente, attività per l'opzione B (ACL del device PawnIO ristretta al SID del service account, idempotenza/reversibilità in installer/uninstaller, test positivi e negativi, documentazione) e criteri di accettazione.
- `PIANO_PC_STATS.md` e `AGENTS.md` aggiornati per riflettere l'esito e il comportamento temporaneo: `cpu.temp: null` con `issues: ["cpu_temp_unavailable"]`, widget "n/d", issue #22 da chiudere prima della validazione end-to-end della Fase 5.
