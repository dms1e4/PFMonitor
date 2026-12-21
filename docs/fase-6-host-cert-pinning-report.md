# Phase 6 report — host-side self-signed certificate, SHA-256 fingerprint and legacy CA cleanup (#58)

- **Date:** 21/12/2026
- **Issue:** #58 — PR #14 review follow-up: no CA on the panel; self-signed PC certificate pinned by SHA-256 in the widget; host, installer, wizard, package, CI and documentation aligned.
- **Branch:** `fase-6/pr14-cert-pinning-host`, stacked on `fase-6/pr14-english-pinning-provenance` (#56/#57/#59) because the host/wizard flow is coordinated with the widget pinning change.
- **Status:** implemented and verified locally with automated tests, host/wizard publish and clean extracted package verification. **Real PC/Pi manual verification of the new self-signed/fingerprint flow is still pending** (see section 4).
- **References:** `host/InstallerCertificates.ps1`, `host/install.ps1`, `host/InstallerVerify.ps1`, `host/HomeCanvasPcStats/Hosting/HostCertificate.cs`, `host/PFMonitor.Setup/`, `host/PFMonitor.Setup.Core/`, `tools/build_package.py`, `tools/verify-package.ps1`, `.github/workflows/check.yml`, `docs/install.md`, `docs/api.md`, `docs/package.md`, `docs/development.md`, `README.md`, `AGENTS.md`, `PIANO_PC_STATS.md`.

## 1. Changes

### Host and certificate

- Removed local CA generation/management (`ca.crt`, `ca.key`, `New-LocalCertificateAuthority`, `ValidateCertificateAuthority`, `-RotateCa`, `-ExportCaTo`, CA rotation and export).
- `New-ServerCertificate` now creates a **self-signed server certificate** for `ListenAddress`: SAN `IP:<ListenAddress>`, EKU `serverAuth`, `basicConstraints CA:FALSE`, keyUsage `digitalSignature`/`keyEncipherment`, RSA 2048, SHA-256 signature, PEM `server.crt`/`server.key` with restricted ACLs; validated with `ValidateSelfSignedServerCertificate` (including self-signature verification). `ValidateServerCertificate` validates SAN, serverAuth, CA:FALSE, keyUsage, validity, key strength and private-key match without any CA, so an existing valid CA-signed certificate can also be retained and pinned.
- `Resolve-CertificatePlan` preserves a valid existing certificate byte-for-byte **without automatic renewal near expiry**; regenerates only when missing/invalid/expired, when the IP/SAN changes or with `-RenewCertificate`. `Save-ManagedCertificatePlan` writes/keeps `server.crt`/`server.key` and removes obsolete `ca.crt`/`ca.key` from `%ProgramData%\HomeCanvasPcStats`.
- `GetCertificateSha256` returns lowercase hex of the DER; `install.ps1`, `-Verify` and the wizard print `Certificate fingerprint (SHA-256): <64 hex>`. `install.json` now stores `certificateFingerprint`, `serverExpiresUtc` and `externalCertificate`; old `managedCa`/`caExportPath`/`caExpiresUtc` fields are no longer written (legacy JSON remains readable for compatibility).
- `-RotateCa` and `-ExportCaTo` stay declared only to return a clear removal error; the installer summary shows the fingerprint, the tile instruction, the certificate expiry, the explicit `-RenewCertificate` command and a warning when the certificate is new/regenerated.
- `InstallerVerify.ps1` validates the server certificate without a CA, checks for absence of legacy CA files and checks `GET /v1/health` with a TLS callback pinned to the expected SHA-256 and SAN/host/port (`Test-PinnedServerCertificate` rejects wrong fingerprint, wrong SAN, wrong host/port and missing certificate). Token behavior is unchanged (200 with token, expected 401 without token when required; no token printed/saved).
- `HostCertificate.Validate` continues to reject CA certificates, wrong SAN, missing EKU, missing/invalid basicConstraints or keyUsage, weak keys and invalid/expired certificates.
- `uninstall.ps1` unchanged in behavior; it removes only service/own firewall rule and restores the PawnIO device ACL.

### Wizard (`PFMonitor.Setup.exe` / Core)

- Removed the CA page and OpenSSH/`scp`/`ssh` flow: `PagePanelCa`, `BuildPanelCaPage`, `InstallPanelCaAsync`, `CommandBuilder.BuildPanelCaCommands`/`BuildRotateCa`, `PackageLocator.PanelCaScript`, `SummaryBuilder.BuildPanelCaNote`, `CaCertificateGuard`, `OutputParser.ParsePanelCaOutput`, OpenSSH probe fields and related tests.
- Replaced it with the **certificate fingerprint page**: shows `Certificate fingerprint (SHA-256)` read from `install.json` or the last `install.ps1`/`-Verify` output, **Copia impronta**, **Aggiorna**, tile instructions, expiry, **Apri HomeCanvas** and the legacy CA cleanup commands. The final page and copyable summary show the fingerprint plus a **Copia impronta** button.
- Maintenance: removed **Ruota CA e certificato (-RotateCa)**; **Rinnova certificato server** (`-RenewCertificate`) confirms regeneration, shows the new fingerprint in a dialog and status line and warns to update the tile; the fingerprint page refreshes.
- `OutputParser` extracts and normalizes the fingerprint from installer/verify output; `PackageLocator` no longer requires `tools/install-panel-ca.sh`; `InstallMetadata` parses old and new `install.json`; `SummaryBuilder` builds fingerprint/tile text and the legacy CA cleanup command.
- PawnIO flow (explicit consent, hash/version/Authenticode verification, no silent download, no packaged artifact) and service/firewall/ACL/token rules are unchanged.

### Pi CA flow, packaging and CI

- Deleted `tools/install-panel-ca.sh` and `tools/test_install_panel_ca.sh`.
- `tools/build_package.py` and `tools/verify-package.ps1` no longer require the CA script and explicitly reject legacy CA scripts; package construction/verification keeps forbidding `ca.crt`/`ca.key`/private keys/certificates, PawnIO and build outputs.
- `.github/workflows/check.yml`: removed the Pi CA installer test step; the other checks remain.
- Updated `docs/install.md` (fingerprint flow, legacy CA cleanup procedure with `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt`, `update-ca-certificates --fresh`, `/tmp/pfmonitor-ca.crt`, `/tmp/install-panel-ca.sh`, HomeCanvas restart, migration and maintenance), `docs/api.md`, `docs/package.md`, `docs/development.md`, `README.md`, `AGENTS.md`, `PIANO_PC_STATS.md`.

### Migration and legacy cleanup

- Existing valid CA-signed `server.crt`/`server.key` are structurally valid and are kept byte-for-byte and pinned; replacing them with a self-signed certificate is explicit (`-RenewCertificate`) and changes the fingerprint to update in the tile. Legacy `ca.crt`/`ca.key` in `%ProgramData%\HomeCanvasPcStats` are removed by `install.ps1` and flagged by `-Verify` if still present.
- Existing public CA on the Pi: remove `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt`, run `sudo update-ca-certificates --fresh`, remove `/tmp/pfmonitor-ca.crt` and `/tmp/install-panel-ca.sh`, restart HomeCanvas. The commands are in the guide (section 2.5/6.2/11.3) and on the wizard fingerprint page.

## 2. Automated verification evidence (sanitized)

| Check | Result |
|---|---|
| `dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release` | **PASS** — 192/192 |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release` | **PASS** — 26/26 (self-signed `HostCertificate`, CA/SAN/EKU/keyUsage/weak-key/expiry rejection, TLS pinning callback rejecting wrong pinned certificate and wrong SAN) |
| `dotnet test host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj -c Release` | **PASS** — 63/63 (metadata compatibility, fingerprint normalization, parser, summary/cleanup text, removed CA commands) |
| `dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release` | **PASS** — 8/8 (wizard form build/layout, fingerprint box/copy state, packaged wizard probe when `PFMONITOR_PACKAGE_TEST_ROOT` set) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **PASS** — 21/21 (self-signed generation/validation, byte-for-byte retention, no renewal 1 minute before expiry, explicit renewal new fingerprint, IP/SAN change, legacy CA-signed migration and CA file cleanup, metadata, summary, `-Verify` CA residue failure, TLS pin rejection, removal errors for `-RotateCa`/`-ExportCaTo`, wizard static constraints) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1` | **PASS** — `HomeCanvasPcStats.exe` SHA-256 `185055b252afaaa4b6e4baea00f323f360aba006fd1fd3cf4bf33b7d30e91ab3` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1` | **PASS** — `PFMonitor.Setup.exe` file version `0.1.0.0`, SHA-256 `452fc7a2aa12cd2c1ef3d834a879fb7a54b1369b7cbaac6eae4056d75f9d9fff` |
| `python3 tools/test_catalogue.py` (with `PYTHONUTF8=1`) | **PASS** — 20/20 |
| `python3 tools/test_fake_host.py` | **PASS** — skipped in this Windows environment (no OpenSSL on PATH); no change to fake host |
| `python3 tools/export_custom_widget.py --check` | **PASS** — current and valid, 94,218 bytes |
| `python3 tools/test_export_custom_widget.py` | **PASS** — 7/7 |
| `python3 tools/test_build_package.py` | **PASS** — 10/10 (legacy CA scripts rejected, CRLF shell rejection, package creation/verification) |
| `python3 tools/catalogue.py check` | **PASS** — 1 add-on checked, no errors (maintainer note only on permission `network`) |
| `python3 tools/build_package.py --out dist` + `tools/verify-package.ps1` on clean extraction + `build_package.py --verify` | **PASS** — package `PFMonitor-0.1.0-private.zip` created and verified, all `SHA256SUMS.txt` entries match, host/wizard/host ZIP consistent, no legacy CA scripts/PawnIO/secrets, wizard probe on extracted package 8/8 |

Notes: no tokens, private keys, private certificates or personal paths are included in this report; only dummy test values appear in tests. Tests were executed on Windows with PowerShell 5.1 and .NET SDK 10.

## 3. Manual verification still required on real PC/Pi

The maintainer has not yet run the updated Windows host/wizard flow on the real target. The following checklist from issue #58 remains pending real execution (do not mark complete without sanitized evidence):

- [ ] Clean installation with the wizard and with `install.ps1`; fingerprint shown and copied; tile with pinning connects; impostor certificate rejected without token.
- [ ] Reinstallation preserves the certificate/fingerprint byte-for-byte; explicit `-RenewCertificate` changes the fingerprint and requires updating the tile; `-Verify` passes.
- [ ] No CA on the Pi; legacy CA cleanup verified on a Pi where `pfmonitor-host-ca.crt` was previously installed (removal, `update-ca-certificates --fresh`, tmp files removed, HomeCanvas restart).
- [ ] Verified package and green CI on the PR; sanitized evidence recorded.

## 4. Acceptance criteria status

- [x] Host no longer generates CA/`ca.crt`/`ca.key`; uses self-signed server certificate valid for the IP (SAN, serverAuth, non-CA, key ≥2048) and preserves it on reinstall/update until explicit renewal; no automatic renewal near expiry.
- [x] `install.ps1`, `-Verify` and wizard show the SHA-256 fingerprint ready for the tile; explicit renewal shows the new fingerprint and warns to update the tile; IP change handled and documented.
- [x] `-Verify` and health check use pinning of the self-signed server certificate (no accept-all callback, no CA on panel); service, firewall, PawnIO ACL, token and security guarantees unchanged.
- [x] No script/page/package/CI flow installs a CA on the Pi; docs and wizard explain legacy CA cleanup; no CA/`install-panel-ca.sh` installation references in user paths.
- [x] Automated tests, local CI-equivalent checks and verified clean package completed with sanitized evidence; no secrets/private keys/private certificates in repository/evidence.
- [ ] Real PC/Pi manual verification completed (section 3 item, pending hardware execution).
