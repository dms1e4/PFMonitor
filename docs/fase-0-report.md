# Phase 0 Report — Feasibility on Windows PC and Raspberry Pi

- **Date:** 18/12/2026
- **Issue:** #1 — `[Gate][Fase 0] Verificare fattibilità su PC Windows e Raspberry Pi` ("[Gate][Phase 0] Verify feasibility on Windows PC and Raspberry Pi")
- **Follow-up:** #22 — `[Fase 3][Follow-up Fase 0] Abilitare la temperatura CPU con ACL PawnIO ristretta all'account del servizio` ("[Phase 3][Phase 0 Follow-up] Enable CPU temperature with PawnIO ACL restricted to the service account")
- **Branch:** `fase-0/fattibilita`
- **Status:** sanitized evidence (no token, password, private key or private certificate).

## 1. Outcome

**GO with caveat tracked in issue #22.**

| Item | Outcome | Notes |
|---|---|---|
| TLS with standard verification from the real HomeCanvas/Dio client on the Pi | **PASS** | Test CA in the system trust store; unknown CA and wrong SAN rejected; no HTTP listener |
| Firewall and isolation | **PASS** | Rule limited to TCP/8765, probe program, Private profile, exact Pi IP; phone blocked (timeout) |
| HVCI/VBS active during tests | **PASS** | `VirtualizationBasedSecurityStatus = 2`, `SecurityServicesRunning = {2}` |
| CPU usage | **PASS** | `GetSystemTimes` with delta; OK also with least-privilege account |
| GPU usage | **PASS** | LHM sensors and PDH `GPU Engine` fallback per DXGI LUID; OK also with least-privilege account |
| GPU temperature | **PASS** | `GPU Core` (tempKind `core`) and `GPU Hot Spot` available; OK also with least-privilege account |
| CPU temperature with least privileges | **FAIL (expected, deferred)** | Default PawnIO device ACL `D:P(A;;GA;;;SY)(A;;GA;;;BA)`: access denied to the standard account; `cpu.temp: null`, `issues: ["cpu_temp_unavailable"]`. User decision: implement in #22 (option B) |
| Resource budget | **PARTIAL** | CPU at idle ≈ 0%, average 0.16% of total capacity while polling every 2 s (budget <0.5% OK); working set 77–84 MB (≤40 MB target not met by the temporary probe; to be verified/optimized in Phase 3) |

## 2. Environment

### Target Windows PC

- Host `SIMONE`, Windows 11 Pro 26H2, version 10.0.26300, x64, Secure Boot active.
- Motherboard ASUS PRIME H510M-A R2.0, BIOS AMI 1001 (14/12/2023).
- CPU Intel Core i5-11400F (6 cores / 12 threads).
- GPU AMD Radeon RX 7600, driver 32.0.32029.2010; DXGI LUID `0x00000000_0x0000FDB4` (vendor `0x1002`, device `0x7480`); second DXGI adapter `Microsoft Basic Render Driver` (software, LUID `0x00000000_0x0001171F`, excluded).
- RAM 32 GB.
- Network: Ethernet `192.168.1.213/24`, gateway `192.168.1.254`, network profile **Private**; DHCP reservation for IP `192.168.1.213` configured on the router.
- HVCI / VBS: enabled in Phase 0 (reboot required); verified active also after installing PawnIO.
- .NET SDK 10.0.405 (runtime 10.0.16).
- Sensor library: **LibreHardwareMonitorLib 0.9.6** (latest stable on NuGet, MPL-2.0 license, commit `3d331e3370efb858411f19511373eff65a218701`, target `net10.0`).

### PawnIO

- Installed separately with explicit user consent: **PawnIO 2.2.0** (`namazso.PawnIO`), official installer `PawnIO_setup.exe`.
- Installer checks:
  - SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, matching the winget manifest.
  - Valid Authenticode signature: signer `E=admin@namazso.eu, CN=namazso.eu, O=namazso, L=Debrecen, C=HU`, issuer `GLOBALTRUST 2015 CODESIGNING 1`, timestamp `Microsoft Public RSA Time Stamping Authority`; file version 2.2.0.0.
  - Note for Phase 6: the winget manifest declares "Proprietary (Freeware)" license while the GitHub repository `namazso/PawnIO` is GPL-2.0; license and redistribution of the artifact must be verified before including it in a package.
