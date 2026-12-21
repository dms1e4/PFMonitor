# Phase 4 Report — responsive layout and graphic redesign of the widget (#46)

- **Date:** 20/12/2026
- **Issue:** #46 — `Fase 4: rifacimento grafico/layout responsive del widget per ogni proporzione` (“Phase 4: graphic/responsive layout redesign of the widget for every proportion”)
- **Branch:** `fase-4/layout-responsive-widget`
- **PR:** #48 — green CI checks (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility (HomeCanvas app-ref)`)
- **Status:** implementation, automated tests, single-file export, screenshot, documentation and **manual visual verification on the real Raspberry Pi completed with a positive outcome** (confirmed by the user on 20/12/2026). Issue #46 closed with PR #48 and green CI.
- **Scope:** layout and presentation of the `dms1e4_pc_stats` widget only (+ derived single-file export, tests, screenshot and documentation). No changes to host, API, payload, token, TLS, network, firewall, permissions, cache, polling or security; no new dependency, font or asset.

## 1. Verification of the HomeCanvas contract on the pinned `app-ref`

Verified the HomeCanvas checkout at commit `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14), files `lib/dashboard/widget_registry.dart`, `lib/dashboard/dashboard_model.dart`, `lib/screens/dashboard_screen.dart` and `assets/dashboard/editor.html`:

- `DashboardWidgetType` exposes `defaultWidth`, `defaultHeight`, `minWidth`, `minHeight` and `fitsItself`; **no** `maxWidth`, `maxHeight`, maximum ratio or other maximum size constraints exist.
- The `DashboardGrid` grid is fixed at **12 columns × 8 rows**. `DashboardWidgetConfig.fromJson` limits `width` to `1..12` and `height` to `1..8`; the editor (`editor.html`) limits resizing to the type minima (`minWidth`/`minHeight`) and grid edges (`columns - x`, `rows - y`).
- `DashboardTile` computes `contentScale` (clamp `0.45..1.0`) only for widgets without `fitsItself`; with `fitsItself: true` the tile reduction factor remains `1.0`, the frame padding is `16 * fit` and the applied `textScaler` is `media.textScaler * config.fontScale` (`fontScale` limited to `0.5..2.5`).
- **Consequence:** it is not possible to set maximum or proportion limits from `addon.json`/`DashboardWidgetType` alone without modifying HomeCanvas and forcing the `app-ref` (excluded by the constraints). The widget therefore keeps `minWidth: 2`, `minHeight: 2`, default 3×3 and `fitsItself: true`, and compensates with the adaptive layout up to the extreme combinations reachable in the 12×8 grid (e.g. 12×2, 2×8, 12×8). Already configured tiles do not change identifier, type or options.

## 2. Graphic/layout proposal applied

No new asset, font or dependency; no invasive limit. Proposal incorporated from the issue plan and the user's text:

- **Orientation by proportion:** in wide/short tiles (`innerWidth / innerHeight >= 1.22`) CPU and GPU are side by side in two columns; in square/tall tiles they remain stacked. The ratio is computed on the real `constraints` after padding, not on discrete sizes.
- **Adaptive header:** single row with ellipsized title and readable age in wide or short tiles; two rows (title, age) in narrow/tall tiles with sufficient height, with automatic fallback and a height limit so as not to subtract space from the metrics.
- **Adaptive footer:** error and `cpu_temp_unavailable` note on one or more lines based on space/proportion, with tooltip on full text; in extremely compact tiles they remain on one line with ellipsis and tooltip so as not to compress percentages and temperatures.
- **Metric cards:** typography measured with `TextPainter` on real text; percentages and temperatures are never ellipsized nor reduced by a `FittedBox` on the whole card. Long names wrap (tall cards) or are truncated with ellipsis and `Semantics`/tooltip; the usage bar uses the available width.
- **Minimum readable sizes:** main values (percentages/temperatures) with a minimum rendering of 18 logical px, secondary texts (label, age, footer, messages) minimum 10.5 px; text enlarged by the system/HomeCanvas is honoured up to a limit of 1.6 inside the tile to avoid overflow and loss of hierarchy.
- **Error and loading states:** message view redesigned without a global `FittedBox`; two-column layout in wide/short tiles and compact vertical in the others, with full text in tooltip, “Verifica connessione” (Test connection) button and result always actionable/readable.
- **Recommended sizes/documented limits:** default and recommended 3×3; recommended alternatives 3×2 and 4×3; minimum 2×2; behaviour for wide/short and narrow/tall tiles and practical limits documented in `docs/install.md`, `README.md`, in the report and in the widget texts (`description`, help of `name`).
- **Changing sizes from the web dashboard:** besides resizing the tile by dragging its corner in the editor, **it is recommended to change the tile text size (`Text size`) from the web dashboard** (tile editor → Widget panel → `Text size` → **Save to panel**). Adjustment must always be done from the web dashboard, not by manually editing the configuration files on the Pi. This point is reported in `docs/install.md` (section 7.5/7.6), in `README.md` and must remain clear also in the README renewed by issue #37.

## 3. Changes

- `widgets/dms1e4_pc_stats/dms1e4_pc_stats.dart`:
  - new text measurement with `TextPainter` (`_pcStatsMeasure`), search for the largest body that fits (`_pcStatsFitBase`), limit `pcStatsMaxTextScale = 1.6`, minimums `10.5/18 px`;
  - `_PcStatsDataView` with horizontal/vertical layout choice, header plan, footer plan and adaptive size;
  - `_PcStatsMetricCard` without `FittedBox`, with measured rows, optional name on 1-2 lines, progress bar and values always intact;
  - `_Header`, `_PcStatsFooter`, `_ErrorLine`, `_NoticeLine`, `_PcStatsMessageView` rewritten with measured layout and tooltips;
  - unchanged state/message constants, 2/4 s HTTPS client, disabled redirects, 16/30 s LRU cache, polling only while visible, fetch only on tap for `/v1/health`, `pc_stats_*` keys;
  - updated `description` and help of `name` with recommended sizes/limits.
- `widgets/dms1e4_pc_stats/addon.json`: version bumped to `0.4.0`; min/default unchanged.
- `exports/dms1e4_pc_stats_custom.dart`: regenerated with `tools/export_custom_widget.py` (85,338 bytes, SHA-256 `193F0D0BA774016C0A9C5AD95D7C232257007B542BFA8363E32267783B143E4D`).
- `widgets/dms1e4_pc_stats/test/dms1e4_pc_stats_test.dart`: new tests on extreme proportions, enlarged text, long names, all states, connection check and side-by-side/stacked arrangement; updated checks on description/help.
- `widgets/dms1e4_pc_stats/screenshot.png`: regenerated with `tool/addon_shots_test.dart` from only the `preview`s; unchanged byte for byte (960×600, 29,506 bytes, SHA-256 `C460C7FA65A9BA4F973ED13FE483742C205EF72854011CD3DC5938FF5A2C4B0E`).
- `docs/install.md`: section 7.5 with a recommended sizes/behaviour table, verified HomeCanvas limits, enlarged text and indication to use **Text size** from the web dashboard in addition to tile resizing; section 7.6 updated; description updated; success checklist updated.
- `README.md`, `AGENTS.md`, `PIANO_PC_STATS.md`: status and references updated (#46 closed, #26/#27 unblocked); `README.md` with structure, new report and indication of **Text size** from the web dashboard; in `PIANO_PC_STATS.md`/`AGENTS.md` issue #37 (README with beautify skill) explicitly requires making this point clear.

## 4. Checks performed

Local Windows environment: Flutter 3.47.7 (Dart 3.13.5), HomeCanvas at `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14). Single-file export copied into `HOMECANVAS_WIDGETS` and canonical add-on compiled together, as in CI.

