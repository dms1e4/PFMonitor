# Phase 5 Report — Guided Windows wizard (#39)

- **Date:** 20/12/2026
- **Issue:** #39 — guided Windows wizard for host installation, public CA on the Pi and PawnIO choice
- **Branch:** `fase-5/wizard-installazione-windows`
- **Status:** implementation, automated tests, self-contained publishing, guide and documentation completed; **manual end-to-end verification performed on 20/12/2026 on real Windows PC and Raspberry Pi** with clean installation, CA on the Pi via OpenSSH, Custom widget, maintenance and uninstall/reinstall. UI fix arising from the manual test (token text no longer truncated) included. Only documented environmental limitation: the visual test on the panel with PawnIO disabled/absent requires a PC reboot (device pending reboot for a previous operation), tracked for #26; the host in that state was verified with `--once` (`cpu.temp: null`, `cpu_temp_unavailable`). Follow-ups #43 (guided PawnIO download) and #44 (tray icon/background status). No secret was transcribed.

## 1. Goal and maintained constraints

The wizard is the main path for the PC side: it guides prerequisites, private network/IP, port, SSH user, PawnIO choice, host installation/upgrade, public CA on the Pi via OpenSSH, final verification, HomeCanvas steps and maintenance. It reuses the already verified scripts (`host/install.ps1`, `host/InstallerCommon.ps1`, `host/InstallerCertificates.ps1`, `host/InstallerPawnio.ps1`, `host/InstallerVerify.ps1`, `host/uninstall.ps1`, `tools/install-panel-ca.sh`) invoking them without copying their logic and without loosening guarantees:

- HTTPS only with TLS verification; no HTTP fallback, TLS bypass or port forwarding;
- firewall restricted to TCP/port/program/Private profile/exact IP of the Pi; no opening to the subnet;
- service with non-administrator virtual account `NT SERVICE\HomeCanvasPcStats`; no `LocalSystem`;
- PawnIO ACL limited to the `ROOT\PAWNIO\0000` device only and to the service account SID, with restore on uninstall; no change to HVCI or driver blocklist;
- no download or inclusion of PawnIO: the user chooses the official installer, the wizard verifies SHA-256 hash, file version and Authenticode signature, asks for explicit confirmation and offers the alternative without PawnIO (`cpu.temp: n/d`/`cpu_temp_unavailable`);
- token shown only once masked with a copy button, kept only in memory, never written to logs/files/summaries; SSH/sudo password typed in the interactive OpenSSH window and not saved; toward the Pi only public `ca.crt` and `tools/install-panel-ca.sh`.

## 2. Changes

- `host/PFMonitor.Setup.Core/` (`net10.0`, testable on Linux too):
  - `InputValidation.cs`: same rules as `install.ps1` for private IPv4, port 1–65535, SSH user and distinct addresses.
  - `NetworkPreflight.cs`: non-private network with actionable `Set-NetConnectionProfile` command, multiple/inactive private IPs, port in use.
  - `OutputParser.cs`: interpretation of `install.ps1`, `-Verify`, `uninstall.ps1`, `--rotate-token` and CA output; recognition of `[OK]`/`[WARN]`/`[FAIL]`/`ERRORE:` (`ERRORE:` = “ERROR:”); single extraction of the token and sanitization of lines, errors and logs; removal of PowerShell noise.
  - `TokenVault.cs`: in-memory custody of the token, masking, copy only on explicit action, no `ToString`/file.
  - `PackageLocator.cs` / `SetupPaths`: package root search from the executable/current folder, required/optional files, standard paths, parsing of `install.json`, guard allowing only one public PEM certificate (rejects `ca.key`, `server.key`, `server.crt`, private keys, multiple files).
  - `CommandBuilder.cs`: construction of the arguments for `install.ps1`/`-Verify`/`-RenewCertificate`/`-RotateCa`/`uninstall.ps1`/`--rotate-token`, `pnputil`/`Restart-Service` commands, exact `scp`/`ssh` commands with `ssh -t`, temporary ASCII console script for OpenSSH (only public paths/IP/user, no secrets).
  - `PawnIoPolicy.cs` / `SummaryBuilder.cs`: official PawnIO/LibreHardwareMonitor references, Phase 0 verified data (2.2.0, SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version `2.2.0.0`, signature `namazso.eu`), non-alarmist explanation, alternative without PawnIO, HomeCanvas texts without token.
