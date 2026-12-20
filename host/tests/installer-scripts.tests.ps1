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

Run-Test 'Sintassi script PowerShell e vincoli statici' {
    foreach ($name in @('install.ps1', 'uninstall.ps1', 'build.ps1', 'build-wizard.ps1', 'InstallerCommon.ps1', 'InstallerCertificates.ps1', 'InstallerPawnio.ps1', 'InstallerVerify.ps1')) {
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
    Assert-True ($installText -match 'Resolve-CertificatePlan') 'generazione/gestione idempotente CA e certificato server'
    Assert-True ($installText -match 'Save-ManagedCertificatePlan') 'export solo CA pubblica'
    Assert-True ($installText -match 'Get-InstallSummaryLines') 'riepilogo finale'
    Assert-True ($installText -match 'Invoke-PostInstallVerification') 'verifica post-installazione'
    Assert-True ($installText -match '\[switch\]\$Verify') 'parametro -Verify'
    Assert-True ($installText -match '\[switch\]\$RenewCertificate') 'parametro -RenewCertificate'
    Assert-True ($installText -match '\[switch\]\$RotateCa') 'parametro -RotateCa'
    Assert-True ($installText -match '\$ExportCaTo') 'parametro -ExportCaTo'
    Assert-True ($installText -match 'Set-PawnIoAcl') 'installer applica ACL device PawnIO'
    Assert-True ($installText -notmatch 'LocalSystem') 'nessun uso di LocalSystem'
    Assert-True ($installText -notmatch 'Write-Output.*\$generatedToken.*(config|metadata|summary|json)') 'token non scritto in artefatti'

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
    Assert-True ($uninstallText -notmatch 'Remove-NetFirewallRule.*-All|Get-NetFirewallRule\s*\|\s*Remove') 'nessuna rimozione indiscriminata di regole'
    Assert-Equal 'NT SERVICE\HomeCanvasPcStats' $script:ServiceAccount 'service account virtuale dedicato'
    Assert-True ($script:ServiceAccount -notmatch 'LocalSystem|Administrators|SYSTEM') 'service account non amministratore'
}

Run-Test 'New-RestrictedAcl esclude il servizio per la chiave CA' {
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
    Assert-True (-not $map.ContainsKey($serviceSid)) 'service SID assente dalla chiave CA'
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

Run-Test 'Generazione CA e certificato server con SAN e export solo pubblico' {
    Initialize-InstallerCertificateHelper
    $ca = New-LocalCertificateAuthority -ValidityDays 3650 -KeySize 2048
    $server = New-ServerCertificate -ListenAddress '192.168.1.213' -CaCertificatePem $ca.CertificatePem -CaPrivateKeyPem $ca.PrivateKeyPem -ValidityDays 397
    Assert-True ($ca.CertificatePem -match '^-----BEGIN CERTIFICATE-----') 'CA PEM pubblico'
    Assert-True ($ca.PrivateKeyPem -match '^-----BEGIN PRIVATE KEY-----') 'CA chiave PKCS8'
    Assert-True ($server.CertificatePem -match '^-----BEGIN CERTIFICATE-----') 'server PEM pubblico'
    Assert-True ($server.PrivateKeyPem -match '^-----BEGIN PRIVATE KEY-----') 'server chiave PKCS8'
    Assert-True ($ca.CertificatePem -notmatch 'PRIVATE KEY') 'CA pubblico senza chiave'
    Assert-True ($server.CertificatePem -notmatch 'PRIVATE KEY') 'server pubblico senza chiave'
    Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateCertificateAuthority($ca.CertificatePem, $ca.PrivateKeyPem, [DateTimeOffset]::UtcNow)) 'CA valida'
    Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate($server.CertificatePem, $server.PrivateKeyPem, $ca.CertificatePem, '192.168.1.213', [DateTimeOffset]::UtcNow)) 'server valido con SAN IP'
    Assert-True (-not [string]::IsNullOrEmpty([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate($server.CertificatePem, $server.PrivateKeyPem, $ca.CertificatePem, '192.168.1.222', [DateTimeOffset]::UtcNow))) 'SAN IP diverso rifiutato'
    Assert-True (-not [string]::IsNullOrEmpty([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate($server.CertificatePem, $ca.PrivateKeyPem, $ca.CertificatePem, '192.168.1.213', [DateTimeOffset]::UtcNow))) 'chiave server non corrispondente rifiutata'
    Assert-True (-not [string]::IsNullOrEmpty([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateCertificateAuthority($ca.CertificatePem, $server.PrivateKeyPem, [DateTimeOffset]::UtcNow))) 'chiave CA non corrispondente rifiutata'

    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-ca-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $plan = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213'
        Assert-Equal 'created' $plan.Action 'piano iniziale created'
        $exportPath = Save-ManagedCertificatePlan -Plan $plan -DataDirectory $directory -ServiceSid $null
        Assert-Equal ([IO.Path]::GetFullPath((Join-Path $directory 'ca.crt'))) $exportPath 'export predefinito ca.crt'
        $exportBytes = [IO.File]::ReadAllBytes($exportPath)
        $storedBytes = [IO.File]::ReadAllBytes((Join-Path $directory 'ca.crt'))
        Assert-True ([Convert]::ToBase64String($exportBytes) -eq [Convert]::ToBase64String($storedBytes)) 'export coincide con ca.crt'
        $exportText = [IO.File]::ReadAllText($exportPath)
        Assert-True ($exportText -match '-----BEGIN CERTIFICATE-----') 'export contiene certificato'
        Assert-True ($exportText -notmatch 'PRIVATE KEY') 'export non contiene chiavi private'
        Assert-True ([IO.File]::Exists((Join-Path $directory 'ca.key'))) 'chiave CA conservata in dataDir'
        Assert-True ([IO.File]::Exists((Join-Path $directory 'server.key'))) 'chiave server conservata in dataDir'

        $customExport = Save-ManagedCertificatePlan -Plan $plan -DataDirectory $directory -ServiceSid $null -ExportCaTo (Join-Path $directory 'export\ca-pubblica.crt')
        Assert-Equal ([IO.Path]::GetFullPath((Join-Path $directory 'export\ca-pubblica.crt'))) $customExport 'export personalizzato'
        Assert-True ([IO.File]::ReadAllText($customExport) -notmatch 'PRIVATE KEY') 'export personalizzato solo pubblico'
        Assert-True ([IO.File]::ReadAllText($customExport) -match '-----BEGIN CERTIFICATE-----') 'export personalizzato certificato'
        $blocked = $false
        try { Save-ManagedCertificatePlan -Plan $plan -DataDirectory $directory -ServiceSid $null -ExportCaTo (Join-Path $directory 'ca.key') | Out-Null } catch { $blocked = $true }
        Assert-True $blocked 'ExportCaTo non puo sovrascrivere ca.key'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Piano certificati idempotente, rinnovo server, rotazione CA e cambio SAN' {
    Initialize-InstallerCertificateHelper
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-plan-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $plan1 = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213'
        Assert-Equal 'created' $plan1.Action 'primo piano created'
        [void](Save-ManagedCertificatePlan -Plan $plan1 -DataDirectory $directory -ServiceSid $null)
        $caPath = Join-Path $directory 'ca.crt'
        $caKeyPath = Join-Path $directory 'ca.key'
        $serverPath = Join-Path $directory 'server.crt'
        $serverKeyPath = Join-Path $directory 'server.key'
        $caBytes1 = [IO.File]::ReadAllBytes($caPath)
        $caKeyBytes1 = [IO.File]::ReadAllBytes($caKeyPath)
        $serverBytes1 = [IO.File]::ReadAllBytes($serverPath)
        $serverKeyBytes1 = [IO.File]::ReadAllBytes($serverKeyPath)

        $keep = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213'
        Assert-Equal 'kept' $keep.Action 'secondo piano kept'
        Assert-True (-not $keep.WriteCaCertificate -and -not $keep.WriteCaPrivateKey -and -not $keep.WriteServerCertificate -and -not $keep.WriteServerPrivateKey) 'nessuna riscrittura'
        $keepServerPem = $keep.ServerCertificatePem
        Assert-True ($keepServerPem -eq [IO.File]::ReadAllText($serverPath)) 'contenuto server invariato'
        [void](Save-ManagedCertificatePlan -Plan $keep -DataDirectory $directory -ServiceSid $null)
        Assert-True ([Convert]::ToBase64String($caBytes1) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($caPath))) 'ca.crt invariato dopo rerun'
        Assert-True ([Convert]::ToBase64String($caKeyBytes1) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($caKeyPath))) 'ca.key invariato dopo rerun'
        Assert-True ([Convert]::ToBase64String($serverBytes1) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($serverPath))) 'server.crt invariato dopo rerun'
        Assert-True ([Convert]::ToBase64String($serverKeyBytes1) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($serverKeyPath))) 'server.key invariato dopo rerun'
        Assert-Equal 4 @([IO.Directory]::GetFiles($directory) | Where-Object { [IO.Path]::GetFileName($_) -in @('ca.crt','ca.key','server.crt','server.key') }).Count 'nessun file duplicato'

        $renew = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -RenewCertificate
        Assert-Equal 'renewed-server' $renew.Action 'rinnovo server'
        Assert-True (-not $renew.WriteCaCertificate -and -not $renew.WriteCaPrivateKey) 'CA non riscritta'
        Assert-True ($renew.WriteServerCertificate -and $renew.WriteServerPrivateKey) 'server riscritto'
        [void](Save-ManagedCertificatePlan -Plan $renew -DataDirectory $directory -ServiceSid $null)
        Assert-True ([Convert]::ToBase64String($caBytes1) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($caPath))) 'ca.crt invariato dopo rinnovo server'
        Assert-True ([Convert]::ToBase64String($caKeyBytes1) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($caKeyPath))) 'ca.key invariato dopo rinnovo server'
        Assert-True ([IO.File]::ReadAllText($serverPath) -ne [Text.Encoding]::UTF8.GetString($serverBytes1)) 'server.crt cambiato dopo rinnovo'
        Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate([IO.File]::ReadAllText($serverPath), [IO.File]::ReadAllText($serverKeyPath), [IO.File]::ReadAllText($caPath), '192.168.1.213', [DateTimeOffset]::UtcNow)) 'nuovo server valido con stessa CA'

        $changedIp = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.214'
        Assert-Equal 'renewed-server' $changedIp.Action 'cambio IP PC rinnova il server con stessa CA'
        [void](Save-ManagedCertificatePlan -Plan $changedIp -DataDirectory $directory -ServiceSid $null)
        Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate([IO.File]::ReadAllText($serverPath), [IO.File]::ReadAllText($serverKeyPath), [IO.File]::ReadAllText($caPath), '192.168.1.214', [DateTimeOffset]::UtcNow)) 'nuovo SAN IP valido'
        Assert-True (-not [string]::IsNullOrEmpty([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate([IO.File]::ReadAllText($serverPath), [IO.File]::ReadAllText($serverKeyPath), [IO.File]::ReadAllText($caPath), '192.168.1.213', [DateTimeOffset]::UtcNow))) 'vecchio SAN IP non piu valido'

        $rotate = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.214' -RotateCa
        Assert-Equal 'rotated-ca' $rotate.Action 'rotazione CA'
        Assert-True ($rotate.WriteCaCertificate -and $rotate.WriteCaPrivateKey -and $rotate.WriteServerCertificate -and $rotate.WriteServerPrivateKey) 'rotazione riscrive tutto'
        [void](Save-ManagedCertificatePlan -Plan $rotate -DataDirectory $directory -ServiceSid $null)
        Assert-True ([IO.File]::ReadAllText($caPath) -ne [Text.Encoding]::UTF8.GetString($caBytes1)) 'CA cambiata dopo rotazione'
        Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate([IO.File]::ReadAllText($serverPath), [IO.File]::ReadAllText($serverKeyPath), [IO.File]::ReadAllText($caPath), '192.168.1.214', [DateTimeOffset]::UtcNow)) 'nuovo server valido con nuova CA'
        Assert-True (-not [string]::IsNullOrEmpty([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate([IO.File]::ReadAllText($serverPath), [IO.File]::ReadAllText($serverKeyPath), [Text.Encoding]::UTF8.GetString($caBytes1), '192.168.1.214', [DateTimeOffset]::UtcNow))) 'server non valido con vecchia CA'

        $nowText = [IO.File]::ReadAllText($serverPath)
        [IO.File]::WriteAllText($serverPath, "corrotto")
        $repairServer = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.214'
        Assert-Equal 'renewed-server' $repairServer.Action 'server corrotto rinnovato con CA esistente'
        [void](Save-ManagedCertificatePlan -Plan $repairServer -DataDirectory $directory -ServiceSid $null)
        Assert-True ([IO.File]::ReadAllText($serverPath) -ne 'corrotto') 'server ripristinato'

        [IO.File]::WriteAllText($caPath, "CA corrotta")
        $repairCa = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.214'
        Assert-Equal 'rotated-ca' $repairCa.Action 'CA corrotta rigenerata'
        [void](Save-ManagedCertificatePlan -Plan $repairCa -DataDirectory $directory -ServiceSid $null)
        Assert-Equal $null ([HomeCanvasPcStats.Installer.CertificateHelper]::ValidateCertificateAuthority([IO.File]::ReadAllText($caPath), [IO.File]::ReadAllText($caKeyPath), [DateTimeOffset]::UtcNow)) 'CA ripristinata valida'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Scadenze automatiche di certificato server e CA' {
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-expiry-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $now = [DateTimeOffset]::Parse('2026-12-19T12:00:00Z')
        $plan = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $now -CaValidityDays 3650 -ServerValidityDays 397
        [void](Save-ManagedCertificatePlan -Plan $plan -DataDirectory $directory -ServiceSid $null)
        $serverRenewTime = $plan.ServerNotAfter.AddDays(-10)
        $renew = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $serverRenewTime
        Assert-Equal 'renewed-server' $renew.Action 'server in scadenza rinnovato'
        [void](Save-ManagedCertificatePlan -Plan $renew -DataDirectory $directory -ServiceSid $null)
        $caRenewTime = $plan.CaNotAfter.AddDays(-10)
        $rotate = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $caRenewTime
        Assert-Equal 'rotated-ca' $rotate.Action 'CA in scadenza ruotata'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Metadati installazione stabili tra creazione e reinstallazione' {
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-metadata-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $now = [DateTimeOffset]::Parse('2026-12-19T12:00:00.1234567Z')
        $planCreated = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $now
        $exportPath = Join-Path $directory 'ca.crt'
        $metaCreated = New-InstallMetadataJson -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'semos' -ManagedCa $true -CaExportPath $exportPath -CertificatePlan $planCreated
        [void](Save-ManagedCertificatePlan -Plan $planCreated -DataDirectory $directory -ServiceSid $null)
        $planKept = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213' -Now $now
        Assert-Equal 'kept' $planKept.Action 'secondo piano kept'
        $metaKept = New-InstallMetadataJson -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'semos' -ManagedCa $true -CaExportPath $exportPath -CertificatePlan $planKept
        Assert-Equal $metaCreated $metaKept 'metadati identici byte per byte tra creazione e reinstallazione'
        Assert-True ($metaCreated -match '"caExpiresUtc":"2036-12-16T12:00:00Z"') 'scadenza CA normalizzata al secondo'
        Assert-True ($metaCreated -notmatch 'PRIVATE KEY|token"') 'metadati senza segreti'
    }
    finally {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}

