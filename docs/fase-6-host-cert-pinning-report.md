# Phase 6 report — host-side self-signed certificate, SHA-256 fingerprint and legacy CA cleanup (#58)

- **Date:** 21/12/2026
- **Issue:** #58 — PR #14 review follow-up: no CA on the panel; self-signed PC certificate pinned by SHA-256 in the widget; host, installer, wizard, package, CI and documentation aligned.
- **Branch:** `fase-6/pr14-cert-pinning-host`, rebased on updated `main` after PR #63 (`751140f`, #56/#57/#59).
- **Status:** implemented and verified with automated tests, clean extracted package verification and **real Windows PC / Raspberry Pi verification** (sanitized evidence below). No token, password, session cookie, private key or private certificate is transcribed in this report or in the repository.
- **References:** `host/InstallerCertificates.ps1`, `host/install.ps1`, `host/InstallerVerify.ps1`, `host/HomeCanvasPcStats/Hosting/HostCertificate.cs`, `host/PFMonitor.Setup/`, `host/PFMonitor.Setup.Core/`, `tools/build_package.py`, `tools/verify-package.ps1`, `.github/workflows/check.yml`, `docs/install.md`, `docs/api.md`, `docs/package.md`, `docs/development.md`, `README.md`, `AGENTS.md`, `PIANO_PC_STATS.md`.

## 1. Changes

### Host and certificate

- Removed local CA generation/management (`ca.crt`, `ca.key`, `New-LocalCertificateAuthority`, `ValidateCertificateAuthority`, `-RotateCa`, `-ExportCaTo`, CA rotation and export).
- `New-ServerCertificate` creates a **self-signed server certificate** for `ListenAddress`: SAN `IP:<ListenAddress>`, EKU `serverAuth`, `basicConstraints CA:FALSE`, keyUsage `digitalSignature`/`keyEncipherment`, RSA 2048, SHA-256 signature, PEM `server.crt`/`server.key` with restricted ACLs; validated with `ValidateSelfSignedServerCertificate` (including self-signature verification). `ValidateServerCertificate` validates SAN, serverAuth, CA:FALSE, keyUsage, validity, key strength and private-key match without a CA, so an existing valid CA-signed certificate can also be retained and pinned.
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
| `python3 tools/test_fake_host.py` | **PASS** — skipped in the local Windows environment (no OpenSSL on PATH); CI on Linux runs it |
| `python3 tools/export_custom_widget.py --check` | **PASS** — current and valid, 94,218 bytes |
| `python3 tools/test_export_custom_widget.py` | **PASS** — 7/7 |
| `python3 tools/test_build_package.py` | **PASS** — 10/10 (legacy CA scripts rejected, CRLF shell rejection, package creation/verification) |
| `python3 tools/catalogue.py check` | **PASS** — 1 add-on checked, no errors (maintainer note only on permission `network`) |
| `python3 tools/build_package.py --out dist` + `tools/verify-package.ps1` on clean extraction + `build_package.py --verify` | **PASS** — package `PFMonitor-0.1.0-private.zip` created and verified, all `SHA256SUMS.txt` entries match, host/wizard/host ZIP consistent, no legacy CA scripts/PawnIO/secrets, wizard probe on extracted package 8/8 |

## 3. Real PC / Raspberry Pi verification (sanitized)

Environment: Windows PC `192.168.1.213` (`Private` network), Raspberry Pi `192.168.1.221` (`raspi-canvas`), HomeCanvas `2.1.1+14` at pinned `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03`, widget updated from `0.4.1` to `0.5.0` from the third-party library `dms1e4/PFMonitor` (build completed in 251 s; schema exposes the `fingerprint` option `Certificate fingerprint (SHA-256)`). No secret was written to evidence; only public certificate metadata/fingerprints and sanitized outputs are recorded.

### 3.1 Legacy CA cleanup on the Pi (old CA previously installed)

- **Before:** `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` present (root:root 0644, 1448 bytes); `/tmp/pfmonitor-ca.crt` and `/tmp/install-panel-ca.sh` present; `curl https://192.168.1.213:8765/v1/health` returned `HTTP=401` (TLS trusted by the old CA, authentication missing).
- **Cleanup:** `sudo rm -f /usr/local/share/ca-certificates/pfmonitor-host-ca.crt`; `sudo update-ca-certificates --fresh` (`148 added, 0 removed`); removed `/tmp/pfmonitor-ca.crt` and `/tmp/install-panel-ca.sh`; restarted `homecanvas.service` (`active`).
- **After:** CA file, tmp cert and tmp script all absent; `curl` now fails with `SSL certificate problem: unable to get local issuer certificate` (exit 60), confirming the old CA trust is gone. The widget 0.5.0 works by pinning the PC certificate fingerprint instead.

