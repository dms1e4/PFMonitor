# Phase 6 Report — Public v0.1.0 GitHub release (#42)

- **Date:** 21/12/2026
- **Issue:** #42 — `[Fase 6][Dopo #29] Creare la release GitHub 0.1.0 con pacchetto completo e checksum`
- **Release URL:** <https://github.com/dms1e4/PFMonitor/releases/tag/v0.1.0>
- **Tag / commit:** annotated tag `v0.1.0` → `main` commit `a648d8c44a1152f5efd155dc5effe6eb1ea1e127` (merge of PR #70; release packaging merged earlier in PR #69 from branch `fase-6/release-0.1.0`)
- **State:** release **published** on 21/12/2026 at 23:00:08 UTC after **separate explicit user approval** for tag, release creation and asset publication; main CI green on `a648d8c` (run `50918791666`: `Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility (HomeCanvas app-ref)` and `Publish the catalogue` all successful).

## 1. Scope and constraints

Public GitHub release `v0.1.0` of the public MIT repository `dms1e4/PFMonitor`, delivering the complete package `PFMonitor-0.1.0-windows-x64.zip`, the separate checksum asset `PFMonitor-0.1.0-SHA256SUMS.txt`, English release notes and the automatic GitHub source archives for tag `v0.1.0`.

The package contains the monorepo sources, `VERSION` `0.1.0`, `LICENSE` (MIT), `THIRD-PARTY-NOTICES.md`, `licenses/`, `README.md` and `assets/readme/hero.svg`, English documentation (`docs/install.md`, `docs/api.md`, `docs/package.md`, `docs/development.md` and the referenced reports), host and wizard PowerShell scripts, the self-contained host `HomeCanvasPcStats.exe` (`0.1.0`, file version `0.1.0.0`), the self-contained wizard `PFMonitor.Setup.exe` (file version `0.1.0.0`), the self-contained host ZIP `HomeCanvasPcStats-0.1.0-win-x64.zip`, the canonical widget `dms1e4_pc_stats` `0.5.1` (manifest, sources, tests and `screenshot.png`), the single-file export `exports/dms1e4_pc_stats_custom.dart`, tools including `build_package.py`, `build_release.ps1` and `verify-package.ps1`, and internal `SHA256SUMS.txt` (147 package files verified).

Excluded and rejected: PawnIO (`PawnIO_setup.exe` or other PawnIO binaries), tokens/configuration files, private keys/private certificates, `bundle/`, `bin/`/`obj/`, `.git/`, `.pdb`, `.pem`/`.key`/`.crt`/`.pfx`/`.p12`, legacy CA scripts (`tools/install-panel-ca.sh`, `tools/test_install_panel_ca.sh`), logs, local screenshots and the old private package `PFMonitor-0.1.0-private.zip`.

The server certificate model is the current one: self-signed server certificate for the PC IP (SAN `IP:<IP_PC>`, EKU `serverAuth`, `basicConstraints CA:FALSE`, keyUsage `digitalSignature`/`keyEncipherment`, RSA ≥2048, default 397 days), kept byte-for-byte until explicit `-RenewCertificate` or IP/SAN change; the widget pins its SHA-256 fingerprint during the TLS handshake and **no CA is installed on the Pi**. The widget `dms1e4_pc_stats` `0.5.1` was approved and merged into the official HomeCanvas catalogue in `vwillcox/HomeCanvas-Widgets#14` on 21/12/2026 and remains available from the HomeCanvas third-party library `dms1e4/PFMonitor` (verified in #29).

## 2. Changes

- **`tools/build_package.py`**: adapted to the release assets `PFMonitor-0.1.0-windows-x64.zip` and `PFMonitor-0.1.0-SHA256SUMS.txt` (first line `<sha256>  PFMonitor-0.1.0-windows-x64.zip`, plus host/wizard/export hashes with `PFMonitor-0.1.0/...` paths); verifies project versions, widget `0.5.1` metadata/files/export pinning markers, required release files, relative Markdown links, forbidden files/directories/suffixes, embedded PEM keys/certificates and GitHub tokens; writes internal `SHA256SUMS.txt`; extracts and verifies the archive and the companion release checksum file.
- **`tools/build_release.ps1`**: clean-checkout Windows release pipeline — `export_custom_widget.py --check`, `catalogue.py check` and `check --app` against the HomeCanvas `app-ref` checkout, Python tool tests, .NET tests (Core, Host, Setup.Core, Setup), installer script tests, `host/build.ps1`, `host/build-wizard.ps1`, version checks, package creation, clean-extraction `verify-package.ps1`, wizard probe (`PFMONITOR_PACKAGE_TEST_ROOT`) and temporary cleanup.
- **`tools/verify-package.ps1`**: release package verification with `LICENSE`, `assets/readme/hero.svg`, `docs/development.md`, widget `0.5.1` manifest/sources/tests/screenshot, export markers, `tools/build_release.ps1`, expanded forbidden patterns and Custom export hash output.
- **`tools/test_build_package.py`**: release naming/checksum checks and additional forbidden token/suffix/bundle/legacy script, widget version, broken link and export marker tests.
- **`.github/workflows/check.yml`**: checks `build_release.ps1` syntax, builds/verifies the release archive and separate checksum asset (archive/host/wizard/export hashes), end-to-end clean extraction, `verify-package.ps1`, `build_package.py --verify`, wizard probe and clean-package host install/verify/uninstall.
- **Wizard**: user-facing text updated to remove the old private repository/package wording (`Program.cs`, `WizardForm.cs`); no functional or security logic changed.
- **Documentation**: `README.md`, `docs/install.md`, `docs/package.md`, `docs/development.md`, `THIRD-PARTY-NOTICES.md`, `AGENTS.md` and `PIANO_PC_STATS.md` updated to the public v0.1.0 release, complete package/checksum verification, self-signed certificate pinning without CA on the Pi, official catalogue PR merged and no automatic updates. PR #70 corrected remaining notices/status wording before the final tag.
- **Release notes**: English body with archive and executable hashes, download/verification steps, wizard/fingerprint/tile path, requirements, security model, limits, license/notices and support links; no secrets or personal network data.

## 3. Release assets and fingerprints

| Artifact | Size (bytes) | SHA-256 |
|---|---:|---|
| `PFMonitor-0.1.0-windows-x64.zip` | 129,476,172 | `60115a1e112184d857371cf36fe98ed2551c2c270e07a4ccfe16a30f0133aa60` |
| `PFMonitor-0.1.0-SHA256SUMS.txt` | 491 | `ce513086be1d6674d27cef289acf22c65e121ed00980b8e8391b93463c97ba6b` |
| `PFMonitor-0.1.0/host/artifacts/publish/win-x64/HomeCanvasPcStats.exe` | 96,184,644 | `70ebcf36b3da29bc2ba765e35c5d6707d412c1a66d82ec8e6efcf50126e5c898` |
| `PFMonitor-0.1.0/host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe` | 129,037,674 | `2005a83699643908120a69343648fa30773e204926276237f9165c8c938a7416` |
| `PFMonitor-0.1.0/host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip` | 39,774,524 | `27f9c59bd4fa10edff55ef963c68e2173d9f1951c502887f4b3ac8923f57ca56` |
| `PFMonitor-0.1.0/exports/dms1e4_pc_stats_custom.dart` | 97,714 | `df6590d1f8e513ac9cf8743c9740bc4440cc9e5f01f74e09027c2aa42d89f32b` |

Release assets published on GitHub (plus automatic source `zip`/`tar.gz` for tag `v0.1.0`):

- `PFMonitor-0.1.0-windows-x64.zip` — size 129,476,172, GitHub digest `sha256:60115a1e112184d857371cf36fe98ed2551c2c270e07a4ccfe16a30f0133aa60`
- `PFMonitor-0.1.0-SHA256SUMS.txt` — size 491, GitHub digest `sha256:ce513086be1d6674d27cef289acf22c65e121ed00980b8e8391b93463c97ba6b`
- No `.exe`-only assets, no PawnIO, no legacy CA scripts, no old `PFMonitor-0.1.0-private.zip` asset.

## 4. Verification evidence

### 4.1 Local release build on the final main commit `a648d8c`

`powershell -NoProfile -ExecutionPolicy Bypass -File tools\build_release.ps1 -AppDir <HomeCanvas app-ref checkout>` (clean working tree) passed all steps before tagging:

| Check | Result |
|---|---|
| `tools/export_custom_widget.py --check` | PASS — export current and valid (97,714 bytes) |
| `tools/catalogue.py check` and `check --app` | PASS — 1 add-on, nothing to put right |
| `tools/test_catalogue.py` | 20/20 PASS |
| `tools/test_fake_host.py` | 11/11 PASS |
| `tools/test_export_custom_widget.py` | 7/7 PASS |
| `tools/test_build_package.py` | 10/10 PASS |
| Core tests (`HomeCanvasPcStats.Tests`) | 192/192 PASS |
| Host tests (`HomeCanvasPcStats.Host.Tests`) | 30/30 PASS |
| Wizard Core tests (`PFMonitor.Setup.Core.Tests`) | 63/63 PASS |
| Wizard Windows tests (`PFMonitor.Setup.Tests`) | 8/8 PASS (including package probe on the extracted package) |
| Installer script tests (`host/tests/installer-scripts.tests.ps1`) | 21/21 PASS |
| `host/build.ps1`, `host/build-wizard.ps1` | PASS — host `HomeCanvasPcStats 0.1.0`, wizard file version `0.1.0.0` |
| `tools/build_package.py` + extraction verification | PASS — 147 files, archive and companion checksums verified |
| `tools/verify-package.ps1` on clean extraction | PASS — `OK: pacchetto PFMonitor 0.1.0 verificato.` |
| CI on `main` `a648d8c` (run `50918791666`) | PASS — Safety and tools, Core tests (Ubuntu), Host build and tests (Windows), Widget compatibility (HomeCanvas app-ref), Publish the catalogue |

The temporary local builds from earlier commits were superseded; the final hashes in section 3 are the ones published.

### 4.2 Anonymous download and verification (no credentials)

Downloaded directly from the public release asset URLs with no authentication:

- `PFMonitor-0.1.0-windows-x64.zip`: 129,476,172 bytes, SHA-256 `60115a1e112184d857371cf36fe98ed2551c2c270e07a4ccfe16a30f0133aa60`, equal to the release body, the first line of `PFMonitor-0.1.0-SHA256SUMS.txt` and the GitHub asset digest.
- `PFMonitor-0.1.0-SHA256SUMS.txt`: 491 bytes, SHA-256 `ce513086be1d6674d27cef289acf22c65e121ed00980b8e8391b93463c97ba6b`, equal to the GitHub asset digest.
- Automatic source archive `https://github.com/dms1e4/PFMonitor/archive/refs/tags/v0.1.0.zip`: downloaded anonymously (553,349 bytes); GitHub also exposes the source tarball for tag `v0.1.0`.
- Public release API: `tag_name=v0.1.0`, `draft=false`, `prerelease=false`, `published_at=2026-12-21T23:00:08Z`; annotated tag `v0.1.0` dereferences to commit `a648d8c44a1152f5efd155dc5effe6eb1ea1e127`; release body contains all four published hashes; asset list contains only the two intended assets.

From the folder containing the archive, the checksum file and the extracted `PFMonitor-0.1.0/` folder:

```text
PFMonitor-0.1.0-windows-x64.zip: OK
PFMonitor-0.1.0/host/artifacts/publish/win-x64/HomeCanvasPcStats.exe: OK
PFMonitor-0.1.0/host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe: OK
PFMonitor-0.1.0/exports/dms1e4_pc_stats_custom.dart: OK
```

Clean extraction results:

- `tools/verify-package.ps1`: version `0.1.0`; host `70ebcf36...`; wizard `2005a836...`; host ZIP `27f9c59b...`; widget `0.5.1`; export `df6590d1...`; 147 files; `OK: pacchetto PFMonitor 0.1.0 verificato.`
- `tools/build_package.py --verify` on the archive with its companion release checksum file: PASS (archive, extracted contents and all four release checksum lines verified).
- Wizard probe on the extracted package (`dotnet test host/PFMonitor.Setup.Tests ...` with `PFMONITOR_PACKAGE_TEST_ROOT`): 8/8 PASS.
- Extracted host `HomeCanvasPcStats.exe --version`: `HomeCanvasPcStats 0.1.0`.
- Extracted host `HomeCanvasPcStats.exe --once` (non-administrator): exit 0, schema `1`, CPU/GPU usage and GPU temperature populated; `cpu_temp_unavailable` with null CPU temperature as expected without service/ACL access.
- Independent archive scan: 147 entries, single root `PFMonitor-0.1.0/`, 0 forbidden patterns (no PawnIO, legacy CA scripts, keys/certificates, tokens/configs, `bundle/`, `bin/`, `obj/`, `.git/`, `.pdb`, private package).
- `THIRD-PARTY-NOTICES.md` references the release package/checksum names (`PFMonitor-0.1.0-windows-x64.zip`, `PFMonitor-0.1.0-SHA256SUMS.txt`) and no longer the private package; `AGENTS.md` and `PIANO_PC_STATS.md` record the published release.

### 4.3 Real hardware evidence and scope note

The real Windows PC / Raspberry Pi path (guided wizard installation with and without PawnIO, self-signed server certificate + SHA-256 fingerprint copied with **Copia impronta** into the tile, `-Verify`/final verification, HomeCanvas third-party library installation and live values, no CA installed on the Pi, legacy CA cleanup where previously installed) was verified on the real target on 20–21/12/2026 and is documented in [`fase-5-e2e-report.md`](fase-5-e2e-report.md), [`fase-5-wizard-report.md`](fase-5-wizard-report.md), [`fase-6-host-cert-pinning-report.md`](fase-6-host-cert-pinning-report.md), [`fase-6-publication-report.md`](fase-6-publication-report.md) and [`fase-6-pr14-rfc1918-client-report.md`](fase-6-pr14-rfc1918-client-report.md); the official catalogue PR `vwillcox/HomeCanvas-Widgets#14` merged on 21/12/2026. In #42 the host, widget and security logic are unchanged; the only wizard change is user-facing wording and the release packaging/docs were re-verified as above. A new interactive real-PC/Pi install was not repeated from the release archive in #42; the Windows CI host job verified clean-package install, `-Verify` and uninstall from the extracted package (run `50918791666`), and the extracted release package passed `verify-package.ps1`, wizard probe and host checks in this report. No token, private key, private certificate, personal path or real network data is included in the release assets, notes or this report.

## 5. Acceptance criteria

- [x] Release `v0.1.0` published only after the project was functionally complete, the repository was public (#29), the HomeCanvas catalogue PR `vwillcox/HomeCanvas-Widgets#14` was approved and merged (21/12/2026) and separate explicit user approval was obtained for tag, release and asset publication.
- [x] Tag `v0.1.0` points to the verified `main` commit `a648d8c` with green CI; host `0.1.0`, wizard file version `0.1.0.0`, `VERSION` `0.1.0`, widget `0.5.1`; docs and release notes in English.
- [x] Release contains the complete `PFMonitor-0.1.0-windows-x64.zip` with monorepo structure (host, wizard, scripts, widget, export, tools, docs, licenses), separate `PFMonitor-0.1.0-SHA256SUMS.txt`, English notes and automatic GitHub source archives; no single-`.exe` asset.
- [x] No private keys, certificates, tokens, passwords, local configurations, logs, personal paths, build junk, legacy CA scripts or PawnIO in package/assets/notes; self-signed certificate + SHA-256 pinning and no CA on the Pi documented everywhere.
- [x] Anonymous download and SHA-256 verification successful; clean extraction verification, host/wizard checks, forbidden-pattern scan and CI clean-package install/verify/uninstall passed; real hardware evidence from #26/#29/#39/#58 remains applicable and is referenced.
- [x] Docs/notes updated to the real path; no automatic update, TLS bypass, firewall broadening or security guarantee change.

## 6. Follow-ups

Non-blocking for 0.1.0: #43–#45 (guided PawnIO download, tray indicator, wizard restyle), #49 (service memory budget and 12–24 h/sleep-wake test), #62 (Italian translation of the widget keys upstream in HomeCanvas), #66 (simpler CPU `n/a` note) and #67 (qualified `dms1e4/PFMonitor#N` references in widget/export comments). Any future release or further catalogue PR requires new separate explicit user approval. No secrets were recorded or published.
