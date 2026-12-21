# User guide — installing and using the HomeCanvas “PC stats” widget

This guide walks you step by step from installation to use of the PFMonitor **PC stats** widget (`dms1e4_pc_stats`): the widget shows, on a HomeCanvas panel (Raspberry Pi), the CPU and GPU usage and temperature of a Windows PC on the same local network.

- **Reference versions:** HomeCanvas `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14), host `0.1.0`, wizard `PFMonitor.Setup.exe` `0.1.0` (file version `0.1.0.0`), widget `dms1e4_pc_stats` `0.5.0`, JSON schema `1`, 0.1.0 package `PFMonitor-0.1.0-private.zip` (see [`docs/package.md`](package.md)).
- **Status:** multi-device user guide finalized in Phase 6 (#27), updated with the guided Windows wizard (#39), the end-to-end validation results (#26), the public repository / HomeCanvas third-party library verification (#29) and the British English widget strings, certificate pinning and Windows provenance (#56, #57, #59). For the end user, the main path on the PC side is the `PFMonitor.Setup.exe` wizard (section 2), distributed from <https://github.com/dms1e4/PFMonitor>, and the main path for the widget is the HomeCanvas third-party library `dms1e4/PFMonitor` (section 7.8); the manual commands in sections 3–6 and the Custom widget in section 7.4 remain the underlying reference, local test and troubleshooting fallback. The widget trusts only the PC's leaf certificate, pinned by the **Certificate fingerprint (SHA-256)** option during the TLS handshake; it does not use the Pi's system trust store. The PC side installer sets up a **Windows service** (`HomeCanvasPcStats`), a **firewall rule limited to the panel IP**, and optionally uses the third-party **PawnIO kernel driver** for CPU temperature (separate installation, explicit consent, hash/version/signature verified; without it CPU temperature shows `n/a` with `cpu_temp_unavailable`). The wizard path and the guide were verified on the real target PC and Pi on 20–21/12/2026 (evidence in [`docs/fase-5-wizard-report.md`](fase-5-wizard-report.md), [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md) and [`docs/fase-6-publication-report.md`](fase-6-publication-report.md); package in [`docs/package.md`](package.md) and [`docs/fase-6-package-report.md`](fase-6-package-report.md)). This English version of the guide was produced in #28.
- **Scope:** private local network. The service uses no cloud, keeps no history and exposes no control commands; it only offers `GET /v1/health` and `GET /v1/stats` over HTTPS.

> **Note on secrets:** tokens, private keys, private certificates and SSH passwords must never be written into screenshots, logs, chats, issues or repositories. In the commands below, the placeholders `<...>` must be replaced with your own values; `<TOKEN_GENERATO>` is not a real token.

## 1. Device roles and how they are connected

| Device | Role | What it must have |
|---|---|---|
| **Windows PC** | Host: `HomeCanvasPcStats` service that reads CPU/GPU and responds over HTTPS on port `8765`. | Windows 10/11 x64, PowerShell, administrator privileges (UAC) for the wizard/`install.ps1`/`-Verify`/`uninstall.ps1`, stable connection to the private LAN. The main path is the `PFMonitor.Setup.exe` wizard; .NET SDK 10 is needed only if you build the host or wizard from source. |
| **Raspberry Pi** | HomeCanvas panel and editor server; it stores the widget configuration (including the pinned PC certificate fingerprint). | HomeCanvas 2.1.1+14 running, SSH access from the PC (username and password or key); `sudo` on the Pi only if you also install the public `ca.crt` for manual `curl` checks (not needed by the widget). |
| **Panel screen/touch** | Physically needed to enable “Widgets written in Dart”, read the editor sign-in code and see the tile. No keyboard is needed on the Pi. | Working screen and touch; access to **Settings**. |
| **Browser on a PC or phone** | Opens the HomeCanvas editor, adds the third-party library `dms1e4/PFMonitor` (or uploads the Custom widget fallback) and configures the tile. | Modern browser connected to the same private network; for the fallback, access to the widget file (on the PC or transferred to the phone). |
| **Router / private network** | DHCP reservations for PC and Pi; no port forwarding. | Private IPv4 network (`10/8`, `172.16/12` or `192.168/16`), PC and Pi on the same LAN with no client isolation. |

Path diagram:

```text
Browser (PC or phone) --http://<IP_PI>:8090--> Raspberry Pi running HomeCanvas
Raspberry Pi (HomeCanvas) --pinned HTTPS /v1/stats /v1/health--> Windows PC (port 8765)
Windows PC --scp/ssh (optional: public CA for manual curl checks)--> Raspberry Pi
```

Widget traffic goes from the panel to the PC. The widget checks the PC certificate's SHA-256 fingerprint during the TLS handshake and rejects any other certificate before sending a request or token. The PC firewall rule accepts **only** the exact IP of the Pi, on the **Private** profile, TCP/`8765`, for the service program only. There is no HTTP fallback, no opening to the subnet and no port forwarding.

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

## 2. Recommended path: guided Windows wizard (`PFMonitor.Setup.exe`)

For the end user, the main path on the **PC side** is the Windows wizard `PFMonitor.Setup.exe` (issue #39). It is a small program with UAC elevation that reuses the same already-verified scripts from the package (`host\install.ps1`, `host\Installer*.ps1`, `host\InstallerVerify.ps1`, `host\uninstall.ps1`, `tools\install-panel-ca.sh`) without duplicating or relaxing the security rules. The wizard downloads nothing, does not include PawnIO in the package and does not install PawnIO without explicit consent and artifact verification. The HomeCanvas dashboard remains the tool for installing and configuring the widget.

The manual commands in sections 3–6 remain the underlying reference, automation and troubleshooting fallback. The wizard does not change the repository visibility, does not open ports other than the one restricted to the exact IP of the Pi, does not use HTTP, does not disable TLS verification, does not elevate the service to `LocalSystem`/administrator and does not touch HVCI or the driver blocklist.

### 2.1 Start the wizard and check prerequisites

1. Obtain the 0.1.0 package `PFMonitor-0.1.0-private.zip` (built from the public repository as described in sections 3–4 or provided by the owner until the GitHub release tracked in #42 is published; see [`docs/package.md`](package.md)), verify its SHA-256 and the extracted folder (section 3.3) and copy/extract it into a folder such as `C:\PFMonitor\PFMonitor-0.1.0` (the paths in this guide use `C:\PFMonitor` as the root of the extracted package: adjust them if you choose another folder). Alternatively build host and wizard from a checkout of the public repository with `host\build.ps1` and `host\build-wizard.ps1` (section 4). Double-click `C:\PFMonitor\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` (or run `PFMonitor.Setup.exe --root C:\PFMonitor`): Windows asks for UAC elevation; the wizard verifies that it has administrator privileges.
2. On the **Benvenuto e prerequisiti** ("Welcome and prerequisites") page, the wizard checks:
   - the presence of `host\install.ps1`, `host\uninstall.ps1`, `host\InstallerCommon.ps1`, `host\InstallerCertificates.ps1`, `host\InstallerPawnio.ps1`, `host\InstallerVerify.ps1`, `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe` and `tools\install-panel-ca.sh`;
   - the version (`HomeCanvasPcStats --version`, expected `HomeCanvasPcStats 0.1.0`) and SHA-256 of the host executable, to be compared with `SHA256SUMS.txt`/`verify-package.ps1` in the package (the host is not Authenticode-signed by the project; trust remains in the provenance of the package/source and in the verified checksum);
   - the presence of OpenSSH Client (`ssh.exe`/`scp.exe`) for the guided installation of the CA on the Pi;
   - the presence of the PawnIO device `ROOT\PAWNIO\0000` (informational only: it installs nothing);
   - the status of `install.json` and of the service if the host is already configured.
   If a mandatory file is missing, the **Avanti** ("Next") button stays disabled and the message indicates the action (use the complete package or run `host\build.ps1`). **Rileggi prerequisiti, rete e stato host** ("Re-read prerequisites, network and host status") refreshes the page.
3. The **Configurazione** ("Configuration") page (section 2.2) detects the active private IPv4 addresses and the network profile. The PC profile must be **Private**: if it is `Public`, the wizard shows an actionable message with the command to run (`Set-NetConnectionProfile -InterfaceIndex <INDICE> -NetworkCategory Private`, see section 3.1) and does not allow you to proceed until the network is private. The wizard does not change the network profile or the router and does not configure port forwarding.

### 2.2 Network, IP and SSH user configuration

Fill in the fields on the **Configurazione** ("Configuration") page (the same rules as `install.ps1` are applied before every step):

| Field | What to enter | Messages/actions |
|---|---|---|
| **IP del pannello (Raspberry Pi)** ("Panel IP (Raspberry Pi)") | Exact private IPv4 address of the Pi (e.g. `192.168.1.221`). It is the only IP authorized by the PC firewall: keep it stable with a DHCP reservation. | Mandatory, only `10/8`, `172.16/12` or `192.168/16`, with no port/path; it must be different from the PC IP. |
| **IP del PC (ascolto)** ("PC IP (listen)") | One of the detected active private IPs, chosen from the list (or typed). If the PC has multiple active private IPs, the wizard asks you to choose the one on the Pi's network. | If it is not an active private IP: actionable message; if the adapter is not up or the profile is not `Private`: error with guidance to fix it. |
| **Utente SSH del Pi** ("Pi SSH user") | User for `scp`/`ssh` (default `pi`, or `semos` if used on your Pi). | Only letters, digits, dot, hyphen or underscore. |
| **Porta HTTPS** ("HTTPS port") | Default `8765` (1–65535). Use it in the widget's `Address` option too. | If the port is already in use by another program, the wizard reports it: close that program or choose another port. |
| **Genera un nuovo token** ("Generate a new token") | Default when `token.json` does not exist: generates a random token shown only once, masked, with a copy button. Deselect to keep an existing token on reinstallations/upgrades. | If the token already exists it is kept and not printed again; to rotate it use Manutenzione → Ruota token ("Maintenance → Rotate token") (section 2.7). |

The error box distinguishes non-private network, multiple/undetected IPs, port in use and invalid fields; **Ricontrolla rete e porta** ("Recheck network and port") re-reads the PC status. **Avanti** ("Next") is enabled only with a valid configuration and a passed preflight.

### 2.3 PawnIO choice (explicit, no download)

The **Scelta PawnIO** ("PawnIO choice") page presents two clear, understandable and reversible choices:

1. **Installa PawnIO (per la temperatura CPU).** ("Install PawnIO (for CPU temperature).") Brief, non-alarming explanation: PawnIO is an open-source, digitally signed third-party driver used by LibreHardwareMonitor to read CPU sensors; it is not malware, but it is a third-party driver that requires explicit consent, administrator privileges and artifact verification. The official references are shown:
   - official PawnIO repository: <https://github.com/namazso/PawnIO>
   - LibreHardwareMonitor wiki — PawnIO: <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO>
   - data verified in Phase 0: PawnIO **2.2.0**, SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version `2.2.0.0`, Authenticode signature `namazso.eu` (evidence in `docs/fase-0-report.md` and `docs/fase-3-pawnio-acl-report.md`; a version other than 2.2.0 requires new verification/approval).

   Procedure: download the official installer `PawnIO_setup.exe` **yourself** from the official source (the wizard does not download it and does not include it in the package), select it with **Sfoglia...** ("Browse...") and press **Verifica artefatto** ("Verify artifact"). The wizard computes the file's SHA-256 hash and version and reads the Authenticode signature: if hash, version or signature/signer do not match, the file **is not executed** and the page shows the reasons with the action to take. Only if verification succeeds is **Installa PawnIO (con conferma)...** ("Install PawnIO (with confirmation)...") enabled: a dialog shows file, hash, version and signer and asks for explicit confirmation (default **No** ("No")) before running the official installer. After installation, the ACL of the `ROOT\PAWNIO\0000` device is applied by `install.ps1` in the next step (full access only to SYSTEM, Administrators and `NT SERVICE\HomeCanvasPcStats`; no ACE for interactive users/`Users`/`Everyone`/`Authenticated Users`/`INTERACTIVE`); the wizard does not modify HVCI or the driver blocklist.

2. **Continua senza PawnIO.** ("Continue without PawnIO.") The widget works normally for CPU %, GPU % and GPU temperature; CPU temperature will remain `n/a` (with code `cpu_temp_unavailable`) until PawnIO is installed. This choice is not a blocking error: you can change it later from the Maintenance page or by installing PawnIO separately (section 3.4) and rerunning installation/verification.

If the PawnIO device is already present, the wizard reports it: choosing **Continua senza PawnIO** ("Continue without PawnIO") installs nothing and `install.ps1` will still apply/verify the ACL restricted to the service account. **Avanti** ("Next") is enabled by choosing **Continua senza PawnIO** ("Continue without PawnIO") or after completing the PawnIO installation from the wizard (verification and confirmation included). If after installing the ACL `cpu.temp` remains unavailable, use **Manutenzione → Riavvia device PawnIO e servizio** ("Maintenance → Restart PawnIO device and service") (section 2.7) or restart the PC.

### 2.4 Host installation/upgrade, token and verification

On the **Installa o aggiorna host Windows** ("Install or update Windows host") page:

1. Check the summary (`install.ps1` parameters, PawnIO choice, token) and press **Installa / aggiorna host** ("Install / update host"); confirm the dialog. The wizard runs `host\install.ps1` with the wizard's already-elevated administrator privileges: Windows service `HomeCanvasPcStats` with the non-administrator virtual account `NT SERVICE\HomeCanvasPcStats`, firewall rule `HomeCanvasPcStats HTTPS` (TCP/port/program/Private profile/exact IP of the Pi), local CA and server certificate with SAN `IP:<IP_PC>` and export of only the public `ca.crt`, token if requested, PawnIO ACL if the device is present, automatic post-installation verification (`GET /v1/health` over HTTPS with TLS verification anchored to the local CA and certificate).
2. The output is shown in the **Output sanitizzato** ("Sanitized output") box; the **Verifica post-installazione (leggibile)** ("Post-installation verification (human-readable)") box reports the `[OK]`, `[WARN]`, `[FAIL]`/`ERRORE:` lines and the outcome. A `[WARN]` for the missing PawnIO device is normal if you chose not to install it and does not fail the verification. If there is an error (non-private network, multiple IPs, port in use, service not started, invalid certificates, rejected token, unreachable host, etc.) the wizard shows the actionable messages produced by the scripts: fix the problem and try again. **Esegui verifica (-Verify)** ("Run verification (-Verify)") repeats only the verification without changing the configuration.
3. **Address widget** ("Widget Address"): the wizard shows `https://<IP_PC>:<PORTA>` with **Copia Address** ("Copy Address") (without `/v1/stats`: the widget adds the path).
4. **Certificate fingerprint (SHA-256)**: the PC certificate's SHA-256 fingerprint shown by the installer/wizard (PFMonitor repository <https://github.com/dms1e4/PFMonitor>) is also pasted into the tile's **Certificate fingerprint (SHA-256)** option (section 7.6). The tile trusts only the PC certificate matching this fingerprint, checked during the TLS handshake; it does not rely on the Pi's system trust store.
5. **Token**: if a new token was generated, the wizard extracts it from the output in memory and shows it **only** in the masked field with **Copia token** ("Copy token"). The value does not appear in the sanitized log, in the summary, in files or in messages; once the wizard is closed it can no longer be retrieved (use Manutenzione → Ruota token ("Maintenance → Rotate token")). If no token was generated (existing token kept or no-token choice), the field stays empty: use the existing token or rotate it. Do not put the token in screenshots, chats, files or repositories; HomeCanvas stores it in plaintext in its own configuration.
6. If the host was already installed, `install.json` pre-fills the configuration; a reinstallation/upgrade without a token keeps the existing CA, certificates and token (idempotent). If you change a configuration field after a successful installation, you must run **Installa / aggiorna host** ("Install / update host") (or the verification) again before proceeding.

