# API contract — PC stats (schema 1)

Shared contract between the Windows host (`host/`) and the HomeCanvas widget `dms1e4_pc_stats` (`widgets/dms1e4_pc_stats/`). Reference: `PIANO_PC_STATS.md`, sections 3 and 4.

## 1. Transport and security

- **HTTPS only** on the local network, RFC 1918 private IPv4 only, default port `8765`. No HTTP listener or fallback. The widget's `parsePcStatsAddress` accepts only HTTPS with an explicit port and an IPv4 address in `10.0.0.0/8`, `172.16.0.0/12` or `192.168.0.0/16`; loopback `127.0.0.0/8`, link-local `169.254.0.0/16`, public addresses, hostnames, IPv6/IPv4-mapped forms, obfuscated forms, credentials, path, query, fragment and non-explicit ports are rejected even outside tests (#61).
- The server certificate must be valid for the IP address used by the widget (Subject Alternative Name `IP:<address>`), with EKU `serverAuth`, `basicConstraints CA:FALSE`, `keyUsage digitalSignature`/`keyEncipherment` and an RSA key ≥2048 bits (or ECDSA ≥256).
- **Certificate pinning (#57, host #58):** the PC creates a self-signed server certificate for its private IP (397 days by default), keeps it byte-for-byte while valid even near expiry, and regenerates it only when missing/invalid, when the IP/SAN changes or on explicit `-RenewCertificate`; every regeneration changes the SHA-256 fingerprint. `install.ps1`, `-Verify` and the wizard print `Certificate fingerprint (SHA-256): <64 lowercase hex>` ready to paste. The widget trusts only the PC's leaf certificate whose SHA-256 fingerprint matches the **Certificate fingerprint (SHA-256)** option (`fingerprint`, 64 hex characters; uppercase/lowercase, colons and spaces are normalized). The client validates the pin during the TLS handshake using `SecurityContext(withTrustedRoots: false)` and `badCertificateCallback`, comparing host, port and `sha256(cert.der)` before any HTTP request or bearer token is sent. There is no system trust store fallback, no `validateCertificate` check after sending headers, and no callback accepting arbitrary certificates. A missing or invalid fingerprint is a configuration error with no network request; a certificate/pin mismatch is a distinct TLS error. No CA is generated or installed on the panel.
- **One client per tile (#61):** the widget tile owns a single pinned `Dio`/`HttpClient` for its lifetime and reuses it for polling `/v1/stats` and manual **Check connection** `/v1/health`; it recreates the client only when the normalized address or fingerprint changes and closes it in `dispose`. Token and refresh changes reuse the client; standalone calls without an injected client create and close a temporary one. `pc_stats_api.dart` is only the pure Dart parser/validator of the schema 1 JSON contract (no HTTP, Flutter, Dio or HomeCanvas imports); HTTP, TLS pinning, timeouts and the optional Bearer header are in `dms1e4_pc_stats.dart` (#60).
- Client timeouts: connect 2 s, response 4 s. Redirects are not followed (`followRedirects: false`): a 3xx response is an unexpected-response error.
- Fixed paths, no query string, no credentials in the URL. The client queries only `/v1/health` and `/v1/stats`.
- The service exposes no remote control, history, telemetry or cloud. There are no other endpoints.
- **Host implementation (Phase 3, #20; self-signed certificate #58; keep-alive #61):** minimal HTTPS/1.1 listener on `TcpListener` + `SslStream`, only the configured private IPv4 and TLS 1.2/1.3; HTTP/1.1 keep-alive with one request at a time per connection (`Connection: keep-alive` by default, `Connection: close` honoured; errors close the connection), headers within 8 KiB, `Content-Length` absent or `0`, no `Transfer-Encoding`; limits of at most 16 concurrent connections, 64 requests per connection, 15 s keep-alive idle timeout, 10 s handshake/request timeout and 5 min maximum connection lifetime. Already-read pipelined bytes are bounded and processed sequentially after the current response. The server certificate is self-signed with SAN `IP:<listen IP>`, EKU `serverAuth`, `basicConstraints CA:FALSE`, `keyUsage digitalSignature`/`keyEncipherment` and an RSA 2048-bit key; the host validates it at startup (non-CA, SAN, EKU, keyUsage, validity, key size). `install.ps1 -Verify` validates the certificate without a CA and checks `/v1/health` with a TLS callback pinned to the certificate's SHA-256 and SAN; the widget pins the same fingerprint. The configuration in `%ProgramData%\HomeCanvasPcStats\config.json` contains `listenAddress`, `port` and `tokenRequired`; if `tokenRequired` is `true`, a missing or corrupted `token.json` produces a startup error or `500`, never disabling authentication. Host tests verify that sequential HTTP requests reuse one TLS handshake and that keep-alive header, idle-timeout and max-requests limits hold. Real verification on the target and sanitized evidence in `docs/fase-3-report.md` and `docs/fase-6-host-cert-pinning-report.md`.

## 2. Authentication

- The bearer token is **optional** in v1 (additional defense; HTTPS and the firewall restricted to the panel IP remain mandatory).
- If the token is configured on the host, **both** endpoints require the header:

  ```http
  Authorization: Bearer <token>
  ```

  Without the header, with a different scheme or with a wrong token, the host responds `401 Unauthorized` (with `WWW-Authenticate: Bearer`). Token comparison is constant-time on the host.
- If the token is not configured on the host, the endpoints do not require `Authorization`; the widget omits the header when the `token` option is empty.
- The host stores only a salted hash (`token.json`, `algorithm: "sha256-salted"`, `salt` and `hash` in base64) and re-reads the file on every request: after `--rotate-token` the previous token is rejected immediately, without restarting the service. The new token is shown only once by the CLI.
- The token must never be put in URLs, query strings, logs, error messages, screenshots or repositories. HomeCanvas masks it in the editor but saves it in plain text in its own configuration.

## 3. `GET /v1/health`

Response `200 OK`, `Content-Type: application/json; charset=utf-8`:

```json
{"status": "ok", "version": "0.2.0"}
```

| Field | Type | Notes |
|---|---|---|
| `status` | string | `"ok"` when the service is ready to respond |
| `version` | string | host service version (semver `MAJOR.MINOR.PATCH`; in the 0.2.0 package it is `0.2.0`) |

- No hostname, no hardware data, no network or configuration information.
- Intended to verify reachability, TLS and authentication without sampling sensors.
- The widget uses it for the manual **Check connection** check in error states with a valid address: it starts only at the user's tap, not in `build`, does not start from a hidden tile, reuses the tile-owned pinned TLS client and does not affect polling/cache. The host-side check remains `install.ps1 -Verify` (#23).
- Errors: `401` if the token is required and missing/wrong; `404` for other paths; `405` for methods other than `GET`.

## 4. `GET /v1/stats` — schema 1

Response `200 OK`, `Content-Type: application/json; charset=utf-8`, JSON object:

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

### Fields

| Field | Type | Required | Description and validation |
|---|---|---|---|
| `schema` | integer | yes | Schema version. For this contract it must be `1`; any other value is **unsupported schema**. |
| `host` | string | yes | PC name, non-empty (max 255 characters). |
| `time` | string | yes | Sampling instant in UTC, ISO 8601 format `YYYY-MM-DDTHH:MM:SSZ` (e.g. `2026-12-16T22:30:00Z`). |
| `cpu` | object | yes | CPU metrics (see below). |
| `gpu` | object | yes | GPU metrics (see below). |
| `issues` | array of strings | no (default `[]`) | Short codes for missing or invalid metrics. An unknown code is ignored by the client (future compatibility). |

#### `cpu` object

| Field | Type | Notes |
|---|---|---|
| `name` | string \| null | CPU model; `null` if it cannot be determined. |
| `usage` | number \| null | CPU usage as a percentage, range `[0, 100]`; `null` if unavailable (e.g. first baseline after startup/wake). |
| `temp` | number \| null | CPU temperature in °C, range `[-50, 200]`; `null` if unavailable. With PawnIO installed separately and device ACL set by `install.ps1` (full access only to SYSTEM, Administrators and the virtual service account), the service reads CPU sensors with least privilege; if the device is missing or inaccessible, it returns `null` with `cpu_temp_unavailable`. |

#### `gpu` object

| Field | Type | Notes |
|---|---|---|
| `name` | string \| null | GPU model; `null` if it cannot be determined. |
| `usage` | number \| null | GPU usage as a percentage, range `[0, 100]`: maximum across the adapter's physical engines (LHM or PDH `GPU Engine` fallback filtered by DXGI LUID); `null` if unavailable. |
| `temp` | number \| null | GPU temperature in °C, range `[-50, 200]`; `null` if unavailable. |
| `tempKind` | `"core"` \| `"hotspot"` \| null | GPU temperature type: `core` (preferred) or `hotspot`/junction. It must be `core` or `hotspot` when `temp` is present and `null` when `temp` is `null`; values other than `core`/`hotspot`/`null` make the response invalid. |

All keys marked as required must be present; nullable numeric values may be `null` but the key must not be omitted. Additional unknown properties are ignored (future compatibility). Numbers must be finite (JSON does not allow `NaN`/`Infinity`).

### `null` and `issues` semantics

- `null` means **data unavailable**: it must never be replaced with `0` or an estimate.
- An unavailable metric does not invalidate the whole response: the other fields remain valid.
- `issues` lists short, stable codes; order is not significant.

| Code | Meaning |
|---|---|
| `cpu_usage_unavailable` | CPU usage cannot be computed (baseline not ready or read error). |
| `cpu_temp_unavailable` | CPU temperature unavailable: missing sensor or PawnIO device not installed, not accessible or with ACL not configured for the service account. The widget shows `n/a` with the simple British English `CPU temperature unavailable` note and keeps the code and technical detail in its tooltip; the code remains in `issues` in the API payload. |
| `gpu_usage_unavailable` | GPU usage unavailable: no LHM sensor and PDH fallback failed or adapter not identified. |
| `gpu_temp_unavailable` | GPU temperature unavailable: no usable LHM sensor. |

Example: CPU temperature unavailable (missing sensor or inaccessible PawnIO device):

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

Example: metrics unavailable (e.g. unreadable sensors):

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

## 5. Errors and client-side classification

| Situation | Host behavior | State shown by the widget (Phase 4) |
|---|---|---|
| Missing/wrong token when required | `401 Unauthorized` | authentication error / unexpected response |
| Unknown path | `404 Not Found` | unexpected response |
| Method other than `GET` | `405 Method Not Allowed` (`Allow: GET`) | unexpected response |
| Internal error | `5xx` | unexpected response / host unreachable |
| Non-JSON body or wrong field types | — | unexpected response |
| `schema` other than `1` | — | unsupported schema |
| Certificate fingerprint missing or invalid | — | configuration error (no network request) |
| Certificate does not match the pinned SHA-256 fingerprint / TLS failure | — | TLS error |
| Timeout, host off, network down | — | host unreachable |
| `401` | — | authentication failed / unexpected response |

Parser rules (shared by host Core and widget; `pc_stats_api.dart` is the widget's pure Dart parser with no HTTP/Flutter/Dio imports, while HTTP/pinning live in `dms1e4_pc_stats.dart`):

1. Invalid JSON, root not an object, missing or wrong-typed required fields, `usage` outside `[0, 100]`, temperatures outside `[-50, 200]`, unrecognized `tempKind`, empty `host` or invalid `time` → **invalid response**.
2. `schema` present but integer other than `1` → **unsupported schema** (distinct from invalid response).
3. Missing `issues` → empty list; unknown codes tolerated and preserved.
4. If `gpu.temp` is `null`, `gpu.tempKind` is normalized to `null`; if `gpu.temp` is present, `gpu.tempKind` must be `core` or `hotspot`.

## 6. Versioning

- `schema` is an integer: incompatible changes (removing/renaming fields, changing meaning) increment the schema. Backward-compatible optional additions may stay in schema 1; clients ignore unknown fields and `issues` codes.
- The widget considers only schema `1` supported; for other values it shows the "unsupported schema" state.

## 7. Fake host HTTPS (`tools/fake_host.py`)

Development and test HTTPS server, Python standard library only, no external dependencies. It serves the same contract as the real host:

```bash
# Start with provided certificates (PEM) on a local RFC 1918 private address
python3 tools/fake_host.py --host 192.168.1.213 --port 8765 --cert server.crt --key server.key

# Start on the auto-detected local RFC 1918 private IPv4 address with a
# temporary self-signed leaf certificate (SAN IP:<that address>) generated
# with OpenSSL; stdout prints fingerprint=<SHA-256 hex> to pin in tests
python3 tools/fake_host.py --port 0 --scenario cpu-missing

# Print only the /v1/stats body for the scenario and exit
python3 tools/fake_host.py --scenario ok --once
```

Options:

- `--host` (default: the first active local RFC 1918 IPv4 address in `10/8`, `172.16/12` or `192.168/16`; pass `--host <private IPv4>` to choose a specific address), `--port` (default `8765`; `0` = ephemeral port, printed to stdout). Loopback is not accepted by the widget's production address validation, so the fake host and real-TLS tests use an RFC 1918 address; if none is available the tests are skipped with a clear reason.
- `--cert` / `--key`: server certificate and key in PEM format. If omitted, temporary self-signed leaf certificates are generated with `openssl` with SAN `IP:<host>` (host must be an RFC 1918 IPv4 address); the SHA-256 fingerprint of the DER leaf certificate is printed as `fingerprint=<hex>` on stdout (also printed when `--cert` is provided).
- `--scenario`: `ok` (default), `cpu-missing` (CPU `temp: null` + `cpu_temp_unavailable`), `nulls` (all metrics `null` with the four codes), `invalid-json`, `unknown-schema` (`schema: 2`), `server-error` (`500`).
- `--token TOKEN`: if set, `/v1/health` and `/v1/stats` require `Authorization: Bearer TOKEN` and respond `401` otherwise.
- `--delay SECONDS`: additional delay before responding to `/v1/stats` (for timeout tests).
- `--request-log FILE`: append one sanitized JSON line per HTTP request (`method`, `path`, `hasAuthorization` boolean; never header values or the token), used by tests to confirm that a rejected handshake sends no request or token.
- `--once`: prints the JSON body of the scenario (for `/v1/stats`) and exits without starting the server.

Endpoints and methods are the same as in the contract: `GET /v1/health`, `GET /v1/stats`; other paths `404`, other methods `405`; HTTPS only (TLS ≥ 1.2). Fake host tests are in `tools/test_fake_host.py`.
