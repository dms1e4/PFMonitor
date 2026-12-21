# PFMonitor development notes

This document collects the developer-facing details moved out of the root `README.md`: repository layout, implementation overview, host data and security internals, local checks, packaging, build commands and project evidence. User installation and configuration are in [`install.md`](install.md); the API contract is in [`api.md`](api.md); package details are in [`package.md`](package.md).

## 1. Repository layout

```text
assets/readme/hero.svg           # README hero (pure SVG, GitHub-safe)
README.md                        # overview, real proof, install and first use
docs/
  install.md                     # step-by-step multi-device user guide (#25 + wizard #39)
  api.md                         # API contract (schema 1)
  package.md                     # 0.1.0 package: contents, creation, verification, install/recovery (#27)
  development.md                 # this document: developer notes and evidence
  fase-0-report.md               # Phase 0 evidence
  fase-3-report.md               # Phase 3 real verification evidence (#20)
  fase-3-setup-report.md         # guided setup real verification evidence (#23)
  fase-3-pawnio-acl-report.md    # PawnIO ACL and CPU temperature real verification evidence (#22)
  fase-4-report.md               # Phase 4 evidence: widget, cache, states and fake host (#21)
  fase-4-onboarding-report.md    # onboarding, actionable messages and Custom widget evidence (#24)
  fase-4-layout-responsive-report.md # responsive layout, HomeCanvas limits and test evidence (#46)
  fase-5-wizard-report.md        # guided Windows wizard implementation, test and manual verification evidence (#39)
  fase-5-e2e-report.md           # end-to-end validation evidence wizard + HomeCanvas + real network (#26)
  fase-6-package-report.md       # original 0.1.0 private package evidence (#27), superseded by the public release (#42)
  fase-6-readme-report.md        # README refresh, visual asset and audit evidence (#37)
  fase-6-publication-report.md   # public repository, MIT license and HomeCanvas library verification (#29)
  fase-6-pr14-report.md          # British English l10n, certificate pinning and Windows provenance (#56/#57/#59)
  fase-6-host-cert-pinning-report.md # self-signed host certificate, SHA-256 fingerprint and legacy CA cleanup (#58)
  fase-6-pr14-rfc1918-client-report.md # RFC 1918-only validation, one client per tile, host keep-alive, preview/screenshot and parser description (#60/#61)
  fase-6-pr14-widget-note-refs-report.md # simple CPU temperature note and qualified PFMonitor issue references in widget/export (#66/#67)
  fase-6-release-report.md       # public v0.1.0 GitHub release: tag, assets, SHA-256, anonymous download and clean-package evidence (#42)
host/
  HomeCanvasPcStats.Core/        # net10.0: JSON contract, pure sampling, config/token/API
  HomeCanvasPcStats/             # net10.0-windows: Windows providers, service, HTTPS, CLI
  HomeCanvasPcStats.Tests/       # Core tests (net10.0, also run on Linux)
  HomeCanvasPcStats.Host.Tests/  # Windows host tests (TLS, API, certificate, CLI)
  HomeCanvasPcStats.slnx
  PFMonitor.Setup.Core/          # net10.0: validation, network preflight, output parsers, token vault, commands, PawnIO policy (#39)
  PFMonitor.Setup/               # net10.0-windows: guided UAC WinForms wizard PFMonitor.Setup.exe (#39)
  PFMonitor.Setup.Core.Tests/    # wizard Core tests (net10.0, also run on Linux)
  PFMonitor.Setup.Tests/         # wizard Windows probe/form tests (net10.0-windows)
  InstallerCommon.ps1            # testable PowerShell functions (ACL, firewall, token, atomic writes)
  InstallerCertificates.ps1      # self-signed server certificate, idempotent plan, SHA-256 fingerprint, legacy CA cleanup
  InstallerPawnio.ps1            # PawnIO device ACL restricted to the service account and restore (#22)
  InstallerVerify.ps1            # verification of service, firewall, PawnIO ACL, server certificate and pinned TLS /v1/health
  install.ps1                    # service, self-signed certificate, firewall, token, fingerprint summary, -Verify
  uninstall.ps1                  # service and own rule removal
  build.ps1                      # self-contained single-file host win-x64 publish
  build-wizard.ps1               # self-contained single-file wizard win-x64 publish (#39)
  tests/                         # PowerShell function tests
widgets/dms1e4_pc_stats/         # complete HomeCanvas add-on + parser + tests + screenshot
exports/dms1e4_pc_stats_custom.dart # single-file export generated for Custom widgets (current widget 0.5.2; v0.1.0 package has 0.5.1)
tools/                           # catalogue.py and library tools + fake_host.py
tools/export_custom_widget.py    # generates/verifies the single-file export (#24)
tools/test_export_custom_widget.py # Custom widget export tests (#24)
templates/                       # add-on templates (dart, json)
VERSION                          # 0.1.0, host/wizard/package version
LICENSE                          # PFMonitor MIT License
THIRD-PARTY-NOTICES.md           # third-party notices/licenses and PawnIO references (not included)
licenses/                        # full third-party license texts
tools/build_package.py           # 0.1.0 release package creation and verification (#27/#42)
tools/build_release.ps1          # clean-checkout release build, full checks, package and clean-extraction verification (#42)
tools/verify-package.ps1         # extracted package verification: version, current widget 0.5.2 (published v0.1.0 archive: 0.5.1), SHA-256, files, no secrets/PawnIO
tools/test_build_package.py      # automatic package rules tests (#27/#42)
.github/workflows/check.yml      # CI: safety/tools, widget, Core, host, wizard, package, index publish
app-ref                          # HomeCanvas commit used for widget and tests
.flutter-version                 # pinned Flutter version
```

## 2. Implementation overview

### Core (`host/HomeCanvasPcStats.Core/`, `net10.0`)

JSON contract models and parser/serializer, pure sampling and hosting logic (configuration, token hash, routing/auth, HTTP parser). Testable on Linux.

### Windows host (`host/HomeCanvasPcStats/`, `net10.0-windows`)

GUI-less Windows service, minimal HTTPS/1.1 listener on `SslStream` (TLS 1.2/1.3, no HTTP listener), only `GET /v1/health` and `GET /v1/stats`, optional bearer token with salted hash and atomic rotation, CLI `--once`, `--version`, `--rotate-token`. Windows providers for `GetSystemTimes`, DXGI, LibreHardwareMonitorLib (`0.9.6`) and PDH fallback `GPU Engine` (`System.Diagnostics.PerformanceCounter` `10.0.16`).

- **CPU limit above 64 processors:** `GetSystemTimes` covers only the calling processor group; the host detects multiple active processor groups and returns `cpu.usage: null` with `cpu_usage_unavailable` instead of a partial percentage.
- **CPU temperature:** read via LibreHardwareMonitor. With PawnIO installed separately and the device ACL set by `install.ps1` (full access only to SYSTEM, Administrators and the virtual service account), the service account reads the CPU sensors (`CPU Package`) and `cpu.temp` is numeric without `cpu_temp_unavailable`. If PawnIO is missing or the device is not accessible, the service continues with least privilege and returns `cpu.temp: null` with `cpu_temp_unavailable` (the widget shows `n/a` with the simple `CPU temperature unavailable` note). Actual values depend on hardware and drivers and must be verified on the target.

