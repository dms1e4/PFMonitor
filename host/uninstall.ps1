#Requires -Version 5.1
<#
Rimuove il servizio HomeCanvasPcStats e la sola regola firewall creata da
install.ps1. Non tocca PawnIO, altre regole o altri servizi. I dati in
ProgramData vengono rimossi solo con -RemoveData.
#>
[CmdletBinding()]
param(
    [switch]$RemoveData
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'InstallerCommon.ps1')

if (-not (Test-IsAdministrator)) {
    throw "Avviare PowerShell come amministratore per rimuovere il servizio."
}

$installDir = [IO.Path]::Combine([Environment]::GetFolderPath('ProgramFiles'), 'HomeCanvasPcStats')
$dataDir = [IO.Path]::Combine([Environment]::GetFolderPath('CommonApplicationData'), 'HomeCanvasPcStats')
$exeDest = [IO.Path]::Combine($installDir, 'HomeCanvasPcStats.exe')

$serviceInfo = Get-CimInstance -ClassName Win32_Service -Filter "Name='HomeCanvasPcStats'" -ErrorAction SilentlyContinue
if ($null -ne $serviceInfo) {
    $existingExe = Get-ExecutableFromServicePath -PathName ([string]$serviceInfo.PathName)
    if ($null -eq $existingExe -or
        [IO.Path]::GetFullPath($existingExe) -ine [IO.Path]::GetFullPath($exeDest)) {
        throw "Il servizio HomeCanvasPcStats punta a un percorso diverso da ${exeDest}: rimozione interrotta."
    }

    if ($serviceInfo.State -ne 'Stopped') {
        Stop-Service -Name $script:ServiceName -Force -ErrorAction Stop
        $svc = Get-Service -Name $script:ServiceName -ErrorAction Stop
        $svc.WaitForStatus([System.ServiceProcess.ServiceControllerStatus]::Stopped, [TimeSpan]::FromSeconds(20))
    }

    & sc.exe delete $script:ServiceName | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Rimozione del servizio non riuscita (sc.exe $LASTEXITCODE)."
    }

    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    while ($null -ne (Get-CimInstance -ClassName Win32_Service -Filter "Name='HomeCanvasPcStats'" -ErrorAction SilentlyContinue)) {
        if ([DateTime]::UtcNow -ge $deadline) {
            throw "Il servizio HomeCanvasPcStats e' ancora presente dopo la rimozione."
        }
        Start-Sleep -Milliseconds 250
    }
}

Get-NetFirewallRule -Name $script:FirewallRuleName -ErrorAction SilentlyContinue | Remove-NetFirewallRule

if ([IO.File]::Exists($exeDest)) {
    [IO.File]::Delete($exeDest)
}
if ([IO.Directory]::Exists($installDir)) {
    $remaining = @([IO.Directory]::GetFileSystemEntries($installDir))
    if ($remaining.Count -eq 0) {
        [IO.Directory]::Delete($installDir)
    }
}

if ($RemoveData) {
    if ([IO.Directory]::Exists($dataDir)) {
        Remove-Item -LiteralPath $dataDir -Recurse -Force
    }
    Write-Output 'Servizio, regola firewall e dati rimossi. PawnIO non e'' stato modificato.'
}
else {
    Write-Output ("Servizio e regola firewall rimossi. Dati lasciati in {0} (usare -RemoveData per rimuoverli)." -f $dataDir)
}
