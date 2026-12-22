#Requires -Version 5.1
<#
Pubblica l'indicatore tray PFMonitor.Tray come eseguibile self-contained
single-file win-x64 (issue #44). Richiede privilegi normali (asInvoker):
non modifica servizio, ACL PawnIO, firewall, TLS o token.
#>
[CmdletBinding()]
param(
    [ValidateSet('win-x64')][string]$Runtime = 'win-x64',
    [string]$OutputDirectory
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $PSScriptRoot 'artifacts\publish\tray-win-x64'
}
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$project = Join-Path $PSScriptRoot 'PFMonitor.Tray\PFMonitor.Tray.csproj'
if (-not [IO.File]::Exists($project)) {
    throw "Progetto indicatore tray non trovato: $project"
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
    throw "dotnet publish dell'indicatore tray non riuscito (exit $LASTEXITCODE)."
}

$exe = Join-Path $OutputDirectory 'PFMonitor.Tray.exe'
if (-not [IO.File]::Exists($exe)) {
    throw "Pubblicazione indicatore tray non riuscita: $exe non trovato."
}
$sha = (Get-FileHash -Algorithm SHA256 -LiteralPath $exe).Hash.ToLowerInvariant()
$version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion
Write-Output ("Pubblicazione indicatore tray completata: {0}" -f $exe)
Write-Output ("Versione file indicatore tray: {0}; SHA-256: {1}" -f $version, $sha)
