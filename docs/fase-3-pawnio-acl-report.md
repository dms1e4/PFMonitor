# Phase 3 Report — PawnIO ACL and CPU temperature (#22)

- **Date:** 19/12/2026
- **Issue:** #22 — `[Fase 3][Follow-up Fase 0] Abilitare la temperatura CPU con ACL PawnIO ristretta all'account del servizio` ("[Phase 3][Phase 0 Follow-up] Enable CPU temperature with PawnIO ACL restricted to the service account")
- **Branch:** `fase-3/pawnio-acl-temp-cpu`
- **PR:** #35 — CI checks green (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility`)
- **Status:** implementation, automated tests and verification on the target PC completed; no change to HVCI, drivers or PawnIO installation.

## 1. Changes

- `host/InstallerPawnio.ps1`: new PowerShell 5.1 management of the ACL of device `ROOT\PAWNIO\0000` (`HKLM\SYSTEM\CurrentControlSet\Enum\ROOT\PAWNIO\0000`, `Security` value `REG_BINARY`):
  - Minimal SDDL `D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;<SID-service-account>)` with only the virtual service account SID added to SYSTEM and Administrators; no ACE for `Users`, `Everyone`, `Authenticated Users` or `INTERACTIVE`.
  - SDDL → binary security descriptor conversion via `ConvertStringSecurityDescriptorToSecurityDescriptorW` and reverse conversion with `RawSecurityDescriptor` for verification.
  - `Set-PawnIoAcl`: idempotent application (if already compliant it does not rewrite), read-back verification after writing, `device-missing` state if the device is not present.
  - `Restore-PawnIoAcl`: idempotent restoration of the default security descriptor `D:P(A;;GA;;;SY)(A;;GA;;;BA)`.
  - `Get-PawnIoAclCheck`: result `ok`, `warning` (PawnIO device absent: `cpu.temp` remains `n/d` ("n/a")) or `failed` (non-compliant/absent ACL, with actionable message).
- `host/InstallerCommon.ps1`: loads `InstallerPawnio.ps1` shared by installer, uninstaller and tests.
- `host/install.ps1`: after configuring and verifying the service virtual account it applies `Set-PawnIoAcl -ServiceSid $serviceSid` and prints the outcome (ACL updated, already configured, or device absent without blocking installation). It does not download or install PawnIO.
- `host/uninstall.ps1`: after stopping the service, if applicable, and before removal it restores the default PawnIO device ACL (`Restore-PawnIoAcl`); it does not uninstall PawnIO and does not touch other rules or services.
- `host/InstallerVerify.ps1`: `-Verify` (and automatic post-installation verification) checks the PawnIO ACL: `[OK]` compliant, `[WARN]` device absent, `[FAIL]` non-compliant ACL with command to fix it.
- `host/tests/installer-scripts.tests.ps1`: SDDL/binary security descriptor tests, rejection of forbidden SIDs (`Users`, `Everyone`, `Authenticated Users`, `INTERACTIVE`), roundtrip, idempotent application and restoration on a temporary key, non-administrator virtual service account, `[OK]`/`[WARN]`/`[FAIL]` check.
- `README.md`, `docs/api.md`, `PIANO_PC_STATS.md`, `AGENTS.md`: current behavior of `cpu.temp`/`cpu_temp_unavailable`, PawnIO/ACL prerequisites, explicit and limited exception, installation/uninstallation commands and issue status. No change to the host C# code: the LHM sampling and the `cpu_temp_unavailable` code remain unchanged, and the `issues` code disappears when the temperature is available.

## 2. Automated verifications (19/12/2026)

| Check | Outcome |
|---|---|
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **18/18 PASS** |
| `dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release` | **192/192 PASS** |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release` | **25/25 PASS** |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1` | **PASS** self-contained single-file `win-x64` publish |
| CI PR #35 (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility`) | **PASS** |

Added PowerShell tests: `ACL PawnIO SDDL minimale e security descriptor binario` ("Minimal PawnIO ACL SDDL and binary security descriptor") and `ACL PawnIO applica idempotente e ripristina su chiave temporanea` ("PawnIO ACL applies idempotently and restores on a temporary key"), plus mocks and `[OK]`/`[WARN]`/`[FAIL]` cases in the `Invoke-PostInstallVerification` flow.

