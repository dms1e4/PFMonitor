# Phase 6 Report — Background service status tray indicator (#44)

- **Date:** 22/12/2026
- **Issue:** #44 — `[Fase 6][Follow-up #39] Indicatore stato servizio in background / icona tray di Windows`
- **Branch:** `fase-6/indicatore-stato-tray-44` (from updated `main`)
- **Status:** implemented; explicit user approval of form and behaviour recorded on 22/12/2026; automated tests, packaging/CI updates and sanitized live manual verification on the target PC completed. The service account, PawnIO device ACL, firewall, TLS and service resource budget were not changed. No new GitHub release, tag, asset or catalogue PR was created; the published v0.1.0 archive predates #44.
- **Evidence:** sanitized only; no token, password, private key, private certificate, secret or personal desktop screenshot is transcribed or committed.

## 1. Explicit user approval

Issue #44 required explicit user approval of the form and behaviour of the indicator. On 22/12/2026 the user approved the proposed option:

> **Sì, tray con avvio automatico (Recommended)**

The approved design is a separate non-administrator WinForms tray executable `PFMonitor.Tray.exe` (manifest `asInvoker`, no UAC) with a green check = service running, red square = service stopped, grey dash = service not installed, plus amber/grey transitional/unavailable states; tooltip and context menu with current status, **Dettagli stato...**, **Apri wizard di manutenzione...** (UAC), **Apri Servizi Windows**, **Aggiorna stato**, **Esci dall'indicatore**; local service-status polling every 5 s with no network requests and no access to tokens, keys or data folders. `install.ps1` copies the executable to `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` and registers the HKLM `Run` value `PFMonitor.Tray` for autostart at sign-in for all users; `uninstall.ps1` removes selectively that value, executable and empty folder; the wizard accepts `--maintenance` to open the Maintenance page directly.

## 2. Implementation

### 2.1 Tray Core (`host/PFMonitor.Tray.Core/`, `net10.0`)

- `ServiceStatusPolicy`: state mapping (`Running`, `Stopped`, `NotInstalled`, `StartPending`, `StopPending`, `PausePending`, `ContinuePending`, `Paused`, `Unavailable`), distinct icon kinds, Italian labels/tooltips (max 63 chars)/menu texts/details lines/descriptions, security note and manual-check hint (`services.msc`, `Get-Service HomeCanvasPcStats`, wizard Manutenzione → Verifica). `MapWin32State` and `MapOpenServiceError(1060 → NotInstalled)`; `FromAccessDeniedFallback(installed, running)` maps the restricted-DACL fallback coherently: absent key = NotInstalled, installed + session-0 service process = Running, installed without process = Stopped.
- `TrayArguments`/`TrayPaths`/`TrayStartupPolicy`: parse `--package-root` with quote/newline validation, locate the package root/wizard executable, build `--root "<package folder>" --maintenance` arguments and the quoted HKLM `Run` command `"<tray exe>" --package-root "<package folder>"`.

### 2.2 Tray application (`host/PFMonitor.Tray/`, `net10.0-windows`)

- `app.manifest`: `requestedExecutionLevel level="asInvoker"` (no UAC), self-contained single-file WinForms `PFMonitor.Tray.exe` published with `host/build-tray.ps1`.
- `WindowsServiceStatusSource`: read-only `OpenSCManager(SC_MANAGER_CONNECT)` + `OpenService(SERVICE_QUERY_STATUS)` + `QueryServiceStatusEx` (no start/stop/config calls). Because the existing service security descriptor grants query access only to SYSTEM/Administrators, `ERROR_ACCESS_DENIED` for a standard user triggers a read-only fallback using the readable `HKLM\SYSTEM\CurrentControlSet\Services\HomeCanvasPcStats` installation key and the session-0 `HomeCanvasPcStats` process; the service DACL and service configuration are not modified.
- `TrayIconFactory`: runtime GDI+ icons (32 px) with distinct colour and glyph per state; handles cloned and disposed on exit.
- `TrayApplicationContext`: `NotifyIcon` and context menu, single-instance `Local\PFMonitor.Tray` mutex in `Program`, 5 s WinForms timer, refresh on menu opening, status details window (double-click or menu), UAC launch of the wizard with `Verb = "runas"` and cancellation handling (error 1223), `services.msc` launch, exit that closes only the indicator (service untouched), no network APIs, no token/key/certificate/configuration/`%ProgramData%` access.
- `StatusDetailsForm`: Italian status details (`Servizio`, `Stato`, `Account`, `Ultimo controllo`), state description, security note, manual verification hint, buttons **Apri wizard di manutenzione...**, **Apri Servizi Windows**, **Aggiorna**, **Chiudi**; all text fits the fixed dialog at 96 DPI and contains no secret or key path.

