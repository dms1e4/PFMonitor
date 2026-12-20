#Requires -Version 5.1
<#
Pubblica il wizard Windows guidato PFMonitor.Setup come eseguibile self-contained
single-file win-x64 (issue #39). Riusa gli script host/tools del pacchetto senza
duplicare logica di sicurezza e senza includere PawnIO o segreti.
#>
[CmdletBinding()]
param(
    [ValidateSet('win-x64')][string]$Runtime = 'win-x64',
    [string]$OutputDirectory
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $PSScriptRoot 'artifacts\publish\wizard-win-x64'
}
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$project = Join-Path $PSScriptRoot 'PFMonitor.Setup\PFMonitor.Setup.csproj'
if (-not [IO.File]::Exists($project)) {
    throw "Progetto wizard non trovato: $project"
}

& dotnet publish $project `
    -c Release `
    -r $Runtime `
    --self-contained true `
    -o $OutputDirectory `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:PublishReadyToRun=true `
    -p:PublishTrimmed=false `
    -p:PublishAot=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    --nologo
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish del wizard non riuscito (exit $LASTEXITCODE)."
}

$exe = Join-Path $OutputDirectory 'PFMonitor.Setup.exe'
if (-not [IO.File]::Exists($exe)) {
    throw "Pubblicazione del wizard non riuscita: $exe non trovato."
}
$sha = (Get-FileHash -Algorithm SHA256 -LiteralPath $exe).Hash.ToLowerInvariant()
$version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion
Write-Output ("Pubblicazione wizard completata: {0}" -f $exe)
Write-Output ("Versione file wizard: {0}; SHA-256: {1}" -f $version, $sha)
