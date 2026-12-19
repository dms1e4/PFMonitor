#Requires -Version 5.1
<#
Installa o aggiorna il servizio HomeCanvasPcStats (Fase 3, issue #20).
Richiede PowerShell avviato come amministratore.
Il certificato server (PEM + chiave privata PEM) viene fornito all'installer
e validato dall'host all'avvio. Generazione CA, export pubblico, riepilogo
guidato e verifica post-installazione sono nella issue #23.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$PanelIp,
    [string]$ListenAddress,
    [ValidateRange(1, 65535)][int]$Port = 8765,
    [string]$CertificatePath,
    [string]$PrivateKeyPath,
    [switch]$GenerateToken,
    [string]$SourceDirectory
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'InstallerCommon.ps1')

if ([string]::IsNullOrWhiteSpace($SourceDirectory)) {
    $SourceDirectory = Join-Path $PSScriptRoot 'artifacts\publish\win-x64'
}

function Get-ServiceInfo {
    param([Parameter(Mandatory = $true)][string]$Name)
    return Get-CimInstance -ClassName Win32_Service -Filter "Name='$Name'" -ErrorAction SilentlyContinue
}

function Install-FileAtomic {
    param(
        [Parameter(Mandatory = $true)][string]$SourcePath,
        [Parameter(Mandatory = $true)][string]$DestinationPath,
        [Parameter(Mandatory = $true)][string]$ServiceSid
    )
    $directory = [IO.Path]::GetDirectoryName($DestinationPath)
    $temp = [IO.Path]::Combine($directory, '.' + [IO.Path]::GetFileName($DestinationPath) + '.' + [guid]::NewGuid().ToString('N') + '.tmp')
    [IO.File]::Copy($SourcePath, $temp, $true)
    Set-RestrictedAcl -Path $temp -ServiceSid $ServiceSid
    try {
        if ([IO.File]::Exists($DestinationPath)) {
            $backup = $temp + '.bak'
            [IO.File]::Replace($temp, $DestinationPath, $backup)
            if ([IO.File]::Exists($backup)) { [IO.File]::Delete($backup) }
        }
        else {
            [IO.File]::Move($temp, $DestinationPath)
        }
    }
    finally {
        if ([IO.File]::Exists($temp)) {
            try { [IO.File]::Delete($temp) } catch { }
        }
    }
}

if (-not (Test-IsAdministrator)) {
    throw "Avviare PowerShell come amministratore per installare il servizio."
}

if (-not (Test-PrivateIPv4 $PanelIp)) {
    throw "PanelIp deve essere un indirizzo IPv4 privato (10/8, 172.16/12 o 192.168/16)."
}
$PanelIp = $PanelIp.Trim()

$sourceExe = Join-Path $SourceDirectory 'HomeCanvasPcStats.exe'
if (-not [IO.File]::Exists($sourceExe)) {
    throw "Eseguibile non trovato: $sourceExe. Eseguire prima host\build.ps1 oppure indicare -SourceDirectory."
}
$sourceExe = [IO.Path]::GetFullPath($sourceExe)

$installDir = [IO.Path]::Combine([Environment]::GetFolderPath('ProgramFiles'), 'HomeCanvasPcStats')
$dataDir = [IO.Path]::Combine([Environment]::GetFolderPath('CommonApplicationData'), 'HomeCanvasPcStats')
$exeDest = [IO.Path]::Combine($installDir, 'HomeCanvasPcStats.exe')
$configDest = [IO.Path]::Combine($dataDir, 'config.json')
$certDest = [IO.Path]::Combine($dataDir, 'server.crt')
$keyDest = [IO.Path]::Combine($dataDir, 'server.key')
$tokenDest = [IO.Path]::Combine($dataDir, 'token.json')
$bundleDir = [IO.Path]::Combine($dataDir, 'bundle')

if ([string]::IsNullOrWhiteSpace($ListenAddress)) {
    $candidates = @()
    $seen = @{}
    foreach ($addr in @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction Stop)) {
        if ($addr.AddressState -ne 'Preferred') { continue }
        if (-not (Test-PrivateIPv4 $addr.IPAddress)) { continue }
        $adapter = Get-NetAdapter -InterfaceIndex $addr.InterfaceIndex -ErrorAction SilentlyContinue
        if ($null -eq $adapter -or $adapter.Status -ne 'Up') { continue }
        if (-not $seen.ContainsKey($addr.IPAddress)) {
            $seen[$addr.IPAddress] = $true
            $candidates += $addr.IPAddress
        }
    }
    if ($candidates.Count -ne 1) {
        $list = if ($candidates.Count -eq 0) { 'nessuno' } else { $candidates -join ', ' }
        throw "Impossibile determinare univocamente l'IP privato del PC (trovati: $list). Indicare -ListenAddress."
    }
    $ListenAddress = $candidates[0]
}
if (-not (Test-PrivateIPv4 $ListenAddress)) {
    throw "ListenAddress deve essere un indirizzo IPv4 privato."
}
$ListenAddress = $ListenAddress.Trim()
if ($ListenAddress -eq $PanelIp) {
    throw "ListenAddress e PanelIp devono essere indirizzi diversi."
}