### 2.5 Public CA on the Pi and opening HomeCanvas

> The widget itself now trusts only the PC certificate pinned by its **Certificate fingerprint (SHA-256)** (checked during the TLS handshake, #57) and does not need the public CA in the Pi trust store. The CA installation below remains available in the wizard for manual `curl` checks from the Pi and for older widget versions; it never weakens the widget's pinning.

The **Installa la CA pubblica sul Raspberry Pi** ("Install the public CA on the Raspberry Pi") page shows:

- the path of the public certificate only, `ca.crt` (from `install.json` or `C:\ProgramData\HomeCanvasPcStats\ca.crt`), the expiry dates and the editor address `http://<IP_PI>:8090`;
- the exact `scp`/`ssh` commands, copyable with **Copia comandi** ("Copy commands") (including the `ssh -t ...` variant when `sudo` requires a terminal) as a fallback;
- the **Installa CA sul Pi (OpenSSH)...** ("Install CA on the Pi (OpenSSH)...") button which, after verifying that the file is a single public certificate (no private key, no `server.crt`/`ca.key`/`server.key`) and after confirmation, opens an interactive PowerShell window and runs the same commands: copies **only** the public `ca.crt` and `tools\install-panel-ca.sh`, then runs the script on the Pi with `ssh -t` to allow for a possible `sudo` password. SSH and `sudo` passwords are typed in the window and are **not saved** by the wizard. `ca.key`, `server.key` and `server.crt` are never transferred.

Expected output in the window (and shown by the wizard at exit code 0): `OK: certificato pubblico CA installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store aggiornato e catena verificata con openssl verify.` ("OK: public CA certificate installed in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store updated and chain verified with openssl verify.") and `HomeCanvas riavviato: homecanvas.service attivo.` ("HomeCanvas restarted: homecanvas.service active."). **At the end the script asks `Premere INVIO per chiudere questa finestra` ("Press ENTER to close this window"): press ENTER in the OpenSSH window to close it and return to the wizard**, which waits until the window is closed. If the user systemd service does not exist, the script prints `riavvio di HomeCanvas saltato` ("HomeCanvas restart skipped"): in that case restart HomeCanvas from **Settings → System → Restart** on the panel or with the SSH command in section 6. On error (password, SSH, `sudo`, network) try again or use the copyable commands. **Aggiorna** ("Refresh") re-reads `ca.crt`/`install.json`; **Apri HomeCanvas** ("Open HomeCanvas") opens `http://<IP_PI>:8090` in the browser. With an external server certificate (`managedCa=false` in `install.json`) the wizard shows a dedicated message and does not generate automatic commands: the CA that signed the external certificate must be installed on the Pi.

### 2.6 Final verification and widget configuration

The **Verifica finale e configurazione HomeCanvas** ("Final verification and HomeCanvas configuration") page shows **Address** and **Token** (masked, with **Copia token** ("Copy token")), the last verification outcome with **Esegui verifica (-Verify)** ("Run verification (-Verify)"), the copyable summary **without token** (**Copia riepilogo** ("Copy summary")) and the steps for HomeCanvas (the exact label in `app-ref` is **Widgets written in Dart**; if the panel uses another language it may appear translated):

1. On the **physical panel**, tap Settings (gear) → Display → Dashboard and enable **Widgets written in Dart** (section 7.1). The editor cannot enable it.
2. Open `http://<IP_PI>:8090` from the browser of a PC or phone on the same network (button **Apri HomeCanvas** ("Open HomeCanvas")) and sign in with the temporary code shown on the panel (section 7.2).
3. Install the widget from the HomeCanvas third-party library: **Add-ons → Third-party libraries → dms1e4/PFMonitor → Add library → Download** on **PC stats** (section 7.8). As an alternative/local fallback, use **Custom widgets → Upload a widget** and upload `exports\dms1e4_pc_stats_custom.dart` (section 7.4).
4. In the Dashboard add a test page, choose **Home lab → PC stats** (section 7.5) and in the Widget panel set **Address** = `https://<IP_PC>:<PORTA>`, **Certificate fingerprint (SHA-256)** (the fingerprint shown by the installer/wizard), **Token** (if the host requires it; paste the one shown by the wizard), then **Save to panel** (section 7.6).
5. Check on the panel that CPU %, GPU % and GPU temperature are shown; CPU temperature is numeric with PawnIO/ACL active or `n/a` with note `cpu_temp_unavailable` without PawnIO, with no false alarm (section 7.7).

### 2.7 Maintenance from the wizard

The **Manutenzione** ("Maintenance") page is available after installation (it requires `install.json` and a configured host) and reuses the existing commands:

| Action | What it runs / effect |
|---|---|
| **Verifica (-Verify)** ("Verify (-Verify)") | `host\install.ps1 -Verify -PanelIp ... -ListenAddress ... -Port ...`; checks service, firewall, PawnIO ACL (`[OK]`/`[WARN]`/`[FAIL]`), certificates/CA and `/v1/health` over HTTPS with TLS verification; no token is printed. |
| **Ruota token (--rotate-token)** ("Rotate token (--rotate-token)") | `HomeCanvasPcStats.exe --rotate-token` (confirmation): generates a new random token, immediately invalidates the previous one without restart and shows it only masked with a copy button; update the tile's **Token** option right away. If the token is not configured, the message says to use `install.ps1 -GenerateToken` or to reinstall with **Genera un nuovo token** ("Generate a new token"). |
| **Rinnova certificato server** ("Renew server certificate") | `install.ps1 ... -RenewCertificate`: renews only the server certificate with the same CA, with no action on the Pi and without changing the token; final verification included. |
| **Ruota CA e certificato (-RotateCa)** ("Rotate CA and certificate (-RotateCa)") | `install.ps1 ... -RotateCa` (confirmation): regenerates the CA and the server certificate. After rotation you must **repeat the installation of the public CA on the Pi** from the CA page (or with the `scp`/`ssh` commands): the wizard offers to open it. Until the Pi's trust store is updated and HomeCanvas restarted, the panel rejects TLS. |
| **Riavvia device PawnIO e servizio** ("Restart PawnIO device and service") | `pnputil /restart-device "ROOT\PAWNIO\0000"` and `Restart-Service HomeCanvasPcStats`; needed if after the ACL the tile still shows CPU temperature `n/a` (`cpu_temp_unavailable`); alternatively restart the PC. If `pnputil` reports that the device is waiting for a system restart from a previous operation, the wizard does not restart the service and instructs you to restart the PC. If the device is not detected, the wizard reports it. |
| **Disinstalla host (uninstall.ps1)** ("Uninstall host (uninstall.ps1)") | `host\uninstall.ps1` (confirmation): removes the service and only the `HomeCanvasPcStats HTTPS` firewall rule, restores the default security descriptor of the PawnIO device (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`) and **does not uninstall PawnIO**. The `-RemoveData` checkbox requires a second explicit, irreversible confirmation: it also deletes `C:\ProgramData\HomeCanvasPcStats` (CA, keys, certificates, configuration and token hash). After removal, follow section 11.3 to remove the public CA from the Pi and section 11.1 for the widget. |

### 2.8 If something goes wrong in the wizard

| Symptom | Action |
|---|---|
| Missing mandatory files / host exe absent | Use the complete 0.1.0 package or publish the host and wizard from the public repository with `host\build.ps1` and `host\build-wizard.ps1` (section 4); verify the package hash (section 3.3). |
| Network not private | Set the profile to `Private` (section 3.1) or run the `Set-NetConnectionProfile` command shown; then **Ricontrolla rete e porta** ("Recheck network and port"). |
| Multiple private IPs / IP not detected | Select in the list the PC IP on the same network as the Pi; if the IP does not appear, check adapter/network or enter the correct IP. |
| Port in use | Close the program using the port or choose another port (and use it in the widget's **Address**). |
| Installation or verification failed | Read `[FAIL]`/`ERRORE:` ("ERROR:") in the verification box and in the sanitized log: the `install.ps1`/`-Verify` messages indicate the command or action (service, firewall, certificates, PawnIO ACL, token/401, port, network). |
| TLS/pin error on the panel (`The PC's certificate doesn't match the fingerprint in this tile's settings...`) | The **Certificate fingerprint (SHA-256)** option is missing/invalid or does not match the PC certificate presented by the host (certificate renewed/rotated, different PC, wrong address/port). | Copy the current PC certificate SHA-256 fingerprint from the installer/wizard (<https://github.com/dms1e4/PFMonitor>), enter it in the tile settings (64 hex characters; colons and spaces are allowed) and **Save to panel**. Check that **Address** is `https://<IP_PC>:<PORTA>`. No CA installation is needed for the widget. |
| OpenSSH not found | Enable OpenSSH Client from Windows Optional Features or run the copyable commands from another PC with OpenSSH. |
| PawnIO verification failed (hash/version/signature/signer) | Do not execute the file: download the official PawnIO 2.2.0 installer from the official source and repeat the verification; other versions require new verification/approval. |
| `cpu.temp` remains unavailable (`n/a` on the tile) after PawnIO | Use Manutenzione → **Riavvia device PawnIO e servizio** ("Maintenance → Restart PawnIO device and service") or restart the PC; check that `-Verify` shows `[OK] ACL device PawnIO...` ("OK: PawnIO device ACL...") (not `[FAIL]`). If `pnputil` reports the device is waiting for a system restart, restart the PC. Without PawnIO, `n/a` is the expected behavior. |
| Need to know whether the service is running in the background | The service shows no icon in the notification area: see section 2.9; a tray indicator is tracked in follow-up #44. |
| Token lost or configuration changed | Use Manutenzione → **Ruota token** ("Maintenance → Rotate token") and update the tile right away; after changing configuration fields, run **Installa / aggiorna host** ("Install / update host") again. |
| Certificates expiring | **Rinnova certificato server** ("Renew server certificate") (no action on the Pi) or **Ruota CA** ("Rotate CA") and then repeat the public CA installation on the Pi. |

For details of the underlying commands, extended troubleshooting and manual uninstallation, refer to sections 3–13.

### 2.9 Background service status

The `HomeCanvasPcStats` service runs in the background as a Windows service and **currently shows no icon in the notification area**: closing the wizard leaves the service running with no visible windows. To verify right away that it is running:

- **Windows Services:** `Win+R` → `services.msc` → entry `HomeCanvasPcStats` with status **In esecuzione** ("Running") (account `NT SERVICE\HomeCanvasPcStats`);
- **PowerShell:** `Get-Service HomeCanvasPcStats` (or `sc.exe query HomeCanvasPcStats` from an administrator PowerShell);
- **Wizard:** **Manutenzione → Verifica (-Verify)** ("Maintenance → Verify (-Verify)") page or the final verification, which check service, firewall, ACL, certificates and `/v1/health`.

The widget on the panel shows a timeout/unreachable-host error if the service is stopped or the PC is off. A status indicator/tray icon in the Windows notification area is tracked as follow-up #44 (not included in #39).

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

   On the PC, `ssh` and `scp` must be available (OpenSSH Client, included in Windows 10/11 or enabled among the Windows optional features).

### 3.2 Software prerequisites

- **Windows PC:** PowerShell 5.1 or later; administrator privileges for the wizard, `install.ps1`, `-Verify` and `uninstall.ps1`. Building the host or wizard from source requires **.NET SDK 10** (`dotnet --version` must report `10.x`); if the package already contains `HomeCanvasPcStats.exe` and `PFMonitor.Setup.exe`, it is not needed.
- **Raspberry Pi:** working HomeCanvas 2.1.1+14; SSH user with `sudo`; `openssl` and `curl` present (the CA script checks for `openssl` and exits with a clear message if missing).
- **Browser:** PC or phone on the same private network, able to open `http://<IP_PI>:8090` (and, for the Custom widget fallback, select the file `dms1e4_pc_stats_custom.dart`).
- **Package/repository files:** if you use the 0.1.0 package `PFMonitor-0.1.0-private.zip`, it must be verified (section 3.3) and extracted into `C:\PFMonitor` (same structure as the repository: root `PFMonitor-0.1.0\`); alternatively use a checkout of the public repository and build host/wizard with sections 4. At least the following must exist:
  - `VERSION`, `SHA256SUMS.txt`, `THIRD-PARTY-NOTICES.md` and `licenses\`;
  - `host\install.ps1`, `host\build.ps1`, `host\build-wizard.ps1`, `host\uninstall.ps1` and the other files in `host\`;
  - `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe` and `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe`;
  - `host\artifacts\packages\HomeCanvasPcStats-0.1.0-win-x64.zip` (self-contained host ZIP, contains `HomeCanvasPcStats.exe`);
  - `tools\install-panel-ca.sh` and `tools\verify-package.ps1`;
  - `exports\dms1e4_pc_stats_custom.dart`.
  The package **does not contain** PawnIO (`PawnIO_setup.exe` or other PawnIO binaries), tokens, private keys or certificates: if these files are present, the package is altered or wrong and must be rejected.

### 3.3 Verify package provenance, version and checksum

The `dms1e4/PFMonitor` repository is **public** under the [MIT License](../LICENSE), but a packaged GitHub release is not published yet (tracked in #42), and there are no automatic updates. Use the 0.1.0 package `PFMonitor-0.1.0-private.zip` provided by the owner, or build host and wizard from the public repository (section 4). **There is no automatic update:** host, wizard and service do not download updates; every new version (including fixes and .NET runtime security patches) must be supplied as a new verified package or built from a verified commit, checked with the new SHA-256 and installed with the wizard or the manual commands. The **checksum detects corruption or tampering** compared with the expected value, but **does not replace trust in provenance**: the hash is only meaningful if the reference value comes from a trustworthy and separate source; host and wizard are not Authenticode-signed by the project. Details and the complete procedure are in [`docs/package.md`](package.md).

1. If the package comes with a `.sha256` file (or with a separately provided SHA-256 value), compute the archive fingerprint and compare it exactly (64 hexadecimal characters; upper/lower case is ignored):

   ```powershell
   Get-FileHash -Algorithm SHA256 .\PFMonitor-0.1.0-private.zip
   Get-Content .\PFMonitor-0.1.0-private.zip.sha256
   ```

   Alternatively with `sha256sum` (Git Bash/Linux): `sha256sum -c PFMonitor-0.1.0-private.zip.sha256`. If there is any difference, **do not extract and do not install**: request the package again from its source/owner or rebuild it from a verified commit.

2. Extract the archive into a new, clean folder (for example `C:\PFMonitor\PFMonitor-0.1.0`), then verify the entire contents with the package script (it does not require administrator privileges and changes nothing):

   ```powershell
   cd C:\PFMonitor\PFMonitor-0.1.0
   powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
   ```

   The script checks `VERSION` (`0.1.0`), all fingerprints in `SHA256SUMS.txt` (including the absence of missing or added files), the presence of host, wizard, host ZIP, scripts, widget, guides and licenses, the absence of PawnIO/secrets/forbidden files, the LF line endings of `tools\install-panel-ca.sh`, `HomeCanvasPcStats.exe --version` (`HomeCanvasPcStats 0.1.0`), the wizard file version (`0.1.0.0`) and the match between `HomeCanvasPcStats.exe` and the executable inside the self-contained ZIP. It prints the version and SHA-256 of host, wizard and host ZIP and ends with `OK: pacchetto PFMonitor 0.1.0 verificato.` ("OK: PFMonitor 0.1.0 package verified."). Alternatively `python3 tools\build_package.py --verify .` verifies the folder or the archive with the same criteria. If there is an error, do not proceed.

3. To check version and hashes of the executables by hand (comparing them with the output of `verify-package.ps1` and with `SHA256SUMS.txt`):

   ```powershell
   .\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe --version
   [System.Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path .\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe)).FileVersion
   Get-FileHash -Algorithm SHA256 .\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe
   Get-FileHash -Algorithm SHA256 .\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe
   Get-FileHash -Algorithm SHA256 .\host\artifacts\packages\HomeCanvasPcStats-0.1.0-win-x64.zip
   ```

   The expected `--version` output is `HomeCanvasPcStats 0.1.0`; the wizard file version is `0.1.0.0`; the hashes must match `SHA256SUMS.txt` and the output of `verify-package.ps1`. The self-contained host ZIP contains a single file `HomeCanvasPcStats.exe` with the same hash as the executable in `host\artifacts\publish\win-x64\`.

### 3.4 PawnIO: separate installation, consent and CPU temperature

CPU temperature requires the third-party driver **PawnIO**. The PFMonitor installer **does not download or install PawnIO** and does not disable HVCI or the driver blocklist. The recommended path for choosing is the wizard (section 2.3); this section remains the manual/fallback reference. Without PawnIO the service works normally and the widget shows:

- CPU %, GPU %, GPU temperature working;
- CPU temperature `n/a` with note `cpu_temp_unavailable · CPU temperature n/a (PawnIO/ACL unavailable).`.

The choice to install PawnIO is up to the user and requires **explicit consent**. The version verified in Phase 0 is **PawnIO 2.2.0** (`PawnIO_setup.exe`), with these reference data:

- SHA-256: `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`
- file version: `2.2.0.0`
- valid Authenticode signature, signer `namazso.eu` (`CN=namazso.eu, O=namazso`), authority `GLOBALTRUST 2015 CODESIGNING 1`.

Procedure if you intend to install PawnIO:

1. Obtain `PawnIO_setup.exe` **only from the official source** of the PawnIO project; do not use third-party copies. Change into the folder containing the file and verify:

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

To also publish the guided Windows wizard (self-contained single-file `win-x64`):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\build-wizard.ps1
```

Expected output:

```text
Pubblicazione wizard completata: C:\PFMonitor\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe
Versione file wizard: 0.1.0.0; SHA-256: <impronta>
```

> English translation: "Wizard publishing completed: C:\PFMonitor\host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe" / "Wizard file version: 0.1.0.0; SHA-256: <impronta>" (`<impronta>` means `<fingerprint>`).

The wizard embeds neither PawnIO nor secrets; when using the package, also verify the hash of `PFMonitor.Setup.exe` supplied by the package/CI. If the package already contains `PFMonitor.Setup.exe`, you do not need to build it.

To prepare the complete 0.1.0 package (sources, host, wizard, self-contained host ZIP, `VERSION`, `SHA256SUMS.txt`, notices/licenses and documentation; currently named `PFMonitor-0.1.0-private.zip` until the release in #42) after publishing host and wizard:

```powershell
python3 tools\build_package.py --out dist
```

The command creates `dist\PFMonitor-0.1.0-private.zip` and `dist\PFMonitor-0.1.0-private.zip.sha256`, automatically verifies the extracted package and prints the version and SHA-256 of host, wizard, host ZIP and archive. `dist\` and `host\artifacts\` must not be committed. More details in [`docs/package.md`](package.md).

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
- `-PanelUser <UTENTE_PI>`: SSH user of the Pi used in the `scp`/`ssh` commands printed in the summary (default `pi`).
- `-GenerateToken`: generates a random token shown **only once** and required on `/v1/health` and `/v1/stats`. It is a recommended additional defense; without this parameter the API does not require a token and the widget's `Token` option stays empty. If the token already exists, omit `-GenerateToken` to keep it.

Expected output (values and dates depend on the network; the token must not be copied here):

```text
Generati CA locale e certificato server con SAN IP:<IP_PC>.
Scadenze certificati: CA <data futura> UTC; server <data futura> UTC.
Nuovo token generato: viene mostrato una sola volta, conservarlo ora.
Token: <TOKEN_GENERATO>
ACL device PawnIO aggiornata: accesso completo solo a SYSTEM, Administrators e NT SERVICE\HomeCanvasPcStats; riavviare il PC se cpu.temp resta n/d.
[OK] Servizio Windows 'HomeCanvasPcStats' in esecuzione con account NT SERVICE\HomeCanvasPcStats.
[OK] Regola firewall 'HomeCanvasPcStats HTTPS' ristretta a TCP/8765, profilo Private, <IP_PC>, IP pannello <IP_PI>.
[OK] ACL device PawnIO ristretta a SYSTEM, Administrators e account del servizio S-1-5-80-....
[OK] Certificati locali validi per <IP_PC>; CA pubblica in C:\ProgramData\HomeCanvasPcStats\ca.crt.
[OK] GET /v1/health su https://<IP_PC>:8765 con verifica TLS e CA: HTTP 200, token accettato, versione 0.1.0.
Verifica post-installazione completata: OK.
Riepilogo installazione HomeCanvasPcStats:
  URL widget (HTTPS): https://<IP_PC>:8765/v1/stats
  Verifica salute: https://<IP_PC>:8765/v1/health
  Pannello autorizzato dal firewall: <IP_PI> (profilo Private, solo TCP/8765)
  Certificato pubblico CA da copiare sul Pi: C:\ProgramData\HomeCanvasPcStats\ca.crt
  Scadenza CA: <data>; scadenza certificato server: <data>
  Comandi per installare la CA sul Pi (eseguire da un altro computer con OpenSSH):
    scp "C:\ProgramData\HomeCanvasPcStats\ca.crt" <UTENTE_PI>@<IP_PI>:/tmp/pfmonitor-ca.crt
    scp "C:\PFMonitor\tools\install-panel-ca.sh" <UTENTE_PI>@<IP_PI>:/tmp/install-panel-ca.sh
    ssh <UTENTE_PI>@<IP_PI> "chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt"
  IP del pannello: mantenere <IP_PI> stabile con una prenotazione DHCP, perche' la regola firewall e' limitata a questo IP.
  ...
Installazione completata.
```

> English translation of the output above: "Local CA and server certificate with SAN IP:<IP_PC> generated. / Certificate expiry: CA <data futura> UTC; server <data futura> UTC. / New token generated: it is shown only once, save it now. / Token: <TOKEN_GENERATO> / PawnIO device ACL updated: full access only to SYSTEM, Administrators and NT SERVICE\HomeCanvasPcStats; restart the PC if cpu.temp remains n/d. / [OK] Windows service 'HomeCanvasPcStats' running under account NT SERVICE\HomeCanvasPcStats. / [OK] Firewall rule 'HomeCanvasPcStats HTTPS' restricted to TCP/8765, Private profile, <IP_PC>, panel IP <IP_PI>. / [OK] PawnIO device ACL restricted to SYSTEM, Administrators and service account S-1-5-80-.... / [OK] Local certificates valid for <IP_PC>; public CA in C:\ProgramData\HomeCanvasPcStats\ca.crt. / [OK] GET /v1/health at https://<IP_PC>:8765 with TLS and CA verification: HTTP 200, token accepted, version 0.1.0. / Post-installation verification completed: OK. / HomeCanvasPcStats installation summary: ... / Installation completed."

Special cases to recognize in the output:

- **PawnIO absent or ACL not yet applied:** instead of the `ACL device PawnIO aggiornata` ("PawnIO device ACL updated") line, the output shows `ATTENZIONE: device PawnIO non rilevato (ROOT\PAWNIO\0000): cpu.temp restera' n/d finche' PawnIO non viene installato separatamente con consenso esplicito e install.ps1 non viene rieseguito per applicare l'ACL.` ("WARNING: PawnIO device not detected (ROOT\PAWNIO\0000): cpu.temp will remain n/d until PawnIO is installed separately with explicit consent and install.ps1 is run again to apply the ACL.") and in verification `[WARN] Device PawnIO non rilevato...` ("WARN: PawnIO device not detected..."). This is normal if you do not install PawnIO; `cpu.temp` remains `n/d`. If PawnIO has just been installed, follow section 3.4.
- **Token:** save `<TOKEN_GENERATO>` in a password manager until it is pasted into the widget (section 7.6). It does not appear in the summary or in log files; on the PC only the salted hash remains in `C:\ProgramData\HomeCanvasPcStats\token.json`.
- **Files and paths:** the public CA certificate is `C:\ProgramData\HomeCanvasPcStats\ca.crt`. In the same folder are `ca.key`, `server.key` and `server.crt`: they are private material with ACLs restricted to SYSTEM/Administrators (the CA key is not readable by the service) and must never be copied to the Pi, into screenshots or into the repository. Transfer only `ca.crt`.
- **Non-private network or multiple IPs:** if the script reports that the network is not `Private`, fix section 3.1; if it cannot determine the PC IP, specify `-ListenAddress <IP_PC>`.
- **Error:** the script terminates with an error and a non-zero exit code; read the `[FAIL]`/`ERRORE` ("FAIL"/"ERROR") message and fix it before proceeding.

### 5.2 Reinstallation, upgrade or ACL application after PawnIO

Run the same command **without** `-GenerateToken`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI>
```

Expected output: `CA locale e certificato server esistenti conservati...` ("Existing local CA and server certificate kept...") (or `Certificato server rinnovato...` ("Server certificate renewed...") if the IP changes or the certificate is expiring), no `Token:` line, `ACL device PawnIO aggiornata...` ("PawnIO device ACL updated...") or `gia' configurata` ("already configured"), verification `HTTP 401 atteso senza token, autenticazione Bearer attiva (token non disponibile in questa verifica).` ("Expected HTTP 401 without token, Bearer authentication active (token not available in this verification).") if the token is required, or `HTTP 200` if it is not, and `Verifica post-installazione completata: OK.` ("Post-installation verification completed: OK.").

Do not use `-GenerateToken` on a routine reinstallation: it replaces the existing token, immediately invalidates the previous one and forces you to update the widget (section 9.3).

### 5.3 Export only the public CA certificate to a convenient path (optional)

The default path `C:\ProgramData\HomeCanvasPcStats\ca.crt` can already be used with `scp`. If you prefer a visible path, for example on the Desktop:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -ExportCaTo C:\Users\<UTENTE_WINDOWS>\Desktop\pfmonitor-ca.crt
```

The summary and `-Verify` use that path. Even in this case **only** the public certificate `ca.crt` is exported.

## 6. Install the public CA on the Raspberry Pi via SSH

**Manual path (fallback, automation and troubleshooting).** The wizard (section 2.5) runs the same commands in a guided OpenSSH window and shows the path of `ca.crt`; the commands below remain the reference and the copyable fallback. The widget itself does not need the CA in the Pi trust store: it pins the PC certificate's SHA-256 fingerprint. Installing the public `ca.crt` below is useful for manual `curl` checks from the Pi (section 6, success check 2) and for older widget versions.

The commands must be run from another computer (typically the Windows PC) with OpenSSH Client. They are the same ones printed in the summary of `install.ps1`; if you used `-ExportCaTo`, replace the path in the first `scp` with the one you chose. Transfer **only** `ca.crt`: the script rejects files containing private keys or non-CA certificates.

```powershell
scp "C:\ProgramData\HomeCanvasPcStats\ca.crt" <UTENTE_PI>@<IP_PI>:/tmp/pfmonitor-ca.crt
scp "C:\PFMonitor\tools\install-panel-ca.sh" <UTENTE_PI>@<IP_PI>:/tmp/install-panel-ca.sh
ssh <UTENTE_PI>@<IP_PI> "chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt"
```

- On the first SSH connection, confirm the server fingerprint and type the Pi user's password.
- If `sudo` on the Pi asks for a password and the remote command has no interactive terminal, use `ssh -t` with the same remote command to be able to type the password:

  ```powershell
  ssh -t <UTENTE_PI>@<IP_PI> "chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt"
  ```

- The script is idempotent: a second run replaces the same file without duplicates.

Expected output (the second run shows `0 added, 0 removed`):

```text
CA pubblica da installare: /tmp/pfmonitor-ca.crt
Impronta SHA-256 CA: <impronta>
Certificato pubblico installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt (root:root 0644).
...
Verifica catena openssl: /usr/local/share/ca-certificates/pfmonitor-host-ca.crt: OK
HomeCanvas riavviato: homecanvas.service attivo.
OK: certificato pubblico CA installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store aggiornato e catena verificata con openssl verify.
```

> English translation: "Public CA to install: /tmp/pfmonitor-ca.crt / CA SHA-256 fingerprint: <impronta> / Public certificate installed in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt (root:root 0644). / ... / openssl chain verification: /usr/local/share/ca-certificates/pfmonitor-host-ca.crt: OK / HomeCanvas restarted: homecanvas.service active. / OK: public CA certificate installed in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store updated and chain verified with openssl verify."

The script installs only the public certificate in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt`, runs `update-ca-certificates`, verifies the chain with `openssl verify` and restarts the user `homecanvas.service` if present and active. If `systemctl` is not available or the user service does not exist, the script reports it: in that case check how HomeCanvas is started on your Pi and restart it (for example **Impostazioni → System → Restart** ("Settings → System → Restart") on the panel or the SSH command with `systemctl --user restart homecanvas.service` in section 10).

Success checks:

1. From the PC, in an administrator PowerShell:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -Verify -PanelIp <IP_PI>
   ```

   Expected output with `[OK]` for service, firewall, PawnIO ACL (or `[WARN]` if the device is not installed), certificates/CA and `/v1/health`, followed by:

   ```text
   Verifica post-installazione completata: OK.
   ```

   > English translation: "Post-installation verification completed: OK."

   With an active token the expected health line is `HTTP 401 atteso senza token, autenticazione Bearer attiva (token non disponibile in questa verifica).` ("Expected HTTP 401 without token, Bearer authentication active (token not available in this verification)."); without token it is `HTTP 200, versione 0.1.0.` ("HTTP 200, version 0.1.0."). On error, `-Verify` exits with code 1 and prints `[FAIL]` lines with the command to run.

2. From the Pi via SSH, verify that the system trust store accepts the host's TLS (without sending the token):

   ```powershell
   ssh <UTENTE_PI>@<IP_PI> "curl -sS -o /dev/null -w 'HTTP=%{http_code}\n' https://<IP_PC>:8765/v1/health"
   ```

   Expected output: `HTTP=401` if the token is required (TLS accepted; only authentication is missing) or `HTTP=200` if the token is not configured. A TLS error (`unable to get local issuer certificate`) indicates that the CA was not installed correctly or that the address does not match the certificate SAN; `HTTP=000` or a timeout indicates a network/firewall/unreachable host issue instead.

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

### 7.3 Choose the path: third-party library (recommended) or single-file Custom widget

| | **Third-party library** (recommended) | **Single-file Custom widget** (local/fallback) |
|---|---|---|
| File/source | public repository `dms1e4/PFMonitor`, index on the `catalogue` branch (`https://raw.githubusercontent.com/dms1e4/PFMonitor/catalogue/index.json`) | `C:\PFMonitor\exports\dms1e4_pc_stats_custom.dart` |
| Where to install | editor → **Add-ons** → **Third-party libraries** → `dms1e4/PFMonitor` → **Add library** → **Download** on **PC stats** | editor → **Custom widgets** → **Upload a widget** |
| Available now? | **Yes**: repository public since #29 and index reachable without authentication | **Yes**, as an alternative/local test |
| Security label | HomeCanvas marks it **Untested - from dms1e4/PFMonitor** and shows the risk warning; requires the **Widgets written in Dart** toggle on the panel | Dart code uploaded manually; requires the toggle on the panel |
| When it is tested | #29 on the real Raspberry Pi and PC | Phase 5–6 (#25/#26/#27) on the real Raspberry Pi |

Both paths lead to the same **PC stats** tile (type `dms1e4_pc_stats`, category **Home lab**). Do not keep both installed at the same time: if the Custom widget is already installed, remove it from the Custom widgets page (wait for the rebuild/restart) before downloading the add-on from the library; otherwise HomeCanvas reports `Downloaded, but not in the app: the panel already has a widget type that it brings.` and leaves the library add-on out of the build. Conversely, before switching to the Custom widget, remove the library add-on from **Add-ons** and wait for the rebuild/restart.

### 7.4 Upload the single-file Custom widget and wait for compilation

1. In the editor click **Custom widgets** (top bar under “Also here”) or open `http://<IP_PI>:8090/widgets` directly. The page shows **Custom widgets**, the **Installed** section and the **＋ Upload a widget** button.
2. Click **＋ Upload a widget** and select the file `exports\dms1e4_pc_stats_custom.dart` (on the PC: `C:\PFMonitor\exports\dms1e4_pc_stats_custom.dart`; if you use the phone, copy the file to the phone first). The file must keep its lowercase name with letters, digits and underscores (`dms1e4_pc_stats_custom.dart`), a single `.dart`, size below 256 KB (about 94 KB). Do not modify it.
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
| **Address** | `https://<IP_PC>:8765` (e.g. `https://192.168.1.213:8765`) | Mandatory. HTTPS only, private IPv4 and explicit port; no path, query or credentials. Do not write `/v1/stats`: the widget adds it itself. The host is distributed in the PFMonitor repository <https://github.com/dms1e4/PFMonitor>; the installer sets up the `HomeCanvasPcStats` Windows service, a firewall rule for the panel IP only, and optionally the third-party PawnIO kernel driver for CPU temperature (separate, explicit consent, hash/version/signature verified; without it CPU temperature shows `n/a`). |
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
   - CPU temperature is numeric if PawnIO is installed and the ACL is active; without PawnIO `n/a` appears with the note `cpu_temp_unavailable · CPU temperature n/a (PawnIO/ACL unavailable).`, with no false alarm;
   - no red error message.
3. If the tile shows an error despite having a valid address and fingerprint, tap **Check connection** on the tile: it runs a request to `GET /v1/health` with the same timeouts, pinned TLS and token and shows for example `Connection OK · host 0.1.0` (or the specific error). The check starts only on tap and does not change polling or cache.
4. If you want to delete the test page: select the page tab, click **Delete page N** and confirm, then **Save to panel**. The widget can also be removed with **Remove widget** in the **Widget** panel.
5. Any tile errors are described in section 10.

### 7.8 Path from the third-party library (recommended)

This path is verified on the real Raspberry Pi and PC (repository public since #29, index `https://raw.githubusercontent.com/dms1e4/PFMonitor/catalogue/index.json` reachable without authentication; evidence in [`docs/fase-6-publication-report.md`](fase-6-publication-report.md)). HomeCanvas reads the index and files from GitHub over HTTPS; no GitHub account or authentication is needed on the panel.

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
- [ ] **Package (#27) or source build:** archive `PFMonitor-0.1.0-private.zip` (when used) with SHA-256 compared with the `.sha256` file/provided value and `tools\verify-package.ps1` ending with `OK: pacchetto PFMonitor 0.1.0 verificato.` ("OK: PFMonitor 0.1.0 package verified."), or host/wizard built from the public repository (section 4); host version `0.1.0`, wizard file version `0.1.0.0`, absence of PawnIO/secrets in the package.
- [ ] **Wizard path (#39):** `PFMonitor.Setup.exe` started with UAC, prerequisites `[OK]` (host/version/SHA-256, scripts, OpenSSH), valid configuration (Pi IP, PC IP, port, SSH user), explicit PawnIO choice — installer verified (hash/version/signature) and installed with confirmation or **Continua senza PawnIO** ("Continue without PawnIO") —, host installation/verification `OK`, token copied once from the masked field and never written to logs/files/summaries, public CA installed on the Pi with `OK:` outcome and HomeCanvas restart (or copyable commands), final verification `OK`, Address/Token pasted into the tile and **Save to panel**.
- [ ] **Manual path (fallback):** package/checksum verified; `HomeCanvasPcStats.exe --version` prints `HomeCanvasPcStats 0.1.0` (or the package version).
- [ ] `install.ps1` ends with `Installazione completata.` ("Installation completed.") and `Verifica post-installazione completata: OK.` ("Post-installation verification completed: OK."); token saved once and in a safe place.
- [ ] `ca.crt` is `C:\ProgramData\HomeCanvasPcStats\ca.crt` (or the `-ExportCaTo` path), transferred as a public-only file to the Pi.
- [ ] `tools\install-panel-ca.sh` ends with `OK: certificato pubblico CA installato...` ("OK: public CA certificate installed...") and `HomeCanvas riavviato: homecanvas.service attivo.` ("HomeCanvas restarted: homecanvas.service active.").
- [ ] `install.ps1 -Verify -PanelIp <IP_PI>` prints all `[OK]` (or `[WARN]` for PawnIO if not installed) and `Verifica post-installazione completata: OK.` ("Post-installation verification completed: OK.").
- [ ] From the Pi, `curl` to `/v1/health` returns `HTTP=401` (with token) or `HTTP=200` (without token), with no TLS errors.
- [ ] **Widgets written in Dart** is enabled on the panel; the **PC stats** add-on is installed from the third-party library `dms1e4/PFMonitor` (or the Custom widget is `built in and running` on the fallback path) and the tile configuration is **Saved**. For library updates, **Update** appears when a newer version is published; **Remove** rebuilds the panel without the add-on.
- The **PC stats** tile on the panel shows CPU and GPU; `cpu.temp` is numeric with PawnIO/ACL or `n/a` with note `cpu_temp_unavailable` without PawnIO. At the recommended 3×3 size and in extreme wide/short (e.g. 6×2) and narrow/tall (e.g. 2×6) combinations, percentages and temperatures remain readable without overflow or clipping; wide tiles show CPU and GPU side by side. To adjust sizes, besides resizing the tile, **Text size** from the web dashboard has been used/is recommended (tile editor → Widget panel → Save to panel).
- [ ] The tile has a valid **Certificate fingerprint (SHA-256)** matching the PC certificate; the widget shows no TLS/pin error.
- [ ] No token, private key, password or private certificate in screenshots, logs, issues or repositories.

## 9. Maintenance: updates, IPs, tokens and certificates

### 9.1 Updating the host or the widget

- **No automatic update:** host, wizard and service do not check for or download updates. Every new version (fixes, security patches of the self-contained .NET runtime, updates to LibreHardwareMonitorLib) arrives as a new verified package or as source from a verified commit, with a new `VERSION` and new `SHA256SUMS.txt`/`.sha256` when packaged. The widget is updated by HomeCanvas from the third-party library `dms1e4/PFMonitor` when a newer `addon.json` version is published in the index.
- **Host:** verify the new package with the SHA-256 and `tools\verify-package.ps1` (section 3.3) and replace the package folder with the new one (for example in a new folder `C:\PFMonitor\PFMonitor-<nuova versione>`); run `host\build.ps1` and/or `host\build-wizard.ps1` if you build from source; rerun `install.ps1` as administrator **without** `-GenerateToken` (section 5.2) or the wizard from the new folder (**Installa o aggiorna host** ("Install or update host") page, without ticking **Genera un nuovo token** ("Generate a new token") if the token already exists). Existing CA, server certificate and token are kept if valid. The self-contained distribution does not automatically receive .NET runtime patches.
- **Widget:** in the editor open **Add-ons**, refresh with **Look again** if needed, click **Update** on the **PC stats** card when a newer version is shown, and wait for the rebuild/restart. On the Custom widget fallback path, upload the new `exports\dms1e4_pc_stats_custom.dart` from the **Custom widgets** page with the same name (it replaces the installed version and recompiles the panel). Host and widget must remain compatible with schema `1`.

### 9.2 Changing the PC or Pi IP address

- **The PC IP changes (`<IP_PC>`):** update the DHCP reservation on the router; in an administrator PowerShell run

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <NUOVO_IP_PC> -PanelUser <UTENTE_PI>
  ```

  The script updates the firewall and the server certificate with the new SAN using the same CA (`Certificato server rinnovato...; nessuna azione richiesta sul Pi.`, i.e. "Server certificate renewed...; no action required on the Pi."). In the editor update the tile's **Address** to `https://<NUOVO_IP_PC>:8765` and **Save to panel**. The Pi's trust store does not need to be touched because the CA is the same.

- **The Pi IP changes (`<IP_PI>`):** update the DHCP reservation on the router; in an administrator PowerShell run

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <NUOVO_IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI>
  ```

  The firewall rule is updated; CA and server certificate stay unchanged and the widget address does not change (it keeps contacting the PC). Verify with `-Verify -PanelIp <NUOVO_IP_PI>`. Subsequent `scp`/`ssh` commands will use the new Pi IP.

### 9.3 Token: rotation or lost token

- If the token has been lost or is suspected of being exposed, from an **administrator PowerShell** on the PC (or from the wizard: **Manutenzione → Ruota token** ("Maintenance → Rotate token"), which shows the new token only masked with a copy button):

  ```powershell
  & 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' --rotate-token
  ```

  The command generates a new random token, shows it **only once** and immediately invalidates the previous one without restarting the service. Do not disable authentication by editing or deleting `token.json` by hand: the service is fail-closed and may refuse to start or reply `500`.
- Update the tile's **Token** option in the editor right away with the new value and **Save to panel**. Verify with the tile or with **Check connection** on the tile (`Connection OK · host 0.1.0`).
- If the token was never configured, `--rotate-token` replies `Token non configurato: usare install.ps1 -GenerateToken.` ("Token not configured: use install.ps1 -GenerateToken."): in that case run `install.ps1` with `-GenerateToken` to enable it and update the widget.
- Reinstalling without `-GenerateToken` keeps the existing token but does not print it again; to recover a lost token you need `--rotate-token`.

### 9.4 Certificate renewal and rotation

- Default expirations: **local CA 3650 days**, **server certificate 397 days**. Expirations appear in the `install.ps1` summary and in `-Verify`.
- **Renewal of the server certificate only** (same CA, no action on the Pi; from the wizard: **Manutenzione → Rinnova certificato server** ("Maintenance → Renew server certificate")): automatic if the certificate expires within 30 days or if the PC IP/SAN changes; it can be forced with:

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -RenewCertificate
  ```

  Expected output: `Certificato server rinnovato con la CA locale esistente...; nessuna azione richiesta sul Pi.` ("Server certificate renewed with the existing local CA...; no action required on the Pi.") and `OK` verification. There is no need to copy `ca.crt` to the Pi again. **The renewed leaf certificate has a new SHA-256 fingerprint**: updating the tile's **Certificate fingerprint (SHA-256)** from the installer/wizard is required for the widget to keep connecting.

- **Rotation of CA + server certificate** (automatic if the CA expires within 90 days or is invalid; or forced; from the wizard: **Manutenzione → Ruota CA e certificato** ("Maintenance → Rotate CA and certificate"), then repeat the CA on the Pi from the dedicated page):

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\host\install.ps1 -PanelIp <IP_PI> -ListenAddress <IP_PC> -PanelUser <UTENTE_PI> -RotateCa
  ```

  After rotation, **rerun the `scp`/`ssh` commands from section 6** with the new `ca.crt` printed in the summary (needed for manual `curl` checks; not by the widget): the Pi script replaces the public certificate, updates the trust store and restarts HomeCanvas. Then verify from the Pi with `curl` and from the PC with `-Verify`, and **update the tile's Certificate fingerprint (SHA-256)** to the new PC certificate fingerprint shown by the installer/wizard so the pinned widget keeps connecting.

- Always transfer only `ca.crt`: `ca.key`, `server.key` and `server.crt` stay on the PC and must not be copied or shared.

## 10. Troubleshooting

| Symptom | Probable cause | Verified solution |
|---|---|---|
| The tile shows `The PC's certificate doesn't match the fingerprint in this tile's settings. Copy the SHA-256 fingerprint shown by install.ps1 or the PFMonitor wizard at https://github.com/dms1e4/PFMonitor.` | The **Certificate fingerprint (SHA-256)** option is missing/invalid, or it does not match the leaf certificate presented by the host (certificate renewed/rotated, wrong PC address/port, or an impostor on the network). | Check **Address** = `https://<IP_PC>:8765` and paste the current PC certificate SHA-256 fingerprint from the installer/wizard (PFMonitor repository <https://github.com/dms1e4/PFMonitor>); uppercase/lowercase, colons and spaces are accepted. If the certificate was renewed or rotated, read its new fingerprint and update the tile. The widget rejects the handshake before sending any request or token; no CA installation is needed on the Pi. |
| Missing/invalid certificate fingerprint message (`Certificate fingerprint missing...` / `Invalid certificate fingerprint...`) | The **Certificate fingerprint (SHA-256)** option is empty or not 64 hexadecimal characters (after ignoring colons and spaces). | Copy the 64-character SHA-256 fingerprint shown by the installer/wizard into the tile settings and **Save to panel**. No network request is made until it is valid. |
| The tile shows `Wrong or missing token (401): enter it in the tile's settings or generate a new one with --rotate-token from the PFMonitor repository.` | Token missing or wrong in the tile, token rotated, token generated twice. | Open the tile settings in the editor, paste the current token in the **Token** option (or leave it empty if the host does not require a token) and **Save to panel**. If the token is lost, run `--rotate-token` (section 9.3) and update the tile. |
| `--rotate-token` replies `Token non configurato: usare install.ps1 -GenerateToken.` ("Token not configured: use install.ps1 -GenerateToken.") | The host was installed without a token. | Run `install.ps1 ... -GenerateToken` as administrator, save the token shown only once and enter it in the tile. Do not edit `token.json` by hand. |
| The tile shows `Host unreachable: check that the PC is on, the address and the firewall rule for the PFMonitor host at https://github.com/dms1e4/PFMonitor.` or `Timed out: check that the PC is on and connected to the same network.` | PC off/suspended, IP changed, PC network set to `Public`, firewall/rule not updated, Pi and PC not on the same private network. | Verify that the PC is on and connected to the same network; run `install.ps1 -Verify -PanelIp <IP_PI>` (shows `[FAIL]` with the command to run). If the Pi IP changed, run 9.2 with the new `-PanelIp`; if the PC IP changed, run 9.2 with the new `-ListenAddress` and update **Address**. Check that the profile is `Private` (3.1). Do not open the firewall to the subnet or add port forwarding. |
| The firewall blocks another LAN device (phone, another PC) | **Expected** behavior: the rule accepts only the exact IP of the Pi. | No action: do not broaden the rule. Just verify that `-Verify` reports the exact IP of the panel. |
| The tile shows `Unsupported schema: update the host and widget from https://github.com/dms1e4/PFMonitor to the latest version.` | Host and widget have incompatible versions or the host exposes a schema other than `1`. | Update host (section 9.1) and widget from the same package; `--version` must match the expected version and `/v1/health` must report the version; reload the updated Custom widget and save. |
| The tile shows `Invalid response: check the host address and version from https://github.com/dms1e4/PFMonitor.` or `Unexpected response (HTTP ...): check the host address and version.` | Address with wrong path/port, host not updated, response incompatible with schema 1. | Check **Address** = `https://<IP_PC>:8765` without `/v1/stats`, port or path; update host and widget; run `-Verify`. The service exposes only `/v1/health` and `/v1/stats` over HTTPS. |
| CPU temperature `n/a` with note `cpu_temp_unavailable · CPU temperature n/a (PawnIO/ACL unavailable).` | PawnIO not installed (legitimate choice), ACL not applied, or device has not yet re-read the ACL after installation. | With consent: follow section 3.4 (hash/signature verification, PawnIO installation, `install.ps1` without `-GenerateToken`, then `pnputil /restart-device "ROOT\PAWNIO\0000"` + `Restart-Service HomeCanvasPcStats` or PC restart). `install.ps1 -Verify` must show `[OK] ACL device PawnIO...` ("OK: PawnIO device ACL..."); if the device is missing it shows `[WARN]`. Without PawnIO, `n/a` is the expected behavior and the other metrics work. |
| GPU or CPU % show `n/a` | Sensor/driver unavailable; CPU usage may be `null` on the first reading after start/wake (baseline); GPU usage may use the PDH fallback. On systems with more than 64 processors the host returns `cpu_usage_unavailable`. | Wait for the next sample; check drivers/hardware and `HomeCanvasPcStats.exe --once` on the PC. Values depend on hardware and drivers; a `null` metric does not invalidate the others. Do not elevate the service or change the ACL for this. |
| The widget shows **Address** missing/invalid (`Open the tile's settings and enter the PC's HTTPS address...` / `Invalid address...`) | **Address** option empty or non-compliant (HTTP, non-private IP, missing port, path/query). | Set `https://<IP_PC>:8765` (HTTPS, private IPv4, explicit port, no `/v1/stats`) and **Save to panel**. |
| `install.ps1` stops with `La rete di ... non e' impostata come Privata` ("The network of ... is not set to Private") | Windows network profile `Public`. | Set the profile to `Private` (section 3.1) and rerun `install.ps1`. |
| `install.ps1` cannot determine the PC IP or the certificate does not match | Multiple active private IPv4 addresses or changed IP. | Specify `-ListenAddress <IP_PC>` and/or rerun `install.ps1` with the new IP (9.2). |
| `tools/install-panel-ca.sh` rejects the file (`contiene una chiave privata`, `non e' una CA`, `scaduta`, i.e. "contains a private key", "is not a CA", "expired") | `ca.key`/`server.key` or a non-CA certificate was copied; CA expired. | Copy only `C:\ProgramData\HomeCanvasPcStats\ca.crt` (section 6). If the CA has expired, run `-RotateCa` on the PC and copy the new `ca.crt` again. Do not try to force the trust store by hand. |
| Custom widget upload: red message `Widgets written in Dart are switched off...` or add-on not installed | Dart toggle off on the panel. | Enable it physically on the panel (section 7.1) and reload/try again. The editor cannot enable it. |
| Upload fails with a parse/compile error or file rejected | Modified/truncated file, invalid name or build already running (`A build is already running.`). | Use the intact file from the package, name `dms1e4_pc_stats_custom.dart`, size < 256 KB; wait for the running build to finish and upload again. The panel keeps the previous build on error. |
| Add-ons → Third-party libraries: `dms1e4/PFMonitor` shows `could not be read` | Typo in the repository name, Pi without access to `raw.githubusercontent.com`/GitHub (DNS, firewall, offline), or GitHub temporarily unavailable. HomeCanvas reads the public index without authentication. | Check the exact spelling `dms1e4/PFMonitor`, the Pi's Internet access to `https://raw.githubusercontent.com/dms1e4/PFMonitor/catalogue/index.json`, and click **Look again**. Do not proxy or bypass TLS. As a fallback, use the Custom widget (section 7.4). |
| Add-on downloaded from the library but not present in the app (`leftOut`) | `Widgets written in Dart` off (`code`), type `dms1e4_pc_stats` already provided by the installed Custom widget (`taken`), or waiting for the next build (`waiting`). | Enable the toggle on the panel (section 7.1); remove the Custom widget from **Custom widgets** and wait for the rebuild, or download/compile the add-on again; if it is waiting, wait for the running build to finish. |
| **PC stats** card shows no **Update** button after a new version was announced | The panel still has the cached library index (five minutes) or the installed version already equals the index version. | Click **Look again** on the Add-ons page or reload; verify the version on the card. Updates are installed only when the index offers a higher `version`. |
| Certificate or CA expiring | Expiry warning in runs/verification (server < 30 days, CA < 90 days). | Run `-RenewCertificate` for the server only (no action on the Pi) or `-RotateCa` for CA+server (then copy `ca.crt` to the Pi again with section 6). Verify with `-Verify`. |
| Is the token visible in the editor? | HomeCanvas masks the field like a password but stores the value in plaintext in its configuration; it is not encryption. | Do not take screenshots of the tile settings with the token; do not share the HomeCanvas configuration file; if in doubt run `--rotate-token` and update the tile (section 9.3). |
| `verify-package.ps1` reports a SHA-256 mismatch or an added/missing file | Corrupted or modified archive, incomplete extraction, or foreign files copied into the package folder. | Do not install: extract the verified archive again into a clean folder and rerun `tools\verify-package.ps1`; if the archive does not match the value provided by the owner, request it again (section 3.3). |
| The wizard cannot find the package or reports missing mandatory files | Only the executable or an incomplete folder was extracted; the wizard must be started from the complete package (or with `--root`). | Extract the whole `PFMonitor-0.1.0-private.zip`, verify it with `tools\verify-package.ps1` and start `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` from the extracted folder. |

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

It removes only the `HomeCanvasPcStats` service, the `HomeCanvasPcStats HTTPS` firewall rule and the installed executable, and **restores the default security descriptor of the PawnIO device** (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`, full access for SYSTEM and Administrators) by removing the service account ACE. **It does not uninstall PawnIO** and does not touch other rules or services. Without `-RemoveData` the data in `C:\ProgramData\HomeCanvasPcStats\` (configuration, certificates/CA, token hash) remain on the PC.

To also remove all data (irreversible operation: the token cannot be recovered and the CA/private key are deleted):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\host\uninstall.ps1 -RemoveData
```

Expected output: a line about the PawnIO ACL (`ripristinata`, `gia' ...`, or `Device PawnIO non rilevato`, i.e. "restored", "already ...", or "PawnIO device not detected") and `Servizio e regola firewall rimossi; ACL del device PawnIO ripristinata. Dati lasciati in C:\ProgramData\HomeCanvasPcStats (usare -RemoveData per rimuoverli). PawnIO non e' stato disinstallato.` ("Service and firewall rule removed; PawnIO device ACL restored. Data left in C:\ProgramData\HomeCanvasPcStats (use -RemoveData to remove them). PawnIO was not uninstalled.") (or the variant with `Servizio, regola firewall e dati rimossi...`, i.e. "Service, firewall rule and data removed..."). If PawnIO is no longer needed, uninstall it separately from the Windows Apps settings; it is not required by this procedure.

### 11.3 Remove the public CA from the Raspberry Pi

Only if you will no longer use the host (the CA is public, but it is good practice not to leave trust certificates that are no longer needed). From a PC with OpenSSH, via SSH:

```powershell
ssh <UTENTE_PI>@<IP_PI> "sudo rm -f /usr/local/share/ca-certificates/pfmonitor-host-ca.crt && sudo update-ca-certificates --fresh"
ssh <UTENTE_PI>@<IP_PI> "rm -f /tmp/pfmonitor-ca.crt /tmp/install-panel-ca.sh"
ssh <UTENTE_PI>@<IP_PI> 'XDG_RUNTIME_DIR=/run/user/$(id -u) systemctl --user restart homecanvas.service'
```

(If `sudo` asks for a password and there is no interactive terminal, use `ssh -t` on the first command.) After removal, a `curl` from the Pi to the host without the CA would fail with `unable to get local issuer certificate`, as expected. Alternatively restart the panel from **Settings → System → Restart**.

### 11.4 Restore or reinstall

- If you reinstall without `-RemoveData`, the existing files in `C:\ProgramData\HomeCanvasPcStats\` are kept: valid CA/certificate stay unchanged, the existing token is still required but is not printed again (if you do not remember it, use `--rotate-token`; to start over without a token, run `uninstall.ps1 -RemoveData` and reinstall without `-GenerateToken`). If the CA on the Pi was removed, copy `ca.crt` again with section 6.
- If you reinstall after `-RemoveData`, a new CA/certificate is generated and, with `-GenerateToken`, a new token: if you use the manual CA checks, rerun `tools/install-panel-ca.sh` on the Pi with the new `ca.crt`; the widget needs the new **Certificate fingerprint (SHA-256)**, **Address** and **Token** in the tile.
- The installation is idempotent: two consecutive runs of `install.ps1` without `-GenerateToken` keep valid files byte-for-byte (including `install.json`) and the PawnIO ACL is reapplied only if non-compliant.

### 11.5 Restore from a clean package

If the PC was formatted, the host was removed accidentally or you want to start from a clean state:

1. Obtain `PFMonitor-0.1.0-private.zip` (or build host and wizard from a verified commit of the public repository, section 4), verify the archive checksum and `tools\verify-package.ps1` after extracting into a new folder (section 3.3).
2. If the host is still installed on this PC, uninstall it with the wizard (**Manutenzione → Disinstalla host**, i.e. "Maintenance → Uninstall host") or with `host\uninstall.ps1` (with `-RemoveData` only if you also want to delete CA, keys, configuration and token hash; the operation is irreversible, section 11.2).
3. Run the wizard from the new package folder (section 2) or `host\install.ps1` as administrator (section 5.1). If you start from scratch or after `-RemoveData`, a new CA is generated and, with `-GenerateToken`, a new token: if you use the manual CA checks, install the new public `ca.crt` on the Pi (section 6); update **Address**, **Certificate fingerprint (SHA-256)** and **Token** of the tile (section 7.6).
4. If you reinstall without `-RemoveData` and the existing data is valid, CA/certificates/token are kept; the summary shows the path of the current `ca.crt`. If the Pi no longer has the public CA (for example after reinstalling the Pi system), copy `ca.crt` again with section 6 for manual `curl` checks; the existing token is not printed again (if lost use `--rotate-token`, section 9.3). The widget keeps working with its pinned certificate fingerprint as long as the certificate is unchanged.
5. Verify with `host\install.ps1 -Verify -PanelIp <IP_PI>` (section 6), with `curl` from the Pi, with the wizard (**Manutenzione → Verifica**, i.e. "Maintenance → Verify") and from the panel. References: [`docs/package.md`](package.md) and [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md).

## 12. Security and limits

- **Token:** it is an optional additional defense. HomeCanvas masks it in the editor but **stores it in plaintext** in its own configuration on the Pi; it must never be put in URLs, logs, screenshots, issues, chats or repositories. On the PC it is stored only as a salted hash (`token.json`, restricted ACL); the installer and `--rotate-token` do not write it to summary files or logs. After a rotation the previous token is rejected immediately, without restart.
- **Third-party Dart:** HomeCanvas marks add-ons from third-party libraries as **Untested** and warns that installed Dart code runs on the panel with the panel user's privileges and can read the panel's settings and keys. Only add libraries you trust. The Custom widget is also Dart code and requires the **Widgets written in Dart** toggle enabled on the panel; upload only the intact file from the package and use the toggle only when needed.
- **No shortcuts:** no HTTP fallback, no TLS verification bypass, no firewall rule open to the subnet, no port forwarding, no `LocalSystem` or administrator account for the service. The widget trusts only the PC leaf certificate whose SHA-256 fingerprint matches the tile's **Certificate fingerprint (SHA-256)**, verified during the TLS handshake before any request or bearer token is sent (`SecurityContext(withTrustedRoots: false)` + `badCertificateCallback` checking host, port and SHA-256; no system trust store fallback, no `validateCertificate`). The service runs as the non-administrator virtual account `NT SERVICE\HomeCanvasPcStats`; it can call only `GET /v1/health` and `GET /v1/stats` over TLS 1.2/1.3 on the LAN.
- **PawnIO:** separate installation with explicit consent and hash/signature verification. The ACL of the `ROOT\PAWNIO\0000` device is a derogation limited to that device only and to the service account SID only (in addition to SYSTEM/Administrators); no ACE for interactive users/`Users`/`Everyone`/`Authenticated Users`/`INTERACTIVE`. HVCI and the driver blocklist remain active; `uninstall.ps1` restores the default security descriptor.
- **Keys and certificates:** only the public certificate `ca.crt` goes on the Pi (for optional manual `curl` checks; the widget itself uses the pinned PC certificate fingerprint). `ca.key` (CA private key) and `server.key` stay on the PC with SYSTEM/Administrators-only ACLs and are not readable by the service; do not commit or share them. The CA private key is never used by the service. The widget never installs anything on the panel and rejects any PC certificate whose leaf SHA-256 does not match **Certificate fingerprint (SHA-256)** during the TLS handshake.
- **HomeCanvas editor:** port `8090` is intended for the local network and must not be exposed to the Internet. Access requires a code shown on the panel; the browser stays signed in for one year. Use **Sign out everywhere** if you use a shared device.
- **Windows wizard (#39):** `PFMonitor.Setup.exe` requires UAC elevation but reuses `host\install.ps1`, `Installer*.ps1`, `InstallerVerify.ps1`, `host\uninstall.ps1` and `tools\install-panel-ca.sh` without duplicating or relaxing the security rules. It downloads nothing and does not include PawnIO: any `PawnIO_setup.exe` is selected by the user, verified (SHA-256 hash, file version, Authenticode signature `namazso.eu`) and explicitly confirmed before execution; the wizard does not modify HVCI or the driver blocklist. The token stays only in memory, shown masked with a copy button, never written to logs/files/summaries; SSH/sudo passwords are typed in the OpenSSH window and not saved; the temporary helper script contains only public paths/IP/user and is deleted; only the public `ca.crt` and `tools/install-panel-ca.sh` are transferred to the Pi (never `ca.key`/`server.key`/`server.crt`). The guided download of PawnIO from the official repository is tracked as follow-up #43 (only after explicit consent and with mandatory hash/version/signature verification). The wizard's graphical and UX restyling is tracked as follow-up #45.
- **Background service:** the service shows no icon in the notification area; status is checked from Windows Services, `Get-Service HomeCanvasPcStats` or the wizard (section 2.9). A tray indicator is tracked as follow-up #44.
- **Repository and package:** `dms1e4/PFMonitor` is a **public** repository under the [MIT License](../LICENSE); the widget is installable from the HomeCanvas third-party library `dms1e4/PFMonitor` (marked **Untested** by HomeCanvas) as verified in #29. No GitHub release has been published yet (tracked in #42) and no HomeCanvas catalogue PR is opened without separate explicit user approval. The 0.1.0 package `PFMonitor-0.1.0-private.zip` contains sources, host, wizard, self-contained host ZIP, `VERSION`, `SHA256SUMS.txt`, notices/licenses and documentation, but **does not contain PawnIO** or secrets (`ca.key`, `server.key`, `server.crt`, `ca.crt`, tokens, configurations). Checksum verification is described in [`docs/package.md`](package.md): it detects corruption/tampering compared with the reference value but does not replace trust in provenance. There is no automatic update.

## 13. References

- [`README.md`](../README.md) — overview, real proof and quick-start path.
- [`docs/development.md`](development.md) — repository layout, implementation details, local checks and project evidence.
- [`docs/package.md`](package.md) — 0.1.0 package `PFMonitor-0.1.0-private.zip`: contents, creation, verification, installation and restore.
- [`docs/fase-6-package-report.md`](fase-6-package-report.md) — evidence of the preparation and verification of the 0.1.0 package (#27).
- [`docs/fase-6-publication-report.md`](fase-6-publication-report.md) — public repository, MIT license and HomeCanvas third-party library verification evidence (#29).
- [`LICENSE`](../LICENSE) — PFMonitor MIT License.
- [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) — third-party notices/licenses and PawnIO references (not included in the package).
- [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md) — end-to-end validation on real PC and Pi (#26).
- [`docs/fase-5-wizard-report.md`](fase-5-wizard-report.md) — implementation, automated tests and manual verification of the guided Windows wizard (#39).
- [`docs/api.md`](api.md) — schema 1 API contract, errors and HTTPS fake host.
- [`PIANO_PC_STATS.md`](../PIANO_PC_STATS.md) — project decisions, phases and acceptance criteria.
- [`docs/fase-3-setup-report.md`](fase-3-setup-report.md) — real verification of CA, `install.ps1`, `-Verify` and `tools/install-panel-ca.sh`.
- [`docs/fase-3-pawnio-acl-report.md`](fase-3-pawnio-acl-report.md) — real verification of PawnIO ACL and CPU temperature.
- [`docs/fase-4-onboarding-report.md`](fase-4-onboarding-report.md) — widget messages and single-file Custom widget export.
- [`docs/fase-4-report.md`](fase-4-report.md) — widget, cache, states and HTTPS fake host.