### 3.2 Migration of an existing CA-signed host installation (PC)

- **Before:** data folder contained `ca.crt`, `ca.key`, `server.crt`, `server.key`, `token.json`, legacy `install.json` (`managedCa: true`, `caExportPath`, `caExpiresUtc`); certificate `CN=PFMonitor Host 192.168.1.213`, issuer `CN=PFMonitor Local CA`, fingerprint `ef0e5165968c76e6590dee9c583000c5574fffb3ac4815d9a9a002b7d26db876`, valid until `2028-01-22T13:43:34Z`.
- **New `install.ps1` reinstall without `-GenerateToken`:** output `Certificato server esistente conservato byte per byte (motivo: certificato server esistente valido).`, same fingerprint, `Rimossi file CA obsoleti dalla cartella dati: ca.crt, ca.key.`, service/firewall/PawnIO ACL checks OK, `GET /v1/health` with TLS pinning `HTTP 401 atteso senza token` (existing token kept, not printed), `Verifica post-installazione completata: OK.`.
- **After:** file SHA-256 of `server.crt` (`1d63aba5...`) and `server.key` (`57e0e5c1...`) unchanged; `ca.crt`/`ca.key` absent; `install.json` rewritten with `certificateFingerprint` and `serverExpiresUtc`, no CA fields. This confirms migration preserving the existing certificate and pinning it.

### 3.3 Clean installation with `install.ps1`

- `uninstall.ps1 -RemoveData` from the previous state removed service, firewall rule and data (`ProgramData` and `ProgramFiles` absent after); then clean `install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -Port 8765 -PanelUser semos` without token.
- Output: `Generato certificato server self-signed con SAN IP:192.168.1.213.`, `Certificate fingerprint (SHA-256): 99aeb7d70a3e6386bebc48b6e85b8a09df63c20b4912c7dd26b921b42deb4243`, expiry `2028-01-22 16:48 UTC`, new-fingerprint warning, all service/firewall/ACL `[OK]`, certificate/health pinning `HTTP 200`, `Verifica post-installazione completata: OK.`.
- Post-state: only `bundle`, `config.json`, `install.json`, `server.crt`, `server.key`; `ca.crt`/`ca.key` absent; `token.json` absent and `tokenRequired: false`; certificate subject = issuer = `CN=PFMonitor Host 192.168.1.213`, valid `2026-12-21T16:43:51Z`–`2028-01-22T16:48:51Z`, `ValidateSelfSignedServerCertificate` OK; `install.json` includes `certificateFingerprint` equal to the printed fingerprint and `serverExpiresUtc`.
- Pi `openssl s_client` returned `subject=CN=PFMonitor Host 192.168.1.213`, `issuer=CN=PFMonitor Host 192.168.1.213`, `X509v3 Subject Alternative Name: IP Address:192.168.1.213`, `sha256 Fingerprint=99:AE:B7:...:EB:42:43` matching the installer output; `-Verify` printed the same `Certificate fingerprint (SHA-256)` and passed with pinned `/v1/health`.

### 3.4 Tile with pinning and impostor rejection

- HomeCanvas tile (`wpcstatslib01`, page 3 “Test PC stats”) set to `Address=https://192.168.1.213:8765`, `Certificate fingerprint (SHA-256)=99aeb7...` (then updated after renewals); `/api/render` of the real widget showed live values (`CPU 31 °C / 3%`, `GPU 44 °C / 1%`, `Updated now`), CPU/GPU side by side, no TLS/pin error.
- **Impostor test:** temporary Pi-side fake host on `192.168.1.222:8765` with a different self-signed certificate (`fingerprint=2766ceef...`), temporary private IP alias on `wlan0`, tile temporarily pointed to `https://192.168.1.222:8765` keeping the real PC pin and a dummy test token. Rendered tile showed `The PC's certificate doesn't match the fingerprint in this tile's settings...` (TLS/pin state); the fake host `--request-log` file was **absent** (zero HTTP requests/tokens reached the impostor). Temporary alias, fake host and temp files were removed and the tile was restored.

### 3.5 Reinstallation stability and explicit renewal

