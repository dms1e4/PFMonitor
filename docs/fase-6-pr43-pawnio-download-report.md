# Phase 6 Report — Guided PawnIO 2.2.0 download in the Windows wizard (#43)

- **Date:** 22/12/2026
- **Issue:** #43 — `[Fase 6][Follow-up #39] Download guidato di PawnIO dal repository ufficiale dopo consenso esplicito`
- **Branch:** `fase-6/pawnio-download-guidato` (from updated `main`)
- **Status:** implemented; explicit user approval of scope and source/URL recorded on 22/12/2026; automated tests and live download/verification on the target PC completed; documentation updated. No PawnIO installer was executed in the live check (the device was already present and the session was non-elevated), and no driver/ACL/service change was made.
- **Evidence:** sanitized only; no token, password, private key, private certificate or other secret is transcribed or logged.

## 1. Explicit approval and verified official source

Issue #43 required explicit user approval for the change of scope and for the source/URL used by the download. On 22/12/2026 the user explicitly approved:

1. the scope change: an optional guided download in the Windows wizard, only after explicit user action and consent, with mandatory SHA-256/version/Authenticode verification and a separate default-No confirmation before execution, and no PawnIO artifact in the repository or package;
2. the fixed source URL for PawnIO **2.2.0**:
   <https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe>
   (no `latest` URL; another version requires new verification/approval);
3. a temporary download of the official installer on the target PC **only for manual verification** (hash/version/signature) with deletion of the temporary file, without running the installer or changing driver/ACL.

Source verification performed before approval and implementation:

- the source repository <https://github.com/namazso/PawnIO> is source-only; its README states that downloads are at <https://pawnio.eu>;
- <https://pawnio.eu> links to the official releases repository `namazso/PawnIO.Setup` and its latest installer;
- GitHub release `2.2.0` of `namazso/PawnIO.Setup` publishes the single asset `PawnIO_setup.exe` (3,410,960 bytes) with digest `sha256:1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, matching the Phase 0 verified data (`docs/fase-0-report.md`, `docs/fase-3-pawnio-acl-report.md`);
- the fixed tag URL above was already the URL recorded in the Phase 5 end-to-end evidence (`docs/fase-5-e2e-report.md`).

## 2. Implementation

### 2.1 `host/PFMonitor.Setup.Core/PawnIoDownload.cs`

- `PawnIoDownloadPolicy`: fixed `OfficialDownloadUrl` (2.2.0 exact tag), expected size `3410960` bytes, default maximum `32 MiB`, maximum 5 redirects, strict initial-URL validation (HTTPS, port 443, host `github.com`, exact path, no query/fragment/userinfo) and HTTPS-only redirect allowlist (`github.com`, `release-assets.githubusercontent.com`, `objects.githubusercontent.com`, no userinfo, port 443).
- `PawnIoDownloader`: uses the supplied `HttpMessageHandler` with automatic redirects disabled (the wizard service sets `AllowAutoRedirect = false`), handles redirects manually only against the allowlist, rejects non-200 responses, declared/streamed oversized or unexpected sizes, and verifies the streaming SHA-256 against `PawnIoPolicy.ExpectedSha256` before atomically moving the temporary `.part` file to the destination. Any failure deletes the temporary file (and a previous destination file is removed at start so stale artifacts are never reused).
- Clear actionable messages for TLS errors (without disabling or bypassing TLS verification), network/DNS/proxy/firewall issues, cancellation/timeout, HTTP statuses, disallowed redirects, too many redirects, invalid size and hash mismatch; every failure mentions the manual fallback (`Sfoglia...` / `Verifica artefatto`) where useful.
- Temporary destination: `%TEMP%\PFMonitor-Setup\PawnIO_setup-2.2.0.exe`.
- Consent text builder (`BuildConsentText`): shows the fixed URL and temporary destination, states that download starts only after explicit consent, that the file is not executed automatically, that SHA-256/version/Authenticode verification is mandatory, that installation requires a second explicit confirmation (default No), that no artifact is bundled and that HVCI/blocklist are not modified.

### 2.2 `host/PFMonitor.Setup/PawnIoDownloadService.cs`

- Uses `SocketsHttpHandler` with `AllowAutoRedirect = false`, `UseCookies = false`, `AutomaticDecompression = DecompressionMethods.None`, `ConnectTimeout = 20 s`, pooled connection lifetime `2 min`, and `HttpClient` timeout `2 min`; no certificate validation callback or TLS bypass is present.

### 2.3 `host/PFMonitor.Setup/PawnIoPolicy.cs`

- Added `OfficialDownloadUrl` and updated explanation/verified-data texts to describe the explicit-consent guided download, fixed URL, mandatory verification, no bundled artifact and unchanged HVCI/blocklist rules.
- Existing `Validate` rules are unchanged and remain mandatory for both downloaded and manually selected artifacts (SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version `2.2.0.0`, valid Authenticode signer `namazso.eu`).

### 2.4 `host/PFMonitor.Setup/WizardForm.cs`

- Added **Scarica installer ufficiale 2.2.0...** ("Download official installer 2.2.0...") on the PawnIO page, enabled only when **Installa PawnIO (per la temperatura CPU)** is selected and the wizard is not busy; the skipped choice remains selected by default.
- Clicking the button opens a confirmation dialog built by `PawnIoDownloadPolicy.BuildConsentText` with default **No**. The download starts only after **Yes**.
- The download shows progress; on success the wizard calls the existing `WindowsSystemProbe.InspectPawnIoArtifact` and `PawnIoPolicy.Validate` (hash, file version, Authenticode signature). If validation fails the downloaded file is deleted, cleared from the path box and reported; **Installa PawnIO (con conferma)...** stays disabled and **no execution** occurs.
- If validation succeeds, the existing separate installation confirmation (default **No**) remains the only way to execute the installer; after a successful installation, or on validation failure, or when the form is disposed, the wizard deletes the temporary downloaded file. The manual **Sfoglia...** flow cleans any tracked temporary download and remains available.
- UI layout adjusted so all controls remain within the page and panel bounds at default and minimum window size; the welcome page, prerequisite/security summary and PawnIO status texts were updated coherently.

### 2.5 Tests and CI

- New `host/PFMonitor.Setup.Core.Tests/PawnIoDownloadTests.cs`: 12 deterministic tests with a fake `HttpMessageHandler` and **no real network**, covering URL/redirect policy, consent/explanation text, successful direct and redirected download, disallowed and HTTP redirects, too many redirects, HTTP 404/actionable errors, hash mismatch deletion, declared/streamed size limits, no-Content-Length stream cap, TLS/network/timeout error mapping, destination cleanup and invalid configuration/path.
- Extended `host/PFMonitor.Setup.Tests/WindowsProbeTests.cs`: download button/status present and disabled until the PawnIO install choice is selected, PawnIO panel controls within panel bounds, existing form construction and layout checks.
- Updated `host/tests/installer-scripts.tests.ps1` static checks: explicit consent builder, download action/service, temporary-file cleanup, mandatory validation, default-No confirmations, fixed URL/no `latest`, redirect allowlist/no automatic redirects, no TLS bypass, and no PawnIO artifact in the repository/package.
- CI already executes `PFMonitor.Setup.Core.Tests` (Ubuntu and Windows), `PFMonitor.Setup.Tests` (Windows) and `host/tests/installer-scripts.tests.ps1` in its `core` and `host` jobs; the new tests are part of those projects and run offline.

## 3. Verification results

### 3.1 Automated checks (22/12/2026)

| Check | Result |
|---|---|
| `dotnet test host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj -c Release --nologo` | **75/75 PASS** (63 existing + 12 new downloader tests, no real network) |
| `dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release --nologo` | **8/8 PASS** |
| `dotnet build host/PFMonitor.Setup/PFMonitor.Setup.csproj -c Release --nologo` | **PASS** |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **21/21 PASS** |

### 3.2 Live manual verification on the target PC (22/12/2026, sanitized)

Performed with a temporary console harness outside the repository that called the production `PawnIoDownloadService` and `WindowsSystemProbe.InspectPawnIoArtifact` + `PawnIoPolicy.Validate`; the session was non-elevated so the installer was not run and no service/driver/ACL was changed. The PawnIO device `ROOT\PAWNIO\0000` was already present on the PC. The temporary downloaded file was deleted after verification.

Sanitized output:

```text
Url=https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe
Destination=C:\Users\zimos\AppData\Local\Temp\PFMonitor-Setup\PawnIO_setup-2.2.0.exe
ExpectedSize=3410960
ExpectedSha256=1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032
ExpectedVersion=2.2.0.0
ExpectedSigner=namazso.eu
DownloadSuccess=True
Bytes=3410960
Sha256=1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032
FileVersion=2.2.0.0
SignatureStatus=Valid
SignerName=namazso.eu
SignerSubject=E=admin@namazso.eu, CN=namazso.eu, O=namazso, L=Debrecen, C=HU
Validation=True
Summary=PawnIO 2.2.0 verificato: SHA-256 1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032 coincide, versione file 2.2.0.0, firma Authenticode valida (namazso.eu).
TempFileExistsAfterCleanup=False
```

The WinForms consent button/click-through was not performed manually in this non-elevated session; the form construction, control bounds, enabled/disabled behavior, consent text and full downloader/verification logic were verified by the automated tests above, and the production download+verification path was verified live on the target PC. No secret was involved or logged.

## 4. Security guarantees maintained

- No download starts automatically or silently: explicit button action + default-No confirmation; no background or startup download.
- Only the fixed official 2.2.0 URL is allowed; no `latest` URL; redirects only to HTTPS GitHub release-asset hosts, maximum 5; standard TLS verification with no bypass/accept-all callback.
- Mandatory SHA-256, file version and Authenticode signature verification before execution; separate explicit confirmation (default No) before running the installer, exactly as in #39.
- No PawnIO artifact in the repository or package; temporary downloaded file is in `%TEMP%` and deleted on failure, successful installation or wizard disposal.
- No change to HVCI, driver blocklist, service account (`NT SERVICE\HomeCanvasPcStats`) or the restricted PawnIO ACL; `install.ps1`/`uninstall.ps1` unchanged.
- Manual **Sfoglia...** selection and **Continua senza PawnIO** (`cpu.temp: n/d`/`cpu_temp_unavailable`) remain available.
- No token or secret is involved in the download/verification path or written to logs/UI status; the token handling is unchanged.

## 5. Documentation updated

- `docs/install.md`: sections 2.3 (explicit guided download vs manual installer), 2.8 troubleshooting, 3.4 manual/fallback PawnIO procedure, 12 security notes; fixed source URL and errors/actions.
- `README.md`: install description, wizard step, features, prerequisites and project status.
- `docs/development.md`: layout, wizard implementation, security rules, build/run notes, test counts, evidence and follow-up status.
- `docs/package.md`, `THIRD-PARTY-NOTICES.md`, `AGENTS.md`, `PIANO_PC_STATS.md`: official releases URL/fixed 2.2.0 URL, no bundled artifact, explicit-consent behavior and issue status.

No new GitHub release, tag, asset publication or catalogue PR was created; release v0.1.0 remains unchanged.
