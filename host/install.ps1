#Requires -Version 5.1
<#
Installa o aggiorna il servizio HomeCanvasPcStats (Fase 3, issue #20, #22, #58).
Richiede PowerShell avviato come amministratore.

Modalita' predefinita (Install):
- genera e gestisce in modo idempotente un certificato server self-signed
  con SAN IP:<ListenAddress>; lo conserva byte per byte finche' valido,
  senza rinnovo automatico, e lo rigenera solo su -RenewCertificate o cambio IP;
- mostra l'impronta SHA-256 del certificato server pronta da copiare
  nell'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas;
- configura servizio, token opzionale, firewall ristretto e verifica
  post-installazione (/v1/health via HTTPS con pinning del certificato);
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

    # Parametro rimosso: mantenuto solo per restituire un errore chiaro.
    [Parameter(ParameterSetName = 'Install')]
    [string]$ExportCaTo,

    [Parameter(ParameterSetName = 'Install')]
    [switch]$RenewCertificate,

    # Parametro rimosso: mantenuto solo per restituire un errore chiaro.
    [Parameter(ParameterSetName = 'Install')]
    [switch]$RotateCa,

    [Parameter(ParameterSetName = 'Install')]
    [Parameter(ParameterSetName = 'Verify')]
    [string]$PanelUser = 'pi',

    [Parameter(ParameterSetName = 'Install')]
    [string]$SourceDirectory,

    [Parameter(ParameterSetName = 'Install')]
    [string]$TraySourceDirectory,

    [Parameter(ParameterSetName = 'Verify', Mandatory = $true)]
    [switch]$Verify
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
if ($PSBoundParameters.ContainsKey('RotateCa')) {
    throw "Il parametro -RotateCa e' stato rimosso: il certificato server e' self-signed e non esiste piu' una CA locale. Usare -RenewCertificate per rigenerare il certificato e mostrare la nuova impronta SHA-256."
}
if ($PSBoundParameters.ContainsKey('ExportCaTo')) {
    throw "Il parametro -ExportCaTo e' stato rimosso: la CA locale non viene piu' generata ne' esportata. Il widget usa l'impronta SHA-256 del certificato server mostrata da install.ps1."
}
. (Join-Path $PSScriptRoot 'InstallerCommon.ps1')
. (Join-Path $PSScriptRoot 'InstallerVerify.ps1')

$installDir = [IO.Path]::Combine([Environment]::GetFolderPath('ProgramFiles'), 'HomeCanvasPcStats')
$dataDir = [IO.Path]::Combine([Environment]::GetFolderPath('CommonApplicationData'), 'HomeCanvasPcStats')
$exeDest = [IO.Path]::Combine($installDir, 'HomeCanvasPcStats.exe')
$trayDir = [IO.Path]::Combine([Environment]::GetFolderPath('ProgramFiles'), 'PFMonitor')
$trayExeDest = [IO.Path]::Combine($trayDir, 'PFMonitor.Tray.exe')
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
if ([string]::IsNullOrWhiteSpace($TraySourceDirectory)) {
    $TraySourceDirectory = Join-Path $PSScriptRoot 'artifacts\publish\tray-win-x64'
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
    if ($RenewCertificate) {
        throw "RenewCertificate non e' compatibile con -CertificatePath/-PrivateKeyPath."
    }
    if (-not [IO.File]::Exists($CertificatePath)) { throw "Certificato non trovato: $CertificatePath" }
    if (-not [IO.File]::Exists($PrivateKeyPath)) { throw "Chiave privata non trovata: $PrivateKeyPath" }
    $certSource = [IO.Path]::GetFullPath($CertificatePath)
    $keySource = [IO.Path]::GetFullPath($PrivateKeyPath)
    $externalServerExpiresText = Format-UtcTimestamp -Value ([DateTimeOffset]::UtcNow)
    $externalCertPem = ''
    $externalKeyPem = ''
    try {
        $externalCertPem = [IO.File]::ReadAllText($certSource)
        $externalKeyPem = [IO.File]::ReadAllText($keySource)
        $externalValidation = [HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate(
            $externalCertPem, $externalKeyPem, $ListenAddress, [DateTimeOffset]::UtcNow)
        if (-not [string]::IsNullOrEmpty($externalValidation)) {
            throw $externalValidation
        }
        $externalServerExpiresValue = [HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateNotAfter($externalCertPem)
        $externalServerExpiresText = Format-UtcTimestamp -Value $externalServerExpiresValue
        $externalServerExpiresIso = ([DateTimeOffset]$externalServerExpiresValue).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", [Globalization.CultureInfo]::InvariantCulture)
    }
    catch {
        throw "Certificato esterno non valido: $($_.Exception.Message)"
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

$sourceTrayExe = Join-Path $TraySourceDirectory 'PFMonitor.Tray.exe'
if ([IO.File]::Exists($sourceTrayExe)) {
    if (-not [IO.Directory]::Exists($trayDir)) {
        [IO.Directory]::CreateDirectory($trayDir) | Out-Null
    }
    $null = Stop-TrayIndicatorProcess -TrayExePath $trayExeDest
    $tempTray = [IO.Path]::Combine($trayDir, '.PFMonitor.Tray.exe.' + [guid]::NewGuid().ToString('N') + '.tmp')
    [IO.File]::Copy($sourceTrayExe, $tempTray, $true)
    try {
        if ([IO.File]::Exists($trayExeDest)) {
            $backupTray = $tempTray + '.bak'
            [IO.File]::Replace($tempTray, $trayExeDest, $backupTray)
            if ([IO.File]::Exists($backupTray)) { [IO.File]::Delete($backupTray) }
        }
        else {
            [IO.File]::Move($tempTray, $trayExeDest)
        }
    }
    finally {
        if ([IO.File]::Exists($tempTray)) {
            try { [IO.File]::Delete($tempTray) } catch { }
        }
    }
    $packageRoot = Split-Path -Parent $PSScriptRoot
    $trayCommand = Get-TrayStartupCommand -TrayExePath $trayExeDest -PackageRoot $packageRoot
    Set-TrayStartupEntry -Command $trayCommand
    Write-Output ("Indicatore tray installato: {0} (avvio automatico al logon per tutti gli utenti; nessun privilegio di amministratore richiesto dall'indicatore)." -f $trayExeDest)
    Write-Output "L'indicatore tray si attiva al prossimo accesso oppure avviando PFMonitor.Tray.exe manualmente da un account utente standard (senza privilegi di amministratore)."
}
else {
    $null = Remove-TrayStartupEntry
    Write-Output ("ATTENZIONE: PFMonitor.Tray.exe non trovato in {0}; indicatore tray non installato. Verifica manuale: Servizi Windows, Get-Service HomeCanvasPcStats o wizard Manutenzione -> Verifica." -f $TraySourceDirectory)
}

$managedCertificate = -not $externalCertificate
$certificatePlan = $null
$serverFingerprint = ''
$serverExpiresText = ''
$serverExpiresIso = ''
$removedLegacyCaFiles = @()
$certificateChanged = $false
if ($externalCertificate) {
    Install-FileAtomic -SourcePath $certSource -DestinationPath $certDest -ServiceSid $serviceSid
    Install-FileAtomic -SourcePath $keySource -DestinationPath $keyDest -ServiceSid $serviceSid
    $serverFingerprint = [HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateSha256($externalCertPem).ToLowerInvariant()
    $serverExpiresText = $externalServerExpiresText
    $serverExpiresIso = $externalServerExpiresIso
    $removedLegacyCaFiles = @(Remove-ObsoleteCaFiles -DataDirectory $dataDir)
    Write-Output 'Certificato server esterno installato; nessuna CA locale generata o esportata.'
    Write-Output ("Certificate fingerprint (SHA-256): {0}" -f $serverFingerprint)
    Write-Output ("Scadenza certificato server: {0}." -f $serverExpiresText)
}
else {
    $certificatePlan = Resolve-CertificatePlan -DataDirectory $dataDir -ListenAddress $ListenAddress -RenewCertificate:$RenewCertificate
    $removedLegacyCaFiles = @(Save-ManagedCertificatePlan -Plan $certificatePlan -DataDirectory $dataDir -ServiceSid $serviceSid)
    $serverFingerprint = ([string]$certificatePlan.ServerSha256).ToLowerInvariant()
    $serverExpiresText = Format-UtcTimestamp -Value $certificatePlan.ServerNotAfter
    $serverExpiresIso = ([DateTimeOffset]$certificatePlan.ServerNotAfter).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", [Globalization.CultureInfo]::InvariantCulture)
    switch ($certificatePlan.Action) {
        'created' {
            Write-Output ("Generato certificato server self-signed con SAN IP:{0}." -f $ListenAddress)
            $certificateChanged = $true
        }
        'kept' {
            Write-Output ("Certificato server esistente conservato byte per byte (motivo: {0})." -f $certificatePlan.Reason)
        }
        'renewed-server' {
            Write-Output ("Certificato server rigenerato ({0})." -f $certificatePlan.Reason)
            $certificateChanged = $true
        }
    }
    Write-Output ("Certificate fingerprint (SHA-256): {0}" -f $serverFingerprint)
    Write-Output ("Scadenza certificato server: {0}." -f $serverExpiresText)
    if ($certificateChanged) {
        Write-Output "La nuova impronta SHA-256 e' cambiata: aggiornare l'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas e salvare."
    }
}
if ($removedLegacyCaFiles.Count -gt 0) {
    Write-Output ("Rimossi file CA obsoleti dalla cartella dati: {0}." -f ($removedLegacyCaFiles -join ', '))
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
    -ExternalCertificate:$externalCertificate `
    -CertificateFingerprint $serverFingerprint `
    -ServerExpiresUtc $serverExpiresIso `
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
$summaryArguments = @{
    ListenAddress = $ListenAddress
    Port = $Port
    PanelIp = $PanelIp
    PanelUser = $PanelUser
    CertificateFingerprint = $serverFingerprint
    InstallScriptPath = $installScriptPath
    ServerExpires = $serverExpiresText
    ExternalCertificate = [bool]$externalCertificate
    TokenGenerated = [bool]$GenerateToken
    CertificateChanged = [bool]$certificateChanged
}
Get-InstallSummaryLines @summaryArguments | ForEach-Object { Write-Output $_ }

if ($null -ne $verificationError) {
    throw $verificationError
}
