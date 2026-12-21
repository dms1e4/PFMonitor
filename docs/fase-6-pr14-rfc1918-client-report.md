# Phase 6 report — PR #14 review follow-ups: RFC 1918 only, one client per tile, host keep-alive, preview and parser description (#60, #61)

- **Date:** 21/12/2026
- **Issues:** #61 (only RFC 1918 addresses and one HTTP client per tile closed in `dispose`), #60 (British English preview/screenshot with `°C` fully visible and pure-parser description for `pc_stats_api.dart`)
- **Note:** issue #62 is the separate non-blocking upstream Italian translation follow-up in HomeCanvas (`assets/l10n/people/it.arb`); it is not part of this repository branch.
- **Branch:** `fase-6/pr14-rfc1918-client` (created from updated `main` at `0c818a5`)
- **Status:** implemented and verified locally against the pinned HomeCanvas `app-ref` (`9e3b4403e61d722f379c78db761808f8e75b4a03`); no API/payload, permission or security weakening changes.
- **References:** [`widgets/dms1e4_pc_stats/`](../widgets/dms1e4_pc_stats/), [`exports/dms1e4_pc_stats_custom.dart`](../exports/dms1e4_pc_stats_custom.dart), [`tools/fake_host.py`](../tools/fake_host.py), [`tools/test_fake_host.py`](../tools/test_fake_host.py), [`host/HomeCanvasPcStats/Hosting/HttpsApiServer.cs`](../host/HomeCanvasPcStats/Hosting/HttpsApiServer.cs), [`docs/api.md`](api.md), [`docs/development.md`](development.md), [`docs/install.md`](install.md), [`docs/package.md`](package.md), [`README.md`](../README.md).

## 1. Changes

### #61 — RFC 1918 only, one client per tile, host keep-alive

- `_isPrivateIpv4`/`parsePcStatsAddress` accept only HTTPS with an explicit port and an IPv4 address in `10.0.0.0/8`, `172.16.0.0/12` or `192.168.0.0/16`; loopback `127.0.0.0/8` is rejected everywhere, together with link-local `169.254.0.0/16`, public addresses, hostnames, IPv6/IPv4-mapped forms, obfuscated IPv4 forms (`127.1`, `0x7f.0.0.1`, decimal), credentials, path, query, fragment and non-explicit ports. Tests cover accepted RFC 1918 boundary addresses and the loopback/bypass rejection cases; the previous acceptance of `https://127.0.0.1:8765` was removed.
- `tools/fake_host.py` now auto-detects the first active local RFC 1918 IPv4 address (standard library only: hostname/interface discovery, Linux ioctl, Windows `ipconfig` fallback) for its default `--host` and generated self-signed leaf certificate SAN; `generate_test_certs` rejects non-RFC-1918 hosts such as loopback and prints the SHA-256 fingerprint as before. `tools/test_fake_host.py`, `widgets/dms1e4_pc_stats/test/pc_stats_fake_host_test.dart` and the documentation use the local RFC 1918 address and matching SAN; if no RFC 1918 address is available the tests are skipped with a clear reason (production validation never falls back to loopback). The handshake-only host/port mismatch test instantiates `pcStatsHttpClient` directly with an RFC 1918 wrong base host, documented in the test.
- `PcStatsTile` owns a single pinned `Dio` client created lazily per validated normalized address/fingerprint pair (`clientFactory` default `pcStatsHttpClient`, 2/4 s timeouts, `followRedirects: false`, certificate pinning). The same client is reused for polling `/v1/stats` and manual **Check connection** `/v1/health`; token/refresh changes reuse it; address/fingerprint changes or invalid configuration close the previous client with `close(force: true)` and create no client for invalid configuration; `dispose` closes the client. `_requestId`, `_inFlight`, `_healthRequestId` and cache/polling behaviour are preserved. Existing `fetcher`/`healthFetcher` test seams still bypass client creation; new tests with an injected recording adapter verify one client created across polling and health checks, reuse on token/refresh/normalized-fingerprint changes, recreation on address/fingerprint changes with old-client closure, no client for invalid config/injected fetchers, and closure with `force: true` in `dispose`. Standalone `fetchPcStats`/`fetchPcStatsHealth` calls without an injected client keep the one-off temporary client close for direct callers.
- Host listener `HttpsApiServer` now supports HTTP/1.1 keep-alive with one request at a time per connection: `Connection: keep-alive` by default, `Connection: close` honoured, errors close, bounded already-read pipelined bytes carried sequentially. Limits: headers within 8 KiB, at most 16 concurrent connections, 64 requests per connection, 15 s keep-alive idle timeout, 10 s handshake/request timeout and 5 min maximum connection lifetime; TLS 1.2/1.3, token authentication and `/v1/health`/`/v1/stats`-only rules are unchanged. `TlsHandshakeCount` exposes a test-only counter.
- Host tests added/updated: `ReusesOneTlsHandshakeAcrossSequentialHttpRequests` (5 sequential `GET /v1/health` requests with one TLS handshake), raw same-connection keep-alive + `Connection: close`, idle-timeout closure, and max-requests-per-connection closure. The widget client reuses its single client/handshake context; with host keep-alive the TLS socket can now be reused instead of only the client object.

### #60 — Preview/screenshot and `pc_stats_api.dart` description

