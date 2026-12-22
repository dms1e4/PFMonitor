# Phase 6 report — PR #14 widget follow-ups: simple CPU temperature note and qualified issue references

- **Issues:** dms1e4/PFMonitor#66 (simple British English CPU temperature note on the tile, technical detail in tooltip/guide) and dms1e4/PFMonitor#67 (qualified PFMonitor issue references in widget sources, tests and single-file export), implemented together in widget `0.5.2`.
- **Branch:** `fase-6/pr14-nota-cpu-e-riferimenti` from updated `main` (`6cda65b`), single PR #73 toward `main` with separate `Closes #66` and `Closes #67`.
- **Scope:** widget source, widget tests, export generator/tests, regenerated single-file export, widget version, documentation and sanitized evidence. No changes to host, API schema 1, `issues` codes, TLS/pinning, firewall, PawnIO ACL, permissions or network behaviour.

## 1. Chosen wording (#66)

The visible note is now simple British English, non-alarmist and free of technical codes/driver ACL terms:

- `widget.dms1e4_pc_stats.cpuTempUnavailableNote` default: `CPU temperature unavailable` (previously `cpu_temp_unavailable · CPU temperature n/a (PawnIO/ACL unavailable).`).
- The metric still shows `n/a` (never `0` or an estimate); no error banner, no red/alarm state, same dimmed info line and the other metrics remain normal.
- `widget.dms1e4_pc_stats.cpuTempUnavailableTooltip` default: `CPU temperature is not available (cpu_temp_unavailable). The optional PawnIO driver or its access permissions (ACL) may not be set up. To enable it, install PawnIO separately with consent and check the ACL with install.ps1 -Verify. See https://github.com/dms1e4/PFMonitor.`
- The technical detail therefore remains available in the note/CPU temperature tooltip (long press) and in the guide/troubleshooting section: `cpu_temp_unavailable`, PawnIO/ACL, `install.ps1 -Verify` and the PFMonitor link; `cpu_temp_unavailable` remains in the API payload and `docs/api.md`.
- `_NoticeLine` now receives the tooltip explicitly from `_PcStatsFooter` (`noteTooltip: pcStatsCpuTempUnavailableTooltip`) instead of reading a global getter directly, so the visible note and its diagnostic tooltip stay paired.

## 2. Qualified issue references (#67)

All bare PFMonitor `#N` references in upstream-facing widget files and the export are qualified as `dms1e4/PFMonitor#N`:

- `widgets/dms1e4_pc_stats/dms1e4_pc_stats.dart`: header/issue comment (`dms1e4/PFMonitor#21`), RFC 1918 notes (`dms1e4/PFMonitor#61`), TLS fingerprint note (`dms1e4/PFMonitor#57`) and the `fetchPcStats`/`fetchPcStatsHealth`/`PcStatsTile` comments (`dms1e4/PFMonitor#61`).
- `widgets/dms1e4_pc_stats/test/pc_stats_fake_host_test.dart`: both RFC 1918 test comments (`dms1e4/PFMonitor#61`).
- `tools/export_custom_widget.py` and generated header: docstring and header refer to `dms1e4/PFMonitor#24`; comments copied from widget sources are qualified in the export.
- `tools/export_custom_widget.py` validates the export and rejects any bare `#N` reference (`BARE_ISSUE_REF`, negative lookbehind for `dms1e4/PFMonitor`); `tools/test_export_custom_widget.py` checks the export/header and all `.dart`/`.json` files in `widgets/dms1e4_pc_stats/` for no bare `#N`, and tests that `validate_export` rejects a bare `#61`.
- A scan of 8 text files (`widgets/dms1e4_pc_stats/**` `.dart`/`.json` plus `exports/dms1e4_pc_stats_custom.dart`) finds 0 bare issue references. `pc_stats_api.dart` and `addon.json` had none. Internal repository docs/issues keep their unqualified references, as intended.

## 3. Version, export, tests and documentation

- `widgets/dms1e4_pc_stats/addon.json`: version bumped once from `0.5.1` to `0.5.2` (same options and API contract). `tools/build_package.py`, `tools/verify-package.ps1`, `tools/build_release.ps1` and `tools/test_build_package.py` now expect the current widget `0.5.2`, so the Windows CI clean-package job keeps building and verifying a package from current `main`; `docs/package.md` and `docs/development.md` record that the published v0.1.0 release assets remain unchanged at widget `0.5.1` and that the script inside that archive checks `0.5.1`. No new release/tag/assets were created.
- `exports/dms1e4_pc_stats_custom.dart`: regenerated with `tools/export_custom_widget.py`, 98,103 bytes, header `dms1e4/PFMonitor#24`, updated note/tooltip and qualified comments; `--check` passes. Diff outside the note/tooltip/`_NoticeLine` wiring is comments only.
- `widgets/dms1e4_pc_stats/test/dms1e4_pc_stats_test.dart`: expectations updated for the simple note and detailed tooltip; widget test verifies `n/a`, no error, no visible `cpu_temp_unavailable`/`PawnIO`/`ACL`, tooltip message property and long-press tooltip; added responsive test covering missing CPU temperature in 2×2, 3×3, 4×2, 6×2, 12×2, 2×4, 2×6, 2×8 and 12×8 at text scales 1.0, 1.6 and 2.0 (no overflow, `n/a` plus the other metrics visible, notice present, no red error, no technical text visible). Existing parser test still verifies `cpu_temp_unavailable` in the payload and `issues`, and the real-TLS fake-host test still verifies the missing CPU temperature response as `n/a` data without failure.
- Documentation updated where the old panel note was quoted or described: `README.md`, `docs/install.md` (sections 2.6, 2.7, 3.4, 7.7, 8 and 10), `docs/development.md`, `docs/api.md`, `AGENTS.md`, `PIANO_PC_STATS.md`. Historical reports were left as historical evidence.