- `host/PFMonitor.Setup/` (`net10.0-windows`, WinForms, `PFMonitor.Setup.exe` self-contained single-file, manifest `requireAdministrator`):
  - `WindowsProbe.cs`: detection of private IPs/network profiles, port usage (distinguishing its own service), host/service state, host hash/version, reading of the Authenticode signature via `Get-AuthenticodeSignature` only on the file chosen by the user, running the installer only after verification and confirmation, opening the browser.
  - `ProcessRunner.cs`: execution of PowerShell/PnPutil/service with UTF-8 output captured in memory; separate console window for interactive OpenSSH.
  - `WizardForm.cs`: guided pages in Italian — prerequisites, configuration with preflight, PawnIO choice with official links/verification/confirmation, host installation/verification with Address and masked copyable Token, public CA on the Pi with public path and fallback commands + OpenSSH action, final verification/HomeCanvas steps, maintenance (`-Verify`, `--rotate-token`, `-RenewCertificate`, `-RotateCa`, device/service restart, `uninstall.ps1` with `-RemoveData` and double confirmation). All displayed output is sanitized with `TokenVault.Redact`.
  - UI fix after the manual test (20/12/2026): the token hints on the installation, final verification and maintenance pages were truncated on the right; moved to full width below the Token field with tests that measure the longest text (`TextRenderer.MeasureText`) and fail if cut off.
- `host/build-wizard.ps1`: self-contained single-file `win-x64` publishing of the wizard with printing of file version and SHA-256.
- Tests:
  - `host/PFMonitor.Setup.Core.Tests/`: 64 tests on validation, preflight, parsing of output/errors/token, `TokenVault`, install/verify/renew/rotate/uninstall commands, CA commands (public files only, no private key, `ssh -t`), PawnIO policy, summary without token, path locator, `install.json`, CA guard.
  - `host/PFMonitor.Setup.Tests/` (`net10.0-windows`): 7 tests on the Windows probe (network snapshot, Authenticode hash/signature, port in use, package inspection) and STA form construction, including the anti-truncation check of token hints after the UI fix.
  - `host/tests/installer-scripts.tests.ps1`: added syntax check of `build-wizard.ps1` and static wizard test (project, UAC manifest, command reuse, no download/`LocalSystem`/transcription, token never written/printed, no PawnIO artifact in the package).
- CI `.github/workflows/check.yml`: wizard Core tests in the `core` job; Core tests on Windows, wizard probe/form tests and single-file wizard publishing in the `host` job.
- Documentation: `docs/install.md` updated with the wizard path as the main one (section 2) and manual commands as fallback (sections 3–6, 9, 11, 12); `README.md` updated with status, structure, verification commands, wizard usage and security.

## 3. Automated checks performed locally (20/12/2026)

| Check | Result |
|---|---|
| `dotnet test host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj -c Release` | **64/64 PASS** |
| `dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release` | **7/7 PASS** |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **19/19 PASS** |
| `dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release` | **PASS** (unchanged) |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release` | **PASS** (unchanged) |
| `dotnet build host/PFMonitor.Setup/PFMonitor.Setup.csproj -c Release` | **PASS**, 0 warnings/errors |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1` | **PASS**, a single self-contained single-file `win-x64` `PFMonitor.Setup.exe`, file version `0.1.0.0` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1` (after UI fix, 20/12/2026) | **PASS**, local SHA-256 `c8af86c5a4560ab8aa9db10d4ba8640dc77d9e6dc876dbeb5885ea735660eea3` (artifact not committed) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1` | **PASS** (unchanged) |

Main test coverage: IP/port/user validation; `Private`/`Public` network preflight, multiple/undetected IPs, port in use; parsing of `[OK]`/`[WARN]`/`[FAIL]`/`ERRORE:` and PowerShell noise; token extracted once, absent from lines/logs/summaries/`ToString`, copy only from `TokenVault`; `install.ps1`/`-Verify`/`-RenewCertificate`/`-RotateCa`/`uninstall.ps1`/`--rotate-token` commands; Pi commands with only `ca.crt` + `install-panel-ca.sh`, `ssh -t` and rejection of wrong `ca.key`/`server.key`/script paths; public CA file guard; PawnIO verification (hash, version, signature, signer, absence of download); package locator and `install.json` metadata; Windows probe (network, port in use, Authenticode hash/signature of system files, package inspection); WinForms form construction in an STA thread.

## 4. Manual end-to-end verification — outcome (20/12/2026)

