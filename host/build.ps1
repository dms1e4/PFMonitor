#Requires -Version 5.1
<#
Pubblica l'host Windows self-contained single-file win-x64 con Workstation GC
e ReadyToRun, senza trimming ne' NativeAOT (Fase 3, issue #20).
#>
[CmdletBinding()]
param(
    [ValidateSet('win-x64')][string]$Runtime = 'win-x64',
    [string]$OutputDirectory
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $PSScriptRoot 'artifacts\publish\win-x64'
}
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$project = Join-Path $PSScriptRoot 'HomeCanvasPcStats\HomeCanvasPcStats.csproj'
if (-not [IO.File]::Exists($project)) {
    throw "Progetto non trovato: $project"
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
    -p:ServerGarbageCollection=false `
    -p:ConcurrentGarbageCollection=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    --nologo
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish non riuscito (exit $LASTEXITCODE)."
}

$exe = Join-Path $OutputDirectory 'HomeCanvasPcStats.exe'
if (-not [IO.File]::Exists($exe)) {
    throw "Pubblicazione non riuscita: $exe non trovato."
}
Write-Output ("Pubblicazione completata: {0}" -f $exe)
