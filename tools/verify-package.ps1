#Requires -Version 5.1
<#
Verifica il pacchetto di release PFMonitor 0.1.0 estratto (Fase 6, issue #27/#42).

Controlla:
- VERSION e coerenza delle versioni dei progetti host, wizard, indicatore tray e core tray;
- versione e metadati del widget dms1e4_pc_stats 0.5.2 (corrente; 0.5.1 nel pacchetto v0.1.0 pubblicato) e export Custom single-file;
- SHA256SUMS.txt: impronte di tutti i file, assenza di file mancanti o aggiunti;
- presenza di host, wizard, indicatore tray, ZIP self-contained dell'host, script, widget, README, licenze e documentazione;
- assenza di PawnIO, token, chiavi private, certificati, script CA obsoleti e file di build vietati;
- `HomeCanvasPcStats.exe --version` e versione file di wizard e indicatore tray;
- corrispondenza tra HomeCanvasPcStats.exe e quello contenuto nello ZIP host.

Uso (dalla cartella estratta del pacchetto):
  powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
oppure:
  powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1 -PackageRoot C:\PFMonitor\PFMonitor-0.1.0

Non modifica nulla e non richiede privilegi di amministratore.
#>
[CmdletBinding()]
param(
    [string]$PackageRoot
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($PackageRoot)) {
    $scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
    $PackageRoot = Split-Path -Parent $scriptDir
}
$PackageRoot = [IO.Path]::GetFullPath($PackageRoot)

function Get-PackageRelativePath {
    param(
        [Parameter(Mandatory = $true)][string]$Root,
        [Parameter(Mandatory = $true)][string]$FullPath
    )
    $rootFull = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    $fileFull = [IO.Path]::GetFullPath($FullPath)
    if (-not $fileFull.StartsWith($rootFull + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "Percorso esterno alla cartella del pacchetto: $FullPath"
    }
    return $fileFull.Substring($rootFull.Length + 1).Replace('\', '/')
}

function Get-Sha256Hex {
    param([Parameter(Mandatory = $true)][string]$Path)
    return (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash.ToLowerInvariant()
}

try {
    if (-not [IO.Directory]::Exists($PackageRoot)) {
        throw "Cartella del pacchetto non trovata: $PackageRoot"
    }
    $versionPath = Join-Path $PackageRoot 'VERSION'
    if (-not [IO.File]::Exists($versionPath)) { throw 'VERSION mancante nella radice del pacchetto.' }
    $version = ([IO.File]::ReadAllText($versionPath)).Trim()
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "VERSION non valida: '$version'." }

    foreach ($csprojRelative in @(
        'host\HomeCanvasPcStats\HomeCanvasPcStats.csproj',
        'host\PFMonitor.Setup\PFMonitor.Setup.csproj',
        'host\PFMonitor.Tray\PFMonitor.Tray.csproj',
        'host\PFMonitor.Tray.Core\PFMonitor.Tray.Core.csproj'
    )) {
        $csprojPath = Join-Path $PackageRoot $csprojRelative
        if (-not [IO.File]::Exists($csprojPath)) { throw "File di progetto mancante: $csprojRelative" }
        $text = [IO.File]::ReadAllText($csprojPath)
        $match = [regex]::Match($text, '<Version>([^<]+)</Version>')
        if (-not $match.Success) { throw "<Version> non trovata in $csprojRelative" }
        $declared = $match.Groups[1].Value.Trim()
        if ($declared -ne $version) { throw "Versione incoerente in $csprojRelative : $declared diversa da VERSION $version" }
    }

    $hostExeRelative = 'host/artifacts/publish/win-x64/HomeCanvasPcStats.exe'
    $wizardExeRelative = 'host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe'
    $trayExeRelative = 'host/artifacts/publish/tray-win-x64/PFMonitor.Tray.exe'
    $hostZipRelative = "host/artifacts/packages/HomeCanvasPcStats-$version-win-x64.zip"
    $required = @(
        'VERSION',
        'SHA256SUMS.txt',
        'README.md',
        'LICENSE',
        'PIANO_PC_STATS.md',
        'THIRD-PARTY-NOTICES.md',
        'assets/readme/hero.svg',
        'docs/install.md',
        'docs/api.md',
        'docs/package.md',
        'docs/development.md',
        'licenses/MPL-2.0.txt',
        'licenses/MIT.txt',
        'licenses/HidSharp-LICENSE.txt',
        'licenses/Mono.Posix.NETStandard-LICENSE.txt',
        'licenses/HomeCanvas-Widgets-LICENSE.txt',
        'host/install.ps1',
        'host/uninstall.ps1',
        'host/InstallerCommon.ps1',
        'host/InstallerCertificates.ps1',
        'host/InstallerPawnio.ps1',
        'host/InstallerVerify.ps1',
        'host/build.ps1',
        'host/build-wizard.ps1',
        'host/build-tray.ps1',
        'host/PFMonitor.Tray/PFMonitor.Tray.csproj',
        'host/PFMonitor.Tray.Core/PFMonitor.Tray.Core.csproj',
        $hostExeRelative,
        $wizardExeRelative,
        $trayExeRelative,
        $hostZipRelative,
        'tools/build_package.py',
        'tools/build_release.ps1',
        'tools/verify-package.ps1',
        'tools/export_custom_widget.py',
        'tools/catalogue.py',
        'exports/dms1e4_pc_stats_custom.dart',
        'widgets/dms1e4_pc_stats/addon.json',
        'widgets/dms1e4_pc_stats/dms1e4_pc_stats.dart',
        'widgets/dms1e4_pc_stats/pc_stats_api.dart',
        'widgets/dms1e4_pc_stats/screenshot.png',
        'widgets/dms1e4_pc_stats/test/dms1e4_pc_stats_test.dart',
        'widgets/dms1e4_pc_stats/test/pc_stats_api_test.dart',
        'widgets/dms1e4_pc_stats/test/pc_stats_fake_host_test.dart',
        'widgets/dms1e4_pc_stats/test/dms1e4_pc_stats_custom_widget_test.dart'
    )
    $requiredSet = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    foreach ($item in $required) { [void]$requiredSet.Add($item) }
    foreach ($item in $required) {
        $path = Join-Path $PackageRoot ($item.Replace('/', '\'))
        if (-not [IO.File]::Exists($path)) { throw "File obbligatorio mancante: $item" }
    }

    $addonPath = Join-Path $PackageRoot 'widgets\dms1e4_pc_stats\addon.json'
    $addon = [IO.File]::ReadAllText($addonPath) | ConvertFrom-Json
    if ("$($addon.version)" -ne '0.5.2') { throw "Versione widget inattesa in addon.json: '$($addon.version)', attesa '0.5.2'." }
    if ("$($addon.kind)" -ne 'dart' -or "$($addon.entry)" -ne 'dms1e4_pc_stats.dart') { throw 'Metadati widget inattesi in addon.json.' }

    $exportPath = Join-Path $PackageRoot 'exports\dms1e4_pc_stats_custom.dart'
    $exportText = [IO.File]::ReadAllText($exportPath)
    foreach ($marker in @(
        'final widgetType = DashboardWidgetType(',
        "type: 'dms1e4_pc_stats'",
        'SecurityContext(withTrustedRoots: false)',
        'badCertificateCallback',
        'sha256.convert(cert.der)'
    )) {
        if (-not $exportText.Contains($marker)) { throw "Export Custom widget incompleto: manca $marker" }
    }
    if ($exportText -match 'install-panel-ca\.sh|validateCertificate') {
        throw 'Export Custom widget contiene riferimenti obsoleti o non sicuri.'
    }

    $allowedArtifacts = @($hostExeRelative, $wizardExeRelative, $trayExeRelative, $hostZipRelative)
    $forbiddenNames = @('token.json', 'config.json', 'install.json', 'ca.key', 'ca.crt', 'server.key', 'server.crt', 'ca.pem', 'server.pem', 'pawnio_setup.exe', 'install-panel-ca.sh', 'test_install_panel_ca.sh')
    $forbiddenDirs = @('.git', '.app', '.venv', '.dart_tool', '.fake-host', '__pycache__', 'bin', 'obj', 'bundle')
    $forbiddenSuffixes = @('.pfx', '.p12', '.snk', '.pdb', '.user', '.tmp', '.log', '.key', '.pem', '.crt', '.cer')
    $textExtensions = @('.md', '.txt', '.ps1', '.py', '.sh', '.json', '.cs', '.csproj', '.dart', '.yml', '.yaml', '.slnx', '.gitignore', '.gitattributes')

    $allFiles = @(Get-ChildItem -LiteralPath $PackageRoot -Recurse -File -Force)
    $actualFiles = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    foreach ($file in $allFiles) {
        $relative = Get-PackageRelativePath -Root $PackageRoot -FullPath $file.FullName
        $parts = $relative.Split('/')
        foreach ($part in $parts) {
            if ($forbiddenDirs -contains $part) { throw "Cartella vietata nel pacchetto: $relative" }
        }
        $nameLower = $parts[-1].ToLowerInvariant()
        if ($relative -ieq 'tools/install-panel-ca.sh' -or $relative -ieq 'tools/test_install_panel_ca.sh') {
            throw "Script CA obsoleto nel pacchetto: $relative"
        }
        if ($forbiddenNames -contains $nameLower) { throw "File vietato nel pacchetto: $relative" }
        if ($nameLower.StartsWith('pawnio') -and ($nameLower -match '\.(exe|dll|sys|msi|cab|zip|inf|cat)$')) {
            throw "Artefatto PawnIO vietato nel pacchetto: $relative"
        }
        foreach ($suffix in $forbiddenSuffixes) {
            if ($nameLower.EndsWith($suffix)) { throw "File vietato nel pacchetto: $relative" }
        }
        if ($relative.StartsWith('host/artifacts/', [StringComparison]::OrdinalIgnoreCase)) {
            if ($allowedArtifacts -notcontains $relative) { throw "File di build inatteso in host/artifacts: $relative" }
        }
        $extension = [IO.Path]::GetExtension($nameLower)
        if (($textExtensions -contains $extension) -and ($file.Length -lt 2097152)) {
            $text = [IO.File]::ReadAllText($file.FullName)
            if ($text -match '(?s)-----BEGIN [A-Z ]*PRIVATE KEY-----[\r\n]+[A-Za-z0-9+/=]{40,}') {
                throw "Possibile chiave privata nel file $relative"
            }
            if ($text -match '(?s)-----BEGIN CERTIFICATE-----[\r\n]+[A-Za-z0-9+/=]{40,}') {
                throw "Possibile certificato PEM incorporato nel file $relative"
            }
        }
        [void]$actualFiles.Add($relative)
    }

    $sumsPath = Join-Path $PackageRoot 'SHA256SUMS.txt'
    $expected = @{}
    $lineNumber = 0
    foreach ($line in [IO.File]::ReadAllLines($sumsPath)) {
        $lineNumber++
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $match = [regex]::Match($line, '^([0-9a-fA-F]{64})  (.+)$')
        if (-not $match.Success) { throw "SHA256SUMS.txt riga $lineNumber non valida." }
        $digest = $match.Groups[1].Value.ToLowerInvariant()
        $relative = $match.Groups[2].Value
        if ($relative.StartsWith('/') -or $relative.Contains('\') -or $relative.Contains('..') -or $relative -eq 'SHA256SUMS.txt') {
            throw "Percorso non valido in SHA256SUMS.txt: $relative"
        }
        if ($expected.ContainsKey($relative)) { throw "Voce duplicata in SHA256SUMS.txt: $relative" }
        $expected[$relative] = $digest
    }
    if ($expected.Count -eq 0) { throw 'SHA256SUMS.txt vuoto.' }

    foreach ($relative in $expected.Keys) {
        if ($relative -eq 'SHA256SUMS.txt') { continue }
        if (-not $actualFiles.Contains($relative)) { throw "File elencato in SHA256SUMS.txt ma assente: $relative" }
        $full = Join-Path $PackageRoot ($relative.Replace('/', '\'))
        $actualHash = Get-Sha256Hex -Path $full
        if ($actualHash -ne $expected[$relative]) {
            throw "SHA-256 non corrispondente per $relative : atteso $($expected[$relative]), trovato $actualHash"
        }
    }
    foreach ($relative in $actualFiles) {
        if ($relative -eq 'SHA256SUMS.txt') { continue }
        if (-not $expected.ContainsKey($relative)) { throw "File non elencato in SHA256SUMS.txt: $relative" }
    }

    $hostExePath = Join-Path $PackageRoot ($hostExeRelative.Replace('/', '\'))
    $wizardExePath = Join-Path $PackageRoot ($wizardExeRelative.Replace('/', '\'))
    $hostOutput = (& $hostExePath --version 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) { throw "HomeCanvasPcStats.exe --version ha restituito codice $LASTEXITCODE." }
    $expectedBanner = "HomeCanvasPcStats $version"
    if ($hostOutput -ne $expectedBanner) { throw "Versione host inattesa: '$hostOutput', attesa '$expectedBanner'." }

    $wizardVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($wizardExePath).FileVersion
    $expectedWizardVersion = "$version.0"
    if ($wizardVersion -ne $expectedWizardVersion) {
        throw "Versione file wizard inattesa: '$wizardVersion', attesa '$expectedWizardVersion'."
    }

    $trayExePath = Join-Path $PackageRoot ($trayExeRelative.Replace('/', '\'))
    $trayVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($trayExePath).FileVersion
    if ($trayVersion -ne $expectedWizardVersion) {
        throw "Versione file indicatore tray inattesa: '$trayVersion', attesa '$expectedWizardVersion'."
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $hostZipPath = Join-Path $PackageRoot ($hostZipRelative.Replace('/', '\'))
    $zip = [System.IO.Compression.ZipFile]::OpenRead($hostZipPath)
    try {
        $entries = @($zip.Entries | Where-Object { $_.FullName -ne '' })
        if ($entries.Count -ne 1 -or $entries[0].FullName -ne 'HomeCanvasPcStats.exe') {
            throw 'Lo ZIP self-contained host deve contenere solo HomeCanvasPcStats.exe.'
        }
        $stream = $entries[0].Open()
        try {
            $sha = [System.Security.Cryptography.SHA256]::Create()
            try { $embeddedHashBytes = $sha.ComputeHash($stream) } finally { $sha.Dispose() }
        }
        finally { $stream.Dispose() }
        $embeddedHash = ([BitConverter]::ToString($embeddedHashBytes) -replace '-', '').ToLowerInvariant()
    }
    finally { $zip.Dispose() }
    $hostHash = Get-Sha256Hex -Path $hostExePath
    if ($embeddedHash -ne $hostHash) { throw 'HomeCanvasPcStats.exe nello ZIP host non coincide con l''eseguibile del pacchetto.' }

    $wizardHash = Get-Sha256Hex -Path $wizardExePath
    $trayHash = Get-Sha256Hex -Path $trayExePath
    $hostZipHash = Get-Sha256Hex -Path $hostZipPath
    $exportHash = Get-Sha256Hex -Path $exportPath
    Write-Output "Versione: $version"
    Write-Output "Host HomeCanvasPcStats.exe: $hostOutput; versione file $([System.Diagnostics.FileVersionInfo]::GetVersionInfo($hostExePath).FileVersion); SHA-256 $hostHash"
    Write-Output "Wizard PFMonitor.Setup.exe: versione file $wizardVersion; SHA-256 $wizardHash"
    Write-Output "Indicatore tray PFMonitor.Tray.exe: versione file $trayVersion; SHA-256 $trayHash"
    Write-Output "ZIP self-contained host SHA-256: $hostZipHash"
    Write-Output "Widget dms1e4_pc_stats: versione $($addon.version); export Custom SHA-256 $exportHash"
    Write-Output "File verificati: $($expected.Count + 1)"
    Write-Output "OK: pacchetto PFMonitor $version verificato."
    exit 0
}
catch {
    Write-Output ("ERRORE: " + $_.Exception.Message)
    exit 1
}
