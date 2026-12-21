# Phase 4 Report — HomeCanvas “PC stats” widget (#21)

- **Date:** 19/12/2026
- **Issue:** #21 — `Fase 4: widget completo, cache e stati di errore` (“Phase 4: complete widget, cache and error states”)
- **Branch:** `fase-4/widget-homecanvas`
- **Status:** implementation and automated tests completed on the pinned `app-ref` checkout; onboarding, actionable messages and single-file Custom widget variant completed in issue #24 (`docs/fase-4-onboarding-report.md`).
- **Scope:** complete `dms1e4_pc_stats` add-on (descriptor, options, HTTPS client, polling only while visible, LRU cache, distinct states, 2×2/3×2/4×3 layout, fake HTTPS host tests and screenshot). No changes to host, firewall, PawnIO/HVCI or repository visibility.

## 1. What was implemented

- **Descriptor and options:** name “PC stats”, icon 🖥️, Home lab category, `network` permission, default 3×3, minimum 2×2, `fitsItself: true`, `minApp: 2.1.1` (app tested 2.1.1+14). Options `address`, `name`, `refresh` (2/3/5/10 s, default 2) and `token` (`OptionKind.secret`, empty if not required).
- **Address:** HTTPS only to a private IPv4 address (RFC1918 or loopback for the local fake host) with a valid explicit port; HTTP, hostnames, public IPs, credentials, paths, queries, fragments and invalid ports are rejected.
- **HTTP client:** HomeCanvas `httpClient()` with 2 s connection timeout, 4 s response timeout and `followRedirects: false`; fixed path `GET /v1/stats`; Bearer token only if the option is not empty; no token logging; the internally created client is closed.
- **Polling:** no requests in `build`; timer managed with `PauseWhenHidden`/`ShownTimers`; requests suspended when the tile is hidden and immediate fetch when it reappears or on address/token change.
- **Cache:** shared in-memory LRU cache, up to 16 destinations, keyed only on the normalized address (no token in cache). The last valid data stays fresh for 30 s; beyond that threshold it is shown dimmed (opacity 0.55) with explicit age (“Last data: N s ago”), without being presented as updated. An error does not delete the last valid data.
- **Distinct states:** missing configuration, invalid address, initial read, valid data, missing metric (`n/d`), TLS error, unreachable host/timeout, `401` authentication error, unexpected response, unsupported schema and invalid response. Colour thresholds use HomeCanvas theme `StatusColours` and distinguish core and hotspot (75/85 °C vs 90/100 °C).
- **Layout:** adaptive for 2×2, 3×2 and 4×3 in the Glass theme, with truncated names, `FittedBox` and dimming of old data; no overflow even with enlarged text.
- **Screenshot:** regenerated with HomeCanvas `tool/addon_shots_test.dart` from only the `preview` declared in the widget (960×600 PNG, 29,506 bytes), without real addresses, names or tokens.

## 2. Added tests

- `test/dms1e4_pc_stats_test.dart`: descriptor and options, address validation, HomeCanvas client (2/4 s timeout, redirects disabled, fixed path, optional Bearer), error classification, core/hotspot thresholds, age formatting, LRU cache with 16 destinations and 30 s freshness, tile states, polling only while visible and immediate resume, respect of `refresh`, missing metric, error preserving the last valid data and recovery, dimming with age, cross-tile cache, destination change, token never shown, layout 2×2/3×2/4×3 at text scale 1.0/1.6/2.0 and error banner at text 2.0.
- `test/pc_stats_fake_host_test.dart`: real HTTPS tests against `tools/fake_host.py` with temporary certificates generated via OpenSSL (outside the repository, removed at the end of the test): complete response, `null`, `cpu_temp_unavailable`, invalid JSON, unknown schema, response timeout, untrusted CA, host offline, valid/wrong/missing token, recovery, cache and LRU limits. The token used in tests is a dummy value created only for the fake host, never printed nor present in screenshots or the repository.
- `test/pc_stats_api_test.dart`: parser tests for the contract already present, unchanged.

## 3. Checks performed

Local Windows environment: Flutter 3.47.7 (Dart 3.13.5), HomeCanvas at `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14), Python 3.13.17 and OpenSSL for the fake host.

| Check | Result |
|---|---|
| `dart format` on widget files | ok |
| `flutter analyze --no-pub --no-fatal-infos --no-fatal-warnings lib/dashboard/widgets/custom test/addons` | **No issues found** |
| `flutter test --no-pub test/addons test/editor_schema_test.dart` | **62 test superati** (“62 tests passed”; 2 `editor_schema_test` tests skipped by the HomeCanvas check because the other catalogue add-ons are not present in the local checkout) |
| `python3 tools/catalogue.py check` | **Nothing to put right**; only expected warning: `network` permission used |
| `python3 tools/catalogue.py check --app <HomeCanvas app-ref>` | **Nothing to put right** |
| `python3 tools/test_catalogue.py` | **20 test superati** (“20 tests passed”) |
| `python3 tools/test_fake_host.py` | **8 test superati** (“8 tests passed”) |
| `tool/addon_shots_test.dart` with `ADDON_SHOTS=dms1e4_pc_stats` | screenshot regenerated (960×600) |

## 4. Notes and follow-up

- **#24:** completed on 19/12/2026: actionable messages/onboarding, `cpu_temp_unavailable` note, manual `/v1/health` check and single-file Custom widgets variant verified on `app-ref` (`docs/fase-4-onboarding-report.md`).
- **#26:** end-to-end verification on the Pi and on the real network of the widget built in HomeCanvas.
- **#22:** CPU temperature remains `null` with `cpu_temp_unavailable` until it is closed with the dedicated PawnIO ACL and explicit user confirmation; the widget shows `n/d` without false alarms.
- The repository remains private; no release, visibility change or HomeCanvas catalogue PR.
