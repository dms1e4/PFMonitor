# PFMonitor — Widget HomeCanvas “PC stats”

Monitoraggio locale delle metriche di un PC Windows (CPU %, temperatura CPU, GPU %, temperatura GPU) mostrate in un widget HomeCanvas sul Raspberry Pi. Il progetto è un monorepo privato; il piano di riferimento è [`PIANO_PC_STATS.md`](PIANO_PC_STATS.md).

## Stato: Fase 3 — base host completata (#20) e Fase 4 — widget HomeCanvas completato (#21); restano #22–#29

- **Esito #20 (19/12/2026):** servizio, API HTTPS, token, installer/uninstaller e firewall verificati sul PC e sul Pi reali; evidenze sanificate in [`docs/fase-3-report.md`](docs/fase-3-report.md). Il budget risorse è stato rivisto con approvazione esplicita dell'utente: working set ≤ 80 MB, private bytes ≤ 25 MB, CPU media < 0,5% al polling ogni 2 s e ≈ 0 a riposo. Lo stato di test sul PC è stato ripulito.
- **Contratto API** (schema 1, endpoint `GET /v1/health` e `GET /v1/stats`, codici `issues`, casi `null`, TLS e autenticazione): [`docs/api.md`](docs/api.md).
- **Core** (`net10.0`, testabile su Linux): modelli e parser/serializzatore del contratto JSON, logica pura di campionamento e hosting (configurazione, token hash, routing/auth, parser HTTP) in `host/HomeCanvasPcStats.Core/`.
- **Host Windows** (`net10.0-windows`): servizio Windows senza GUI, listener HTTPS/1.1 minimale su `SslStream` (TLS 1.2/1.3, nessun listener HTTP), soli `GET /v1/health` e `GET /v1/stats`, token bearer opzionale con hash salato e rotazione atomica, CLI `--once`, `--version`, `--rotate-token`. Provider Windows per `GetSystemTimes`, DXGI, LibreHardwareMonitorLib (`0.9.6`) e fallback PDH `GPU Engine` (`System.Diagnostics.PerformanceCounter` `10.0.16`).
- **Installer di base** (`host/install.ps1`, `host/uninstall.ps1`, `host/build.ps1`): servizio con account virtuale `NT SERVICE\HomeCanvasPcStats`, ACL minime in `%ProgramData%\HomeCanvasPcStats\`, firewall TCP/porta/programma/profilo Private/IP esatto del pannello, pubblicazione self-contained single-file `win-x64` con Workstation GC e ReadyToRun. La generazione guidata di CA/certificato, l'export della CA pubblica, `-Verify`, `tools/install-panel-ca.sh` e la guida passo-passo restano nelle issue #23/#25.
- **Limite CPU oltre 64 processori:** `GetSystemTimes` copre solo il processor group chiamante; l'host rileva più processor group attivi e restituisce `cpu.usage: null` con `cpu_usage_unavailable` invece di una percentuale parziale.
- **Temperatura CPU:** resta letta via LHM; con l'ACL predefinita di PawnIO e privilegi minimi produce `cpu.temp: null` e `cpu_temp_unavailable` fino alla issue #22. I valori reali dipendono da hardware e driver e vanno verificati sul target.
- **Widget** `dms1e4_pc_stats` (Fase 4, #21, completato): add-on in `widgets/dms1e4_pc_stats/` con nome “PC stats”, icona 🖥️, categoria Home lab, permesso `network`, 3×3 predefinito, 2×2 minimo e `fitsItself: true`. Opzioni `address` (HTTPS con IPv4 privato e porta esplicita), `name`, `refresh` (2/3/5/10 s, default 2) e `token` (`OptionKind.secret`, vuoto se non richiesto). Usa `httpClient()` di HomeCanvas con timeout 2/4 s e `followRedirects: false`, nessuna richiesta in `build`, polling solo da visibile con fetch immediato alla riapparizione, cache in memoria LRU fino a 16 destinazioni con ultimo dato valido fresco 30 s e dati vecchi attenuati con età. Stati distinti per configurazione mancante/non valida, lettura, dati validi, metrica assente (`n/d`), TLS, host non raggiungibile/timeout, `401`, risposta inattesa, schema non supportato e risposta non valida; un errore conserva l’ultimo dato buono. Layout adattivo 2×2/3×2/4×3 nel tema HomeCanvas, soglie colore distinte per core/hotspot, test con fake host HTTPS (risposta completa, `null`, JSON invalido, schema sconosciuto, timeout, TLS, offline, token valido/errato, recupero, cache e LRU), test di testo ingrandito/overflow e screenshot rigenerato senza token. Onboarding, messaggi azionabili e variante Custom widget single-file restano nella issue #24. Dettagli ed evidenze in [`docs/fase-4-report.md`](docs/fase-4-report.md).
- **Fake host HTTPS**: `tools/fake_host.py` (solo libreria standard Python) per sviluppo e test del contratto e del widget.
- **Libreria HomeCanvas**: `tools/`, `templates/`, `app-ref`, `.flutter-version` derivati da [HomeCanvas-Widgets](https://github.com/vwillcox/HomeCanvas-Widgets) e fissati a versioni esatte.

### Versioni fissate

- `app-ref`: `9e3b4403e61d722f379c78db761808f8e75b4a03` (HomeCanvas `main` al 17/12/2026, versione 2.1.1+14)
- `.flutter-version`: `3.47.7` (Dart 3.13.5)

### Esito Fase 0 (18/12/2026)

Gate superato con la riserva tracciata nella issue #22: TLS, firewall e metriche GPU/CPU usage verificate su PC e Pi reali; la temperatura CPU resta `null` con `cpu_temp_unavailable` finché non sarà implementata l'ACL del device PawnIO ristretta all'account del servizio. Evidenze in [`docs/fase-0-report.md`](docs/fase-0-report.md).

### Esito Fase 3 — base host (19/12/2026, #20)

Verificati su PC e Pi reali: account virtuale non amministratore `NT SERVICE\HomeCanvasPcStats`, ACL minime, firewall ristretto con blocco di un secondo host LAN (telefono in timeout), TLS 1.2/1.3 con rifiuto di CA sconosciuta e SAN errato, API `401/200/404/405`, rotazione token immediata senza riavvio, assenza di token in file/log/Event Log, reinstall e uninstall idempotenti e selettivi. PawnIO e HVCI non sono stati modificati. Risorse del servizio: working set 61,85 MB a riposo e 65,90 MB in polling, private bytes 17,47–19,39 MB, CPU 0,191% della capacità totale in polling e 0% a riposo (budget rivisto approvato dall'utente). Dettagli ed evidenze in [`docs/fase-3-report.md`](docs/fase-3-report.md).

### Esito Fase 4 — widget HomeCanvas (19/12/2026, #21)

Widget `dms1e4_pc_stats` completo e verificato automaticamente contro l’`app-ref` fissato (`9e3b4403e61d722f379c78db761808f8e75b4a03`, HomeCanvas 2.1.1+14): `flutter analyze` senza problemi, 62 test superati (inclusi fake host HTTPS con certificati temporanei, TLS, timeout, offline, token valido/errato, recupero, cache LRU e layout 2×2/3×2/4×3 con testo ingrandito), controlli `catalogue.py check`/`--app` senza errori e screenshot 960×600 rigenerato dai soli `preview`. Evidenze sanificate in [`docs/fase-4-report.md`](docs/fase-4-report.md). Onboarding, messaggi azionabili e variante Custom widget single-file restano nella issue #24; la verifica end-to-end sul Pi resta nella issue #26.

## Struttura

```text
host/
  HomeCanvasPcStats.Core/       # net10.0: contratto JSON, campionamento puro, config/token/API
  HomeCanvasPcStats/            # net10.0-windows: provider Windows, servizio, HTTPS, CLI
  HomeCanvasPcStats.Tests/      # test Core (net10.0, girano anche su Linux)
  HomeCanvasPcStats.Host.Tests/ # test host Windows (TLS, API, certificato, CLI)
  HomeCanvasPcStats.slnx
  InstallerCommon.ps1           # funzioni PowerShell testabili (ACL, firewall, token)
  install.ps1                   # servizio, certificato, firewall, token
  uninstall.ps1                 # rimozione servizio e regola propria
  build.ps1                     # publish self-contained single-file win-x64
  tests/                        # test delle funzioni PowerShell