### 2.3 Wizard and installer scripts

- `PFMonitor.Setup.exe --root <package> --maintenance` (parsed in `Program.cs`, `WizardForm(packageRoot, startOnMaintenance: true)`) opens the **Manutenzione** page directly; the maintenance summary now reports `indicatore tray: installato (avvio al logon)` / `non trovato`. The final HomeCanvas next-steps summary mentions the tray indicator and the manual verification path.
- `InstallerCommon.ps1`: `Get-TrayStartupCommand` (quoted command with validation), `Set-TrayStartupEntry`/`Remove-TrayStartupEntry` (HKLM `Run`, configurable registry path for tests), `Stop-TrayIndicatorProcess` (only processes whose executable path matches the installed tray; stops and waits for exit).
- `install.ps1`: optional `-SourceDirectory`/`-TraySourceDirectory`; copies `PFMonitor.Tray.exe` atomically to standard `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` (normal inherited Program Files ACL with Users read+execute, **not** the restricted service ACL), stops an old installed tray process before replacement, writes the HKLM `Run` value `PFMonitor.Tray` with `--package-root "<package folder>"`, prints the installation line or a warning/removal of stale value when the tray source is absent. Service, firewall, certificate, token and PawnIO ACL logic unchanged.
- `uninstall.ps1`: removes only the `PFMonitor.Tray` Run value, stops only the process whose path matches the installed tray, deletes the tray executable with a short retry loop after process exit and removes the empty `C:\Program Files\PFMonitor` folder; it leaves unrelated files/processes untouched and preserves the existing service/firewall/PawnIO/data behavior.

### 2.4 Packaging, CI and documentation

- `host/build-tray.ps1`: self-contained single-file `win-x64` publish to `host\artifacts\publish\tray-win-x64\PFMonitor.Tray.exe`, printing file version and SHA-256.
- `tools/build_package.py`, `tools/verify-package.ps1`, `tools/build_release.ps1` and `tools/test_build_package.py`: tray project/Core version checks, required tray files, allowed artifact path, package copy, release checksum line `PFMonitor-0.1.0/host/artifacts/publish/tray-win-x64/PFMonitor.Tray.exe`, verification summary/tray file-version check, clean rerun of Tray.Core/Tray tests and `host/build-tray.ps1`; fixtures updated and tests cover missing tray executable, tray version mismatch and tray hash line.
- `.github/workflows/check.yml`: Tray.Core tests on Ubuntu and Windows, Tray Windows tests in the Host job, `host/build-tray.ps1` publish, tray checksum line check in the package verification block.
- Documentation: `docs/install.md` (sections 1, 2, 2.4, 2.7, 2.8, 2.9 rewritten with states/menu/autostart/manual checks, 3.2, 4, 5.1, 8, 9.1, 11.2, 12, 13), `README.md`, `docs/package.md`, `docs/development.md`, `THIRD-PARTY-NOTICES.md`, `AGENTS.md`, `PIANO_PC_STATS.md` and this report. The published v0.1.0 archive is explicitly noted as predating #44.

## 3. Automated verification results

