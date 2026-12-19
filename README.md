# PFMonitor — Widget HomeCanvas “PC stats”

Monitoraggio locale delle metriche di un PC Windows (CPU %, temperatura CPU, GPU %, temperatura GPU) mostrate in un widget HomeCanvas sul Raspberry Pi. Il progetto è un monorepo privato; il piano di riferimento è [`PIANO_PC_STATS.md`](PIANO_PC_STATS.md).

## Stato: Fase 2 — Core di campionamento

- **Contratto API** (schema 1, endpoint `GET /v1/health` e `GET /v1/stats`, codici `issues`, casi `null`, TLS e autenticazione): [`docs/api.md`](docs/api.md).
- **Core** (`net10.0`, testabile su Linux): modelli e parser/serializzatore del contratto JSON e logica pura di campionamento in `host/HomeCanvasPcStats.Core/` (delta CPU con baseline, parsing/aggregazione PDH per LUID, selezione sensori, cache breve, serializzazione letture e isolamento errori).
- **Host Windows** (`net10.0-windows`): provider Windows in `host/HomeCanvasPcStats/` per `GetSystemTimes`, DXGI, LibreHardwareMonitorLib (versione esatta `0.9.6`) e fallback PDH `GPU Engine` (`System.Diagnostics.PerformanceCounter` `10.0.16`); servizio HTTPS, CLI e installer nella Fase 3.
- **Limite CPU oltre 64 processori:** `GetSystemTimes` copre solo il processor group chiamante; l'host rileva più processor group attivi e restituisce `cpu.usage: null` con `cpu_usage_unavailable` invece di una percentuale parziale.
- **Temperatura CPU:** resta letta via LHM; con l'ACL predefinita di PawnIO e privilegi minimi produce `cpu.temp: null` e `cpu_temp_unavailable` fino alla issue #22. I valori reali dipendono da hardware e driver e vanno verificati sul target.
- **Widget** `dms1e4_pc_stats`: scheletro in `widgets/dms1e4_pc_stats/` con parser del contratto e tile minimale; UI completa, cache e stati di errore nella Fase 4.
- **Fake host HTTPS**: `tools/fake_host.py` (solo libreria standard Python) per sviluppo e test del contratto e del widget.
- **Libreria HomeCanvas**: `tools/`, `templates/`, `app-ref`, `.flutter-version` derivati da [HomeCanvas-Widgets](https://github.com/vwillcox/HomeCanvas-Widgets) e fissati a versioni esatte.

### Versioni fissate

- `app-ref`: `9e3b4403e61d722f379c78db761808f8e75b4a03` (HomeCanvas `main` al 17/12/2026, versione 2.1.1+14)
- `.flutter-version`: `3.47.7` (Dart 3.13.5)

### Esito Fase 0 (18/12/2026)

Gate superato con la riserva tracciata nella issue #22: TLS, firewall e metriche GPU/CPU usage verificate su PC e Pi reali; la temperatura CPU resta `null` con `cpu_temp_unavailable` finché non sarà implementata l'ACL del device PawnIO ristretta all'account del servizio. Evidenze in [`docs/fase-0-report.md`](docs/fase-0-report.md).

## Struttura

```text
host/
  HomeCanvasPcStats.Core/       # net10.0: contratto JSON schema 1 e campionamento puro
  HomeCanvasPcStats/            # net10.0-windows: provider Windows LHM/DXGI/PDH + scheletro host
  HomeCanvasPcStats.Tests/      # test Core (net10.0, girano anche su Linux)
  HomeCanvasPcStats.Host.Tests/ # test host (net10.0-windows)
  HomeCanvasPcStats.slnx
widgets/dms1e4_pc_stats/        # add-on HomeCanvas (scheletro + parser + test)
tools/                          # catalogue.py e strumenti della libreria + fake_host.py
templates/                      # template add-on (dart, json)
docs/api.md                     # contratto API
docs/fase-0-report.md           # evidenze Fase 0
.github/workflows/check.yml     # CI: safety/tools, widget, Core, host, publish indice
app-ref                         # commit HomeCanvas usato per widget e test
.flutter-version                # versione Flutter fissata
```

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

# Widget dentro HomeCanvas (stesse operazioni della CI)
bash tools/try.sh
```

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
- Il token del widget è opzionale, non va mai inserito in URL, log, screenshot o repository; HomeCanvas lo salva in chiaro nella propria configurazione.
- Nessuna chiave privata o certificato privato va committato: i certificati generati dal fake host sono temporanei e locali.
- Il repository resta privato durante l'implementazione; nessuna release pubblica e nessuna PR al catalogo HomeCanvas senza approvazione esplicita dell'utente.