Run-Test 'Riepilogo finale minimo, comandi Pi e nessun token' {
    $lines = Get-InstallSummaryLines `
        -ListenAddress '192.168.1.213' `
        -Port 8765 `
        -PanelIp '192.168.1.221' `
        -PanelUser 'pi' `
        -CaCertificatePath 'C:\ProgramData\HomeCanvasPcStats\ca.crt' `
        -InstallScriptPath 'C:\PFMonitor\host\install.ps1' `
        -PanelCaScriptPath 'C:\PFMonitor\tools\install-panel-ca.sh' `
        -CaExpires '2027-01-01 00:00 UTC' `
        -ServerExpires '2026-12-31 00:00 UTC' `
        -TokenGenerated
    $text = $lines -join "`n"
    Assert-True ($text -match 'https://192\.168\.1\.213:8765/v1/stats') 'URL widget HTTPS'
    Assert-True ($text -match 'C:\\PFMonitor\\tools\\install-panel-ca\.sh') 'percorso script Pi'
    Assert-True ($text -match 'scp "C:\\ProgramData\\HomeCanvasPcStats\\ca\.crt" pi@192\.168\.1\.221:/tmp/pfmonitor-ca\.crt') 'comando scp CA'
    Assert-True ($text -match 'scp "C:\\PFMonitor\\tools\\install-panel-ca\.sh" pi@192\.168\.1\.221:/tmp/install-panel-ca\.sh') 'comando scp script'
    Assert-True ($text -match 'ssh pi@192\.168\.1\.221 "chmod \+x /tmp/install-panel-ca\.sh && /tmp/install-panel-ca\.sh /tmp/pfmonitor-ca\.crt"') 'comando ssh'
    Assert-True ($text -match 'prenotazione DHCP') 'nota IP stabile DHCP'
    Assert-True ($text -match 'Se l''IP del pannello cambia') 'nota aggiornamento regola'
    Assert-True ($text -match '-RenewCertificate') 'comando rinnovo server'
    Assert-True ($text -match '-RotateCa') 'comando rotazione CA'
    Assert-True ($text -match '-Verify') 'comando verifica'
    Assert-True ($text -match 'Scadenza CA: 2027-01-01 00:00 UTC; scadenza certificato server: 2026-12-31 00:00 UTC') 'scadenze'
    Assert-True ($text -match 'Il token generato e'' stato mostrato una sola volta') 'nota token senza valore'
    Assert-True ($text -notmatch 'PRIVATE KEY|BEGIN CERTIFICATE') 'nessun materiale segreto o certificato nel riepilogo'
    Assert-True ($text -notmatch 'Token: [A-Za-z0-9_-]{20,}') 'nessun token nel riepilogo'

    $rotatedLines = Get-InstallSummaryLines -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'semos' -CaCertificatePath 'C:\ca.crt' -InstallScriptPath 'C:\PFMonitor\host\install.ps1' -PanelCaScriptPath 'C:\PFMonitor\tools\install-panel-ca.sh' -CaExpires 'x' -ServerExpires 'y' -CaRotated -ServerRenewed
    $rotatedText = $rotatedLines -join "`n"
    Assert-True ($rotatedText -match 'semos@192\.168\.1\.221') 'utente pannello configurabile'
    Assert-True ($rotatedText -match 'CA locale nuova o ruotata') 'nota rotazione CA'
    Assert-True ($rotatedText -match 'Certificato server rinnovato con la stessa CA') 'nota rinnovo server'
    Assert-True ($rotatedText -notmatch 'Token:') 'nessuna nota token se non generato'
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
        $metadata = [ordered]@{ listenAddress = '192.168.1.213'; port = 8765; panelIp = '192.168.1.221'; panelUser = 'pi'; managedCa = $true; caExportPath = (Join-Path $directory 'ca.crt'); caExpiresUtc = ''; serverExpiresUtc = '' } | ConvertTo-Json -Compress
        Write-Utf8FileAtomic -Path $metadataPath -Content $metadata
        $summary = (Get-InstallSummaryLines -ListenAddress '192.168.1.213' -Port 8765 -PanelIp '192.168.1.221' -PanelUser 'pi' -CaCertificatePath (Join-Path $directory 'ca.crt') -InstallScriptPath 'C:\PFMonitor\host\install.ps1' -PanelCaScriptPath 'C:\PFMonitor\tools\install-panel-ca.sh' -CaExpires 'x' -ServerExpires 'y' -TokenGenerated) -join "`n"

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

Run-Test 'Flusso di verifica post-installazione con esito e messaggi azionabili' {
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('pfmonitor-verify-test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    try {
        $ca = New-LocalCertificateAuthority -ValidityDays 3650 -KeySize 2048
        $plan = Resolve-CertificatePlan -DataDirectory $directory -ListenAddress '192.168.1.213'
        $exportPath = Save-ManagedCertificatePlan -Plan $plan -DataDirectory $directory -ServiceSid $null
        Write-Utf8FileAtomic -Path (Join-Path $directory 'config.json') -Content '{"listenAddress":"192.168.1.213","port":8765,"tokenRequired":false}'
        $metadata = [ordered]@{ listenAddress = '192.168.1.213'; port = 8765; panelIp = '192.168.1.221'; panelUser = 'pi'; managedCa = $true; caExportPath = $exportPath; caExpiresUtc = ''; serverExpiresUtc = '' } | ConvertTo-Json -Compress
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
            param([string]$ListenAddress, [int]$Port, [string]$CaCertificatePath, [string]$ExpectedServerCertificatePath, [AllowNull()][string]$Token, [bool]$TokenRequired, [int]$TimeoutMilliseconds = 5000)
            if ($script:verifyTestMode -eq 'health-fail') {
                return [pscustomobject]@{ Ok = $false; Reason = 'Token rifiutato (401) da /v1/health: aggiornare il token nel widget.'; Summary = '' }
            }
            return [pscustomobject]@{ Ok = $true; Reason = ''; Summary = 'GET /v1/health con verifica TLS e CA: HTTP 200.' }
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
        Assert-True ($outputText -match '\[OK\] ACL PawnIO finta OK') 'verifica ACL PawnIO positiva'
        Assert-True ($outputText -notmatch 'token-finto-non-stampare-123') 'token assente dall''output di verifica'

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

Run-Test 'Wizard statico: build self-contained, UAC, nessun download o token su file' {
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

    $wizard = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup\WizardForm.cs'), [Text.Encoding]::UTF8)
    Assert-True ($wizard -match 'TokenVault') 'token gestito da TokenVault in memoria'
    Assert-True ($wizard -match '_tokenVault\.Redact') 'output/log sanitizzati con redazione token'
    Assert-True ($wizard -match 'TokenPlaceholder|MaskedDisplay|TryCopyTo') 'token mascherato con copia senza scrittura'
    Assert-True ($wizard -match 'CaCertificateGuard\.ValidatePublicCaFile') 'controllo certificato pubblico prima del trasferimento'
    Assert-True ($wizard -match 'CommandBuilder\.BuildInstall') 'riusa host\install.ps1'
    Assert-True ($wizard -match 'CommandBuilder\.BuildVerify') 'riusa -Verify'
    Assert-True ($wizard -match 'CommandBuilder\.BuildUninstall') 'riusa host\uninstall.ps1'
    Assert-True ($wizard -match 'CommandBuilder\.BuildRenewCertificate') 'riusa -RenewCertificate'
    Assert-True ($wizard -match 'CommandBuilder\.BuildRotateCa') 'riusa -RotateCa'
    Assert-True ($wizard -match 'CommandBuilder\.BuildRotateToken') 'riusa --rotate-token'
    Assert-True ($wizard -match 'ProcessRunner\.RunVisibleConsole') 'finestra OpenSSH interattiva per CA/sudo'
    Assert-True ($wizard -match 'PnPUtil|pnputil|BuildRestartPawnIoDevice') 'riavvio device PawnIO con pnputil'
    Assert-True ($wizard -match 'BuildRestartService') 'riavvio servizio con Restart-Service'
    Assert-True ($wizard -notmatch 'LocalSystem') 'nessun uso di LocalSystem'
    Assert-True ($wizard -notmatch 'Invoke-WebRequest|DownloadFile|WebClient|Start-BITSTransfer') 'nessun download automatico'
    Assert-True ($wizard -notmatch 'Start-Transcript') 'nessuna trascrizione su file'
    Assert-True ($wizard -notmatch 'WriteAllText\([^\)]*[Tt]oken|AppendAllText\([^\)]*[Tt]oken') 'token mai scritto su file'
    Assert-True ($wizard -notmatch 'Console\.WriteLine[^\n]*[Tt]oken') 'token mai stampato su console'

    $coreCommand = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup.Core\CommandBuilder.cs'), [Text.Encoding]::UTF8)
    Assert-True ($coreCommand -match 'install-panel-ca\.sh') 'usa tools\install-panel-ca.sh'
    Assert-True ($coreCommand -match 'ssh -t') 'comando ssh -t per sudo'
    Assert-True ($coreCommand -match 'ca\.key|server\.key|server\.crt') 'blocca nomi di file privati'
    $corePolicy = [IO.File]::ReadAllText((Join-Path $hostDir 'PFMonitor.Setup.Core\PawnIoPolicy.cs'), [Text.Encoding]::UTF8)
    Assert-True ($corePolicy -match '1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032') 'hash PawnIO verificato'
    Assert-True ($corePolicy -match 'namazso\.eu') 'firmatario PawnIO verificato'
    Assert-True ($corePolicy -match 'https://github\.com/namazso/PawnIO') 'riferimento ufficiale PawnIO'
    Assert-True ($corePolicy -match 'LibreHardwareMonitor/wiki/PawnIO') 'riferimento wiki LibreHardwareMonitor'
    Assert-True ($corePolicy -match 'cpu_temp_unavailable') 'percorso senza PawnIO documentato'
    Assert-True ($corePolicy -notmatch 'HttpClient|WebClient|WebRequest|Invoke-WebRequest|DownloadFile') 'nessun download nel core del wizard'

    foreach ($scanRoot in @((Join-Path $root 'host'), (Join-Path $root 'tools'), (Join-Path $root 'exports'))) {
        $pawnArtifacts = @(Get-ChildItem -LiteralPath $scanRoot -Recurse -File -Filter 'PawnIO_setup.exe' -ErrorAction SilentlyContinue)
        Assert-Equal 0 $pawnArtifacts.Count 'nessun artefatto PawnIO incluso nel pacchetto'
    }
}

Write-Output ("Risultato: {0} superati, {1} non superati" -f $passed, $failed)
if ($failed -ne 0) { exit 1 }
exit 0
