# Guided host/CA setup and verification report — issue #23

- **Date:** 19/12/2026
- **Issue:** #23 — guided host/CA setup, Pi scripts and post-installation verification
- **Branch:** `fase-3/setup-guidato-host-ca`
- **PR:** #32 — CI checks green (Safety and tools, Core tests Ubuntu, Host build and tests Windows, Widget compatibility)
- **Status:** **completed and verified on the real Windows PC and Raspberry Pi** (19/12/2026, sanitized output without token, private keys or private certificates). Automated tests, local TLS harness and CI checks green.

## 1. Changes

- `host/InstallerCertificates.ps1`: generation of local CA (RSA 3072, SHA-256, 3650 days) and server certificate (RSA 2048, SAN `IP:<listen IP>`, EKU `serverAuth`, 397 days); PEM/DER validation, key/certificate, signature, SAN, expiries; idempotent plan (`created`, `kept`, `renewed-server`, `rotated-ca`) with automatic server renewal within 30 days/IP change and CA rotation within 90 days or on `-RotateCa`; export of only the public `ca.crt` (default `%ProgramData%\HomeCanvasPcStats\ca.crt`, customizable with `-ExportCaTo`) with prohibition against overwriting `ca.key`/`server.key`/config/token; final summary with URL, expiries, CA path, exact `scp`/`ssh` commands, DHCP/firewall IP note, rule update, renewal, rotation and verification commands, without ever accepting or printing the token.
- `host/InstallerCommon.ps1`: ACLs with `-ExcludeService` option (CA key accessible only to SYSTEM/Administrators), atomic write with ACL applied to the temporary file before replacement, common functions also loaded by tests.
- `host/InstallerVerify.ps1`: verifies Windows service/account/path, exact firewall rule (TCP/port/program/Private/PC IP/exact panel IP), certificate/CA validity and matching of exported `ca.crt`, `GET /v1/health` via HTTPS with TLS verification anchored to the local CA and installed server certificate (no permissive callback), token handling (`200` with token available, `401` with `WWW-Authenticate: Bearer` if the token is unavailable, rejection of wrong token) and actionable messages without secrets.
- `host/install.ps1`: default managed mode (automatic CA/server), `-ExportCaTo`, `-RenewCertificate`, `-RotateCa`, `-PanelUser`, final summary, automatic post-installation verification and `-Verify` mode; advanced mode with external certificate preserved. No PawnIO download/installation, no change to the device ACL or HVCI. Token printed once and absent from files, metadata and summary.
- `tools/install-panel-ca.sh`: idempotent Pi script; rejects files with private keys or non-CA/expired certificates, installs only the public certificate in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` (root:root 0644, atomic replacement), runs `update-ca-certificates`, verifies with `openssl verify` against the system bundle, restarts user `homecanvas.service` if present and prints a clear result.
- `tools/test_install_panel_ca.sh`: Linux test (CI) that verifies rejection of private key/non-CA, installation, trust in the system bundle, idempotence, absence of duplicate/temporary/private-key files and trust store restoration.
- `.github/workflows/check.yml`: added the step `The panel CA installer is idempotent and safe` in the `safety` job.
- `host/tests/installer-scripts.tests.ps1`: automated tests extended to 16 cases (including idempotent metadata between creation and reinstallation).
- `.gitattributes`: `*.sh text eol=lf` to prevent a Windows checkout from converting Pi scripts to CRLF; surfaced during the real test (`env: 'bash\r'`).
- Fixes surfaced from real verification: expiries in `install.json` normalized to the second (byte-for-byte idempotent reinstallation; previously only millisecond formatting changed) and parsing of RSA components with a leading zero byte correctly realigned before `ImportParameters`.
- `README.md`: documented guided setup, Pi commands, `-Verify`, renewal/rotation, CA export, ACLs and DHCP/firewall IP note.

## 2. Automated verifications run locally (19/12/2026)

| Check | Outcome |
|---|---|
| `host/tests/installer-scripts.tests.ps1` (Windows PowerShell 5.1) | **16/16 PASS** |
| Roundtrip of 120 RSA 1024 keys with a leading zero-byte component (targeted parser/ImportParameters check) | **PASS** |
| `dotnet test host/HomeCanvasPcStats.Tests/...` (Core) | **192/192 PASS** |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/...` (Windows) | **25/25 PASS** |
| `host/build.ps1` self-contained single-file `win-x64` publish | **PASS**, a single `HomeCanvasPcStats.exe` |
| `bash -n tools/install-panel-ca.sh` and `tools/test_install_panel_ca.sh` | **PASS** |
| `tools/test_install_panel_ca.sh` on Ubuntu (CI PR #32, `Safety and tools` job) | **PASS** |
| CI PR #32: `Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility` | **PASS** (the `Publish the catalogue` job is skipped as expected on PRs) |

PowerShell test coverage: CA and server certificate generation/validation with IP SAN, rejection of wrong SAN/key, export of only the public part and blocking overwriting of `ca.key`, byte-for-byte idempotence, server renewal without changing the CA, CA rotation, IP/SAN change, automatic expiries, corrupted CA/server, `-ExcludeService` ACL, minimal summary content (URL, CA, `scp`/`ssh`, DHCP, renewal/rotation/`-Verify`) and absence of the token from files, metadata, summary and verification output, verification flow with outcomes and actionable messages.

Additional local manual verifications (temporary material outside the repository and removed):
- Certificates generated by the functions: `openssl verify -CAfile ca.crt server.crt` → `OK`; valid PKCS#8 keys; matching server public key; SAN `IP:192.168.1.213`; CA `CA:TRUE`/`keyCertSign`; server `CA:FALSE`/`serverAuth`.
- Temporary HTTPS harness on `192.168.1.213` with test CA/certificate: `Invoke-HostHealthRequest` passed the cases `200` without token, expected `401` with token required and unavailable, `200` with valid token and rejected wrong token, listener certificate different from `server.crt`, wrong IP SAN and closed port; no token appeared in output or messages. Temporary keys were removed.

## 3. Manual verification on the real PC/Pi — PASS (19/12/2026)

Environment: PC `SIMONE` (`192.168.1.213`, private Ethernet network, IP reserved via DHCP), Pi `raspi-canvas` (`192.168.1.221`, SSH user `semos`), administrator PowerShell on the PC. Sanitized output: the token value was not transcribed in this report nor in the repository files.

### 3.1 Initial installation (PC)

Command: `.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -PanelUser semos -GenerateToken`.

- Generated local CA and server certificate with SAN `IP:192.168.1.213`; initial expiries CA `2036-12-16 13:49 UTC`, server `2028-01-20 13:49 UTC`.
- Token shown only once (value redacted).
- Post-installation check `OK`: service `HomeCanvasPcStats` running with `NT SERVICE\HomeCanvasPcStats`; firewall rule `HomeCanvasPcStats HTTPS` restricted to TCP/8765, Private profile, `192.168.1.213`, panel IP `192.168.1.221`; certificates/CA valid; `GET /v1/health` via HTTPS with TLS and CA verification `HTTP 200, token accettato, versione 0.1.0` ("HTTP 200, token accepted, version 0.1.0").
- Summary printed with URL `https://192.168.1.213:8765/v1/stats`, `C:\ProgramData\HomeCanvasPcStats\ca.crt`, exact `scp`/`ssh` commands, DHCP reservation note for the panel IP, rule update, server renewal, CA rotation and `-Verify` commands; no token in the summary.
- ACLs verified: `ca.key` only `NT AUTHORITY\SYSTEM` and `BUILTIN\Administrators` (FullControl), **without** service SID; `ca.crt`, `server.crt`, `server.key`, `token.json`, `config.json`, `install.json` with SYSTEM/Administrators FullControl and `NT SERVICE\HomeCanvasPcStats` ReadAndExecute.
- Contents verified: `config.json` = `listenAddress=192.168.1.213`, `port=8765`, `tokenRequired=true`; `token.json` only `algorithm`, `salt`, `hash` fields; public `ca.crt` without `PRIVATE KEY`; `install.json` with non-secret metadata and expiries.

### 3.2 Idempotent reinstallation and `-Verify`

- Reinstallation without `-GenerateToken`: CA and certificate preserved, **no token printed**, check `OK` with `HTTP 401 atteso senza token` ("expected HTTP 401 without token") (the cleartext token is not stored on the PC). The first test showed that only the millisecond formatting in `install.json` changed: fixed in the code (expiries normalized to the second) and retried; after alignment, two consecutive reinstallations gave `File cambiati dopo reinstallazione: nessuno` ("files changed after reinstallation: none") on all files (`ca.crt`, `ca.key`, `server.crt`, `server.key`, `config.json`, `token.json`, `install.json`).
- `-Verify -PanelIp 192.168.1.221`: all checks `[OK]`, exit `0` (`HTTP 401 atteso senza token` — "expected HTTP 401 without token").
- `-Verify -PanelIp 192.168.1.222` (wrong panel IP): exit `1` with `[FAIL] Regola firewall ... IP del pannello atteso 192.168.1.222, trovato 192.168.1.221` ("[FAIL] Firewall rule ... expected panel IP 192.168.1.222, found 192.168.1.221") and recreation command; the other checks remain `[OK]`.
- Service stopped (`Stop-Service HomeCanvasPcStats`): `-Verify` exits `1` with `[FAIL] Servizio ... non in esecuzione` ("[FAIL] Service ... not running") and listener unreachable; after restarting the service, `-Verify` exits `0` with all `[OK]`.

### 3.3 CA installation on the Pi

- Before installation, `curl` from the Pi to `https://192.168.1.213:8765/v1/health`: TLS rejection `unable to get local issuer certificate` (CA not yet trusted).
- First script execution attempt failed due to CRLF line endings on the script copied from Windows (`env: 'bash\r'`); no change to the trust store. Repository fixed with `.gitattributes` (`*.sh text eol=lf`) and the script recopied with LF.
- First run of `tools/install-panel-ca.sh /tmp/pfmonitor-ca.crt`: public cert installed in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` (`root:root 0644`, 1448 bytes), `update-ca-certificates` `1 added, 0 removed`, `openssl verify` against the system bundle `OK`, `HomeCanvas riavviato: homecanvas.service attivo.` ("HomeCanvas restarted: homecanvas.service active."), final result `OK`.
- Second run: `0 added, 0 removed`, `openssl verify` `OK`, HomeCanvas restarted/active, result `OK` (idempotent, no duplicate).
- Checks from the Pi: file present `root root 1448`, `openssl verify -CAfile /etc/ssl/certs/ca-certificates.crt ...` `OK`, `systemctl --user is-active homecanvas.service` `active`; `curl https://192.168.1.213:8765/v1/health` without token `HTTP=401` (TLS accepted with the system CA). No private key transferred or saved on the Pi.

### 3.4 Server certificate renewal (`-RenewCertificate`)

- Hashes before/after: `ca.crt` unchanged (`True`), `ca.key` unchanged (`True`), `server.crt` renewed (`True`), `server.key` renewed (`True`).
- Output: `Certificato server rinnovato con la CA locale esistente ...; nessuna azione richiesta sul Pi.` ("Server certificate renewed with the existing local CA ...; no action required on the Pi."), server expiry `2028-01-20 13:59 UTC`, post-installation check `OK` (`HTTP 401 atteso senza token` — "expected HTTP 401 without token"), summary note `Certificato server rinnovato con la stessa CA: nessuna modifica necessaria sul Pi.` ("Server certificate renewed with the same CA: no change necessary on the Pi."), no `Token:` line.
- From the Pi with the same CA: `curl .../v1/health` continues to respond `HTTP=401` with no action on the trust store.

### 3.5 CA rotation (`-RotateCa`)

- Hashes before/after: `ca.crt`, `ca.key`, `server.crt`, `server.key` all changed (`True`); new expiries CA `2036-12-16 14:00 UTC`, server `2028-01-20 14:00 UTC`; post-installation PC check `OK` (`HTTP 401 atteso senza token` — "expected HTTP 401 without token"), note `CA locale nuova o ruotata` ("new or rotated local CA") in the summary.
- From the Pi with the old CA: `curl .../v1/health` rejected at TLS level (`curl: (35) TLS connect error ...`, `HTTP=000`, no application response).
- New `ca.crt` copied to the Pi and `install-panel-ca.sh` run: cert replaced in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt`, `update-ca-certificates` `0 added, 0 removed` (bundle regenerated from the replaced local file), `openssl verify` `OK`, `HomeCanvas riavviato: homecanvas.service attivo.` ("HomeCanvas restarted: homecanvas.service active."), result `OK`.
- From the Pi: `curl .../v1/health` again `HTTP=401`; on the PC `-Verify -PanelIp 192.168.1.221` exit `0` with `OK`.

### 3.6 Integrity and absence of secrets

- `Win32_DeviceGuard`: `VirtualizationBasedSecurityStatus = 2`, `SecurityServicesRunning = {2}` (HVCI/VBS active).
- Device security descriptor `ROOT\PAWNIO\0000`: value read after the tests consistent with the default security descriptor documented in Phase 0; no change performed by installer or script.
- Application Event Log, provider `HomeCanvasPcStats`: no error entries.
- No token printed by reinstallations, renewal, rotation or `-Verify`; no token in `config.json`, `install.json`, `token.json`, summary or evidence.
- Final state left installed and working (service `Running`, HomeCanvas `active`, current CA on the Pi) for subsequent verifications; for removal use `uninstall.ps1 -RemoveData` and remove the CA from the Pi as in `docs/fase-3-report.md`.

No change was made to PawnIO, the device security descriptor or HVCI.
