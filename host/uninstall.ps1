#Requires -Version 5.1
<#
Rimuove il servizio HomeCanvasPcStats, la sola regola firewall creata da
install.ps1 e ripristina la security descriptor predefinita del device PawnIO
(SYSTEM e Administrators) se presente, rimuovendo l'ACE aggiunta per il
service account (issue #22). Non disinstalla PawnIO, non tocca altre regole o
altri servizi. I dati in ProgramData vengono rimossi solo con -RemoveData.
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
$trayDir = [IO.Path]::Combine([Environment]::GetFolderPath('ProgramFiles'), 'PFMonitor')
$trayExeDest = [IO.Path]::Combine($trayDir, 'PFMonitor.Tray.exe')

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
}

$pawnIoRestore = Restore-PawnIoAcl
switch ($pawnIoRestore.Status) {
    'restored' {
        Write-Output ("ACL device PawnIO ripristinata alla security descriptor predefinita (accesso completo solo a SYSTEM e Administrators).")
    }
    'unchanged' {
        Write-Output ("ACL device PawnIO gia' alla security descriptor predefinita; nessuna modifica.")
    }
    'device-missing' {
        Write-Output ("Device PawnIO non rilevato: nessuna ACL del device da ripristinare.")
    }
    default {
        throw "Stato ripristino ACL PawnIO inatteso: $($pawnIoRestore.Status)"
    }
}

if ($null -ne $serviceInfo) {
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

$trayStartupRemoved = Remove-TrayStartupEntry
$trayStopped = Stop-TrayIndicatorProcess -TrayExePath $trayExeDest
$trayExisted = [IO.File]::Exists($trayExeDest)
if ($trayExisted) {
    $trayDeleteDeadline = [DateTime]::UtcNow.AddSeconds(5)
    while ([IO.File]::Exists($trayExeDest)) {
        try {
            [IO.File]::Delete($trayExeDest)
        }
        catch {
            if ([DateTime]::UtcNow -ge $trayDeleteDeadline) { throw }
            Start-Sleep -Milliseconds 200
        }
    }
}
if ([IO.Directory]::Exists($trayDir)) {
    $remainingTray = @([IO.Directory]::GetFileSystemEntries($trayDir))
    if ($remainingTray.Count -eq 0) {
        [IO.Directory]::Delete($trayDir)
    }
}
if ($trayStartupRemoved -or $trayStopped -gt 0 -or $trayExisted) {
    Write-Output 'Indicatore tray rimosso (eseguibile e voce di avvio automatico); il servizio non viene modificato dall''indicatore.'
}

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
    Write-Output 'Servizio, regola firewall e dati rimossi; ACL del device PawnIO ripristinata. PawnIO non e'' stato disinstallato.'
}
else {
    Write-Output ("Servizio e regola firewall rimossi; ACL del device PawnIO ripristinata. Dati lasciati in {0} (usare -RemoveData per rimuoverli). PawnIO non e' stato disinstallato." -f $dataDir)
}
