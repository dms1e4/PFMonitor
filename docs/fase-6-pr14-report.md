# Phase 6 report — PR #14 review fixes: British English l10n, certificate pinning and Windows provenance

- **Date:** 21/12/2026
- **Issues:** #56 (British English strings and `tr()` keys), #57 (leaf-certificate fingerprint pinning), #59 (where the Windows side comes from and what it installs)
- **Branch:** `fase-6/pr14-english-pinning-provenance` (created from updated `main` at `6dca031`, after PR #55 / issue #29)
- **Status:** implemented and verified locally against the pinned HomeCanvas `app-ref` (`9e3b4403e61d722f379c78db761808f8e75b4a03`); sanitized evidence below. No host, API contract or CI workflow changes.
- **References:** [`widgets/dms1e4_pc_stats/`](../widgets/dms1e4_pc_stats/), [`exports/dms1e4_pc_stats_custom.dart`](../exports/dms1e4_pc_stats_custom.dart), [`tools/fake_host.py`](../tools/fake_host.py), [`tools/export_custom_widget.py`](../tools/export_custom_widget.py), [`README.md`](../README.md), [`docs/install.md`](install.md), [`docs/api.md`](api.md), [`docs/development.md`](development.md), [`docs/package.md`](package.md).

## 1. Changes

### #56 — British English and HomeCanvas l10n

- Imported `package:home_canvas/l10n/l10n.dart`; every visible tile string and dynamic value now goes through `tr('widget.dms1e4_pc_stats.<key>', '<British English>', {placeholders})`, including loading, configuration, HTTP/TLS/auth/timeout/unreachable/schema/invalid-response errors, `Check connection`/`Checking connection…`, connection result, CPU/GPU labels, temperature tooltips, accessibility `Semantics` labels (`usage`), age formatting (`now`, `5 s ago`, `5 min ago`, `5 h ago`, `5 d ago`), updated/last-data labels, `n/a` and `cpu_temp_unavailable` note/tooltip. Age and HTTP/connection messages use stable placeholders (`{n}`, `{age}`, `{status}`, `{version}`).
- Missing/invalid fingerprint states are distinct configuration states (`fingerprintMissing`/`fingerprintInvalid`) with actionable messages and no network request. Missing metrics and CPU temperature without PawnIO show `n/a` and `cpu_temp_unavailable` with no false alarm.
- Descriptor name, description, options (labels/help/choices), and preview are British English; preview line is `Updated now`. Comments/doc comments in `dms1e4_pc_stats.dart`, `pc_stats_api.dart` and the widget tests are English; parser exception messages are English too (internal only; API schema/issue codes/option keys unchanged).
- Widget tests now assert British English messages, no Italian visible strings, `tr()` key/placeholder behaviour with `L10n.debugUse`, descriptor help/links, preview text and errors.

### #57 — Certificate fingerprint pinning

- New option `fingerprint` labelled **Certificate fingerprint (SHA-256)**, default empty. `normalizePcStatsFingerprint` accepts upper/lower case, `:` and whitespace, returns 64 lowercase hex characters, and rejects missing/invalid values (anything not 64 hex after removing `:` and whitespace).
- `pcStatsHttpClient(Uri base, String pin)` uses HomeCanvas `httpClient()` (2/4 s timeouts, redirects disabled) and an `IOHttpClientAdapter` whose `HttpClient` uses `SecurityContext(withTrustedRoots: false)` and a `badCertificateCallback` that accepts only `host == base.host`, `port == base.port`, and `sha256.convert(cert.der) == pin` during the TLS handshake. No `validateCertificate`, no accept-all callback, no system trust-store fallback, no CA/`install-panel-ca.sh`/trust-store references in the widget.
- Address and fingerprint are validated before any client creation or request (also for `fetchPcStatsHealth`/`Check connection`). Fingerprint changes invalidate in-flight requests/health checks and trigger a fresh request. Missing/invalid fingerprint shows a configuration message and does not invoke fetchers or network.
- TLS message: `The PC's certificate doesn't match the fingerprint in this tile's settings. Copy the SHA-256 fingerprint shown by install.ps1 or the PFMonitor wizard at https://github.com/dms1e4/PFMonitor.` No reference to CA installation on the panel.
- `tools/fake_host.py` now generates a self-signed leaf certificate with SAN `IP:<host>` (default `IP:127.0.0.1`), prints `fingerprint=<SHA-256 hex>` on startup, and supports a sanitized `--request-log` (method/path/`hasAuthorization` boolean only, never token values). Python and Dart tests cover self-signed leaf/SAN/fingerprint, pinned success, uppercase/colon/spaced normalization, impostor certificate, wrong pin, missing/invalid fingerprint, host/port mismatch, token handling and delayed/offline scenarios. Request logs prove zero HTTP requests/tokens reach rejected hosts.
- `tools/export_custom_widget.py` validates the single-file export imports `package:crypto`/`package:dio/io.dart`, uses `SecurityContext(withTrustedRoots: false)` + `badCertificateCallback` + `sha256.convert(cert.der)`, and contains neither `validateCertificate` nor `install-panel-ca.sh`.

### #59 — Windows provenance and PC-side disclosure

- `addon.json` description (397 characters, within the 400 limit) and `DashboardWidgetType.description` now state: `https://github.com/dms1e4/PFMonitor`; Windows service `HomeCanvasPcStats`; firewall rule limited to the panel IP; optional third-party kernel driver PawnIO for CPU temperature (separate, explicit consent, verified hash/version/signature); without PawnIO CPU temperature is `n/a` with `cpu_temp_unavailable`; tile sizes 2x2 up/3x3 recommended.
- Help texts for `Address`, `Token` and the new `Certificate fingerprint (SHA-256)` include the repository URL and explain host provenance/service/firewall/optional PawnIO or where to copy the fingerprint. Tile messages that mention `install.ps1`/`--rotate-token`/PawnIO are British English and name the PFMonitor repository; no automatic PawnIO download/install is implied.
- `README.md`, `docs/install.md`, `docs/api.md`, `docs/development.md` and `docs/package.md` were updated for pinning/fingerprint, British English strings, `n/a`, the repository link, service/firewall/PawnIO disclosure and widget version `0.5.0`. `addon.json` version bumped once from `0.4.1` to `0.5.0`.
- Single-file export regenerated (`exports/dms1e4_pc_stats_custom.dart`, 94,218 bytes); screenshot regenerated from the English preview (`widgets/dms1e4_pc_stats/screenshot.png`, 960×600, 29,491 bytes, no token).

## 2. Verification evidence (sanitized)

| Check | Result |
|---|---|
| `python3 tools/catalogue.py check --app .app` (pinned `app-ref`) | **PASS** — 1 add-on checked, no errors (description 397 <= 400); note for maintainer: permission `network` |
| `python3 tools/test_catalogue.py` | **PASS** — 20/20 |
| `python3 tools/test_fake_host.py` | **PASS** — 10/10 (self-signed leaf, SAN `IP:127.0.0.1`, fingerprint, sanitized request log, token/scenarios) |
| `python3 tools/export_custom_widget.py --check` | **PASS** — current and valid, 94,218 bytes |
| `python3 tools/test_export_custom_widget.py` | **PASS** — 7/7 |
| `python3 tools/test_build_package.py` | **PASS** — 10/10 |
| `flutter analyze --no-pub --no-fatal-infos --no-fatal-warnings lib/dashboard/widgets/custom test/addons` | **PASS** — No issues found |
| `flutter test --no-pub test/addons/dms1e4_pc_stats` | **PASS** — 104/104 tests passed |
| `L10N_WRITE=1 flutter test --no-pub test/l10n_source_test.dart --plain-name 'the source pack lists every string in the app'` | **PASS** — source pack written; **47** `widget.dms1e4_pc_stats.*` keys present in `.app/l10n/en-GB.arb` (including 5 option keys for `fingerprint`) |
| `flutter analyze` on full staged widget/addons set (earlier run) | **PASS** — No issues found |
| Screenshot preview regeneration (`tools/shots.sh dms1e4_pc_stats`) | **PASS** — 960×600 PNG, 29,491 bytes, no token |

Extracted key examples (sanitized):
- `widget.dms1e4_pc_stats.checkConnection = Check connection`
- `widget.dms1e4_pc_stats.updated = Updated {age}`
- `widget.dms1e4_pc_stats.tlsError = The PC's certificate doesn't match the fingerprint in this tile's settings...`
- `widget.dms1e4_pc_stats.option.fingerprint.label = Certificate fingerprint (SHA-256)`
- `widget.dms1e4_pc_stats.description = ... https://github.com/dms1e4/PFMonitor ... HomeCanvasPcStats ... PawnIO ... n/a, cpu_temp_unavailable ...`

Notes:
- The full `test/l10n_source_test.dart` file also contains an unrelated pack-metadata check that fails on the pre-existing `assets/l10n/people/cy.arb` (`@@x-ai-created` missing) in the local app checkout; the source-pack extraction test above passes and is the check for these keys.
- The HomeCanvas-Widgets #15 callback check is not present in the cloned catalogue tooling used here; the implementation uses only the maintainer's allowed `withTrustedRoots: false` + `badCertificateCallback` hook (no `validateCertificate`, no accept-all callback), so it is ready for that check when available.
- No tokens, private keys, private certificates, personal paths or LAN secrets are included in the repository changes or this report; only dummy test values (`test-only-fake-token`, test fingerprints) appear in tests.

## 3. Acceptance criteria

- [x] No visible Italian strings in tile, settings/help, messages, tooltips or preview; British English throughout; all dynamic strings use stable `widget.dms1e4_pc_stats.*` `tr()` keys with consistent placeholders; static descriptor strings extracted into HomeCanvas source pack.
- [x] Comments/doc comments and parser messages in English; identifiers, JSON schema, issue codes, option keys and behavior preserved apart from the new `fingerprint` option and pinning.
- [x] Widget tests/parser tests pass on pinned `app-ref`; `flutter analyze` clean; `catalogue.py check --app` clean; single-file export updated and verified.
- [x] Missing/invalid fingerprint yields an actionable configuration state without network requests; host/port/fingerprint checked during the handshake; wrong/impostor certificates fail with TLS state and zero requests/tokens; no system trust store / CA install / `validateCertificate`.
- [x] Description/help contain `https://github.com/dms1e4/PFMonitor` and clearly disclose Windows service, firewall rule and optional third-party PawnIO kernel driver (consent/verification, `n/a` without it); no silent PawnIO download/install, HVCI/blocklist untouched, service non-administrator, firewall restricted.
- [x] `addon.json` version bumped once to `0.5.0`; export/screenshot regenerated; README/guide/API/development/package docs aligned.
- [x] Italian translation of the widget keys remains tracked upstream as non-blocking follow-up #62.
