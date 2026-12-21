# PFMonitor — HomeCanvas “PC stats” widget

Local monitoring of Windows PC metrics (CPU %, CPU temperature, GPU %, GPU temperature) shown in a HomeCanvas widget on the Raspberry Pi. The project is a private monorepo; the reference plan is [`PIANO_PC_STATS.md`](PIANO_PC_STATS.md), the step-by-step user guide is [`docs/install.md`](docs/install.md) and the private package is described in [`docs/package.md`](docs/package.md).

## Status: Phase 6 — final documentation and private package (#27) and English translation (#28) completed; remaining open: #37 (README with `beautify-github-readme` skill), #29 (publication and third-party library only after explicit approval), #42 (release 0.1.0) and follow-ups #43–#45 and #49

- **Phase 3 — host base (#20, closed), guided host/CA setup (#23, closed) and PawnIO ACL/CPU temperature (#22, closed) completed.**
- **Phase 4 — HomeCanvas widget (#21, closed), onboarding/actionable messages/single-file Custom widget (#24, closed) and graphics/responsive layout overhaul (#46, closed on 20/12/2026 with visual verification on the real Pi, PR #48) completed.**
- **Phase 5 — multi-device user guide (#25, completed), guided Windows wizard (#39, completed and verified on 20/12/2026 on real PC/Pi with evidence in `docs/fase-5-wizard-report.md`) and end-to-end validation (#26, completed on 21/12/2026 with evidence in `docs/fase-5-e2e-report.md` and documented environmental limits: sleep/wake and 12–24 h duration tracked in follow-up #49).**
- **Phase 6 — final documentation and private package (#27):** `PFMonitor-0.1.0-private.zip` with sources, self-contained host `win-x64`, wizard #39, self-contained host ZIP, `VERSION`, `SHA256SUMS.txt`, third-party notices/licenses, PawnIO references (artifact **not included**) and finalized documentation; verification with `tools/build_package.py --verify` and `tools/verify-package.ps1`. The repository remains **private**: no public release, visibility change or PR to the HomeCanvas catalogue have been performed. #27 is the completed issue; the Phase 6 English translation (#28) is completed; #37 is next, and #29 requires explicit approval.

- **Outcome #20 (19/12/2026):** service, HTTPS API, token, installer/uninstaller and firewall verified on the real PC and Pi; sanitized evidence in [`docs/fase-3-report.md`](docs/fase-3-report.md). The resource budget was revised with explicit user approval: working set ≤ 80 MB, private bytes ≤ 25 MB, average CPU < 0.5% at 2 s polling and ≈ 0 at idle. The test state on the PC was cleaned up.
- **Guided host/CA setup and verification (#23, 19/12/2026):** `host/install.ps1` idempotently generates and manages a local CA and server certificate with SAN `IP:<PC IP>`, exports only the public CA certificate (`%ProgramData%\HomeCanvasPcStats\ca.crt` or `-ExportCaTo`), handles retention/renewal (`-RenewCertificate`) and rotation (`-RotateCa`), prints the summary with URL, expiry dates, exact `scp`/`ssh` commands for the Pi and a DHCP/firewall IP note, and runs the post-installation verification (`-Verify` or automatic) of service, firewall, certificates/CA and `GET /v1/health` over HTTPS with TLS verification anchored to the local CA and the server certificate. `tools/install-panel-ca.sh` idempotently installs only the public certificate in `/usr/local/share/ca-certificates/`, runs `update-ca-certificates`, restarts the user `homecanvas.service` if present and verifies with `openssl verify`. Real verification on PC `SIMONE` and Pi `raspi-canvas` completed with sanitized evidence in [`docs/fase-3-setup-report.md`](docs/fase-3-setup-report.md).
- **API contract** (schema 1, endpoints `GET /v1/health` and `GET /v1/stats`, `issues` codes, `null` cases, TLS and authentication): [`docs/api.md`](docs/api.md).
- **Core** (`net10.0`, testable on Linux): JSON contract models and parser/serializer, pure sampling and hosting logic (configuration, token hash, routing/auth, HTTP parser) in `host/HomeCanvasPcStats.Core/`.
- **Windows host** (`net10.0-windows`): GUI-less Windows service, minimal HTTPS/1.1 listener on `SslStream` (TLS 1.2/1.3, no HTTP listener), only `GET /v1/health` and `GET /v1/stats`, optional bearer token with salted hash and atomic rotation, CLI `--once`, `--version`, `--rotate-token`. Windows providers for `GetSystemTimes`, DXGI, LibreHardwareMonitorLib (`0.9.6`) and PDH fallback `GPU Engine` (`System.Diagnostics.PerformanceCounter` `10.0.16`).
- **Installer and guided setup** (`host/install.ps1`, `host/InstallerCertificates.ps1`, `host/InstallerPawnio.ps1`, `host/InstallerVerify.ps1`, `host/uninstall.ps1`, `host/build.ps1`): service with virtual account `NT SERVICE\HomeCanvasPcStats`, minimum ACLs in `%ProgramData%\HomeCanvasPcStats\`, TCP/port/program/Private profile/exact panel IP firewall rule, self-contained single-file `win-x64` publish with Workstation GC and ReadyToRun. Local CA and server certificate (RSA 3072/2048, SHA-256, SAN `IP:<listen IP>`, EKU `serverAuth`, CA 3650 days, server 397 days) generated and managed idempotently; public `ca.crt` exported, `ca.key` in `%ProgramData%` with SYSTEM/Administrators-only ACL (not readable by the service); non-secret `install.json` for verification; `-Verify`, `-RenewCertificate`, `-RotateCa`, `-ExportCaTo`, `-PanelUser`. If the PawnIO device is present, `install.ps1` sets the device ACL restricted to SYSTEM, Administrators and the service account (#22); `uninstall.ps1` restores the default security descriptor; the multi-device step-by-step guide is in [`docs/install.md`](docs/install.md) (#25).
- **CPU limit above 64 processors:** `GetSystemTimes` covers only the calling processor group; the host detects multiple active processor groups and returns `cpu.usage: null` with `cpu_usage_unavailable` instead of a partial percentage.
- **CPU temperature:** read via LHM. With PawnIO installed separately and the device ACL set by `install.ps1` (full access only to SYSTEM, Administrators and the virtual service account), the service account reads the CPU sensors (`CPU Package`) and `cpu.temp` is numeric without `cpu_temp_unavailable`. If PawnIO is missing or the device is not accessible, the service continues with least privilege and returns `cpu.temp: null` with `cpu_temp_unavailable` (the widget shows `n/d`). Actual values depend on hardware and drivers and must be verified on the target.
- **Widget** `dms1e4_pc_stats` (Phase 4, #21, completed; #24 in `docs/fase-4-onboarding-report.md`; responsive layout #46 in `docs/fase-4-layout-responsive-report.md`): add-on in `widgets/dms1e4_pc_stats/` named "PC stats", 🖥️ icon, Home lab category, `network` permission, 3×3 default and recommended, 2×2 minimum and `fitsItself: true`. Options `address` (HTTPS with private IPv4 and explicit port), `name` (showing 3×3/3×2/4×3 and minimum 2×2), `refresh` (2/3/5/10 s, default 2) and `token` (`OptionKind.secret`, empty if not required). Uses HomeCanvas `httpClient()` with 2/4 s timeout and `followRedirects: false`, no requests in `build`, polling only when visible with immediate fetch on reappearance, in-memory LRU cache up to 16 destinations with last valid data fresh for 30 s and stale data dimmed with age. Distinct states for missing/invalid configuration, loading, valid data, missing metric (`n/d`), TLS, unreachable host/timeout, `401`, unexpected response, unsupported schema and invalid response; an error keeps the last good data. Adaptive proportional layout based on `constraints` and aspect ratio: CPU and GPU side by side in wide/short tiles (e.g. 4×2, 6×2, 12×2), stacked in square/vertical tiles (3×3, 2×4, 2×6, 2×8); header and metrics compacted in narrow/tall tiles. Typography measured with `TextPainter` and minimum readable sizes (main values ≥18 px, secondary texts ≥10.5 px), text scale capped at 1.6 in the tile, no `FittedBox` on the whole content; long names and messages wrap or use ellipsis with tooltip, without overflow at text 1.0/1.6/2.0. Verified in the pinned `app-ref` that `DashboardWidgetType` exposes no maximum or proportion limits (12×8 grid, width/height limited to 1..12/1..8): no maximum limit can be imposed without changing HomeCanvas, the layout covers extreme combinations up to 12×8 without breaking existing tiles. Tests with HTTPS fake host (full response, `null`, invalid JSON, unknown schema, timeout, TLS, offline, valid/wrong token, recovery, cache and LRU), enlarged text/overflow tests, extreme proportions 4×2/6×2/12×2/2×4/2×6/2×8/12×8, all states and geometric side-by-side/stacked verification; screenshots and single-file export regenerated without token. Details and evidence in [`docs/fase-4-report.md`](docs/fase-4-report.md), [`docs/fase-4-onboarding-report.md`](docs/fase-4-onboarding-report.md) and [`docs/fase-4-layout-responsive-report.md`](docs/fase-4-layout-responsive-report.md). Visual verification on the real Pi completed successfully on 20/12/2026. **To change the tile size, besides resizing it by dragging its corner, it is recommended to change the text size (`Text size`) from the web dashboard** (tile editor → Widget panel → Save to panel), not only the tile size; this point must remain clear also in the README revamped in #37.
- **Onboarding, actionable messages and single-file Custom widget (#24, completed):** distinct messages with indicated action for missing/invalid address (opening the tile settings and an example), initial loading, TLS/CA (`tools/install-panel-ca.sh`), `401`/token (`--rotate-token` or settings), timeout/unreachable host, unsupported schema and invalid response, without clearing the last valid data. Missing `cpu.temp` stays `n/d` with `cpu_temp_unavailable` note and tooltip, without false alarm. Updated help texts for `address`, `name`, `refresh`, `token` (optional, `--rotate-token` rotation, HomeCanvas plain-text storage). “Verifica connessione” ("Check connection") control in error states based on `GET /v1/health`: on tap only, no request in `build`, no effect on polling/cache and no action from a hidden tile. Single-file variant generated with `python3 tools/export_custom_widget.py` in `exports/dms1e4_pc_stats_custom.dart` (a single `.dart`, `final widgetType = DashboardWidgetType(...)`, parser included, no imports of its own files), verified on `app-ref` with the canonical multi-file add-on; check command `python3 tools/export_custom_widget.py --check` and tests `tools/test_export_custom_widget.py` + dedicated Flutter tests. Details and evidence in [`docs/fase-4-onboarding-report.md`](docs/fase-4-onboarding-report.md).
- **Multi-device user guide (#25, completed on 20/12/2026):** [`docs/install.md`](docs/install.md) accompanies a non-developer user from installation to widget use: roles of the Windows PC, Raspberry Pi via SSH, panel screen/touch and PC or phone browser; private network and DHCP reservations; package/checksum verification; separate PawnIO installation with consent and `cpu.temp: n/d`/`cpu_temp_unavailable` behavior; copy-paste commands for `host/build.ps1`, `host/install.ps1`, `tools/install-panel-ca.sh` via `scp`/`ssh`, `-Verify` and `curl` from the Pi; exact HomeCanvas steps on the pinned `app-ref` (code login on the panel, **Settings → Display → Dashboard → “Widgets written in Dart”** switch, single-file Custom widget for the private repository and third-party library `dms1e4/PFMonitor` for #29, adding the tile on a test page and options `Address`, `Name`, `Refresh every`, `Token`); troubleshooting, maintenance (IPs, token, certificate renewal/rotation), uninstall/recovery from a clean package and security. The guide was used as the script in the end-to-end validation of #26, updated with wizard #39, verified with the private package and finalized in #27 ([`docs/package.md`](docs/package.md)); it was translated into English in #28.
- **Guided Windows wizard (#39, completed and verified on 20/12/2026; follow-ups #43–#45):** `host/PFMonitor.Setup/` is a self-contained single-file `net10.0-windows` WinForms app (`PFMonitor.Setup.exe`, UAC elevation) with testable logic in `host/PFMonitor.Setup.Core/` (`net10.0`): input/IP/Private network/occupied port validation, actionable preflight, parsers for `install.ps1`/`-Verify`/`uninstall.ps1`/`--rotate-token`/CA scripts with one-time token extraction in memory and redaction from logs/summaries, masked `TokenVault` with copy, PawnIO verification (SHA-256 hash `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version `2.2.0.0`, Authenticode signature `namazso.eu`, explicit confirmation before execution, no download/included artifact), `scp`/`ssh` commands with `ssh -t` and only public `ca.crt` + `tools/install-panel-ca.sh`, maintenance actions (`-Verify`, `--rotate-token`, `-RenewCertificate`, `-RotateCa`, restarting PawnIO device/service with `pnputil`/`Restart-Service`, `uninstall.ps1` with `-RemoveData` and double confirmation). Reuses `host/install.ps1`, `host/Installer*.ps1`, `host/uninstall.ps1` and `tools/install-panel-ca.sh` without duplicating or weakening security rules; the `docs/install.md` guide (section 2, including section 2.9 on background service status) is updated with the wizard path and keeps the manual commands as fallback. Published with `host/build-wizard.ps1`; Core tests (`PFMonitor.Setup.Core.Tests`, 64 cases), Windows probe/form tests (`PFMonitor.Setup.Tests`, 7 cases, including the anti-truncation check for token hints), PowerShell static checks and updated CI. Manual verification on 20/12/2026 on real PC/Pi: clean installation with new token, CA on the Pi via OpenSSH, Custom widget with numeric CPU/GPU temperatures, negative PawnIO artifact test, `-Verify`, token rotation, certificate renewal, CA rotation + CA on the Pi, uninstall with/without `-RemoveData`, idempotent reinstall and final clean installation; fixed the token hint text that was truncated. Documented limitation: the visual test without PawnIO on the panel requires a PC reboot (device pending reboot); on the host side `--once` without ACL returns `cpu.temp: null`/`cpu_temp_unavailable`. Details and evidence in [`docs/fase-5-wizard-report.md`](docs/fase-5-wizard-report.md). Open wizard follow-ups: #43 guided PawnIO download, #44 tray/background status indicator and #45 graphics and UX restyling.
- **End-to-end validation (#26, completed on 21/12/2026, PR #50):** clean path on real PC and Pi with wizard #39 and HomeCanvas dashboard, both **without PawnIO** (`cpu.temp` `n/d`/`cpu_temp_unavailable`, other metrics working) and **with PawnIO** (official installer verified hash/version/signature and explicit consent, ACL restricted to the service account, numeric CPU temperature); verified code login, **Widgets written in Dart** switch on the panel, upload of the single-file Custom widget (`exports/dms1e4_pc_stats_custom.dart`, build 251 s, matching hash), test page, Address/Name/Refresh/Token options and save; manual fallback paths (`install.ps1 -Verify`, `uninstall.ps1 -RemoveData`, `install.ps1` with/without token, `tools/install-panel-ca.sh` via `scp`/`ssh`); TLS with unknown CA and wrong SAN rejected, plain HTTP rejected, exact firewall verified with LAN phone blocked, token active (401/200) and without token (200); comparison of readings with Task Manager and portable HWiNFO; 3×3, 6×2, 2×6 layout, Text size 1.4, invalid address message without overflow; hidden widget with no requests (0 new connections in 30 s) and resumption on return (5 connections/10 s); automatic recovery of service and widget after reboots. **Limitations documented and accepted by the user on 21/12/2026:** sleep/wake and 12–24 h duration test not completed cleanly due to hardware/firmware instability of the test PC (PCI Express errors `WHEA-Logger 16/17`, abnormal reboots; user indicates BIOS/Intel ME drivers to be updated and similar crashes already occurred); memory budget over the limits in one reading after 3 h 44 min (working set 81,530,880 bytes, private 30,859,264 bytes) tracked in follow-up **#49**. Guide updated with note on the OpenSSH window (`Premere INVIO`, "Press ENTER"), Italian labels and 3×3 layout behavior on an 800×480 panel; details and sanitized evidence in [`docs/fase-5-e2e-report.md`](docs/fase-5-e2e-report.md).
- **Private package (#27, completed):** `python3 tools/build_package.py --out dist` assembles `PFMonitor-0.1.0-private.zip` (and `.sha256`) from git-tracked files only, published host/wizard, self-contained ZIP `host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip`, `VERSION`, `SHA256SUMS.txt`, `THIRD-PARTY-NOTICES.md`, `licenses/` and documentation; it rejects PawnIO, tokens/configurations, private keys, certificates, `bin/obj`, `*.pdb` and CR in `install-panel-ca.sh`. `tools/verify-package.ps1` verifies an extracted folder (host version `0.1.0`, wizard file `0.1.0.0`, hashes, absence of secrets/PawnIO, host ZIP). Details in [`docs/package.md`](docs/package.md); evidence in [`docs/fase-6-package-report.md`](docs/fase-6-package-report.md). The checksum detects corruption but does not replace trust in provenance; **there is no automatic update**. The repository remains private and no release/PR to the catalogue has been published.
- **HTTPS fake host**: `tools/fake_host.py` (Python standard library only) for development and testing of the contract and the widget.
- **HomeCanvas library**: `tools/`, `templates/`, `app-ref`, `.flutter-version` derived from [HomeCanvas-Widgets](https://github.com/vwillcox/HomeCanvas-Widgets) and pinned to exact versions.

### Pinned versions

- `app-ref`: `9e3b4403e61d722f379c78db761808f8e75b4a03` (HomeCanvas `main` as of 17/12/2026, version 2.1.1+14)
- `.flutter-version`: `3.47.7` (Dart 3.13.5)

### Phase 0 outcome (18/12/2026)

Gate passed with the caveat tracked in issue #22, later closed on 19/12/2026 with the PawnIO device ACL restricted to the service account: TLS, firewall and GPU/CPU usage metrics verified on real PC and Pi; evidence in [`docs/fase-0-report.md`](docs/fase-0-report.md) and [`docs/fase-3-pawnio-acl-report.md`](docs/fase-3-pawnio-acl-report.md).

### Phase 3 outcome — host base (19/12/2026, #20)

Verified on real PC and Pi: non-administrator virtual account `NT SERVICE\HomeCanvasPcStats`, minimum ACLs, restricted firewall with a second LAN host blocked (phone timing out), TLS 1.2/1.3 rejecting unknown CA and wrong SAN, API `401/200/404/405`, immediate token rotation without restart, absence of token in files/logs/Event Log, idempotent and selective reinstall and uninstall. PawnIO and HVCI were not modified. Service resources: working set 61.85 MB at idle and 65.90 MB while polling, private bytes 17.47–19.39 MB, CPU 0.191% of total capacity while polling and 0% at idle (revised budget approved by the user). Details and evidence in [`docs/fase-3-report.md`](docs/fase-3-report.md).

### Phase 4 outcome — HomeCanvas widget (19/12/2026, #21)

Widget `dms1e4_pc_stats` complete and automatically verified against the pinned `app-ref` (`9e3b4403e61d722f379c78db761808f8e75b4a03`, HomeCanvas 2.1.1+14): `flutter analyze` without issues, 62 tests passed (including HTTPS fake host with temporary certificates, TLS, timeout, offline, valid/wrong token, recovery, LRU cache and 2×2/3×2/4×3 layout with enlarged text), `catalogue.py check`/`--app` checks without errors and 960×600 screenshot regenerated from `preview` only. Sanitized evidence in [`docs/fase-4-report.md`](docs/fase-4-report.md).

### Phase 4 outcome — onboarding, actionable messages and single-file Custom widget (19/12/2026, #24)

Distinct actionable messages, `cpu_temp_unavailable`/`n/d` note, option help texts and manual connection check on `/v1/health` verified with dedicated Flutter tests (74 tests passed, 2 skipped) and HTTPS fake host. Single-file variant `exports/dms1e4_pc_stats_custom.dart` (59,740 bytes) generated and verified with `python3 tools/export_custom_widget.py --check`, `python3 tools/test_export_custom_widget.py` (7 tests) and compiled as `customCodeWidgets` on HomeCanvas at the pinned `app-ref`, keeping the multi-file add-on as the canonical source. Screenshot regenerated unchanged (960×600, 29,506 bytes) without token. Sanitized evidence in [`docs/fase-4-onboarding-report.md`](docs/fase-4-onboarding-report.md). The end-to-end verification on the Pi and the real upload from the Custom widgets page remain in issue #26.

### Phase 4 outcome — responsive widget layout (20/12/2026, #46, closed)

Layout reworked in `widgets/dms1e4_pc_stats/dms1e4_pc_stats.dart` with breakpoints based on `constraints`/aspect ratio: CPU and GPU side by side in wide and short tiles, stacked in square/vertical tiles, adaptive header/footer/metrics and typography measured with `TextPainter` (readable minimums, text scale capped at 1.6 in the tile), no `FittedBox` on the whole content. Verified on the pinned `app-ref` that `DashboardWidgetType` does not support `maxWidth`/`maxHeight`/proportion (12×8 grid): no maximum limit added; defaults remain 3×3, minimum 2×2 and `fitsItself: true`. Added tests for extreme proportions 4×2/6×2/12×2/2×4/2×6/2×8/12×8, text scale 1.0/1.6/2.0, long names, all states, absence of overflow and side-by-side/stacked arrangement; regenerated single-file export `exports/dms1e4_pc_stats_custom.dart` and screenshot; `docs/install.md` guide and widget texts updated with recommended sizes and limits. Visual verification on the real Raspberry Pi completed successfully (confirmed by the user on 20/12/2026); PR #48 with green CI. To adjust the size, besides resizing the tile, it is recommended to change **Text size** from the web dashboard (tile editor → Widget panel → Save to panel), always from the web dashboard. Sanitized evidence in [`docs/fase-4-layout-responsive-report.md`](docs/fase-4-layout-responsive-report.md).

### Phase 5 outcome — end-to-end validation (20–21/12/2026, #26, closed)

Complete validation on real PC and Pi with wizard #39 and the HomeCanvas dashboard: clean path without PawnIO (`n/d`/`cpu_temp_unavailable`) and with PawnIO (hash/version/signature verification `namazso.eu`, explicit consent, restricted ACL, numeric CPU temperature), public CA on the Pi via OpenSSH, code login and **Widgets written in Dart** switch on the panel, upload of the single-file Custom widget on a test page, tile configuration and save, manual fallbacks (`-Verify`, `install-panel-ca.sh`, `uninstall.ps1 -RemoveData`, `install.ps1` with/without token), TLS/firewall/token (401/200 with and without token, LAN phone blocked), comparison with Task Manager and HWiNFO, 3×3/6×2/2×6 layout and Text size 1.4 without overflow, no requests to hidden widget, recovery after reboot. Sanitized evidence in [`docs/fase-5-e2e-report.md`](docs/fase-5-e2e-report.md); environmental limits accepted by the user (sleep/wake and 12–24 h duration not completed due to PCIe hardware instability/reboots of the test PC; memory budget over the limits after ~3 h 44 min) with follow-up **#49**.

## Structure

```text
host/
  HomeCanvasPcStats.Core/       # net10.0: JSON contract, pure sampling, config/token/API
  HomeCanvasPcStats/            # net10.0-windows: Windows providers, service, HTTPS, CLI
  HomeCanvasPcStats.Tests/      # Core tests (net10.0, also run on Linux)
  HomeCanvasPcStats.Host.Tests/ # Windows host tests (TLS, API, certificate, CLI)
  HomeCanvasPcStats.slnx
  PFMonitor.Setup.Core/         # net10.0: validation, network preflight, output parsers, token vault, commands, PawnIO policy (#39)
  PFMonitor.Setup/              # net10.0-windows: guided UAC WinForms wizard PFMonitor.Setup.exe (#39)
  PFMonitor.Setup.Core.Tests/   # wizard Core tests (net10.0, also run on Linux)
  PFMonitor.Setup.Tests/        # wizard Windows probe/form tests (net10.0-windows)
  InstallerCommon.ps1           # testable PowerShell functions (ACL, firewall, token, atomic writes)
  InstallerCertificates.ps1     # CA/server certificate, idempotent plan, CA export, summary
  InstallerPawnio.ps1           # PawnIO device ACL restricted to the service account and restore (#22)
  InstallerVerify.ps1           # verification of service, firewall, PawnIO ACL, certificates and TLS /v1/health
  install.ps1                   # service, certificate/CA, firewall, token, summary, -Verify
  uninstall.ps1                 # service and own rule removal
  build.ps1                     # self-contained single-file host win-x64 publish
  build-wizard.ps1              # self-contained single-file wizard win-x64 publish (#39)
  tests/                        # PowerShell function tests
widgets/dms1e4_pc_stats/        # complete HomeCanvas add-on + parser + tests
exports/dms1e4_pc_stats_custom.dart # single-file export generated for Custom widgets
tools/                          # catalogue.py and library tools + fake_host.py
tools/export_custom_widget.py   # generates/verifies the single-file export (#24)
tools/test_export_custom_widget.py # Custom widget export tests (#24)
tools/install-panel-ca.sh       # idempotent public CA installation on the Pi via SSH
tools/test_install_panel_ca.sh  # automatic test of the Pi script (Linux CI)
templates/                      # add-on templates (dart, json)
docs/api.md                     # API contract
docs/install.md                 # multi-device step-by-step user guide (#25 + wizard #39, finalized in #27)
docs/package.md                 # private package 0.1.0: contents, creation, verification, install/recovery (#27)
docs/fase-0-report.md           # Phase 0 evidence
docs/fase-3-report.md           # Phase 3 real verification evidence (#20)
docs/fase-3-setup-report.md     # guided setup real verification evidence (#23)
docs/fase-3-pawnio-acl-report.md # PawnIO ACL and CPU temperature real verification evidence (#22)
docs/fase-4-report.md           # Phase 4 evidence: widget, cache, states and fake host (#21)
docs/fase-4-onboarding-report.md # onboarding, actionable messages and Custom widget evidence (#24)
docs/fase-4-layout-responsive-report.md # responsive layout, HomeCanvas limits and test evidence (#46)
docs/fase-5-wizard-report.md    # guided Windows wizard implementation, test and manual verification evidence (#39)
docs/fase-5-e2e-report.md       # end-to-end validation evidence wizard + HomeCanvas + real network (#26)
docs/fase-6-package-report.md   # final documentation and private package evidence (#27)
VERSION                         # 0.1.0, host/wizard/package version
THIRD-PARTY-NOTICES.md          # third-party notices/licenses and PawnIO references (not included)
licenses/                       # full third-party license texts
tools/build_package.py          # private package creation and verification (#27)
tools/verify-package.ps1        # extracted package verification: version, SHA-256, files, no secrets/PawnIO
tools/test_build_package.py     # automatic package tests (#27)
.github/workflows/check.yml     # CI: safety/tools, widget, Core, host, wizard, package, index publish
app-ref                         # HomeCanvas commit used for widget and tests
.flutter-version                # pinned Flutter version
```

## Host data and security

- Data directory: `%ProgramData%\HomeCanvasPcStats\` with protected ACL (Administrators/SYSTEM full control, `NT SERVICE\HomeCanvasPcStats` read-only). Contains `config.json`, `ca.crt` (public CA certificate only), `ca.key` (CA private key, SYSTEM/Administrators-only ACL: the service cannot read it), `server.crt`, `server.key`, `install.json` (non-secret metadata: IP/port/panel IP/user, exported CA path, expiry dates; used by `-Verify`), optional `token.json` (salt and salted hash only, never the plaintext token) and the `bundle` subfolder writable only by the service for single-file extraction.
- `config.json`: `listenAddress` (exact private IPv4), `port` (default `8765`), boolean `tokenRequired`. If `tokenRequired` is `true`, missing or corrupted `token.json` makes startup fail or the service respond `500` (fail-closed), never disable authentication.
- The listener accepts only TLS 1.2/1.3, one request per connection (`Connection: close`), headers within 8 KiB and at most 16 connections; there is no HTTP listener or fallback. The server certificate must be PEM with private key, SAN `IP:<listen IP>`, EKU `serverAuth` and RSA ≥2048 or ECDSA ≥256 key; it is validated at startup.
- The token is optional (additional defense): 32 random bytes base64url, `SHA-256(salt || token)` hash with constant-time comparison. `--rotate-token` requires administrator privileges, atomically updates `token.json` and shows the new token only once; the service re-reads it on every request, so the previous token stops working immediately without restart. If the token is not configured, `--rotate-token` does not enable it: use `install.ps1 -GenerateToken`.
- `install.ps1` requires elevation, `-PanelIp` and, if the PC has multiple active private addresses, `-ListenAddress`; the network must be set to Private. Without `-CertificatePath`/`-PrivateKeyPath` (recommended mode) it idempotently generates and keeps a local CA (3650 days) and server certificate (397 days, SAN `IP:<ListenAddress>`): if valid and not near expiry it leaves them unchanged byte for byte; renews the server with the same CA on `-RenewCertificate`, if the SAN/IP changes or if it expires within 30 days; rotates CA and server on `-RotateCa`, if the CA expires within 90 days or is invalid; replaces files atomically without duplicates. Exports only the public `ca.crt` to `%ProgramData%\HomeCanvasPcStats\ca.crt` or to `-ExportCaTo`; never exports `ca.key`/`server.key`. `-PanelUser` (default `pi`) appears in the `scp`/`ssh` commands printed in the summary. `-CertificatePath`/`-PrivateKeyPath` remain supported as an explicit advanced mode (no local CA generated/exported). It does not download or install PawnIO: if the `ROOT\PAWNIO\0000` device is present, it idempotently sets its security descriptor with the minimal SDDL `D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;<SID-service-account>)` (full access only to SYSTEM, Administrators and `NT SERVICE\HomeCanvasPcStats`); if the device is missing it warns and leaves `cpu.temp: null` with `cpu_temp_unavailable` until PawnIO is installed separately and `install.ps1` is re-run. Changing the device ACL is an explicit and limited exception: the service remains non-administrator, but its account gains kernel-level access to PawnIO; no ACE is granted to interactive users, `Users`, `Everyone`, `Authenticated Users` or `INTERACTIVE`, and HVCI/driver blocklist remain active. To make the change effective a PC reboot (or device reinstall) may be needed; the installer reminds the user. As verified on the target, alternatively from an administrator PowerShell: `pnputil /restart-device "ROOT\PAWNIO\0000"` and `Restart-Service HomeCanvasPcStats`. Without `-GenerateToken` the existing token is kept; with `-GenerateToken` it is replaced and shown only once. The summary never contains the token, private keys or private certificates; at the end the installer runs the post-installation verification and fails with actionable messages if service, firewall, PawnIO ACL (if present), certificates or `/v1/health` are not correct.
- `install.ps1 -Verify [-PanelIp <panel IP>]` runs only the verification: `HomeCanvasPcStats` service running with expected account/path; firewall rule `HomeCanvasPcStats HTTPS` with TCP/port/program/Private profile/local IP/exact panel IP (if the Pi IP has changed it indicates how to update it); PawnIO device ACL compliant (`[OK]`), device absent (`[WARN]`, `cpu.temp` stays `n/d`) or non-compliant ACL (`[FAIL]` with actionable command); validity of CA/server/key and match of the exported `ca.crt`; `GET /v1/health` over HTTPS with TLS verification anchored to the local CA and the installed server certificate, without callbacks that ignore errors. With the token generated in the same run it verifies `200` with Bearer; if the token is not available (reinstall or subsequent `-Verify`) it verifies `401` with `WWW-Authenticate: Bearer` and a missing/wrong token is rejected if provided. No token is printed or saved.
- `tools/install-panel-ca.sh [ca.crt]` (default `/tmp/pfmonitor-ca.crt`) must be run on the Pi via the `scp`/`ssh` commands from the summary: it rejects files containing private keys or non-CA certificates, installs only the public certificate to `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` (root:root 0644) atomically, runs `update-ca-certificates`, verifies with `openssl verify` against the system bundle, restarts the user `homecanvas.service` if present/active and prints a clear result. It is idempotent and neither requires nor stores private keys.
- `uninstall.ps1` removes only the service and firewall rule `HomeCanvasPcStats HTTPS` and restores the default PawnIO device security descriptor (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`) by removing the service account ACE; without `-RemoveData` it leaves data in `%ProgramData%`. It does not uninstall PawnIO and does not touch other unrelated rules or services.

## Local checks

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

# Installer: PowerShell functions, certificates/summary/verification and single-file publish (Windows PowerShell)
powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1

# Pi CA script: idempotent Linux test and rejection of private keys/non-CA certificates (Ubuntu CI)
bash tools/test_install_panel_ca.sh

# Widget inside HomeCanvas (same operations as CI)
bash tools/try.sh

# Single-file export for the Custom widgets page (regenerate after widget changes)
python3 tools/export_custom_widget.py
python3 tools/export_custom_widget.py --check

# Private package (#27): tests, creation and verification (after host/build.ps1 and host/build-wizard.ps1)
python3 tools/test_build_package.py
python3 tools/build_package.py --out dist
python3 tools/build_package.py --verify dist/PFMonitor-0.1.0-private.zip
# After extraction into a clean folder:
# powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
```

In CI, after `generate`, the export `exports/dms1e4_pc_stats_custom.dart` is copied to `HOMECANVAS_WIDGETS` before `scripts/widget-build.sh generate` so it enters as `customCodeWidgets` and is analyzed/compiled on the pinned `app-ref`. Locally the same can be done by setting `HOMECANVAS_WIDGETS` to a folder containing the export. Details and evidence in [`docs/fase-4-onboarding-report.md`](docs/fase-4-onboarding-report.md).

### Private package (#27)

The private package `PFMonitor-0.1.0-private.zip` (plus `PFMonitor-0.1.0-private.zip.sha256`) is created on Windows after publishing host and wizard and contains:

- git-tracked sources, documentation, widget and `exports/dms1e4_pc_stats_custom.dart`;
- `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe` (self-contained single-file `win-x64`, version `0.1.0`);
- `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` (self-contained single-file wizard #39, file version `0.1.0.0`);
- `host\artifacts\packages\HomeCanvasPcStats-0.1.0-win-x64.zip` (self-contained host ZIP with only `HomeCanvasPcStats.exe`);
- `VERSION`, `SHA256SUMS.txt` (all package files), `THIRD-PARTY-NOTICES.md`, `licenses/` (MPL-2.0, MIT, HidSharp/Apache-2.0, Mono, HomeCanvas-Widgets) and `docs/package.md` with installation/recovery.

It does not include PawnIO, tokens, configurations, private keys or certificates. To create and verify:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1
python3 tools\build_package.py --out dist
# Verify an archive or an extracted folder:
python3 tools\build_package.py --verify dist\PFMonitor-0.1.0-private.zip
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1 -PackageRoot C:\PFMonitor\PFMonitor-0.1.0
```

The script rejects forbidden files (PawnIO, `ca.key`/`server.key`/`server.crt`/`ca.crt`, `token.json`, `config.json`, `install.json`, `*.pfx`/`*.p12`/`*.pdb`, `bin/obj`, `.git`), embedded PEM keys/certificates and CR in `install-panel-ca.sh`; creation is deterministic on the same inputs. The **checksum detects corruption/modifications relative to the expected value but does not replace trust in provenance**; host and wizard are not Authenticode-signed by the project. **There is no automatic update:** every new version must be provided as a new verified package. Full details in [`docs/package.md`](docs/package.md) and evidence in [`docs/fase-6-package-report.md`](docs/fase-6-package-report.md).

### Recommended path: guided Windows wizard (#39)

```powershell
# 1) Publish host and wizard (or use the executables already present in the private package)
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1

# 2) Launch the wizard by double-click (asks for UAC) from the package folder:
#    host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe
#    Alternatively: PFMonitor.Setup.exe --root C:\PFMonitor\PFMonitor-0.1.0
```

The wizard provides guidance in Italian: prerequisites and host hash, choice of IPs/port/SSH user with preflight on `Private` network and occupied port, explicit PawnIO choice (**Installa PawnIO (per la temperatura CPU)** ("Install PawnIO (for CPU temperature)") after SHA-256 hash/version/Authenticode signature verification and confirmation, or **Continua senza PawnIO** ("Continue without PawnIO") with `cpu.temp: n/d`), execution of `host\install.ps1` with verification, token shown **only once, masked with copy** (never in logs/files/summaries), public CA installation on the Pi via OpenSSH window (`ssh -t`, passwords typed by the user and not saved; only public `ca.crt` + `tools\install-panel-ca.sh`), final verification and HomeCanvas steps, maintenance (`-Verify`, `--rotate-token`, `-RenewCertificate`, `-RotateCa`, restarting PawnIO device/service, `uninstall.ps1` also with `-RemoveData` and explicit confirmation). The wizard downloads nothing, does not include PawnIO, does not modify HVCI/driver blocklist and does not weaken TLS/firewall/ACL. Updated step-by-step guide in [`docs/install.md`](docs/install.md) (section 2); evidence and test status in [`docs/fase-5-wizard-report.md`](docs/fase-5-wizard-report.md).

### Manual path: guided installation on Windows PC and Pi (issue #23, fallback/automation)

The following commands remain the underlying reference and fallback for troubleshooting/automation (same scripts used by the wizard).

```powershell
# 1) Publish the host (produces host\artifacts\publish\win-x64\HomeCanvasPcStats.exe)
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1

# 2) Install/update from an administrator PowerShell.
#    Generates local CA and server certificate with the PC IP SAN, exports ca.crt,
#    creates the service, restricted firewall rule and (if requested) token; verifies everything.
#    The command prints the token only once and the summary with URL,
#    CA path and scp/ssh commands for the Pi.
.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -PanelUser pi -GenerateToken

# 3) Run the scp/ssh commands printed in the summary (from another computer),
#    for example with default CA C:\ProgramData\HomeCanvasPcStats\ca.crt:
scp "C:\ProgramData\HomeCanvasPcStats\ca.crt" pi@192.168.1.221:/tmp/pfmonitor-ca.crt
scp "C:\PFMonitor\tools\install-panel-ca.sh" pi@192.168.1.221:/tmp/install-panel-ca.sh
ssh pi@192.168.1.221 "chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt"

# 4) Subsequent verification without changes (service, firewall, certificates/CA and /v1/health)
.\host\install.ps1 -Verify -PanelIp 192.168.1.221

# Export only the public CA certificate to a user-readable path
.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -ExportCaTo C:\Users\tuoutente\Desktop\pfmonitor-ca.crt

# Renew the server certificate with the same CA (no action on the Pi)
.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -RenewCertificate

# Rotate CA + server certificate (then re-run the scp/ssh commands on the Pi)
.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -RotateCa

# If the Pi IP changes: update the firewall rule without rotating certificates
.\host\install.ps1 -PanelIp 192.168.1.222 -ListenAddress 192.168.1.213

# Token rotation (administrator PowerShell; shows the new token only once)
& 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' --rotate-token

# Removal (without -RemoveData keeps the data in ProgramData)
.\host\uninstall.ps1
```

- The panel IP must stay stable with a DHCP reservation: the firewall rule accepts only that exact IP. If it changes, re-run the installer with the new `-PanelIp` (valid certificates are kept and the summary shows the exact command).
- Default expiry: local CA 3650 days, server certificate 397 days. The installer automatically renews only the server if it expires within 30 days or if the PC IP/SAN changes; it rotates CA and server if the CA expires within 90 days or with `-RotateCa`. After a CA rotation the `scp`/`ssh` commands must be re-run on the Pi (the Pi script replaces the public certificate and restarts HomeCanvas).
- `C:\ProgramData\HomeCanvasPcStats\ca.key` (CA private key) has SYSTEM/Administrators-only ACL and is not used by the service; do not copy it to the Pi or commit it. Only the public `ca.crt` must be transferred with `scp`.
- The external-certificate mode (`-CertificatePath`/`-PrivateKeyPath`) remains supported for advanced uses, but does not generate/export a local CA nor guide the Pi's trust.
- Real verification on the PC/Pi is completed (sanitized evidence in [`docs/fase-3-setup-report.md`](docs/fase-3-setup-report.md)); the updated multi-device step-by-step user guide with the wizard is in [`docs/install.md`](docs/install.md) (#25 + #39, used as the script in #26). The wizard path was verified on 20/12/2026 on real PC/Pi (evidence in [`docs/fase-5-wizard-report.md`](docs/fase-5-wizard-report.md)); the complete end-to-end validation, including the visual test without PawnIO on the panel, was performed on 20–21/12/2026 in #26 (evidence in [`docs/fase-5-e2e-report.md`](docs/fase-5-e2e-report.md); environmental limits on sleep/wake, duration and memory budget tracked in follow-up #49). The PawnIO device ACL for CPU temperature is managed by `install.ps1`/`uninstall.ps1` and by the wizard (issue #22, evidence in [`docs/fase-3-pawnio-acl-report.md`](docs/fase-3-pawnio-acl-report.md) and [`docs/fase-5-wizard-report.md`](docs/fase-5-wizard-report.md)).

### HTTPS fake host

```bash
# Generate temporary CA/certificate (OpenSSL) and print the CA path
python3 tools/fake_host.py --port 0 --scenario cpu-missing

# With explicit certificates and token
python3 tools/fake_host.py --cert server.crt --key server.key --token my-token

# Only the /v1/stats body of a scenario
python3 tools/fake_host.py --scenario ok --once
```

Details and scenarios in [`docs/api.md`](docs/api.md#7-fake-host-https-toolsfake_hostpy).

## Security

- HTTPS only with standard TLS verification; no HTTP fallback, no certificate bypass, no redirects followed.
- The widget token is optional, must never be placed in URLs, logs, screenshots or repositories; HomeCanvas stores it in plain text in its own configuration. Do not commit private keys, `token.json` or private certificates.
- `--rotate-token` and the installer do not write the token to summary files or logs; service errors are generic and do not include headers, tokens or keys.
- PawnIO remains a driver installed separately with explicit consent and artifact verification; the installer does not download or install it and does not disable HVCI or the driver blocklist. The ACL exception (#22) grants access to the PawnIO device only to the non-administrator virtual service account (in addition to SYSTEM/Administrators), not to interactive users; `uninstall.ps1` restores the default security descriptor.
- **Windows wizard (#39):** `PFMonitor.Setup.exe` requires UAC elevation but reuses the same scripts without duplicating security logic: it does not download or include PawnIO, verifies SHA-256 hash/version/Authenticode signature and asks for confirmation before running the installer chosen by the user; does not modify HVCI/blocklist; the token stays only in memory, masked with copy, never in logs/files/summaries; SSH/sudo passwords are typed in the OpenSSH window and not saved; only public `ca.crt` is transferred with `tools/install-panel-ca.sh` (never `ca.key`/`server.key`/`server.crt`). The temporary help file contains only public paths/IPs/user and is deleted. Follow-ups: #43 guided download of PawnIO from the official repository only after explicit consent and with mandatory hash/version/signature verification; #44 background service status indicator/tray icon (currently the service shows no icon in the notification area: status can be checked from Windows Services, `Get-Service HomeCanvasPcStats` or the wizard, `docs/install.md` section 2.9); #45 graphics and UX restyling of the Windows wizard.
- **Private package (#27):** `PFMonitor-0.1.0-private.zip` contains only tracked files and verified artifacts; it does not include PawnIO, tokens, configurations, private keys or certificates. The archive SHA-256 and `SHA256SUMS.txt` must be verified with `tools/verify-package.ps1` / `tools/build_package.py --verify`. The checksum detects corruption but does not replace trust in provenance (host and wizard are not Authenticode-signed); there is no automatic update.
- The repository remains private during implementation; no public release and no PR to the HomeCanvas catalogue without explicit user approval.