- After installation: `PawnIO` driver in Running state, device `ROOT\PAWNIO\0000` present and OK, HVCI still active, no reboot required.
- Default device security descriptor (`HKLM\SYSTEM\CurrentControlSet\Enum\ROOT\PAWNIO\0000` `Security` value, `REG_BINARY`): **`D:P(A;;GA;;;SY)(A;;GA;;;BA)`**.

### Raspberry Pi (panel)

- Raspberry Pi 4 Model B Rev 1.2, hostname `raspi-canvas`, Debian GNU/Linux 13 (trixie) aarch64, kernel 6.18.65+rpt-rpi-v8.
- IP `192.168.1.221/24` (wlan0).
- Flutter 3.50.3 (framework `493b58a7f990b9f69491a0116208c713946ece77`, engine `95122026668d749d712dbdb069255e7385e5029f`), Dart 3.14.3.
- HomeCanvas **v2.1.1** (commit `d278b1d`, tag `v2.1.1`), binary `/home/semos/homecanvas/build/linux/arm64/release/bundle/homecanvas`.
- User systemd service `homecanvas.service` (`~/.config/systemd/user/homecanvas.service`), log `/tmp/kiosk.log`; restart verified with `XDG_RUNTIME_DIR=/run/user/1000 systemctl --user restart homecanvas.service` (service active after restart).
- Package `ca-certificates` 20250419+deb13u1; directory `/usr/local/share/ca-certificates/` initially empty.
- Second LAN host for the isolation test: phone `192.168.1.164` on the same Wi-Fi network.

## 3. Temporary probe

Minimal .NET 10 probe created **outside the repository** (temporary folder, then removed), it is not the service scaffold:

- Minimal console app + Kestrel, self-contained single-file `win-x64` publish, ReadyToRun, with LibreHardwareMonitorLib 0.9.6 and `System.Diagnostics.PerformanceCounter` 10.0.16.
- Endpoints: `GET /v1/health` → `{"status":"ok","version":"0.1.0-phase0"}`; `GET /v1/stats` → schema 1; any other path/method → 404/405; only HTTPS listening on `192.168.1.213:8765`.
- Sampling: `GetSystemTimes` with ~500 ms delta; LHM for temperatures/loads; PDH `GPU Engine` fallback filtered by DXGI LUID and aggregated per physical engine (sum per PID, maximum across the adapter's engines).
- Test certificates generated with OpenSSL in a local temporary folder: private CA never copied to the Pi nor committed; only the public CA certificate was copied to the Pi.

## 4. Metrics and privileges

### Detected sensors (LHM 0.9.6)

- **CPU** (`11th Gen Intel Core i5-11400F`): temperatures `CPU Core #1..#6`, `CPU Package`, `Core Average`, `Core Max` plus `Distance to TjMax`; load per core/thread and `CPU Total`; clock/power. Without access to PawnIO all CPU temperatures are `null`.
- **GPU** (`AMD Radeon RX 7600`): `Temperature GPU Core` (33–35 °C at idle), `GPU Hot Spot` (35–37 °C), `GPU Memory` (40–42 °C); `Load GPU Core`, `Load D3D 3D`, `D3D Compute 0`, `D3D Copy`, `D3D Security 1`, `D3D Timer 0`, `D3D Video Codec Engine`, `D3D Video JPEG 0`, `Load GPU Memory`; fan, clock, voltage, power, dedicated/shared memory.
- **PDH GPU Engine**: available and readable also from a standard account; at idle the maximum across engines is ~0.6–1.6% (3D engine).

### Account comparison

| Run | Account | Admin | PawnIO device | CPU usage | CPU temp | GPU temp/usage | PDH |
|---|---|---|---|---|---|---|---|
| Elevated (diagnostics) | `zimos` elevated | yes | accessible | 7.6% | **37–38 °C** (`CPU Package`; `Core Average` 29.3 °C, `Core Max` 37 °C, package power 33.3 W) | 35 °C core / 0% | n/a |
| Non-elevated | `zimos` | no | `ERROR_ACCESS_DENIED` (5) | ok | `null` | ok (34–35 °C core) | ok |
| Dedicated account | `pfprobe` (only `Users` group) | no | `INVALID err=5` | ok (2.7–3.5%) | `null` | ok (35–36 °C core) | ok (max 0.6%) |
| HTTPS server | `HomeCanvasPcStats.Probe.exe` process owned by `simone\pfprobe` | no | — | ok | `null` | ok | ok |

`GET /v1/stats` response with `pfprobe` (from the Pi via Dio):

```json
{"schema":1,"host":"SIMONE","time":"2026-12-18T17:21:22Z","cpu":{"name":"11th Gen Intel(R) Core(TM) i5-11400F @ 2.60GHz","usage":3.5,"temp":null},"gpu":{"name":"AMD Radeon RX 7600","usage":1,"temp":35,"tempKind":"core"},"issues":["cpu_temp_unavailable"]}
```

### Cause of the impediment and decision

- Opening `\\?\GLOBALROOT\Device\PawnIO` from a non-elevated process returns `ERROR_ACCESS_DENIED` (Win32 error 5) due to the default device ACL (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`).
- The PawnIO author (namazso/PawnIO.Setup#12) confirms that exposing the device to non-administrators is possible by modifying its security descriptor, but warns that PawnIO modules can perform dangerous operations (MSR, power management/overclock) and that access effectively amounts to administrator privileges for authorized accounts.
- **User decision (18/12/2026):** CPU temperature must be shown in the widget; until option B is implemented (issue #22), it remains `cpu.temp: null` with `issues: ["cpu_temp_unavailable"]` and the widget shows "n/d" ("n/a"). Option B provides for a PawnIO device ACL restricted to only the dedicated service account SID (in addition to SYSTEM/Administrators), without elevating the service to administrator/LocalSystem. Operational details in issue #22.

## 5. TLS and HomeCanvas client trust on the Pi

### Test certificates (temporary, removed)

- CA: `CN=PFMonitor Phase 0 Test CA, O=PFMonitor Phase 0`, RSA 3072, validity 30 days (from 18/12/2026 to 17/01/2027), SHA-256 `2A:07:8C:DF:79:85:E5:7E:48:64:1B:AE:D2:9B:03:39:4F:D3:3B:9D:26:7B:14:89:2F:90:61:3E:F4:2C:3A:3C`.
- Server certificate: `CN=PFMonitor Phase 0 Probe`, RSA 2048, SAN `IP:192.168.1.213`, EKU `serverAuth`, validity 14 days (until 01/01/2027), SHA-256 `BD:CB:9A:C1:B2:44:36:C3:6E:A6:A6:B4:92:E1:59:4C:2A:9D:58:54:FD:A2:F7:89:BD:E7:D1:5C:24:0D:FA:2C`.
- Negative certificate for wrong-SAN test: SAN `IP:192.168.1.222`, signed by the same CA.
- CA private key kept only on the PC in a temporary folder, never copied to the Pi, never committed; server private key only on the PC and accessible to the probe process. Everything removed at the end of Phase 0.

### Procedure verified on the Pi

1. Copy of only the public `ca.crt` certificate to the Pi (`/tmp/pf-phase0-ca.crt`).
2. Administrative installation: `/usr/local/share/ca-certificates/pfmonitor-phase0-ca.crt` (root:root 0644) + `update-ca-certificates` (1 added).
3. Verification: `openssl verify -CAfile /etc/ssl/certs/ca-certificates.crt /usr/local/share/ca-certificates/pfmonitor-phase0-ca.crt` → OK.
4. HomeCanvas restart: `systemctl --user restart homecanvas.service` → active.

### Test results from the Pi

| Test | Command/client | Outcome |
|---|---|---|
| Unknown CA (before installation) | `curl https://192.168.1.213:8765/v1/health` | **rejected**: exit 60 `unable to get local issuer certificate` |
| Unknown CA (before installation) | Dio 5.11.1 / `dart:io` | **rejected**: `CERTIFICATE_VERIFY_FAILED: unable to get local issuer certificate` |
| Explicit test CA | `curl --cacert /tmp/pf-phase0-ca.crt` | **200** HTTP/2, body `{"status":"ok","version":"0.1.0-phase0"}` |
| Negotiation | `openssl s_client -CAfile /tmp/pf-phase0-ca.crt` | TLSv1.3, `TLS_AES_256_GCM_SHA384`, peer `CN=PFMonitor Phase 0 Probe`, `rsa_pss_rsae_sha256` |
| CA in the system trust store | `curl https://192.168.1.213:8765/v1/health` | **200** HTTP/2 |
| CA in the system trust store | **Dio 5.11.1** (same options as `httpClient()`: connect 2 s, receive 4 s, `followRedirects: false`) | `/v1/health` **200**, `/v1/stats` **200** |
| CA in the system trust store | `dart:io HttpClient` | `/v1/health` **200** |
| Wrong SAN (cert with SAN `192.168.1.222`) | `curl` | **rejected**: `no alternative certificate subject name matches target ipv4 address '192.168.1.213'` |
| Wrong SAN | Dio / `dart:io` | **rejected**: `CERTIFICATE_VERIFY_FAILED: IP address mismatch` |
| Cleartext HTTP on port 8765 | `curl http://...` | **no HTTP response** (exit 52 empty reply) |
| Unsupported method | `POST /v1/stats` | **405** |
| Unknown path | `GET /other` | **404** |
| TLS from PC with untrusted CA | Windows curl/Schannel | **rejected**: `SEC_E_UNTRUSTED_ROOT` |

The real client on the Pi (Dart runtime 3.14.3 and Dio 5.11.1, same options used by HomeCanvas) accepts the CA installed in the system trust store with standard TLS verification: **no callback ignoring TLS errors, no HTTP fallback**.

### Production notes (expiry, renewal, rotation, cleanup)

- Phase 0 certificates were test certificates (CA 30 days, server 14 days) and have been removed.
- In production the server certificate must include the SAN with the reserved IPv4 address (`192.168.1.213`) and must be renewed before expiry by rotating key/certificate on the PC side and restarting the service, without touching the Pi trust store.
- CA rotation requires: new CA, new server certificate signed by the new CA, installation of the new public certificate on the Pi with `update-ca-certificates`, HomeCanvas restart and removal of the old public certificate from the Pi. The CA private key must never be used by the service nor copied to the Pi or committed.
- The CA installation procedure on the Pi remains a separate administrative step to be performed via SSH (as in Phase 0), documented in Phase 3.

## 6. Firewall and isolation

Windows Firewall rule created for the probe:

- Name: `PFMonitor Phase0 Probe` (Enabled, Inbound, Allow).
- Profile: **Private** only.
- Protocol/port: **TCP 8765** (local), RemotePort Any.
- Program: `C:\ProgramData\PFMonitorProbe\HomeCanvasPcStats.Probe.exe` (exact path).
- LocalAddress: Any; **RemoteAddress: `192.168.1.221`** (Pi IP only).
- InterfaceType: Any; EdgeTraversalPolicy: Block.

Checks:

- Single listener: `192.168.1.213:8765` (no listener on `0.0.0.0`, no HTTP listener).
- From the Pi: HTTPS requests to `/v1/health` and `/v1/stats` **working** (200) both with probe run by non-elevated `zimos` and by `pfprobe`; cleartext HTTP refused.
- From a second LAN host (phone `192.168.1.164`, same Wi-Fi network): `https://192.168.1.213:8765/v1/health` → **timeout, connection failed**.
- ICMP ping from the Pi to the PC does not respond (blocked by default by Windows Firewall), but it is not required by the contract.

## 7. Measured resources

Self-contained single-file `win-x64` ReadyToRun probe with Kestrel/ASP.NET Core (not the final service), 12 logical processors.

### Budget reference

| Parameter | Budget | Measured | Outcome |
|---|---|---|---|
| Working set | ≤ 40 MB | 77.4 MB at idle; 82.4–82.9 MB average while polling (max 84.4 MB); private bytes 24.2–27.7 MB | **over budget** (probe) |
| Average CPU while polling every 2 s | < 0.5% | **0.162%** of total capacity (1.95% of one core) | **ok** |
| CPU at idle | ≈ 0 | 0.078 s of CPU in 60.1 s = **0.011%** of total capacity (0.13% of one core) | **ok** |

### Measurement details

- **At idle (60 s, no requests):** CPU 0.0781 s; average working set 77.40 MB (min 76.67, max 78.30); average private bytes 24.24 MB (max 24.57); 16 threads, 749 handles.
- **Polling at fixed 2.0 s period (like the widget's `refresh: 2`), 24 `GET /v1/stats` requests from the Pi, probe run as `pfprobe`:**
  - 24/24 HTTP 200 responses in 48.2 s; average response time 0.586 s (min 0.567 s, max 0.621 s).
  - Average response body 254 B (6,090 B total); Pi `wlan0` counters: 144,731 B rx + 98,889 B tx = 243,620 B in 48.2 s (~5.05 KB/s, ~10.2 KB per request including TLS handshake per curl connection and SSH traffic).
  - Probe process: 1.016 s of CPU in 52.2 s → 0.162% total capacity (1.945% of one core); average working set 82.44 MB (78.21–83.93); average private bytes 27.60 MB (max 29.14).
- **Pi-side latencies (probe as zimos, same TLS characteristics):** `/v1/health` 0.125 s the first time (TLS handshake ~45–50 ms + warm-up) then ~0.050 s; `/v1/stats` cold 0.600 s, within cache 0.050 s, recomputation after 1.2 s 0.584 s.
- **Note:** the working set exceeds the ≤40 MB target. The probe includes ASP.NET Core/Kestrel and LHM in a self-contained R2R package; in Phase 3 the final service must be measured and optimization evaluated (lighter HTTPS stack, GC configuration, dependencies) or an explicit budget revision. CPU and latencies are well within limits.

## 8. Cleanup and retained items

### Removed

- On the Pi: test CA public certificate removed from `/usr/local/share/ca-certificates/` with `update-ca-certificates --fresh` (0 occurrences of the CA in the system bundle; `curl` again rejects with `unable to get local issuer certificate`); `/tmp/pf-phase0-tls` and `/tmp/pf-phase0-ca.crt` removed; HomeCanvas restarted and verified active.
- On the PC: temporary probe, sources and test certificates (including private keys), firewall rule `PFMonitor Phase0 Probe`, local user `pfprobe` and its profile, folder `C:\ProgramData\PFMonitorProbe` and temporary files; final verification with the elevated cleanup script (user, rule, folders absent).

### Retained for subsequent phases

- .NET 10 SDK 10.0.405.
- HVCI/VBS enabled (Memory Integrity).
- PawnIO 2.2.0 installed (driver/service active) — required for issue #22 and subsequent phases.
- Private Ethernet network profile and DHCP reservation `192.168.1.213` on the router.
- HomeCanvas v2.1.1 on the Pi with no changes to the trust store (test CA removed).

## 9. Decision and follow-up

- Outcome recorded in issue #1: **GO with caveat #22**.
- Issue #22 created with: goal (CPU temperature with least privileges), impediment encountered (default PawnIO ACL `D:P(A;;GA;;;SY)(A;;GA;;;BA)`), user decision, activities for option B (PawnIO device ACL restricted to the service account SID, idempotence/reversibility in installer/uninstaller, positive and negative tests, documentation) and acceptance criteria.
- `PIANO_PC_STATS.md` and `AGENTS.md` updated to reflect the outcome and temporary behavior: `cpu.temp: null` with `issues: ["cpu_temp_unavailable"]`, widget "n/d" ("n/a"), issue #22 to be closed before Phase 5 end-to-end validation.