### HomeCanvas widget (`widgets/dms1e4_pc_stats/`)

- **Descriptor and options (#56, #57, #59):** add-on named "PC stats", 🖥️ icon, Home lab category, `network` permission, 3×3 default and recommended, 2×2 minimum and `fitsItself: true`. Description in British English with the PFMonitor repository URL, service/firewall/optional PawnIO disclosure and `n/a`/`cpu_temp_unavailable` behavior. Options `address` (HTTPS with RFC 1918 private IPv4 and explicit port), `name` (showing 3×3/3×2/4×3 and minimum 2×2), `refresh` (2/3/5/10 s, default 2), `token` (`OptionKind.secret`, empty if not required) and `fingerprint` (**Certificate fingerprint (SHA-256)**, 64 hex characters, accepting uppercase/lowercase and `:`/spaces). All visible tile text uses `tr('widget.dms1e4_pc_stats.*', '<British English>')`, with keys extracted into HomeCanvas `l10n/en-GB.arb`; descriptor/preview strings are British English and the preview reads `Updated now`. The preview uses British English lines `PC stats`, `CPU  12%  ·  54 °C`, `GPU  33%  ·  61 °C` and `Updated now` at a scale (0.10 for the CPU/GPU lines) that keeps the whole `°C` fully visible without fade or clipping in the 960×600 `screenshot.png` regenerated with `tools/shots.sh dms1e4_pc_stats` on the pinned `app-ref` (#60).
- **HTTP, pinning and polling (#57, #61):** the tile owns one pinned HomeCanvas HTTP client (`pcStatsHttpClient`: 2/4 s timeout, `followRedirects: false`, `SecurityContext(withTrustedRoots: false)` and a `badCertificateCallback` that accepts only the configured host/port and leaf certificate `sha256(cert.der) == pin` during the TLS handshake; no `validateCertificate`, no system trust store fallback, no accept-all callback, no CA installed on the panel). The client is created lazily, reused for polling `/v1/stats` and manual **Check connection** `/v1/health`, recreated only when the normalized address or fingerprint changes (or the test client factory changes), and closed with `close(force: true)` in `dispose`; token and refresh changes reuse the same client. A rejected handshake/`HandshakeException` maps to the TLS error before any request or bearer token leaves the tile. Missing/invalid address or fingerprint is an actionable configuration state with no network request. No requests in `build`; polling only while visible with immediate fetch on reappearance; `_requestId`/`_inFlight` discard stale responses. `pc_stats_api.dart` is only the pure Dart parser/validator for the schema 1 JSON contract (no HTTP, Flutter, Dio or HomeCanvas imports); the HTTP client, TLS pinning, timeouts and Bearer header are implemented in `dms1e4_pc_stats.dart`.
- **Cache:** in-memory LRU cache up to 16 destinations with last valid data fresh for 30 s and stale data dimmed with age.
- **States and onboarding:** distinct states for missing/invalid address or fingerprint, loading, valid data, missing metric (`n/a`), TLS/pin mismatch, unreachable host/timeout, `401`, unexpected response, unsupported schema and invalid response; an error keeps the last good data. Distinct actionable British English messages with the indicated action for missing/invalid address or fingerprint, TLS/pin (`The PC's certificate doesn't match the fingerprint...`, no CA/`install-panel-ca.sh` reference), `401`/token, timeout/unreachable host, unsupported schema and invalid response, without clearing the last valid data. Missing `cpu.temp` stays `n/a` with the simple British English `CPU temperature unavailable` note and a tooltip that keeps the technical detail (`cpu_temp_unavailable`, PawnIO/ACL, `install.ps1 -Verify` and the PFMonitor link), without false alarm. Help texts for `address`, `name`, `refresh`, `token` and `fingerprint` include provenance/PFMonitor repository link where relevant (optional token, `--rotate-token` rotation, HomeCanvas plain-text storage; PawnIO optional with explicit consent/verification). **Check connection** in error states is based on `GET /v1/health`: on tap only, no request in `build`, uses the same pinned TLS client, no effect on polling/cache and no action from a hidden tile.
- **Responsive layout (#46):** adaptive proportional layout based on `constraints` and aspect ratio: CPU and GPU side by side in wide/short tiles (e.g. 4×2, 6×2, 12×2), stacked in square/vertical tiles (3×3, 2×4, 2×6, 2×8); header and metrics compacted in narrow/tall tiles. Typography measured with `TextPainter` and minimum readable sizes (main values ≥18 px, secondary texts ≥10.5 px), text scale capped at 1.6 in the tile, no `FittedBox` on the whole content; long names and messages wrap or use ellipsis with tooltip, without overflow at text 1.0/1.6/2.0. Verified in the pinned `app-ref` that `DashboardWidgetType` exposes no maximum or proportion limits (12×8 grid, width/height limited to 1..12/1..8): no maximum limit can be imposed without changing HomeCanvas, and the layout covers extreme combinations up to 12×8 without breaking existing tiles.
- **Single-file Custom widget:** generated with `python3 tools/export_custom_widget.py` in `exports/dms1e4_pc_stats_custom.dart` (a single `.dart`, `final widgetType = DashboardWidgetType(...)`, parser included, no imports of its own files), verified on `app-ref` with the canonical multi-file add-on; check command `python3 tools/export_custom_widget.py --check` and tests `tools/test_export_custom_widget.py` + dedicated Flutter tests. Details and evidence in [`fase-4-report.md`](fase-4-report.md), [`fase-4-onboarding-report.md`](fase-4-onboarding-report.md) and [`fase-4-layout-responsive-report.md`](fase-4-layout-responsive-report.md).

### Guided Windows wizard (#39)

`host/PFMonitor.Setup/` is a self-contained single-file `net10.0-windows` WinForms app (`PFMonitor.Setup.exe`, UAC elevation) with testable logic in `host/PFMonitor.Setup.Core/` (`net10.0`): input/IP/Private network/occupied port validation, actionable preflight, parsers for `install.ps1`/`-Verify`/`uninstall.ps1`/`--rotate-token` with one-time token extraction in memory, `Certificate fingerprint (SHA-256)` extraction/normalization and redaction from logs/summaries, masked `TokenVault` with copy, PawnIO verification (SHA-256 hash `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version `2.2.0.0`, Authenticode signature `namazso.eu`, explicit confirmation before execution, no download/included artifact), certificate fingerprint page showing the server certificate SHA-256 with **Copia impronta** and legacy CA cleanup instructions (no CA/OpenSSH flow), maintenance actions (`-Verify`, `--rotate-token`, explicit `-RenewCertificate` with new fingerprint warning, restarting PawnIO device/service with `pnputil`/`Restart-Service`, `uninstall.ps1` with `-RemoveData` and double confirmation). Reuses `host/install.ps1`, `host/Installer*.ps1` and `host/uninstall.ps1` without duplicating or weakening security rules; the `docs/install.md` guide (section 2, including section 2.9 on background service status) is updated with the wizard path and keeps the manual commands as fallback. Published with `host/build-wizard.ps1`; Core tests (`PFMonitor.Setup.Core.Tests`, 63 cases), Windows probe/form tests (`PFMonitor.Setup.Tests`, 8 cases, including the anti-truncation check for token hints and the fingerprint copy box), PowerShell static checks and updated CI. Manual verification on 20/12/2026 on real PC/Pi covered the earlier CA-based wizard; the #58 self-signed/fingerprint wizard flow (clean installation from the extracted package, fingerprint page with **Copia impronta**, token shown masked with copy, `-Verify` with pinning and tile live values) was verified on real PC/Pi on 21/12/2026. Details and evidence in [`fase-5-wizard-report.md`](fase-5-wizard-report.md) and [`fase-6-host-cert-pinning-report.md`](fase-6-host-cert-pinning-report.md). Open wizard follow-ups: #43 guided PawnIO download, #44 tray/background status indicator and #45 graphics and UX restyling.

### Installer and guided setup

`host/install.ps1`, `host/InstallerCertificates.ps1`, `host/InstallerPawnio.ps1`, `host/InstallerVerify.ps1`, `host/uninstall.ps1`, `host/build.ps1`: service with virtual account `NT SERVICE\HomeCanvasPcStats`, minimum ACLs in `%ProgramData%\HomeCanvasPcStats\`, TCP/port/program/Private profile/exact panel IP firewall rule, self-contained single-file `win-x64` publish with Workstation GC and ReadyToRun. Self-signed server certificate (RSA 2048, SHA-256, SAN `IP:<listen IP>`, EKU `serverAuth`, `basicConstraints CA:FALSE`, keyUsage `digitalSignature`/`keyEncipherment`, default 397 days) generated on first install and kept byte-for-byte while valid; no local CA. `Certificate fingerprint (SHA-256)` (lowercase hex of DER) shown by installer, `-Verify` and wizard; non-secret `install.json` (`certificateFingerprint`, `serverExpiresUtc`, `externalCertificate`) for verification; `-Verify`, explicit `-RenewCertificate`, `-PanelUser`; `-RotateCa`/`-ExportCaTo` removed with explicit errors; legacy `ca.crt`/`ca.key` removed. If the PawnIO device is present, `install.ps1` sets the device ACL restricted to SYSTEM, Administrators and the service account (#22); `uninstall.ps1` restores the default security descriptor; the multi-device step-by-step guide is in [`install.md`](install.md) (#25).

## 3. Host data and security internals

- **Data directory:** `%ProgramData%\HomeCanvasPcStats\` with protected ACL (Administrators/SYSTEM full control, `NT SERVICE\HomeCanvasPcStats` read-only). Contains `config.json`, `server.crt` (self-signed server certificate), `server.key` (private key, restricted ACL), `install.json` (non-secret metadata: IP/port/panel IP/user, `certificateFingerprint`, `serverExpiresUtc`, `externalCertificate`; used by `-Verify` and wizard), optional `token.json` (salt and salted hash only, never the plaintext token) and the `bundle` subfolder writable only by the service for single-file extraction. No `ca.crt`/`ca.key`; legacy copies are removed by `install.ps1`.
- **`config.json`:** `listenAddress` (exact private IPv4), `port` (default `8765`), boolean `tokenRequired`. If `tokenRequired` is `true`, missing or corrupted `token.json` makes startup fail or the service respond `500` (fail-closed), never disable authentication.
- **Listener (#20, #58, #61):** accepts only TLS 1.2/1.3, HTTP/1.1 keep-alive with one request at a time on each connection (`Connection: keep-alive`, or `close` when the client asks or after limits), headers within 8 KiB, `Content-Length` absent or `0`, no `Transfer-Encoding`, at most 16 concurrent connections, at most 64 requests per connection, 15 s keep-alive idle timeout, 10 s handshake/request timeout and 5 min maximum connection lifetime; there is no HTTP listener or fallback. Pipelined bytes already read are bounded and carried to the next sequential request, not processed concurrently. The server certificate is a self-signed PEM with private key, SAN `IP:<listen IP>`, EKU `serverAuth`, `basicConstraints CA:FALSE`, keyUsage `digitalSignature`/`keyEncipherment` and RSA ≥2048 or ECDSA ≥256 key; it is validated at startup (non-CA, SAN, EKU, keyUsage, validity, key size). The widget pins its SHA-256 fingerprint during the handshake. `HttpsApiServer.TlsHandshakeCount` exposes a test-only counter; host tests verify one TLS handshake across sequential HTTP requests, raw keep-alive/close, idle-timeout and max-requests limits.
- **Token:** optional (additional defense): 32 random bytes base64url, `SHA-256(salt || token)` hash with constant-time comparison. `--rotate-token` requires administrator privileges, atomically updates `token.json` and shows the new token only once; the service re-reads it on every request, so the previous token stops working immediately without restart. If the token is not configured, `--rotate-token` does not enable it: use `install.ps1 -GenerateToken`.
- **`install.ps1`:** requires elevation, `-PanelIp` and, if the PC has multiple active private addresses, `-ListenAddress`; the network must be set to Private. Without `-CertificatePath`/`-PrivateKeyPath` (recommended mode) it idempotently generates and keeps a self-signed server certificate (397 days, SAN `IP:<ListenAddress>`, RSA 2048, SHA-256, EKU `serverAuth`, `basicConstraints CA:FALSE`, keyUsage `digitalSignature`/`keyEncipherment`): if present and valid for the IP and not expired it leaves `server.crt`/`server.key` unchanged **byte for byte**, even close to expiry (no automatic renewal near expiry). It regenerates the certificate only if missing/invalid/expired, if the SAN/IP changes or on explicit `-RenewCertificate`; every regeneration prints the new `Certificate fingerprint (SHA-256)` and warns to update the tile fingerprint. `-RotateCa` and `-ExportCaTo` are removed and return a clear error. It removes obsolete `ca.crt`/`ca.key` files from `%ProgramData%\HomeCanvasPcStats`, prints `Certificate fingerprint (SHA-256): <64 lowercase hex>` and the summary with URL, fingerprint, expiry and explicit `-RenewCertificate` command; legacy `-PanelUser` (default `pi`) is kept in `install.json` for the optional manual legacy CA cleanup command. `-CertificatePath`/`-PrivateKeyPath` remain supported as an explicit advanced mode (validated certificate, fingerprint recorded; no local CA generated/exported). It does not download or install PawnIO: if the `ROOT\PAWNIO\0000` device is present, it idempotently sets its security descriptor with the minimal SDDL `D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;<SID-service-account>)` (full access only to SYSTEM, Administrators and `NT SERVICE\HomeCanvasPcStats`); if the device is missing it warns and leaves `cpu.temp: null` with `cpu_temp_unavailable` until PawnIO is installed separately and `install.ps1` is re-run. Changing the device ACL is an explicit and limited exception: the service remains non-administrator, but its account gains kernel-level access to PawnIO; no ACE is granted to interactive users, `Users`, `Everyone`, `Authenticated Users` or `INTERACTIVE`, and HVCI/driver blocklist remain active. To make the change effective a PC reboot (or device reinstall) may be needed; the installer reminds the user. As verified on the target, alternatively from an administrator PowerShell: `pnputil /restart-device "ROOT\PAWNIO\0000"` and `Restart-Service HomeCanvasPcStats`. Without `-GenerateToken` the existing token is kept; with `-GenerateToken` it is replaced and shown only once. The summary never contains the token, private keys or private certificates; at the end the installer runs the post-installation verification and fails with actionable messages if service, firewall, PawnIO ACL (if present), server certificate or pinned `/v1/health` are not correct.
- **`install.ps1 -Verify [-PanelIp <panel IP>]`:** runs only the verification: `HomeCanvasPcStats` service running with expected account/path; firewall rule `HomeCanvasPcStats HTTPS` with TCP/port/program/Private profile/local IP/exact panel IP (if the Pi IP has changed it indicates how to update it); PawnIO device ACL compliant (`[OK]`), device absent (`[WARN]`, `cpu.temp` stays `n/d`) or non-compliant ACL (`[FAIL]` with actionable command); absence of obsolete `ca.crt`/`ca.key` files (`[FAIL]` with instruction to rerun `install.ps1`); validity of `server.crt`/`server.key` for the current IP without a CA (`[OK]` and `Certificate fingerprint (SHA-256): <hex>`); `GET /v1/health` over HTTPS with a TLS callback pinned to the server certificate SHA-256 and SAN (no CA, no accept-all callback). With the token generated in the same run it verifies `200` with Bearer; if the token is not available (reinstall or subsequent `-Verify`) it verifies `401` with `WWW-Authenticate: Bearer` and a missing/wrong token is rejected if provided. No token is printed or saved.
- **`uninstall.ps1`:** removes only the service and firewall rule `HomeCanvasPcStats HTTPS` and restores the default PawnIO device security descriptor (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`) by removing the service account ACE; without `-RemoveData` it leaves data in `%ProgramData%`. It does not uninstall PawnIO and does not touch other unrelated rules or services.
- **Security rules:** HTTPS only with certificate fingerprint pinning (no HTTP fallback, no TLS verification bypass/accept-all callback, no redirects followed, no firewall rule open to the subnet, no port forwarding and no `LocalSystem`). The widget token is optional, must never be placed in URLs, logs, screenshots or repositories; HomeCanvas stores it in plain text in its own configuration. `--rotate-token` and the installer do not write the token to summary files or logs; service errors are generic and do not include headers, tokens or keys. PawnIO remains a driver installed separately with explicit consent and artifact verification; the installer does not download or install it and does not disable HVCI or the driver blocklist. The ACL exception (#22) grants access to the PawnIO device only to the non-administrator virtual service account (in addition to SYSTEM/Administrators), not to interactive users; `uninstall.ps1` restores the default security descriptor. Legacy CA on the Pi from older versions is removed only by the documented cleanup procedure.

## 4. Build, test and local checks

Requirements: .NET SDK 10, Python 3, OpenSSL (for fake host test certificates), Git Bash (for library scripts), Flutter 3.47.7 (for widget tests).

```bash
# Add-on and tools checks (on Windows with non-UTF-8 locale: PYTHONUTF8=1)
python3 tools/test_catalogue.py
python3 tools/test_fake_host.py
python3 tools/export_custom_widget.py --check
python3 tools/test_export_custom_widget.py
python3 tools/catalogue.py check

# Host
dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release
dotnet build host/HomeCanvasPcStats/HomeCanvasPcStats.csproj -c Release
dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release

# Guided Windows wizard (#39): testable logic on Linux/Windows and Windows probe/form tests
dotnet test host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj -c Release
dotnet build host/PFMonitor.Setup/PFMonitor.Setup.csproj -c Release
dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release

# CLI without administrator privileges (after publishing)
.\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe --version
.\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe --once

# Installer: PowerShell functions, certificate self-signed/fingerprint/verification and single-file publish (Windows PowerShell)
powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1

# Widget inside HomeCanvas (same operations as CI)
bash tools/try.sh

# Single-file export for the Custom widgets page (regenerate after widget changes)
python3 tools/export_custom_widget.py
python3 tools/export_custom_widget.py --check

# Release package (#27/#42): tests, creation and verification (after host/build.ps1 and host/build-wizard.ps1)
python3 tools/test_build_package.py
python3 tools/build_package.py --out dist
python3 tools/build_package.py --verify dist/PFMonitor-0.1.0-windows-x64.zip
# Full release build from a clean checkout (requires a HomeCanvas checkout at app-ref or -AppDir):
# powershell -NoProfile -ExecutionPolicy Bypass -File tools\build_release.ps1
# After extraction into a clean folder:
# powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
```

In CI, after `generate`, the export `exports/dms1e4_pc_stats_custom.dart` is copied to `HOMECANVAS_WIDGETS` before `scripts/widget-build.sh generate` so it enters as `customCodeWidgets` and is analyzed/compiled on the pinned `app-ref`. Locally the same can be done by setting `HOMECANVAS_WIDGETS` to a folder containing the export. Details and evidence in [`fase-4-onboarding-report.md`](fase-4-onboarding-report.md).

## 5. Release package 0.1.0

The public [v0.1.0 release](https://github.com/dms1e4/PFMonitor/releases/tag/v0.1.0) distributes `PFMonitor-0.1.0-windows-x64.zip` together with the separate `PFMonitor-0.1.0-SHA256SUMS.txt`; the automatic GitHub source archives for tag `v0.1.0` contain the full monorepo. The package is created on Windows from a clean checkout after publishing host and wizard (`powershell -NoProfile -ExecutionPolicy Bypass -File tools\build_release.ps1`, or the equivalent manual steps below) and contains:

- git-tracked sources, documentation, widget `dms1e4_pc_stats` `0.5.1` in the published v0.1.0 archive (current repository source `0.5.2`; manifest, sources, tests, screenshot), `exports/dms1e4_pc_stats_custom.dart` and `tools/` (including `build_package.py`, `build_release.ps1`, `verify-package.ps1`, `export_custom_widget.py`, `catalogue.py`, `fake_host.py` and tests);
- `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe` (self-contained single-file `win-x64`, version `0.1.0`);
- `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` (self-contained single-file wizard #39, file version `0.1.0.0`);
- `host\artifacts\packages\HomeCanvasPcStats-0.1.0-win-x64.zip` (self-contained host ZIP with only `HomeCanvasPcStats.exe`);
- `VERSION`, `LICENSE`, `README.md`, `assets/readme/hero.svg`, `SHA256SUMS.txt` (all package files), `THIRD-PARTY-NOTICES.md`, `licenses/` (MPL-2.0, MIT, HidSharp/Apache-2.0, Mono, HomeCanvas-Widgets) and the English documentation (`docs/package.md`, `docs/install.md`, `docs/api.md`, `docs/development.md` and the referenced reports).

It does not include PawnIO, tokens, configurations, private keys, certificates, `bundle/`, build outputs or legacy CA scripts; the old `PFMonitor-0.1.0-private.zip` from #27 is superseded and must not be published. The separate `PFMonitor-0.1.0-SHA256SUMS.txt` lists the archive hash first (`<sha256>  PFMonitor-0.1.0-windows-x64.zip`) and then the hashes of the host executable, wizard executable and Custom widget export with `PFMonitor-0.1.0/...` paths. To create and verify:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1
python3 tools\build_package.py --out dist
# Verify an archive (and its companion release checksum file) or an extracted folder:
python3 tools\build_package.py --verify dist\PFMonitor-0.1.0-windows-x64.zip
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1 -PackageRoot <extracted package folder>
```

The script rejects forbidden files (PawnIO, `ca.key`/`server.key`/`server.crt`/`ca.crt`, legacy `tools/install-panel-ca.sh`/`tools/test_install_panel_ca.sh`, `token.json`, `config.json`, `install.json`, `bundle/`, `*.pfx`/`*.p12`/`*.pdb`/`*.pem`/`*.key`/`*.crt`, `bin/obj`, `.git`), embedded PEM keys/certificates, GitHub tokens and CR in shell scripts, checks current widget metadata/export markers and version `0.5.2` (the published v0.1.0 archive contains `0.5.1` and its bundled script checks `0.5.1`), checks relative Markdown links in the packaged documentation and verifies the extracted hashes; creation is deterministic on the same inputs. The **checksum detects corruption/modifications relative to the expected value but does not replace trust in provenance**; host and wizard are not Authenticode-signed by the project. **There is no automatic update:** every new version must be provided as a new verified release/package. Full details in [`package.md`](package.md) and historical evidence in [`fase-6-package-report.md`](fase-6-package-report.md).

## 6. Build and run from source (wizard and manual fallback)

```powershell
# Publish host and wizard (or use the executables already present in the 0.1.0 package)
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1

# Launch the wizard by double-click (asks for UAC) from the package folder:
#    host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe
#    Alternatively: PFMonitor.Setup.exe --root <package folder>
```

The wizard provides guidance in Italian: prerequisites and host hash, choice of IPs/port/SSH user (stored only for the manual legacy CA cleanup command) with preflight on `Private` network and occupied port, explicit PawnIO choice (**Installa PawnIO (per la temperatura CPU)** ("Install PawnIO (for CPU temperature)") after SHA-256 hash/version/Authenticode signature verification and confirmation, or **Continua senza PawnIO** ("Continue without PawnIO") with `cpu.temp: n/d`), execution of `host\install.ps1` with verification, token shown **only once, masked with copy** (never in logs/files/summaries), certificate fingerprint page with **Copia impronta** and legacy CA cleanup instructions (no CA/OpenSSH flow), final verification and HomeCanvas steps, maintenance (`-Verify`, `--rotate-token`, explicit `-RenewCertificate` with new fingerprint warning, restarting PawnIO device/service, `uninstall.ps1` also with `-RemoveData` and explicit confirmation). The wizard downloads nothing, does not include PawnIO, does not modify HVCI/driver blocklist and does not weaken TLS/firewall/ACL. Updated step-by-step guide in [`install.md`](install.md) (section 2); evidence and test status in [`fase-5-wizard-report.md`](fase-5-wizard-report.md) and [`fase-6-host-cert-pinning-report.md`](fase-6-host-cert-pinning-report.md).

The manual path remains the underlying reference and fallback for troubleshooting/automation (same scripts used by the wizard; full guide in [`install.md`](install.md) sections 3–6, 9 and 11):

```powershell
# Install/update from an administrator PowerShell. Replace placeholders with your network values.
# Generates/keeps a self-signed server certificate with the PC IP SAN, prints its SHA-256
# fingerprint, removes legacy CA files, creates the service, restricted firewall rule and
# (if requested) token; verifies everything with TLS pinning.
.\host\install.ps1 -PanelIp <PI_IP> -ListenAddress <PC_IP> -PanelUser <PI_USER> -GenerateToken

# Copy the printed Certificate fingerprint (SHA-256) into the tile's fingerprint option.

# Subsequent verification without changes (service, firewall, certificate/absence of CA files and pinned /v1/health)
.\host\install.ps1 -Verify -PanelIp <PI_IP>

# Explicit certificate renewal (new SHA-256 fingerprint to update in the tile; no action on the Pi)
.\host\install.ps1 -PanelIp <PI_IP> -ListenAddress <PC_IP> -RenewCertificate

# If the Pi IP changes: update the firewall rule without changing the certificate
.\host\install.ps1 -PanelIp <NEW_PI_IP> -ListenAddress <PC_IP>

# Token rotation (administrator PowerShell; shows the new token only once)
& 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' --rotate-token

# Removal (without -RemoveData keeps the data in ProgramData)
.\host\uninstall.ps1
```

- The panel IP must stay stable with a DHCP reservation: the firewall rule accepts only that exact IP. If it changes, re-run the installer with the new `-PanelIp` (valid certificates are kept and the summary shows the exact command).
- Default server certificate validity: 397 days. The installer **does not** renew automatically near expiry: valid certificates are kept byte-for-byte; regenerate explicitly with `-RenewCertificate` or when the PC IP/SAN changes. Every regeneration changes the SHA-256 fingerprint: update it in the widget tile.
- No local CA is created: legacy `ca.crt`/`ca.key` files in `%ProgramData%\HomeCanvasPcStats` are removed by `install.ps1`, and any public CA installed on the Pi by older versions is removed with the cleanup procedure in `docs/install.md` (section 6.2/11.3). `server.key` stays on the PC with restricted ACL and must never be copied to the Pi or committed.
- The external-certificate mode (`-CertificatePath`/`-PrivateKeyPath`) remains supported for advanced uses, is validated structurally and recorded in `install.json` with its fingerprint; no local CA is generated/exported.
- Real verification on the PC/Pi is completed (sanitized evidence in [`fase-3-setup-report.md`](fase-3-setup-report.md)); the updated multi-device step-by-step user guide with the wizard is in [`install.md`](install.md) (#25 + #39, used as the script in #26). The wizard path was verified on 20/12/2026 on real PC/Pi (evidence in [`fase-5-wizard-report.md`](fase-5-wizard-report.md)); the complete end-to-end validation, including the visual test without PawnIO on the panel, was performed on 20–21/12/2026 in #26 (evidence in [`fase-5-e2e-report.md`](fase-5-e2e-report.md); environmental limits on sleep/wake, duration and memory budget tracked in follow-up #49). The PawnIO device ACL for CPU temperature is managed by `install.ps1`/`uninstall.ps1` and by the wizard (issue #22, evidence in [`fase-3-pawnio-acl-report.md`](fase-3-pawnio-acl-report.md) and [`fase-5-wizard-report.md`](fase-5-wizard-report.md)).

## 7. HTTPS fake host

```bash
# The default host is the first active RFC 1918 private IPv4 address of this
# machine (10/8, 172.16/12, 192.168/16); loopback is not accepted by the
# widget. Generate a temporary self-signed leaf certificate (SAN IP:<host>)
# with OpenSSL; prints fingerprint=<SHA-256 hex> to pin in the widget/tests.
# Pass --host <private IPv4> to choose a specific local address.
python3 tools/fake_host.py --port 0 --scenario cpu-missing

# With explicit certificates and token (fingerprint is also printed)
python3 tools/fake_host.py --host 192.168.1.213 --cert server.crt --key server.key --token my-token

# Append sanitized request markers (method, path, hasAuthorization) for tests
python3 tools/fake_host.py --port 0 --request-log requests.jsonl

# Only the /v1/stats body of a scenario
python3 tools/fake_host.py --scenario ok --once
```

Details and scenarios in [`api.md`](api.md#7-fake-host-https-toolsfake_hostpy). The token above is a dummy example; never commit real tokens, private keys or certificates; the request log never records header values or tokens.

## 8. Pinned versions

- `app-ref`: `9e3b4403e61d722f379c78db761808f8e75b4a03` (HomeCanvas `main` as of 17/12/2026, version 2.1.1+14)
- `.flutter-version`: `3.47.7` (Dart 3.13.5)

## 9. Project status and evidence

- **Phase 0 outcome (18/12/2026):** gate passed with the caveat tracked in issue #22, later closed on 19/12/2026 with the PawnIO device ACL restricted to the service account: TLS, firewall and GPU/CPU usage metrics verified on real PC and Pi; evidence in [`fase-0-report.md`](fase-0-report.md) and [`fase-3-pawnio-acl-report.md`](fase-3-pawnio-acl-report.md).
- **Phase 3 host base (#20, closed 19/12/2026):** verified on real PC and Pi: non-administrator virtual account `NT SERVICE\HomeCanvasPcStats`, minimum ACLs, restricted firewall with a second LAN host blocked, TLS 1.2/1.3 rejecting unknown CA and wrong SAN, API `401/200/404/405`, immediate token rotation without restart, absence of token in files/logs/Event Log, idempotent and selective reinstall and uninstall. PawnIO and HVCI were not modified. Service resources: working set 61.85 MB at idle and 65.90 MB while polling, private bytes 17.47–19.39 MB, CPU 0.191% of total capacity while polling and 0% at idle (revised budget approved by the user). Details and evidence in [`fase-3-report.md`](fase-3-report.md).
- **Guided host/CA setup (#23, closed 19/12/2026):** local CA and server certificate with SAN `IP:<PC IP>`, public `ca.crt` export, `-Verify`, `scp`/`ssh` summary and idempotent Pi script verified on real PC/Pi (PR #32); evidence in [`fase-3-setup-report.md`](fase-3-setup-report.md).
- **PawnIO ACL and CPU temperature (#22, closed 19/12/2026):** `InstallerPawnio.ps1`, idempotent application in `install.ps1`, restore in `uninstall.ps1`, verification in `-Verify` and automated tests; numeric `cpu.temp` and no `cpu_temp_unavailable` verified on the target PC with HVCI active and negative test with another standard account; evidence in [`fase-3-pawnio-acl-report.md`](fase-3-pawnio-acl-report.md).
- **Phase 4 widget (#21, closed 19/12/2026):** widget `dms1e4_pc_stats` complete and automatically verified against the pinned `app-ref`: `flutter analyze` without issues, 62 tests passed (including HTTPS fake host with temporary certificates, TLS, timeout, offline, valid/wrong token, recovery, LRU cache and layouts with enlarged text), `catalogue.py check`/`--app` checks without errors and 960×600 screenshot regenerated from `preview` only. Sanitized evidence in [`fase-4-report.md`](fase-4-report.md).
- **Phase 4 onboarding, actionable messages and single-file Custom widget (#24, closed 19/12/2026):** distinct actionable messages, `cpu_temp_unavailable`/`n/d` note, option help texts and manual connection check verified with dedicated Flutter tests (74 tests passed, 2 skipped) and HTTPS fake host. Single-file variant `exports/dms1e4_pc_stats_custom.dart` generated and verified with `python3 tools/export_custom_widget.py --check`, `python3 tools/test_export_custom_widget.py` (7 tests) and compiled as `customCodeWidgets` on HomeCanvas at the pinned `app-ref`, keeping the multi-file add-on as the canonical source. Screenshot regenerated unchanged (960×600, 29,506 bytes) without token. Sanitized evidence in [`fase-4-onboarding-report.md`](fase-4-onboarding-report.md).
- **Phase 4 responsive widget layout (#46, closed 20/12/2026, PR #48):** layout reworked with breakpoints based on `constraints`/aspect ratio, adaptive header/footer/metrics and `TextPainter` typography; verified on the pinned `app-ref` that `DashboardWidgetType` does not support maximum/proportion limits (12×8 grid): defaults remain 3×3, minimum 2×2 and `fitsItself: true`. Added tests for extreme proportions 4×2/6×2/12×2/2×4/2×6/2×8/12×8, text scale 1.0/1.6/2.0, long names, all states, absence of overflow and side-by-side/stacked arrangement; regenerated single-file export and screenshot; visual verification on the real Raspberry Pi completed successfully. To adjust the size, besides resizing the tile, it is recommended to change **Text size** from the web dashboard (tile editor → Widget panel → Save to panel), always from the web dashboard. Sanitized evidence in [`fase-4-layout-responsive-report.md`](fase-4-layout-responsive-report.md).
- **Phase 5 multi-device user guide (#25, closed 20/12/2026):** [`install.md`](install.md) accompanies a non-developer user from installation to widget use: roles of the Windows PC, Raspberry Pi via SSH, panel screen/touch and PC or phone browser; private network and DHCP reservations; package/checksum verification; separate PawnIO installation with consent and `cpu.temp: n/d`/`cpu_temp_unavailable` behavior; copy-paste commands for `host/build.ps1`, `host/install.ps1`, `tools/install-panel-ca.sh` via `scp`/`ssh`, `-Verify` and `curl` from the Pi; exact HomeCanvas steps on the pinned `app-ref` (code login on the panel, **Settings → Display → Dashboard → "Widgets written in Dart"** switch, single-file Custom widget local/fallback path and third-party library `dms1e4/PFMonitor` verified in #29, adding the tile on a test page and options `Address`, `Name`, `Refresh every`, `Token`); troubleshooting, maintenance (IPs, token, certificate renewal/rotation), uninstall/recovery from a clean package and security. The guide was used as the script in the end-to-end validation of #26, updated with wizard #39, verified with the private package and finalized in #27 ([`package.md`](package.md)); it was translated into English in #28.
- **Guided Windows wizard (#39, closed 20/12/2026, PR #41):** implemented with automated tests, CI and documentation and manually verified on real Windows PC and Raspberry Pi (clean installation, public CA on the Pi, Custom widget with numeric temperatures, negative PawnIO artifact test, maintenance, uninstall with/without `-RemoveData`, idempotent reinstall and final clean installation; fixed the truncated token hint text); sanitized evidence in [`fase-5-wizard-report.md`](fase-5-wizard-report.md) and updated guide in [`install.md`](install.md). Tracked for #26 are the visual test without PawnIO on the panel after a PC reboot (device pending reboot; on the host side `--once` without ACL returns `cpu.temp: null`/`cpu_temp_unavailable`) and the success path of **Riavvia device PawnIO e servizio** ("Restart PawnIO device and service") on this PC; open follow-ups #43 (guided download of PawnIO from the official repository after explicit consent and mandatory hash/version/signature verification), #44 (background service status indicator/tray icon) and #45 (graphics and UX restyling of the Windows wizard).
- **Phase 5 end-to-end validation (#26, closed 21/12/2026, PR #50):** clean path with wizard #39 and HomeCanvas dashboard without PawnIO (`n/d`/`cpu_temp_unavailable`) and with PawnIO (hash/version/signature verification `namazso.eu`, explicit consent, restricted ACL, numeric CPU temp), public CA on the Pi via OpenSSH, code login and **Widgets written in Dart** switch on the panel, upload of the single-file Custom widget on a test page, manual fallbacks, TLS/firewall/token, Task Manager/HWiNFO comparison, 3×3/6×2/2×6/Text size 1.4 layout without overflow, no requests to hidden widget and recovery after reboots; evidence in [`fase-5-e2e-report.md`](fase-5-e2e-report.md). Limitations documented and accepted by the user on 21/12/2026: sleep/wake and 12–24 h duration not completed cleanly due to hardware/firmware instability of the test PC (WHEA PCIe, BIOS/Intel ME to be updated; similar crashes already occurred) and memory budget over the limits after ~3 h 44 min, tracked in follow-up #49.
- **Phase 6 final documentation and private package (#27, closed 21/12/2026, PR #51):** `README.md`, `docs/api.md`, `docs/install.md` finalized, `docs/package.md`, `THIRD-PARTY-NOTICES.md`, `licenses/`, `VERSION` `0.1.0`, `tools/build_package.py`, `tools/verify-package.ps1`, `tools/test_build_package.py` (10 tests) and updated CI; package `PFMonitor-0.1.0-private.zip` with sources, self-contained host `win-x64`, wizard #39, self-contained host ZIP, `VERSION`, `SHA256SUMS.txt`, notices/licenses and documentation; **no PawnIO or secrets**. Verified checksum, clean extraction, `verify-package.ps1`, wizard probe on the package (8/8 tests), install/verify/uninstall from a clean package in Windows CI with the manual commands; evidence in [`fase-6-package-report.md`](fase-6-package-report.md). The checksum detects corruption but does not replace trust in provenance; no automatic update; repository still private, no publication or PR to the catalogue.
- **Phase 6 English translation (#28, closed 21/12/2026, PR #52):** all repository documentation (`README.md`, `docs/*`, `PIANO_PC_STATS.md`, `AGENTS.md`) translated into English, keeping identifiers, paths, commands, `issues` codes and JSON contracts unchanged; no functional changes to host, widget, tools or workflows.
- **README refresh (#37, closed 21/12/2026, PR #53):** user-facing English `README.md` restructured with the `beautify-github-readme` skill in README mode, pure SVG hero in `assets/readme/hero.svg`, real widget preview and quick-start path; developer details moved to this document. Evidence and checks in [`fase-6-readme-report.md`](fase-6-readme-report.md).
- **Public repository and HomeCanvas third-party library (#29):** repository `dms1e4/PFMonitor` made public after explicit user approval, with MIT `LICENSE`; public `catalogue` index reachable without authentication and verified against commit and SHA-256; installation from the HomeCanvas third-party library `dms1e4/PFMonitor` verified on the real Raspberry Pi and PC, including clean PC path with the guided Windows wizard #39, removal and update; sanitized evidence in [`fase-6-publication-report.md`](fase-6-publication-report.md). The widget `dms1e4_pc_stats` `0.5.1` was approved and merged into the official HomeCanvas catalogue in `vwillcox/HomeCanvas-Widgets#14` on 21/12/2026; the public v0.1.0 GitHub release was completed in #42 after separate explicit user approval.
- **PR #14 review fixes — British English l10n, certificate pinning and Windows provenance (#56, #57, #59):** widget source, parser and tests translated to British English; all visible tile strings use stable `widget.dms1e4_pc_stats.*` `tr()` keys with placeholders and were extracted into HomeCanvas `l10n/en-GB.arb` (47 keys, verified with `L10N_WRITE=1 flutter test test/l10n_source_test.dart` on the pinned `app-ref`); descriptor/help/preview in British English with `https://github.com/dms1e4/PFMonitor`, Windows service/firewall rule/optional PawnIO disclosure and `n/a`/`cpu_temp_unavailable`; `fingerprint` option validates/normalizes 64 hex characters and `pcStatsHttpClient` pins the leaf certificate SHA-256 via `SecurityContext(withTrustedRoots: false)` + `badCertificateCallback` checking host/port/fingerprint during the handshake (no `validateCertificate`, no CA/trust-store references in the widget); real-TLS fake host changed to self-signed leaf SAN `IP:127.0.0.1` with printed fingerprint and sanitized `--request-log`, proving pinned success, normalization, impostor/wrong-pin rejection with zero requests/token, host/port mismatch rejection and missing/invalid fingerprint with no network request; single-file export regenerated and checked; widget version `0.5.0`; README/user guide/API/development docs updated. Sanitized evidence in [`fase-6-pr14-report.md`](fase-6-pr14-report.md).
- **Host-side certificate pinning model (#58):** `InstallerCertificates.ps1` generates a self-signed server certificate (SAN `IP:<ListenAddress>`, EKU `serverAuth`, `basicConstraints CA:FALSE`, keyUsage `digitalSignature`/`keyEncipherment`, RSA 2048, 397 days), keeps it byte-for-byte while valid even near expiry (no automatic renewal), regenerates only if missing/invalid/expired, on IP/SAN change or explicit `-RenewCertificate`, computes lowercase SHA-256 fingerprint, removes legacy `ca.crt`/`ca.key`, and outputs `Certificate fingerprint (SHA-256)` in `install.ps1`/`-Verify` and `install.json` (`certificateFingerprint`, `serverExpiresUtc`, `externalCertificate`, no `managedCa`/`caExportPath`/`caExpiresUtc`). `-Verify` validates the certificate without a CA and checks `/v1/health` with a TLS callback pinned to the certificate SHA-256/SAN; `HostCertificate.Validate` enforces non-CA, SAN, EKU, keyUsage, validity and key size. Removed `tools/install-panel-ca.sh`/`tools/test_install_panel_ca.sh`, CA export/rotation parameters (clear errors), wizard CA/OpenSSH page/commands/parser and package/CI references. The wizard shows the fingerprint with **Copia impronta**, legacy CA cleanup instructions, explicit renewal with new fingerprint warning, and no `-RotateCa`; `PackageLocator` no longer requires the CA script. Package tools reject legacy CA scripts; docs and `AGENTS.md`/`PIANO_PC_STATS.md` updated; automated tests pass and real PC/Pi verification completed on 21/12/2026 (clean `install.ps1` and wizard installs, fingerprint shown/copied, tile pinning, impostor rejection with zero requests/token, byte-for-byte reinstall, explicit renewal changing fingerprint and requiring tile update, `-Verify`, no CA on Pi, legacy CA cleanup on the Pi where previously installed; see [`fase-6-host-cert-pinning-report.md`](fase-6-host-cert-pinning-report.md)).
- **PR #14 follow-ups — RFC 1918 only, one client per tile, host keep-alive and widget refinements (#60, #61):** `parsePcStatsAddress`/`_isPrivateIpv4` now accept only HTTPS with explicit port and RFC 1918 IPv4 (`10/8`, `172.16/12`, `192.168/16`), rejecting loopback (`127.0.0.0/8`), link-local (`169.254.0.0/16`), public, hostname, IPv6/IPv4-mapped and obfuscated forms even outside tests; the widget tile owns one pinned client reused for `/v1/stats` and `/v1/health`, recreated only when the normalized address/fingerprint changes and closed with `force: true` in `dispose`; the host listener supports HTTP/1.1 keep-alive with bounded sequential requests, 8 KiB headers, 16 connections, 64 requests/connection, 15 s idle timeout, 10 s handshake/request timeout and 5 min max lifetime, with tests proving one TLS handshake across sequential polling-style requests; `tools/fake_host.py` and the Python/Dart real-TLS tests use an auto-detected local RFC 1918 address and SAN (skip with a clear reason when none is available) and never require a loopback exception in production; `pc_stats_api.dart` is documented everywhere as the pure Dart schema 1 parser (no HTTP/Flutter/Dio; client, pinning and Bearer header are in `dms1e4_pc_stats.dart`); preview lines use British English at scale 0.10 for CPU/GPU so `°C` is fully visible without fade and `widgets/dms1e4_pc_stats/screenshot.png` was regenerated with `tools/shots.sh dms1e4_pc_stats` (960×600, 28,990 bytes); widget version `0.5.1`; single-file export, docs, sanitized PR #14 description and evidence updated. Sanitized details in [`fase-6-pr14-rfc1918-client-report.md`](fase-6-pr14-rfc1918-client-report.md).
- **PR #14 widget follow-ups — simple CPU note and qualified issue references (#66, #67):** widget `0.5.2`; visible CPU temperature note changed to the simple British English `CPU temperature unavailable` (no `cpu_temp_unavailable` or `PawnIO/ACL` on the tile), while the note/CPU tooltip and guide keep `cpu_temp_unavailable`, PawnIO/ACL, `install.ps1 -Verify` and the PFMonitor link; `_NoticeLine` takes the tooltip explicitly; parser, API schema 1, `issues`, host, TLS, firewall and ACL unchanged; widget tests verify the simple visible note, the technical tooltip (including long press), missing CPU temperature with no false alarm across 2×2/3×3/extreme shapes and text scales 1.0/1.6/2.0, and existing parser/HTTPS fake-host tests stay green. All bare PFMonitor issue references in `widgets/dms1e4_pc_stats/**` and the single-file export are qualified as `dms1e4/PFMonitor#N`; `tools/export_custom_widget.py` header updated and validation/tests reject bare `#N`; `exports/dms1e4_pc_stats_custom.dart` regenerated (98,103 bytes) and `--check` passes; `addon.json` version bumped once to `0.5.2`; local HomeCanvas `l10n/en-GB.arb` source pack updated with the new `cpuTempUnavailableNote`/`cpuTempUnavailableTooltip` values and without the old note (upstream sync pending separate explicit approval). Sanitized evidence in [`fase-6-pr14-widget-note-refs-report.md`](fase-6-pr14-widget-note-refs-report.md).
- **Public v0.1.0 GitHub release (#42):** after separate explicit user approval, the tag `v0.1.0` and GitHub release <https://github.com/dms1e4/PFMonitor/releases/tag/v0.1.0> distribute the complete `PFMonitor-0.1.0-windows-x64.zip` package and the separate `PFMonitor-0.1.0-SHA256SUMS.txt` (source archives are the automatic GitHub archives for the tag). Release packaging evolved `tools/build_package.py` for the release archive/checksum names, widget version/metadata and relative-link checks, added `tools/build_release.ps1` for the clean-checkout full build/test/package/extraction verification, updated CI, `tools/verify-package.ps1`, README, guide, package and development documentation to the self-signed/pinning model and removed legacy private-package references; sanitized evidence in [`fase-6-release-report.md`](fase-6-release-report.md).
- **Non-blocking follow-ups:** #62 (Italian translation of the widget keys upstream in HomeCanvas), #66 (simpler CPU `n/a` note), #67 (qualified `dms1e4/PFMonitor#N` references in widget/export comments), #43–#45 (guided PawnIO download, tray indicator, wizard restyle) and #49 (service memory budget and duration/sleep-wake test). Any future release or further catalogue PR requires separate explicit user approval.

## 10. Related documentation

- [`install.md`](install.md) — step-by-step multi-device user guide.
- [`api.md`](api.md) — API contract (schema 1), errors and HTTPS fake host.
- [`package.md`](package.md) — 0.1.0 package contents, verification, installation and recovery.
- [`fase-0-report.md`](fase-0-report.md), [`fase-3-report.md`](fase-3-report.md), [`fase-3-setup-report.md`](fase-3-setup-report.md), [`fase-3-pawnio-acl-report.md`](fase-3-pawnio-acl-report.md), [`fase-4-report.md`](fase-4-report.md), [`fase-4-onboarding-report.md`](fase-4-onboarding-report.md), [`fase-4-layout-responsive-report.md`](fase-4-layout-responsive-report.md), [`fase-5-wizard-report.md`](fase-5-wizard-report.md), [`fase-5-e2e-report.md`](fase-5-e2e-report.md), [`fase-6-package-report.md`](fase-6-package-report.md), [`fase-6-readme-report.md`](fase-6-readme-report.md), [`fase-6-publication-report.md`](fase-6-publication-report.md), [`fase-6-pr14-report.md`](fase-6-pr14-report.md), [`fase-6-host-cert-pinning-report.md`](fase-6-host-cert-pinning-report.md), [`fase-6-pr14-rfc1918-client-report.md`](fase-6-pr14-rfc1918-client-report.md) — phase reports and sanitized evidence.
- [`LICENSE`](../LICENSE) — PFMonitor MIT License.
- [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) and [`licenses/`](../licenses/) — third-party notices and license texts.
- [`PIANO_PC_STATS.md`](../PIANO_PC_STATS.md) — project plan, phases and acceptance criteria.
