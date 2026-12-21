# Contratto API — PC stats (schema 1)

Contratto condiviso tra l'host Windows (`host/`) e il widget HomeCanvas `dms1e4_pc_stats` (`widgets/dms1e4_pc_stats/`). Riferimento: `PIANO_PC_STATS.md`, sezioni 3 e 4.

## 1. Trasporto e sicurezza

- **Solo HTTPS** su rete locale, IPv4 privato, porta predefinita `8765`. Nessun listener o fallback HTTP.
- Il certificato server deve essere valido per l'indirizzo IP usato dal widget (Subject Alternative Name `IP:<indirizzo>`) ed essere firmato da una CA locale la cui parte pubblica è installata nel trust store di sistema del pannello (procedura verificata in Fase 0, `docs/fase-0-report.md`).
- Il client usa la verifica TLS standard del runtime (Dart/Dio su Pi): nessuna callback che ignori gli errori, nessun certificato accettato a priori. Errori di certificato, CA sconosciuta, SAN errato e TLS non valido sono errori distinti nel widget.
- Timeout del client: connessione 2 s, risposta 4 s. I redirect non vengono seguiti (`followRedirects: false`): una risposta 3xx è un errore di risposta inattesa.
- Percorsi fissi, nessuna query string, nessuna credenziale nell'URL. Il client interroga solo `/v1/health` e `/v1/stats`.
- Il servizio non espone controllo remoto, cronologia, telemetria o cloud. Non esistono altri endpoint.
- **Implementazione host (Fase 3, #20):** listener HTTPS/1.1 minimale su `TcpListener` + `SslStream`, solo IPv4 privato configurato e TLS 1.2/1.3; una richiesta per connessione con `Connection: close`, header entro 8 KiB, `Content-Length` assente o `0`, nessun `Transfer-Encoding`. Il certificato server PEM deve avere SAN `IP:<IP ascolto>`, EKU `serverAuth` e chiave RSA ≥2048 o ECDSA ≥256. La configurazione in `%ProgramData%\HomeCanvasPcStats\config.json` contiene `listenAddress`, `port` e `tokenRequired`; se `tokenRequired` è `true` la mancanza o il danneggiamento di `token.json` producono errore all'avvio o `500`, mai disabilitazione dell'autenticazione. Verifica reale sul target ed evidenze sanificate in `docs/fase-3-report.md`.

## 2. Autenticazione

- Il bearer token è **opzionale** nella v1 (difesa aggiuntiva; restano obbligatori HTTPS e firewall ristretto all'IP del pannello).
- Se il token è configurato sull'host, **entrambi** gli endpoint richiedono l'header:

  ```http
  Authorization: Bearer <token>
  ```

  Senza header, con schema diverso o con token errato l'host risponde `401 Unauthorized` (con `WWW-Authenticate: Bearer`). Il confronto del token è a tempo costante lato host.
- Se il token non è configurato sull'host, gli endpoint non richiedono `Authorization`; il widget omette l'header quando l'opzione `token` è vuota.
- L'host conserva solo un hash salato (`token.json`, `algorithm: "sha256-salted"`, `salt` e `hash` in base64) e rilegge il file a ogni richiesta: dopo `--rotate-token` il token precedente viene rifiutato subito, senza riavviare il servizio. Il nuovo token è mostrato una sola volta dalla CLI.
- Il token non va mai inserito in URL, query string, log, messaggi di errore, screenshot o repository. HomeCanvas lo maschera nell'editor ma lo salva in chiaro nella propria configurazione.

## 3. `GET /v1/health`

Risposta `200 OK`, `Content-Type: application/json; charset=utf-8`:

```json
{"status": "ok", "version": "0.1.0"}
```

| Campo | Tipo | Note |
|---|---|---|
| `status` | string | `"ok"` quando il servizio è pronto a rispondere |
| `version` | string | versione del servizio host (semver `MAJOR.MINOR.PATCH`; nel pacchetto privato 0.1.0 è `0.1.0`) |

- Nessun hostname, nessun dato hardware, nessuna informazione di rete o di configurazione.
- È pensato per verificare raggiungibilità, TLS e autenticazione senza campionare i sensori.
- Il widget lo usa per il controllo manuale “Verifica connessione” negli stati di errore con indirizzo valido (#24): parte solo al tocco dell’utente, non in `build`, non parte da tile nascosto e non altera polling/cache. Il controllo lato host resta `install.ps1 -Verify` (#23).
- Errori: `401` se il token è richiesto e manca/errato; `404` per altri percorsi; `405` per metodi diversi da `GET`.

## 4. `GET /v1/stats` — schema 1

Risposta `200 OK`, `Content-Type: application/json; charset=utf-8`, oggetto JSON:

```json
{
  "schema": 1,
  "host": "DESKTOP-PC",
  "time": "2026-12-16T22:30:00Z",
  "cpu": { "name": "AMD Ryzen 7 5800X", "usage": 12.4, "temp": 54.0 },
  "gpu": {
    "name": "NVIDIA GeForce RTX 4070",
    "usage": 33.0,
    "temp": 61.0,
    "tempKind": "core"
  },
  "issues": []
}
```

### Campi

| Campo | Tipo | Obbligatorio | Descrizione e validazione |
|---|---|---|---|
| `schema` | intero | sì | Versione dello schema. Per questo contratto deve essere `1`; qualsiasi altro valore è **schema non supportato**. |
| `host` | string | sì | Nome del PC, non vuoto (max 255 caratteri). |
| `time` | string | sì | Istante del campionamento in UTC, formato ISO 8601 `YYYY-MM-DDTHH:MM:SSZ` (es. `2026-12-16T22:30:00Z`). |
| `cpu` | oggetto | sì | Metriche CPU (vedi sotto). |
| `gpu` | oggetto | sì | Metriche GPU (vedi sotto). |
| `issues` | array di stringhe | no (default `[]`) | Codici brevi delle metriche mancanti o non valide. Un codice sconosciuto va ignorato dal client (compatibilità futura). |

#### Oggetto `cpu`

| Campo | Tipo | Note |
|---|---|---|
| `name` | string \| null | Modello della CPU; `null` se non determinabile. |
| `usage` | numero \| null | Utilizzo CPU in percentuale, intervallo `[0, 100]`; `null` se non disponibile (es. prima baseline dopo avvio/risveglio). |
| `temp` | numero \| null | Temperatura CPU in °C, intervallo `[-50, 200]`; `null` se non disponibile. Con PawnIO installato separatamente e ACL del device impostata da `install.ps1` (accesso completo solo a SYSTEM, Administrators e service account virtuale), il servizio legge i sensori CPU con privilegi minimi; se il device manca o non è accessibile, restituisce `null` con `cpu_temp_unavailable`. |

#### Oggetto `gpu`

| Campo | Tipo | Note |
|---|---|---|
| `name` | string \| null | Modello della GPU; `null` se non determinabile. |
| `usage` | numero \| null | Utilizzo GPU in percentuale, intervallo `[0, 100]`: massimo tra gli engine fisici dell'adattatore (LHM o fallback PDH `GPU Engine` filtrato per LUID DXGI); `null` se non disponibile. |
| `temp` | numero \| null | Temperatura GPU in °C, intervallo `[-50, 200]`; `null` se non disponibile. |
| `tempKind` | `"core"` \| `"hotspot"` \| null | Tipo della temperatura GPU: `core` (preferita) o `hotspot`/junction. Deve essere `core` o `hotspot` quando `temp` è presente e `null` quando `temp` è `null`; valori diversi da `core`/`hotspot`/`null` rendono la risposta non valida. |

Tutte le chiavi indicate come obbligatorie devono essere presenti; i valori numerici nullable possono essere `null` ma la chiave non va omessa. Proprietà sconosciute aggiuntive vengono ignorate (compatibilità futura). I numeri devono essere finiti (JSON non ammette `NaN`/`Infinity`).

### Semantica di `null` e `issues`

- `null` significa **dato non disponibile**: non va mai sostituito con `0` o con una stima.
- Una metrica non disponibile non invalida l'intera risposta: gli altri campi restano validi.
- `issues` elenca codici brevi e stabili; l'ordine non è significativo.

| Codice | Significato |
|---|---|
| `cpu_usage_unavailable` | Utilizzo CPU non calcolabile (baseline non pronta o errore di lettura). |
| `cpu_temp_unavailable` | Temperatura CPU non disponibile: sensore assente oppure device PawnIO non installato, non accessibile o con ACL non configurata per il service account. |
| `gpu_usage_unavailable` | Utilizzo GPU non disponibile: nessun sensore LHM e fallback PDH non riuscito o adattatore non identificato. |
| `gpu_temp_unavailable` | Temperatura GPU non disponibile: nessun sensore LHM utilizzabile. |

Esempio: temperatura CPU non disponibile (sensore assente oppure device PawnIO non accessibile):

```json
{
  "schema": 1,
  "host": "SIMONE",
  "time": "2026-12-18T17:21:22Z",
  "cpu": { "name": "11th Gen Intel(R) Core(TM) i5-11400F @ 2.60GHz", "usage": 3.5, "temp": null },
  "gpu": { "name": "AMD Radeon RX 7600", "usage": 1.0, "temp": 35.0, "tempKind": "core" },
  "issues": ["cpu_temp_unavailable"]
}
```

Esempio: metriche non disponibili (es. sensori non leggibili):

```json
{
  "schema": 1,
  "host": "DESKTOP-PC",
  "time": "2026-12-16T22:30:00Z",
  "cpu": { "name": null, "usage": null, "temp": null },
  "gpu": { "name": null, "usage": null, "temp": null, "tempKind": null },
  "issues": ["cpu_usage_unavailable", "cpu_temp_unavailable", "gpu_usage_unavailable", "gpu_temp_unavailable"]
}
```

## 5. Errori e classificazione lato client

| Situazione | Comportamento host | Stato mostrato dal widget (Fase 4) |
|---|---|---|
| Token mancante/errato quando richiesto | `401 Unauthorized` | errore di autenticazione / risposta inattesa |
| Percorso sconosciuto | `404 Not Found` | risposta inattesa |
| Metodo diverso da `GET` | `405 Method Not Allowed` (`Allow: GET`) | risposta inattesa |
| Errore interno | `5xx` | risposta inattesa / host irraggiungibile |
| Corpo non JSON o campi di tipo errato | — | risposta inattesa |
| `schema` diverso da `1` | — | schema non supportato |
| Certificato non attendibile / SAN errato / TLS fallito | — | errore TLS |
| Timeout, host spento, rete assente | — | host non raggiungibile |
| `401` | — | autenticazione fallita / risposta inattesa |

Regole del parser (condivise da host Core e widget):

1. JSON non valido, radice non oggetto, campi obbligatori mancanti o di tipo errato, `usage` fuori da `[0, 100]`, temperature fuori da `[-50, 200]`, `tempKind` non riconosciuto, `host` vuoto o `time` non valido → **risposta non valida**.
2. `schema` presente ma intero diverso da `1` → **schema non supportato** (distinto dalla risposta non valida).
3. `issues` mancante → lista vuota; codici sconosciuti tollerati e conservati.
4. Se `gpu.temp` è `null`, `gpu.tempKind` viene normalizzato a `null`; se `gpu.temp` è presente, `gpu.tempKind` deve essere `core` o `hotspot`.

## 6. Versionamento

- `schema` è un intero: cambiamenti incompatibili (rimozione/rinomina campi, cambio di significato) incrementano lo schema. Aggiunte opzionali retrocompatibili possono restare nello schema 1; i client ignorano campi e codici `issues` sconosciuti.
- Il widget considera supportato solo lo schema `1`; per altri valori mostra lo stato "schema non supportato".

## 7. Fake host HTTPS (`tools/fake_host.py`)

Server HTTPS di sviluppo e test, solo libreria standard Python, senza dipendenze esterne. Serve lo stesso contratto dell'host reale:

```bash
# Avvio con certificati forniti (PEM)
python3 tools/fake_host.py --host 127.0.0.1 --port 8765 --cert server.crt --key server.key

# Avvio con CA e certificato di test temporanei generati con OpenSSL:
# stampa il percorso della CA pubblica da usare come trust store nei test
python3 tools/fake_host.py --port 0 --scenario cpu-missing

# Stampa solo il corpo /v1/stats dello scenario e termina
python3 tools/fake_host.py --scenario ok --once
```

Opzioni:

- `--host` (default `127.0.0.1`), `--port` (default `8765`; `0` = porta effimera, stampata su stdout).
- `--cert` / `--key`: certificato e chiave server PEM. Se omessi vengono generati certificati di test temporanei con `openssl` (CA + server con SAN `IP:127.0.0.1` e `DNS:localhost`); il percorso della CA pubblica è stampato su stdout.
- `--scenario`: `ok` (default), `cpu-missing` (CPU `temp: null` + `cpu_temp_unavailable`), `nulls` (tutte le metriche `null` con i quattro codici), `invalid-json`, `unknown-schema` (`schema: 2`), `server-error` (`500`).
- `--token TOKEN`: se impostato, `/v1/health` e `/v1/stats` richiedono `Authorization: Bearer TOKEN` e rispondono `401` in caso contrario.
- `--delay SECONDI`: ritardo aggiuntivo prima di rispondere a `/v1/stats` (per test di timeout).
- `--once`: stampa il corpo JSON dello scenario (per `/v1/stats`) ed esce senza avviare il server.

Endpoint e metodi sono gli stessi del contratto: `GET /v1/health`, `GET /v1/stats`; altri percorsi `404`, altri metodi `405`; solo HTTPS (TLS ≥ 1.2). I test del fake host sono in `tools/test_fake_host.py`.
