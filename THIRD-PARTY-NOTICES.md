# Third-party notices and licenses — PFMonitor 0.2.0

This document accompanies PFMonitor 0.2.0 (the public repository `dms1e4/PFMonitor`, the
release package `PFMonitor-0.2.0-windows-x64.zip` and `PFMonitor-0.2.0-SHA256SUMS.txt`) and describes the third-party components
distributed or referenced. The PFMonitor source code is released under the
[MIT License](LICENSE). The full third-party license texts are in the `licenses/` folder.

The package **does not contain** PawnIO or PawnIO binaries, and does not contain tokens, passwords,
private keys or certificates generated during installation. It does not contain automatic
updates: every new version must be provided and verified as a new package or built from a
verified commit.

## 1. Components included in the Windows host (`HomeCanvasPcStats.exe`)

`HomeCanvasPcStats.exe` is a self-contained single-file `win-x64` executable that embeds
the .NET 10 runtime and the following libraries (DLLs not modified from the package sources):

| Component | Version | License | Project / source | License text |
|---|---:|---|---|---|
| LibreHardwareMonitorLib | 0.9.6 | MPL-2.0 | <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor> (commit `3d331e3370efb858411f19511373eff65a218701`) | `licenses/MPL-2.0.txt` |
| BlackSharp.Core | 1.0.7 | MPL-2.0 | <https://github.com/Blacktempel/BlackSharp> | `licenses/MPL-2.0.txt` |
| DiskInfoToolkit | 1.1.2 | MPL-2.0 | <https://github.com/Blacktempel/DiskInfoToolkit> | `licenses/MPL-2.0.txt` |
| RAMSPDToolkit-NDD | 1.4.2 | MPL-2.0 | <https://github.com/Blacktempel/RAMSPDToolkit> | `licenses/MPL-2.0.txt` |
| HidSharp | 2.6.4 | Apache-2.0 | <https://software.seekye.com/hidsharp> | `licenses/HidSharp-LICENSE.txt` |
| Mono.Posix.NETStandard | 1.0.0 | MIT / BSD (Mono) | <https://github.com/mono/mono> | `licenses/Mono.Posix.NETStandard-LICENSE.txt` |
| System.Diagnostics.PerformanceCounter | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.ServiceProcess.ServiceController | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.Management | 10.0.2 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.IO.Ports | 10.0.3 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.Configuration.ConfigurationManager | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.Diagnostics.EventLog | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.CodeDom | 10.0.2 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.Security.Cryptography.ProtectedData | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.IO.FileSystem.AccessControl | 5.0.0 | MIT | <https://github.com/dotnet/runtime> | `licenses/MIT.txt` |
| .NET 10 Runtime (self-contained) | 10.x | MIT | <https://github.com/dotnet/runtime> | `licenses/MIT.txt` |

Notes:

- **LibreHardwareMonitorLib 0.9.6** is distributed under the MPL-2.0 license; the component
  source code is available in the official repository at the indicated commit. The package
  includes the PFMonitor wrapper source (`host/HomeCanvasPcStats/` and
  `host/HomeCanvasPcStats.Core/`), not the LibreHardwareMonitor source.
- Package versions are pinned in `host/HomeCanvasPcStats/HomeCanvasPcStats.csproj`;
  no wildcards are used.
- The .NET runtime and Windows Forms support are also included in the `PFMonitor.Setup.exe`
  wizard under the MIT license (`licenses/MIT.txt`).

## 2. Components included in the Windows wizard (`PFMonitor.Setup.exe`) and tray indicator (`PFMonitor.Tray.exe`)

`PFMonitor.Setup.exe` and `PFMonitor.Tray.exe` (the tray indicator is included from v0.2.0;
the historical v0.1.0 archive predates it) are self-contained single-file `win-x64` executables based on .NET 10 and Windows
Forms. They do not reference additional NuGet packages beyond the .NET runtime shared with the
host; `licenses/MIT.txt` applies to the .NET runtime. The tray indicator uses only local Windows
service-status APIs and contains no PawnIO artifact or secret.

## 3. Components derived from HomeCanvas-Widgets

`tools/`, `templates/` and the HomeCanvas library support files are derived from
[HomeCanvas-Widgets](https://github.com/vwillcox/HomeCanvas-Widgets), MIT license
(Copyright (c) 2026 Vincent Willcox), text in `licenses/HomeCanvas-Widgets-LICENSE.txt`.
The `dms1e4_pc_stats` widget and the user guide belong to this project.

## 4. PawnIO — NOT included in the package

**PawnIO is NOT included in the package** (no `PawnIO_setup.exe`, no driver, no
PawnIO DLL). The license and redistribution of the official artifact have not been
verified and approved for inclusion; the package contains only reference data and
official links.

- Official repository: <https://github.com/namazso/PawnIO>
- LibreHardwareMonitor Wiki — PawnIO: <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO>
- Data verified in Phase 0 (issue #22, #26, #39): version **PawnIO 2.2.0**, official
  installer `PawnIO_setup.exe`, SHA-256
  `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, file version
  `2.2.0.0`, valid Authenticode signature from signer `namazso.eu`. For a different version
  a new verification is required.

PawnIO installation is separate, requires explicit user consent and
hash/version/signature verification (wizard #39/#43). The wizard can optionally download the
official installer 2.2.0 only after explicit user action and consent from the fixed URL
<https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe> (the official
releases repository `namazso/PawnIO.Setup` is linked from <https://pawnio.eu>); the artifact is
still never included in the package. Without PawnIO the service runs with least
privilege and returns `cpu.temp: null` with `cpu_temp_unavailable`; the widget shows `n/d`
for CPU temperature. The ACL exception for the `ROOT\PAWNIO\0000` device only for the virtual
service account is applied by `install.ps1` and restored by `uninstall.ps1`; the
package does not modify HVCI or the driver blocklist.

## 5. Comparison tools not included

HWiNFO, Task Manager and other tools mentioned in the documentation are used only for
comparison and manual verification; they are not included in the package and are not
required for operation.

## 6. How to report issues

Public repository `dms1e4/PFMonitor`: use the repository issues. Do not attach tokens,
passwords, private keys, private certificates or screenshots containing secrets.
