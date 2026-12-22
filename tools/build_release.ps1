#Requires -Version 5.1
<#
Builds and verifies the complete PFMonitor 0.1.0 release package (#27, #42).

Run on Windows from a clean checkout of the commit to tag (git working tree
without changes; build outputs are ignored). The script:
- checks the clean git checkout, VERSION and widget metadata (0.5.2);
- runs export_custom_widget.py --check, catalogue.py check and
  catalogue.py check --app against the HomeCanvas checkout (-AppDir or .app);
- runs the Python tool tests, the .NET tests (Core, Host, Setup.Core, Setup, Tray.Core, Tray),
  the installer script tests and the widget compatibility is checked by CI on
  the pinned app-ref;
- runs host/build.ps1, host/build-wizard.ps1 and host/build-tray.ps1 and checks the built versions;
- builds PFMonitor-0.1.0-windows-x64.zip and PFMonitor-0.1.0-SHA256SUMS.txt
  with tools/build_package.py (forbidden files, secrets, PawnIO, legacy CA
  scripts, links and SHA-256 rules are enforced);
- extracts the archive into a new temporary folder, verifies it with
  tools/verify-package.ps1, tools/build_package.py --verify and the wizard
  probe on the extracted package, then removes the temporary folder.

Usage (from the repository root, after committing the release changes):
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\build_release.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\build_release.ps1 -AppDir C:\path\to\HomeCanvas

Requirements: Windows with PowerShell 5.1, .NET SDK 10, Python 3, git and a
HomeCanvas checkout at the pinned app-ref (or -AppDir). No secrets are read,
written or printed. The script does not tag, create or publish GitHub releases.
#>
[CmdletBinding()]
param(
    [string]$OutDir = 'dist',
    [string]$AppDir = ''
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
if ([IO.Path]::IsPathRooted($OutDir)) {
    $OutDir = [IO.Path]::GetFullPath($OutDir)
} else {
    $OutDir = [IO.Path]::GetFullPath((Join-Path $repoRoot $OutDir))
}

function Invoke-Checked {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        [Parameter(Mandatory = $true)][scriptblock]$Action
    )
    Write-Output "==> $Label"
    & $Action
    if ($LASTEXITCODE -ne 0) {
        throw "$Label non riuscito (exit $LASTEXITCODE)"
    }
}

function Resolve-Tool {
    param([Parameter(Mandatory = $true)][string]$Name)
    $command = Get-Command $Name -ErrorAction SilentlyContinue
    if (-not $command) { throw "Strumento richiesto non trovato nel PATH: $Name" }
    return $command.Source
}

$tempExtract = $null
Push-Location $repoRoot
try {
    if ($env:OS -ne 'Windows_NT') {
        throw 'Lo script di release va eseguito su Windows (build host/wizard e verifica PowerShell).'
    }

    $git = Resolve-Tool 'git.exe'
    $gitRoot = Split-Path -Parent (Split-Path -Parent $git)
    $gitUsrBin = Join-Path $gitRoot 'usr\bin'
    if ([IO.File]::Exists((Join-Path $gitUsrBin 'openssl.exe'))) {
        $env:PATH = "$gitUsrBin;$env:PATH"
    }
    $python = $null
    if ($env:PFMONITOR_PYTHON) {
        if (-not [IO.File]::Exists($env:PFMONITOR_PYTHON)) { throw "PFMONITOR_PYTHON non trovato: $($env:PFMONITOR_PYTHON)" }
        $python = $env:PFMONITOR_PYTHON
    } else {
        foreach ($candidate in @('python.exe', 'python', 'python3.exe', 'python3')) {
            $found = Get-Command $candidate -ErrorAction SilentlyContinue
            if ($found) { $python = $found.Source; break }
        }
    }
    if (-not $python) { throw 'Python 3 non trovato nel PATH (oppure impostare PFMONITOR_PYTHON).' }
    $env:PYTHONUTF8 = '1'
    $env:PYTHONIOENCODING = 'utf-8'
    $dotnet = Resolve-Tool 'dotnet.exe'
    $powershell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    if (-not [IO.File]::Exists($powershell)) { throw "PowerShell 5.1 non trovato: $powershell" }

    $status = & $git -C $repoRoot status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'git status non riuscito.' }
    $statusText = ($status | Out-String).Trim()
    if ($statusText.Length -ne 0) {
        throw "Checkout non pulito: eseguire commit/stash delle modifiche prima della build di release.`n$statusText"
    }
    $commit = (& $git -C $repoRoot rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $commit -notmatch '^[0-9a-f]{40}$') { throw 'Commit corrente non determinabile.' }

    $version = ([IO.File]::ReadAllText((Join-Path $repoRoot 'VERSION'))).Trim()
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "VERSION non valida: '$version'" }

    if (-not [string]::IsNullOrWhiteSpace($env:PFMONITOR_APP_DIR) -and [string]::IsNullOrWhiteSpace($AppDir)) {
        $AppDir = $env:PFMONITOR_APP_DIR
    }
    if ([string]::IsNullOrWhiteSpace($AppDir)) {
        $defaultApp = Join-Path $repoRoot '.app'
        if ([IO.File]::Exists((Join-Path $defaultApp 'pubspec.yaml'))) { $AppDir = $defaultApp }
    }
    if ([string]::IsNullOrWhiteSpace($AppDir)) {
        throw 'Specificare -AppDir con un checkout di HomeCanvas (app-ref) per catalogue.py check --app.'
    }
    $AppDir = [IO.Path]::GetFullPath($AppDir)
    if (-not [IO.File]::Exists((Join-Path $AppDir 'pubspec.yaml'))) {
        throw "Checkout HomeCanvas non valido (pubspec.yaml mancante): $AppDir"
    }

    Write-Output "Commit: $commit"
    Write-Output "Versione: $version"

    $toolTests = @(
        'tools/test_catalogue.py',
        'tools/test_fake_host.py',
        'tools/test_export_custom_widget.py',
        'tools/test_build_package.py'
    )
    Invoke-Checked 'export_custom_widget.py --check' { & $python tools/export_custom_widget.py --check }
    Invoke-Checked 'catalogue.py check' { & $python tools/catalogue.py check }
    Invoke-Checked 'catalogue.py check --app (HomeCanvas app-ref)' { & $python tools/catalogue.py check --app $AppDir }
    foreach ($testScript in $toolTests) {
        Invoke-Checked "python $testScript" { & $python $testScript }
    }

    $dotnetTests = @(
        'host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj',
        'host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj',
        'host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj',
        'host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj',
        'host/PFMonitor.Tray.Core.Tests/PFMonitor.Tray.Core.Tests.csproj',
        'host/PFMonitor.Tray.Tests/PFMonitor.Tray.Tests.csproj'
    )
    foreach ($project in $dotnetTests) {
        Invoke-Checked "dotnet test $project" { & $dotnet test $project -c Release --nologo }
    }
    Invoke-Checked 'host/tests/installer-scripts.tests.ps1' {
        & $powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot 'host\tests\installer-scripts.tests.ps1')
    }

    Invoke-Checked 'host/build.ps1' {
        & $powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot 'host\build.ps1')
    }
    Invoke-Checked 'host/build-wizard.ps1' {
        & $powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot 'host\build-wizard.ps1')
    }
    Invoke-Checked 'host/build-tray.ps1' {
        & $powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot 'host\build-tray.ps1')
    }

    $hostExe = Join-Path $repoRoot 'host\artifacts\publish\win-x64\HomeCanvasPcStats.exe'
    $wizardExe = Join-Path $repoRoot 'host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe'
    $trayExe = Join-Path $repoRoot 'host\artifacts\publish\tray-win-x64\PFMonitor.Tray.exe'
    if (-not [IO.File]::Exists($hostExe)) { throw "Host non pubblicato: $hostExe" }
    if (-not [IO.File]::Exists($wizardExe)) { throw "Wizard non pubblicato: $wizardExe" }
    if (-not [IO.File]::Exists($trayExe)) { throw "Indicatore tray non pubblicato: $trayExe" }
    $versionOutput = (& $hostExe --version 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) { throw "HomeCanvasPcStats.exe --version non riuscito (exit $LASTEXITCODE)." }
    if ($versionOutput -ne "HomeCanvasPcStats $version") {
        throw "Versione host inattesa: '$versionOutput', attesa 'HomeCanvasPcStats $version'."
    }
    $wizardVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($wizardExe).FileVersion
    if ($wizardVersion -ne "$version.0") {
        throw "Versione file wizard inattesa: '$wizardVersion', attesa '$version.0'."
    }
    $trayVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($trayExe).FileVersion
    if ($trayVersion -ne "$version.0") {
        throw "Versione file indicatore tray inattesa: '$trayVersion', attesa '$version.0'."
    }

    if (-not [IO.Directory]::Exists($OutDir)) { [void][IO.Directory]::CreateDirectory($OutDir) }
    foreach ($legacyName in @("PFMonitor-$version-private.zip", "PFMonitor-$version-private.zip.sha256")) {
        $legacyPath = Join-Path $OutDir $legacyName
        if ([IO.File]::Exists($legacyPath)) { Remove-Item -LiteralPath $legacyPath -Force }
    }

    Invoke-Checked 'tools/build_package.py (release package)' {
        & $python tools/build_package.py --out $OutDir
    }
    $archive = Join-Path $OutDir "PFMonitor-$version-windows-x64.zip"
    $releaseSums = Join-Path $OutDir "PFMonitor-$version-SHA256SUMS.txt"
    if (-not [IO.File]::Exists($archive)) { throw "Pacchetto di release mancante: $archive" }
    if (-not [IO.File]::Exists($releaseSums)) { throw "File checksum di release mancante: $releaseSums" }

    Invoke-Checked 'tools/build_package.py --verify (archivio e checksum di release)' {
        & $python tools/build_package.py --verify $archive
    }

    $tempExtract = Join-Path ([IO.Path]::GetTempPath()) ("pfmonitor-release-" + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($tempExtract)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($archive, $tempExtract)
    $packageRoot = Join-Path $tempExtract "PFMonitor-$version"
    if (-not [IO.Directory]::Exists($packageRoot)) { throw 'Estrazione del pacchetto non riuscita.' }

    Invoke-Checked 'tools/verify-package.ps1 su estrazione pulita' {
        & $powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $packageRoot 'tools\verify-package.ps1') -PackageRoot $packageRoot
    }
    Invoke-Checked 'test wizard sul pacchetto estratto' {
        $env:PFMONITOR_PACKAGE_TEST_ROOT = $packageRoot
        try {
            & $dotnet test (Join-Path $repoRoot 'host\PFMonitor.Setup.Tests\PFMonitor.Setup.Tests.csproj') -c Release --nologo --no-build
        } finally {
            Remove-Item Env:PFMONITOR_PACKAGE_TEST_ROOT -ErrorAction SilentlyContinue
        }
    }

    $archiveHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash.ToLowerInvariant()
    $sumsHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $releaseSums).Hash.ToLowerInvariant()
    Write-Output ''
    Write-Output "Commit: $commit"
    Write-Output "Pacchetto di release: $archive"
    Write-Output "SHA-256 archivio: $archiveHash"
    Write-Output "Checksum di release: $releaseSums (SHA-256 $sumsHash)"
    Write-Output "OK: release PFMonitor $version creata e verificata."
}
finally {
    if ($tempExtract -and [IO.Directory]::Exists($tempExtract)) {
        Remove-Item -LiteralPath $tempExtract -Recurse -Force -ErrorAction SilentlyContinue
    }
    Pop-Location
}
