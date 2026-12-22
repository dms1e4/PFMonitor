<p align="center">
  <img src="./assets/readme/hero.svg" width="100%" alt="PFMonitor — CPU and GPU usage and temperatures from a Windows PC on a HomeCanvas panel over a private local HTTPS connection">
</p>

PFMonitor brings the **CPU and GPU usage and temperatures of your Windows PC** to a **HomeCanvas dashboard** on a Raspberry Pi, over your private local network. A small background service on the PC serves the readings; the panel shows them in a compact **PC stats** tile. There is no cloud account, no history and no remote control.

## What it looks like

<p align="center">
  <img src="./widgets/dms1e4_pc_stats/screenshot.png" width="720" alt="PC stats widget preview showing CPU 12% at 54 °C and GPU 33% at 61 °C, updated now">
</p>

This is the repository's own preview of the `dms1e4_pc_stats` tile (960×600, no token; the interface follows HomeCanvas's British English source strings and can be translated through HomeCanvas language packs). On the panel the values come from your PC.

**Verified on real hardware:** the complete path was tested on a Windows 11 PC and a Raspberry Pi running HomeCanvas 2.1.1+14: wizard installation with and without PawnIO, numeric CPU temperature with PawnIO and `n/a` without it, TLS rejecting unknown certificates and plain HTTP, firewall blocking another LAN host, 3×3 / 6×2 / 2×6 tiles with Text size 1.4 and no overflow, no requests from a hidden tile, and recovery after reboot. The current host creates a self-signed server certificate and the widget pins its SHA-256 fingerprint, so no CA is installed on the Pi (the initial end-to-end validation in #26 used a public CA before the review fix #57/#58; cleanup instructions for that legacy CA are in the guide). Installation from the HomeCanvas third-party library `dms1e4/PFMonitor` was also verified on the real Pi, including download, rebuild/restart, tile configuration and live values. Evidence: [end-to-end validation](docs/fase-5-e2e-report.md), [wizard](docs/fase-5-wizard-report.md), [host security](docs/fase-3-report.md), [responsive layout](docs/fase-4-layout-responsive-report.md), [publication and library verification](docs/fase-6-publication-report.md) and [host certificate pinning report](docs/fase-6-host-cert-pinning-report.md). Documented limits: sleep/wake and 12–24 h runs were not completed because of test-PC hardware/firmware instability, and a memory-budget overrun after about 3 h 44 min is tracked in follow-up #49.

## Install and first use

PFMonitor is an early **public 0.1.0 preview**, released under the MIT License. The PC side comes from <https://github.com/dms1e4/PFMonitor>: download the complete release archive `PFMonitor-0.1.0-windows-x64.zip` from the [v0.1.0 GitHub release](https://github.com/dms1e4/PFMonitor/releases/tag/v0.1.0), verify its SHA-256 against the release body and `PFMonitor-0.1.0-SHA256SUMS.txt`, extract it into a new folder and run the guided Windows wizard `PFMonitor.Setup.exe` from that extracted package (starting it alone does not work). The wizard sets up a **Windows service**, a **firewall rule limited to the panel IP**, and optionally uses the third-party **PawnIO kernel driver** for CPU temperature (installed separately with explicit consent after hash/version/signature verification; without it CPU temperature shows `n/a` with the simple `CPU temperature unavailable` note, and `cpu_temp_unavailable` remains the API issue code). There are no automatic updates. The full step-by-step guide, including manual fallback commands, troubleshooting, maintenance and uninstall, is in [`docs/install.md`](docs/install.md); package contents and verification are in [`docs/package.md`](docs/package.md).

1. **Download and verify the release package.** Download `PFMonitor-0.1.0-windows-x64.zip` and `PFMonitor-0.1.0-SHA256SUMS.txt` from the [v0.1.0 release](https://github.com/dms1e4/PFMonitor/releases/tag/v0.1.0), check the archive SHA-256 against the release body and the checksum asset (verified value: `60115a1e112184d857371cf36fe98ed2551c2c270e07a4ccfe16a30f0133aa60`), extract the **whole** archive into a new folder (for example `C:\PFMonitor`) and optionally run `tools\verify-package.ps1` from the extracted `PFMonitor-0.1.0` folder. To build from source instead, use `powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1` and `powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1` as described in [`docs/package.md`](docs/package.md).
2. **Run the Windows wizard.** Start `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` (pass `--root <folder>` when starting it from outside the package root); Windows asks for administrator permission. The wizard checks prerequisites, network, IP addresses and port, offers an explicit PawnIO choice (install it separately after hash/version/signature verification, or continue without it), installs the `HomeCanvasPcStats` service, shows the token once in a masked field with a copy button, and verifies the host.
3. **Copy the PC certificate fingerprint.** The installer or wizard shows the PC server certificate's SHA-256 fingerprint (`Certificate fingerprint (SHA-256): <64 hex characters>`); copy it for the tile's **Certificate fingerprint (SHA-256)** option. The host creates a self-signed server certificate for the PC IP and keeps it unchanged until an explicit renewal or IP change; the widget trusts only the PC certificate matching this fingerprint (checked during the TLS handshake), with no CA installed on the Pi. If an older version installed a public CA on the Pi, remove it as described in the guide (section 6/11.3); it is no longer needed.
4. **Turn on Dart widgets on the panel.** On the physical panel open Settings → Display → Dashboard and enable **Widgets written in Dart**.
5. **Add the widget in HomeCanvas.** The widget `dms1e4_pc_stats` `0.5.1` was merged into the official HomeCanvas catalogue in `vwillcox/HomeCanvas-Widgets#14` on 21/12/2026; it also remains available from the verified HomeCanvas third-party library `dms1e4/PFMonitor`. The source in this repository is `0.5.2` (same options and API contract; the shorter CPU temperature note and qualified issue references in comments are pending upstream sync). Open the HomeCanvas editor from a PC or phone browser at `http://<PI_IP>:8090`, sign in with the code shown on the panel, and add **PC stats** from the catalogue or from **Add-ons → Third-party libraries** (`dms1e4/PFMonitor`, tick the untested-library risk checkbox, **Add library**, click **Download** on **PC stats** and wait for the panel to rebuild and restart). Then add **Home lab → PC stats** to a test page, set **Address** to `https://<PC_IP>:<port>`, paste **Certificate fingerprint (SHA-256)**, paste the **Token** if you generated one, and click **Save to panel**. The single-file Custom widget [`exports/dms1e4_pc_stats_custom.dart`](exports/dms1e4_pc_stats_custom.dart) remains available as an alternative local/fallback path (guide section 7.4).
6. **Check the tile.** It shows CPU and GPU percentages and temperatures. Without PawnIO, CPU temperature shows `n/a` with the simple `CPU temperature unavailable` note and no false alarm; the other readings keep working. The technical detail (`cpu_temp_unavailable`, PawnIO/ACL, `install.ps1 -Verify` and the PFMonitor link) is available in the tile tooltip and in the guide.

### Changing the tile size

Drag the tile's corner in the dashboard editor to resize it, and **it is recommended to change the tile's text size from the web dashboard**: tile editor → Widget panel → **Text size** → **Save to panel**. Always make these changes from the web dashboard, not by editing configuration files on the Pi.

The recommended size is **3×3** (minimum **2×2**); the layout adapts across the 12×8 grid. Wide or short tiles place CPU and GPU side by side; square or vertical tiles stack them. Details and options are in [`docs/install.md`](docs/install.md) sections 7.5–7.6.

## What you get

- **CPU and GPU at a glance:** usage and temperature for both, updated every 2 s by default (2, 3, 5 or 10 s selectable) while the tile is visible.
- **Local and private by design:** HTTPS only, with the PC's leaf certificate pinned by SHA-256 fingerprint and checked during the TLS handshake (no system trust store fallback), a firewall rule limited to the exact panel IP on the Private network, no HTTP fallback, no port forwarding and no cloud. An optional token adds a second check.
- **Works with or without PawnIO:** CPU temperature is numeric when the third-party kernel driver PawnIO is installed separately with explicit consent and verified hash/version/signature. Without it, the tile shows `n/a` with the simple `CPU temperature unavailable` note (`cpu_temp_unavailable` in the API) and keeps showing the other metrics. The service stays on a non-administrator account, and HVCI and the driver blocklist remain untouched.
- **Readable in every tile shape:** adaptive layout from 2×2 to the full 12×8 grid; long names wrap or show a tooltip, and text scaling inside the tile is capped so values stay readable.
- **Honest states and recovery:** distinct messages for missing or invalid address or fingerprint, TLS/pin mismatch, authentication, timeout/unreachable host, unsupported schema and invalid response. The last good reading stays visible, dimmed with its age, after an error; **Check connection** runs only when you tap it. Hidden tiles make no requests.
- **Guided setup and maintenance:** the Windows wizard reuses the verified installer scripts, keeps the token in memory only, shows the certificate SHA-256 fingerprint with a copy button, and covers verification, token rotation, explicit certificate renewal, restarting PawnIO/service and uninstall.

## Minimal prerequisites

- A Windows 10/11 x64 PC on a private network, with administrator rights (UAC) for the wizard.
- A Raspberry Pi running HomeCanvas 2.1.1+14 on the same private LAN, with a screen and touch on the panel to enable **Widgets written in Dart** and read the editor sign-in code. SSH access and `sudo` on the Pi are needed only for optional manual checks or to remove a CA installed by an older version.
- Stable RFC 1918 private IPv4 addresses (`10/8`, `172.16/12` or `192.168/16`) for the PC and Pi (DHCP reservations recommended); no port forwarding. The widget rejects loopback, link-local and public addresses.
- The PC certificate's SHA-256 fingerprint (shown by the installer or wizard) for the tile's **Certificate fingerprint (SHA-256)** option.
- Optional: PawnIO 2.2.0 installed separately with consent and verified hash/version/signature for numeric CPU temperature; without it CPU temperature is `n/a` with the `CPU temperature unavailable` note (`cpu_temp_unavailable` in the API).
- .NET SDK 10 is needed only to build from source; the v0.1.0 release package includes the published host and wizard.

## Documentation

- [User guide](docs/install.md) — step-by-step installation, widget configuration, maintenance, troubleshooting and uninstall.
- [Package](docs/package.md) — release contents, checksum verification, installation and recovery.
- [V0.1.0 GitHub release](https://github.com/dms1e4/PFMonitor/releases/tag/v0.1.0) — download the complete `PFMonitor-0.1.0-windows-x64.zip` and `PFMonitor-0.1.0-SHA256SUMS.txt`.
- [Release verification report](docs/fase-6-release-report.md) — tag, uploaded assets, SHA-256 fingerprints, anonymous download and clean-package verification evidence (#42).
- [API contract](docs/api.md) — schema 1 endpoints and error semantics.
- [Development notes](docs/development.md) — repository layout, implementation details, local checks and evidence links.
- [End-to-end validation](docs/fase-5-e2e-report.md) — real PC/Pi validation and documented limits.
- [Host certificate pinning report](docs/fase-6-host-cert-pinning-report.md) — self-signed server certificate, SHA-256 fingerprint and legacy CA cleanup (#58).
- [Publication and library verification](docs/fase-6-publication-report.md) — public repository, MIT license and HomeCanvas third-party library evidence.
- [Third-party notices](THIRD-PARTY-NOTICES.md) and [`licenses/`](licenses/) — third-party components and license texts.

## Project status and license

PFMonitor is a public preview at version `0.1.0`; the source code is released under the [MIT License](LICENSE). The repository is public, the [v0.1.0 GitHub release](https://github.com/dms1e4/PFMonitor/releases/tag/v0.1.0) distributes the complete package `PFMonitor-0.1.0-windows-x64.zip` with the separate `PFMonitor-0.1.0-SHA256SUMS.txt`, and the widget `dms1e4_pc_stats` `0.5.1` was approved and merged into the official HomeCanvas catalogue in `vwillcox/HomeCanvas-Widgets#14` on 21/12/2026 and remains available from the HomeCanvas third-party library `dms1e4/PFMonitor`. There are no automatic updates. Known non-blocking follow-ups are tracked in #43–#45, #49 and #62; any new release or further catalogue PR requires separate explicit approval.

Third-party components and their license texts are listed in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md) and [`licenses/`](licenses/).