$listenIp = @(Get-NetIPAddress -AddressFamily IPv4 -IPAddress $ListenAddress -ErrorAction SilentlyContinue) | Select-Object -First 1
if ($null -eq $listenIp) {
    throw "L'indirizzo $ListenAddress non e' configurato su questo PC."
}
$networkProfile = @(Get-NetConnectionProfile -InterfaceIndex $listenIp.InterfaceIndex -ErrorAction SilentlyContinue) | Select-Object -First 1
if ($null -eq $networkProfile -or $networkProfile.NetworkCategory -ne 'Private') {
    throw "La rete di $ListenAddress non e' impostata come Privata: la regola firewall usa solo il profilo Private."
}

$haveCertParam = -not [string]::IsNullOrWhiteSpace($CertificatePath)
$haveKeyParam = -not [string]::IsNullOrWhiteSpace($PrivateKeyPath)
if ($haveCertParam -xor $haveKeyParam) {
    throw "CertificatePath e PrivateKeyPath devono essere indicati insieme."
}
$copyCertificate = $haveCertParam -and $haveKeyParam
if ($copyCertificate) {
    if (-not [IO.File]::Exists($CertificatePath)) { throw "Certificato non trovato: $CertificatePath" }
    if (-not [IO.File]::Exists($PrivateKeyPath)) { throw "Chiave privata non trovata: $PrivateKeyPath" }
    $certSource = [IO.Path]::GetFullPath($CertificatePath)
    $keySource = [IO.Path]::GetFullPath($PrivateKeyPath)
}
elseif (-not ([IO.File]::Exists($certDest) -and [IO.File]::Exists($keyDest))) {
    throw "Indicare -CertificatePath e -PrivateKeyPath al primo install (PEM del certificato server e della chiave privata)."
}

$sidOutput = & sc.exe showsid $script:ServiceName 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) {
    throw "Impossibile determinare il SID del servizio (sc.exe showsid)."
}
$serviceSid = Get-ServiceSidFromScOutput -Output $sidOutput
if ($null -eq $serviceSid) {
    throw "SID del servizio non trovato nell'output di sc.exe showsid."
}

$existingService = Get-ServiceInfo -Name $script:ServiceName
if ($null -ne $existingService) {
    $existingExe = Get-ExecutableFromServicePath -PathName ([string]$existingService.PathName)
    if ($null -eq $existingExe -or
        [IO.Path]::GetFullPath($existingExe) -ine [IO.Path]::GetFullPath($exeDest)) {
        throw "Esiste un servizio $($script:ServiceName) estraneo (percorso diverso da $exeDest): installazione interrotta."
    }
    if ($existingService.State -ne 'Stopped') {
        Stop-Service -Name $script:ServiceName -Force -ErrorAction Stop
        $svc = Get-Service -Name $script:ServiceName -ErrorAction Stop
        $svc.WaitForStatus([System.ServiceProcess.ServiceControllerStatus]::Stopped, [TimeSpan]::FromSeconds(20))
    }
}

foreach ($dir in @($installDir, $dataDir)) {
    if (-not [IO.Directory]::Exists($dir)) {
        [IO.Directory]::CreateDirectory($dir) | Out-Null
    }
    Set-RestrictedAcl -Path $dir -ServiceSid $serviceSid -Directory
}
if (-not [IO.Directory]::Exists($bundleDir)) {
    [IO.Directory]::CreateDirectory($bundleDir) | Out-Null
}
Set-RestrictedAcl -Path $bundleDir -ServiceSid $serviceSid -Directory -AllowServiceWrite

Install-FileAtomic -SourcePath $sourceExe -DestinationPath $exeDest -ServiceSid $serviceSid
if ($copyCertificate) {
    Install-FileAtomic -SourcePath $certSource -DestinationPath $certDest -ServiceSid $serviceSid
    Install-FileAtomic -SourcePath $keySource -DestinationPath $keyDest -ServiceSid $serviceSid
}
else {
    Set-RestrictedAcl -Path $certDest -ServiceSid $serviceSid
    Set-RestrictedAcl -Path $keyDest -ServiceSid $serviceSid
}