| Check | Result |
|---|---|
| `dart format` on modified files | **ok (0 changes)** |
| `flutter analyze --no-pub --no-fatal-infos --no-fatal-warnings lib/dashboard/widgets/custom test/addons` | **No issues found** |
| `flutter test --no-pub test/addons test/editor_schema_test.dart` | **97 test superati, 2 saltati** (“97 tests passed, 2 skipped”; the 2 HomeCanvas catalogue `editor_schema_test` tests remain skipped because the `app-ref` checkout does not contain the other catalogue add-ons) |
| `test/dms1e4_pc_stats_test.dart` (included in the total) | **64 test superati** (“64 tests passed”); they cover 2×2/3×2/4×3, extremes 4×2/6×2/12×2/2×4/2×6/2×8/12×8, scale 1.0/1.6/2.0, long names, all states, old state dimmed 0.55, `n/d` + note, connection check, side-by-side/stacked geometry and absence of overflow |
| `test/pc_stats_fake_host_test.dart` (included) | **11 test superati** (“11 tests passed”) with a real HTTPS fake host (temporary certificates via OpenSSL) |
| `python3 tools/export_custom_widget.py --check` (local Python, `PYTHONUTF8=1`) | **Export corrente e valido (85.338 byte)** (“Export current and valid (85,338 bytes)”) |
| `python3 tools/test_export_custom_widget.py` | **7 test superati** (“7 tests passed”) |
| `python3 tools/catalogue.py check` and `--app .app` | **Nothing to put right**; only known warning: `network` permission |
| `python3 tools/test_catalogue.py` | **20 test superati** (“20 tests passed”) |
| `tool/addon_shots_test.dart` with `ADDON_SHOTS=dms1e4_pc_stats` | screenshot regenerated unchanged (960×600, 29,506 bytes, SHA-256 above) |
| Local control rendering (temporary uncommitted test, DPR 2) | inspected 3×3, 3×2, 4×3, 6×2, 2×6, 2×2 and 2×2 error at text 2.0: CPU/GPU side by side in wide tiles, stacked in square/tall tiles, no clipping/overflow, percentages and temperatures visible |
| Visual verification on the real Raspberry Pi | **esito positivo** (“positive outcome”), confirmed by the user on 20/12/2026 (responsive layout and readability verified on the real panel); operational indication: to adjust sizes use tile resizing and/or **Text size** from the web dashboard |
| CI PR #48 | **green** (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility (HomeCanvas app-ref)`) |

- **Screenshot and secrets:** the screenshot derives only from the widget `preview`s; no token, real address, host name or private key was added to screenshots, tests, export or repository. Tests use only dummy tokens already present.
- **Closure:** visual verification on the real Pi was completed with a positive outcome; #26–#29, #37, #42 and follow-ups #43–#45 remain open. Issue #37 (README with `beautify-github-readme`) must keep it clear that, to change tile sizes, besides resizing it is recommended to change **Text size** from the web dashboard.