## 3. Real verification on the target PC (19/12/2026) — PASS

Environment: PC `SIMONE` (`192.168.1.213`, private Ethernet network), Pi `raspi-canvas` (`192.168.1.221`, SSH user `semos`), elevated PowerShell. Sanitized output in `C:\Users\zimos\AppData\Local\Temp\opencode\issue22-verify.log` (no token, private key or private certificate). During the `/v1/stats` read the token was rotated only in memory for the request and the original `token.json` was restored before each verification end; no token value was printed or saved.

### 3.1 Initial state

- HVCI/VBS: `VBS=2; SecurityServicesRunning=2` (active).
- Service `HomeCanvasPcStats`: `Running`, account `NT SERVICE\HomeCanvasPcStats`.
- PawnIO device `ROOT\PAWNIO\0000` present; SDDL `D:P(A;;GA;;;SY)(A;;GA;;;BA)` (default).

### 3.2 Installation, ACL application and CPU temperature

- `install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -PanelUser semos`: existing CA/certificate preserved, ACL updated to `D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;S-1-5-80-2177239043-3911656559-2594163737-2174476129-3088589985)`, post-installation check `OK` with `[OK] ACL device PawnIO ristretta a SYSTEM, Administrators e account del servizio ...` ("[OK] PawnIO device ACL restricted to SYSTEM, Administrators and the service account ...") and `GET /v1/health` `HTTP 401 atteso senza token, autenticazione Bearer attiva` ("expected HTTP 401 without token, Bearer authentication active").
- Immediately after the first ACL write the already-started service continued to report `cpu.temp: null` with `cpu_temp_unavailable` (the in-memory device object had not yet re-read the security descriptor). Restarting the device with `pnputil /restart-device "ROOT\PAWNIO\0000"` (exit `0`) and restarting the service made the ACL effective: this is the documented behavior (restarting the device or the PC may be necessary).
- `GET /v1/stats` after the device restart: `HTTP 200` with `cpu.temp: 33` °C, `cpu.usage: 9,09`, `gpu.temp: 50`, `issues: []` (no `cpu_temp_unavailable`).
- Elevated reference `HomeCanvasPcStats.exe --once` in the same period: `cpu.temp: 35` °C, `issues: []` (difference of 2 °C between samples taken a few seconds apart, consistent with sensor variability and with the Phase 0 elevated values of 37–38 °C; HWiNFO is not installed on the target and Task Manager does not expose CPU temperature via a programmable interface).
- Non-elevated control read of the same PC (interactive user `zimos` with filtered UAC token, therefore without active administrator privileges): `CreateFileW` on `\\?\GLOBALROOT\Device\PawnIO` → Win32 error `5` (`ERROR_ACCESS_DENIED`); non-elevated `HomeCanvasPcStats.exe --once` → `cpu.temp: null`, `issues: ["cpu_temp_unavailable"]`. No access for standard users other than the service account.

### 3.3 Idempotence, reversibility and final state

- Second run of `install.ps1`: message `ACL device PawnIO gia' configurata per SYSTEM, Administrators e NT SERVICE\HomeCanvasPcStats` ("PawnIO device ACL already configured for SYSTEM, Administrators and NT SERVICE\HomeCanvasPcStats"); SDDL unchanged; `File dati cambiati dopo reinstallazione: nessuno` ("data files changed after reinstallation: none") (SHA-256 hashes of `ca.crt`, `ca.key`, `server.crt`, `server.key`, `config.json`, `token.json`, `install.json` unchanged); post-installation check `OK`.
- `uninstall.ps1` without `-RemoveData`: prints `ACL device PawnIO ripristinata alla security descriptor predefinita` ("PawnIO device ACL restored to the default security descriptor"); SDDL re-read `D:P(A;;GA;;;SY)(A;;GA;;;BA)`; service removed; data left in `C:\ProgramData\HomeCanvasPcStats`; PawnIO not uninstalled.
- Final reinstallation `install.ps1`: ACL reapplied, service `Running`, post-installation check `OK`; `GET /v1/stats` `HTTP 200` with `cpu.temp: 35` °C, `issues: []`; final HVCI `VBS=2; SecurityServicesRunning=2`.
- Final state left installed and working; original token restored; no change to HVCI, drivers or PawnIO installation other than the ACL of device `ROOT\PAWNIO\0000` only.
