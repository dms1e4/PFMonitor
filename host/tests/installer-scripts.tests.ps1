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
    foreach ($name in @('install.ps1', 'uninstall.ps1', 'build.ps1', 'InstallerCommon.ps1')) {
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
    Assert-True ($uninstallText -notmatch 'Remove-NetFirewallRule.*-All|Get-NetFirewallRule\s*\|\s*Remove') 'nessuna rimozione indiscriminata di regole'
}

Write-Output ("Risultato: {0} superati, {1} non superati" -f $passed, $failed)
if ($failed -ne 0) { exit 1 }
exit 0