| Check | Result |
|---|---|
| `dotnet test host/PFMonitor.Tray.Core.Tests/PFMonitor.Tray.Core.Tests.csproj -c Release --nologo` | **16/16 PASS** |
| `dotnet test host/PFMonitor.Tray.Tests/PFMonitor.Tray.Tests.csproj -c Release --nologo` | **8/8 PASS** (including optional target probe when `PFMONITOR_TRAY_TARGET_STATUS_TEST` is set) |
| `dotnet test host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj -c Release --nologo` | **75/75 PASS** |
| `dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release --nologo` | **9/9 PASS** (new direct `--maintenance` start check) |
| `dotnet build host/PFMonitor.Tray/PFMonitor.Tray.csproj -c Release --nologo` | **PASS** |
| `dotnet build host/PFMonitor.Setup/PFMonitor.Setup.csproj -c Release --nologo` | **PASS** |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **22/22 PASS** (new tray startup command/registry/static checks; no service DACL changes) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build-tray.ps1` | **PASS** — `PFMonitor.Tray.exe`, file version `0.1.0.0`, SHA-256 `649c42ff716809e10bd3ee8c97bad4379a50193a8829eb45ed33f64fed496a1d` (local build artifact, not committed; earlier builds `43bf6615...`/`68379481...` were used for the state-matrix checks below; later source changes only added the missing-package validation before launching the wizard and a platform-neutral wizard path composition for the Core test on Linux, with the same Windows path; the final build is covered by the automated tests and package verification) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1` | **PASS** — `PFMonitor.Setup.exe`, file version `0.1.0.0`, SHA-256 `821a4ddad331311b3aa4d316459023b9bf4087ac6480214ea0b7cc23c85b76cb` |
| `python3 tools/test_build_package.py` | **10/10 PASS** |
| `python3 tools/test_export_custom_widget.py` | **8/8 PASS** |
| `python3 tools/export_custom_widget.py --check` | **PASS** — current and valid (98,103 bytes) |
| `python3 tools/catalogue.py check` | **PASS** — 1 add-on checked, no errors |
| Package build/verify from current source | **PASS** — `PFMonitor-0.1.0-windows-x64.zip` created (170 files, about 179 MB), `tools/build_package.py --verify` and clean-extraction `tools/verify-package.ps1` both `OK: pacchetto PFMonitor 0.1.0 verificato.`; tray file version `0.1.0.0`, SHA-256 `649c42ff716809e10bd3ee8c97bad4379a50193a8829eb45ed33f64fed496a1d`; archive/checksum asset include the tray executable line (no release published) |

## 4. Live manual verification on the target PC (22/12/2026, sanitized)

The target PC already had a configured host installation (preserved data and self-signed certificate SHA-256 `73865b64078357b8953e71f59357e9191de45c2879c0c42bc8de248ffb3e5759`, panel `192.168.1.221`, listen `192.168.1.213:8765`, service account `NT SERVICE\HomeCanvasPcStats`). All operations were performed locally; no secret was read, printed or saved.

1. **Installation/upgrade from source (`host\install.ps1` elevated, without `-GenerateToken`):** output included `Indicatore tray installato: C:\Program Files\PFMonitor\PFMonitor.Tray.exe`, `Certificato server esistente conservato byte per byte`, `[OK] Servizio Windows 'HomeCanvasPcStats' in esecuzione con account NT SERVICE\HomeCanvasPcStats`, firewall restricted to `192.168.1.221`, PawnIO ACL `[OK]` restricted to SYSTEM/Administrators/service account SID, `[OK] GET /v1/health ... HTTP 401 atteso senza token, autenticazione Bearer attiva` and `Verifica post-installazione completata: OK.`.
2. **Installed tray artifact and ACL:** `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` exists, 128,644,446 bytes, file version `0.1.0.0`, SHA-256 matching the live-check build (`68379481...`; the final packaged build `649c42ff716809e10bd3ee8c97bad4379a50193a8829eb45ed33f64fed496a1d` differs only in the platform-neutral wizard path composition, identical on Windows); `icacls` shows inherited `NT AUTHORITY\SYSTEM:(I)(F)`, `BUILTIN\Administrators:(I)(F)`, `BUILTIN\Users:(I)(RX)` (normal Program Files ACL, not the restricted service ACL). `HKLM\Software\Microsoft\Windows\CurrentVersion\Run` value `PFMonitor.Tray` = `"C:\Program Files\PFMonitor\PFMonitor.Tray.exe" --package-root "<package folder>"` (quoted command with the extracted/source package root).
3. **Non-administrator execution and single instance:** launched from a standard (non-elevated) user session, session 1; working set ≈56.6–56.8 MB, private bytes ≈20.5–20.9 MB, CPU time 0 ms over a 3 s idle sample, no TCP connections; launching a second copy leaves a single `PFMonitor.Tray` process.
4. **Running state:** Windows UI Automation (hidden-icons overflow) reports the tray button name `HomeCanvasPcStats: in esecuzione`; the details window title is `PFMonitor - Stato del servizio HomeCanvasPcStats` with `Servizio: HomeCanvasPcStats`, `Stato: In esecuzione`, `Account: NT SERVICE\HomeCanvasPcStats`, last check time, the security note (`non richiede privilegi di amministratore e non mostra token, chiavi o altri segreti`), the manual verification hint and buttons **Apri wizard di manutenzione...**, **Apri Servizi Windows**, **Aggiorna**, **Chiudi**. The context menu reports `HomeCanvasPcStats: In esecuzione` (disabled header) plus **Dettagli stato...**, **Apri wizard di manutenzione...**, **Apri Servizi Windows**, **Aggiorna stato**, **Esci dall'indicatore**.
5. **Maintenance wizard from the tray:** invoking **Apri wizard di manutenzione...** opened `PFMonitor.Setup.exe` with UAC on the **Manutenzione** page: UI Automation read `Manutenzione`, `Manutenzione dell'host ...` and `Host configurato: https://192.168.1.213:8765 ... servizio: Running, indicatore tray: installato (avvio al logon).` (the wizard was then closed).
6. **Stopped state:** `Stop-Service HomeCanvasPcStats`; after the 5 s refresh, target probe returned `ServiceStatus=Stopped;Label=Fermo;Tooltip=HomeCanvasPcStats: fermo` and UI Automation reported the tray name containing `HomeCanvasPcStats: fermo`; the service process was absent. `Start-Service HomeCanvasPcStats` restored `HomeCanvasPcStats: in esecuzione`.
7. **Not-installed state and uninstall:** `uninstall.ps1` (without `-RemoveData`) removed the service, own firewall rule, host executable, tray executable and `PFMonitor.Tray` Run value, stopped the tray process (0 remaining) and left data in `C:\ProgramData\HomeCanvasPcStats`; the first live run exposed a process-exit/delete race on the tray executable, fixed by adding `Wait-Process` after `Stop-Process` and a short delete retry, then re-tested cleanly. With the service uninstalled, the target probe returned `ServiceStatus=NotInstalled;Label=Non installato;Tooltip=HomeCanvasPcStats: non installato` and a tray launched from the source build showed `HomeCanvasPcStats: non installato` in UI Automation. Re-running `install.ps1` with the same parameters restored service, firewall, PawnIO ACL, tray, Run value and verification `OK`, preserving the certificate/token/data (same fingerprint).
8. **Exit and restart via Run command:** choosing **Esci dall'indicatore** removed the tray process while the service process remained running; launching the executable with the exact HKLM `Run` command restored the green/running indicator (`HomeCanvasPcStats: in esecuzione`). The tray process was left running after the verification.
9. **Service unchanged:** no host/service source was modified; the service still runs as `NT SERVICE\HomeCanvasPcStats`, with its existing restricted DACL, and the service resource measurements remained within the approved budget on this host (service working set ≈65.7 MB, private bytes ≈19.3 MB observed after the final reinstall; tray process working set ≈57.7 MB, private bytes ≈20.7 MB). The tray indicator is a separate process and does not alter the service budget.