Performed on the real Windows PC (`192.168.1.213`, `Private` network, non-administrator user with UAC confirmation) and on the real Raspberry Pi (`192.168.1.221`, HomeCanvas 2.1.1+14, SSH user `semos`), with the local package and the updated wizard (SHA-256 `c8af86c5a4560ab8aa9db10d4ba8640dc77d9e6dc876dbeb5885ea735660eea3`, file version `0.1.0.0`). Starting state cleaned with `host\uninstall.ps1 -RemoveData` (previous data removed, service and firewall rule absent, PawnIO ACL restored to the default security descriptor, PawnIO device already installed and present). Sanitized evidence only: no token, password, private key or private certificate transcribed.

### 4.1 Main path with PawnIO/ACL

- **Clean installation:** wizard with prerequisites `OK`, configuration `192.168.1.221` / `192.168.1.213` / `semos` / `8765`, choice **Continua senza PawnIO** (“Continue without PawnIO”) (device already present: no PawnIO installation from the wizard), `install.ps1 ... -GenerateToken` with new token shown only in the masked field and in the sanitized log as `Token: [TOKEN_MASCHERATO: mostrato una sola volta nel campo Token, non salvato]` (“Token: [MASKED_TOKEN: shown only once in the Token field, not saved]”). Post-installation verification:
- `[OK] Servizio Windows 'HomeCanvasPcStats' in esecuzione con account NT SERVICE\HomeCanvasPcStats.` (“Windows service 'HomeCanvasPcStats' running under account NT SERVICE\HomeCanvasPcStats.”)
- `[OK] Regola firewall 'HomeCanvasPcStats HTTPS' ristretta a TCP/8765, profilo Private, 192.168.1.213, IP pannello 192.168.1.221.` (“Firewall rule 'HomeCanvasPcStats HTTPS' restricted to TCP/8765, Private profile, 192.168.1.213, panel IP 192.168.1.221.”)
- `[OK] ACL device PawnIO ristretta a SYSTEM, Administrators e account del servizio S-1-5-80-2177239043-3911656559-2594163737-2174476129-3088589985.` (“PawnIO device ACL restricted to SYSTEM, Administrators and service account S-1-5-80-2177239043-3911656559-2594163737-2174476129-3088589985.”)
- `[OK] Certificati locali validi per 192.168.1.213; CA pubblica in C:\ProgramData\HomeCanvasPcStats\ca.crt.` (“Local certificates valid for 192.168.1.213; public CA in C:\ProgramData\HomeCanvasPcStats\ca.crt.”)
- `[OK] GET /v1/health su https://192.168.1.213:8765 con verifica TLS e CA: HTTP 200, token accettato, versione 0.1.0.` (“GET /v1/health on https://192.168.1.213:8765 with TLS and CA verification: HTTP 200, token accepted, version 0.1.0.”)
- Address shown: `https://192.168.1.213:8765`.
- **SSH user fix:** first attempt with the SSH user left at the default `pi`; identified from the log (`-PanelUser pi`), corrected to `semos` from the Configuration page without regenerating the token. Reinstallation kept CA/certificates/token, did not reprint the token and verified `OK` with `HTTP 401 atteso senza token, autenticazione Bearer attiva` (“HTTP 401 expected without token, Bearer authentication active”). With `semos` the generated `scp`/`ssh` commands are correct.
- **Public CA on the Pi:** action **Installa CA sul Pi (OpenSSH)...** (“Install CA on the Pi (OpenSSH)...”) completed with exit code 0; in the window `OK: certificato pubblico CA installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store aggiornato e catena verificata con openssl verify.` (“OK: public CA certificate installed in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store updated and chain verified with openssl verify.”) and `HomeCanvas riavviato: homecanvas.service attivo.` (“HomeCanvas restarted: homecanvas.service active.”).
- **Custom widget:** installed `exports/dms1e4_pc_stats_custom.dart` from the browser, added the **PC stats** tile, set Address `https://192.168.1.213:8765` and Token copied from the wizard (never transcribed), **Save to panel**. On the panel CPU %, GPU %, GPU temperature and CPU temperature are numeric and consistent.
- **Independent checks:** port `8765` listening only on `192.168.1.213`; plain HTTP does not respond; HTTPS without trusted CA rejected by `curl` (exit 60). The full verification is repeated by the wizard (`-Verify`) with `OK` outcome.

### 4.2 PawnIO choice and negative test

- **Continua senza PawnIO** (“Continue without PawnIO”) selected and completed both in clean installation and in reinstall; with the device present the ACL is applied by `install.ps1` and `cpu.temp` is numeric.
- **Negative PawnIO artifact test:** a deliberately wrong executable (`HomeCanvasPcStats.exe`) was chosen in **Scelta PawnIO** (“PawnIO choice”) → **Verifica artefatto** (“Verify artifact”): the wizard reports mismatching hash/version/signature, leaves **Installa PawnIO (con conferma)...** (“Install PawnIO (with confirmation)...”) disabled and does not execute the file.
- **Without-PawnIO path accessible:** ran `HomeCanvasPcStats.exe --once` as the normal user (without device ACL) → `cpu.usage` numeric, `gpu.usage`/`gpu.temp` numeric, `cpu.temp: null`, `issues: ["cpu_temp_unavailable"]`. The widget shows `n/d` with the `cpu_temp_unavailable` note and is covered by dedicated Flutter tests.

### 4.3 Maintenance, uninstall and reinstall

- **Verification (`-Verify`):** `OK` on service, firewall, PawnIO ACL, certificates/CA and health (`HTTP 401 atteso` — “HTTP 401 expected” — without token available in the session).
- **Rotate token (`--rotate-token`):** new token only in memory/masked with copy; updated the tile in HomeCanvas and the widget shows the values again (previous token invalidated).
- **Renew server certificate:** certificate renewed with the same CA, no action on the Pi; brief timeout on the panel during service restart, then correct values again; verification `OK`.
- **Rotate CA and certificate (`-RotateCa`):** new CA/certificate; wizard proposes the CA page, new installation of `ca.crt` on the Pi with OpenSSH (exit code 0). Before the new `ca.crt` the panel does not trust the new TLS (expected); after installation and HomeCanvas restart the widget shows the values again. Verification `OK`.
- **Restart PawnIO device and service:** on this PC `pnputil /restart-device "ROOT\PAWNIO\0000"` replies that the device is pending a system reboot for a previous operation and that the command is not supported in this state; the wizard does not run `Restart-Service`, shows the actionable message (reboot the PC or run the commands from an administrator PowerShell) and the widget keeps working with numeric CPU temperature. The success path of `pnputil /restart-device` + `Restart-Service` had already been verified on the target in #22 (`docs/fase-3-pawnio-acl-report.md`); on this PC a system reboot is needed to complete the pending operation.
- **Uninstall without `-RemoveData`:** service and firewall rule removed, PawnIO ACL restored to the default security descriptor, data left in `C:\ProgramData\HomeCanvasPcStats`, PawnIO not uninstalled; the widget times out (expected). Reopening the wizard, the fields are pre-filled and **Genera un nuovo token** (“Generate a new token”) is unchecked: reinstall keeps the existing CA/certificates/token, reapplies the PawnIO ACL, prints no token and verifies `OK`; the widget works again without changing Address/Token.
- **Uninstall with `-RemoveData`:** double confirmation (including irreversible final confirmation); service, firewall rule and data removed, PawnIO ACL restored, PawnIO not uninstalled.
- **Final installation from a clean state with the updated wizard:** new CA and new token, health `HTTP 200` with token accepted, public CA reinstalled on the Pi with OpenSSH (exit code 0), final `-Verify` `OK`, tile updated with the new Token and numeric values restored.

### 4.4 Documented limitation and follow-up

- **Visual test without PawnIO on the panel:** not performed in this session because Windows reports the PawnIO device as pending reboot for a previous operation (`Disable-PnpDevice` → generic error; `pnputil /disable-device "ROOT\PAWNIO\0000"` → exit 50, device pending reboot). The device remained `Avviato/OK` (“Started/OK”) and the widget working. On the user's decision (20/12/2026) #39 closes with this documented limitation; the visual verification on the panel with PawnIO disabled/absent, the PC reboot and the success path of **Riavvia device PawnIO e servizio** (“Restart PawnIO device and service”) remain tracked for #26. The host-side behaviour (`cpu.temp: null` + `cpu_temp_unavailable`) and the widget tests (`n/d`) are already verified.
- **UI defect fixed:** the hint next to the Token was truncated on the right; fixed and visually verified by the user ("ora è completo" — “now it is complete”) after rebuilding.
- **Open follow-ups:** #43 guided PawnIO download from the official repository only after explicit consent and with mandatory hash/version/signature verification; #44 background service status indicator/Windows tray icon. Current status documented in `docs/install.md` (section 2.9): the service shows no icon in the notification area and status is verified from Windows Services, `Get-Service HomeCanvasPcStats` or wizard Maintenance → Verification.

No token, SSH/sudo password, private key or private certificate has been transcribed in this report, in the logs, in the PR or in the issue.
