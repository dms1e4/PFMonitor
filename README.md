<p align="center">
  <img src="./assets/readme/hero.svg" width="100%" alt="PFMonitor sends CPU and GPU readings from a Windows PC to a HomeCanvas panel over a private HTTPS connection">
</p>

<p align="center">
  <a href="https://github.com/dms1e4/PFMonitor/releases/latest"><img src="https://img.shields.io/github/v/release/dms1e4/PFMonitor?display_name=tag" alt="Latest GitHub release"></a>
  <a href="https://github.com/dms1e4/PFMonitor/blob/main/LICENSE"><img src="https://img.shields.io/github/license/dms1e4/PFMonitor" alt="MIT License"></a>
</p>

PFMonitor puts your Windows PC's **CPU and GPU usage and temperatures** on a **HomeCanvas dashboard** running on a Raspberry Pi. A small Windows service sends readings over your private network. There is no cloud account, history or remote control.

## See it on the panel

<p align="center">
  <img src="./widgets/dms1e4_pc_stats/screenshot.png" width="720" alt="PC stats tile preview with example CPU and GPU usage and temperature readings">
</p>

Example values, no token. On your panel, the tile displays readings from your PC.

**Tested on real hardware:** the complete PC-to-panel path was verified on Windows 11 and a Raspberry Pi running HomeCanvas 2.1.1+14, including TLS and firewall isolation, both PawnIO choices, responsive tile sizes and recovery after a PC reboot. See the [end-to-end report](docs/fase-5-e2e-report.md) for the test details.

## Install and first use

**You need:** a Windows 10/11 x64 PC, a Raspberry Pi running HomeCanvas 2.1.1+14, and stable private IPv4 addresses on the same local network. Administrator approval is needed to install the Windows service; physical access to the panel is needed to enable Dart widgets.

> **Release note:** The badge shows the latest published GitHub tag, and the release-page link opens that release. The repository may contain newer changes not yet included in that package. Check the release notes for its exact contents.

1. **Download the complete Windows package** from the [latest GitHub release](https://github.com/dms1e4/PFMonitor/releases/latest). Get the versioned `PFMonitor-<version>-windows-x64.zip` and matching `PFMonitor-<version>-SHA256SUMS.txt`; verify the archive against the checksum asset before extracting. The release page is the source of truth for the current version, asset names and checksum.
2. **Extract the whole archive** to a new folder and run `PFMonitor.Setup.exe` from inside it. Follow the wizard to install the host and copy the displayed **Certificate fingerprint (SHA-256)**. CPU temperature is optional: choose to install PawnIO with explicit consent and verification, or continue without it.
3. **Enable Dart widgets** on the physical panel: Settings → Display → Dashboard → **Widgets written in Dart**. In the HomeCanvas editor, add **PC stats** from the official widget catalogue.
4. **Configure the tile:** set **Address** to `https://<PC_IP>:8765`, paste the certificate fingerprint and, if you enabled one, the token. Select **Save to panel**.

For exact screenshots, verification commands, troubleshooting and maintenance, follow the [installation guide](docs/install.md).

### Resize the tile

Resize by dragging a corner in the dashboard editor. For best readability, also adjust **Text size** in the web dashboard: tile editor → Widget panel → **Text size** → **Save to panel**. Do not edit the Pi's configuration files to resize the widget.

## What it does

- **Live CPU and GPU readings:** usage and temperatures, refreshed every 2 seconds by default. Choose 2, 3, 5 or 10 seconds; a hidden tile does not poll the PC.
- **Adapts to the dashboard:** CPU and GPU sit side by side in wide tiles and stack in taller ones. The recommended tile size is 3×3; the minimum is 2×2.
- **Clear connection states:** explains common address, certificate, authentication and connection problems; keeps the last good reading visible with its age while reconnecting.
- **CPU temperature is optional:** it requires the separate PawnIO driver. Without it, the tile says “CPU temperature unavailable” and the other available readings continue to work. PawnIO is not bundled with PFMonitor.
- **Background service status:** the current source includes a separate, non-administrator tray indicator. See the release notes to confirm whether it is included in the package you download.

## Privacy and security

- The Windows service runs without administrator privileges. Its firewall rule allows connections only from the configured panel IP.
- HTTPS is required. The widget checks the PC's self-signed certificate against the SHA-256 fingerprint copied from the installer; no certificate authority is installed on the Pi.
- An optional token adds authentication. **HomeCanvas masks the token in its editor but stores it in its configuration in plain text.** Keep access to the panel and its configuration restricted.
- PFMonitor has no cloud connection, remote-control commands or history. It does not automatically update.

More detail is in the [security section of the user guide](docs/install.md#12-security-and-limits) and the [API contract](docs/api.md).

## Current limitations

- PFMonitor supports private IPv4 addresses only. The PC and panel need stable addresses on the same local network; it is not intended for public internet access or port forwarding.
- Sensor availability and readings depend on the PC hardware and drivers. CPU temperature specifically requires PawnIO; without it, that metric is unavailable.
- A clean 12–24 hour run and sleep/wake test have not yet been completed because of instability on the test PC. A memory-budget overrun was also observed after about 3 hours 44 minutes and remains under investigation in [#49](https://github.com/dms1e4/PFMonitor/issues/49). Reboot recovery was verified.

## Documentation and license

- [Installation guide](docs/install.md) — setup, configuration, troubleshooting, maintenance and uninstall.
- [API contract](docs/api.md) — endpoints and response format.
- [End-to-end validation](docs/fase-5-e2e-report.md) — real PC and Raspberry Pi test results and limitations.
- [v0.2.0 release verification report](docs/fase-6-release-0.2.0-report.md) — published assets, fingerprints and clean-package verification; [v0.1.0 report](docs/fase-6-release-report.md) for history.
- [Development notes](docs/development.md) — implementation and contributor information.
- [Third-party notices](THIRD-PARTY-NOTICES.md) and [license texts](licenses/).

PFMonitor is released under the [MIT License](LICENSE).
