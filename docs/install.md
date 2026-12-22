# User guide — installing and using the HomeCanvas “PC stats” widget

This guide walks you step by step from installation to use of the PFMonitor **PC stats** widget (`dms1e4_pc_stats`): the widget shows, on a HomeCanvas panel (Raspberry Pi), the CPU and GPU usage and temperature of a Windows PC on the same local network.

- **Reference versions:** HomeCanvas `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14), host `0.2.0` (file version `0.2.0.0`), wizard `PFMonitor.Setup.exe` `0.2.0` (file version `0.2.0.0`), tray indicator `PFMonitor.Tray.exe` `0.2.0` (file version `0.2.0.0`), widget `dms1e4_pc_stats` `0.5.2` in this release package (`0.5.1` in the official HomeCanvas catalogue after `vwillcox/HomeCanvas-Widgets#14` merged on 21/12/2026; upstream sync of `0.5.2` and the Italian translation #62 requires separate explicit approval), JSON schema `1`, GitHub release `v0.2.0` (`PFMonitor-0.2.0-windows-x64.zip` and `PFMonitor-0.2.0-SHA256SUMS.txt`, <https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0>; see [`docs/package.md`](package.md)).
- **Status:** multi-device user guide finalized in Phase 6 (#27), updated with the guided Windows wizard (#39), the end-to-end validation results (#26), the public repository / HomeCanvas third-party library verification (#29), the British English widget strings, certificate pinning and Windows provenance (#56, #57, #59), the self-signed host certificate model (#58), the RFC 1918-only address validation, one-client-per-tile and host keep-alive follow-ups (#60, #61), the simplified CPU temperature note and qualified issue references in widget comments (#66, #67), the public v0.1.0 release (#42; widget `0.5.1` approved and merged into the official HomeCanvas catalogue in `vwillcox/HomeCanvas-Widgets#14` on 21/12/2026), the explicit-consent guided PawnIO 2.2.0 download (#43), the background service status tray indicator (#44) and the wizard UI restyling (#45); release v0.2.0 packages all of them together with widget `0.5.2`. For the end user, the main path on the PC side is the `PFMonitor.Setup.exe` wizard from the verified release package (section 2), and the widget is available from the official HomeCanvas catalogue or the HomeCanvas third-party library `dms1e4/PFMonitor` (section 7.8); the manual commands in sections 3–6 and the Custom widget in section 7.4 remain the underlying reference, local test and troubleshooting fallback. The host generates a self-signed server certificate for the PC IP, shows its SHA-256 fingerprint with `install.ps1`/`-Verify`/the wizard and keeps it byte-for-byte until an explicit renewal or IP change; the widget trusts only the PC's leaf certificate, pinned by the **Certificate fingerprint (SHA-256)** option during the TLS handshake, and **no CA is installed on the Pi**. The PC side installer sets up a **Windows service** (`HomeCanvasPcStats`), a **firewall rule limited to the panel IP**, an optional non-administrator **notification-area indicator** (`PFMonitor.Tray.exe`, showing running/stopped/not-installed status and opening details, Windows Services or the maintenance wizard), and optionally uses the third-party **PawnIO kernel driver** for CPU temperature (separate installation, explicit consent, hash/version/signature verified; without it CPU temperature shows `n/a` with the simple `CPU temperature unavailable` note, while `cpu_temp_unavailable` remains the API issue code). The wizard path and the guide were verified on the real target PC and Pi on 20–21/12/2026 (evidence in [`docs/fase-5-wizard-report.md`](fase-5-wizard-report.md), [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md) and [`docs/fase-6-publication-report.md`](fase-6-publication-report.md); package in [`docs/package.md`](package.md) and [`docs/fase-6-package-report.md`](fase-6-package-report.md); host certificate pinning model in [`docs/fase-6-host-cert-pinning-report.md`](fase-6-host-cert-pinning-report.md); tray indicator in [`docs/fase-6-pr44-tray-report.md`](fase-6-pr44-tray-report.md); wizard UI restyling (#45) in [`docs/fase-6-pr45-wizard-restyle-report.md`](fase-6-pr45-wizard-restyle-report.md) with sanitized screenshots in [`docs/assets/wizard-45/`](assets/wizard-45/)). This English version of the guide was produced in #28.
- **Scope:** private local network. The service uses no cloud, keeps no history and exposes no control commands; it only offers `GET /v1/health` and `GET /v1/stats` over HTTPS.

> **Note on secrets:** tokens, private keys, private certificates and SSH passwords must never be written into screenshots, logs, chats, issues or repositories. In the commands below, the placeholders `<...>` must be replaced with your own values; `<TOKEN_GENERATO>` is not a real token.

## 1. Device roles and how they are connected

| Device | Role | What it must have |
|---|---|---|
| **Windows PC** | Host: `HomeCanvasPcStats` service that reads CPU/GPU and responds over HTTPS on port `8765`, plus the non-administrator notification-area indicator `PFMonitor.Tray.exe` for its status. | Windows 10/11 x64, PowerShell, administrator privileges (UAC) for the wizard/`install.ps1`/`-Verify`/`uninstall.ps1`, stable connection to the private LAN. The main path is the `PFMonitor.Setup.exe` wizard; .NET SDK 10 is needed only if you build the host, wizard or tray from source. |
| **Raspberry Pi** | HomeCanvas panel and editor server; it stores the widget configuration (including the pinned PC certificate fingerprint). | HomeCanvas 2.1.1+14 running, SSH access only for optional manual checks or legacy CA cleanup (not needed for the widget); `sudo` on the Pi only for the optional legacy CA cleanup. No CA needs to be installed for the current host. |
| **Panel screen/touch** | Physically needed to enable “Widgets written in Dart”, read the editor sign-in code and see the tile. No keyboard is needed on the Pi. | Working screen and touch; access to **Settings**. |
| **Browser on a PC or phone** | Opens the HomeCanvas editor, adds the third-party library `dms1e4/PFMonitor` (or uploads the Custom widget fallback) and configures the tile. | Modern browser connected to the same private network; for the fallback, access to the widget file (on the PC or transferred to the phone). |
| **Router / private network** | DHCP reservations for PC and Pi; no port forwarding. | Private IPv4 network (`10/8`, `172.16/12` or `192.168/16`), PC and Pi on the same LAN with no client isolation. |

Path diagram:

```text
Browser (PC or phone) --http://<IP_PI>:8090--> Raspberry Pi running HomeCanvas
Raspberry Pi (HomeCanvas) --pinned HTTPS /v1/stats /v1/health--> Windows PC (port 8765)
Windows PC --SSH (optional: legacy CA cleanup only)--> Raspberry Pi
```

Widget traffic goes from the panel to the PC. The PC presents a self-signed server certificate for the PC IP; the widget checks its SHA-256 fingerprint during the TLS handshake and rejects any other certificate before sending a request or token. No CA is installed on the Pi. The PC firewall rule accepts **only** the exact IP of the Pi, on the **Private** profile, TCP/`8765`, for the service program only. There is no HTTP fallback, no opening to the subnet and no port forwarding.

### 1.1 Placeholders used in the guide

Replace the values with those of your own network. The examples in parentheses are the ones used in the real verification on 19/12/2026.

| Placeholder | Meaning | Example |
|---|---|---|
| `<IP_PC>` | Stable private IPv4 address of the Windows PC | `192.168.1.213` |
| `<IP_PI>` | Stable private IPv4 address of the Raspberry Pi | `192.168.1.221` |
| `<UTENTE_PI>` | SSH user of the Raspberry Pi | `pi` (or `semos` in the test environment) |
| `<UTENTE_WINDOWS>` | User of the Windows PC | your own username |
| `<PORTA>` | HTTPS port of the host; default `8765` | `8765` |
| `<TOKEN_GENERATO>` | Token shown only once by `install.ps1 -GenerateToken` or by the wizard (masked field with copy button) | do not write it to files or evidence |
| `C:\PFMonitor` | Folder of the repository or package on the PC | adjust if different |
| `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` | Guided Windows wizard published from the package/`host\build-wizard.ps1` | path in the package |
| `host\artifacts\publish\tray-win-x64\PFMonitor.Tray.exe` | Notification-area status indicator published from the package/`host\build-tray.ps1` (#44) | path in the package; installed to `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` |

## 2. Recommended path: guided Windows wizard (`PFMonitor.Setup.exe`)

For the end user, the main path on the **PC side** is the Windows wizard `PFMonitor.Setup.exe` (issue #39, updated in #58, #43 and #45). It is a small program with UAC elevation that reuses the same already-verified scripts from the package (`host\install.ps1`, `host\Installer*.ps1`, `host\InstallerVerify.ps1`, `host\uninstall.ps1`) without duplicating or relaxing the security rules. Its restyled interface (#45) uses an eight-step progress strip (**Prerequisiti → Configurazione → PawnIO → Installazione → Impronta → HomeCanvas → Passi → Manutenzione**), a local service-status pill in the header (`Servizio: In esecuzione / Fermo / Non installato / Stato non disponibile`, no network request), card-based pages with a **Cosa devi fare ora — Obbligatorio / Scelta richiesta / Azione richiesta / Opzionale** action banner and colour-coded importance badges (required red, choice amber, action/accent blue, recommended blue, optional grey), collapsible **Dettagli tecnici e log sanificato** sections, app-modal confirmation dialogs where **Annulla** is the default button (Enter/Esc cancel, destructive actions use a red confirmation button), visible keyboard focus, a custom page scrollbar that avoids blank gaps when scrolling or resizing, and a layout tested at 100–200% DPI including half-screen widths (~960 px). Security and limits are summarized prominently in the [README](../README.md#security-and-limits) and section 12 instead of a card inside the wizard. It does not include PawnIO in the package and does not download anything without explicit consent: the optional guided download of the official PawnIO 2.2.0 installer starts only after an explicit action and confirmation (default No/**Annulla**) from the pinned official URL, always verifies SHA-256, file version and Authenticode signature, and requires a separate explicit confirmation (default No/**Annulla**) before execution; the manual installer and **Continua senza PawnIO** ("Continue without PawnIO") remain available. It shows the self-signed server certificate's SHA-256 fingerprint with a copy button for the tile and explains why it is needed and how to paste it in three simple steps, plus how to remove a CA installed on the Pi by older versions. The HomeCanvas dashboard remains the tool for installing and configuring the widget. Sanitized screenshots with demo data are in [`docs/assets/wizard-45/`](assets/wizard-45/) and the implementation evidence is in [`docs/fase-6-pr45-wizard-restyle-report.md`](fase-6-pr45-wizard-restyle-report.md).

The manual commands in sections 3–6 remain the underlying reference, automation and troubleshooting fallback. The wizard does not change the repository visibility, does not open ports other than the one restricted to the exact IP of the Pi, does not use HTTP, does not disable TLS verification, does not elevate the service to `LocalSystem`/administrator and does not touch HVCI or the driver blocklist.

### 2.1 Start the wizard and check prerequisites

1. Download the release archive `PFMonitor-0.2.0-windows-x64.zip` and `PFMonitor-0.2.0-SHA256SUMS.txt` from <https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0> (or build host and wizard from a verified commit of the public repository as described in sections 3–4; see [`docs/package.md`](package.md)). Verify the archive SHA-256 against the release body and `PFMonitor-0.2.0-SHA256SUMS.txt`, extract the **whole** archive into a new folder such as `C:\PFMonitor` (the archive contains the package root `PFMonitor-0.2.0\`: the paths in this guide use `C:\PFMonitor` as the root of the extracted package — adjust them if you choose another folder) and verify the extracted folder (section 3.3). Keep the complete package structure (`host\`, `exports\`, `widgets\`, `tools\`, `docs\`, `licenses\`) because the wizard locates `host\install.ps1`, `host\Installer*.ps1`, `host\InstallerVerify.ps1`, `host\uninstall.ps1` and `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe` from the package root. Double-click `C:\PFMonitor\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` (or run `PFMonitor.Setup.exe --root C:\PFMonitor`): Windows asks for UAC elevation; the wizard verifies that it has administrator privileges.
2. On the **Benvenuto e prerequisiti** ("Welcome and prerequisites") page, the wizard checks:
   - the presence of `host\install.ps1`, `host\uninstall.ps1`, `host\InstallerCommon.ps1`, `host\InstallerCertificates.ps1`, `host\InstallerPawnio.ps1`, `host\InstallerVerify.ps1` and `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe`;
   - the version (`HomeCanvasPcStats --version`, expected `HomeCanvasPcStats 0.2.0`) and SHA-256 of the host executable, to be compared with `SHA256SUMS.txt`/`verify-package.ps1` in the package (the host is not Authenticode-signed by the project; trust remains in the provenance of the package/source and in the verified checksum);
   - the presence of the PawnIO device `ROOT\PAWNIO\0000` (informational only: it installs nothing);
   - the status of `install.json` and of the service if the host is already configured (including the saved `Certificate fingerprint (SHA-256)`, if any).
   OpenSSH is **not** required: the wizard has no CA/OpenSSH installation flow and the widget needs no CA on the Pi.
   The page shows the prerequisite checklist with status icons (pacchetto/script, published host and SHA-256, private network, PawnIO device, existing host configuration) and the raw output under the collapsible **Dettagli tecnici e log sanificato** section, with no side gaps when the window is resized; the header service pill shows the local state of `HomeCanvasPcStats` if installed. Security and limits details are highlighted in the [README](../README.md#security-and-limits) and section 12.
   If a mandatory file is missing, the **Avanti** ("Next") button stays disabled and the message indicates the action (use the complete package or run `host\build.ps1`). **Rileggi prerequisiti, rete e stato host** ("Re-read prerequisites, network and host status") refreshes the page.
3. The **Configurazione** ("Configuration") page (section 2.2) detects the active private IPv4 addresses and the network profile. The PC profile must be **Private**: if it is `Public`, the wizard shows an actionable message with the command to run (`Set-NetConnectionProfile -InterfaceIndex <INDICE> -NetworkCategory Private`, see section 3.1) and does not allow you to proceed until the network is private. The wizard does not change the network profile or the router and does not configure port forwarding.

### 2.2 Network, IP and SSH user configuration

Fill in the fields on the **Configurazione** ("Configuration") page (the same rules as `install.ps1` are applied before every step):

| Field | What to enter | Messages/actions |
|---|---|---|
| **IP del pannello (Raspberry Pi)** ("Panel IP (Raspberry Pi)") | Exact private IPv4 address of the Pi (e.g. `192.168.1.221`). It is the only IP authorized by the PC firewall: keep it stable with a DHCP reservation. | Mandatory, only `10/8`, `172.16/12` or `192.168/16`, with no port/path; it must be different from the PC IP. |
| **IP del PC (ascolto)** ("PC IP (listen)") | One of the detected active private IPs, chosen from the list (or typed). If the PC has multiple active private IPs, the wizard asks you to choose the one on the Pi's network. | If it is not an active private IP: actionable message; if the adapter is not up or the profile is not `Private`: error with guidance to fix it. |
| **Utente SSH del Pi** ("Pi SSH user") | Stored in `install.json` for the optional manual cleanup command of a legacy CA on the Pi (default `pi`, or `semos` if used on your Pi). Not needed by the widget. | Only letters, digits, dot, hyphen or underscore. |
| **Porta HTTPS** ("HTTPS port") | Default `8765` (1–65535). Use it in the widget's `Address` option too. | If the port is already in use by another program, the wizard reports it: close that program or choose another port. |
| **Genera un nuovo token** ("Generate a new token") | Default when `token.json` does not exist: generates a random token shown only once, masked, with a copy button. Deselect to keep an existing token on reinstallations/upgrades. | If the token already exists it is kept and not printed again; to rotate it use Manutenzione → Ruota token ("Maintenance → Rotate token") (section 2.7). |

The **Cosa devi fare ora — Obbligatorio** ("What to do now — Required") banner is at the top of the page and visible immediately on entry. Below it, the tinted **Reti private rilevate sul PC** ("Private networks detected on the PC") card prominently lists the detected active private addresses and profiles and shows a visual check row: green **Rete e porta verificate** ("Network and port verified") when the Private profile, active private IP and free port are confirmed, or red **Configurazione da correggere** ("Configuration to fix") with actionable bullets when non-private network, multiple/undetected IPs, port in use or invalid fields occur; the field to correct is highlighted with a red border. **Ricontrolla rete e porta** ("Recheck network and port") re-reads the PC status and updates the check row with a confirmation in the footer. **Avanti** ("Next") is enabled only with a valid configuration and a passed preflight.

### 2.3 PawnIO choice (explicit download or manual installer, no bundled artifact)

The **Scelta PawnIO** ("PawnIO choice") page presents two clear, understandable and reversible choices as selectable cards: only the selected card expands its details, the selected border is highlighted, and the choice remains reversible before installation; the header action banner marks it as **Scelta richiesta** ("Choice required"):

1. **Installa PawnIO (per la temperatura CPU).** ("Install PawnIO (for CPU temperature).") Brief, non-alarming explanation: PawnIO is an open-source, digitally signed third-party driver used by LibreHardwareMonitor to read CPU sensors; it is not malware, but it is a third-party driver that requires explicit consent, administrator privileges and artifact verification. The official references are shown:
   - official PawnIO source repository: <https://github.com/namazso/PawnIO>
   - official PawnIO releases repository (the download link on <https://pawnio.eu> points to its releases): <https://github.com/namazso/PawnIO.Setup>
   - fixed official URL used by the guided download for version 2.2.0: <https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe> (no `latest` URL; a different version requires new verification/approval)
   - LibreHardwareMonitor wiki — PawnIO: <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO>
   - data verified in Phase 0: PawnIO **2.2.0**, SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version `2.2.0.0`, Authenticode signature `namazso.eu` (evidence in `docs/fase-0-report.md` and `docs/fase-3-pawnio-acl-report.md`; a version other than 2.2.0 requires new verification/approval).

   The official installer `PawnIO_setup.exe` can be obtained in two equivalent ways:

   - **Guided download (only after explicit consent):** press **Scarica installer ufficiale 2.2.0...** ("Download official installer 2.2.0..."). A confirmation dialog (app-modal, **Annulla** ("Cancel") as the default button, Enter/Esc cancel, equivalent to No) shows the fixed official URL and temporary destination `%TEMP%\PFMonitor-Setup\PawnIO_setup-2.2.0.exe`, states that the download starts only after that confirmation and that the file will not be executed automatically. Only after explicit confirmation with **Scarica installer** ("Download installer") does the wizard download over HTTPS with standard TLS verification (no bypass), following redirects only to GitHub HTTPS hosts, verifying the expected size and SHA-256 while streaming, then verifying file version and Authenticode signature (`namazso.eu`). Network/TLS/HTTP/size/hash/version/signature errors are shown with the action to take (retry or use the manual fallback) and the downloaded file is deleted and never executed. The temporary file is deleted when the wizard closes (or after successful installation); it is never included in the package or repository.
   - **Manual installer (fallback or alternative):** download the official installer `PawnIO_setup.exe` **yourself** from the official source (for example the fixed URL above), select it with **Sfoglia...** ("Browse...") and press **Verifica artefatto** ("Verify artifact").

   In both paths the wizard computes the file's SHA-256 hash and version and reads the Authenticode signature: if hash, version or signature/signer do not match, the file **is not executed** and the page shows the reasons with the action to take. Only if verification succeeds is **Installa PawnIO (con conferma)...** ("Install PawnIO (with confirmation)...") enabled: a confirmation dialog shows file, hash, version and signer in a separate details block and asks for explicit confirmation with **Installa PawnIO** while **Annulla** remains the default button (Enter/Esc cancel, equivalent to No) before running the official installer. After installation, the ACL of the `ROOT\PAWNIO\0000` device is applied by `install.ps1` in the next step (full access only to SYSTEM, Administrators and `NT SERVICE\HomeCanvasPcStats`; no ACE for interactive users/`Users`/`Everyone`/`Authenticated Users`/`INTERACTIVE`); the wizard does not modify HVCI or the driver blocklist.

2. **Continua senza PawnIO.** ("Continue without PawnIO.") The widget works normally for CPU %, GPU % and GPU temperature; CPU temperature will remain `n/a` with the simple note `CPU temperature unavailable` (API code `cpu_temp_unavailable`) until PawnIO is installed. This choice is not a blocking error: you can change it later from the Maintenance page or by installing PawnIO separately (section 3.4) and rerunning installation/verification.

If the PawnIO device is already present, the **Continua senza PawnIO** ("Continue without PawnIO") card shows a prominent green **Device PawnIO già rilevato su questo PC** ("PawnIO device already detected on this PC") notice and the device status card is highlighted in green: choosing **Continua senza PawnIO** installs nothing and `install.ps1` will still apply/verify the ACL restricted to the service account. **Avanti** ("Next") is enabled by choosing **Continua senza PawnIO** ("Continue without PawnIO") or after completing the PawnIO installation from the wizard (verification and confirmation included). If after installing the ACL `cpu.temp` remains unavailable, use **Manutenzione → Riavvia device PawnIO e servizio** ("Maintenance → Restart PawnIO device and service") (section 2.7) or restart the PC.

### 2.4 Host installation/upgrade, token and verification

On the **Installa o aggiorna host Windows** ("Install or update Windows host") page:

1. Check the structured summary rows **Operazione** (`install.ps1` parameters), **Token** (new token or existing token kept), **PawnIO** choice and **Verifica automatica** (service, firewall limited to the exact Pi IP, PawnIO ACL, self-signed certificate with SHA-256 fingerprint and `GET /v1/health` with TLS pinning), laid out to stay readable when the window is snapped to half screen, and press **Installa / aggiorna host** ("Install / update host"); confirm the dialog (default **Annulla** ("Cancel"), Enter/Esc cancel). The wizard runs `host\install.ps1` with the wizard's already-elevated administrator privileges: Windows service `HomeCanvasPcStats` with the non-administrator virtual account `NT SERVICE\HomeCanvasPcStats`, firewall rule `HomeCanvasPcStats HTTPS` (TCP/port/program/Private profile/exact IP of the Pi), a **self-signed server certificate** with SAN `IP:<IP_PC>` (RSA 2048, EKU `serverAuth`, `CA:FALSE`, `digitalSignature`/`keyEncipherment`; no local CA), removal of any legacy CA files, token if requested, PawnIO ACL if the device is present, the non-administrator tray indicator `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` with automatic start at sign-in for all users (HKLM `Run` value `PFMonitor.Tray`), and automatic post-installation verification (`GET /v1/health` over HTTPS with a TLS callback pinned to the certificate SHA-256 and SAN). The tray indicator starts at the next sign-in or can be launched manually as a standard user; see section 2.9.
2. The output is shown in the collapsible **Dettagli tecnici e log sanificato** ("Technical details and sanitized log") section (closed by default, opened automatically when an operation fails; the token is never shown there) and the **Verifica post-installazione (leggibile)** ("Post-installation verification (human-readable)") box reports the `[OK]`, `[WARN]`, `[FAIL]`/`ERRORE:` lines and the outcome. A `[WARN]` for the missing PawnIO device is normal if you chose not to install it and does not fail the verification. If there is an error (non-private network, multiple IPs, port in use, service not started, invalid certificates, rejected token, unreachable host, etc.) the wizard shows the actionable messages produced by the scripts: fix the problem and try again. **Esegui verifica (-Verify)** ("Run verification (-Verify)") repeats only the verification without changing the configuration.
3. **Address widget** ("Widget Address"): the wizard shows `https://<IP_PC>:<PORTA>` with **Copia Address** ("Copy Address") (without `/v1/stats`: the widget adds the path).
4. **Certificate fingerprint (SHA-256)**: the PC certificate's SHA-256 fingerprint shown by the installer/wizard (PFMonitor repository <https://github.com/dms1e4/PFMonitor>) is also pasted into the tile's **Certificate fingerprint (SHA-256)** option (section 7.6). The tile trusts only the PC certificate matching this fingerprint, checked during the TLS handshake; it does not rely on the Pi's system trust store.
5. **Token**: if a new token was generated, the wizard extracts it from the output in memory and shows it **only** in the masked field with **Copia token** ("Copy token"). The value does not appear in the sanitized log, in the summary, in files or in messages; once the wizard is closed it can no longer be retrieved (use Manutenzione → Ruota token ("Maintenance → Rotate token")). If no token was generated (existing token kept or no-token choice), the field stays empty: use the existing token or rotate it. Do not put the token in screenshots, chats, files or repositories; HomeCanvas stores it in plaintext in its own configuration.
6. If the host was already installed, `install.json` pre-fills the configuration; a reinstallation/upgrade without a token keeps the existing self-signed certificate byte-for-byte (while valid and with the same IP/SAN) and the existing token (idempotent), and removes legacy CA files. If you change a configuration field after a successful installation, you must run **Installa / aggiorna host** ("Install / update host") (or the verification) again before proceeding.

### 2.5 Certificate fingerprint, legacy CA cleanup and opening HomeCanvas

The **Impronta SHA-256 del certificato server del PC** ("PC server certificate SHA-256 fingerprint") page replaces the old public CA page. It is designed for non-experts to make clear **what to do, why and how**, and **no CA installation on the Pi is involved**:

- the **Perché serve** ("Why it is needed") card explains in plain words that the widget accepts only the PC certificate matching this fingerprint (TLS pinning), so the panel connects only to your PC and not to an unknown computer on the same network; the fingerprint is public, not a password, and nothing must be installed on the Raspberry Pi;
- the **La tua impronta (SHA-256)** card shows **Certificate fingerprint (SHA-256)** in lowercase hexadecimal (64 characters), read from `install.json` or from the latest `install.ps1`/`-Verify` output, with **Copia impronta** ("Copy fingerprint") and **Aggiorna** ("Refresh"), plus the certificate expiry (default 397 days, or manual renewal note for an external certificate); the same fingerprint is also shown on the final HomeCanvas page;
- the **Cosa devi fare (3 passi)** ("What to do (3 steps)") card gives the exact actions with the real editor address and widget Address: (1) copy the fingerprint; (2) open the editor address `http://<IP_PI>:8090` from a browser on the same private network (or **Apri HomeCanvas** ("Open HomeCanvas")) and enter the temporary code shown on the panel; (3) in the Dashboard choose the **PC stats** tile and open the Widget panel, confirm `Address = https://<IP_PC>:<PORTA>`, paste the fingerprint into **Certificate fingerprint (SHA-256)**, paste the **Token** if the host requires it, and click **Save to panel**. The widget accepts only the PC certificate with this SHA-256 during the TLS handshake, so no CA is needed on the Raspberry Pi. When the certificate is regenerated (explicit **Rinnova certificato server** or changed PC IP/SAN), the page shows the **new fingerprint** and warns to copy it again into the tile; the certificate is otherwise kept byte-for-byte, with no automatic renewal near expiry;
- the collapsible **Pulizia di una vecchia CA sul Raspberry Pi (facoltativa)** ("Legacy CA cleanup on the Raspberry Pi (optional)") section is closed by default and includes the legacy CA cleanup instructions for installs created before #58 (the public CA installed on the Pi is no longer needed):

  ```powershell
  ssh <UTENTE_PI>@<IP_PI> "sudo rm -f /usr/local/share/ca-certificates/pfmonitor-host-ca.crt && sudo update-ca-certificates --fresh && rm -f /tmp/pfmonitor-ca.crt /tmp/install-panel-ca.sh"
  ```

  Then restart HomeCanvas (**Settings → System → Restart** on the panel or `systemctl --user restart homecanvas.service` from SSH). On the PC the installer also removes obsolete `ca.crt` and `ca.key` files from `C:\ProgramData\HomeCanvasPcStats`; an existing CA-signed `server.crt`/`server.key` that is still valid can be kept and pinned, or replaced with a self-signed certificate with **Rinnova certificato server** (which changes the fingerprint to copy into the tile). See also section 6 and section 11.3.
- With an external server certificate (`externalCertificate=true` in `install.json`) the fingerprint and renewal instructions are still shown; the certificate is provided and renewed manually. `tools\install-panel-ca.sh`, `scp`/`ssh` transfer and OpenSSH utilities are no longer part of the wizard.

### 2.6 Final verification, HomeCanvas steps and widget configuration

The **Verifica finale e configurazione HomeCanvas** ("Final verification and HomeCanvas configuration") page starts with the action banner and groups **Address**, **Token** (masked, with **Copia token** ("Copy token")) and **Certificate fingerprint (SHA-256)** (with **Copia impronta**) in the **Dati per il widget** card; the **Verifica finale** ("Final verification") card holds **Esegui verifica (-Verify)** ("Run verification (-Verify)"), **Apri HomeCanvas** ("Open HomeCanvas") and the last outcome. The primary button **Passi HomeCanvas** ("HomeCanvas steps") opens the dedicated **Passi HomeCanvas e riepilogo** ("HomeCanvas steps and summary") page, which presents the steps as a clickable checklist with a live counter (**Passi completati: N di 7 (solo in questa sessione)**; ticks stay only in the wizard session and do not modify HomeCanvas). Importance is distinguished by colour, bold and italic: **Obbligatorio** ("Required") in red bold for enabling Dart widgets on the panel, opening/signing in to HomeCanvas and adding the tile with its data; **Consigliato** ("Recommended") in blue bold for installing the widget and checking the values; **Opzionale** ("Optional") in grey italic for the legacy CA cleanup and saving a summary copy. Its collapsible **Riepilogo senza token** ("Summary without token") section is closed by default and contains the complete sanitized summary with **Copia riepilogo (senza token)** ("Copy summary (without token)") and **Apri HomeCanvas**, and the primary button becomes **Manutenzione** ("Maintenance"). The steps for HomeCanvas (the exact label in `app-ref` is **Widgets written in Dart**; if the panel uses another language it may appear translated):

1. On the **physical panel**, tap Settings (gear) → Display → Dashboard and enable **Widgets written in Dart** (section 7.1). The editor cannot enable it.
2. Open `http://<IP_PI>:8090` from the browser of a PC or phone on the same network (button **Apri HomeCanvas** ("Open HomeCanvas")) and sign in with the temporary code shown on the panel (section 7.2).
3. Install the widget from the HomeCanvas third-party library: **Add-ons → Third-party libraries → dms1e4/PFMonitor → Add library → Download** on **PC stats** (section 7.8). As an alternative/local fallback, use **Custom widgets → Upload a widget** and upload `exports\dms1e4_pc_stats_custom.dart` (section 7.4).
4. In the Dashboard add a test page, choose **Home lab → PC stats** (section 7.5) and in the Widget panel set **Address** = `https://<IP_PC>:<PORTA>`, **Certificate fingerprint (SHA-256)** (the fingerprint shown by the installer/wizard), **Token** (if the host requires it; paste the one shown by the wizard), then **Save to panel** (section 7.6).
5. Check on the panel that CPU %, GPU % and GPU temperature are shown; CPU temperature is numeric with PawnIO/ACL active or `n/a` with the simple note `CPU temperature unavailable` without PawnIO, with no false alarm (section 7.7).

### 2.7 Maintenance from the wizard

The **Manutenzione** ("Maintenance") page is available after installation (it requires `install.json` and a configured host) and reuses the existing commands. It can also be opened directly with `PFMonitor.Setup.exe --root <package folder> --maintenance` (used by the tray indicator menu); its summary card shows service state and whether `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` is installed. Actions are grouped in the **Azioni di manutenzione** card, the current token and operation outcome in the **Token corrente** card, and uninstall in the red **Zona pericolosa** ("Danger zone") card; the status banner and collapsible sanitized log show feedback. Confirmations are app-modal dialogs with **Annulla** as the default button (Enter/Esc cancel) and a red confirmation button for destructive actions; `-RemoveData` still requires a second explicit confirmation:

| Action | What it runs / effect |
|---|---|
| **Verifica (-Verify)** ("Verify (-Verify)") | `host\install.ps1 -Verify -PanelIp ... -ListenAddress ... -Port ...`; checks service, firewall, PawnIO ACL (`[OK]`/`[WARN]`/`[FAIL]`), self-signed server certificate validity, absence of legacy CA files, prints `Certificate fingerprint (SHA-256): ...` and checks `/v1/health` over HTTPS with TLS pinning to the certificate SHA-256/SAN; no token is printed. |
| **Ruota token (--rotate-token)** ("Rotate token (--rotate-token)") | `HomeCanvasPcStats.exe --rotate-token` (confirmation): generates a new random token, immediately invalidates the previous one without restart and shows it only masked with a copy button; update the tile's **Token** option right away. If the token is not configured, the message says to use `install.ps1 -GenerateToken` or to reinstall with **Genera un nuovo token** ("Generate a new token"). |
| **Rinnova certificato server** ("Renew server certificate") | `install.ps1 ... -RenewCertificate` (confirmation): regenerates the self-signed certificate and key; shows the **new SHA-256 fingerprint** and warns that it must be updated in the tile's **Certificate fingerprint (SHA-256)** option. Token unchanged; final verification included. No action on the Pi and no CA. |
| **Riavvia device PawnIO e servizio** ("Restart PawnIO device and service") | `pnputil /restart-device "ROOT\PAWNIO\0000"` and `Restart-Service HomeCanvasPcStats`; needed if after the ACL the tile still shows CPU temperature `n/a` with the `CPU temperature unavailable` note (`cpu_temp_unavailable` in the API/tooltip); alternatively restart the PC. If `pnputil` reports that the device is waiting for a system restart from a previous operation, the wizard does not restart the service and instructs you to restart the PC. If the device is not detected, the wizard reports it. |
| **Disinstalla host (uninstall.ps1)** ("Uninstall host (uninstall.ps1)") | `host\uninstall.ps1` (confirmation): removes the service and only the `HomeCanvasPcStats HTTPS` firewall rule, restores the default security descriptor of the PawnIO device (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`) and **does not uninstall PawnIO**. The `-RemoveData` checkbox requires a second explicit, irreversible confirmation: it also deletes `C:\ProgramData\HomeCanvasPcStats` (server certificate, private key, configuration and token hash). After removal, follow section 11.3 to remove any legacy CA previously installed on the Pi and section 11.1 for the widget. |

### 2.8 If something goes wrong in the wizard

| Symptom | Action |
|---|---|
| Missing mandatory files / host exe absent | Use the complete 0.2.0 package or publish the host and wizard from the public repository with `host\build.ps1` and `host\build-wizard.ps1` (section 4); verify the package hash (section 3.3). |
| Network not private | Set the profile to `Private` (section 3.1) or run the `Set-NetConnectionProfile` command shown; then **Ricontrolla rete e porta** ("Recheck network and port"). |
| Multiple private IPs / IP not detected | Select in the list the PC IP on the same network as the Pi; if the IP does not appear, check adapter/network or enter the correct IP. |
| Port in use | Close the program using the port or choose another port (and use it in the widget's **Address**). |
| Installation or verification failed | Read `[FAIL]`/`ERRORE:` ("ERROR:") in the readable verification box and in the collapsible **Dettagli tecnici e log sanificato** section (opened automatically on error): the `install.ps1`/`-Verify` messages indicate the command or action (service, firewall, certificates, PawnIO ACL, token/401, port, network). |
| TLS/pin error on the panel (`The PC's certificate doesn't match the fingerprint in this tile's settings...`) | The **Certificate fingerprint (SHA-256)** option is missing/invalid or does not match the PC certificate presented by the host (certificate regenerated/renewed, changed PC IP/SAN, different PC, wrong address/port, or an impostor). | Copy the current PC certificate SHA-256 fingerprint from the installer/wizard (<https://github.com/dms1e4/PFMonitor>), enter it in the tile settings (64 hex characters; colons and spaces are allowed) and **Save to panel**. Check that **Address** is `https://<IP_PC>:<PORTA>`. No CA installation is needed for the widget. |
| PawnIO verification or guided download failed (hash/version/signature/signer/network/TLS) | Do not execute the file: the downloaded file is deleted and never executed. For a hash/version/signature failure, retry the guided download or download the official PawnIO 2.2.0 installer manually from the official source and repeat the verification; other versions require new verification/approval. For network/TLS/HTTP failures, check connection, DNS, proxy/firewall and system date/time (the wizard never disables TLS verification), retry, or download manually from the official source and use **Sfoglia...** / **Verifica artefatto**; **Continua senza PawnIO** remains available. |
| `cpu.temp` remains unavailable (`n/a` on the tile) after PawnIO | Use Manutenzione → **Riavvia device PawnIO e servizio** ("Maintenance → Restart PawnIO device and service") or restart the PC; check that `-Verify` shows `[OK] ACL device PawnIO...` ("OK: PawnIO device ACL...") (not `[FAIL]`). If `pnputil` reports the device is waiting for a system restart, restart the PC. Without PawnIO, `n/a` is the expected behavior. |
| Need to know whether the service is running in the background | The notification-area indicator `PFMonitor.Tray.exe` shows green (running), red (stopped) or grey (not installed): see section 2.9. Even without the icon use Windows Services, `Get-Service HomeCanvasPcStats` or the wizard Manutenzione → Verifica (-Verify). |
| Token lost or configuration changed | Use Manutenzione → **Ruota token** ("Maintenance → Rotate token") and update the tile right away; after changing configuration fields, run **Installa / aggiorna host** ("Install / update host") again. |
| Certificate expiring or replaced | The certificate is kept until it expires or is explicitly renewed; there is no automatic renewal near expiry. Use **Rinnova certificato server** ("Renew server certificate") (`-RenewCertificate`), then copy the new SHA-256 fingerprint into the tile and **Save to panel**. No CA or Pi action is needed. |
| Old public CA still installed on the Pi | Older PFMonitor versions installed `pfmonitor-host-ca.crt` in the Pi trust store; the current widget and host do not need it. | Remove it with the cleanup procedure in section 2.5/6/11.3 (`sudo rm -f /usr/local/share/ca-certificates/pfmonitor-host-ca.crt && sudo update-ca-certificates --fresh`, remove `/tmp/pfmonitor-ca.crt` and `/tmp/install-panel-ca.sh`, restart HomeCanvas). |

For details of the underlying commands, extended troubleshooting and manual uninstallation, refer to sections 3–13.

### 2.9 Background service status and tray indicator

The `HomeCanvasPcStats` service runs in the background as a Windows service. In the v0.2.0 package (#44), `install.ps1` and the wizard also install the separate notification-area indicator `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` (no administrator privileges, manifest `asInvoker`) and register its automatic start at sign-in for all users in the HKLM `Run` key (`PFMonitor.Tray`). The indicator is **separate from the service**: it does not run inside `NT SERVICE\HomeCanvasPcStats`, does not modify service, PawnIO ACL, firewall or TLS and does not use the network. The wizard header also shows a local service-status pill (`Servizio: In esecuzione / Fermo / Non installato / Stato non disponibile`), refreshed from the PC with no network request and no secret. It starts at the next sign-in, or you can launch `PFMonitor.Tray.exe` manually as a standard user (for example from `C:\Program Files\PFMonitor\`); when upgrading, the installer stops and replaces the old indicator if it was running, and the new one starts at the next sign-in.

The icon and its tooltip/menu clearly distinguish the real service state:

| Icon | State | Tooltip/menu | Action |
|---|---|---|---|
| Green circle with white check | **In esecuzione** ("Running") | `HomeCanvasPcStats: in esecuzione` | Service installed and running. |
| Red circle with white stop square | **Fermo** ("Stopped") | `HomeCanvasPcStats: fermo` | Service installed but stopped: the panel shows a timeout/unreachable-host error. Open the maintenance wizard → `Verifica (-Verify)` or Windows Services. |
| Grey circle with white dash | **Non installato** ("Not installed") | `HomeCanvasPcStats: non installato` | Service not installed on this PC: install it with the wizard from the verified package. |
| Amber clock / grey exclamation | Transition or unavailable | `HomeCanvasPcStats: avvio in corso`, `arresto in corso`, `in pausa`, `stato non disponibile` | Wait and refresh, or check Services/Event Log. |

Right-click the icon for the menu: current status, **Dettagli stato...** ("Status details..."), **Apri wizard di manutenzione...** ("Open maintenance wizard..."), **Apri Servizi Windows** ("Open Windows Services"), **Aggiorna stato** ("Refresh status") and **Esci dall'indicatore** ("Exit the indicator", which closes only the icon and leaves the service untouched). Double-click opens the details window. **Apri wizard di manutenzione...** starts `PFMonitor.Setup.exe --root <package folder> --maintenance` with UAC and opens the **Manutenzione** page directly; it uses the package path stored when the indicator was installed, so if you move the package folder re-run the installer from the new folder to update it. The status is refreshed every 5 seconds; the indicator reads only the Windows service state (SCM query with read-only access; if the service's restricted security descriptor denies a standard user the query, it falls back to the service installation registry key and the session-0 service process) and shows no token, private key, certificate path or other secret. Closing the indicator or choosing **Esci dall'indicatore** does not stop the service.

To verify the service state **even without the icon** (or if the indicator was closed or removed):

- **Windows Services:** `Win+R` → `services.msc` → entry `HomeCanvasPcStats` with status **In esecuzione** ("Running") (account `NT SERVICE\HomeCanvasPcStats`). The service has a restricted security descriptor: use an administrator account if the console shows access denied.
- **PowerShell:** `Get-Service HomeCanvasPcStats` (or `sc.exe query HomeCanvasPcStats`) in an **administrator PowerShell**; in a non-elevated shell the restricted service descriptor may return access denied / no entry.
- **Wizard:** **Manutenzione → Verifica (-Verify)** ("Maintenance → Verify (-Verify)") page (also reachable directly with `PFMonitor.Setup.exe --maintenance`) or the final verification, which check service, firewall, ACL, self-signed certificate, fingerprint and `/v1/health` with TLS pinning.

The widget on the panel shows a timeout/unreachable-host error if the service is stopped or the PC is off. The tray indicator is included in the v0.2.0 package (#44, evidence in [`docs/fase-6-pr44-tray-report.md`](fase-6-pr44-tray-report.md)).

## 3. Prepare network, package and prerequisites

### 3.1 Private network and stable addresses (DHCP reservation)

1. On the router, on the same private network as the PC and Pi, create two **DHCP reservations**: one for the PC MAC (e.g. `<IP_PC>`) and one for the Pi MAC (e.g. `<IP_PI>`). Do not use public addresses, VPNs or guest networks with client isolation.
2. Do not configure port forwarding from the router to the PC or to port `8090` of the Pi.
3. On the PC, in PowerShell, check the network and the IPv4 address:

   ```powershell
   Get-NetConnectionProfile | Format-Table Name,InterfaceAlias,NetworkCategory
   Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -ne '127.0.0.1' } | Format-Table InterfaceAlias,IPAddress,PrefixLength
   ```

   The PC network profile must be **`Private`**. If it is `Public`, open it in Windows settings (`Impostazioni → Rete e Internet → ... → Profilo di rete → Privata`, i.e. Settings → Network & Internet → ... → Network profile → Private) or, from an administrator PowerShell, use the interface index shown by the previous command:

   ```powershell
   Set-NetConnectionProfile -InterfaceIndex <INDICE> -NetworkCategory Private
   ```

   If the PC has multiple active private IPv4 addresses, `install.ps1` requires `-ListenAddress <IP_PC>`; in any case it is recommended to always specify it.
4. The Pi address can be found on the router (DHCP reservation) or on the panel: **Impostazioni (ingranaggio) → Display → Dashboard → “Arrange it in a browser”** ("Settings (gear) → Display → Dashboard → “Arrange it in a browser”") shows the editor address (e.g. `http://192.168.1.221:8090`).
5. From the PC, verify SSH access to the Pi (on first connection confirm the server fingerprint and type the password; exit with `exit`):

   ```powershell
   ssh <UTENTE_PI>@<IP_PI>
   ```

   On the PC, `ssh` and `scp` are needed only if you perform the optional legacy CA cleanup or manual checks (OpenSSH Client, included in Windows 10/11 or enabled among the Windows optional features). They are not needed for the standard widget/host installation.

### 3.2 Software prerequisites

- **Windows PC:** PowerShell 5.1 or later; administrator privileges for the wizard, `install.ps1`, `-Verify` and `uninstall.ps1`. Building the host or wizard from source requires **.NET SDK 10** (`dotnet --version` must report `10.x`); if the package already contains `HomeCanvasPcStats.exe` and `PFMonitor.Setup.exe`, it is not needed.
- **Raspberry Pi:** working HomeCanvas 2.1.1+14; SSH user with `sudo` only if you remove a legacy CA installed by older versions or perform optional manual checks; `openssl` can be used to inspect the presented certificate fingerprint.
- **Browser:** PC or phone on the same private network, able to open `http://<IP_PI>:8090` (and, for the Custom widget fallback, select the file `dms1e4_pc_stats_custom.dart`).
- **Package/repository files:** if you use the release archive `PFMonitor-0.2.0-windows-x64.zip`, it must be verified (section 3.3) and extracted into `C:\PFMonitor` (same structure as the repository: root `PFMonitor-0.2.0\`); alternatively use a checkout of the public repository and build host/wizard with sections 4. At least the following must exist:
  - `VERSION`, `SHA256SUMS.txt`, `README.md`, `LICENSE`, `THIRD-PARTY-NOTICES.md`, `assets\readme\hero.svg` and `licenses\`;
  - `host\install.ps1`, `host\build.ps1`, `host\build-wizard.ps1`, `host\uninstall.ps1` and the other files in `host\`;
  - `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe`, `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` and `host\artifacts\publish\tray-win-x64\PFMonitor.Tray.exe` (the tray executable is included in the v0.2.0 package);
  - `host\artifacts\packages\HomeCanvasPcStats-0.2.0-win-x64.zip` (self-contained host ZIP, contains `HomeCanvasPcStats.exe`);
  - `tools\verify-package.ps1`, `tools\build_package.py`, `tools\build_release.ps1` (no CA installation script is included);
  - `exports\dms1e4_pc_stats_custom.dart`, `widgets\dms1e4_pc_stats\` (`addon.json` `0.5.2`, sources, tests and `screenshot.png`) and `docs\` (including `install.md`, `api.md`, `package.md`, `development.md` and the referenced reports).
  The package **does not contain** PawnIO (`PawnIO_setup.exe` or other PawnIO binaries), tokens, private keys or certificates: if these files are present, the package is altered or wrong and must be rejected.

### 3.3 Verify package provenance, version and checksum

The package is published in the [v0.2.0 GitHub release](https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0) of the public `dms1e4/PFMonitor` repository under the [MIT License](../LICENSE); there are no automatic updates. Download the complete archive `PFMonitor-0.2.0-windows-x64.zip` and the separate `PFMonitor-0.2.0-SHA256SUMS.txt` asset, or build host and wizard from the public repository (section 4). **There is no automatic update:** host, wizard and service do not download updates; every new version (including fixes and .NET runtime security patches) must be supplied as a new verified release/package or built from a verified commit, checked with the new SHA-256 and installed with the wizard or the manual commands. The **checksum detects corruption or tampering** compared with the expected value, but **does not replace trust in provenance**: the hash is only meaningful if the reference value comes from a trustworthy and separate source (the release page/asset or verified commit); host and wizard are not Authenticode-signed by the project. Details and the complete procedure are in [`docs/package.md`](package.md).

1. From <https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0> download `PFMonitor-0.2.0-windows-x64.zip` and `PFMonitor-0.2.0-SHA256SUMS.txt`. Compute the archive fingerprint and compare it exactly with the first line of the checksum asset and with the fingerprint reported in the release body (64 hexadecimal characters; upper/lower case is ignored). For v0.2.0 the verified archive SHA-256 is `d42aac061bd99f196285d0d65440b14f98afa7c4a8e9aebe3929ddf9e8cc5cf0` (evidence in [`docs/fase-6-release-0.2.0-report.md`](fase-6-release-0.2.0-report.md)):

   ```powershell
   Get-FileHash -Algorithm SHA256 .\PFMonitor-0.2.0-windows-x64.zip
   Get-Content .\PFMonitor-0.2.0-SHA256SUMS.txt
   ```

   The first line of `PFMonitor-0.2.0-SHA256SUMS.txt` has the form `<sha256>  PFMonitor-0.2.0-windows-x64.zip`; the other lines list the host executable, the wizard executable and `exports\dms1e4_pc_stats_custom.dart` with paths under `PFMonitor-0.2.0/`. Alternatively, with Git Bash/Linux in the folder containing the archive, the checksum file and the extracted `PFMonitor-0.2.0/` folder: `sha256sum -c PFMonitor-0.2.0-SHA256SUMS.txt`. If there is any difference, **do not extract and do not install**: download the package again from the release or rebuild it from a verified commit/tag.

2. Extract the archive into a new, clean folder (for example `C:\PFMonitor`, where extraction creates `C:\PFMonitor\PFMonitor-0.2.0`), then verify the entire contents with the package script (it does not require administrator privileges and changes nothing):

   ```powershell
   cd C:\PFMonitor\PFMonitor-0.2.0
   powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
   ```

   The script checks `VERSION` (`0.2.0`), all fingerprints in `SHA256SUMS.txt` (including the absence of missing or added files), the presence of host, wizard, tray indicator, host ZIP, scripts, widget `0.5.2` (manifest, sources, tests, screenshot and export markers), README, LICENSE, guides, assets and licenses, the absence of PawnIO/secrets/forbidden files and legacy CA scripts, `HomeCanvasPcStats.exe --version` (`HomeCanvasPcStats 0.2.0`), the wizard and tray indicator file versions (`0.2.0.0`) and the match between `HomeCanvasPcStats.exe` and the executable inside the self-contained ZIP. It prints the version and SHA-256 of host, wizard, tray indicator, host ZIP and Custom widget export and ends with `OK: pacchetto PFMonitor 0.2.0 verificato.` ("OK: PFMonitor 0.2.0 package verified."). Alternatively `python3 tools\build_package.py --verify .` verifies the folder or the archive with the same criteria and, when the separate `PFMonitor-0.2.0-SHA256SUMS.txt` is next to the archive, verifies that file too. If there is an error, do not proceed.

3. To check version and hashes of the executables by hand (comparing them with the output of `verify-package.ps1` and with `SHA256SUMS.txt`/`PFMonitor-0.2.0-SHA256SUMS.txt`):

   ```powershell
   .\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe --version
   [System.Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path .\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe)).FileVersion
   Get-FileHash -Algorithm SHA256 .\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe
   Get-FileHash -Algorithm SHA256 .\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe
   Get-FileHash -Algorithm SHA256 .\host\artifacts\packages\HomeCanvasPcStats-0.2.0-win-x64.zip
   Get-FileHash -Algorithm SHA256 .\exports\dms1e4_pc_stats_custom.dart
   ```

   The expected `--version` output is `HomeCanvasPcStats 0.2.0`; the wizard file version is `0.2.0.0`; the hashes must match `SHA256SUMS.txt`, `PFMonitor-0.2.0-SHA256SUMS.txt` and the output of `verify-package.ps1`. The self-contained host ZIP contains a single file `HomeCanvasPcStats.exe` with the same hash as the executable in `host\artifacts\publish\win-x64\`.

### 3.4 PawnIO: separate installation, consent and CPU temperature

CPU temperature requires the third-party driver **PawnIO**. `host\install.ps1` **does not download or install PawnIO** and does not disable HVCI or the driver blocklist; the package does not include PawnIO. The recommended path for choosing is the wizard (section 2.3), which can optionally perform the guided download of the official installer 2.2.0 only after explicit user action and consent from the pinned official URL `https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe` (no `latest` URL); after download and in the manual path it always verifies SHA-256, file version and Authenticode signature and requires a separate explicit confirmation (default No) before execution. This section remains the manual/fallback reference. Without PawnIO the service works normally and the widget shows:

- CPU %, GPU %, GPU temperature working;
- CPU temperature `n/a` with the simple note `CPU temperature unavailable`; the tile tooltip keeps the technical detail (`cpu_temp_unavailable`, PawnIO/ACL and `install.ps1 -Verify`).

The choice to install PawnIO is up to the user and requires **explicit consent**. The version verified in Phase 0 is **PawnIO 2.2.0** (`PawnIO_setup.exe`), with these reference data:

- SHA-256: `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`
- file version: `2.2.0.0`
- valid Authenticode signature, signer `namazso.eu` (`CN=namazso.eu, O=namazso`), authority `GLOBALTRUST 2015 CODESIGNING 1`.

Procedure if you intend to install PawnIO:

1. Obtain `PawnIO_setup.exe` **only from the official source** of the PawnIO project; do not use third-party copies. The official fixed URL for the verified version is <https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe> (releases repository linked from <https://pawnio.eu>; source repository <https://github.com/namazso/PawnIO>); the wizard can perform the same download with explicit consent (section 2.3). Change into the folder containing the file and verify:

   ```powershell
   Get-FileHash -Algorithm SHA256 .\PawnIO_setup.exe
   (Get-Item .\PawnIO_setup.exe).VersionInfo | Format-List FileVersion,ProductVersion
   Get-AuthenticodeSignature .\PawnIO_setup.exe | Format-List Status,StatusMessage,SignerCertificate
   ```

   Expect the hash shown above, `FileVersion : 2.2.0.0`, `Status : Valid` and the signer `namazso.eu`. If hash, version or signature do not match, **stop and do not run the file**.
2. After verifying the artifact, run `PawnIO_setup.exe` (double-click and UAC confirmation) and complete the installation only with your own consent.
3. Run `install.ps1` as administrator (section 5.1, without `-GenerateToken` if the token already exists): it idempotently applies the ACL of the `ROOT\PAWNIO\0000` device restricted to SYSTEM, Administrators and the service's virtual account only (`NT SERVICE\HomeCanvasPcStats`). Wait for `ACL device PawnIO aggiornata...` ("PawnIO device ACL updated...") and `[OK] ACL device PawnIO ristretta...` ("OK: PawnIO device ACL restricted...") in `-Verify`.
4. If CPU temperature remains `n/a` (host `cpu.temp: null`, `cpu_temp_unavailable`) after the ACL, restart the device and the service from an administrator PowerShell:

   ```powershell
   pnputil /restart-device "ROOT\PAWNIO\0000"
   Restart-Service HomeCanvasPcStats
   ```

   Alternatively restart the PC. Then verify that the widget shows a numeric value for the CPU.

If you do not want to install PawnIO, skip this section and continue: the tile shows CPU temperature `n/a` (`cpu.temp: null`, `cpu_temp_unavailable`) as the expected behavior, and does not block the other metrics. Do not manually broaden the device ACL and do not elevate the service to `LocalSystem` or administrator.

## 4. Prepare the host executable on the Windows PC

If the package already contains `C:\PFMonitor\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe`, verify it with the checksum (section 3.3) and go to section 5 (or start the wizard, section 2).

If you start from source (requires .NET SDK 10), in PowerShell in the repository folder:

```powershell
cd C:\PFMonitor
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\build.ps1
```

Expected output:

```text
Pubblicazione completata: C:\PFMonitor\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe
```

> English translation: "Publishing completed: C:\PFMonitor\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe".

In the `host\artifacts\publish\win-x64\` folder a single self-contained `HomeCanvasPcStats.exe` file is produced. Verify its version and SHA-256 fingerprint (section 3.3) before installing it.

To also publish the guided Windows wizard and the notification-area indicator (self-contained single-file `win-x64`):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\build-wizard.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\build-tray.ps1
```

Expected tray output:

```text
Pubblicazione indicatore tray completata: C:\PFMonitor\host\artifacts\publish\tray-win-x64\PFMonitor.Tray.exe
Versione file indicatore tray: 0.2.0.0; SHA-256: <impronta>
```

> English translation: "Tray indicator publishing completed: ... / Tray indicator file version: 0.2.0.0; SHA-256: <fingerprint>". The tray executable is also self-contained and does not include PawnIO or secrets.

Expected output:

```text
Pubblicazione wizard completata: C:\PFMonitor\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe
Versione file wizard: 0.2.0.0; SHA-256: <impronta>
```

> English translation: "Wizard publishing completed: C:\PFMonitor\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe" / "Wizard file version: 0.2.0.0; SHA-256: <impronta>" (`<impronta>` means `<fingerprint>`).

The wizard embeds neither PawnIO nor secrets; when using the package, also verify the hash of `PFMonitor.Setup.exe` supplied by the package/CI. If the package already contains `PFMonitor.Setup.exe`, you do not need to build it.

To prepare the complete 0.2.0 release package (sources, host, wizard, tray indicator, self-contained host ZIP, `VERSION`, `SHA256SUMS.txt`, release checksum asset, notices/licenses and documentation) from a clean checkout after publishing host, wizard and tray indicator, either run the documented full release script (requires a HomeCanvas checkout at the pinned `app-ref` or `-AppDir`):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build_release.ps1
```

or, after running the documented builds and checks, run the packager directly:

```powershell
python3 tools\build_package.py --out dist
```

The commands create `dist\PFMonitor-0.2.0-windows-x64.zip` and the separate release checksum asset `dist\PFMonitor-0.2.0-SHA256SUMS.txt`, automatically verify the extracted package and its SHA-256 checksums, and print the version and SHA-256 of host, wizard, tray indicator, host ZIP, Custom widget export and archive. `dist\` and `host\artifacts\` must not be committed. The old private package name is no longer produced and must not be published. More details in [`docs/package.md`](package.md).

## 5. Install the host on the Windows PC

**Manual path (fallback, automation and troubleshooting).** For the end user the main path is the wizard (section 2); the commands below remain the underlying reference and fallback.

Open **PowerShell as administrator**, change into `C:\PFMonitor` and use the commands below. The default port is `8765`; if it is in use, you can choose another port with `-Port <PORTA>` both in `install.ps1` and in `-Verify`, remembering to use the same number in the widget's `Address` option.

### 5.1 First installation (token recommended as additional defense)

```powershell
cd C:\PFMonitor
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -GenerateToken
```

Parameters:

- `-PanelIp <IP_PI>`: exact IP of the panel authorized by the firewall (mandatory).
- `-ListenAddress <IP_PC>`: private IP of the PC on which the service listens and which is included in the server certificate (SAN `IP:<IP_PC>`). If the PC has only one active private IP it can be omitted, but it is recommended to specify it.
- `-PanelUser <UTENTE_PI>`: SSH user of the Pi stored in `install.json` and used only in the optional manual legacy CA cleanup command printed/explained by the guide (default `pi`); not needed by the widget.
- `-GenerateToken`: generates a random token shown **only once** and required on `/v1/health` and `/v1/stats`. It is a recommended additional defense; without this parameter the API does not require a token and the widget's `Token` option stays empty. If the token already exists, omit `-GenerateToken` to keep it.

Expected output (values and dates depend on the network; the token must not be copied here):

```text
Generato certificato server self-signed con SAN IP:<IP_PC>.
Certificate fingerprint (SHA-256): <IMPRONTA_SHA256_64_HEX>
Scadenza certificato server: <data futura> UTC.
La nuova impronta SHA-256 e' cambiata: aggiornare l'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas e salvare.
Indicatore tray installato: C:\Program Files\PFMonitor\PFMonitor.Tray.exe (avvio automatico al logon per tutti gli utenti; nessun privilegio di amministratore richiesto dall'indicatore).
L'indicatore tray si attiva al prossimo accesso oppure avviando PFMonitor.Tray.exe manualmente da un account utente standard (senza privilegi di amministratore).
Nuovo token generato: viene mostrato una sola volta, conservarlo ora.
Token: <TOKEN_GENERATO>
ACL device PawnIO aggiornata: accesso completo solo a SYSTEM, Administrators e NT SERVICE\HomeCanvasPcStats; riavviare il PC se cpu.temp resta n/d.
[OK] Servizio Windows 'HomeCanvasPcStats' in esecuzione con account NT SERVICE\HomeCanvasPcStats.
[OK] Regola firewall 'HomeCanvasPcStats HTTPS' ristretta a TCP/8765, profilo Private, <IP_PC>, IP pannello <IP_PI>.
[OK] ACL device PawnIO ristretta a SYSTEM, Administrators e account del servizio S-1-5-80-....
[OK] Certificato server valido per <IP_PC>; impronta SHA-256 <IMPRONTA_SHA256_64_HEX>.
Certificate fingerprint (SHA-256): <IMPRONTA_SHA256_64_HEX>
[OK] GET /v1/health su https://<IP_PC>:8765 con verifica TLS e pinning del certificato: HTTP 200, token accettato, versione 0.2.0.
Verifica post-installazione completata: OK.
Riepilogo installazione HomeCanvasPcStats:
  URL widget (HTTPS): https://<IP_PC>:8765/v1/stats
  Verifica salute: https://<IP_PC>:8765/v1/health
  Pannello autorizzato dal firewall: <IP_PI> (profilo Private, solo TCP/8765)
  Certificate fingerprint (SHA-256): <IMPRONTA_SHA256_64_HEX>
  Copiare l'impronta nell'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas (Address https://<IP_PC>:8765).
  Scadenza certificato server: <data futura> UTC
  Certificato server: self-signed per <IP_PC>; conservato fino a -RenewCertificate o cambio IP del PC.
  Certificato server nuovo o rigenerato: l'impronta SHA-256 e' cambiata; aggiornare l'opzione Certificate fingerprint (SHA-256) nel tile e salvare.
  ...
  IP del pannello: mantenere <IP_PI> stabile con una prenotazione DHCP, perche' la regola firewall e' limitata a questo IP.
  ...
  Rinnovo esplicito certificato server (nuova impronta SHA-256 da aggiornare nel tile): powershell -NoProfile -ExecutionPolicy Bypass -File "...\host\install.ps1" -PanelIp <IP_PI> -ListenAddress <IP_PC> -Port 8765 -PanelUser <UTENTE_PI> -RenewCertificate
  Verifica post-installazione: powershell -NoProfile -ExecutionPolicy Bypass -File "...\host\install.ps1" -Verify -PanelIp <IP_PI>
Installazione completata.
```

> English translation of the output above: "Self-signed server certificate with SAN IP:<IP_PC> generated. / Certificate fingerprint (SHA-256): <IMPRONTA_SHA256_64_HEX> / Server certificate expiry: <data futura> UTC. / The new SHA-256 fingerprint changed: update the Certificate fingerprint (SHA-256) option in the HomeCanvas tile and save. / Tray indicator installed: C:\Program Files\PFMonitor\PFMonitor.Tray.exe (automatic start at sign-in for all users; no administrator privileges required by the indicator). / The tray indicator starts at the next sign-in or by launching PFMonitor.Tray.exe manually from a standard user account (without administrator privileges). / New token generated: it is shown only once, save it now. / Token: <TOKEN_GENERATO> / PawnIO device ACL updated: full access only to SYSTEM, Administrators and NT SERVICE\HomeCanvasPcStats; restart the PC if cpu.temp remains n/d. / [OK] Windows service 'HomeCanvasPcStats' running under account NT SERVICE\HomeCanvasPcStats. / [OK] Firewall rule 'HomeCanvasPcStats HTTPS' restricted to TCP/8765, Private profile, <IP_PC>, panel IP <IP_PI>. / [OK] PawnIO device ACL restricted to SYSTEM, Administrators and service account S-1-5-80-.... / [OK] Server certificate valid for <IP_PC>; SHA-256 fingerprint <IMPRONTA_SHA256_64_HEX>. / Certificate fingerprint (SHA-256): <IMPRONTA_SHA256_64_HEX> / [OK] GET /v1/health at https://<IP_PC>:8765 with TLS and certificate pinning verification: HTTP 200, token accepted, version 0.2.0. / Post-installation verification completed: OK. / HomeCanvasPcStats installation summary: ... / Installation completed."

Special cases to recognize in the output:

- **PawnIO absent or ACL not yet applied:** instead of the `ACL device PawnIO aggiornata` ("PawnIO device ACL updated") line, the output shows `ATTENZIONE: device PawnIO non rilevato (ROOT\PAWNIO\0000): cpu.temp restera' n/d finche' PawnIO non viene installato separatamente con consenso esplicito e install.ps1 non viene rieseguito per applicare l'ACL.` ("WARNING: PawnIO device not detected (ROOT\PAWNIO\0000): cpu.temp will remain n/d until PawnIO is installed separately with explicit consent and install.ps1 is run again to apply the ACL.") and in verification `[WARN] Device PawnIO non rilevato...` ("WARN: PawnIO device not detected..."). This is normal if you do not install PawnIO; `cpu.temp` remains `n/d`. If PawnIO has just been installed, follow section 3.4.
- **Certificate fingerprint:** copy `<IMPRONTA_SHA256_64_HEX>` (64 lowercase hexadecimal characters; uppercase, colons and spaces are accepted by the widget) into the tile option **Certificate fingerprint (SHA-256)** and **Save to panel** (section 7.6). It is printed by `install.ps1`, `-Verify` and the wizard (fingerprint page with **Copia impronta**, final page and summary). The certificate is kept byte-for-byte while valid; there is no automatic renewal near expiry, so the fingerprint stays stable across reinstallations/updates. If you regenerate it with `-RenewCertificate` or change the PC IP, the fingerprint changes and **must be updated in the tile**; the installer prints an explicit warning and the new fingerprint.
- **Token:** save `<TOKEN_GENERATO>` in a password manager until it is pasted into the widget (section 7.6). It does not appear in the summary or in log files; on the PC only the salted hash remains in `C:\ProgramData\HomeCanvasPcStats\token.json`.
- **Files and paths:** `C:\ProgramData\HomeCanvasPcStats\` contains `server.crt` (public self-signed certificate), `server.key` (private key with restricted ACL readable by the service/Administrators/SYSTEM), `config.json`, `install.json` (including `certificateFingerprint` and `serverExpiresUtc`), optional `token.json` and `bundle/`. **No CA is generated:** legacy `ca.crt`/`ca.key` files are removed by `install.ps1` (the output reports `Rimossi file CA obsoleti dalla cartella dati: ...` if found). `server.key` must never be copied to the Pi, into screenshots or into the repository; only the public fingerprint is pasted into the tile, no file transfer to the Pi is needed.
- **Non-private network or multiple IPs:** if the script reports that the network is not `Private`, fix section 3.1; if it cannot determine the PC IP, specify `-ListenAddress <IP_PC>`.
- **Error:** the script terminates with an error and a non-zero exit code; read the `[FAIL]`/`ERRORE` ("FAIL"/"ERROR") message and fix it before proceeding. `-RotateCa` and `-ExportCaTo` have been removed and return a clear error explaining that the local CA no longer exists.

### 5.2 Reinstallation, upgrade or ACL application after PawnIO

Run the same command **without** `-GenerateToken`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI>
```

Expected output: `Certificato server esistente conservato byte per byte (motivo: certificato server esistente valido).` ("Existing server certificate kept byte for byte (reason: existing server certificate valid)."), the same `Certificate fingerprint (SHA-256): ...` as the first installation, no `Token:` line, `ACL device PawnIO aggiornata...` ("PawnIO device ACL updated...") or `gia' configurata` ("already configured"), verification `HTTP 401 atteso senza token, autenticazione Bearer attiva (token non disponibile in questa verifica).` ("Expected HTTP 401 without token, Bearer authentication active (token not available in this verification).") if the token is required, or `HTTP 200` if it is not, and `Verifica post-installazione completata: OK.` ("Post-installation verification completed: OK."). If legacy CA files were present, the output also shows `Rimossi file CA obsoleti dalla cartella dati: ...` ("Obsolete CA files removed from the data folder: ...").

Do not use `-GenerateToken` on a routine reinstallation: it replaces the existing token, immediately invalidates the previous one and forces you to update the widget (section 9.3). The server certificate is not automatically renewed near expiry; it is regenerated only if missing/invalid, if the PC IP/SAN changes or with `-RenewCertificate` (which changes the fingerprint to update in the tile).

### 5.3 Replacing the server certificate explicitly (optional)

To regenerate the self-signed certificate and key (for example before expiry or if you suspect the key was exposed), run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -RenewCertificate
```

The command prints the **new** `Certificate fingerprint (SHA-256)` and warns to update the tile's **Certificate fingerprint (SHA-256)** option and **Save to panel**; until then the widget rejects the new certificate. No action is needed on the Pi and no CA is generated. The legacy options `-RotateCa` and `-ExportCaTo` are no longer supported: the script stops with a clear error explaining that the local CA was removed.

## 6. Verify from the PC/Pi and clean up a legacy CA

**No CA installation is needed for the current host and widget.** The PC presents a self-signed server certificate for its IP and the widget pins its SHA-256 fingerprint during the TLS handshake. `install.ps1 -Verify` validates the certificate without a CA and checks `/v1/health` with a TLS callback pinned to the certificate SHA-256 and SAN. The following steps verify the host and, only if an older version had installed one, remove the legacy public CA from the Pi.

### 6.1 Verification

1. From the PC, in an administrator PowerShell:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -Verify -PanelIp <IP_PI>
   ```

   Expected output with `[OK]` for service, firewall, PawnIO ACL (or `[WARN]` if the device is not installed), `[OK] Certificato server valido per <IP_PC>; impronta SHA-256 <impronta>.`, the line `Certificate fingerprint (SHA-256): <impronta>` ready to copy, and `/v1/health` with TLS pinning, followed by:

   ```text
   Verifica post-installazione completata: OK.
   ```

   > English translation: "Post-installation verification completed: OK."

   With an active token the expected health line is `HTTP 401 atteso senza token, autenticazione Bearer attiva (token non disponibile in questa verifica).` ("Expected HTTP 401 without token, Bearer authentication active (token not available in this verification)."); without token it is `HTTP 200, versione 0.2.0.` ("HTTP 200, version 0.2.0."). On error, `-Verify` exits with code 1 and prints `[FAIL]` lines with the command to run (for example if obsolete `ca.crt`/`ca.key` files are still present, rerun `install.ps1` to remove them).

2. From the Pi via SSH, verify that the certificate presented by the host has the expected SHA-256 fingerprint (no HTTP request and no token are sent):

   ```powershell
   ssh <UTENTE_PI>@<IP_PI> "echo | openssl s_client -connect <IP_PC>:8765 2>/dev/null | openssl x509 -noout -fingerprint -sha256"
   ```

   The output is `sha256 Fingerprint=<AA:BB:...>`; ignore uppercase and separators and compare it with the `Certificate fingerprint (SHA-256)` printed by `install.ps1`/the wizard. A different value means a different certificate (for example after `-RenewCertificate` or a changed PC IP: copy the new fingerprint into the tile) or an unexpected host. A timeout or connection error indicates service/network/firewall issues. Do not use TLS verification bypasses.

### 6.2 Removing a legacy public CA from the Raspberry Pi (only if installed by older versions)

Older PFMonitor versions (before #58) could install a public CA certificate in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` through `tools/install-panel-ca.sh`. The current host and widget do **not** need it: the widget pins the PC certificate fingerprint and the host verification uses pinning. If you previously installed that CA, remove it and clean up temporary files from a PC with OpenSSH (the commands are also shown on the wizard fingerprint page and in section 11.3):

```powershell
ssh <UTENTE_PI>@<IP_PI> "sudo rm -f /usr/local/share/ca-certificates/pfmonitor-host-ca.crt && sudo update-ca-certificates --fresh"
ssh <UTENTE_PI>@<IP_PI> "rm -f /tmp/pfmonitor-ca.crt /tmp/install-panel-ca.sh"
ssh <UTENTE_PI>@<IP_PI> "XDG_RUNTIME_DIR=/run/user/$(id -u) systemctl --user restart homecanvas.service"
```

- If `sudo` asks for a password and there is no interactive terminal, use `ssh -t` for the first command.
- Alternatively restart HomeCanvas from **Settings → System → Restart** on the panel; the SSH command restarts the user `homecanvas.service` where available.
- On the PC, `install.ps1` removes obsolete `ca.crt`/`ca.key` files from `C:\ProgramData\HomeCanvasPcStats`; if an older installation exported a public CA file elsewhere (for example the Desktop), delete that copy too.
- An existing CA-signed `server.crt`/`server.key` that is still valid can be kept and pinned by the widget without any trust store. To replace it with a self-signed certificate, run `install.ps1 ... -RenewCertificate` (or wizard **Manutenzione → Rinnova certificato server**), copy the new `Certificate fingerprint (SHA-256)` into the tile and **Save to panel**.

## 7. Install and configure the widget in HomeCanvas

The interface labels are given as in the pinned `app-ref` (`9e3b440...`, HomeCanvas 2.1.1+14, English language); if the panel or browser uses another language they may appear translated. In the real verification with the Italian interface, the corresponding entries were for example **Impostazioni → Dashboard → Widget scritti in Dart** ("Settings → Dashboard → Widgets written in Dart"), **Componenti aggiuntivi** ("Add-ons"), **Librerie di terze parti** ("Third-party libraries"), **Aggiungi libreria** ("Add library"), **Scarica** ("Download"), **Widget personalizzati** ("Custom widgets"), **Carica un widget** ("Upload a widget"), **Salva sul pannello** ("Save to panel"), **Dimensione testo** ("Text size") and **Pagina 4** ("Page 4"); the widget option labels (`Address`, `Name`, `Refresh every`, `Token`) remain those of the widget.

### 7.1 Enable “Widgets written in Dart” on the panel (panel touch only)

This operation is done **physically on the panel**: the editor cannot enable it.

1. Tap the **Settings** icon (gear) on the panel.
2. Open the **Display** tab and scroll to the **Dashboard** section (HomeCanvas messages call it briefly “Settings → Dashboard”).
3. Enable the **Widgets written in Dart** toggle. The subtitle warns that it allows the editor to accept Dart widgets and compile them into the panel; leave it off when not needed.
4. In the same section, the **Arrange it in a browser** entry shows the editor address, for example `http://<IP_PI>:8090` (or the `.local` hostname). Note down the address and the Pi IP.

If the toggle is off, the **Custom widgets** page shows the red message `Widgets written in Dart are switched off. Switch them on at the panel: Settings → Dashboard → Widgets written in Dart.` and Dart add-ons from third-party libraries are not installed.

### 7.2 Sign in to the editor from the browser with the panel code

1. From the browser of a PC or phone on the same network, open `http://<IP_PI>:8090` (example: `http://192.168.1.221:8090`). If the panel exposes a hostname, `http://<nome-host>.local:8090` also works.
2. On first connection the **Sign in to the panel** prompt appears. Click **Show a code on the panel**.
3. On the panel a card appears with the title **For the dashboard editor, for two minutes** and the six-digit code **Sign-in code XXX XXX**. The code is valid for two minutes and you can get it wrong at most five times.
4. In the browser type the six digits in the **Then type the code it shows** field (the space is optional) and click **Sign in**.
5. If the code has expired or the attempts have run out, repeat **Show a code on the panel**; if the panel replies that it is too early, wait the indicated seconds and try again. The browser stays signed in for one year; in the **Signed in** sidebar you can use **Sign out** or **Sign out everywhere**.

For the rest of the procedure there is nothing to type on the panel: you use the browser.

### 7.3 Choose the path: official catalogue / third-party library (recommended) or single-file Custom widget

The widget `dms1e4_pc_stats` `0.5.1` was approved and merged into the **official HomeCanvas catalogue** in `vwillcox/HomeCanvas-Widgets#14` on 21/12/2026; release v0.2.0 ships `0.5.2` (same options and API contract) and it remains available from the public HomeCanvas third-party library `dms1e4/PFMonitor`, verified on the real Pi in #29; syncing `0.5.2` upstream requires separate explicit approval. The steps in section 7.8 describe the third-party library path verified in #29; if you use the official catalogue entry, add **PC stats** from there and configure the same tile options as in section 7.6.

| | **Third-party library** (recommended, verified in #29) | **Single-file Custom widget** (local/fallback) |
|---|---|---|
| File/source | public repository `dms1e4/PFMonitor`, index on the `catalogue` branch (`https://raw.githubusercontent.com/dms1e4/PFMonitor/catalogue/index.json`); also in the official HomeCanvas catalogue after PR `vwillcox/HomeCanvas-Widgets#14` (merged 21/12/2026) | `C:\PFMonitor\exports\dms1e4_pc_stats_custom.dart` |
| Where to install | editor → **Add-ons** → **Third-party libraries** → `dms1e4/PFMonitor` → **Add library** → **Download** on **PC stats** (or the official catalogue entry) | editor → **Custom widgets** → **Upload a widget** |
| Available now? | **Yes**: repository public since #29, index reachable without authentication, official catalogue PR merged 21/12/2026 | **Yes**, as an alternative/local test |
| Security label | HomeCanvas marks third-party library add-ons **Untested - from dms1e4/PFMonitor** and shows the risk warning; requires the **Widgets written in Dart** toggle on the panel | Dart code uploaded manually; requires the toggle on the panel |
| When it is tested | #29 on the real Raspberry Pi and PC (third-party library); official catalogue PR merged after review in #56–#61 | Phase 5–6 (#25/#26/#27) on the real Raspberry Pi |

Both paths lead to the same **PC stats** tile (type `dms1e4_pc_stats`, category **Home lab**). Do not keep both installed at the same time: if the Custom widget is already installed, remove it from the Custom widgets page (wait for the rebuild/restart) before downloading the add-on from the library; otherwise HomeCanvas reports `Downloaded, but not in the app: the panel already has a widget type that it brings.` and leaves the library add-on out of the build. Conversely, before switching to the Custom widget, remove the library add-on from **Add-ons** and wait for the rebuild/restart.

### 7.4 Upload the single-file Custom widget and wait for compilation

1. In the editor click **Custom widgets** (top bar under “Also here”) or open `http://<IP_PI>:8090/widgets` directly. The page shows **Custom widgets**, the **Installed** section and the **＋ Upload a widget** button.
2. Click **＋ Upload a widget** and select the file `exports\dms1e4_pc_stats_custom.dart` (on the PC: `C:\PFMonitor\exports\dms1e4_pc_stats_custom.dart`; if you use the phone, copy the file to the phone first). The file must keep its lowercase name with letters, digits and underscores (`dms1e4_pc_stats_custom.dart`), a single `.dart`, size below 256 KB (about 95 KB). Do not modify it.
3. The page shows the progress:
   - `Checking dms1e4_pc_stats_custom.dart…`
   - `Building dms1e4_pc_stats_custom.dart into the panel — this takes a few minutes…`
   - `Restarting the panel with dms1e4_pc_stats_custom.dart…`
   - if the panel does not respond for the restart: `The panel is restarting…`

   Wait without pressing Upload again: compilation takes a few minutes and the panel restarts.
4. Expected successful outcome:
   - message `dms1e4_pc_stats_custom.dart is built in and running. It is in the editor, under "Add a widget".`
   - in the **Installed** list `⚙️ dms1e4_pc_stats_custom.dart` appears with the description `Written in Dart, built into the panel`, buttons **Download** and **Remove**.
5. If compilation fails, the panel stays on the previous version and the page shows the error in red (`dms1e4_pc_stats_custom.dart was not installed. The panel is as it was. Fix what is below and upload it again.`). Check that you used the intact file from the package and, if needed, regenerate it on the PC with `python3 tools\export_custom_widget.py` and upload it again with the same name.

### 7.5 Add the tile on a test page

1. Go back to the **Dashboard** with `← Dashboard` (or `http://<IP_PI>:8090/`). If the editor was already open, reload the page if the new widget does not yet appear in the palette.
2. In the page-number bar above the preview click **+** (tooltip **Add a page**): a new empty page is created and selected, for example **Page 2**. This way existing pages are not modified.
3. In the **Add a widget** side panel open the **Home lab** group and click **🖥️ PC stats** (description: "CPU and GPU usage and temperatures of a Windows PC on a home network over HTTPS. Install from https://github.com/dms1e4/PFMonitor: Windows service HomeCanvasPcStats, firewall rule for the panel IP only, optional third-party kernel driver PawnIO for CPU temp (separate, explicit consent, verified hash/version/signature; without it CPU temp n/a, cpu_temp_unavailable). Fits 2x2 up; 3x3 recommended."). The tile is added to the test page in the first free position, default size 3×3 (minimum 2×2), and appears selected.
4. In the **Widget** panel the tile options appear. You do not need to resize it for the test; the recommended sizes and practical limits are described below.

   **Recommended sizes and responsive layout behavior (#46, verified on the 800×480 panel in #26):**

   The orientation (CPU and GPU side by side or stacked) is chosen by the **actual proportions of the tile** after padding and the panel's top bar, not just by the number of cells: on the 800×480 test panel with the top bar active, a 3×3 tile is wider than it is tall and therefore shows CPU and GPU side by side; on square or vertical cells (or with a taller tile such as 3×4/2×6) the metrics are stacked.

   | Size | Recommended use | Behavior |
   |---|---|---|
   | **3×3** (default) | Recommended choice on the main page | Compact header, readable percentages and temperatures; on the verified 800×480 panel CPU and GPU are side by side (stacked on square/vertical cells). The name may be ellipsized with a tooltip if there is not enough space |
   | **3×2** and **4×3** | Recommended alternatives on pages with multiple tiles | On 3×2 CPU and GPU are side by side; on 4×3 they remain side by side with more vertical space |
   | **6×2**, **4×2**, **12×2** (wide and short) | Horizontal titles/summaries | CPU and GPU side by side in two columns: percentages, temperatures and usage bars take advantage of the width (6×2 verified on the real panel, full title and no overflow) |
   | **2×4**, **2×6**, **2×8** (narrow and tall) | Narrow panel columns | Compact header and stacked metrics; the long name wraps or is truncated with a tooltip, without shrinking percentages and temperatures (2×6 verified on the real panel) |
   | **2×2** (minimum) | Limited space | Compact layout: percentages and temperatures remain readable; long names and notes may wrap or be truncated with a tooltip; error messages remain actionable |

   - **Changing size and readability:** besides resizing the tile by dragging its corner in the editor, **it is recommended to change the tile's text size from the Widget panel of the web dashboard** (`http://<IP_PI>:8090`), under **Text size**, and then click **Save to panel**. There is no need to and it is not recommended to edit the Pi configuration files by hand: adjustments should always be made from the web dashboard. In the pinned `app-ref` the available choices are `Tiny` (0.6), `Very small` (0.7), `Smaller` (0.8), `Small` (0.9), `Normal` (1.0, default), `Slightly larger` (1.1), `Large` (1.25), `Larger` (1.4), `Very large` (1.6), `Huge` (1.8), `Enormous` (2.0) and `Absurd` (2.5); the widget honors scaling up to 1.6 inside the tile and recalculates the layout, so for a panel viewed from a distance it is advisable to pair tile resizing with a larger **Text size** (for example `Large`/`Larger`) instead of only enlarging the tile.
   - **HomeCanvas maximum limits:** in the pinned `app-ref` (`9e3b440...`, HomeCanvas 2.1.1+14) `DashboardWidgetType` exposes only `defaultWidth`/`defaultHeight`/`minWidth`/`minHeight` (no `maxWidth`, `maxHeight` or aspect-ratio constraint) and the `DashboardGrid` grid is 12×8; the editor limits resizing to the grid and the widget minimums. The widget therefore declares `minWidth: 2`, `minHeight: 2`, default 3×3 and `fitsItself: true`; it is not possible to set maximum limits without modifying HomeCanvas. The adaptive layout covers all proportions reachable in the 12×8 grid, including 12×2 and 2×8, without breaking already configured tiles.
   - **Enlarged text:** with system/HomeCanvas text up to 2.0 the layout recalculates spacing and sizes; inside the tile the text scale is limited to 1.6 to preserve hierarchy and readability, with primary values (percentages/temperatures) not below 18 px and secondary text not below 10.5 px on the panel. The entire content is no longer indiscriminately shrunk with `FittedBox`: long names and messages use ellipses with tooltips when there is not enough space.

### 7.6 Configure the tile options

Fill in the options in the editor's **Widget** panel:

| Option (label in the editor) | Value | Notes |
|---|---|---|
| **Address** | `https://<IP_PC>:8765` (e.g. `https://192.168.1.213:8765`) | Mandatory. HTTPS only, RFC 1918 private IPv4 (`10/8`, `172.16/12` or `192.168/16`; loopback, link-local and public addresses are rejected) and explicit port; no path, query or credentials. Do not write `/v1/stats`: the widget adds it itself. The host is distributed in the PFMonitor repository <https://github.com/dms1e4/PFMonitor>; the installer sets up the `HomeCanvasPcStats` Windows service, a firewall rule for the panel IP only, and optionally the third-party PawnIO kernel driver for CPU temperature (separate, explicit consent, hash/version/signature verified; without it CPU temperature shows `n/a`). |
| **Name** | optional, e.g. `PC studio` | Label shown in place of the PC name reported by the host. Empty = PC name. |
| **Refresh every** | `2 s` (default), `3 s`, `5 s` or `10 s` | Polling frequency of `/v1/stats` while the tile is visible (default 2 s). No requests when the tile is hidden. |
| **Token** | paste `<TOKEN_GENERATO>` if the host requires the token, otherwise leave empty | Masked password field. From the PFMonitor installer (`install.ps1 -GenerateToken`) or wizard at <https://github.com/dms1e4/PFMonitor>. Paste the token only once; do not put it in screenshots, logs or repositories. HomeCanvas stores it in plaintext in its own configuration on the Pi. If the field already shows dots, leave it unchanged to keep it; typing replaces the value. |
| **Certificate fingerprint (SHA-256)** | paste the PC certificate SHA-256 fingerprint shown by `install.ps1` or the PFMonitor wizard (<https://github.com/dms1e4/PFMonitor>) | Mandatory. 64 hexadecimal characters; uppercase/lowercase, colons and spaces are accepted and normalized. The tile trusts only the PC's leaf certificate with this SHA-256 fingerprint, checked during the TLS handshake before any request or token is sent; there is no system trust store fallback. Without a valid fingerprint the tile shows a configuration message and makes no network requests. |

Other appearance options (Font, **Text size**, Only show it between, Page) are optional for the verification; to adjust the tile size, besides resizing, it is recommended to change **Text size** from the web dashboard (section 7.5).

Click **Save to panel** in the top bar: the **Unsaved changes** indicator must become **Saved**. Without this step the editor changes do not reach the panel.

### 7.7 Verify the tile works on the panel

1. On the panel, after saving, the **PC stats** tile shows the CPU and GPU values. Initially `First reading…` may appear, then the data with `Updated ...`; after an error the last valid data is kept and shown dimmed with its age (`Last data: ...`). The tile interface strings are British English and follow HomeCanvas's language packs.
2. Expected checks:
   - CPU % and GPU % vary consistently with PC activity;
   - GPU temperature is numeric if the sensor/driver is available;
   - CPU temperature is numeric if PawnIO is installed and the ACL is active; without PawnIO `n/a` appears with the simple note `CPU temperature unavailable` (long-press or hover for the tooltip with `cpu_temp_unavailable`, PawnIO/ACL and `install.ps1 -Verify`), with no false alarm;
   - no red error message.
3. If the tile shows an error despite having a valid address and fingerprint, tap **Check connection** on the tile: it runs a request to `GET /v1/health` with the same timeouts, pinned TLS and token and shows for example `Connection OK · host 0.2.0` (or the specific error). The check starts only on tap and does not change polling or cache.
4. If you want to delete the test page: select the page tab, click **Delete page N** and confirm, then **Save to panel**. The widget can also be removed with **Remove widget** in the **Widget** panel.
5. Any tile errors are described in section 10.

### 7.8 Path from the third-party library (recommended)

This path is verified on the real Raspberry Pi and PC (repository public since #29, index `https://raw.githubusercontent.com/dms1e4/PFMonitor/catalogue/index.json` reachable without authentication; evidence in [`docs/fase-6-publication-report.md`](fase-6-publication-report.md)). The official HomeCanvas catalogue PR `vwillcox/HomeCanvas-Widgets#14` was approved and merged on 21/12/2026 with widget `dms1e4_pc_stats` `0.5.1`; release v0.2.0 ships `0.5.2` through the single-file Custom widget and the third-party library path below (verified in #29 and updated in the repository catalogue). HomeCanvas reads the index and files from GitHub over HTTPS; no GitHub account or authentication is needed on the panel.

1. Make sure **Settings → Display → Dashboard → Widgets written in Dart** is enabled on the panel (section 7.1). The HomeCanvas Add-ons page reports it (`codeAllowed`); if the toggle is off, Dart add-ons from third-party libraries are not installed.
2. In the editor open **Add-ons** (top bar, or `http://<IP_PI>:8090/addons`).
3. Expand the **Third-party libraries** entry.
4. In the field with placeholder `owner/name on GitHub` type `dms1e4/PFMonitor`.
5. Tick the checkbox `I understand that this library is untested, and that what I install from it is at my own risk.` and click **Add library**. Wait for `Reading the library.`.
6. The library appears in the list with `1 add-on`; **PC stats** is shown among the add-ons with the label **Untested - from dms1e4/PFMonitor** (not verified by HomeCanvas).
7. Click **Download** on the **PC stats** add-on (add-ons from a third-party library are downloaded one at a time, not with the catalogue basket). The panel fetches and checks the files against the index SHA-256, rebuilds and restarts in a few minutes; the page shows the build steps (`Fetching and checking PC stats…`, `Building PC stats into the panel…`, `Restarting the panel with PC stats…`) and ends with `PC stats is built in and running. Find it in the editor, under "Add a widget".`. If **Widgets written in Dart** is off, the add-on is downloaded but not installed with the message `Code from another library: switch on "Widgets written in Dart" in Settings → Dashboard, on the panel, to allow it.`
8. Go back to the **Dashboard**: in the **Add a widget → Home lab** palette **🖥️ PC stats** appears, to be added and configured as in sections 7.5–7.7. If the Custom widget with the same type is still installed, remove it first from the **Custom widgets** page and wait for the rebuild to avoid the message `Downloaded, but not in the app: the panel already has a widget type that it brings.`
9. **Update and removal:** when the library index offers a newer version, the **PC stats** card shows **Update**; click it to fetch, rebuild and restart with the new version. **Remove** on the card removes the add-on and rebuilds the panel without it (tiles of that type keep their settings and show as unknown until the add-on is installed again). **Stop reading** next to `dms1e4/PFMonitor` only stops reading the library; remove the installed add-on separately if you no longer want it. Library add-ons whose id, widget type or theme already exist in the official catalogue are hidden by HomeCanvas, so the official catalogue keeps precedence; `PC stats` (`dms1e4_pc_stats`) has no collision with the official catalogue (verified in #29).

## 8. Success checklist

- [ ] Private network, Windows `Private` profile, DHCP reservations for PC and Pi; no port forwarding.
- [ ] **Package (#27/#42) or source build:** release archive `PFMonitor-0.2.0-windows-x64.zip` (when used) with SHA-256 compared with `PFMonitor-0.2.0-SHA256SUMS.txt` and the release body and `tools\verify-package.ps1` ending with `OK: pacchetto PFMonitor 0.2.0 verificato.` ("OK: PFMonitor 0.2.0 package verified."), or host/wizard built from the public repository (section 4); host version `0.2.0`, wizard and tray indicator file versions `0.2.0.0`, widget `0.5.2`, absence of PawnIO/secrets in the package.
- [ ] **Wizard path (#39, updated in #58):** `PFMonitor.Setup.exe` started with UAC, prerequisites `[OK]` (host/version/SHA-256, scripts), valid configuration (Pi IP, PC IP, port, SSH user for optional legacy cleanup), explicit PawnIO choice — installer verified (hash/version/signature) and installed with confirmation or **Continua senza PawnIO** ("Continue without PawnIO") —, host installation/verification `OK`, token copied once from the masked field and never written to logs/files/summaries, `Certificate fingerprint (SHA-256)` copied with **Copia impronta** into the tile, final verification `OK`, Address/fingerprint/token saved and **Save to panel**. No CA installation on the Pi.
- [ ] **Background status indicator (#44):** `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` present, HKLM `Run` value `PFMonitor.Tray` points to it with `--package-root "<package folder>"`, the indicator starts as a standard user and shows the real service state (green running / red stopped / grey not installed), the menu opens details, Windows Services and the maintenance wizard, and closing the indicator leaves the service running. Without the icon, section 2.9 lists the manual checks (Windows Services, `Get-Service HomeCanvasPcStats`, wizard Manutenzione → Verifica). The tray indicator is included in the v0.2.0 package.
- [ ] **Manual path (fallback):** package/checksum verified; `HomeCanvasPcStats.exe --version` prints `HomeCanvasPcStats 0.2.0` (or the package version).
- [ ] `install.ps1` ends with `Installazione completata.` ("Installation completed.") and `Verifica post-installazione completata: OK.` ("Post-installation verification completed: OK."); token saved once and in a safe place.
- [ ] `C:\ProgramData\HomeCanvasPcStats\server.crt` is a self-signed certificate for `<IP_PC>` (SAN `IP:<IP_PC>`), `server.key` has restricted ACLs, and no legacy `ca.crt`/`ca.key` files remain in `C:\ProgramData\HomeCanvasPcStats`.
- [ ] `install.ps1` and `install.ps1 -Verify -PanelIp <IP_PI>` print `Certificate fingerprint (SHA-256): <64 hex>` and all `[OK]` (or `[WARN]` for PawnIO if not installed) plus `Verifica post-installazione completata: OK.` ("Post-installation verification completed: OK.").
- [ ] From the Pi, `openssl s_client` shows the same certificate SHA-256 fingerprint as the installer/wizard (no HTTPS request/token needed); if an older version had installed `pfmonitor-host-ca.crt`, the legacy cleanup procedure has been run and HomeCanvas restarted.
- [ ] **Widgets written in Dart** is enabled on the panel; the **PC stats** add-on is installed from the official HomeCanvas catalogue (PR `vwillcox/HomeCanvas-Widgets#14`, merged on 21/12/2026) or from the third-party library `dms1e4/PFMonitor` (or the Custom widget is `built in and running` on the fallback path) and the tile configuration is **Saved**. For library updates, **Update** appears when a newer version is published; **Remove** rebuilds the panel without the add-on.
- The **PC stats** tile on the panel shows CPU and GPU; `cpu.temp` is numeric with PawnIO/ACL or `n/a` with the simple note `CPU temperature unavailable` without PawnIO (`cpu_temp_unavailable` stays in the API and tooltip). At the recommended 3×3 size and in extreme wide/short (e.g. 6×2) and narrow/tall (e.g. 2×6) combinations, percentages and temperatures remain readable without overflow or clipping; wide tiles show CPU and GPU side by side. To adjust sizes, besides resizing the tile, **Text size** from the web dashboard has been used/is recommended (tile editor → Widget panel → Save to panel).
- [ ] The tile has a valid **Certificate fingerprint (SHA-256)** matching the PC certificate; the widget shows no TLS/pin error; the tile shows no CA-related setup step.
- [ ] No token, private key, password or private certificate in screenshots, logs, issues or repositories.

## 9. Maintenance: updates, IPs, tokens and certificates

### 9.1 Updating the host or the widget

- **No automatic update:** host, wizard and service do not check for or download updates. Every new version (fixes, security patches of the self-contained .NET runtime, updates to LibreHardwareMonitorLib) arrives as a new verified release/package or as source from a verified commit, with a new `VERSION` and new `SHA256SUMS.txt`/`PFMonitor-<version>-SHA256SUMS.txt` when packaged. The widget is updated by HomeCanvas from the catalogue/library when a newer `addon.json` version is published in the index.
- **Host:** verify the new package with the SHA-256 and `tools\verify-package.ps1` (section 3.3) and replace the package folder with the new one (for example in a new folder `C:\PFMonitor\PFMonitor-<nuova versione>`); run `host\build.ps1`, `host\build-wizard.ps1` and/or `host\build-tray.ps1` if you build from source; rerun `install.ps1` as administrator **without** `-GenerateToken` (section 5.2) or the wizard from the new folder (**Installa o aggiorna host** ("Install or update host") page, without ticking **Genera un nuovo token** ("Generate a new token") if the token already exists). Existing self-signed server certificate, key and token are kept byte-for-byte if valid (legacy CA files are removed; an existing valid CA-signed certificate is kept and pinned until renewal). The installer replaces `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` and updates the HKLM `Run` command with the current package folder (needed if you moved the package); the tray indicator restarts at the next sign-in. The self-contained distribution does not automatically receive .NET runtime patches.
- **Widget:** in the editor open **Add-ons**, refresh with **Look again** if needed, click **Update** on the **PC stats** card when a newer version is shown, and wait for the rebuild/restart. On the Custom widget fallback path, upload the new `exports\dms1e4_pc_stats_custom.dart` from the **Custom widgets** page with the same name (it replaces the installed version and recompiles the panel). Host and widget must remain compatible with schema `1`.

### 9.2 Changing the PC or Pi IP address

- **The PC IP changes (`<IP_PC>`):** update the DHCP reservation on the router; in an administrator PowerShell run

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <NUOVO_IP_PC> -PanelUser <UTENTE_PI>
  ```

  The script updates the firewall and regenerates the self-signed server certificate with the new SAN; it prints the new `Certificate fingerprint (SHA-256)` and warns that the tile must be updated (`Certificato server rigenerato...` plus the new fingerprint). In the editor update the tile's **Address** to `https://<NUOVO_IP_PC>:8765` and **Certificate fingerprint (SHA-256)** to the new value, then **Save to panel**. No CA or Pi trust store is involved; verify with `-Verify -PanelIp <IP_PI>`.

- **The Pi IP changes (`<IP_PI>`):** update the DHCP reservation on the router; in an administrator PowerShell run

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <NUOVO_IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI>
  ```

  The firewall rule is updated; the server certificate and its fingerprint stay unchanged (when the PC IP is unchanged) and the widget address does not change (it keeps contacting the PC). Verify with `-Verify -PanelIp <NUOVO_IP_PI>`. The optional manual legacy CA cleanup command (if still needed) will use the new Pi IP.

### 9.3 Token: rotation or lost token

- If the token has been lost or is suspected of being exposed, from an **administrator PowerShell** on the PC (or from the wizard: **Manutenzione → Ruota token** ("Maintenance → Rotate token"), which shows the new token only masked with a copy button):

  ```powershell
  & 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' --rotate-token
  ```

  The command generates a new random token, shows it **only once** and immediately invalidates the previous one without restarting the service. Do not disable authentication by editing or deleting `token.json` by hand: the service is fail-closed and may refuse to start or reply `500`.
- Update the tile's **Token** option in the editor right away with the new value and **Save to panel**. Verify with the tile or with **Check connection** on the tile (`Connection OK · host 0.2.0`).
- If the token was never configured, `--rotate-token` replies `Token non configurato: usare install.ps1 -GenerateToken.` ("Token not configured: use install.ps1 -GenerateToken."): in that case run `install.ps1` with `-GenerateToken` to enable it and update the widget.
- Reinstalling without `-GenerateToken` keeps the existing token but does not print it again; to recover a lost token you need `--rotate-token`.

### 9.4 Server certificate: retention and explicit renewal

- **Model:** the host generates a **self-signed server certificate** with SAN `IP:<IP_PC>`, EKU `serverAuth`, `basicConstraints CA:FALSE`, keyUsage `digitalSignature`/`keyEncipherment` and an RSA 2048-bit key. **Default validity: 397 days.** No local CA exists: legacy `ca.crt`/`ca.key` files in `C:\ProgramData\HomeCanvasPcStats` are removed by `install.ps1`. The `install.json` metadata contains `certificateFingerprint` and `serverExpiresUtc` (non-secret).
- **Retention / no automatic renewal:** if `server.crt`/`server.key` exist, are valid for the current IP/SAN and are not expired, the installer keeps them **byte for byte**, even when close to expiry. The certificate is regenerated only if missing/invalid/expired, if the PC IP/SAN changes, or on explicit `-RenewCertificate`. The fingerprint therefore stays stable across reinstallations and updates.
- **Explicit renewal** (from the wizard: **Manutenzione → Rinnova certificato server** ("Maintenance → Renew server certificate"), or from an administrator PowerShell):

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -RenewCertificate
  ```

  Expected output: `Certificato server rigenerato (rinnovo certificato server richiesto (-RenewCertificate)).` ("Server certificate regenerated (server certificate renewal requested (-RenewCertificate))."), a **new** `Certificate fingerprint (SHA-256): <nuova impronta>` and the warning `La nuova impronta SHA-256 e' cambiata: aggiornare l'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas e salvare.` ("The new SHA-256 fingerprint changed: update the Certificate fingerprint (SHA-256) option in the HomeCanvas tile and save."). Copy the new fingerprint into the tile and **Save to panel**; the token and the host configuration are unchanged and no action on the Pi is needed. Until the tile is updated, the widget rejects the new certificate with the TLS/pin message.
- **Maximum lifetime and future years:** at any time you can run `-RenewCertificate` to obtain a new certificate and update the tile fingerprint. There is no automatic rotation; after expiry the service will not start with an invalid certificate, so renew before the displayed expiry date and replace the tile fingerprint.
- **Legacy options removed:** `-RotateCa` and `-ExportCaTo` are no longer available and stop with a clear error. `ca.crt` is not generated/exported and no CA is installed on the Pi. If an older installation installed the public CA on the Pi, remove it with the cleanup procedure in section 2.5/6.2/11.3.
- **Key handling:** `server.key` stays on the PC with restricted ACLs and must not be copied or shared. No CA private key is created; obsolete `ca.key` files are removed from `C:\ProgramData\HomeCanvasPcStats`.

## 10. Troubleshooting

| Symptom | Probable cause | Verified solution |
|---|---|---|
| The tile shows `The PC's certificate doesn't match the fingerprint in this tile's settings. Copy the SHA-256 fingerprint shown by install.ps1 or the PFMonitor wizard at https://github.com/dms1e4/PFMonitor.` | The **Certificate fingerprint (SHA-256)** option is missing/invalid, or it does not match the self-signed certificate presented by the host (certificate explicitly renewed, changed PC IP/SAN, wrong PC address/port, or an impostor on the network). | Check **Address** = `https://<IP_PC>:8765` and paste the current PC certificate SHA-256 fingerprint from the installer/wizard (PFMonitor repository <https://github.com/dms1e4/PFMonitor>); uppercase/lowercase, colons and spaces are accepted. If the certificate was renewed or the PC IP changed, read its new fingerprint and update the tile. The widget rejects the handshake before sending any request or token; no CA installation is needed on the Pi. |
| Missing/invalid certificate fingerprint message (`Certificate fingerprint missing...` / `Invalid certificate fingerprint...`) | The **Certificate fingerprint (SHA-256)** option is empty or not 64 hexadecimal characters (after ignoring colons and spaces). | Copy the 64-character SHA-256 fingerprint shown by the installer/wizard into the tile settings and **Save to panel**. No network request is made until it is valid. |
| The tile shows `Wrong or missing token (401): enter it in the tile's settings or generate a new one with --rotate-token from the PFMonitor repository.` | Token missing or wrong in the tile, token rotated, token generated twice. | Open the tile settings in the editor, paste the current token in the **Token** option (or leave it empty if the host does not require a token) and **Save to panel**. If the token is lost, run `--rotate-token` (section 9.3) and update the tile. |
| `--rotate-token` replies `Token non configurato: usare install.ps1 -GenerateToken.` ("Token not configured: use install.ps1 -GenerateToken.") | The host was installed without a token. | Run `install.ps1 ... -GenerateToken` as administrator, save the token shown only once and enter it in the tile. Do not edit `token.json` by hand. |
| The tile shows `Host unreachable: check that the PC is on, the address and the firewall rule for the PFMonitor host at https://github.com/dms1e4/PFMonitor.` or `Timed out: check that the PC is on and connected to the same network.` | PC off/suspended, IP changed, PC network set to `Public`, firewall/rule not updated, Pi and PC not on the same private network. | Verify that the PC is on and connected to the same network; run `install.ps1 -Verify -PanelIp <IP_PI>` (shows `[FAIL]` with the command to run). If the Pi IP changed, run 9.2 with the new `-PanelIp`; if the PC IP changed, run 9.2 with the new `-ListenAddress` and update **Address**. Check that the profile is `Private` (3.1). Do not open the firewall to the subnet or add port forwarding. |
| The firewall blocks another LAN device (phone, another PC) | **Expected** behavior: the rule accepts only the exact IP of the Pi. | No action: do not broaden the rule. Just verify that `-Verify` reports the exact IP of the panel. |
| The tile shows `Unsupported schema: update the host and widget from https://github.com/dms1e4/PFMonitor to the latest version.` | Host and widget have incompatible versions or the host exposes a schema other than `1`. | Update host (section 9.1) and widget from the same package; `--version` must match the expected version and `/v1/health` must report the version; reload the updated Custom widget and save. |
| The tile shows `Invalid response: check the host address and version from https://github.com/dms1e4/PFMonitor.` or `Unexpected response (HTTP ...): check the host address and version.` | Address with wrong path/port, host not updated, response incompatible with schema 1. | Check **Address** = `https://<IP_PC>:8765` without `/v1/stats`, port or path; update host and widget; run `-Verify`. The service exposes only `/v1/health` and `/v1/stats` over HTTPS. |
| CPU temperature `n/a` with the note `CPU temperature unavailable` (tooltip: `cpu_temp_unavailable`, PawnIO/ACL and `install.ps1 -Verify`) | PawnIO not installed (legitimate choice), ACL not applied, or device has not yet re-read the ACL after installation. | With consent: follow section 3.4 (hash/signature verification, PawnIO installation, `install.ps1` without `-GenerateToken`, then `pnputil /restart-device "ROOT\PAWNIO\0000"` + `Restart-Service HomeCanvasPcStats` or PC restart). `install.ps1 -Verify` must show `[OK] ACL device PawnIO...` ("OK: PawnIO device ACL..."); if the device is missing it shows `[WARN]`. Without PawnIO, `n/a` is the expected behavior and the other metrics work. |
| GPU or CPU % show `n/a` | Sensor/driver unavailable; CPU usage may be `null` on the first reading after start/wake (baseline); GPU usage may use the PDH fallback. On systems with more than 64 processors the host returns `cpu_usage_unavailable`. | Wait for the next sample; check drivers/hardware and `HomeCanvasPcStats.exe --once` on the PC. Values depend on hardware and drivers; a `null` metric does not invalidate the others. Do not elevate the service or change the ACL for this. |
| The widget shows **Address** missing/invalid (`Open the tile's settings and enter the PC's HTTPS address...` / `Invalid address...`) | **Address** option empty or non-compliant (HTTP, non-RFC 1918/loopback/link-local IP, missing port, path/query). | Set `https://<IP_PC>:8765` (HTTPS, RFC 1918 private IPv4, explicit port, no `/v1/stats`) and **Save to panel**. |
| `install.ps1` stops with `La rete di ... non e' impostata come Privata` ("The network of ... is not set to Private") | Windows network profile `Public`. | Set the profile to `Private` (section 3.1) and rerun `install.ps1`. |
| `install.ps1` cannot determine the PC IP or the certificate does not match | Multiple active private IPv4 addresses or changed IP. | Specify `-ListenAddress <IP_PC>` and/or rerun `install.ps1` with the new IP (9.2); the self-signed certificate is regenerated with the new SAN and the new fingerprint must be copied into the tile. |
| `install.ps1` reports `File CA obsoleti presenti` in `-Verify` or obsolete CA files in the data folder | An older installation left `ca.crt`/`ca.key` in `C:\ProgramData\HomeCanvasPcStats`. | Rerun `install.ps1` (without `-GenerateToken`) as administrator: it removes the legacy CA files and keeps the valid server certificate/token. No CA is generated or needed. |
| Old public CA still installed on the Pi or exported `ca.crt` left on the PC | Older PFMonitor versions used a local CA and `tools/install-panel-ca.sh`; the current widget/host use self-signed certificate pinning and need no CA. | Remove `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt`, run `sudo update-ca-certificates --fresh`, delete `/tmp/pfmonitor-ca.crt` and `/tmp/install-panel-ca.sh`, restart HomeCanvas (section 6.2/11.3); delete any old exported `ca.crt` copy. |
| Custom widget upload: red message `Widgets written in Dart are switched off...` or add-on not installed | Dart toggle off on the panel. | Enable it physically on the panel (section 7.1) and reload/try again. The editor cannot enable it. |
| Upload fails with a parse/compile error or file rejected | Modified/truncated file, invalid name or build already running (`A build is already running.`). | Use the intact file from the package, name `dms1e4_pc_stats_custom.dart`, size < 256 KB; wait for the running build to finish and upload again. The panel keeps the previous build on error. |
| Add-ons → Third-party libraries: `dms1e4/PFMonitor` shows `could not be read` | Typo in the repository name, Pi without access to `raw.githubusercontent.com`/GitHub (DNS, firewall, offline), or GitHub temporarily unavailable. HomeCanvas reads the public index without authentication. | Check the exact spelling `dms1e4/PFMonitor`, the Pi's Internet access to `https://raw.githubusercontent.com/dms1e4/PFMonitor/catalogue/index.json`, and click **Look again**. Do not proxy or bypass TLS. As a fallback, use the official catalogue entry or the Custom widget (section 7.4). |
| Add-on downloaded from the library but not present in the app (`leftOut`) | `Widgets written in Dart` off (`code`), type `dms1e4_pc_stats` already provided by the installed Custom widget (`taken`), or waiting for the next build (`waiting`). | Enable the toggle on the panel (section 7.1); remove the Custom widget from **Custom widgets** and wait for the rebuild, or download/compile the add-on again; if it is waiting, wait for the running build to finish. |
| **PC stats** card shows no **Update** button after a new version was announced | The panel still has the cached library index (five minutes) or the installed version already equals the index version. | Click **Look again** on the Add-ons page or reload; verify the version on the card. Updates are installed only when the index offers a higher `version`. |
| Certificate expiring or replaced | The certificate is kept until expiry or explicit renewal; there is no automatic renewal near expiry. | Run `-RenewCertificate` (wizard **Rinnova certificato server**), copy the new fingerprint into the tile and **Save to panel**; verify with `-Verify`. No CA or Pi action is needed. |
| Is the token visible in the editor? | HomeCanvas masks the field like a password but stores the value in plaintext in its configuration; it is not encryption. | Do not take screenshots of the tile settings with the token; do not share the HomeCanvas configuration file; if in doubt run `--rotate-token` and update the tile (section 9.3). |
| `verify-package.ps1` reports a SHA-256 mismatch or an added/missing file | Corrupted or modified archive, incomplete extraction, or foreign files copied into the package folder. | Do not install: extract the verified archive again into a clean folder and rerun `tools\verify-package.ps1`; if the archive does not match the value provided by the owner, request it again (section 3.3). |
| The wizard cannot find the package or reports missing mandatory files | Only the executable or an incomplete folder was extracted; the wizard must be started from the complete package (or with `--root`). | Extract the whole `PFMonitor-0.2.0-windows-x64.zip` from the release, verify it with `tools\verify-package.ps1` and start `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` from the extracted package folder. |

## 11. Uninstallation and restore

### 11.1 Remove the widget and the tile from HomeCanvas

1. In the editor open the **Dashboard**, select the **PC stats** tile and **Remove widget** (or delete the test page with **Delete page N**), then **Save to panel**.
2. Open **Add-ons** (`http://<IP_PI>:8090/addons`): if the add-on was installed from the library, find **PC stats** and click **Remove**; the panel rebuilds and restarts without it (a few minutes). Then, under **Third-party libraries**, click **Stop reading** next to `dms1e4/PFMonitor` if you no longer want the library listed. On the Custom widget fallback path, open **Custom widgets** (`http://<IP_PI>:8090/widgets`), in the `⚙️ dms1e4_pc_stats_custom.dart` row click **Remove** and wait for recompilation/restart (a few minutes).
3. If the token was used, there is no need to remove it from the HomeCanvas configuration once the tile no longer exists; however, remove any copies saved in plaintext (screenshots, notes) according to your own policies.

### 11.2 Remove the host from the Windows PC

Alternatively from the wizard: **Manutenzione → Disinstalla host (uninstall.ps1)** ("Maintenance → Uninstall host (uninstall.ps1)"), with explicit confirmation; the `-RemoveData` checkbox asks for a second irreversible confirmation. For the manual path, in an **administrator PowerShell** in `C:\PFMonitor`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\uninstall.ps1
```

It removes only the `HomeCanvasPcStats` service, the `HomeCanvasPcStats HTTPS` firewall rule, the installed host executable, the notification-area indicator `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` (and its empty folder) and the HKLM `Run` value `PFMonitor.Tray`, stopping only the indicator process matching that installed path; it **restores the default security descriptor of the PawnIO device** (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`, full access for SYSTEM and Administrators) by removing the service account ACE. **It does not uninstall PawnIO** and does not touch other rules or services. Without `-RemoveData` the data in `C:\ProgramData\HomeCanvasPcStats\` (configuration, self-signed server certificate, private key, token hash) remain on the PC. If an older indicator process is still open it will show "Non installato" until it is closed or you sign out.

To also remove all data (irreversible operation: the token cannot be recovered and the server certificate/private key are deleted):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\uninstall.ps1 -RemoveData
```

Expected output: a line about the PawnIO ACL (`ripristinata`, `gia' ...`, or `Device PawnIO non rilevato`, i.e. "restored", "already ...", or "PawnIO device not detected") and `Servizio e regola firewall rimossi; ACL del device PawnIO ripristinata. Dati lasciati in C:\ProgramData\HomeCanvasPcStats (usare -RemoveData per rimuoverli). PawnIO non e' stato disinstallato.` ("Service and firewall rule removed; PawnIO device ACL restored. Data left in C:\ProgramData\HomeCanvasPcStats (use -RemoveData to remove them). PawnIO was not uninstalled.") (or the variant with `Servizio, regola firewall e dati rimossi...`, i.e. "Service, firewall rule and data removed..."). If PawnIO is no longer needed, uninstall it separately from the Windows Apps settings; it is not required by this procedure.

### 11.3 Remove a legacy public CA from the Raspberry Pi (optional cleanup)

The current host and widget do not use a CA on the Pi. Only if an **older version** installed `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` (or left temporary files) and you want to remove it, from a PC with OpenSSH, via SSH:

```powershell
ssh <UTENTE_PI>@<IP_PI> "sudo rm -f /usr/local/share/ca-certificates/pfmonitor-host-ca.crt && sudo update-ca-certificates --fresh"
ssh <UTENTE_PI>@<IP_PI> "rm -f /tmp/pfmonitor-ca.crt /tmp/install-panel-ca.sh"
ssh <UTENTE_PI>@<IP_PI> 'XDG_RUNTIME_DIR=/run/user/$(id -u) systemctl --user restart homecanvas.service'
```

(If `sudo` asks for a password and there is no interactive terminal, use `ssh -t` on the first command.) Alternatively restart the panel from **Settings → System → Restart**. After cleanup the system trust store no longer contains the old PFMonitor CA; the widget keeps working because it pins the PC certificate SHA-256 fingerprint, and the host `-Verify` uses the same pinning. On the PC, obsolete `ca.crt`/`ca.key` in `C:\ProgramData\HomeCanvasPcStats` are removed by `install.ps1`; delete any old exported `ca.crt` copy separately. The same cleanup procedure is shown in the wizard fingerprint page and in section 6.2.

### 11.4 Restore or reinstall

- If you reinstall without `-RemoveData`, the existing files in `C:\ProgramData\HomeCanvasPcStats\` are kept: a valid self-signed (or legacy CA-signed) server certificate and key stay byte-for-byte, the existing token is still required but is not printed again (if you do not remember it, use `--rotate-token`; to start over without a token, run `uninstall.ps1 -RemoveData` and reinstall without `-GenerateToken`). Legacy CA files are removed by `install.ps1`. No CA is needed on the Pi; if one was installed by an older version, clean it up with section 6.2/11.3.
- If you reinstall after `-RemoveData`, a new self-signed certificate (new fingerprint) and, with `-GenerateToken`, a new token are generated: update **Address**, **Certificate fingerprint (SHA-256)** and **Token** in the tile. No CA is generated or copied to the Pi. If an existing CA-signed certificate from an old installation is still valid and kept, the tile continues to work with its pinned fingerprint; use `-RenewCertificate` to switch to a self-signed certificate and update the fingerprint.
- The installation is idempotent: two consecutive runs of `install.ps1` without `-GenerateToken` keep valid files byte-for-byte (including `server.crt`/`server.key` and `install.json`) and the PawnIO ACL is reapplied only if non-compliant.

### 11.5 Restore from a clean package

If the PC was formatted, the host was removed accidentally or you want to start from a clean state:

1. Obtain `PFMonitor-0.2.0-windows-x64.zip` from the [v0.2.0 release](https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0) (or build host and wizard from a verified commit of the public repository, section 4), verify the archive checksum against the release body and `PFMonitor-0.2.0-SHA256SUMS.txt`, and verify the extracted folder with `tools\verify-package.ps1` (section 3.3).
2. If the host is still installed on this PC, uninstall it with the wizard (**Manutenzione → Disinstalla host**, i.e. "Maintenance → Uninstall host") or with `host\uninstall.ps1` (with `-RemoveData` only if you also want to delete the server certificate, private key, configuration and token hash; the operation is irreversible, section 11.2).
3. Run the wizard from the new package folder (section 2) or `host\install.ps1` as administrator (section 5.1). If you start from scratch or after `-RemoveData`, a new self-signed certificate is generated and, with `-GenerateToken`, a new token: update **Address**, **Certificate fingerprint (SHA-256)** and **Token** of the tile (section 7.6). No CA is generated or installed on the Pi.
4. If you reinstall without `-RemoveData` and the existing data is valid, the server certificate/key and token are kept byte-for-byte; the summary shows the current `Certificate fingerprint (SHA-256)`. The existing token is not printed again (if lost use `--rotate-token`, section 9.3). The widget keeps working with its pinned certificate fingerprint as long as the certificate is unchanged; if an older version had installed a CA on the Pi, remove it with section 6.2/11.3.
5. Verify with `host\install.ps1 -Verify -PanelIp <IP_PI>` (section 6.1), with the wizard (**Manutenzione → Verifica**, i.e. "Maintenance → Verify") and from the panel. References: [`docs/package.md`](package.md) and [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md).

## 12. Security and limits

- **Token:** it is an optional additional defense. HomeCanvas masks it in the editor but **stores it in plaintext** in its own configuration on the Pi; it must never be put in URLs, logs, screenshots, issues, chats or repositories. On the PC it is stored only as a salted hash (`token.json`, restricted ACL); the installer and `--rotate-token` do not write it to summary files or logs. After a rotation the previous token is rejected immediately, without restart.
- **Third-party Dart:** HomeCanvas marks add-ons from third-party libraries as **Untested** and warns that installed Dart code runs on the panel with the panel user's privileges and can read the panel's settings and keys. Only add libraries you trust. The Custom widget is also Dart code and requires the **Widgets written in Dart** toggle enabled on the panel; upload only the intact file from the package and use the toggle only when needed.
- **No shortcuts:** no HTTP fallback, no TLS verification bypass, no firewall rule open to the subnet, no port forwarding, no `LocalSystem` or administrator account for the service. The widget trusts only the PC leaf certificate whose SHA-256 fingerprint matches the tile's **Certificate fingerprint (SHA-256)**, verified during the TLS handshake before any request or bearer token is sent (`SecurityContext(withTrustedRoots: false)` + `badCertificateCallback` checking host, port and SHA-256; no system trust store fallback, no `validateCertificate`). The service runs as the non-administrator virtual account `NT SERVICE\HomeCanvasPcStats`; it can call only `GET /v1/health` and `GET /v1/stats` over TLS 1.2/1.3 on the LAN.
- **PawnIO:** separate installation with explicit consent and hash/signature verification. The ACL of the `ROOT\PAWNIO\0000` device is a derogation limited to that device only and to the service account SID only (in addition to SYSTEM/Administrators); no ACE for interactive users/`Users`/`Everyone`/`Authenticated Users`/`INTERACTIVE`. HVCI and the driver blocklist remain active; `uninstall.ps1` restores the default security descriptor.
- **Keys and certificates:** the host uses a self-signed `server.crt` and `server.key` (SAN `IP:<IP_PC>`, EKU `serverAuth`, `basicConstraints CA:FALSE`, keyUsage `digitalSignature`/`keyEncipherment`, RSA ≥2048) in `%ProgramData%\HomeCanvasPcStats` with restricted ACLs; `server.key` is never copied or shared. No local CA or `ca.key` is created; legacy `ca.crt`/`ca.key` files are removed by `install.ps1`. Only the public `Certificate fingerprint (SHA-256)` is copied into the tile; no CA certificate is installed on the Pi. If an older installation installed `pfmonitor-host-ca.crt` on the Pi, remove it with the documented cleanup procedure (section 6.2/11.3). The widget never installs anything on the panel and rejects any PC certificate whose leaf SHA-256 does not match **Certificate fingerprint (SHA-256)** during the TLS handshake.
- **HomeCanvas editor:** port `8090` is intended for the local network and must not be exposed to the Internet. Access requires a code shown on the panel; the browser stays signed in for one year. Use **Sign out everywhere** if you use a shared device.
- **Windows wizard (#39, restyled in #45; updated in #58, #43 and #44):** `PFMonitor.Setup.exe` requires UAC elevation but reuses `host\install.ps1`, `Installer*.ps1`, `InstallerVerify.ps1` and `host\uninstall.ps1` without duplicating or relaxing the security rules. It does not include PawnIO and does not download anything automatically or silently: the optional guided download of the official PawnIO 2.2.0 installer starts only after an explicit user action and confirmation (default No/**Annulla**) from the fixed official URL <https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe> over HTTPS with standard TLS verification and GitHub-only HTTPS redirects; after download it always verifies SHA-256, file version and Authenticode signature, and any `PawnIO_setup.exe` (downloaded or selected manually with **Sfoglia...**) is executed only after a separate explicit confirmation (default No/**Annulla**). The temporary download is deleted on failure or when the wizard closes. The wizard does not modify HVCI or the driver blocklist. The token stays only in memory, shown masked with a copy button, never written to logs/files/summaries; the certificate SHA-256 fingerprint is public and shown with **Copia impronta** for the tile. The wizard has no CA/OpenSSH installation flow and no temporary helper script; it documents the manual legacy CA cleanup command. The UI restyling (#45) was approved by the user before implementation: palette **Blu Fluent/HomeCanvas**, custom rounded buttons, app-modal confirmation dialogs with safe default **Annulla**, vector monogram/icon and no external dependencies, fonts or assets; eight-step progress strip, local service-status pill, card layout with colour-coded action badges (`Obbligatorio`, `Scelta richiesta`, `Azione richiesta`, `Consigliato`, `Opzionale`), prominent network check card with visual confirmation, prominent PawnIO device notice, structured installation summary, plain-language fingerprint page (why, card, three steps, collapsible legacy cleanup), dedicated clickable HomeCanvas steps page with importance styling, collapsible sanitized logs, custom page scrollbar without blank gaps, readable collapsible headers at narrow widths, keyboard focus and 100–200% DPI/half-screen tests with layout/contrast/anti-truncation checks; security and limits details were moved from the wizard home to the README **Security and limits** section and section 12; sanitized screenshots in [`docs/assets/wizard-45/`](assets/wizard-45/) and evidence in [`docs/fase-6-pr45-wizard-restyle-report.md`](fase-6-pr45-wizard-restyle-report.md).
- **Background status indicator (#44):** `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` is a separate self-contained .NET 10 WinForms indicator with manifest `asInvoker` (no UAC, no administrator privileges) started at sign-in for all users through the HKLM `Run` value `PFMonitor.Tray`. It only reads the service state (SCM `OpenSCManager`/`OpenService` with `SERVICE_QUERY_STATUS`; if the restricted service DACL denies access to a standard user, it falls back to the readable HKLM service installation key and the session-0 `HomeCanvasPcStats` process) and never changes the service, its security descriptor, PawnIO ACL, firewall, TLS or the service resource budget. It makes no network requests and does not read tokens, private keys, certificates, configurations or data folders; the menu shows running/stopped/not-installed (plus transition/unavailable) and opens status details, Windows Services or `PFMonitor.Setup.exe --root <package folder> --maintenance` (with UAC) and exits the indicator only. The service state can also always be verified without the icon from Windows Services, `Get-Service HomeCanvasPcStats` (administrator PowerShell recommended because of the restricted service DACL) or wizard Manutenzione → Verifica (-Verify) (section 2.9). The tray indicator is included in the v0.2.0 package.
- **Repository and package:** `dms1e4/PFMonitor` is a **public** repository under the [MIT License](../LICENSE); the [v0.2.0 GitHub release](https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0) distributes `PFMonitor-0.2.0-windows-x64.zip` with the separate `PFMonitor-0.2.0-SHA256SUMS.txt`; the widget `dms1e4_pc_stats` `0.5.1` was approved and merged into the official HomeCanvas catalogue in `vwillcox/HomeCanvas-Widgets#14` on 21/12/2026, while release v0.2.0 ships widget `0.5.2` through the single-file Custom widget and the HomeCanvas third-party library `dms1e4/PFMonitor` (marked **Untested** by HomeCanvas; the library path was verified in #29). The package contains sources, host, wizard, tray indicator, self-contained host ZIP, `VERSION`, `SHA256SUMS.txt`, notices/licenses and documentation, but **does not contain PawnIO** or secrets (`ca.key`, `server.key`, `server.crt`, `ca.crt`, tokens, configurations) and **no legacy CA scripts**. Checksum verification is described in [`docs/package.md`](package.md): it detects corruption/tampering compared with the reference value but does not replace trust in provenance. There is no automatic update.

## 13. References

- [`README.md`](../README.md) — overview, real proof and quick-start path.
- [`docs/development.md`](development.md) — repository layout, implementation details, local checks and project evidence.
- [`docs/package.md`](package.md) — 0.2.0 release package `PFMonitor-0.2.0-windows-x64.zip`: contents, release checksum asset, creation, verification, installation and restore.
- [`docs/fase-6-release-0.2.0-report.md`](fase-6-release-0.2.0-report.md) — public v0.2.0 GitHub release: tag, assets, SHA-256 fingerprints, anonymous download and clean-package verification evidence.
- [`docs/fase-6-release-report.md`](fase-6-release-report.md) - historical public v0.1.0 GitHub release: tag, assets, SHA-256 fingerprints, anonymous download and clean-package verification evidence (#42).
- [`docs/fase-6-package-report.md`](fase-6-package-report.md) - evidence of the preparation and verification of the original 0.1.0 package (#27), superseded by the public v0.1.0 and v0.2.0 releases.
- [`docs/fase-6-publication-report.md`](fase-6-publication-report.md) — public repository, MIT license and HomeCanvas third-party library verification evidence (#29).
- [`LICENSE`](../LICENSE) — PFMonitor MIT License.
- [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) — third-party notices/licenses and PawnIO references (not included in the package).
- [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md) — end-to-end validation on real PC and Pi (#26).
- [`docs/fase-5-wizard-report.md`](fase-5-wizard-report.md) — implementation, automated tests and manual verification of the guided Windows wizard (#39).
- [`docs/fase-6-pr43-pawnio-download-report.md`](fase-6-pr43-pawnio-download-report.md) — explicit-consent guided download of the official PawnIO 2.2.0 installer, fixed URL, verification and live evidence (#43).
- [`docs/fase-6-pr44-tray-report.md`](fase-6-pr44-tray-report.md) — background service status tray indicator, states, autostart, packaging and sanitized verification evidence (#44).
- [`docs/fase-6-pr45-wizard-restyle-report.md`](fase-6-pr45-wizard-restyle-report.md) — approved wizard design proposal, accessible/DPI-tested WinForms restyling, sanitized screenshots and verification evidence (#45).
- [`docs/api.md`](api.md) — schema 1 API contract, errors and HTTPS fake host.
- [`PIANO_PC_STATS.md`](../PIANO_PC_STATS.md) — project decisions, phases and acceptance criteria.
- [`docs/fase-3-setup-report.md`](fase-3-setup-report.md) — historical evidence of the original CA-based setup (#23), superseded by #58 (self-signed certificate and fingerprint pinning) with legacy cleanup in section 6.2/11.3.
- [`docs/fase-6-host-cert-pinning-report.md`](fase-6-host-cert-pinning-report.md) — self-signed host certificate, SHA-256 fingerprint in `install.ps1`/`-Verify`/wizard, removal of the Pi CA flow and legacy cleanup (#58).
- [`docs/fase-3-pawnio-acl-report.md`](fase-3-pawnio-acl-report.md) — real verification of PawnIO ACL and CPU temperature.
- [`docs/fase-4-onboarding-report.md`](fase-4-onboarding-report.md) — widget messages and single-file Custom widget export.
- [`docs/fase-4-report.md`](fase-4-report.md) — widget, cache, states and HTTPS fake host.
