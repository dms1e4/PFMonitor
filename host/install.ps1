#Requires -Version 5.1
<#
Installa o aggiorna il servizio HomeCanvasPcStats (Fase 3, issue #20, #22 e #23).
Richiede PowerShell avviato come amministratore.

Modalita' predefinita (Install):
- genera e gestisce in modo idempotente una CA locale e un certificato server
  con SAN IP:<ListenAddress>;
- esporta il solo certificato pubblico della CA (ca.crt) e stampa il
  riepilogo con URL, percorso CA e comandi scp/ssh per il Pi;
- configura servizio, token opzionale, firewall ristretto e verifica
  post-installazione (/v1/health via HTTPS con CA e token quando disponibile);
- se il device PawnIO e' presente, imposta la sua security descriptor con
  accesso completo solo a SYSTEM, Administrators e service account (issue #22).

Modalita' -Verify:
- esegue solo la verifica post-installazione senza modificare lo stato.
#>
[CmdletBinding(DefaultParameterSetName = 'Install')]
param(
    [Parameter(ParameterSetName = 'Install', Mandatory = $true)]
    [Parameter(ParameterSetName = 'Verify', Mandatory = $false)]
    [string]$PanelIp,

    [Parameter(ParameterSetName = 'Install')]
    [Parameter(ParameterSetName = 'Verify')]
    [string]$ListenAddress,

    [Parameter(ParameterSetName = 'Install')]
    [Parameter(ParameterSetName = 'Verify')]
    [ValidateRange(1, 65535)]
    [int]$Port = 8765,

    [Parameter(ParameterSetName = 'Install')]
    [string]$CertificatePath,

    [Parameter(ParameterSetName = 'Install')]
    [string]$PrivateKeyPath,

    [Parameter(ParameterSetName = 'Install')]
    [switch]$GenerateToken,

    [Parameter(ParameterSetName = 'Install')]
    [string]$ExportCaTo,

    [Parameter(ParameterSetName = 'Install')]
    [switch]$RenewCertificate,

    [Parameter(ParameterSetName = 'Install')]
    [switch]$RotateCa,

    [Parameter(ParameterSetName = 'Install')]
    [Parameter(ParameterSetName = 'Verify')]
    [string]$PanelUser = 'pi',

    [Parameter(ParameterSetName = 'Install')]
    [string]$SourceDirectory,

    [Parameter(ParameterSetName = 'Verify', Mandatory = $true)]
    [switch]$Verify
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'InstallerCommon.ps1')
. (Join-Path $PSScriptRoot 'InstallerVerify.ps1')

$installDir = [IO.Path]::Combine([Environment]::GetFolderPath('ProgramFiles'), 'HomeCanvasPcStats')
$dataDir = [IO.Path]::Combine([Environment]::GetFolderPath('CommonApplicationData'), 'HomeCanvasPcStats')
$exeDest = [IO.Path]::Combine($installDir, 'HomeCanvasPcStats.exe')
$configDest = [IO.Path]::Combine($dataDir, 'config.json')
$certDest = [IO.Path]::Combine($dataDir, 'server.crt')
$keyDest = [IO.Path]::Combine($dataDir, 'server.key')
$tokenDest = [IO.Path]::Combine($dataDir, 'token.json')
$metadataDest = [IO.Path]::Combine($dataDir, $script:InstallMetadataFileName)
$bundleDir = [IO.Path]::Combine($dataDir, 'bundle')

if (-not (Test-IsAdministrator)) {
    throw "Avviare PowerShell come amministratore per installare o verificare il servizio."
}

if ($PSCmdlet.ParameterSetName -eq 'Verify') {
    $verifyArguments = @{
        DataDirectory = $dataDir
        InstallDirectory = $installDir
        QuietSuccess = $false
    }
    if ($PSBoundParameters.ContainsKey('PanelIp') -and -not [string]::IsNullOrWhiteSpace($PanelIp)) {
        $verifyArguments.PanelIp = $PanelIp
    }
    if ($PSBoundParameters.ContainsKey('ListenAddress') -and -not [string]::IsNullOrWhiteSpace($ListenAddress)) {
        $verifyArguments.ListenAddress = $ListenAddress
    }
    if ($PSBoundParameters.ContainsKey('Port')) {
        $verifyArguments.Port = $Port
    }
    try {
        Invoke-PostInstallVerification @verifyArguments
    }
    catch {
        Write-Output ("ERRORE: " + $_.Exception.Message)
        exit 1
    }
    exit 0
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
    Set-RestrictedAcl -Path $DestinationPath -ServiceSid $ServiceSid
}

if ([string]::IsNullOrWhiteSpace($SourceDirectory)) {
    $SourceDirectory = Join-Path $PSScriptRoot 'artifacts\publish\win-x64'
}

if ([string]::IsNullOrWhiteSpace($PanelIp)) {
    throw "PanelIp e' obbligatorio."
}
$PanelIp = $PanelIp.Trim()
if (-not (Test-PrivateIPv4 $PanelIp)) {
    throw "PanelIp deve essere un indirizzo IPv4 privato (10/8, 172.16/12 o 192.168/16)."
}
if ($PanelUser -notmatch '^[A-Za-z0-9._-]+$') {
    throw "PanelUser deve contenere solo lettere, cifre, punto, trattino o underscore."
}

$sourceExe = Join-Path $SourceDirectory 'HomeCanvasPcStats.exe'
if (-not [IO.File]::Exists($sourceExe)) {
    throw "Eseguibile non trovato: $sourceExe. Eseguire prima host\build.ps1 oppure indicare -SourceDirectory."
}
$sourceExe = [IO.Path]::GetFullPath($sourceExe)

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
$externalCertificate = $haveCertParam -and $haveKeyParam
if ($externalCertificate) {
    if ($RenewCertificate -or $RotateCa) {
        throw "RenewCertificate e RotateCa non sono compatibili con -CertificatePath/-PrivateKeyPath."
    }
    if (-not [string]::IsNullOrWhiteSpace($ExportCaTo)) {
        throw "ExportCaTo non e' compatibile con un certificato esterno fornito con -CertificatePath/-PrivateKeyPath."
    }
    if (-not [IO.File]::Exists($CertificatePath)) { throw "Certificato non trovato: $CertificatePath" }
    if (-not [IO.File]::Exists($PrivateKeyPath)) { throw "Chiave privata non trovata: $PrivateKeyPath" }
    $certSource = [IO.Path]::GetFullPath($CertificatePath)
    $keySource = [IO.Path]::GetFullPath($PrivateKeyPath)
    $externalServerExpiresText = 'n/d'
    $externalCert = $null
    try {
        $externalCertPem = [IO.File]::ReadAllText($certSource)
        $externalCert = [HomeCanvasPcStats.Installer.CertificateHelper]::LoadCertificateFromPem($externalCertPem)
        $externalServerExpiresText = Format-UtcTimestamp -Value ([DateTimeOffset]$externalCert.NotAfter.ToUniversalTime())
    }
    catch {
        throw "Certificato esterno non valido: $($_.Exception.Message)"
    }
    finally {
        if ($null -ne $externalCert) { $externalCert.Dispose() }
    }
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

$managedCa = -not $externalCertificate
$certificatePlan = $null
$caExportPath = ''
$caExpiresText = ''
$serverExpiresText = ''
if ($externalCertificate) {
    Install-FileAtomic -SourcePath $certSource -DestinationPath $certDest -ServiceSid $serviceSid
    Install-FileAtomic -SourcePath $keySource -DestinationPath $keyDest -ServiceSid $serviceSid
    $serverExpiresText = $externalServerExpiresText
    Write-Output 'Certificato server esterno installato; CA locale non generata ne'' esportata.'
}
else {
    $certificatePlan = Resolve-CertificatePlan -DataDirectory $dataDir -ListenAddress $ListenAddress -RenewCertificate:$RenewCertificate -RotateCa:$RotateCa
    $caExportPath = Save-ManagedCertificatePlan -Plan $certificatePlan -DataDirectory $dataDir -ServiceSid $serviceSid -ExportCaTo $ExportCaTo
    $caExpiresText = Format-UtcTimestamp -Value $certificatePlan.CaNotAfter
    $serverExpiresText = Format-UtcTimestamp -Value $certificatePlan.ServerNotAfter
    switch ($certificatePlan.Action) {
        'created' {
            Write-Output ("Generati CA locale e certificato server con SAN IP:{0}." -f $ListenAddress)
        }
        'kept' {
            Write-Output ("CA locale e certificato server esistenti conservati (motivo: {0})." -f $certificatePlan.Reason)
        }
        'renewed-server' {
            Write-Output ("Certificato server rinnovato con la CA locale esistente ({0}); nessuna azione richiesta sul Pi." -f $certificatePlan.Reason)
        }
        'rotated-ca' {
            Write-Output ("CA locale e certificato server rigenerati ({0}); eseguire i comandi scp/ssh del riepilogo sul Pi." -f $certificatePlan.Reason)
        }
    }
    Write-Output ("Scadenze certificati: CA {0}; server {1}." -f $caExpiresText, $serverExpiresText)
}

$generatedToken = $null
if ($GenerateToken) {
    $material = New-TokenMaterial
    Write-RestrictedUtf8FileAtomic -Path $tokenDest -Content $material.Json -ServiceSid $serviceSid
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
Write-RestrictedUtf8FileAtomic -Path $configDest -Content $configJson -ServiceSid $serviceSid

$metadataJson = New-InstallMetadataJson `
    -ListenAddress $ListenAddress `
    -Port $Port `
    -PanelIp $PanelIp `
    -PanelUser $PanelUser `
    -ManagedCa $managedCa `
    -CaExportPath $caExportPath `
    -CertificatePlan $certificatePlan
Write-RestrictedUtf8FileAtomic -Path $metadataDest -Content $metadataJson -ServiceSid $serviceSid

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

$pawnIoAcl = Set-PawnIoAcl -ServiceSid $serviceSid
switch ($pawnIoAcl.Status) {
    'applied' {
        Write-Output ("ACL device PawnIO aggiornata: accesso completo solo a SYSTEM, Administrators e {0}; riavviare il PC se cpu.temp resta n/d." -f $script:ServiceAccount)
    }
    'unchanged' {
        Write-Output ("ACL device PawnIO gia' configurata per SYSTEM, Administrators e {0}." -f $script:ServiceAccount)
    }
    'device-missing' {
        Write-Output "ATTENZIONE: device PawnIO non rilevato (ROOT\PAWNIO\0000): cpu.temp restera' n/d finche' PawnIO non viene installato separatamente con consenso esplicito e install.ps1 non viene rieseguito per applicare l'ACL."
    }
    default {
        throw "Stato ACL PawnIO inatteso: $($pawnIoAcl.Status)"
    }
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

$verificationError = $null
try {
    $verifyArgs = @{
        DataDirectory = $dataDir
        InstallDirectory = $installDir
        PanelIp = $PanelIp
        ListenAddress = $ListenAddress
        Port = $Port
        Token = $generatedToken
        QuietSuccess = $false
    }
    Invoke-PostInstallVerification @verifyArgs
}
catch {
    $verificationError = $_
}

$installScriptPath = $PSCommandPath
if ([string]::IsNullOrWhiteSpace($installScriptPath)) {
    $installScriptPath = $MyInvocation.MyCommand.Path
}
$panelCaScriptPath = [IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $PSScriptRoot) 'tools\install-panel-ca.sh'))
$summaryArguments = @{
    ListenAddress = $ListenAddress
    Port = $Port
    PanelIp = $PanelIp
    PanelUser = $PanelUser
    CaCertificatePath = $(if ($managedCa) { $caExportPath } else { Join-Path $dataDir 'ca.crt' })
    InstallScriptPath = $installScriptPath
    PanelCaScriptPath = $panelCaScriptPath
    CaExpires = $(if ($managedCa) { $caExpiresText } else { '' })
    ServerExpires = $serverExpiresText
    ExternalCertificate = [bool]$externalCertificate
    TokenGenerated = [bool]$GenerateToken
    CaRotated = [bool]($null -ne $certificatePlan -and $certificatePlan.Action -eq 'rotated-ca')
    ServerRenewed = [bool]($null -ne $certificatePlan -and $certificatePlan.Action -eq 'renewed-server')
}
Get-InstallSummaryLines @summaryArguments | ForEach-Object { Write-Output $_ }

if ($null -ne $verificationError) {
    throw $verificationError
}
