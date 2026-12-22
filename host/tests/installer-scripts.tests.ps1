# Test automatici delle funzioni pure degli script PowerShell di installazione (Windows PowerShell 5.1+).
# Esecuzione: powershell -NoProfile -ExecutionPolicy Bypass -File host\tests\installer-scripts.tests.ps1

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$passed = 0
$failed = 0

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw "ASSERT FAILED: $Message" }
}

function Assert-Equal {
    param($Expected, $Actual, [string]$Message)
    if ($Expected -ne $Actual) {
        throw "ASSERT FAILED: $Message (expected='$Expected', actual='$Actual')"
    }
}

function Run-Test {
    param([string]$Name, [scriptblock]$Body)
    try {
        & $Body
        $script:passed++
        Write-Output "PASS $Name"
    }
    catch {
        $script:failed++
        Write-Output "FAIL $Name : $($_.Exception.Message)"
    }
}

$hostDir = Split-Path -Parent $PSScriptRoot
. (Join-Path $hostDir 'InstallerCommon.ps1')
. (Join-Path $hostDir 'InstallerVerify.ps1')

$serviceSid = 'S-1-5-80-2177239043-3911656559-2594163737-2174476129-3088589985'

function New-TestCaSignedServerCertificate {
    param([string]$ListenAddress = '192.168.1.213')
    Initialize-InstallerCertificateHelper
    $now = [DateTimeOffset]::UtcNow
    $caRsa = [Security.Cryptography.RSA]::Create(2048)
    $caCert = $null
    $issuer = $null
    $serverRsa = $null
    $serverCert = $null
    $rng = $null
    try {
        $caRequest = New-Object Security.Cryptography.X509Certificates.CertificateRequest(
            'CN=PFMonitor Test CA',
            $caRsa,
            [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $caRequest.CertificateExtensions.Add((New-Object Security.Cryptography.X509Certificates.X509BasicConstraintsExtension($true, $false, 0, $true)))
        $caRequest.CertificateExtensions.Add((New-Object Security.Cryptography.X509Certificates.X509KeyUsageExtension(
            ([Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyCertSign -bor [Security.Cryptography.X509Certificates.X509KeyUsageFlags]::CrlSign),
            $true)))
        $caCert = $caRequest.CreateSelfSigned($now.AddDays(-1), $now.AddDays(2))
        $issuer = $caCert

        $serverRsa = [Security.Cryptography.RSA]::Create(2048)
        $request = New-Object Security.Cryptography.X509Certificates.CertificateRequest(
            'CN=PFMonitor Host Test',
            $serverRsa,
            [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $request.CertificateExtensions.Add((New-Object Security.Cryptography.X509Certificates.X509BasicConstraintsExtension($false, $false, 0, $true)))
        $request.CertificateExtensions.Add((New-Object Security.Cryptography.X509Certificates.X509KeyUsageExtension(
            ([Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature -bor [Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyEncipherment),
            $true)))
        $eku = New-Object Security.Cryptography.OidCollection
        [void]$eku.Add((New-Object Security.Cryptography.Oid('1.3.6.1.5.5.7.3.1')))
        $request.CertificateExtensions.Add((New-Object Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension($eku, $false)))
        $san = New-Object Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder
        $san.AddIpAddress([Net.IPAddress]::Parse($ListenAddress))
        $request.CertificateExtensions.Add($san.Build())
        $serial = New-Object byte[] 12
        $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
        do {
            $rng.GetBytes($serial)
            $serial[0] = $serial[0] -band 0x7F
        } while (@($serial | Where-Object { $_ -ne 0 }).Count -eq 0)
        $serverCert = $request.Create($issuer, $now.AddMinutes(-5), $now.AddDays(2), $serial)

        return [pscustomobject]@{
            ServerCertificatePem = [HomeCanvasPcStats.Installer.CertificateHelper]::ExportCertificatePem($serverCert.RawData)
            ServerPrivateKeyPem = [HomeCanvasPcStats.Installer.CertificateHelper]::ExportRsaPrivateKeyPem($serverRsa.ExportParameters($true), $true)
            CaCertificatePem = [HomeCanvasPcStats.Installer.CertificateHelper]::ExportCertificatePem($caCert.RawData)
            CaPrivateKeyPem = [HomeCanvasPcStats.Installer.CertificateHelper]::ExportRsaPrivateKeyPem($caRsa.ExportParameters($true), $true)
        }
    }
    finally {
        if ($null -ne $rng) { $rng.Dispose() }
        if ($null -ne $serverCert) { $serverCert.Dispose() }
        if ($null -ne $issuer) { $issuer.Dispose() }
        if ($null -ne $caCert) { $caCert.Dispose() }
        if ($null -ne $serverRsa) { $serverRsa.Dispose() }
        if ($null -ne $caRsa) { $caRsa.Dispose() }
    }
}

Run-Test 'Test-PrivateIPv4' {
    Assert-True (Test-PrivateIPv4 '10.0.0.1') '10/8'
    Assert-True (Test-PrivateIPv4 '172.16.0.1') '172.16'
    Assert-True (Test-PrivateIPv4 '172.31.255.254') '172.31'
    Assert-True (Test-PrivateIPv4 '192.168.1.213') '192.168'
    Assert-True (-not (Test-PrivateIPv4 '127.0.0.1')) 'loopback'
    Assert-True (-not (Test-PrivateIPv4 '0.0.0.0')) 'any'
    Assert-True (-not (Test-PrivateIPv4 '8.8.8.8')) 'public'
    Assert-True (-not (Test-PrivateIPv4 '172.15.0.1')) '172.15'
    Assert-True (-not (Test-PrivateIPv4 '172.32.0.1')) '172.32'
    Assert-True (-not (Test-PrivateIPv4 '192.168.001.1')) 'leading zero'
    Assert-True (-not (Test-PrivateIPv4 '192.168.1.1/24')) 'cidr'
    Assert-True (-not (Test-PrivateIPv4 '')) 'empty'
    Assert-True (-not (Test-PrivateIPv4 'localhost')) 'hostname'
}

Run-Test 'Get-ServiceSidFromScOutput' {
    $sample = "NOME: HomeCanvasPcStats`r`nSID SERVIZIO: $serviceSid`r`nSTATO: Inattivo`r`n"
    Assert-Equal $serviceSid (Get-ServiceSidFromScOutput -Output $sample) 'sid estratto'
    Assert-True ($null -eq (Get-ServiceSidFromScOutput -Output 'nessun sid')) 'sid assente'
}

Run-Test 'Get-ExecutableFromServicePath' {
    Assert-Equal 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' `
        (Get-ExecutableFromServicePath -PathName '"C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe" --service') 'quoted with args'
    Assert-Equal 'C:\Apps\Host.exe' (Get-ExecutableFromServicePath -PathName 'C:\Apps\Host.exe --service') 'unquoted with args'
    Assert-Equal 'C:\Apps\Host.exe' (Get-ExecutableFromServicePath -PathName 'C:\Apps\Host.exe') 'unquoted only'
    Assert-True ($null -eq (Get-ExecutableFromServicePath -PathName '')) 'empty path'
    Assert-True ($null -eq (Get-ExecutableFromServicePath -PathName '"broken')) 'broken quote'
}

Run-Test 'New-TokenMaterial formato e hash' {
    $material = New-TokenMaterial
    Assert-True ($material.Token -match '^[A-Za-z0-9_-]{43}$') 'token base64url 32 byte'
    Assert-True ($material.Json -notmatch [regex]::Escape($material.Token)) 'token assente dal json'
    $record = $material.Json | ConvertFrom-Json
    Assert-Equal 'sha256-salted' $record.algorithm 'algoritmo'
    $salt = [Convert]::FromBase64String($record.salt)
    $hash = [Convert]::FromBase64String($record.hash)
    Assert-Equal 16 $salt.Length 'salt 16 byte'
    Assert-Equal 32 $hash.Length 'hash 32 byte'
    $tokenBytes = [Text.Encoding]::UTF8.GetBytes($material.Token)
    $combined = New-Object byte[] ($salt.Length + $tokenBytes.Length)
    [Buffer]::BlockCopy($salt, 0, $combined, 0, $salt.Length)
    [Buffer]::BlockCopy($tokenBytes, 0, $combined, $salt.Length, $tokenBytes.Length)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $computed = $sha.ComputeHash($combined) } finally { $sha.Dispose() }
    Assert-Equal ([Convert]::ToBase64String($computed)) ([Convert]::ToBase64String($hash)) 'hash verificabile'
    $another = New-TokenMaterial
    Assert-True ($another.Token -ne $material.Token) 'token casuale'
}

Run-Test 'New-RestrictedAcl directory e file' {
    foreach ($isDirectory in @($true, $false)) {
        $acl = New-RestrictedAcl -ServiceSid $serviceSid -Directory:$isDirectory
        Assert-True $acl.AreAccessRulesProtected 'eredita disabilitata'
        $owner = $acl.GetOwner([System.Security.Principal.SecurityIdentifier])
        Assert-Equal 'S-1-5-32-544' $owner.Value 'owner Administrators'

        $rules = @($acl.GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier]))
        Assert-Equal 3 $rules.Count 'tre ACE esplicite'
        $map = @{}
        foreach ($rule in $rules) {
            Assert-Equal ([System.Security.AccessControl.AccessControlType]::Allow) $rule.AccessControlType 'tipo Allow'
            $map[$rule.IdentityReference.Value] = $rule
        }
        Assert-True $map.ContainsKey('S-1-5-18') 'SYSTEM presente'
        Assert-True $map.ContainsKey('S-1-5-32-544') 'Administrators presente'
        Assert-True $map.ContainsKey($serviceSid) 'service SID presente'
        Assert-True (-not $map.ContainsKey('S-1-5-32-545')) 'Users assente'
        Assert-True (-not $map.ContainsKey('S-1-1-0')) 'Everyone assente'
        Assert-True (-not $map.ContainsKey('S-1-5-11')) 'Authenticated Users assente'
        Assert-True (-not $map.ContainsKey('S-1-5-4')) 'INTERACTIVE assente'

        $full = [System.Security.AccessControl.FileSystemRights]::FullControl
        Assert-Equal $full $map['S-1-5-18'].FileSystemRights 'SYSTEM full'
        Assert-Equal $full $map['S-1-5-32-544'].FileSystemRights 'Administrators full'
        $serviceRights = $map[$serviceSid].FileSystemRights
        $readExecute = [System.Security.AccessControl.FileSystemRights]::ReadAndExecute
        Assert-True (($serviceRights -band $readExecute) -eq $readExecute) 'service SID legge ed esegue'
        $forbidden = [System.Security.AccessControl.FileSystemRights]::Write -bor
            [System.Security.AccessControl.FileSystemRights]::Delete -bor
            [System.Security.AccessControl.FileSystemRights]::ChangePermissions -bor
            [System.Security.AccessControl.FileSystemRights]::TakeOwnership
        Assert-True (($serviceRights -band $forbidden) -eq 0) 'service SID senza scrittura, delete o ACL'

        if ($isDirectory) {
            Assert-Equal ([System.Security.AccessControl.InheritanceFlags]'ContainerInherit, ObjectInherit') $map[$serviceSid].InheritanceFlags 'eredita cartella'
        }
        else {
            Assert-Equal ([System.Security.AccessControl.InheritanceFlags]::None) $map[$serviceSid].InheritanceFlags 'nessuna eredita file'
        }
    }

    $bundleAcl = New-RestrictedAcl -ServiceSid $serviceSid -Directory -AllowServiceWrite
    $bundleRules = @($bundleAcl.GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier]))
    $bundleMap = @{}
    foreach ($rule in $bundleRules) { $bundleMap[$rule.IdentityReference.Value] = $rule }
    Assert-True (($bundleMap[$serviceSid].FileSystemRights -band [System.Security.AccessControl.FileSystemRights]::Modify) -eq [System.Security.AccessControl.FileSystemRights]::Modify) 'bundle Modify per il servizio'
    Assert-True (($bundleMap[$serviceSid].FileSystemRights -band [System.Security.AccessControl.FileSystemRights]::TakeOwnership) -eq 0) 'bundle senza TakeOwnership'
    Assert-True (-not $bundleMap.ContainsKey('S-1-5-32-545')) 'bundle senza Users'
    $rejected = $false
    try { [void](New-RestrictedAcl -ServiceSid $serviceSid -AllowServiceWrite) } catch { $rejected = $true }
    Assert-True $rejected 'AllowServiceWrite rifiutato sui file'
}

Run-Test 'New-FirewallRuleParameters regola ristretta' {
    $params = New-FirewallRuleParameters -Port 8765 -ProgramPath 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' -ListenAddress '192.168.1.213' -PanelIp '192.168.1.221'
    Assert-Equal 'HomeCanvasPcStats HTTPS' $params.Name 'nome esatto'
    Assert-Equal 'Inbound' $params.Direction 'direzione'
    Assert-Equal 'Allow' $params.Action 'azione'
    Assert-Equal 'TCP' $params.Protocol 'protocollo'
    Assert-Equal '8765' $params.LocalPort 'porta'
    Assert-Equal 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' $params.Program 'programma'
    Assert-Equal 'Private' $params.Profile 'solo profilo privato'
    Assert-Equal '192.168.1.213' $params.LocalAddress 'IP locale esatto'
    Assert-Equal '192.168.1.221' $params.RemoteAddress 'IP pannello esatto'
    Assert-Equal 'Block' $params.EdgeTraversalPolicy 'nessun edge traversal'
    Assert-Equal 'True' $params.Enabled 'abilitata'
    $values = @($params.Values) -join ' '
    Assert-True ($values -notmatch 'Any') 'nessun Any'
    Assert-True ($values -notmatch 'Public') 'nessun profilo pubblico'
}

Run-Test 'Write-Utf8FileAtomic crea e sostituisce senza BOM ne residui' {
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-ps-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $path = Join-Path $directory 'config.json'
        Write-Utf8FileAtomic -Path $path -Content '{"a":1}'
        $bytes = [IO.File]::ReadAllBytes($path)
        Assert-True (-not ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)) 'nessun BOM'
        Assert-Equal '{"a":1}' ([IO.File]::ReadAllText($path))

        $stream = [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]'ReadWrite, Delete')
        try {
            Write-Utf8FileAtomic -Path $path -Content ''
        }
        finally {
            $stream.Dispose()
        }
        Assert-Equal '' ([IO.File]::ReadAllText($path)) 'contenuto sostituito'
        $files = @([IO.Directory]::GetFiles($directory))
        Assert-Equal 1 $files.Count 'nessun file temporaneo o backup'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Indicatore tray: comando avvio, registro e pulizia selettiva' {
    $trayExe = 'C:\Program Files\PFMonitor\PFMonitor.Tray.exe'
    $packageRoot = 'C:\PFMonitor\PFMonitor-0.1.0'
    $command = Get-TrayStartupCommand -TrayExePath $trayExe -PackageRoot $packageRoot
    Assert-Equal ('"{0}" --package-root "{1}"' -f $trayExe, $packageRoot) $command 'comando Run quotato'
    Assert-True ($command -notmatch 'token|server\.key|server\.crt') 'nessun segreto nel comando Run'
    $badCommand = $false
    try { [void](Get-TrayStartupCommand -TrayExePath 'C:\bad"exe' -PackageRoot $packageRoot) } catch { $badCommand = $true }
    Assert-True $badCommand 'virgolette rifiutate nel percorso tray'
    $badNewline = $false
    try { [void](Get-TrayStartupCommand -TrayExePath $trayExe -PackageRoot "C:\bad`nroot") } catch { $badNewline = $true }
    Assert-True $badNewline 'newline rifiutata nella radice'

    $testRoot = 'HKCU:\Software\PFMonitorTrayTest-' + [guid]::NewGuid().ToString('N')
    New-Item -Path $testRoot -Force | Out-Null
    try {
        Set-TrayStartupEntry -Command $command -RegistryPath $testRoot
        $stored = (Get-ItemProperty -Path $testRoot -Name 'PFMonitor.Tray').'PFMonitor.Tray'
        Assert-Equal $command $stored 'voce Run salvata'
        Assert-True (Remove-TrayStartupEntry -RegistryPath $testRoot) 'voce Run rimossa'
        Assert-True (-not (Remove-TrayStartupEntry -RegistryPath $testRoot)) 'rimozione idempotente'
    }
    finally {
        Remove-Item -Path $testRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Run-Test 'Sintassi script PowerShell e vincoli statici' {
    foreach ($name in @('install.ps1', 'uninstall.ps1', 'build.ps1', 'build-wizard.ps1', 'build-tray.ps1', 'InstallerCommon.ps1', 'InstallerCertificates.ps1', 'InstallerPawnio.ps1', 'InstallerVerify.ps1')) {
        $path = Join-Path $hostDir $name
        $tokens = $null
        $errors = $null
        [void][System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$errors)
        Assert-Equal 0 $errors.Count ("errori di sintassi in ${name}: " + (($errors | ForEach-Object { $_.Message }) -join '; '))
    }

    $installText = [IO.File]::ReadAllText((Join-Path $hostDir 'install.ps1'))
    Assert-True ($installText -match 'Test-IsAdministrator') 'installer richiede elevazione'
    Assert-True ($installText -match 'Set-RestrictedAcl') 'installer applica ACL'
    Assert-True ($installText -match 'New-FirewallRuleParameters') 'installer usa specifica firewall'
    Assert-True ($installText -notmatch 'Start-Transcript') 'nessuna trascrizione'
    Assert-True ($installText -notmatch 'PawnIO_setup|winget|Invoke-WebRequest|Start-BitsTransfer') 'nessun download/installazione automatica'
    Assert-True ($installText -match 'tokenRequired') 'configurazione tokenRequired scritta'
    Assert-True ($installText -match 'DOTNET_BUNDLE_EXTRACT_BASE_DIR') 'directory estrazione single-file dedicata'
    Assert-True ($installText -match 'AllowServiceWrite') 'ACL di scrittura solo per la directory di estrazione'
    Assert-Equal 1 ([regex]::Matches($installText, 'Write-Output \("Token:')).Count 'token stampato una sola volta'
    Assert-True ($installText -match 'Resolve-CertificatePlan') 'generazione/gestione idempotente certificato server self-signed'
    Assert-True ($installText -match 'Save-ManagedCertificatePlan') 'salvataggio certificato con ACL e pulizia CA obsoleta'
    Assert-True ($installText -match 'Certificate fingerprint \(SHA-256\)') 'impronta SHA-256 mostrata'
    Assert-True ($installText -match 'Get-InstallSummaryLines') 'riepilogo finale'
    Assert-True ($installText -match 'Invoke-PostInstallVerification') 'verifica post-installazione'
    Assert-True ($installText -match '\[switch\]\$Verify') 'parametro -Verify'
    Assert-True ($installText -match '\[switch\]\$RenewCertificate') 'parametro -RenewCertificate'
    Assert-True ($installText -match 'parametro -RotateCa e'' stato rimosso') 'parametro -RotateCa rimosso con errore chiaro'
    Assert-True ($installText -match 'parametro -ExportCaTo e'' stato rimosso') 'parametro -ExportCaTo rimosso con errore chiaro'
    Assert-True ($installText -notmatch 'New-LocalCertificateAuthority|Export-CaCertificate|ValidateCertificateAuthority') 'nessuna generazione o export CA'
    Assert-True ($installText -notmatch 'install-panel-ca\.sh|-RotateCa -PanelUser|scp "') 'nessun flusso CA/SSH'
    Assert-True ($installText -match 'Set-PawnIoAcl') 'installer applica ACL device PawnIO'
    Assert-True ($installText -notmatch 'LocalSystem') 'nessun uso di LocalSystem'
    Assert-True ($installText -notmatch 'Write-Output.*\$generatedToken.*(config|metadata|summary|json)') 'token non scritto in artefatti'

    $certificatesText = [IO.File]::ReadAllText((Join-Path $hostDir 'InstallerCertificates.ps1'))
    Assert-True ($certificatesText -notmatch 'New-LocalCertificateAuthority|ValidateCertificateAuthority|Export-CaCertificate') 'nessun codice di generazione/export CA'
    Assert-True ($certificatesText -match 'ValidateSelfSignedServerCertificate') 'validazione self-signed'
    Assert-True ($certificatesText -match 'Remove-ObsoleteCaFiles') 'pulizia file CA obsoleti'
    Assert-True ($certificatesText -match "ToString\(`"x2`"\)") 'impronta SHA-256 in hex minuscolo'
    Assert-True ($certificatesText -notmatch 'ServerRenewBeforeDays|CaRenewBeforeDays|caExpiresUtc|managedCa|caExportPath') 'nessun rinnovo automatico o metadato CA obsoleto'

    $buildText = [IO.File]::ReadAllText((Join-Path $hostDir 'build.ps1'))
    Assert-True ($buildText -match 'PublishSingleFile=true') 'pubblicazione single-file'
    Assert-True ($buildText -match 'IncludeNativeLibrariesForSelfExtract=true') 'native libraries incluse nel single-file'
    Assert-True ($buildText -match 'PublishReadyToRun=true') 'ReadyToRun'
    Assert-True ($buildText -match 'PublishTrimmed=false') 'nessun trimming'
    Assert-True ($buildText -match 'PublishAot=false') 'nessun NativeAOT'
    Assert-True ($buildText -match 'ServerGarbageCollection=false') 'Workstation GC'

    $uninstallText = [IO.File]::ReadAllText((Join-Path $hostDir 'uninstall.ps1'))
    Assert-True ($uninstallText -match 'sc\.exe delete') 'uninstaller rimuove il servizio'
    Assert-True ($uninstallText -match 'Get-NetFirewallRule -Name \$script:FirewallRuleName') 'uninstaller rimuove solo la regola propria'
    Assert-True ($uninstallText -match 'Restore-PawnIoAcl') 'uninstaller ripristina ACL device PawnIO'
    Assert-True ($uninstallText -match 'Remove-TrayStartupEntry') 'uninstaller rimuove solo la voce Run dell''indicatore tray'
    Assert-True ($uninstallText -match 'Stop-TrayIndicatorProcess') 'uninstaller chiude solo il processo tray installato'
    Assert-True ($uninstallText -match 'PFMonitor\.Tray\.exe') 'uninstaller rimuove l''eseguibile tray'
    Assert-True ($uninstallText -notmatch 'Remove-NetFirewallRule.*-All|Get-NetFirewallRule\s*\|\s*Remove') 'nessuna rimozione indiscriminata di regole'
    Assert-Equal 'NT SERVICE\HomeCanvasPcStats' $script:ServiceAccount 'service account virtuale dedicato'
    Assert-True ($script:ServiceAccount -notmatch 'LocalSystem|Administrators|SYSTEM') 'service account non amministratore'
    Assert-True ($installText -match 'Get-TrayStartupCommand') 'installer registra l''avvio automatico del tray'
    Assert-True ($installText -match 'Set-TrayStartupEntry') 'installer scrive la voce Run del tray'
    Assert-True ($installText -notmatch 'Set-RestrictedAcl[^\n]*tray|Set-RestrictedAcl[^\n]*PFMonitor\.Tray') 'l''eseguibile tray non riceve l''ACL ristretta del servizio'
    Assert-True ($installText -match 'Remove-TrayStartupEntry') 'installer rimuove la voce Run se il tray non e nel sorgente'
    Assert-True ($installText -match 'Stop-TrayIndicatorProcess') 'installer aggiorna il tray solo dopo aver chiuso il processo installato'
}

Run-Test 'Parametri rimossi RotateCa ed ExportCaTo restituiscono errore chiaro' {
    $installPath = Join-Path $hostDir 'install.ps1'
    $cases = @(
        @{ Name = '-RotateCa'; Extra = @('-RotateCa') },
        @{ Name = '-ExportCaTo'; Extra = @('-ExportCaTo', 'C:\Temp\pfmonitor-ca-export.crt') }
    )
    foreach ($case in $cases) {
        $previous = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            $output = (& powershell -NoProfile -ExecutionPolicy Bypass -File $installPath -PanelIp '192.168.1.221' -ListenAddress '192.168.1.213' @($case.Extra) 2>&1 | Out-String)
        }
        finally {
            $ErrorActionPreference = $previous
        }
        Assert-True ($LASTEXITCODE -ne 0) ("{0} deve fallire" -f $case.Name)
        Assert-True ($output -match 'rimosso') ("{0} errore chiaro: {1}" -f $case.Name, $output)
    }
}

Run-Test 'New-RestrictedAcl esclude il servizio quando richiesto' {
    $acl = New-RestrictedAcl -ServiceSid $serviceSid -ExcludeService
    $rules = @($acl.GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier]))
    Assert-Equal 2 $rules.Count 'due ACE esplicite'
    $map = @{}
    foreach ($rule in $rules) {
        Assert-Equal ([System.Security.AccessControl.AccessControlType]::Allow) $rule.AccessControlType 'tipo Allow'
        $map[$rule.IdentityReference.Value] = $rule
    }
    Assert-True $map.ContainsKey('S-1-5-18') 'SYSTEM presente'
    Assert-True $map.ContainsKey('S-1-5-32-544') 'Administrators presente'
    Assert-True (-not $map.ContainsKey($serviceSid)) 'service SID assente'
    Assert-True (-not $map.ContainsKey('S-1-5-32-545')) 'Users assente'
    Assert-True (-not $map.ContainsKey('S-1-1-0')) 'Everyone assente'
    $rejected = $false
    try { [void](New-RestrictedAcl -ServiceSid $serviceSid -Directory -AllowServiceWrite -ExcludeService) } catch { $rejected = $true }
    Assert-True $rejected 'AllowServiceWrite+ExcludeService rifiutato'
}

Run-Test 'ACL PawnIO SDDL minimale e security descriptor binario' {
    $sddl = New-PawnIoAclSddl -ServiceSid $serviceSid
    Assert-Equal ("D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;{0})" -f $serviceSid) $sddl 'SDDL con solo SY, BA e service SID'
    Assert-True ($sddl -notmatch 'S-1-5-32-545|S-1-1-0|S-1-5-11|S-1-5-4') 'nessun SID vietato nello SDDL'
    $bytes = ConvertFrom-SddlToSecurityDescriptorBytes -Sddl $sddl
    Assert-True ($bytes.Length -gt 72) 'security descriptor binario generato'
    $check = Test-PawnIoAclSecurityDescriptor -Bytes $bytes -ServiceSid $serviceSid
    Assert-True $check.Ok 'security descriptor conforme'
    Assert-Equal $sddl $check.Sddl 'SDDL roundtrip'
    $defaultBytes = ConvertFrom-SddlToSecurityDescriptorBytes -Sddl $script:PawnIoDefaultSddl
    Assert-Equal 72 $defaultBytes.Length 'default 72 byte come device PawnIO predefinito'
    $defaultCheck = Test-PawnIoAclSecurityDescriptor -Bytes $defaultBytes -ServiceSid $serviceSid
    Assert-True (-not $defaultCheck.Ok) 'ACL predefinita senza service SID rifiutata'
    foreach ($forbidden in @('S-1-5-32-545', 'S-1-1-0', 'S-1-5-11', 'S-1-5-4')) {
        $badSddl = "D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;$forbidden)"
        $badBytes = ConvertFrom-SddlToSecurityDescriptorBytes -Sddl $badSddl
        $bad = Test-PawnIoAclSecurityDescriptor -Bytes $badBytes -ServiceSid $serviceSid
        Assert-True (-not $bad.Ok) "SID vietato rifiutato: $forbidden"
        Assert-True (($bad.Problems -join ' ') -match 'vietato') "motivo SID vietato: $forbidden"
    }
    $malformed = Test-PawnIoAclSecurityDescriptor -Bytes ([byte[]](1, 2, 3)) -ServiceSid $serviceSid
    Assert-True (-not $malformed.Ok) 'security descriptor malformato rifiutato'
    $invalidSid = $false
    try { [void](New-PawnIoAclSddl -ServiceSid 'S-1-5-32-545') } catch { $invalidSid = $true }
    Assert-True $invalidSid 'SID servizio non valido rifiutato'
    $invalidEmpty = $false
    try { [void](New-PawnIoAclSddl -ServiceSid '') } catch { $invalidEmpty = $true }
    Assert-True $invalidEmpty 'SID servizio vuoto rifiutato'
}

Run-Test 'ACL PawnIO applica idempotente e ripristina su chiave temporanea' {
    $testRoot = 'HKCU:\Software\PFMonitorTest-' + [guid]::NewGuid().ToString('N')
    $testPath = Join-Path $testRoot 'device'
    New-Item -Path $testPath -Force | Out-Null
    try {
        $defaultBytes = ConvertFrom-SddlToSecurityDescriptorBytes -Sddl $script:PawnIoDefaultSddl
        Set-ItemProperty -LiteralPath $testPath -Name 'Security' -Type Binary -Value $defaultBytes
        $first = Set-PawnIoAcl -ServiceSid $serviceSid -RegistryPath $testPath
        Assert-Equal 'applied' $first.Status 'prima applicazione'
        Assert-True $first.Changed 'modifica registrata'
        $stored = (Get-Item -LiteralPath $testPath).GetValue('Security')
        $storedCheck = Test-PawnIoAclSecurityDescriptor -Bytes $stored -ServiceSid $serviceSid
        Assert-True $storedCheck.Ok 'ACL applicata al registro'
        $second = Set-PawnIoAcl -ServiceSid $serviceSid -RegistryPath $testPath
        Assert-Equal 'unchanged' $second.Status 'seconda applicazione idempotente'
        Assert-True (-not $second.Changed) 'nessuna seconda scrittura'
        $checkOk = Get-PawnIoAclCheck -ServiceSid $serviceSid -RegistryPath $testPath
        Assert-Equal 'ok' $checkOk.Status 'verifica ACL ok'
        $restored = Restore-PawnIoAcl -RegistryPath $testPath
        Assert-Equal 'restored' $restored.Status 'ripristino default'
        $restoredBytes = (Get-Item -LiteralPath $testPath).GetValue('Security')
        Assert-Equal ([BitConverter]::ToString($defaultBytes)) ([BitConverter]::ToString($restoredBytes)) 'byte default ripristinati'
        $again = Restore-PawnIoAcl -RegistryPath $testPath
        Assert-Equal 'unchanged' $again.Status 'ripristino idempotente'
        $checkDefault = Get-PawnIoAclCheck -ServiceSid $serviceSid -RegistryPath $testPath
        Assert-Equal 'failed' $checkDefault.Status 'ACL predefinita non conforme al service account'
        $missingPath = Join-Path $testRoot 'assente'
        Assert-Equal 'device-missing' (Set-PawnIoAcl -ServiceSid $serviceSid -RegistryPath $missingPath).Status 'device assente'
        Assert-Equal 'device-missing' (Restore-PawnIoAcl -RegistryPath $missingPath).Status 'ripristino senza device'
        $checkMissing = Get-PawnIoAclCheck -ServiceSid $serviceSid -RegistryPath $missingPath
        Assert-Equal 'warning' $checkMissing.Status 'device assente in verifica'
    }
    finally {
        Remove-Item -LiteralPath $testRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Run-Test 'Generazione certificato server self-signed, SAN, chiave e impronta' {
    Initialize-InstallerCertificateHelper
    $server = New-ServerCertificate -ListenAddress '192.168.1.213' -ValidityDays 397
    Assert-True ($server.CertificatePem -match '^-----BEGIN CERTIFICATE-----') 'certificato PEM pubblico'
    Assert-True ($server.PrivateKeyPem -match '^-----BEGIN PRIVATE KEY-----') 'chiave PKCS8'
    Assert-True ($server.CertificatePem -notmatch 'PRIVATE KEY') 'certificato senza chiave privata'
    Assert-True ($server.Sha256 -match '^[0-9a-f]{64}$') 'impronta SHA-256 hex minuscolo'
    Assert-Equal $server.Sha256 ([HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateSha256($server.CertificatePem)) 'impronta coerente con il DER'

    Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate($server.CertificatePem, $server.PrivateKeyPem, '192.168.1.213', [DateTimeOffset]::UtcNow)) 'server valido con SAN IP'
    Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateSelfSignedServerCertificate($server.CertificatePem, $server.PrivateKeyPem, '192.168.1.213', [DateTimeOffset]::UtcNow)) 'certificato self-signed valido'
    Assert-True (-not [string]::IsNullOrEmpty([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate($server.CertificatePem, $server.PrivateKeyPem, '192.168.1.222', [DateTimeOffset]::UtcNow))) 'SAN IP diverso rifiutato'
    $another = New-ServerCertificate -ListenAddress '192.168.1.213'
    Assert-True (-not [string]::IsNullOrEmpty([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate($server.CertificatePem, $another.PrivateKeyPem, '192.168.1.213', [DateTimeOffset]::UtcNow))) 'chiave non corrispondente rifiutata'
    Assert-True ($another.Sha256 -ne $server.Sha256) 'nuovo certificato cambia impronta'

    $caSigned = New-TestCaSignedServerCertificate -ListenAddress '192.168.1.213'
    $caValidation = [HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate($caSigned.CaCertificatePem, $caSigned.CaPrivateKeyPem, '192.168.1.213', [DateTimeOffset]::UtcNow)
    Assert-True (-not [string]::IsNullOrEmpty($caValidation)) 'certificato CA rifiutato come server'
    Assert-True ($caValidation -match 'CA') 'motivo rifiuto CA'
    Assert-True (-not [string]::IsNullOrEmpty([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateSelfSignedServerCertificate($caSigned.ServerCertificatePem, $caSigned.ServerPrivateKeyPem, '192.168.1.213', [DateTimeOffset]::UtcNow))) 'server firmato da CA non e self-signed'
}

Run-Test 'Piano certificati conservazione, nessun rinnovo automatico, rinnovo esplicito, cambio IP e pulizia CA' {
    Initialize-InstallerCertificateHelper
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-plan-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $now = [DateTimeOffset]::Parse('2026-12-19T12:00:00Z')
        [IO.File]::WriteAllText((Join-Path $directory 'ca.crt'), 'legacy ca')
        [IO.File]::WriteAllText((Join-Path $directory 'ca.key'), 'legacy ca key')
        $plan1 = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $now -ServerValidityDays 397
        Assert-Equal 'created' $plan1.Action 'primo piano created'
        $removed = @(Save-ManagedCertificatePlan -Plan $plan1 -DataDirectory $directory -ServiceSid $null)
        Assert-True ($removed -contains 'ca.crt' -and $removed -contains 'ca.key') 'file CA obsoleti rimossi'
        $serverPath = Join-Path $directory 'server.crt'
        $serverKeyPath = Join-Path $directory 'server.key'
        Assert-True (-not [IO.File]::Exists((Join-Path $directory 'ca.crt'))) 'ca.crt assente'
        Assert-True (-not [IO.File]::Exists((Join-Path $directory 'ca.key'))) 'ca.key assente'
        Assert-True ([IO.File]::Exists($serverPath) -and [IO.File]::Exists($serverKeyPath)) 'solo server.crt e server.key presenti'
        $serverBytes1 = [IO.File]::ReadAllBytes($serverPath)
        $serverKeyBytes1 = [IO.File]::ReadAllBytes($serverKeyPath)
        $sha1 = $plan1.ServerSha256

        $keep = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $now
        Assert-Equal 'kept' $keep.Action 'secondo piano kept'
        Assert-True (-not $keep.WriteServerCertificate -and -not $keep.WriteServerPrivateKey) 'nessuna riscrittura'
        Assert-Equal $sha1 $keep.ServerSha256 'impronta invariata'
        [void](Save-ManagedCertificatePlan -Plan $keep -DataDirectory $directory -ServiceSid $null)
        Assert-True ([Convert]::ToBase64String($serverBytes1) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($serverPath))) 'server.crt invariato byte per byte'
        Assert-True ([Convert]::ToBase64String($serverKeyBytes1) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($serverKeyPath))) 'server.key invariato byte per byte'
        Assert-Equal 2 @([IO.Directory]::GetFiles($directory)).Count 'nessun file duplicato o CA'

        $nearExpiry = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $plan1.ServerNotAfter.AddMinutes(-1)
        Assert-Equal 'kept' $nearExpiry.Action 'certificato vicino alla scadenza conservato senza rinnovo automatico'
        Assert-True (-not $nearExpiry.WriteServerCertificate) 'nessuna scrittura vicino alla scadenza'

        $renew = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $now -RenewCertificate
        Assert-Equal 'renewed-server' $renew.Action 'rinnovo esplicito'
        Assert-True ($renew.WriteServerCertificate -and $renew.WriteServerPrivateKey) 'server riscritto'
        Assert-True ($renew.ServerSha256 -ne $sha1) 'nuova impronta dopo rinnovo'
        [void](Save-ManagedCertificatePlan -Plan $renew -DataDirectory $directory -ServiceSid $null)
        Assert-True ([IO.File]::ReadAllText($serverPath) -ne [Text.Encoding]::UTF8.GetString($serverBytes1)) 'server.crt cambiato dopo rinnovo'
        Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate([IO.File]::ReadAllText($serverPath), [IO.File]::ReadAllText($serverKeyPath), '192.168.1.213', $now)) 'nuovo server valido'
        $shaAfterRenew = $renew.ServerSha256

        $changedIp = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.214' -Now $now
        Assert-Equal 'renewed-server' $changedIp.Action 'cambio IP PC rigenera certificato'
        Assert-True ($changedIp.ServerSha256 -ne $shaAfterRenew) 'impronta cambiata con IP'
        [void](Save-ManagedCertificatePlan -Plan $changedIp -DataDirectory $directory -ServiceSid $null)
        Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate([IO.File]::ReadAllText($serverPath), [IO.File]::ReadAllText($serverKeyPath), '192.168.1.214', $now)) 'nuovo SAN IP valido'
        Assert-True (-not [string]::IsNullOrEmpty([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate([IO.File]::ReadAllText($serverPath), [IO.File]::ReadAllText($serverKeyPath), '192.168.1.213', $now))) 'vecchio SAN IP non piu valido'

        $expiredPlan = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.214' -Now $changedIp.ServerNotAfter.AddMinutes(1)
        Assert-Equal 'renewed-server' $expiredPlan.Action 'certificato scaduto rigenerato'
        Assert-True ($expiredPlan.ServerSha256 -ne $changedIp.ServerSha256) 'impronta cambiata dopo scadenza'

        $nowText = [IO.File]::ReadAllText($serverPath)
        [IO.File]::WriteAllText($serverPath, 'corrotto')
        $repair = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.214' -Now $now
        Assert-Equal 'renewed-server' $repair.Action 'certificato corrotto rigenerato'
        [void](Save-ManagedCertificatePlan -Plan $repair -DataDirectory $directory -ServiceSid $null)
        Assert-True ([IO.File]::ReadAllText($serverPath) -ne 'corrotto') 'server ripristinato'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Migrazione da certificato CA-signed esistente: conservato e pinnato, file CA rimossi' {
    Initialize-InstallerCertificateHelper
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-migrate-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $legacy = New-TestCaSignedServerCertificate -ListenAddress '192.168.1.213'
        $serverPath = Join-Path $directory 'server.crt'
        $serverKeyPath = Join-Path $directory 'server.key'
        [IO.File]::WriteAllText($serverPath, $legacy.ServerCertificatePem)
        [IO.File]::WriteAllText($serverKeyPath, $legacy.ServerPrivateKeyPem)
        [IO.File]::WriteAllText((Join-Path $directory 'ca.crt'), $legacy.CaCertificatePem)
        [IO.File]::WriteAllText((Join-Path $directory 'ca.key'), $legacy.CaPrivateKeyPem)
        $bytesBefore = [IO.File]::ReadAllBytes($serverPath)
        $fingerprintBefore = [HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateSha256($legacy.ServerCertificatePem)

        $plan = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213'
        Assert-Equal 'kept' $plan.Action 'certificato CA-signed valido conservato'
        Assert-Equal $fingerprintBefore $plan.ServerSha256 'impronta del certificato esistente'
        Assert-True ($plan.ServerSha256 -match '^[0-9a-f]{64}$') 'impronta minuscola'
        $removed = @(Save-ManagedCertificatePlan -Plan $plan -DataDirectory $directory -ServiceSid $null)
        Assert-True ($removed -contains 'ca.crt' -and $removed -contains 'ca.key') 'file CA rimossi in migrazione'
        Assert-True ([Convert]::ToBase64String($bytesBefore) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($serverPath))) 'certificato CA-signed conservato byte per byte'
        Assert-True (-not [IO.File]::Exists((Join-Path $directory 'ca.crt'))) 'nessun ca.crt residuo'
        Assert-True (-not [IO.File]::Exists((Join-Path $directory 'ca.key'))) 'nessun ca.key residuo'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Metadati installazione self-signed stabili e senza campi o segreti CA' {
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-metadata-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $now = [DateTimeOffset]::Parse('2026-12-19T12:00:00.1234567Z')
        $planCreated = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $now
        $metaCreated = New-InstallMetadataJson -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'semos' -CertificatePlan $planCreated
        [void](Save-ManagedCertificatePlan -Plan $planCreated -DataDirectory $directory -ServiceSid $null)
        $planKept = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $now
        Assert-Equal 'kept' $planKept.Action 'secondo piano kept'
        $metaKept = New-InstallMetadataJson -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'semos' -CertificatePlan $planKept
        Assert-Equal $metaCreated $metaKept 'metadati identici byte per byte tra creazione e reinstallazione'
        $parsed = $metaCreated | ConvertFrom-Json
        Assert-Equal $planCreated.ServerSha256 $parsed.certificateFingerprint 'impronta nei metadati'
        Assert-True ($parsed.certificateFingerprint -match '^[0-9a-f]{64}$') 'impronta metadati minuscola'
        Assert-True ($metaCreated -match '"serverExpiresUtc":"2028-01-20T12:00:00Z"') 'scadenza server normalizzata al secondo'
        Assert-True ($metaCreated -notmatch 'managedCa|caExportPath|caExpiresUtc') 'nessun campo CA obsoleto'
        Assert-True ($metaCreated -notmatch 'PRIVATE KEY|token"') 'metadati senza segreti'
        $external = New-InstallMetadataJson -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'pi' -ExternalCertificate -CertificateFingerprint ('ABCDEF' * 10 + 'ABCD') -ServerExpiresUtc '2028-01-20T12:00:00Z'
        $externalParsed = $external | ConvertFrom-Json
        Assert-True $externalParsed.externalCertificate 'flag certificato esterno'
        Assert-True ($externalParsed.certificateFingerprint -match '^[0-9a-f]{64}$') 'impronta esterna normalizzata minuscola'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Riepilogo finale impronta SHA-256, nessun flusso CA/SSH e nessun token' {
    $fingerprint = '0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef'
    $lines = Get-InstallSummaryLines `
        -ListenAddress '192.168.1.213' `
        -Port 8765 `
        -PanelIp '192.168.1.221' `
        -PanelUser 'pi' `
        -CertificateFingerprint $fingerprint `
        -InstallScriptPath 'C:\PFMonitor\host\install.ps1' `
        -ServerExpires '2026-12-31 00:00 UTC' `
        -CertificateChanged `
        -TokenGenerated
    $text = $lines -join "`n"
    Assert-True ($text -match 'https://192\.168\.1\.213:8765/v1/stats') 'URL widget HTTPS'
    Assert-True ($text -match ("Certificate fingerprint \(SHA-256\): " + $fingerprint)) 'impronta SHA-256 nel riepilogo'
    Assert-True ($text -match "Copiare l'impronta nell'opzione Certificate fingerprint \(SHA-256\) del tile HomeCanvas") 'istruzione tile'
    Assert-True ($text -match 'impronta SHA-256 e'' cambiata') 'avviso nuova impronta dopo rigenerazione'
    Assert-True ($text -match 'prenotazione DHCP') 'nota IP stabile DHCP'
    Assert-True ($text -match 'Se l''IP del pannello cambia') 'nota aggiornamento regola'
    Assert-True ($text -match '-RenewCertificate') 'comando rinnovo esplicito'
    Assert-True ($text -match '-Verify') 'comando verifica'
    Assert-True ($text -match 'Scadenza certificato server: 2026-12-31 00:00 UTC') 'scadenza server'
    Assert-True ($text -match 'Il token generato e'' stato mostrato una sola volta') 'nota token senza valore'
    Assert-True ($text -notmatch 'scp |ssh |install-panel-ca\.sh|-RotateCa|-ExportCaTo|ca\.crt|CA locale') 'nessun flusso CA/SSH nel riepilogo'
    Assert-True ($text -notmatch 'PRIVATE KEY|BEGIN CERTIFICATE') 'nessun materiale segreto o certificato nel riepilogo'
    Assert-True ($text -notmatch 'Token: [A-Za-z0-9_-]{20,}') 'nessun token nel riepilogo'

    $keptLines = Get-InstallSummaryLines -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'semos' -CertificateFingerprint $fingerprint -InstallScriptPath 'C:\PFMonitor\host\install.ps1' -ServerExpires '2026-12-31 00:00 UTC'
    $keptText = $keptLines -join "`n"
    Assert-True ($keptText -match 'self-signed') 'nota certificato self-signed'
    Assert-True ($keptText -notmatch 'impronta SHA-256 e'' cambiata') 'nessun avviso nuova impronta se conservato'
    Assert-True ($keptText -notmatch 'Token:') 'nessuna nota token se non generato'

    $externalLines = Get-InstallSummaryLines -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -CertificateFingerprint $fingerprint -InstallScriptPath 'C:\PFMonitor\host\install.ps1' -ExternalCertificate
    $externalText = $externalLines -join "`n"
    Assert-True ($externalText -match 'esterno fornito') 'nota certificato esterno'
    Assert-True ($externalText -notmatch '-RenewCertificate') 'nessun rinnovo automatico per certificato esterno'
}

Run-Test 'Token e configurazione senza segreti in file o riepilogo' {
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-token-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $material = New-TokenMaterial
        $tokenPath = Join-Path $directory 'token.json'
        Write-Utf8FileAtomic -Path $tokenPath -Content $material.Json
        $configPath = Join-Path $directory 'config.json'
        $config = '{"listenAddress":"192.168.1.213","port":8765,"tokenRequired":true}'
        Write-Utf8FileAtomic -Path $configPath -Content $config
        $metadataPath = Join-Path $directory 'install.json'
        $fingerprint = 'abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789'
        $metadata = [ordered]@{ listenAddress = '192.168.1.213'; port = 8765; panelIp = '192.168.1.221'; panelUser = 'pi'; certificateFingerprint = $fingerprint; serverExpiresUtc = '2028-01-20T13:49:00Z'; externalCertificate = $false } | ConvertTo-Json -Compress
        Write-Utf8FileAtomic -Path $metadataPath -Content $metadata
        $summary = (Get-InstallSummaryLines -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'pi' -CertificateFingerprint $fingerprint -InstallScriptPath 'C:\PFMonitor\host\install.ps1' -ServerExpires '2028-01-20 13:49 UTC' -TokenGenerated) -join "`n"

        foreach ($path in @($tokenPath, $configPath, $metadataPath)) {
            $content = [IO.File]::ReadAllText($path)
            Assert-True ($content -notmatch [regex]::Escape($material.Token)) ("token assente da {0}" -f [IO.Path]::GetFileName($path))
        }
        Assert-True ($summary -notmatch [regex]::Escape($material.Token)) 'token assente dal riepilogo'

        $installText = [IO.File]::ReadAllText((Join-Path $hostDir 'install.ps1'))
        Assert-True ($installText -notmatch 'ConvertTo-Json.*generatedToken') 'token non incluso nel metadata JSON'
        Assert-True ($installText -notmatch 'Write-Utf8FileAtomic[^\n]*generatedToken|Write-RestrictedUtf8FileAtomic[^\n]*generatedToken') 'token non scritto su file'
        $summaryFunction = [IO.File]::ReadAllText((Join-Path $hostDir 'InstallerCertificates.ps1'))
        $summaryStart = $summaryFunction.IndexOf('function Get-InstallSummaryLines')
        $summaryEnd = $summaryFunction.IndexOf('function ', $summaryStart + 10)
        if ($summaryEnd -lt 0) { $summaryEnd = $summaryFunction.Length }
        $summaryBlock = $summaryFunction.Substring($summaryStart, $summaryEnd - $summaryStart)
        Assert-True ($summaryBlock -notmatch '\$Token\b') 'la funzione riepilogo non accetta token'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Verifica post-installazione impronta, assenza file CA e messaggi azionabili' {
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-verify-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $plan = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213'
        [void](Save-ManagedCertificatePlan -Plan $plan -DataDirectory $directory -ServiceSid $null)
        Write-Utf8FileAtomic -Path (Join-Path $directory 'config.json') -Content '{"listenAddress":"192.168.1.213","port":8765,"tokenRequired":false}'
        $metadata = New-InstallMetadataJson -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'pi' -CertificatePlan $plan
        Write-Utf8FileAtomic -Path (Join-Path $directory 'install.json') -Content $metadata

        $config = Get-InstalledHostConfiguration -DataDirectory $directory
        Assert-Equal '192.168.1.213' $config.ListenAddress 'config letta'
        Assert-Equal 8765 $config.Port 'porta letta'
        Assert-True (-not $config.TokenRequired) 'tokenRequired letto'
        $healthBody = Test-HealthResponseBody -Body '{"status":"ok","version":"0.1.0"}'
        Assert-True $healthBody.Ok 'corpo health valido'
        Assert-Equal '0.1.0' $healthBody.Version 'versione health'
        Assert-True (-not (Test-HealthResponseBody -Body '{"status":"bad","version":"0.1.0"}').Ok) 'status health non ok rifiutato'
        Assert-True (-not (Test-HealthResponseBody -Body 'not-json').Ok) 'json health non valido rifiutato'

        $missing = $false
        try { [void](Get-InstalledHostConfiguration -DataDirectory (Join-Path $directory 'assente')) } catch { $missing = ($_.Exception.Message -match 'install\.ps1') }
        Assert-True $missing 'config mancante con messaggio azionabile'

        $script:verifyTestMode = 'ok'
        function Get-HostServiceCheck { param([string]$ExecutablePath) return [pscustomobject]@{ Ok = $true; Problems = @(); Description = 'servizio finto OK' } }
        function Get-FirewallRuleCheck {
            param([string]$RuleName, [int]$Port, [string]$ProgramPath, [string]$ListenAddress, [string]$PanelIp)
            if ($script:verifyTestMode -eq 'wrong-ip') {
                return [pscustomobject]@{ Ok = $false; Problems = @(("IP del pannello atteso 192.168.1.221, trovato 192.168.1.222. Rieseguire install.ps1 -PanelIp 192.168.1.221.")); Description = '' }
            }
            return [pscustomobject]@{ Ok = $true; Problems = @(); Description = 'firewall finto OK' }
        }
        function Invoke-HostHealthRequest {
            param([string]$ListenAddress, [int]$Port, [string]$ExpectedServerCertificatePath, [AllowNull()][string]$Token, [bool]$TokenRequired, [int]$TimeoutMilliseconds = 5000)
            if ($script:verifyTestMode -eq 'health-fail') {
                return [pscustomobject]@{ Ok = $false; Reason = 'Token rifiutato (401) da /v1/health: aggiornare il token nel widget.'; Summary = '' }
            }
            return [pscustomobject]@{ Ok = $true; Reason = ''; Summary = 'GET /v1/health con verifica TLS e pinning del certificato: HTTP 200.' }
        }
        function Get-PawnIoAclCheck {
            if ($script:verifyTestMode -eq 'pawnio-warning') {
                return [pscustomobject]@{ Status = 'warning'; Present = $false; Problems = @(); Description = 'device PawnIO finto assente' }
            }
            if ($script:verifyTestMode -eq 'pawnio-fail') {
                return [pscustomobject]@{ Status = 'failed'; Present = $true; Problems = @('ACL PawnIO non conforme: eseguire install.ps1.'); Description = '' }
            }
            return [pscustomobject]@{ Status = 'ok'; Present = $true; Problems = @(); Description = 'ACL PawnIO finta OK' }
        }

        $output = @(Invoke-PostInstallVerification -DataDirectory $directory -InstallDirectory (Join-Path $directory 'ProgramFiles') -PanelIp '192.168.1.221' -Token 'token-finto-non-stampare-123' -QuietSuccess:$false)
        $outputText = $output -join "`n"
        Assert-True ($outputText -match 'Verifica post-installazione completata: OK') 'esito verifica positivo'
        Assert-True ($outputText -match ("Certificate fingerprint \(SHA-256\): " + $plan.ServerSha256)) 'impronta SHA-256 in verifica'
        Assert-True ($outputText -match 'pinning del certificato') 'verifica TLS con pinning'
        Assert-True ($outputText -notmatch 'CA pubblica|ca\.crt') 'nessun riferimento CA nella verifica'
        Assert-True ($outputText -match '\[OK\] ACL PawnIO finta OK') 'verifica ACL PawnIO positiva'
        Assert-True ($outputText -notmatch 'token-finto-non-stampare-123') 'token assente dall''output di verifica'

        Write-Utf8FileAtomic -Path (Join-Path $directory 'ca.crt') -Content 'legacy ca'
        Write-Utf8FileAtomic -Path (Join-Path $directory 'ca.key') -Content 'legacy ca key'
        $caResidue = $false
        try { [void](Invoke-PostInstallVerification -DataDirectory $directory -InstallDirectory (Join-Path $directory 'ProgramFiles') -PanelIp '192.168.1.221' -QuietSuccess) } catch { $caResidue = ($_.Exception.Message -match 'File CA obsoleti presenti') }
        Assert-True $caResidue 'file CA residui segnalati dalla verifica'
        [IO.File]::Delete((Join-Path $directory 'ca.crt'))
        [IO.File]::Delete((Join-Path $directory 'ca.key'))

        $script:verifyTestMode = 'wrong-ip'
        $ipFailure = $false
        try { [void](Invoke-PostInstallVerification -DataDirectory $directory -InstallDirectory (Join-Path $directory 'ProgramFiles') -PanelIp '192.168.1.222' -QuietSuccess) } catch { $ipFailure = ($_.Exception.Message -match 'IP del pannello atteso') }
        Assert-True $ipFailure 'IP pannello errato fallisce con messaggio azionabile'

        $script:verifyTestMode = 'health-fail'
        $healthFailure = $false
        try { [void](Invoke-PostInstallVerification -DataDirectory $directory -InstallDirectory (Join-Path $directory 'ProgramFiles') -PanelIp '192.168.1.221' -QuietSuccess) } catch { $healthFailure = ($_.Exception.Message -match 'Token rifiutato \(401\)') }
        Assert-True $healthFailure 'errore token/health fallisce con messaggio azionabile'

        $script:verifyTestMode = 'pawnio-warning'
        $warnOutput = @(Invoke-PostInstallVerification -DataDirectory $directory -InstallDirectory (Join-Path $directory 'ProgramFiles') -PanelIp '192.168.1.221' -QuietSuccess:$false) -join "`n"
        Assert-True ($warnOutput -match '\[WARN\] device PawnIO finto assente') 'device PawnIO assente avvisa senza bloccare'
        Assert-True ($warnOutput -match 'Verifica post-installazione completata: OK') 'warning PawnIO non rende fallita la verifica'

        $script:verifyTestMode = 'pawnio-fail'
        $pawnIoFailure = $false
        try { [void](Invoke-PostInstallVerification -DataDirectory $directory -InstallDirectory (Join-Path $directory 'ProgramFiles') -PanelIp '192.168.1.221' -QuietSuccess) } catch { $pawnIoFailure = ($_.Exception.Message -match 'ACL PawnIO non conforme') }
        Assert-True $pawnIoFailure 'ACL PawnIO errata fallisce con messaggio azionabile'
        $script:verifyTestMode = 'ok'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Callback TLS pinned rifiuta certificato o impronta sbagliati' {
    Initialize-InstallerCertificateHelper
    $serverA = New-ServerCertificate -ListenAddress '192.168.1.213'
    $serverB = New-ServerCertificate -ListenAddress '192.168.1.213'
    $certA = [HomeCanvasPcStats.Installer.CertificateHelper]::LoadCertificateFromPem($serverA.CertificatePem)
    try {
        $ok = Test-PinnedServerCertificate -RemoteCertificate $certA -ExpectedServerSha256 $serverA.Sha256 -ListenAddress '192.168.1.213' -ExpectedPort 8765
        Assert-True $ok.Ok 'certificato corretto accettato con pin'
        $wrongPin = Test-PinnedServerCertificate -RemoteCertificate $certA -ExpectedServerSha256 $serverB.Sha256 -ListenAddress '192.168.1.213' -ExpectedPort 8765
        Assert-True (-not $wrongPin.Ok) 'impronta sbagliata rifiutata'
        Assert-True ($wrongPin.Reason -match 'impronta SHA-256') 'motivo pin mismatch'
        $wrongSan = Test-PinnedServerCertificate -RemoteCertificate $certA -ExpectedServerSha256 $serverA.Sha256 -ListenAddress '192.168.1.214' -ExpectedPort 8765
        Assert-True (-not $wrongSan.Ok) 'SAN sbagliato rifiutato'
        Assert-True ($wrongSan.Reason -match 'SAN') 'motivo SAN'
        $nullCert = Test-PinnedServerCertificate -RemoteCertificate $null -ExpectedServerSha256 $serverA.Sha256 -ListenAddress '192.168.1.213' -ExpectedPort 8765
        Assert-True (-not $nullCert.Ok) 'nessun certificato rifiutato'
        $wrongPort = Test-PinnedServerCertificate -RemoteCertificate $certA -ExpectedServerSha256 $serverA.Sha256 -ListenAddress '192.168.1.213' -ExpectedPort 0
        Assert-True (-not $wrongPort.Ok) 'porta non valida rifiutata'
    }
    finally {
        $certA.Dispose()
    }
}

Run-Test 'Wizard statico: build self-contained, UAC, impronta, nessun flusso CA/OpenSSH o token su file' {
    $root = Split-Path -Parent $hostDir
    $buildWizardPath = Join-Path $hostDir 'build-wizard.ps1'
    $buildWizard = [IO.File]::ReadAllText($buildWizardPath, [Text.Encoding]::UTF8)
    Assert-True ($buildWizard -match 'PFMonitor\.Setup\.csproj') 'pubblica il progetto wizard'
    Assert-True ($buildWizard -match 'PublishSingleFile=true') 'wizard single-file'
    Assert-True ($buildWizard -match 'PublishReadyToRun=true') 'wizard ReadyToRun'
    Assert-True ($buildWizard -match 'PublishTrimmed=false') 'wizard senza trimming'
    Assert-True ($buildWizard -match 'PublishAot=false') 'wizard senza NativeAOT'
    Assert-True ($buildWizard -match 'Get-FileHash -Algorithm SHA256') 'stampa SHA-256 del wizard'

    $wizardProject = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup\PFMonitor.Setup.csproj'), [Text.Encoding]::UTF8)
    Assert-True ($wizardProject -match 'PFMonitor\.Setup\.Core') 'riferimento al core testabile del wizard'
    Assert-True ($wizardProject -match 'ApplicationManifest') 'manifest applicazione'
    $manifest = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup\app.manifest'), [Text.Encoding]::UTF8)
    Assert-True ($manifest -match 'requireAdministrator') 'elevazione UAC richiesta'

    $wizardProgram = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup\Program.cs'), [Text.Encoding]::UTF8)
    Assert-True ($wizardProgram -match '--maintenance') 'wizard accetta --maintenance per il tray'
    Assert-True ($wizardProgram -match 'new WizardForm\(packageRoot, startOnMaintenance\)') 'wizard apre direttamente Manutenzione'

    $buildTray = [IO.File]::ReadAllText((Join-Path $hostDir 'build-tray.ps1'), [Text.Encoding]::UTF8)
    Assert-True ($buildTray -match 'PFMonitor\.Tray\.csproj') 'pubblica il progetto indicatore tray'
    Assert-True ($buildTray -match 'PublishSingleFile=true') 'tray single-file'
    Assert-True ($buildTray -match 'PublishReadyToRun=true') 'tray ReadyToRun'
    Assert-True ($buildTray -match 'PublishTrimmed=false') 'tray senza trimming'
    Assert-True ($buildTray -match 'PublishAot=false') 'tray senza NativeAOT'
    Assert-True ($buildTray -match 'Get-FileHash -Algorithm SHA256') 'stampa SHA-256 del tray'

    $trayProject = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Tray\PFMonitor.Tray.csproj'), [Text.Encoding]::UTF8)
    Assert-True ($trayProject -match 'PFMonitor\.Tray\.Core') 'riferimento al core testabile del tray'
    Assert-True ($trayProject -match 'ApplicationManifest') 'manifest applicazione tray'
    $trayManifest = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Tray\app.manifest'), [Text.Encoding]::UTF8)
    Assert-True ($trayManifest -match 'level="asInvoker"') 'tray senza elevazione UAC'
    Assert-True ($trayManifest -notmatch 'requireAdministrator') 'tray non richiede amministratore'
    $traySources = @()
    foreach ($trayFolder in @('PFMonitor.Tray', 'PFMonitor.Tray.Core')) {
        foreach ($sourceFile in @(Get-ChildItem -LiteralPath (Join-Path $hostDir $trayFolder) -File | Where-Object { $_.Extension -in '.cs', '.manifest' })) {
            $traySources += [IO.File]::ReadAllText($sourceFile.FullName, [Text.Encoding]::UTF8)
        }
    }
    $trayText = $traySources -join "`n"
    Assert-True ($trayText -notmatch 'HttpClient|WebClient|WebRequest|Socket|TcpClient|Dns\.') 'tray senza rete'
    Assert-True ($trayText -notmatch 'token\.json|server\.key|server\.crt|install\.json|config\.json|ProgramData') 'tray senza accesso a token, chiavi o dati sensibili'
    Assert-True ($trayText -notmatch 'Start-Service|Stop-Service|Restart-Service|sc\.exe|Set-Service|ServiceController|ChangeServiceConfig|ControlService') 'tray non modifica il servizio'
    Assert-True ($trayText -match 'OpenSCManager') 'tray legge lo stato via gestore servizi'
    Assert-True ($trayText -match 'SERVICE_QUERY_STATUS|ServiceQueryStatus') 'tray apre il servizio in sola lettura'
    Assert-True ($trayText -notmatch 'LocalSystem') 'nessun uso di LocalSystem nel tray'
    Assert-True ($trayText -match 'HomeCanvasPcStats') 'tray indica il nome del servizio'

    $wizardSources = @(Get-ChildItem -LiteralPath (Join-Path $hostDir 'PFMonitor.Setup') -File -Filter '*.cs')
    $wizard = ($wizardSources | ForEach-Object { [IO.File]::ReadAllText($_.FullName, [Text.Encoding]::UTF8) }) -join "`n"
    $wizardDialog = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup\WizardDialog.cs'), [Text.Encoding]::UTF8)
    Assert-True ($wizard -match 'TokenVault') 'token gestito da TokenVault in memoria'
    Assert-True ($wizard -match '_tokenVault\.Redact') 'output/log sanitizzati con redazione token'
    Assert-True ($wizard -match 'TokenPlaceholder|MaskedDisplay|TryCopyTo') 'token mascherato con copia senza scrittura'
    Assert-True ($wizard -match '_fingerprintBox') 'pagina impronta SHA-256 nel wizard'
    Assert-True ($wizard -match 'Copia impronta') 'pulsante copia impronta'
    Assert-True ($wizard -match 'Certificate fingerprint \(SHA-256\)') 'etichetta opzione tile'
    Assert-True ($wizard -match 'CommandBuilder\.BuildInstall') 'riusa host\install.ps1'
    Assert-True ($wizard -match 'CommandBuilder\.BuildVerify') 'riusa -Verify'
    Assert-True ($wizard -match 'CommandBuilder\.BuildUninstall') 'riusa host\uninstall.ps1'
    Assert-True ($wizard -match 'CommandBuilder\.BuildRenewCertificate') 'riusa -RenewCertificate'
    Assert-True ($wizard -match 'CommandBuilder\.BuildRotateToken') 'riusa --rotate-token'
    Assert-True ($wizard -match 'PnPUtil|pnputil|BuildRestartPawnIoDevice') 'riavvio device PawnIO con pnputil'
    Assert-True ($wizard -match 'BuildRestartService') 'riavvio servizio con Restart-Service'
    Assert-True ($wizard -notmatch 'CaCertificateGuard|BuildRotateCa|RotateCaAsync|PagePanelCa|RefreshCaPage|_activePanelCaCommands') 'nessun flusso CA nel wizard'
    Assert-True ($wizard -notmatch 'ProcessRunner\.RunVisibleConsole|install-panel-ca\.sh|OpenSSH') 'nessun flusso OpenSSH/scp/ssh CA nel wizard'
    Assert-True ($wizard -notmatch 'LocalSystem') 'nessun uso di LocalSystem'
    Assert-True ($wizard -notmatch 'Invoke-WebRequest|DownloadFile|WebClient|Start-BITSTransfer') 'nessun download PowerShell o silenzioso'
    Assert-True ($wizard -match 'PawnIoDownloadPolicy\.BuildConsentText') 'consenso esplicito prima del download PawnIO'
    Assert-True ($wizard -match 'DownloadPawnIoAsync') 'azione esplicita di download PawnIO nel wizard'
    Assert-True ($wizard -match 'PawnIoDownloadService') 'download tramite servizio dedicato con TLS standard'
    Assert-True ($wizard -match 'DiscardDownloadedPawnIoFile') 'pulizia del file temporaneo scaricato'
    Assert-True ($wizard -match 'PawnIoPolicy\.Validate') 'verifica sempre hash/versione/firma prima dell''esecuzione'
    Assert-True ($wizard -match 'WizardDialog\.Confirm') 'conferme azioni delicate con dialogo applicativo coerente'
    Assert-True ($wizard -match 'WizardDialog\.ShowMessage') 'messaggi informativi/errore con dialogo applicativo'
    Assert-True ($wizardDialog -match 'AcceptButton = _cancelButton') 'dialogo: Invio attiva Annulla/Chiudi'
    Assert-True ($wizardDialog -match 'CancelButton = _cancelButton') 'dialogo: Esc attiva Annulla/Chiudi'
    Assert-True ($wizardDialog -match [regex]::Escape('Shown += (_, _) => _cancelButton.Focus();')) 'dialogo: focus iniziale su Annulla/Chiudi'
    Assert-True ($wizardDialog -notmatch 'AcceptButton\s*=\s*_confirmButton|MessageBoxDefaultButton\.Button1') 'nessuna conferma predefinita su azione delicata'
    Assert-True ($wizard -match 'WizardTheme\.Accent') 'tema grafico centralizzato (palette Blu Fluent/HomeCanvas)'
    Assert-True ($wizard -match 'WizardStrings\.') 'testi UI centralizzati per la traduzione (#28)'
    Assert-True ($wizard -match 'WizardTheme\.CreateAppIcon') 'icona vettoriale locale senza asset esterni'
    Assert-True ($wizard -match 'SetTestScale') 'test layout DPI 200% nel wizard'
    foreach ($sourceFile in $wizardSources) {
        if ($sourceFile.Name -ne 'Program.cs') {
            $sourceText = [IO.File]::ReadAllText($sourceFile.FullName, [Text.Encoding]::UTF8)
            Assert-True ($sourceText -notmatch 'MessageBox\.Show') "nessun MessageBox.Show in $($sourceFile.Name) (dialoghi applicativi coerenti)"
        }
    }
    Assert-True ($wizard -notmatch 'Start-Transcript') 'nessuna trascrizione su file'
    Assert-True ($wizard -notmatch 'WriteAllText\([^\)]*[Tt]oken|AppendAllText\([^\)]*[Tt]oken') 'token mai scritto su file'
    Assert-True ($wizard -notmatch 'Console\.WriteLine[^\n]*[Tt]oken') 'token mai stampato su console'
    Assert-True ($wizard -notmatch 'PackageReference|packages\.config') 'nessuna nuova dipendenza NuGet nel wizard'
    Assert-True ($wizard -notmatch 'http://[^"'']*\.(png|jpg|ico|svg)|https://[^"'']*\.(png|jpg|ico|svg)') 'nessun asset remoto nel wizard'

    $coreCommand = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup.Core\CommandBuilder.cs'), [Text.Encoding]::UTF8)
    Assert-True ($coreCommand -notmatch 'install-panel-ca\.sh|BuildPanelCaCommands|BuildRotateCa|ssh -t|scp ') 'nessun comando CA/SSH nel core'
    Assert-True ($coreCommand -match 'BuildRenewCertificate') 'comando rinnovo certificato mantenuto'
    Assert-True ($coreCommand -match '--rotate-token') 'comando rotazione token mantenuto'
    $coreLocator = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup.Core\PackageLocator.cs'), [Text.Encoding]::UTF8)
    Assert-True ($coreLocator -notmatch 'install-panel-ca\.sh|PanelCaScript|CaCertificateGuard|GetEffectiveCaPath') 'package locator senza requisiti CA'
    Assert-True ($coreLocator -match 'certificateFingerprint|ServerCertificatePath') 'package locator con impronta/certificato server'
    $coreSummary = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup.Core\SummaryBuilder.cs'), [Text.Encoding]::UTF8)
    Assert-True ($coreSummary -notmatch 'BuildPanelCaNote') 'rimossa nota CA dal riepilogo'
    Assert-True ($coreSummary -match 'BuildFingerprintText') 'testo impronta nel riepilogo'
    Assert-True ($coreSummary -match 'Certificate fingerprint \(SHA-256\)') 'impronta nel riepilogo finale'
    $corePolicy = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup.Core\PawnIoPolicy.cs'), [Text.Encoding]::UTF8)
    Assert-True ($corePolicy -match '1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032') 'hash PawnIO verificato'
    Assert-True ($corePolicy -match 'namazso\.eu') 'firmatario PawnIO verificato'
    Assert-True ($corePolicy -match 'https://github\.com/namazso/PawnIO') 'riferimento ufficiale PawnIO'
    Assert-True ($corePolicy -match 'LibreHardwareMonitor/wiki/PawnIO') 'riferimento wiki LibreHardwareMonitor'
    Assert-True ($corePolicy -match 'cpu_temp_unavailable') 'percorso senza PawnIO documentato'
    Assert-True ($corePolicy -notmatch 'HttpClient|WebClient|WebRequest|Invoke-WebRequest|DownloadFile') 'nessun download nel file policy'
    $coreDownload = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup.Core\PawnIoDownload.cs'), [Text.Encoding]::UTF8)
    Assert-True ($coreDownload -match 'https://github\.com/namazso/PawnIO\.Setup/releases/download/2\.2\.0/PawnIO_setup\.exe') 'URL ufficiale fisso 2.2.0 nel downloader'
    Assert-True ($coreDownload -notmatch 'releases/latest|latest/download') 'nessun URL latest nel downloader'
    Assert-True ($coreDownload -match 'AllowAutoRedirect|IsAllowedRedirectUri') 'redirect gestiti con allowlist'
    Assert-True ($coreDownload -match '1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032|PawnIoPolicy\.ExpectedSha256') 'hash atteso usato dal downloader'
    Assert-True ($coreDownload -notmatch 'ServerCertificateCustomValidationCallback|DangerousAcceptAnyServerCertificateValidator') 'nessun bypass TLS nel downloader'
    $downloadService = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup\PawnIoDownloadService.cs'), [Text.Encoding]::UTF8)
    Assert-True ($downloadService -match 'AllowAutoRedirect = false') 'redirect automatici disabilitati'
    Assert-True ($downloadService -match 'PawnIoDownloader') 'servizio wizard usa il downloader verificato'
    Assert-True ($downloadService -notmatch 'ServerCertificateCustomValidationCallback|DangerousAcceptAnyServerCertificateValidator') 'nessun bypass TLS nel servizio di download'

    foreach ($scanRoot in @((Join-Path $root 'host'), (Join-Path $root 'tools'), (Join-Path $root 'exports'))) {
        $pawnArtifacts = @(Get-ChildItem -LiteralPath $scanRoot -Recurse -File -Filter 'PawnIO_setup.exe' -ErrorAction SilentlyContinue)
        Assert-Equal 0 $pawnArtifacts.Count 'nessun artefatto PawnIO incluso nel pacchetto'
    }
    Assert-True (-not [IO.File]::Exists((Join-Path $root 'tools\install-panel-ca.sh'))) 'script CA rimosso dal repository'
    Assert-True (-not [IO.File]::Exists((Join-Path $root 'tools\test_install_panel_ca.sh'))) 'test script CA rimosso dal repository'
}

Write-Output ("Risultato: {0} superati, {1} non superati" -f $passed, $failed)
if ($failed -ne 0) { exit 1 }
exit 0
