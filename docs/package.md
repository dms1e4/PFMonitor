# PFMonitor release package 0.2.0

This document describes the public PFMonitor **v0.2.0** release package published on GitHub: <https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0>. The `dms1e4/PFMonitor` repository is public under the [MIT License](../LICENSE) (#29). The package contains the monorepo sources, the Windows host self-contained for `win-x64`, the restyled guided Windows wizard (#39/#45), the non-administrator notification-area status indicator `PFMonitor.Tray.exe` (#44), the host self-contained ZIP, the single-file Custom widget, the documentation, version, checksums, third-party notices/licenses and references to PawnIO. **The package does not contain PawnIO** nor tokens, private keys or certificates generated during installation.

The widget `dms1e4_pc_stats` `0.5.1` was approved and merged into the official HomeCanvas catalogue in `vwillcox/HomeCanvas-Widgets#14` on 21/12/2026; this package ships widget `0.5.2` (#66/#67), ready for the single-file Custom widget path and the HomeCanvas third-party library `dms1e4/PFMonitor`. Syncing `0.5.2` and its Italian translation (#62) upstream requires separate explicit approval.

## 1. Release assets, name and version

- **Release archive:** `PFMonitor-0.2.0-windows-x64.zip` (extract it into any new folder, for example `C:\PFMonitor\PFMonitor-0.2.0`; the package root inside the archive is `PFMonitor-0.2.0/`). **Verified v0.2.0 archive SHA-256:** `d42aac061bd99f196285d0d65440b14f98afa7c4a8e9aebe3929ddf9e8cc5cf0` (also in the release body and `PFMonitor-0.2.0-SHA256SUMS.txt`; evidence in [`fase-6-release-0.2.0-report.md`](fase-6-release-0.2.0-report.md)).
- **Separate release checksum asset:** `PFMonitor-0.2.0-SHA256SUMS.txt` (`sha256sum` format). Its first line is `<sha256>  PFMonitor-0.2.0-windows-x64.zip`; the following lines list the SHA-256 of the host, wizard and tray executables and of `exports/dms1e4_pc_stats_custom.dart` with paths relative to the folder containing the extracted `PFMonitor-0.2.0/` folder (for example `PFMonitor-0.2.0/host/artifacts/publish/win-x64/HomeCanvasPcStats.exe`). The same archive SHA-256 is reported in the release body on GitHub.
- **Source archives:** the automatic GitHub `Source code (zip)` / `Source code (tar.gz)` archives for tag `v0.2.0` contain the complete monorepo (host, wizard, tray indicator, widget, tools, tests, CI, documentation); no duplicate source archive is uploaded.
- **Version:** `VERSION` = `0.2.0`; host `HomeCanvasPcStats 0.2.0` (file version `0.2.0.0`); wizard `PFMonitor.Setup.exe` (file version `0.2.0.0`); tray indicator `PFMonitor.Tray.exe` (file version `0.2.0.0`); widget `dms1e4_pc_stats` `0.5.2`; API schema `1`; HomeCanvas `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14).
- **Availability and automatic updates:** obtain the package only from the GitHub release <https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0> or build it from a verified commit of the public repository. There are no automatic updates: the host, wizard, tray indicator and service do not download updates or contact remote servers. The earlier `v0.1.0` release remains available at <https://github.com/dms1e4/PFMonitor/releases/tag/v0.1.0> as historical version.

Structure after extraction (root `PFMonitor-0.2.0/`):

```text
PFMonitor-0.2.0/
  VERSION                         # 0.2.0
  SHA256SUMS.txt                  # SHA-256 of all package files
  README.md                       # overview, real proof, security/limits, install and first use
  LICENSE                         # PFMonitor MIT License
  THIRD-PARTY-NOTICES.md          # third-party notices and licenses, PawnIO references
  licenses/                       # full MPL-2.0, MIT, Apache/HidSharp, Mono, HomeCanvas-Widgets texts
  assets/readme/hero.svg          # README hero (pure SVG)
  docs/
    install.md                    # step-by-step multi-device user guide
    api.md                        # schema 1 API contract
    package.md                    # this document
    development.md                # developer notes: layout, internals, local checks, evidence
    fase-*.md                     # phase reports and sanitized evidence
  host/
    install.ps1, uninstall.ps1
    InstallerCommon.ps1, InstallerCertificates.ps1, InstallerPawnio.ps1, InstallerVerify.ps1
    build.ps1, build-wizard.ps1, build-tray.ps1
    HomeCanvasPcStats/ ...        # host and Core sources and tests
    PFMonitor.Setup/ ...          # guided Windows wizard sources and tests (#39/#43/#45)
    PFMonitor.Tray/ ...           # non-administrator tray indicator sources and tests (#44)
    PFMonitor.Tray.Core/ ...      # testable tray state/launch policy (#44)
    artifacts/
      publish/win-x64/HomeCanvasPcStats.exe
      publish/wizard-win-x64/PFMonitor.Setup.exe
      publish/tray-win-x64/PFMonitor.Tray.exe
      packages/HomeCanvasPcStats-0.2.0-win-x64.zip   # self-contained host ZIP
  tools/
    build_package.py              # release package creation/verification
    build_release.ps1             # full clean-checkout release build and verification
    verify-package.ps1            # extracted package verification (version, SHA-256, files)
    export_custom_widget.py, catalogue.py, fake_host.py, test ...
  widgets/dms1e4_pc_stats/        # canonical HomeCanvas add-on 0.5.2, tests, screenshot
  exports/dms1e4_pc_stats_custom.dart  # single-file Custom widget
  templates/, .github/, app-ref, .flutter-version, ...
```

**Mandatory exclusions:** no `PawnIO_setup.exe` or other PawnIO binary; no `ca.key`, `ca.crt`, `server.key`, `server.crt`, `config.json`, `install.json`, `token.json`, `bundle/`, `*.pfx`, `*.p12`, `*.pdb`, `bin/`, `obj/`, `.app/`, `.git/`, `.fake-host/`, legacy CA scripts (`tools/install-panel-ca.sh`, `tools/test_install_panel_ca.sh`), credentials, tokens, passwords or screenshots with secrets. The check is automatic in `tools/build_package.py`, `tools/verify-package.ps1` and `tools/build_release.ps1`.

## 2. How it is built (reproducible)

The release package is built on Windows from a clean checkout of the commit tagged `v0.2.0` (build outputs and `dist/` are ignored and never committed). The documented full command is:

```powershell
# From the repository root, with a HomeCanvas checkout at the pinned app-ref (or -AppDir <path>)
powershell -NoProfile -ExecutionPolicy Bypass -File tools\build_release.ps1
```

`tools/build_release.ps1` requires a clean git working tree and checks `VERSION`, runs `tools/export_custom_widget.py --check`, `tools/catalogue.py check` and `catalogue.py check --app` against the HomeCanvas checkout, runs the Python tool tests (`test_catalogue.py`, `test_fake_host.py`, `test_export_custom_widget.py`, `test_build_package.py`), the .NET tests (Core, Host, Setup.Core, Setup, Tray.Core, Tray), `host/tests/installer-scripts.tests.ps1`, the documented builds `host/build.ps1`, `host/build-wizard.ps1` and `host/build-tray.ps1`, checks the built versions (`HomeCanvasPcStats 0.2.0`, wizard and tray indicator file version `0.2.0.0`), creates the package with `tools/build_package.py`, verifies the archive and release checksum asset, extracts the archive into a new temporary folder, runs `tools/verify-package.ps1` and the wizard probe (`PFMONITOR_PACKAGE_TEST_ROOT`), then removes the temporary folder. The widget compatibility checks on the pinned `app-ref` (Flutter analyzer/build/tests) run in CI.

The equivalent manual steps, using the executables built by the documented commands, are:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-tray.ps1
python3 tools\build_package.py --out dist
```

`tools/build_package.py` (standard library Python 3 + git only):

1. reads `VERSION` and checks that the host, wizard, tray and tray Core project versions match and that the widget manifest and export are `dms1e4_pc_stats` `0.5.2` with the expected files, screenshot, tests and certificate-pinning markers;
2. copies only **git-tracked** files (no untracked or dirty local files);
3. adds `HomeCanvasPcStats.exe`, `PFMonitor.Setup.exe`, `PFMonitor.Tray.exe` and creates the self-contained ZIP `HomeCanvasPcStats-0.2.0-win-x64.zip` containing `HomeCanvasPcStats.exe`;
4. rejects forbidden files/directories, legacy CA scripts, embedded PEM keys/certificates, GitHub tokens, CRLF shell scripts, PawnIO and build files, and checks that the relative links in the packaged Markdown documentation resolve;
5. generates `SHA256SUMS.txt` for all package files;
6. creates the deterministic release archive `dist\PFMonitor-0.2.0-windows-x64.zip` and the release checksum asset `dist\PFMonitor-0.2.0-SHA256SUMS.txt`, then extracts the archive into a temporary folder and verifies the extracted contents and all hashes using the same procedure as `--verify`.

CI (`.github/workflows/check.yml`) runs `tools/test_build_package.py` in the `safety` job, checks widget compatibility against the pinned app-ref, runs the Core tests including `PFMonitor.Tray.Core.Tests` on Ubuntu, and in the `host` job on Windows tests the tray indicator, builds host, wizard and tray, creates and verifies the release package and its separate checksum asset, clean extraction with `tools/verify-package.ps1`, the wizard probe on the extracted package and installation/verification/uninstallation of the host from the clean folder.

To verify an archive or an already extracted folder:

```powershell
python3 tools\build_package.py --verify dist\PFMonitor-0.2.0-windows-x64.zip
python3 tools\build_package.py --verify C:\PFMonitor\PFMonitor-0.2.0
```

## 3. Verifying the package before installation

### 3.1 Verifying the SHA-256 of the downloaded archive

Download **both** `PFMonitor-0.2.0-windows-x64.zip` and `PFMonitor-0.2.0-SHA256SUMS.txt` from the GitHub release <https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0>. Compare the archive SHA-256 with the first line of `PFMonitor-0.2.0-SHA256SUMS.txt` and with the hash reported in the release body (64 hexadecimal characters, case-insensitive):

```powershell
Get-FileHash -Algorithm SHA256 .\PFMonitor-0.2.0-windows-x64.zip
Get-Content .\PFMonitor-0.2.0-SHA256SUMS.txt
```

Alternatively, with Git Bash/Linux in the folder that contains the archive, the checksum file and (after extraction) the `PFMonitor-0.2.0/` folder:

```bash
sha256sum -c PFMonitor-0.2.0-SHA256SUMS.txt
```

If the archive value does not match, **do not extract and do not install**: download it again from the release or rebuild it from the tag/commit. The ZIP also contains an internal `SHA256SUMS.txt`: verifying the internal file alone is not enough to establish provenance (anyone modifying the ZIP could regenerate that file too); the archive hash must first match the value published separately in `PFMonitor-0.2.0-SHA256SUMS.txt` and the release body.

### 3.2 Verifying the extracted folder

After extracting into a new folder (for example `C:\PFMonitor\PFMonitor-0.2.0`), run:

```powershell
cd C:\PFMonitor\PFMonitor-0.2.0
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
```

The `tools/verify-package.ps1` script bundled in the release archive (no administrator privileges, changes nothing) checks `VERSION`, `SHA256SUMS.txt` (all files and absence of added/missing files), presence of host, wizard, tray indicator, host ZIP, scripts, widget `0.5.2` (manifest, sources, tests, screenshot and export markers), README, LICENSE, guides, assets and licenses, absence of PawnIO/secrets/forbidden files and legacy CA scripts, `HomeCanvasPcStats.exe --version` (`HomeCanvasPcStats 0.2.0`), wizard and tray file versions (`0.2.0.0`) and match between `HomeCanvasPcStats.exe` and the executable in the self-contained ZIP. It prints the version and SHA-256 of host, wizard, tray indicator, host ZIP and Custom widget export:

```text
Versione: 0.2.0
Host HomeCanvasPcStats.exe: HomeCanvasPcStats 0.2.0; versione file 0.2.0.0; SHA-256 <impronta>
Wizard PFMonitor.Setup.exe: versione file 0.2.0.0; SHA-256 <impronta>
Indicatore tray PFMonitor.Tray.exe: versione file 0.2.0.0; SHA-256 <impronta>
ZIP self-contained host SHA-256: <impronta>
Widget dms1e4_pc_stats: versione 0.5.2; export Custom SHA-256 <impronta>
File verificati: <numero>
OK: pacchetto PFMonitor 0.2.0 verificato.
```

English translation of the same output (for reference; the script is not modified, so its literal output remains Italian):

```text
Version: 0.2.0
Host HomeCanvasPcStats.exe: HomeCanvasPcStats 0.2.0; file version 0.2.0.0; SHA-256 <fingerprint>
Wizard PFMonitor.Setup.exe: file version 0.2.0.0; SHA-256 <fingerprint>
Tray indicator PFMonitor.Tray.exe: file version 0.2.0.0; SHA-256 <fingerprint>
Self-contained host ZIP SHA-256: <fingerprint>
Widget dms1e4_pc_stats: version 0.5.2; Custom export SHA-256 <fingerprint>
Files verified: <number>
OK: PFMonitor 0.2.0 package verified.
```

As a manual alternative, the individual hashes can be checked with `Get-FileHash` and the contents of `SHA256SUMS.txt` (format `<sha256>  <relative path>`); on Linux/Git Bash run `sha256sum -c SHA256SUMS.txt` from the package root.

### 3.3 What the checksum means (and does not mean)

The checksum **detects corruption and modifications** with respect to the expected value, but **does not replace trust in provenance**: a hash provides guarantees only if the reference value was obtained from a trusted and separate source (the GitHub release page, `PFMonitor-0.2.0-SHA256SUMS.txt`, or a verified commit). Host, wizard and tray indicator are not Authenticode-signed by a project certificate; trust relies on the provenance of the package/source and on comparing hashes.

**There is no automatic update:** the host, wizard, tray indicator and service do not download updates and do not contact remote servers. Every new version (fixes, .NET runtime security patches, LibreHardwareMonitorLib update) must be provided as a new verified release/package or built from a verified commit, verified with the new SHA-256 and installed with the wizard or the documented manual commands.

## 4. Installation and recovery

Full procedure, checks and troubleshooting: [`docs/install.md`](install.md).

- **Recommended path (PC side):** download and verify `PFMonitor-0.2.0-windows-x64.zip`, extract it into a **new folder in full** (for example `C:\PFMonitor`), then start `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` with UAC **from the extracted package** (section 2 of `docs/install.md`). Starting the wizard copied alone or a lone `.exe` does not work: it locates `host\install.ps1`, `host\Installer*.ps1`, `host\InstallerVerify.ps1`, `host\uninstall.ps1` and `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe` from the package root (or with `--root <package folder>`). The restyled eight-page wizard (#45) checks prerequisites, host version/SHA-256, `Private` network, port, explicit PawnIO choice (optional guided download of the official 2.2.0 installer only after explicit consent from the fixed official URL, or a manually selected installer, with hash/version/signature verification and separate confirmation before execution, or `cpu.temp` `n/a`/`cpu_temp_unavailable`), runs `host\install.ps1`, shows the self-signed PC server certificate's SHA-256 fingerprint with **Copia impronta** for the tile, and offers maintenance, uninstallation and `-RemoveData`. `install.ps1`/the wizard also install the non-administrator tray indicator `C:\Program Files\PFMonitor\PFMonitor.Tray.exe` and its HKLM `Run` autostart entry (`PFMonitor.Tray`) pointing to the extracted package folder for the maintenance wizard. No CA is installed on the Pi. See `docs/install.md` section 2.9 for the indicator states and for verifying the service even without the icon (Windows Services, `Get-Service HomeCanvasPcStats`, wizard Manutenzione → Verifica).
- **Manual fallback:** sections 3–6 of `docs/install.md` (`host\install.ps1 -PanelIp ... -ListenAddress ... -PanelUser ... -GenerateToken`, `Certificate fingerprint (SHA-256)` output, `-Verify`).
- **HomeCanvas widget:** section 7 of `docs/install.md` — the package ships widget `dms1e4_pc_stats` `0.5.2` (#66/#67), available through the single-file Custom widget `exports\dms1e4_pc_stats_custom.dart` or the HomeCanvas third-party library `dms1e4/PFMonitor`; the official catalogue entry merged in `vwillcox/HomeCanvas-Widgets#14` on 21/12/2026 is `0.5.1` and remains available (upstream sync of `0.5.2` and the Italian translation #62 requires separate approval). The tile's **Certificate fingerprint (SHA-256)** option must match the PC's self-signed certificate; no CA is installed on the Pi. To adjust the tile size, besides resizing, it is recommended to use **Text size** from the web dashboard (tile editor → Widget panel → `Save to panel`).
- **Recovery/reset to a clean state:**
  1. download the release archive again and verify it (section 3);
  2. if the host is still installed and working without data changes, a reinstall/update from the package without `-GenerateToken` preserves the existing self-signed server certificate, key and token; legacy CA files are removed from `C:\ProgramData\HomeCanvasPcStats`; verify with `install.ps1 -Verify`;
  3. if starting from scratch or the PC was lost: uninstall any existing host with `uninstall.ps1` (to also remove data, **irreversible**, `-RemoveData`), run the wizard (or the manual commands) from the extracted package, copy the new `Certificate fingerprint (SHA-256)` shown by the installer/wizard, and update `Address`, `Certificate fingerprint (SHA-256)` and `Token` in the widget. No CA needs to be installed on the Pi; if an older version installed `pfmonitor-host-ca.crt`, remove it with the cleanup procedure in section 6/11.3 of `docs/install.md`;
  4. if the PC has been rebooted/formatted, verify that the firewall rule and service are present with `install.ps1 -Verify -PanelIp <IP_PI>`, `Get-Service HomeCanvasPcStats` (administrator PowerShell recommended because of the restricted service DACL) and the tray indicator state (green running / red stopped / grey not installed);
  5. full details, including removing the widget, any legacy CA from the Pi and uninstalling PawnIO separately, in section 11 of `docs/install.md`.

## 5. Licenses, notices and PawnIO

- [`LICENSE`](../LICENSE): PFMonitor source code is released under the MIT License.
- [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md): included components (LibreHardwareMonitorLib `0.9.6` MPL-2.0 and dependencies, .NET runtime/WinForms MIT, HomeCanvas-Widgets MIT) and texts in `licenses/`. The tray indicator `PFMonitor.Tray.exe` is a self-contained .NET 10 WinForms executable with no additional NuGet packages beyond the shared .NET runtime.
- **PawnIO is not included in the package:** the license and redistribution of the artifact have not been verified/approved for inclusion. Only the official references (<https://github.com/namazso/PawnIO>, its official releases repository <https://github.com/namazso/PawnIO.Setup> linked from <https://pawnio.eu>, and <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO>) and the verified data of PawnIO 2.2.0 (SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version `2.2.0.0`, Authenticode signature `namazso.eu`) are used. In the wizard the user can choose whether to install PawnIO separately with explicit consent and verification or accept `cpu.temp` `n/a`/`cpu_temp_unavailable`. For the guided download (#43) the only allowed source is the fixed pinned URL <https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe> (no `latest` URL): the download starts only after an explicit action and confirmation (default No), writes only a temporary file, uses standard TLS verification with GitHub-only HTTPS redirects, verifies size/SHA-256 during streaming and then file version/Authenticode signature, deletes the temporary file on failure or when the wizard closes, and requires a separate default-No confirmation before executing the installer. The manual selection fallback and **Continue without PawnIO** remain available.

## 6. Support and reporting issues

Use the public GitHub repository <https://github.com/dms1e4/PFMonitor> (Issues) and the release page <https://github.com/dms1e4/PFMonitor/releases/tag/v0.2.0>. Do not attach tokens, passwords, private keys, private certificates or screenshots containing secrets. Known non-blocking follow-ups are tracked in the repository issues (#49 service memory/long-run test; #62 upstream Italian translation; upstream widget sync of `0.5.2` requires separate explicit approval).