## 4. HomeCanvas `l10n/en-GB.arb` sync preparation

Only the two existing keys changed, keeping the same names (no new keys):

```json
"widget.dms1e4_pc_stats.cpuTempUnavailableNote": "CPU temperature unavailable",
"widget.dms1e4_pc_stats.cpuTempUnavailableTooltip": "CPU temperature is not available (cpu_temp_unavailable). The optional PawnIO driver or its access permissions (ACL) may not be set up. To enable it, install PawnIO separately with consent and check the ACL with install.ps1 -Verify. See https://github.com/dms1e4/PFMonitor.",
```

The local HomeCanvas app-ref source pack `.app/l10n/en-GB.arb` (not part of this repository) was updated to that state: source extraction reported `British English changed for 2 strings` (`cpuTempUnavailableNote`, `cpuTempUnavailableTooltip`), the 47 `widget.dms1e4_pc_stats.*` keys are present (2,966 total keys) and the old note text is absent. The full `test/l10n_source_test.dart` still hits the pre-existing `assets/l10n/cy.arb` key mismatch noted in #56; the source-pack extraction test itself passes. Upstream widget/`l10n/en-GB.arb` sync and #62 (Italian `it.arb`) remain pending new explicit approval for upstream PRs.

## 5. Verification evidence (sanitized, local)

Environment: Windows, Flutter `3.47.7` (Dart `3.13.5`), pinned HomeCanvas `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03`. No token, private key, certificate or real host data was used or recorded.

| Check | Result |
|---|---|
| `python3 tools/export_custom_widget.py --check` | **PASS** — `Custom widget export is current and valid (98103 bytes).` |
| `python3 tools/test_export_custom_widget.py` | **PASS** — 8 tests (including no bare `#N` in widget/export and rejection of bare `#61`). |
| `python3 tools/test_catalogue.py` | **PASS** — 20 tests. |
| `python3 tools/test_fake_host.py` | **PASS** — 11 tests (OpenSSL on PATH). |
| `python3 tools/test_build_package.py` | **PASS** — 10 tests (fixtures use current widget `0.5.2`; documentation still records the published v0.1.0 `0.5.1`). |
| `python3 tools/catalogue.py check` | **PASS** — `Checked 1 add-ons. Nothing to put right.` (informational `network` permission). |
| `python3 tools/catalogue.py check --app .app` | **PASS** — `Checked 1 add-ons. Nothing to put right.` |
| `flutter analyze --no-pub --no-fatal-infos --no-fatal-warnings lib/dashboard/widgets/custom test/addons` (HomeCanvas app-ref) | **PASS** — `No issues found!`. |
| `flutter test --no-pub test/addons/dms1e4_pc_stats` (widget, parser, export and HTTPS fake-host/real-TLS tests) | **PASS** — 108 tests passed. |
| `flutter test --no-pub test/addons test/editor_schema_test.dart` | **PASS** — 110 tests passed, 2 skipped (editor-schema add-on checks require the full catalogue add-on set on this checkout). |
| Bare `#N` scan of `widgets/dms1e4_pc_stats/**` (`.dart`/`.json`) and `exports/dms1e4_pc_stats_custom.dart` | **PASS** — 0 bare references; old note absent; new note present. |
| Local `.app/l10n/en-GB.arb` check | **PASS** — 47 widget keys, new note/tooltip values, old note absent. |

Host/Core tests, host build, wizard and host security were not changed by this work. GitHub Actions run `50927789789` on PR #73 passed `Safety and tools`, `Core tests (Ubuntu)`, `Widget compatibility (HomeCanvas app-ref)` and `Host build and tests (Windows)` (including clean-package build/verification and install/uninstall from the extracted package); `Publish the catalogue` is skipped on pull requests. No gate is bypassed.

## 6. Acceptance checklist

- [x] Missing CPU temperature shows `n/a` and the simple British English note `CPU temperature unavailable`; no `cpu_temp_unavailable` or `PawnIO/ACL` in the visible note; no alarm/error; other metrics normal.
- [x] Technical detail (`cpu_temp_unavailable`, PawnIO/ACL, `install.ps1 -Verify`, PFMonitor link) remains in tooltip and guide; API schema 1 and payload unchanged.
- [x] Tests, analyzer, export check/test and local catalogue/app checks green; single-file export regenerated and coherent; docs updated; widget version `0.5.2`; no secrets in evidence.
- [x] No bare `#N` in upstream-facing widget/export files; all qualified as `dms1e4/PFMonitor#N`; generator/tests enforce it.
- [x] Local HomeCanvas `l10n/en-GB.arb` source pack updated with the new strings and without the old note; upstream sync pending explicit approval.
