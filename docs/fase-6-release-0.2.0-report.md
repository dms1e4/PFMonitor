# Phase 6 Report — Public v0.2.0 GitHub release

- **Date:** 22/12/2026
- **Approval:** explicit user approval on 22/12/2026 ("rilascia la versione 0.2.0") for version `v0.2.0`, tag, release creation and asset upload
- **Release URL:** <https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0>
- **Tag / commit:** annotated tag `v0.2.0` (`0ef8c4da1b7e5b2a1477ce593c1ac5fbf59ad0f8`) → `main` commit `e0090de0524445438830438a107e892871de274c` (merge of PR #77 `release-0.2.0`)
- **State:** release **published** on 22/12/2026 at `2026-12-22T17:39:08Z` (`draft=false`, `prerelease=false`, marked latest); PR #77 CI run `51121862066` and `main` CI run `51123430476` (Safety and tools, Core tests Ubuntu, Widget compatibility, Host build and tests Windows, Publish the catalogue) all successful

## 1. Scope and changes since v0.1.0

Public GitHub release `v0.2.0` of the public MIT repository `dms1e4/PFMonitor`, delivering the complete package `PFMonitor-0.2.0-windows-x64.zip`, the separate checksum asset `PFMonitor-0.2.0-SHA256SUMS.txt`, English release notes and the automatic GitHub source archives for tag `v0.2.0`.

The release packages all features merged after the historical v0.1.0 release:

- **Restyled Windows wizard (#45):** eight-step flow (`Prerequisiti`, `Configurazione`, `PawnIO`, `Installazione`, `Impronta`, `HomeCanvas`, `Passi`, `Manutenzione`), colour-coded action badges, custom manual page scrollbar without blank gaps, prominent network check card, prominent PawnIO device notice, structured installation summary, plain-language fingerprint page (why, card, three steps, collapsible legacy CA cleanup), dedicated clickable HomeCanvas steps page with importance styling, readable narrow-width collapsible headers, responsive half-screen/100–200% DPI layout; security and limits details documented in README and guide; real PC/Pi verification completed and confirmed by the user on 22/12/2026 including `-Verify` OK (`fase-6-pr45-wizard-restyle-report.md`).
- **Guided PawnIO 2.2.0 download (#43):** optional explicit-consent download from the fixed official URL with standard TLS verification, GitHub HTTPS-only redirects, mandatory SHA-256/version/Authenticode verification and separate default-No confirmation; temporary file deleted; no PawnIO artifact bundled (`fase-6-pr43-pawnio-download-report.md`).
- **Background service status tray indicator (#44):** separate non-administrator `PFMonitor.Tray.exe` (`asInvoker`), local status polling with no network/secrets, installed by `install.ps1` with autostart at sign-in (`fase-6-pr44-tray-report.md`).
- **Widget `dms1e4_pc_stats` 0.5.2 (#66/#67):** simpler `CPU temperature unavailable` tile note and qualified `dms1e4/PFMonitor#N` references; same options and API schema 1. The package includes `0.5.2`; the official HomeCanvas catalogue entry merged in `vwillcox/HomeCanvas-Widgets#14` remains `0.5.1` until separately approved upstream sync (#62 Italian translation).
- **Version and release metadata:** `VERSION` `0.2.0`; host `HomeCanvasPcStats 0.2.0` (file version `0.2.0.0`); wizard/tray file versions `0.2.0.0`; CI package checks derive the version from `VERSION`; package/release docs updated to `0.2.0`.

The v0.2.0 package contains 194 verified files: sources, prebuilt self-contained `win-x64` host, wizard and tray indicator, host ZIP, widget `0.5.2` (manifest, sources, tests, screenshot), single-file export, tools, English documentation, licenses and notices. Excluded/rejected as before: no PawnIO binaries, tokens, private keys/certificates, configs, `bundle/`, `bin/`/`obj/`, `.git/`, `.app/`, `.pdb`, legacy CA scripts or old private package. The security model is unchanged: self-signed host certificate pinned by SHA-256 in the widget, no CA on the Pi, firewall restricted to the exact Pi IP/Private profile, non-administrator service account, restricted PawnIO device ACL, no HTTP fallback/port forwarding/remote control.

## 2. Release assets and fingerprints

| Artifact | Size (bytes) | SHA-256 |
|---|---:|---|
| `PFMonitor-0.2.0-windows-x64.zip` | 180,187,957 | `d42aac061bd99f196285d0d65440b14f98afa7c4a8e9aebe3929ddf9e8cc5cf0` |
| `PFMonitor-0.2.0-SHA256SUMS.txt` | 628 | `c6174a5d19ca944e2e25e5fe9875456d27ab3e6a7d9b06213a19839163652f9a` |
| `PFMonitor-0.2.0/host/artifacts/publish/win-x64/HomeCanvasPcStats.exe` | 96,184,644 | `497d7e2189350a77906a4f2cd3f595061bf1bafb0d99db9384e15b27b9dcd381` |
| `PFMonitor-0.2.0/host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe` | 129,475,946 | `c4ed9769943e97c95de3c54fb4165875d73bec267268a1d4d0c6124bf43f77fa` |
| `PFMonitor-0.2.0/host/artifacts/publish/tray-win-x64/PFMonitor.Tray.exe` | 128,644,446 | `c60df708f0454f8c4314e18a3ca792fed5a5db2549a00b6a03e2b82732bd1660` |
| `PFMonitor-0.2.0/host/artifacts/packages/HomeCanvasPcStats-0.2.0-win-x64.zip` | 39,776,254 | `5f1a8a8972f2c93ffaab7d222042c68707f23b8570acd1972dc667dceecc87af` |
| `PFMonitor-0.2.0/exports/dms1e4_pc_stats_custom.dart` | 98,103 | `c3528ac1021b790ec741fb1f0876e71e89a741c28048745fa420fb08e6ecbf2d` |

Release assets published on GitHub (plus automatic source `zip`/`tar.gz` for tag `v0.2.0`):

- `PFMonitor-0.2.0-windows-x64.zip` — 180,187,957 bytes, GitHub digest `sha256:d42aac061bd99f196285d0d65440b14f98afa7c4a8e9aebe3929ddf9e8cc5cf0`
- `PFMonitor-0.2.0-SHA256SUMS.txt` — 628 bytes, GitHub digest `sha256:c6174a5d19ca944e2e25e5fe9875456d27ab3e6a7d9b06213a19839163652f9a`
- No standalone `.exe` assets, no PawnIO, no legacy CA scripts, no old `PFMonitor-0.2.0-private.zip` asset; release body contains the archive, checksum file and all five key file hashes above.

## 3. Verification evidence

### 3.1 Clean release build on final `main` commit `e0090de`

`tools/build_release.ps1 -AppDir <HomeCanvas app-ref checkout>` was run on a clean worktree at `e0090de` (Python 3.12.10 used locally; the repository documentation and CI use the standard Python 3 toolchain):

| Check | Result |
|---|---|
| `tools/export_custom_widget.py --check` | PASS — export current and valid (98,103 bytes) |
| `tools/catalogue.py check` and `check --app` | PASS — 1 add-on, nothing to put right |
| `tools/test_catalogue.py` | 20/20 PASS |
| `tools/test_fake_host.py` | 11/11 PASS |
| `tools/test_export_custom_widget.py` | 8/8 PASS |
| `tools/test_build_package.py` | 10/10 PASS |
| Core tests (`HomeCanvasPcStats.Tests`) | 192/192 PASS |
| Host tests (`HomeCanvasPcStats.Host.Tests`) | 30/30 PASS |
| Wizard Core tests (`PFMonitor.Setup.Core.Tests`) | 75/75 PASS |
| Wizard Windows tests (`PFMonitor.Setup.Tests`) | 28/28 PASS (including package probe on the extracted package) |
| Tray Core tests (`PFMonitor.Tray.Core.Tests`) | 16/16 PASS |
| Tray Windows tests (`PFMonitor.Tray.Tests`) | 8/8 PASS |
| Installer script tests (`host/tests/installer-scripts.tests.ps1`) | 22/22 PASS |
| `host/build.ps1`, `host/build-wizard.ps1`, `host/build-tray.ps1` | PASS — host `0.2.0`, wizard/tray file version `0.2.0.0` |
| `tools/build_package.py` + extraction verification | PASS — 194 files, archive and companion checksums verified |
| `tools/verify-package.ps1` on clean extraction | PASS — `OK: pacchetto PFMonitor 0.2.0 verificato.` |
| CI on PR #77 (run `51121862066`) and `main` `e0090de` (run `51123430476`) | PASS — Safety and tools, Core tests (Ubuntu), Widget compatibility (HomeCanvas app-ref), Host build and tests (Windows), Publish the catalogue |

Clean extraction additional checks: extracted `HomeCanvasPcStats.exe --version` printed `HomeCanvasPcStats 0.2.0`; `HomeCanvasPcStats.exe --once` exited 0 with valid schema 1 JSON (CPU/GPU usage and GPU temperature populated; `cpu_temp_unavailable` with null CPU temperature as expected without service/ACL access; no secrets); `verify-package.ps1` reported file versions `0.2.0.0`, widget `0.5.2`, 194 files and matching hashes; independent archive scan found no forbidden artifacts.

### 3.2 Anonymous download and published release state

Downloaded directly from the public release asset URLs without authentication:

- `PFMonitor-0.2.0-windows-x64.zip`: 180,187,957 bytes, SHA-256 `d42aac061bd99f196285d0d65440b14f98afa7c4a8e9aebe3929ddf9e8cc5cf0`, equal to the release body, first lines of `PFMonitor-0.2.0-SHA256SUMS.txt` and the GitHub asset digest.
- `PFMonitor-0.2.0-SHA256SUMS.txt`: 628 bytes, SHA-256 `c6174a5d19ca944e2e25e5fe9875456d27ab3e6a7d9b06213a19839163652f9a`, equal to the GitHub asset digest.
- Automatic source archive `https://github.com/dms1e4/PFMonitor/archive/refs/tags/v0.2.0.zip`: downloaded anonymously (1,549,273 bytes); GitHub also exposes the source tarball for tag `v0.2.0`.
- Public release API: `tag_name=v0.2.0`, `draft=false`, `prerelease=false`, `published_at=2026-12-22T17:39:08Z`; annotated tag `v0.2.0` dereferences to commit `e0090de0524445438830438a107e892871de274c`; release body contains all seven hashes (archive, checksum asset and five key files); asset list contains only the two intended assets.

From the folder containing the archive and checksum file (and after extracting `PFMonitor-0.2.0/`):

```text
PFMonitor-0.2.0-windows-x64.zip: OK
PFMonitor-0.2.0/host/artifacts/publish/win-x64/HomeCanvasPcStats.exe: OK
PFMonitor-0.2.0/host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe: OK
PFMonitor-0.2.0/host/artifacts/publish/tray-win-x64/PFMonitor.Tray.exe: OK
PFMonitor-0.2.0/exports/dms1e4_pc_stats_custom.dart: OK
```

### 3.3 Real hardware and component evidence

- Wizard #45 restyle, 8-step flow, responsive behavior and maintenance including `-Verify` were verified on the real PC/Pi by the user on 22/12/2026; outcome recorded in [`fase-6-pr45-wizard-restyle-report.md`](fase-6-pr45-wizard-restyle-report.md).
- Guided PawnIO download #43 was verified live on the target PC on 22/12/2026 (official installer SHA-256/version/signature verified and temporary file deleted, no installation executed); evidence in [`fase-6-pr43-pawnio-download-report.md`](fase-6-pr43-pawnio-download-report.md).
- Tray indicator #44 was verified on the target PC; evidence in [`fase-6-pr44-tray-report.md`](fase-6-pr44-tray-report.md).
- Host/widget security model and real path evidence remain in [`fase-5-e2e-report.md`](fase-5-e2e-report.md), [`fase-6-host-cert-pinning-report.md`](fase-6-host-cert-pinning-report.md), [`fase-6-pr14-rfc1918-client-report.md`](fase-6-pr14-rfc1918-client-report.md) and [`fase-6-pr14-widget-note-refs-report.md`](fase-6-pr14-widget-note-refs-report.md). CI also ran clean-package host install, `-Verify` and uninstall from the extracted 0.2.0 package on Windows (`Host build and tests` job).
- No token, SSH/sudo password, private key, private certificate, personal network address, local path or real secret is included in the release assets, notes, screenshots or this report.

## 4. Acceptance criteria

- [x] Release `v0.2.0` prepared on a dedicated branch (`release-0.2.0`), merged via PR #77 with green CI, and published only after separate explicit user approval of the version and release.
- [x] Tag `v0.2.0` points to verified `main` commit `e0090de` with green CI; `VERSION` `0.2.0`, host `HomeCanvasPcStats 0.2.0`, wizard/tray file versions `0.2.0.0`, widget `0.5.2`; documentation in English.
- [x] Release contains `PFMonitor-0.2.0-windows-x64.zip` with monorepo sources, prebuilt host/wizard/tray, host ZIP, widget/export, tools, docs, licenses and notices; separate `PFMonitor-0.2.0-SHA256SUMS.txt`; English notes; automatic GitHub source archives; no standalone `.exe` assets.
- [x] No PawnIO binaries, tokens, keys, certificates, configs, build junk, logs, legacy CA scripts or private package in package/assets/notes; self-signed certificate + SHA-256 pinning and no CA on the Pi documented.
- [x] Anonymous download and SHA-256 verification successful; clean extraction, `verify-package.ps1`, `build_package.py --verify`, wizard package probe, host `--version`/`--once` and archive scan successful.
- [x] No automatic update, no security/firewall/TLS/ACL/budget change; known non-blocking follow-ups tracked in #49 (service memory/long-run/sleep-wake test) and #62 (upstream Italian translation) plus separately approved upstream widget sync.

## 5. Follow-ups

- #49: optimize service memory within the approved budget (≤80 MB working set, ≤25 MB private bytes) or propose a revised budget with evidence, and complete a clean 12–24 h run including sleep/wake on stable hardware.
- #62 and upstream widget sync: sync widget `0.5.2` and Italian translation into HomeCanvas upstream only after new explicit user approval.
- Any further GitHub release, tag, asset upload or catalogue PR requires separate explicit user approval; there are no automatic updates.