$generatedToken = $null
if ($GenerateToken) {
    $material = New-TokenMaterial
    Write-Utf8FileAtomic -Path $tokenDest -Content $material.Json
    Set-RestrictedAcl -Path $tokenDest -ServiceSid $serviceSid
    $generatedToken = $material.Token
    Write-Output 'Nuovo token generato: viene mostrato una sola volta, conservarlo ora.'
    Write-Output ("Token: {0}" -f $generatedToken)
}
elseif ([IO.File]::Exists($tokenDest)) {
    Set-RestrictedAcl -Path $tokenDest -ServiceSid $serviceSid
}

$tokenRequired = [IO.File]::Exists($tokenDest)
$tokenRequiredJson = if ($tokenRequired) { 'true' } else { 'false' }
$configJson = '{"listenAddress":"' + $ListenAddress + '","port":' + [string]$Port + ',"tokenRequired":' + $tokenRequiredJson + '}'
Write-Utf8FileAtomic -Path $configDest -Content $configJson
Set-RestrictedAcl -Path $configDest -ServiceSid $serviceSid

$existingService = Get-ServiceInfo -Name $script:ServiceName
if ($null -eq $existingService) {
    $binaryPath = '"' + $exeDest + '" --service'
    New-Service -Name $script:ServiceName -BinaryPathName $binaryPath -DisplayName 'HomeCanvas Pc Stats' -Description 'PFMonitor host HTTPS per HomeCanvas.' -StartupType Automatic | Out-Null
}

& sc.exe config $script:ServiceName obj= $script:ServiceAccount | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Configurazione dell'account virtuale del servizio non riuscita (sc.exe $LASTEXITCODE)."
}
& sc.exe description $script:ServiceName 'PFMonitor host HTTPS per HomeCanvas.' | Out-Null
& sc.exe sdset $script:ServiceName $script:ServiceSddl | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Impostazione della DACL del servizio non riuscita (sc.exe $LASTEXITCODE)."
}

$serviceRegistryKey = "HKLM:\SYSTEM\CurrentControlSet\Services\$($script:ServiceName)"
New-ItemProperty -Path $serviceRegistryKey -Name 'Environment' -PropertyType MultiString -Value @("DOTNET_BUNDLE_EXTRACT_BASE_DIR=$bundleDir") -Force | Out-Null

$serviceInfo = Get-ServiceInfo -Name $script:ServiceName
if ($null -eq $serviceInfo) {
    throw "Servizio non trovato dopo la creazione."
}
$installedExe = Get-ExecutableFromServicePath -PathName ([string]$serviceInfo.PathName)
if ($null -eq $installedExe -or
    [IO.Path]::GetFullPath($installedExe) -ine [IO.Path]::GetFullPath($exeDest) -or
    ([string]$serviceInfo.PathName -notmatch '--service')) {
    throw "Percorso del servizio inatteso: $($serviceInfo.PathName)"
}
if ([string]$serviceInfo.StartName -ine $script:ServiceAccount) {
    throw "Account del servizio inatteso: $($serviceInfo.StartName)"
}

$ruleName = $script:FirewallRuleName
Get-NetFirewallRule -Name $ruleName -ErrorAction SilentlyContinue | Remove-NetFirewallRule
$firewallParams = New-FirewallRuleParameters -Port $Port -ProgramPath $exeDest -ListenAddress $ListenAddress -PanelIp $PanelIp
New-NetFirewallRule @firewallParams | Out-Null

if (-not [Diagnostics.EventLog]::SourceExists($script:ServiceName)) {
    New-EventLog -LogName Application -Source $script:ServiceName -ErrorAction Stop
}

try {
    Start-Service -Name $script:ServiceName -ErrorAction Stop
}
catch {
    throw "Avvio del servizio non riuscito. Controllare configurazione, token e certificato in $dataDir. Dettaglio: $($_.Exception.Message)"
}
$service = Get-Service -Name $script:ServiceName -ErrorAction Stop
try {
    $service.WaitForStatus([System.ServiceProcess.ServiceControllerStatus]::Running, [TimeSpan]::FromSeconds(15))
}
catch {
    throw "Il servizio non e' rimasto in esecuzione. Controllare configurazione, token e certificato in $dataDir."
}
$service.Refresh()
if ($service.Status -ne [System.ServiceProcess.ServiceControllerStatus]::Running) {
    throw "Il servizio non e' in esecuzione (stato: $($service.Status))."
}

Write-Output 'Installazione completata.'
Write-Output ("URL widget: https://{0}:{1}/v1/stats" -f $ListenAddress, $Port)
Write-Output ("Pannello autorizzato dal firewall: {0}" -f $PanelIp)
Write-Output ("Dati e certificato: {0}" -f $dataDir)
Write-Output ("Directory di estrazione single-file: {0}" -f $bundleDir)
if ($null -ne $generatedToken) {
    Write-Output 'Il token generato e'' stato mostrato una sola volta sopra; non viene salvato in chiaro.'
}
