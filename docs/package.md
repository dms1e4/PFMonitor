# PFMonitor package 0.1.0

This document describes the 0.1.0 package prepared in Phase 6 (issue #27) while the repository was private. The `dms1e4/PFMonitor` repository is now **public** under the [MIT License](../LICENSE) (published in #29); no GitHub release has been published yet (tracked in #42), so the archive name `PFMonitor-0.1.0-private.zip` is kept for the package prepared in #27. A release package built from the updated public repository (including `LICENSE`, the current widget `0.5.1` with British English l10n, certificate fingerprint pinning, Windows provenance, RFC 1918-only validation, one client per tile and host keep-alive, and the self-signed certificate host change #58) will be prepared in #42 only after explicit user approval.

The package contains the monorepo sources, the Windows host self-contained for `win-x64`, the guided Windows wizard (#39), the host self-contained ZIP, the single-file Custom widget, the documentation, version, checksum, third-party notices/licenses and references to PawnIO. **It does not contain PawnIO** nor tokens, private keys or certificates generated during installation.

## 1. Name, version and contents

- **Archive:** `PFMonitor-0.1.0-private.zip` (extracted into any folder, for example `C:\PFMonitor\PFMonitor-0.1.0` or directly `C:\PFMonitor`).
- **Archive checksum file:** `PFMonitor-0.1.0-private.zip.sha256` (`sha256sum` format: `<sha256>  PFMonitor-0.1.0-private.zip`), produced next to the archive.
- **Version:** `VERSION` = `0.1.0`; host `HomeCanvasPcStats 0.1.0` (file version `0.1.0.0`); wizard `PFMonitor.Setup.exe` (file version `0.1.0.0`); widget `dms1e4_pc_stats` `0.4.0` in the package prepared in #27 (the public repository widget is now `0.5.1` after #56/#57/#59 and #60/#61; the #42 release package will contain the updated version); API schema `1`; HomeCanvas `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14).
- **Availability and automatic updates:** the repository is public, but there is no GitHub release yet (tracked in #42); obtain the 0.1.0 package from the owner or build it from a verified commit of the public repository. There are no automatic updates.

Structure after extraction (root `PFMonitor-0.1.0/`):

```text
PFMonitor-0.1.0/
  VERSION                         # 0.1.0
  SHA256SUMS.txt                  # SHA-256 of all package files
  README.md                       # overview, real proof, install and first use
  LICENSE                         # PFMonitor MIT License (in the repository; packages rebuilt after #29)
  THIRD-PARTY-NOTICES.md          # third-party notices and licenses, PawnIO references
  licenses/                       # full MPL-2.0, MIT, Apache/HidSharp, Mono, HomeCanvas-Widgets texts
  assets/readme/hero.svg          # README hero (pure SVG)
  docs/
    install.md                    # step-by-step multi-device user guide
    api.md                        # schema 1 API contract
    package.md                    # this document
    development.md                # developer notes: layout, internals, local checks, evidence
    fase-*.md                    # phase reports and sanitized evidence
  host/
    install.ps1, uninstall.ps1
    InstallerCommon.ps1, InstallerCertificates.ps1, InstallerPawnio.ps1, InstallerVerify.ps1
    build.ps1, build-wizard.ps1
    HomeCanvasPcStats/ ...        # host and Core sources and tests
    PFMonitor.Setup/ ...          # guided Windows wizard sources and tests (#39)
    artifacts/
      publish/win-x64/HomeCanvasPcStats.exe
      publish/wizard-win-x64/PFMonitor.Setup.exe
      packages/HomeCanvasPcStats-0.1.0-win-x64.zip   # self-contained host ZIP
  tools/
    build_package.py              # package creation/verification
    verify-package.ps1            # extracted package verification (version, SHA-256, files)
    export_custom_widget.py, catalogue.py, fake_host.py, test ...
  widgets/dms1e4_pc_stats/        # canonical HomeCanvas add-on
  exports/dms1e4_pc_stats_custom.dart  # single-file Custom widget
  templates/, .github/, app-ref, .flutter-version, ...
```

**Mandatory exclusions:** no `PawnIO_setup.exe` or other PawnIO binary; no `ca.key`, `server.key`, `server.crt`, `ca.crt`, `config.json`, `install.json`, `token.json`, `bundle/`, `*.pfx`, `*.p12`, `*.pdb`, `bin/`, `obj/`, `.app/`, `.git/`, legacy CA scripts (`tools/install-panel-ca.sh`, `tools/test_install_panel_ca.sh`), credentials, tokens, passwords or screenshots with secrets. The check is automatic in `tools/build_package.py` and in `tools/verify-package.ps1`.

## 2. How it is built (reproducible)

The package is built only when the executables published with the documented commands exist (`host/build.ps1` and `host/build-wizard.ps1` require Windows and .NET SDK 10):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1
python3 tools\build_package.py --out dist
```

`tools/build_package.py` (standard library Python 3 + git only):

1. reads `VERSION` and checks that the host and wizard project versions match;
2. copies only **git-tracked** files (no untracked or dirty local files);
3. adds `HomeCanvasPcStats.exe`, `PFMonitor.Setup.exe` and creates the self-contained ZIP `HomeCanvasPcStats-0.1.0-win-x64.zip` containing `HomeCanvasPcStats.exe`;
4. rejects forbidden files, legacy CA scripts, embedded PEM keys/certificates, CRLF shell scripts, PawnIO and build files;
5. generates `SHA256SUMS.txt` for all package files;
6. creates the deterministic archive `dist\PFMonitor-0.1.0-private.zip` and the file `dist\PFMonitor-0.1.0-private.zip.sha256`, then extracts it into a temporary folder and verifies it using the same procedure as `--verify`.

CI (`.github/workflows/check.yml`) runs `tools/test_build_package.py` in the `safety` job and, in the `host` job on Windows, builds host and wizard, creates the package, verifies the checksum and clean extraction with `tools/verify-package.ps1`.

To verify an archive or an already extracted folder:

```powershell
python3 tools\build_package.py --verify dist\PFMonitor-0.1.0-private.zip
python3 tools\build_package.py --verify C:\PFMonitor\PFMonitor-0.1.0
```

## 3. Verifying the package before installation

### 3.1 Verifying the SHA-256 of the downloaded/received archive

Compare the archive SHA-256 fingerprint with the value provided by the package owner and with the attached `.sha256` file (64 hexadecimal characters, case-insensitive):

```powershell
Get-FileHash -Algorithm SHA256 .\PFMonitor-0.1.0-private.zip
Get-Content .\PFMonitor-0.1.0-private.zip.sha256
```

Alternatively, with `sha256sum`:

```bash
sha256sum -c PFMonitor-0.1.0-private.zip.sha256
```

If the values do not match, **do not extract and do not install**: request the package again from its source/owner or rebuild it from a verified commit. The ZIP still contains an internal `SHA256SUMS.txt`: verifying the internal hash alone is not enough to establish provenance (anyone modifying the ZIP could regenerate the internal file too); therefore the archive hash must first be compared with the value published/provided separately.

### 3.2 Verifying the extracted folder

After extracting into a new folder (for example `C:\PFMonitor\PFMonitor-0.1.0`), run:

```powershell
cd C:\PFMonitor\PFMonitor-0.1.0
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
```

The `tools/verify-package.ps1` script (no administrator privileges, changes nothing) checks `VERSION`, `SHA256SUMS.txt` (all files and absence of added/missing files), presence of host, wizard, host ZIP, scripts, widget and licenses, absence of PawnIO/secrets/forbidden files and legacy CA scripts, `HomeCanvasPcStats.exe --version` (`HomeCanvasPcStats 0.1.0`), wizard file version (`0.1.0.0`) and match between `HomeCanvasPcStats.exe` and the executable in the self-contained ZIP. It prints version and SHA-256 of host, wizard and host ZIP; expected output:

```text
Versione: 0.1.0
Host HomeCanvasPcStats.exe: HomeCanvasPcStats 0.1.0; versione file 0.1.0.0; SHA-256 <impronta>
Wizard PFMonitor.Setup.exe: versione file 0.1.0.0; SHA-256 <impronta>
ZIP self-contained host SHA-256: <impronta>
File verificati: <numero>
OK: pacchetto PFMonitor 0.1.0 verificato.
```

English translation of the same output (for reference; the script is not modified, so its literal output remains Italian):

```text
Version: 0.1.0
Host HomeCanvasPcStats.exe: HomeCanvasPcStats 0.1.0; file version 0.1.0.0; SHA-256 <fingerprint>
Wizard PFMonitor.Setup.exe: file version 0.1.0.0; SHA-256 <fingerprint>
Self-contained host ZIP SHA-256: <fingerprint>
Files verified: <number>
OK: PFMonitor 0.1.0 package verified.
```

As a manual alternative, the individual hashes can be checked with `Get-FileHash` and the contents of `SHA256SUMS.txt` (format `<sha256>  <relative path>`); on Linux/Git Bash run `sha256sum -c SHA256SUMS.txt` from the package root.

### 3.3 What the checksum means (and does not mean)

The checksum **detects corruption and modifications** with respect to the expected value, but **does not replace trust in provenance**: a hash provides guarantees only if the reference value was obtained from a trusted and separate source (the package owner, a verified release or a verified commit). The host and wizard are not Authenticode-signed by a project certificate; trust relies on the provenance of the package/source and on comparing hashes.

**There is no automatic update:** the host, wizard and service do not download updates and do not contact remote servers. Every new version (fixes, .NET runtime security patches, LibreHardwareMonitorLib update) must be provided as a new verified package or built from a verified commit, verified with the new SHA-256 and installed with the wizard or the documented manual commands.

## 4. Installation and recovery

Full procedure, checks and troubleshooting: [`docs/install.md`](install.md).

- **Recommended path (PC side):** wizard `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` with UAC (section 2 of `docs/install.md`). The wizard must be started from the extracted package folder: it checks prerequisites, host version/SHA-256, `Private` network, port, explicit PawnIO choice (separate installation with hash/version/signature verification or `cpu.temp` `n/d`), runs `host\install.ps1`, shows the self-signed server certificate's SHA-256 fingerprint with a copy button for the tile, and offers maintenance, uninstallation and `-RemoveData`. No CA is installed on the Pi.
- **Manual fallback:** sections 3–6 of `docs/install.md` (`host\install.ps1 -PanelIp ... -ListenAddress ... -PanelUser ... -GenerateToken`, `Certificate fingerprint (SHA-256)` output, `-Verify`).
- **HomeCanvas widget:** section 7 of `docs/install.md` — third-party library `dms1e4/PFMonitor` from the public repository (recommended, verified in #29) or single-file Custom widget `exports\dms1e4_pc_stats_custom.dart` as local/fallback path. To adjust the tile size, besides resizing, it is recommended to use **Text size** from the web dashboard (tile editor → Widget panel → `Save to panel`).
- **Recovery/reset to a clean state:**
  1. extract the package into a new folder and verify it (section 3);
  2. if the host is still installed and working without data changes, a reinstall/update from the package without `-GenerateToken` preserves existing self-signed server certificate, key and token; legacy CA files are removed from `C:\ProgramData\HomeCanvasPcStats`; verify with `install.ps1 -Verify`;
  3. if starting from scratch or the PC was lost: uninstall any existing host with `uninstall.ps1` (to also remove data, **irreversible**, `-RemoveData`), run the wizard (or the manual commands) from the extracted package, copy the new `Certificate fingerprint (SHA-256)` shown by the installer/wizard, and update `Address`, `Certificate fingerprint (SHA-256)` and `Token` in the widget. No CA needs to be installed on the Pi; if an older version installed `pfmonitor-host-ca.crt`, remove it with the cleanup procedure in section 6/11.3 of `docs/install.md`;
  4. if the PC has been rebooted/formatted, verify that the firewall rule and service are present with `install.ps1 -Verify -PanelIp <IP_PI>` and `Get-Service HomeCanvasPcStats`;
  5. full details, including removing the widget, any legacy CA from the Pi and uninstalling PawnIO separately, in section 11 of `docs/install.md`.

## 5. Licenses, notices and PawnIO

- [`LICENSE`](../LICENSE): PFMonitor source code is released under the MIT License.
- [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md): included components (LibreHardwareMonitorLib `0.9.6` MPL-2.0 and dependencies, .NET runtime MIT, HomeCanvas-Widgets MIT) and texts in `licenses/`.
- **PawnIO is not included in the package:** the license and redistribution of the artifact have not been verified/approved. Only the official references (<https://github.com/namazso/PawnIO> and <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO>) and the verified data of PawnIO 2.2.0 (SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version `2.2.0.0`, Authenticode signature `namazso.eu`) remain. In the wizard the user can choose whether to install PawnIO separately with consent and verification or accept `cpu.temp` `n/d` / `cpu_temp_unavailable`.
