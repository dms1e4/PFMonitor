# Phase 4 Report — onboarding, actionable messages and single-file Custom widget (#24)

- **Date:** 19/12/2026
- **Issue:** #24 — `Fase 4: onboarding, messaggi azionabili e variante Custom widget single-file` (“Phase 4: onboarding, actionable messages and single-file Custom widget variant”)
- **Branch:** `fase-4/widget-onboarding-custom`
- **PR:** #36 — green CI checks (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility (HomeCanvas app-ref)`)
- **Status:** implementation and automated tests completed on the pinned `app-ref` checkout; ready for end-to-end verification on the Pi of Phase 5 (#26). The repository remains private.
- **Scope:** `dms1e4_pc_stats` widget (canonical multi-file) and single-file export for the HomeCanvas **Custom widgets** page, actionable messages, `cpu_temp_unavailable` note, option help texts, manual connection check on `/v1/health`, Flutter/Python tests and documentation. No changes to host, firewall, PawnIO/HVCI, repository visibility or HomeCanvas catalogue.

## 1. What was implemented

- **Generated single-file export:** `tools/export_custom_widget.py` merges the canonical sources `widgets/dms1e4_pc_stats/dms1e4_pc_stats.dart` and `pc_stats_api.dart` into `exports/dms1e4_pc_stats_custom.dart` (59,740 bytes, a single `.dart` file). The export:
  - declares `final widgetType = DashboardWidgetType(...)`, the name the HomeCanvas Custom widgets page looks for with `CodeWidgets.declares`;
  - embeds the parser without importing `pc_stats_api.dart` or other own files not loaded; it imports only allowed Dart libraries and app packages (`home_canvas`, Flutter, Dio);
  - contains no tokens, real addresses or test fixtures;
  - is verified by `python3 tools/export_custom_widget.py --check` and `python3 tools/test_export_custom_widget.py`.
  The multi-file add-on remains the canonical source and continues to work as a library add-on; the export can be regenerated with `python3 tools/export_custom_widget.py`.
- **Compatibility with the Custom widgets page:** in CI the export is copied into `HOMECANVAS_WIDGETS` before `scripts/widget-build.sh generate`, so it enters as HomeCanvas `customCodeWidgets` and is compiled by the analyzer on the pinned `app-ref` (`9e3b4403e61d722f379c78db761808f8e75b4a03`, HomeCanvas 2.1.1+14). Dart tests also verify `CodeWidgets.nameOf`, `CodeWidgets.declares`, the 256 KB limit and upload acceptance/storage.
- **Actionable and distinct messages:** missing/invalid configuration (with an invitation to open the tile settings and the example `https://192.168.1.213:8765`), initial read, TLS/CA error (with `tools/install-panel-ca.sh`), `401` authentication error/token (with tile settings and `--rotate-token`), timeout, unreachable host (with PC/address/firewall check), unsupported schema (update host and widget), invalid response and unexpected HTTP response. An error keeps the last valid data; tests also cover subsequent recovery.
- **Missing CPU temperature:** `cpu.temp: null` is still shown as `n/d` without an error banner or alarm; when `cpu_temp_unavailable` is present, a dimmed note explains the code and the action (`install.ps1 -Verify`, PawnIO/ACL unavailable), with a dedicated tooltip.
- **Option help texts:** `address` indicates to open the tile settings with an HTTPS example on a private IP and port; `token` explains that it is optional, how to regenerate it with `--rotate-token` and that HomeCanvas saves it in plain text in its own configuration; `name` and `refresh` explain the optional label and polling only while the tile is visible (default 2 s).
- **Explicit connection check:** in error states with a valid address, the “Verifica connessione” (Test connection) control appears, based on `GET /v1/health` (same timeouts, redirects disabled and optional Bearer). It starts only on user tap, not in `build`, does not start while the tile is hidden, does not touch the cache/polling timer and shows the result or error without exposing the token. The host-side check `install.ps1 -Verify` introduced in #23 remains available and documented.
- **Add-on version:** bumped to `0.3.0` in `widgets/dms1e4_pc_stats/addon.json` (detail not required by the Custom widgets page, which uses the single-file export).

## 2. Added tests

- `tools/test_export_custom_widget.py` (7 tests): generated export equal to the committed file, a single `.dart` file, declaration `final widgetType = DashboardWidgetType(...)`, no own/relative imports, presence of shared logic and new messages/health check, absence of test fixtures/tokens, rejection of invalid exports or exports over 256 KB, detection of a stale export.
- `test/dms1e4_pc_stats_custom_widget_test.dart` (3 tests): upload rules on `app-ref`, acceptance and storage via `CodeWidgets.install`, consistent file name/`widgetType` and absence of test tokens.
- `test/dms1e4_pc_stats_test.dart`: help texts for the four options; actionable and distinct messages; `fetchPcStatsHealth` with fixed path `/v1/health`, optional Bearer and error mapping; `cpu_temp_unavailable` note without false error; manual check only on tap, without requests in `build`, with polling/timer unchanged and no call from a hidden tile; 2×2 layout with enlarged text for error, connection check and `cpu_temp_unavailable` note.
- `test/pc_stats_api_test.dart`: parsing of valid `PcStatsHealth` and rejection of malformed/non-`ok` bodies.
- `test/pc_stats_fake_host_test.dart`: real HTTPS verification of `/v1/health` with trusted CA, valid/missing token, stats `500` scenario (health stays `200`) and untrusted CA; no tokens in errors.

## 3. Checks performed

Local Windows environment: Flutter 3.47.7 (Dart 3.13.5), HomeCanvas at `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14), Python 3.13.17 and OpenSSL for the fake host. The single-file source was copied into `HOMECANVAS_WIDGETS` before `scripts/widget-build.sh generate`, as in CI.

| Check | Result |
|---|---|
| `python3 tools/export_custom_widget.py --check` | **Export corrente e valido** (“Export current and valid”) (59,740 bytes) |
| `python3 tools/test_export_custom_widget.py` | **7 test superati** (“7 tests passed”) |
| `python3 tools/catalogue.py check` | **Nothing to put right**; only expected warning: `network` permission used |
| `python3 tools/catalogue.py check --app <HomeCanvas app-ref>` | **Nothing to put right** |
| `python3 tools/test_catalogue.py` | **20 test superati** (“20 tests passed”) |
| `python3 tools/test_fake_host.py` | **8 test superati** (“8 tests passed”) |
| `flutter analyze --no-pub --no-fatal-infos --no-fatal-warnings lib/dashboard/widgets/custom test/addons` | **No issues found** (includes multi-file add-on and Custom widget export) |
| `flutter test --no-pub test/addons test/editor_schema_test.dart` | **74 test superati**, 2 saltati (“74 tests passed, 2 skipped”; HomeCanvas catalogue tests requiring the other add-ons that are not present) |
| `tool/addon_shots_test.dart` with `ADDON_SHOTS=dms1e4_pc_stats` | screenshot regenerated, unchanged (960×600, 29,506 bytes, SHA-256 `C460C7FA65A9BA4F973ED13FE483742C205EF72854011CD3DC5938FF5A2C4B0E`) |
| CI PR #36 (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility (HomeCanvas app-ref)`) | **PASS** |

- **Screenshot and secrets:** the screenshot derives only from the `preview`s and contains no real addresses, names or tokens; tests use only dummy tokens (`test-only-fake-token`, `fake-token-for-tests-only`), never shown on screen, in logs, screenshots or the repository.
- **Risks/follow-up:** end-to-end verification on the Pi, actual upload from the Custom widgets page and the user path from scratch remain in #26/#25; verification from the third-party library remains in #29 after publication and explicit approval. The repository remains private and no PR to the HomeCanvas catalogue has been opened.
