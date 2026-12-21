# Phase 6 Report — Final documentation and private package (#27)

- **Date:** 21/12/2026
- **Issue:** #27 — `[Fase 6] Preparare documentazione e pacchetto privato` (“[Phase 6] Prepare documentation and private package”)
- **Branch:** `fase-6/documentazione-pacchetto`
- **PR:** #51
- **Status:** final documentation and private package `PFMonitor-0.1.0-private.zip` prepared and verified; installation test from a clean extraction with the documented manual commands and wizard probe on the package verified; repository **still private**, no publication, public release, visibility change or HomeCanvas catalogue PR performed. Sanitized evidence only: no token, password, private key or private certificate in the package, in the logs or in this report.
- **References:** [`docs/package.md`](package.md), [`docs/install.md`](install.md), [`docs/api.md`](api.md), [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md), [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md), [`docs/fase-5-wizard-report.md`](fase-5-wizard-report.md).

## 1. Goal and constraints

Phase 6 (#27) completes the documentation after the end-to-end validation (#26) and prepares the private package with sources, self-contained `win-x64` host, guided Windows wizard (#39), host self-contained ZIP, version, SHA-256, third-party notices/licenses, PawnIO references (artifact **not included**) and installation and restore procedure. Security guarantees remain unchanged: HTTPS only with TLS verification, firewall restricted to the exact Pi IP and `Private` profile, non-administrator service `NT SERVICE\HomeCanvasPcStats`, no `LocalSystem`, no HTTP fallback, no port forwarding, no change to HVCI/driver blocklist, no silent download or inclusion of PawnIO, token never written to wizard logs/files/summaries nor to the package.

Constraint respected: the `dms1e4/PFMonitor` repository remains **private**; no public release, visibility change or PR to the HomeCanvas catalogue has been performed (publication and third-party library verification remain in #29, the GitHub release in #42, both only after explicit user approval).

## 2. Changes

- **`VERSION`** (`0.1.0`) and consistency with `<Version>` of `host/HomeCanvasPcStats/HomeCanvasPcStats.csproj` and `host/PFMonitor.Setup/PFMonitor.Setup.csproj` verified by tests and package.
- **`THIRD-PARTY-NOTICES.md`** and **`licenses/`**: notices/licenses for LibreHardwareMonitorLib `0.9.6` (MPL-2.0) and dependencies included in the self-contained host (BlackSharp.Core, DiskInfoToolkit, RAMSPDToolkit-NDD, HidSharp Apache-2.0, Mono.Posix.NETStandard, .NET packages and runtime MIT), wizard .NET/Windows Forms runtime, components derived from HomeCanvas-Widgets (MIT) and **PawnIO references with no artifact** (verified version 2.2.0, SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version `2.2.0.0`, signature `namazso.eu`; license/redistribution of the artifact not verified nor approved, therefore not included).
- **`tools/build_package.py`**: creation and verification of the private package; reads only git-tracked files (canonical content from the index, hence LF for texts and reproducible package on the same inputs), adds host, wizard and self-contained ZIP `host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip`, generates `SHA256SUMS.txt`, rejects forbidden files (PawnIO, `ca.key`/`server.key`/`server.crt`/`ca.crt`, `token.json`/`config.json`/`install.json`, `*.pfx`/`*.p12`/`*.pdb`, `bin/obj`, `.git`, untracked sources), embedded PEM keys/certificates and CR in `install-panel-ca.sh`; creates `dist/PFMonitor-0.1.0-private.zip` and `dist/PFMonitor-0.1.0-private.zip.sha256`, then extracts it into a temporary folder and verifies it. `--verify` verifies the archive or extracted folder (including the host/host ZIP comparison).
- **`tools/verify-package.ps1`**: on-field verification of an extracted folder without administrator privileges: `VERSION` and project versions, `SHA256SUMS.txt`, absence of missing/added/forbidden files, LF line ending of `install-panel-ca.sh`, `HomeCanvasPcStats.exe --version`, wizard file version, match of the executable with the self-contained ZIP; prints version and SHA-256 of host, wizard and host ZIP.
- **`tools/test_build_package.py`**: 10 tests on creation, verification, reproducibility, detection of tampering/missing/added files/wrong sidecar, rejection of PawnIO/keys/certificates/CRLF/inconsistent version/missing binaries, inclusion of tracked files only and real repository metadata.
- **Documentation:** `README.md` (Phase 6 status, private package, commands, structure, security), `docs/api.md` (host version `0.1.0` in the `/v1/health` example), `docs/install.md` finalized for the private package (checksum/provenance verification, version and SHA-256, absence of automatic update, wizard #39, PawnIO choice, Custom widget vs library, troubleshooting, updates, restore from a clean package, security), new `docs/package.md` with contents, creation, verification, installation and restore.
- **CI `.github/workflows/check.yml`:** `tools/test_build_package.py` in the `safety` job; in the `host` job (Windows) building host/wizard, creating the package, verifying the SHA-256 of the archive and of the `.sha256` file, clean extraction, `tools/verify-package.ps1`, `tools/build_package.py --verify`, wizard probe on the extracted package (`PFMONITOR_PACKAGE_TEST_ROOT`) and installation/verification/uninstallation test of the host from the clean folder using the documented manual commands.
- **`host/PFMonitor.Setup.Tests/WindowsProbeTests.cs`:** additional test (active only with `PFMONITOR_PACKAGE_TEST_ROOT`) running `WindowsSystemProbe.CollectInspection` on the extracted package: required/optional files present, host `0.1.0`, matching hash. Wizard tests go from 7 to 8.

## 3. Package contents and fingerprints

Private package: `PFMonitor-0.1.0-private.zip` (extracted into `PFMonitor-0.1.0/`), accompanied by `PFMonitor-0.1.0-private.zip.sha256`; inside `VERSION` = `0.1.0` and `SHA256SUMS.txt` with the SHA-256 fingerprint of all files. The archive hash is reported in the `.sha256` file, in PR #51 and in issue #27 (it cannot be included in a file contained in the archive itself).

| Artifact | Version | Size (bytes) | SHA-256 |
|---|---|---:|---|
| `host/artifacts/publish/win-x64/HomeCanvasPcStats.exe` | `0.1.0` (file `0.1.0.0`) | 96,172,356 | `b62b11a329db5eb590cc16ce0459c08d0bc0d252d36e9529939030a47f1e83ef` |
| `host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe` | `0.1.0` (file `0.1.0.0`) | 129,090,922 | `7b6f46b98f8bc9e6a773ae6f7932a0303a66965125d4d8fe6cd32b34dcda8bc6` |
| `host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip` (contains only `HomeCanvasPcStats.exe`) | `0.1.0` | 39,772,132 | `3340f627a3377100c6773f40c32c1d58723367d505e7d3ca8f2b2c71ff961f92` |

The executables were republished locally on 21/12/2026 with the documented commands (`host/build.ps1`, `host/build-wizard.ps1`) from this branch: host and wizard sources unchanged compared to #26/#39 (the #27 changes are documentation, packaging, tests and CI only), so the behaviour verified end-to-end in #26 remains valid. The files have different fingerprints from the 20/12/2026 build because single-file publishing is not byte-for-byte reproducible across builds; for this reason each package reports its own SHA-256 in `SHA256SUMS.txt` and in the `.sha256` file, which must be verified. The executables are not Authenticode-signed by the project.

## 4. Automated and local checks (21/12/2026)

| Check | Result |
|---|---|
| `python tools/test_build_package.py` | **10/10 PASS** |
| `python tools/build_package.py --out dist` | **PASS**, package created and verified; `SHA256SUMS.txt` covers all files (including host, wizard, host ZIP, scripts, licenses, documentation) |
| `python tools/build_package.py --verify dist/PFMonitor-0.1.0-private.zip` | **PASS**, `OK: pacchetto PFMonitor verificato.` (“OK: PFMonitor package verified.”) |
| Clean extraction into a temporary folder outside the repository and `tools/verify-package.ps1` | **PASS**, `OK: pacchetto PFMonitor 0.1.0 verificato.` (“OK: PFMonitor 0.1.0 package verified.”); host/wizard/host ZIP with the hashes in the table; host `HomeCanvasPcStats 0.1.0`, wizard file version `0.1.0.0` |
| `HomeCanvasPcStats.exe --version` from the extracted folder | **PASS**, `HomeCanvasPcStats 0.1.0` |
| `HomeCanvasPcStats.exe --once` from the extracted folder (without administrator privileges) | **PASS**, JSON schema 1 with CPU/GPU usage and GPU temp; `cpu.temp: null` with `cpu_temp_unavailable` because the non-privileged run does not have the PawnIO device ACL (expected behaviour) |
| `dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release` with `PFMONITOR_PACKAGE_TEST_ROOT` = clean folder | **8/8 PASS** (including `CollectInspection_RiconoscePacchettoEstrattoSeIndicato`: package recognized by the wizard, required/optional files present, host `0.1.0`, matching hash) |
| `dotnet test host/HomeCanvasPcStats.Tests/...` (Core) | **192/192 PASS** |
| `dotnet test host/PFMonitor.Setup.Core.Tests/...` | **64/64 PASS** |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/...` | **25/25 PASS** |
| `host/tests/installer-scripts.tests.ps1` | **19/19 PASS** |
| `python tools/export_custom_widget.py --check`, `test_export_custom_widget.py`, `test_catalogue.py`, `catalogue.py check` | **PASS** (export `exports/dms1e4_pc_stats_custom.dart` unchanged; 7 export tests, 20 tool tests, 1 add-on) |

Package security tests covered by `test_build_package.py`: rejection of `PawnIO_setup.exe` and PawnIO artifacts, embedded PEM keys/certificates, CRLF in `install-panel-ca.sh`, inconsistent versions, missing binaries, untracked files (do not enter the package), forbidden files in the verification folder, tampering of a file, missing/added files, invalid `SHA256SUMS.txt`, altered host ZIP or host ZIP with extra entries and mismatching `.sha256` sidecar. Since the package includes only git-tracked files and explicit artifacts, `ca.key`, `server.key`, `server.crt`, `ca.crt`, `token.json`, `config.json`, `install.json`, `bundle/`, `.git`, `bin/`, `obj/` or dirty local files cannot enter.

## 5. Test from a clean package and CI

The CI verification (`.github/workflows/check.yml`, job `Host build and tests (Windows)`) on a clean Windows runner, after building host and wizard and verifying `tools/verify-package.ps1` and the wizard probe, extracts `PFMonitor-0.1.0-private.zip` into a new folder and runs the documented manual commands from the extracted folder: `host\install.ps1` (without `-GenerateToken`, so no token printed in the logs), check that the executable installed in `C:\Program Files\HomeCanvasPcStats\` matches byte for byte the one in the package, `host\install.ps1 -Verify` and `host\uninstall.ps1 -RemoveData` with verification that `C:\Program Files\HomeCanvasPcStats` and `C:\ProgramData\HomeCanvasPcStats` are removed. The PawnIO device is not present on the runner: `-Verify` reports expected `[WARN]` for PawnIO and `[OK]` for service, firewall, certificates/CA and `/v1/health` over HTTPS (`HTTP 200` without token). The required CI checks of PR #51 are recorded in the PR itself.

On the target PC the end-to-end validation with wizard #39 (with and without PawnIO, public CA on the Pi, Custom widget, token, TLS, firewall, maintenance, uninstall) is the one in #26 ([`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md)); in #27 the package was verified locally from a clean extraction with `verify-package.ps1`, `build_package.py --verify`, `HomeCanvasPcStats.exe --version`/`--once` and wizard probe. The state of the test PC and Pi was not changed by #27 (no token or certificate regenerated on the PC, no change to the Pi).

## 6. Acceptance criteria

- [x] Complete documentation (`README.md`, `docs/api.md`, `docs/install.md`, `docs/package.md`, `THIRD-PARTY-NOTICES.md`, `licenses/`) consistent with #26, wizard #39, private package and troubleshooting; free of secrets.
- [x] Private package verifiable with version (`VERSION` `0.1.0`) and SHA-256 of host and wizard (table §3, `SHA256SUMS.txt`, `verify-package.ps1`, archive `.sha256`), with documented installation and restore procedure (`docs/package.md`, `docs/install.md` sections 2–7, 9, 11).
- [x] Checksum verification, clean extraction, wizard probe and installation/verification/uninstallation test from a clean package with the documented manual commands (Windows CI); no PawnIO or secret in the package.
- [x] Documented that the checksum detects corruption/tampering but does not replace trust in provenance and that no automatic update exists (`docs/package.md` §3.3, `docs/install.md` §3.3/§9.1, `README.md`).
- [x] Private repository; no publication, public release or HomeCanvas catalogue PR performed.

## 7. Limitations and follow-ups

- The real test on the Pi and the complete wizard path (with and without PawnIO, public CA, Custom widget, token) remain the evidence of #26/#39; in #27 they were not repeated because the package does not modify functional code and the PC/Pi state was not touched.
- #28 (all documentation translated into English) is completed; #37 (README with the `beautify-github-readme` skill), #29 (publication, third-party library and catalogue PR after explicit approval), #42 (GitHub release 0.1.0 after approval), #43-#45 and #49 remain open.
- Third-party license texts are included in `licenses/`. The repository does not yet declare its own license for PFMonitor sources: the choice must be made before publication (#29/#42).