- **Reinstall without `-GenerateToken`:** output `Certificato server esistente conservato byte per byte`, same fingerprint `99aeb7d7...`; file SHA-256 of `server.crt` (`21ec7ccb...`), `server.key` (`17f62871...`) and `install.json` byte content identical before/after; verification OK.
- **Explicit `-RenewCertificate`:** output `Certificato server rigenerato (rinnovo certificato server richiesto (-RenewCertificate)).`, new fingerprint `c5a818f31751e329529f64c98a4c248546a45f3f6d575bcbb8d916eed5e929aa`, new expiry `2028-01-22 17:10 UTC`, warning `La nuova impronta SHA-256 e' cambiata: aggiornare l'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas e salvare.`, verification OK.
- After renewal `server.crt` and `server.key` hashes changed (`2b579bdb...`, `ea7cace2...`); the tile still configured with the old fingerprint showed the TLS/pin error (with dimmed `Last data`), and after updating **Certificate fingerprint (SHA-256)** to `c5a818...` and saving, the rendered tile showed live CPU/GPU values again. `-Verify` printed the new fingerprint and passed.

### 3.6 Clean installation with the wizard from the extracted package

- Uninstalled previous host with `uninstall.ps1 -RemoveData` (`ProgramData`/`ProgramFiles` absent, service/firewall absent).
- Started `PFMonitor.Setup.exe --root <extracted package>` (wizard SHA-256 `452fc7a2...`) with UAC; configuration `192.168.1.221` / `192.168.1.213` / user `semos` / port `8765`, **Genera un nuovo token** selected; PawnIO page **Continua senza PawnIO**; host installation/verification completed. The user visually confirmed the **Impronta SHA-256 del certificato server del PC** page showed `Certificate fingerprint (SHA-256)` and used **Copia impronta**, and copied the token from the masked final field (simulated clipboard read only to update the tile; clipboard cleared; token never printed or written to evidence).
- Post-state: `server.crt`/`server.key` present, `token.json` present, `config.json` `tokenRequired: true`, no `ca.crt`/`ca.key`; certificate subject=issuer `CN=PFMonitor Host 192.168.1.213`, fingerprint `73865b64078357b8953e71f59357e9191de45c2879c0c42bc8de248ffb3e5759`, valid `2026-12-21T17:08:09Z`–`2028-01-22T17:13:09Z`; `install.json` includes the fingerprint/expiry; `-Verify` printed the fingerprint and passed with `HTTP 401 atteso senza token, autenticazione Bearer attiva`.
- Tile updated to the wizard fingerprint and token (stored by HomeCanvas as documented, masked in GET); rendered tile showed live CPU/GPU values (`CPU 32 °C / 3%`, `GPU 38 °C / 0%`), no error.

### 3.7 Package and CI

- Package `PFMonitor-0.1.0-private.zip` created from the branch and verified after clean extraction with `tools/verify-package.ps1` and `build_package.py --verify` (host SHA-256 `185055b2...`, wizard SHA-256 `452fc7a2...`, host ZIP consistent, no legacy CA scripts/PawnIO/secrets); wizard probe on the extracted package 8/8.
- CI on the PR (Safety and tools, Widget compatibility, Core tests, Host build and tests, catalogue check) is required before merge; results are tracked on the PR.

## 4. Acceptance criteria status

- [x] Host no longer generates CA/`ca.crt`/`ca.key`; uses self-signed server certificate valid for the IP (SAN, serverAuth, non-CA, key ≥2048) and preserves it on reinstall/update until explicit renewal; no automatic renewal near expiry.
- [x] `install.ps1`, `-Verify` and wizard show the SHA-256 fingerprint ready for the tile; explicit renewal shows the new fingerprint and warns to update the tile; IP change handled and documented.
- [x] `-Verify` and health check use pinning of the self-signed server certificate (no accept-all callback, no CA on panel); service, firewall, PawnIO ACL, token and security guarantees unchanged.
- [x] No script/page/package/CI flow installs a CA on the Pi; docs and wizard explain legacy CA cleanup; no CA/`install-panel-ca.sh` installation references in user paths.
- [x] Automated tests, local CI-equivalent checks and verified clean package completed with sanitized evidence; no secrets/private keys/private certificates in repository/evidence.
- [x] Real PC/Pi verification completed: clean install with `install.ps1` and wizard, fingerprint shown/copied, tile pinning connected, impostor rejected with zero requests/token, reinstall preserved certificate/fingerprint, explicit renewal changed fingerprint and required tile update, `-Verify` passed, no CA on Pi, legacy CA cleanup verified on the Pi where it was previously installed.