widgets/dms1e4_pc_stats/        # add-on HomeCanvas completo + parser + test
tools/                          # catalogue.py e strumenti della libreria + fake_host.py
templates/                      # template add-on (dart, json)
docs/api.md                     # contratto API
docs/fase-0-report.md           # evidenze Fase 0
docs/fase-3-report.md           # evidenze verifica reale Fase 3 (#20)
docs/fase-4-report.md           # evidenze Fase 4: widget, cache, stati e fake host (#21)
.github/workflows/check.yml     # CI: safety/tools, widget, Core, host, publish indice
app-ref                         # commit HomeCanvas usato per widget e test
.flutter-version                # versione Flutter fissata
```

## Dati e sicurezza dell'host

- Directory dati: `%ProgramData%\HomeCanvasPcStats\` con ACL protetta (amministratori/SYSTEM controllo completo, `NT SERVICE\HomeCanvasPcStats` sola lettura). Contiene `config.json`, `server.crt`, `server.key`, l'eventuale `token.json` (solo sale e hash salato, mai il token in chiaro) e la sottocartella `bundle` scrivibile dal solo servizio per l'estrazione single-file.
- `config.json`: `listenAddress` (IPv4 privato esatto), `port` (default `8765`), `tokenRequired` booleano. Se `tokenRequired` è `true`, la mancanza o il danneggiamento di `token.json` fanno fallire l'avvio o rispondere `500` (fail-closed), mai disabilitare l'autenticazione.
- Il listener accetta solo TLS 1.2/1.3, una richiesta per connessione (`Connection: close`), header entro 8 KiB e al massimo 16 connessioni; non esiste alcun listener o fallback HTTP. Il certificato server deve essere PEM con chiave privata, SAN `IP:<IP ascolto>`, EKU `serverAuth` e chiave RSA ≥2048 o ECDSA ≥256; viene validato all'avvio.
- Il token è opzionale (difesa aggiuntiva): 32 byte casuali base64url, hash `SHA-256(salt || token)` con confronto a tempo costante. `--rotate-token` richiede privilegi amministrativi, aggiorna `token.json` atomicamente e mostra il nuovo token una sola volta; il servizio lo rilegge a ogni richiesta, quindi il token precedente smette subito di funzionare senza riavvio. Se il token non è configurato, `--rotate-token` non lo abilita: usare `install.ps1 -GenerateToken`.
- `install.ps1` richiede elevazione, un certificato server PEM fornito (`-CertificatePath`/`-PrivateKeyPath`, obbligatori al primo install), `-PanelIp` e, se il PC ha più indirizzi privati attivi, `-ListenAddress`; la rete deve essere impostata come Privata. Non scarica né installa PawnIO e non modifica l'ACL del device. Senza `-GenerateToken` il token esistente viene conservato; con `-GenerateToken` viene sostituito e mostrato una sola volta. Non crea file di riepilogo con segreti.
- `uninstall.ps1` rimuove solo il servizio e la regola firewall `HomeCanvasPcStats HTTPS`; senza `-RemoveData` lascia i dati in `%ProgramData%`. Non tocca PawnIO né regole o servizi estranei.

## Verifiche locali

Requisiti: .NET SDK 10, Python 3, OpenSSL (per i certificati di test del fake host), Git Bash (per gli script della libreria), Flutter 3.47.7 (per i test del widget).

```bash
# Controlli add-on e strumenti (su Windows con locale non UTF-8: PYTHONUTF8=1)
python3 tools/test_catalogue.py
python3 tools/test_fake_host.py
python3 tools/catalogue.py check