- Preview lines remain British English (`PC stats`, `CPU  12%  ·  54 °C`, `GPU  33%  ·  61 °C`, `Updated now`) with CPU/GPU scale reduced from `0.19` to `0.10`, so the full `°C` is visible in the 960×600 preview with no fade/clipping (pixel inspection confirmed the previous `TextOverflow.fade` on the final `C` is gone). `widgets/dms1e4_pc_stats/screenshot.png` was regenerated with `tools/shots.sh dms1e4_pc_stats` on the pinned `app-ref` (960×600, 28,990 bytes, no token/address/real data) and inspected visually. Widget tests assert the exact preview lines, `°C`/`·` and the scale bound (`<= 0.10`).
- `pc_stats_api.dart` is documented everywhere as the pure Dart parser/validator of the JSON schema 1 contract with no HTTP, Flutter, Dio or HomeCanvas imports; the HTTP client (Dio, 2/4 s timeouts, `followRedirects: false`), TLS leaf-certificate pinning and optional Bearer header are attributed to `dms1e4_pc_stats.dart`. Updated `pc_stats_api.dart` header, `tools/export_custom_widget.py` comments, `docs/development.md`, `docs/api.md` and the PR #14 description (the old `parser/HTTP helper` wording was corrected to pure parser with HTTP/pinning in the widget; the permission paragraph's HTTP/TLS attribution was aligned and the stale public-CA wording removed).
- Widget version bumped once from `0.5.0` to `0.5.1` in `addon.json`; single-file export regenerated (`exports/dms1e4_pc_stats_custom.dart`, 97,714 bytes) and checked; README/install/package/development/API docs aligned; AGENTS/PIANO status notes updated.

## 2. Verification evidence (sanitized)

| Check | Result |
|---|---|
| `python3 tools/catalogue.py check --app .app` (pinned `app-ref`) | **PASS** — 1 add-on checked, no errors; only maintainer note for `network` permission |
| `python3 tools/catalogue.py check` | **PASS** — no errors |
| `python3 tools/test_catalogue.py` | **PASS** — 20/20 |
| `python3 tools/test_fake_host.py` | **PASS** — 11/11 (RFC 1918 host detection, loopback cert rejection, SAN/fingerprint, sanitized request log, scenarios, token, TLS rejection) |
| `python3 tools/export_custom_widget.py --check` | **PASS** — current and valid, 97,714 bytes |
| `python3 tools/test_export_custom_widget.py` | **PASS** — 7/7 |
| `python3 tools/test_build_package.py` | **PASS** — 10/10 |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release` | **PASS** — 30/30 (including keep-alive reuse, idle timeout, max requests tests) |
| `dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release` | **PASS** — 192/192 |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **PASS** — 21/21 |
| `flutter analyze --no-pub --no-fatal-infos --no-fatal-warnings lib/dashboard/widgets/custom test/addons` | **PASS** — No issues found |
| `flutter test --no-pub test/addons/dms1e4_pc_stats` | **PASS** — 107/107 tests passed (including new client reuse/close and preview tests, real-TLS fake host tests on local RFC 1918 address) |
| `flutter test --no-pub test/addons test/editor_schema_test.dart` | **PASS** — 109 passed, 2 skipped, no failures |
| Screenshot (`tools/shots.sh dms1e4_pc_stats`) | **PASS** — 960×600 PNG, 28,990 bytes; visual/pixel check: `CPU 12% · 54 °C` and `GPU 33% · 61 °C` fully visible including `°C` without fade, `Updated now`, no token/address |
| Host TLS handshake measurement | Sequential 5 HTTP requests over the pinned `HttpClient` completed with **1** `TlsHandshakeCount` (raw keep-alive connection also completes 2 sequential requests on one handshake before `Connection: close`) |
| `git diff --check` | **PASS** — clean |

Notes:
- The local test environment has an RFC 1918 address (`192.168.1.213`); CI runners with an active private interface will run the fake-host tests, while environments without one skip those tests with an explicit reason. No production code accepts loopback.
- The fake host remains a test/development helper and answers with `Connection: close`; the real Windows host keeps connections alive with the limits above. No API schema, JSON payload, permission or TLS/firewall/PawnIO security rule changed.
- No tokens, private keys, private certificates or personal data were added to the repository, screenshot, export or report; only dummy test fixtures/fingerprints appear in tests.

## 3. Acceptance criteria

- [x] `parsePcStatsAddress` accepts only HTTPS with explicit port and RFC 1918 IPv4; loopback, link-local, public, hostname, IPv6/IPv4-mapped, obfuscated and decorated forms rejected even outside tests.
- [x] Real-TLS/fake host tests work with an RFC 1918 address and matching self-signed SAN; skipped with a clear reason when unavailable; no loopback exception or security regression.
- [x] Tile owns one client per instance, reuses it for polling and connection check, recreates only on normalized address/fingerprint changes, closes it in `dispose`; tests demonstrate reuse/closure and no client per fetch/invalid config.
- [x] Host keep-alive evaluated and implemented with tests and documented limits; connections/headers/times/TLS guarantees preserved; handshake count measured (5 requests → 1 handshake).
- [x] Preview/screenshot British English with `°C` fully visible (no fade/clipping) and screenshot regenerated by `tools/shots.sh`; `pc_stats_api.dart` described as pure parser everywhere and PR #14 description corrected; single-file export regenerated; analyzer/tests/catalogue/export/CI checks green; no API/payload/permission changes beyond `network`.