## 5. Package and wizard impact

- **Package:** adds the self-contained tray executable (128,644,446 bytes uncompressed; local package 170 files / about 179 MB archive, about 47 MiB larger than the previous local package without the tray), the source/test projects and `host/build-tray.ps1`; `SHA256SUMS.txt` and the separate release checksum asset include the tray executable line. The published v0.1.0 archive is unchanged (no tray executable) and its original bundled verifier remains valid for that archive.
- **Wizard:** no new security flow; the wizard only adds `--maintenance` start-page parsing (direct route used by the tray menu) and a tray installed/not-found informational line in the Maintenance summary plus a tray/manual-check line in the final next-steps summary.

## 6. Security guarantees maintained

- Service `NT SERVICE\HomeCanvasPcStats`, service security descriptor, PawnIO device ACL, firewall, TLS/pinning, token handling and approved service resource budget are unchanged. The tray uses read-only runtime queries plus a read-only registry/process fallback; it does not call start/stop/config APIs and does not modify the service DACL.
- The tray manifest is `asInvoker` (no elevation, no UAC at sign-in); the maintenance wizard remains the only elevated UI and requires explicit user action/UAC.
- The tray contains no network code, no token/key/certificate/configuration/`%ProgramData%` access and no secret in UI text; tests and static scans reject network/service-change/token/secret patterns. `install.ps1`/`uninstall.ps1` touch only their own tray executable, empty folder and HKLM `Run` value; `uninstall.ps1` stops only the tray process matching the installed path.

## 7. Acceptance criteria status

- [x] Explicit user approval of form and behaviour of the indicator recorded on 22/12/2026 (separate tray executable with autostart).
- [x] Service state visible and coherent with the real service (running/stopped/not installed plus transition/unavailable), without new privileges or changes to security guarantees (verified live and by automated tests).
- [x] User documentation updated (including how to verify the service without the icon: Windows Services, `Get-Service HomeCanvasPcStats`, wizard Manutenzione → Verifica) and manual verification completed on the target PC with sanitized evidence.
- [x] Tests, CI, documentation and report updated; package and wizard impact assessed and implemented; no new GitHub release/tag/asset publication.
