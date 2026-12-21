<p align="center">
  <img src="./assets/readme/hero.svg" width="100%" alt="PFMonitor — CPU and GPU usage and temperatures from a Windows PC on a HomeCanvas panel over a private local HTTPS connection">
</p>

PFMonitor brings the **CPU and GPU usage and temperatures of your Windows PC** to a **HomeCanvas dashboard** on a Raspberry Pi, over your private local network. A small background service on the PC serves the readings; the panel shows them in a compact **PC stats** tile. There is no cloud account, no history and no remote control.

## What it looks like

<p align="center">
  <img src="./widgets/dms1e4_pc_stats/screenshot.png" width="720" alt="PC stats widget preview showing CPU 12% at 54 °C and GPU 33% at 61 °C, updated now">
</p>

This is the repository's own preview of the `dms1e4_pc_stats` tile (960×600, no token; the widget's interface strings are currently in Italian). On the panel the values come from your PC.

**Verified on real hardware:** the complete path was tested on a Windows 11 PC and a Raspberry Pi running HomeCanvas 2.1.1+14: wizard installation with and without PawnIO, numeric CPU temperature with PawnIO and `n/d` without it, public CA on the Pi, TLS rejecting unknown CA and plain HTTP, firewall blocking another LAN host, 3×3 / 6×2 / 2×6 tiles with Text size 1.4 and no overflow, no requests from a hidden tile, and recovery after reboot. Evidence: [end-to-end validation](docs/fase-5-e2e-report.md), [wizard](docs/fase-5-wizard-report.md), [host security](docs/fase-3-report.md) and [responsive layout](docs/fase-4-layout-responsive-report.md). Documented limits: sleep/wake and 12–24 h runs were not completed because of test-PC hardware/firmware instability, and a memory-budget overrun after about 3 h 44 min is tracked in follow-up #49.

## Install and first use

PFMonitor is currently a **private 0.1.0 preview**. The PC side is installed with the guided Windows wizard `PFMonitor.Setup.exe` included in the private package `PFMonitor-0.1.0-private.zip`. The full step-by-step guide, including manual fallback commands, troubleshooting, maintenance and uninstall, is in [`docs/install.md`](docs/install.md).

1. **Get and verify the private package.** Receive `PFMonitor-0.1.0-private.zip` from the owner or the private checkout and verify its SHA-256 as described in [`docs/package.md`](docs/package.md). There are no public downloads and no automatic updates.
2. **Run the Windows wizard.** Extract the package and start `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe`; Windows asks for administrator permission. The wizard checks prerequisites, network, IP addresses and port, offers an explicit PawnIO choice (install it separately after hash/version/signature verification, or continue without it), installs the `HomeCanvasPcStats` service, shows the token once in a masked field with a copy button, and verifies the host.
3. **Install the public CA on the Pi.** In the wizard choose **Install CA on the Pi (OpenSSH)...** and enter the Pi SSH/sudo password in the OpenSSH window. Only the public `ca.crt` is copied; HomeCanvas restarts if needed.
4. **Turn on Dart widgets on the panel.** On the physical panel open Settings → Display → Dashboard and enable **Widgets written in Dart**.
5. **Add the widget.** Open the HomeCanvas editor from a PC or phone browser at `http://<PI_IP>:8090`, sign in with the code shown on the panel, and upload the single-file Custom widget [`exports/dms1e4_pc_stats_custom.dart`](exports/dms1e4_pc_stats_custom.dart) from **Custom widgets → Upload a widget**. Then add **Home lab → PC stats** to a test page, set **Address** to `https://<PC_IP>:<port>`, paste the **Token** if you generated one, and click **Save to panel**.
6. **Check the tile.** It shows CPU and GPU percentages and temperatures. Without PawnIO, CPU temperature shows `n/d` with the `cpu_temp_unavailable` note and no false alarm; the other readings keep working.

Once the repository is public, the same widget will also be installable from the HomeCanvas library under **Add-ons → Third-party libraries** as `dms1e4/PFMonitor` (tracked in #29). The repository is private today, so the Custom widget path above is the available one.

### Changing the tile size

Drag the tile's corner in the dashboard editor to resize it, and **it is recommended to change the tile's text size from the web dashboard**: tile editor → Widget panel → **Text size** → **Save to panel**. Always make these changes from the web dashboard, not by editing configuration files on the Pi.

The recommended size is **3×3** (minimum **2×2**); the layout adapts across the 12×8 grid. Wide or short tiles place CPU and GPU side by side; square or vertical tiles stack them. Details and options are in [`docs/install.md`](docs/install.md) sections 7.5–7.6.

## What you get

- **CPU and GPU at a glance:** usage and temperature for both, updated every 2 s by default (2, 3, 5 or 10 s selectable) while the tile is visible.
- **Local and private by design:** HTTPS only with standard TLS verification, a firewall rule limited to the exact panel IP on the Private network, no HTTP fallback, no port forwarding and no cloud. An optional token adds a second check.
- **Works with or without PawnIO:** CPU temperature is numeric when PawnIO is installed separately with explicit consent and verified hash/version/signature. Without it, the tile shows `n/d` and keeps showing the other metrics. The service stays on a non-administrator account, and HVCI and the driver blocklist remain untouched.
- **Readable in every tile shape:** adaptive layout from 2×2 to the full 12×8 grid; long names wrap or show a tooltip, and text scaling inside the tile is capped so values stay readable.
- **Honest states and recovery:** distinct messages for missing or invalid address, TLS, authentication, timeout/unreachable host, unsupported schema and invalid response. The last good reading stays visible, dimmed with its age, after an error; **Check connection** runs only when you tap it. Hidden tiles make no requests.
- **Guided setup and maintenance:** the Windows wizard reuses the verified installer scripts, keeps the token in memory only, and covers verification, token rotation, certificate renewal and rotation, restarting PawnIO/service and uninstall.

## Minimal prerequisites

- A Windows 10/11 x64 PC on a private network, with administrator rights (UAC) for the wizard.
- A Raspberry Pi running HomeCanvas 2.1.1+14 with SSH access and `sudo`, on the same private LAN; a screen and touch on the panel to enable **Widgets written in Dart** and read the editor sign-in code.
- Stable private IPv4 addresses for the PC and Pi (DHCP reservations recommended); no port forwarding.
- Optional: PawnIO 2.2.0 installed separately with consent and verified hash/version/signature for numeric CPU temperature.
- .NET SDK 10 is needed only to build from source; the private package includes the published host and wizard.

## Documentation

- [User guide](docs/install.md) — step-by-step installation, widget configuration, maintenance, troubleshooting and uninstall.
- [Private package](docs/package.md) — contents, checksum verification, installation and recovery.
- [API contract](docs/api.md) — schema 1 endpoints and error semantics.
- [Development notes](docs/development.md) — repository layout, implementation details, local checks and evidence links.
- [End-to-end validation](docs/fase-5-e2e-report.md) — real PC/Pi validation and documented limits.
- [Third-party notices](THIRD-PARTY-NOTICES.md) and [`licenses/`](licenses/) — third-party components and license texts.

## Project status and license

PFMonitor is a private preview at version `0.1.0`. The repository remains private; there is no public release and no HomeCanvas catalogue pull request yet. Publication and third-party library verification are tracked in #29, the GitHub release in #42, and known follow-ups in #43–#45 and #49.

The PFMonitor source code does not yet declare its own license; this will be chosen before publication. Third-party components and their license texts are listed in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md) and [`licenses/`](licenses/).