# Host
dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release
dotnet build host/HomeCanvasPcStats/HomeCanvasPcStats.csproj -c Release
dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release

# Installer: funzioni PowerShell e pubblicazione single-file (Windows PowerShell)
powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1

# Widget dentro HomeCanvas (stesse operazioni della CI)
bash tools/try.sh
```

### Uso base dell'host (issue #20)

```powershell
# Eseguire prima la pubblicazione (produce host\artifacts\publish\win-x64\HomeCanvasPcStats.exe)
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1

# CLI senza privilegi amministrativi
.\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe --version
.\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe --once

# Installazione base da PowerShell amministratore (il certificato server deve avere SAN IP del PC)
.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 `
  -CertificatePath .\server.crt -PrivateKeyPath .\server.key -GenerateToken

# Rotazione token da PowerShell amministratore (stampa il nuovo token una sola volta)
& 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' --rotate-token

# Rimozione (senza -RemoveData conserva i dati in ProgramData)
.\host\uninstall.ps1
```

La generazione della CA locale, l'esportazione del solo certificato pubblico, `tools/install-panel-ca.sh`, il riepilogo guidato con comandi `scp`/`ssh` e il controllo `-Verify` sono previsti dalla issue #23. La modifica dell'ACL PawnIO per la temperatura CPU resta nella issue #22 e richiede conferma esplicita prima di essere eseguita. La verifica reale della base #20 e la pulizia dello stato di test sono documentate in [`docs/fase-3-report.md`](docs/fase-3-report.md).

### Fake host HTTPS

```bash
# Genera CA/certificato temporanei (OpenSSL) e stampa il percorso della CA
python3 tools/fake_host.py --port 0 --scenario cpu-missing

# Con certificati e token espliciti
python3 tools/fake_host.py --cert server.crt --key server.key --token my-token

# Solo il corpo /v1/stats di uno scenario
python3 tools/fake_host.py --scenario ok --once
```

Dettagli e scenari in [`docs/api.md`](docs/api.md#7-fake-host-https-toolsfake_hostpy).

## Sicurezza

- Solo HTTPS con verifica TLS standard; niente fallback HTTP, nessun bypass dei certificati, nessun redirect seguito.
- Il token del widget è opzionale, non va mai inserito in URL, log, screenshot o repository; HomeCanvas lo salva in chiaro nella propria configurazione. Non committare chiavi private, `token.json` o certificati privati.
- `--rotate-token` e l'installer non scrivono il token in file di riepilogo o log; gli errori del servizio sono generici e non includono header, token o chiavi.
- Il repository resta privato durante l'implementazione; nessuna release pubblica e nessuna PR al catalogo HomeCanvas senza approvazione esplicita dell'utente.
