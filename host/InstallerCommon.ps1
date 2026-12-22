# Funzioni comuni di install.ps1 / uninstall.ps1 (PowerShell 5.1 o successivo).
# Solo ASCII per compatibilita' con Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'InstallerCertificates.ps1')

$script:ServiceName = 'HomeCanvasPcStats'
$script:FirewallRuleName = 'HomeCanvasPcStats HTTPS'
$script:ServiceAccount = 'NT SERVICE\HomeCanvasPcStats'
$script:ServiceSddl = 'D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)'
$script:TrayRunRegistryPath = 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Run'
$script:TrayRunValueName = 'PFMonitor.Tray'

. (Join-Path $PSScriptRoot 'InstallerPawnio.ps1')

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Test-PrivateIPv4 {
    param([AllowNull()][AllowEmptyString()][string]$Address)
    if ([string]::IsNullOrWhiteSpace($Address)) { return $false }
    $trimmed = $Address.Trim()
    if ($trimmed -notmatch '^\d{1,3}(\.\d{1,3}){3}$') { return $false }
    $parts = $trimmed.Split('.')
    $bytes = New-Object int[] 4
    for ($i = 0; $i -lt 4; $i++) {
        $part = $parts[$i]
        if ($part.Length -gt 1 -and $part[0] -eq '0') { return $false }
        $value = 0
        if (-not [int]::TryParse($part, [ref]$value) -or $value -lt 0 -or $value -gt 255) { return $false }
        $bytes[$i] = $value
    }
    if ($bytes[0] -eq 10) { return $true }
    if ($bytes[0] -eq 172 -and $bytes[1] -ge 16 -and $bytes[1] -le 31) { return $true }
    if ($bytes[0] -eq 192 -and $bytes[1] -eq 168) { return $true }
    return $false
}

function Get-ServiceSidFromScOutput {
    param([Parameter(Mandatory = $true)][AllowEmptyString()][string]$Output)
    $match = [regex]::Match($Output, 'S-1-5-80(?:-\d+){5}')
    if ($match.Success) { return $match.Value }
    return $null
}

function Get-ExecutableFromServicePath {
    param([Parameter(Mandatory = $true)][AllowEmptyString()][string]$PathName)
    $trimmed = $PathName.Trim()
    if ($trimmed.Length -eq 0) { return $null }
    if ($trimmed.StartsWith('"')) {
        $end = $trimmed.IndexOf('"', 1)
        if ($end -le 1) { return $null }
        return $trimmed.Substring(1, $end - 1)
    }
    $space = $trimmed.IndexOf(' ')
    if ($space -lt 0) { return $trimmed }
    return $trimmed.Substring(0, $space)
}

function New-TokenMaterial {
    $tokenBytes = New-Object byte[] 32
    $salt = New-Object byte[] 16
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $rng.GetBytes($tokenBytes)
        $rng.GetBytes($salt)
    }
    finally {
        $rng.Dispose()
    }

    $token = [Convert]::ToBase64String($tokenBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    $utf8Token = [Text.Encoding]::UTF8.GetBytes($token)
    $combined = New-Object byte[] ($salt.Length + $utf8Token.Length)
    [Buffer]::BlockCopy($salt, 0, $combined, 0, $salt.Length)
    [Buffer]::BlockCopy($utf8Token, 0, $combined, $salt.Length, $utf8Token.Length)

    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $hash = $sha.ComputeHash($combined)
    }
    finally {
        $sha.Dispose()
    }

    $record = [ordered]@{
        algorithm = 'sha256-salted'
        salt = [Convert]::ToBase64String($salt)
        hash = [Convert]::ToBase64String($hash)
    }
    $json = $record | ConvertTo-Json -Compress

    return [pscustomobject]@{
        Token = $token
        Json = $json
    }
}

function New-RestrictedAcl {
    param(
        [Parameter(Mandatory = $true)][ValidatePattern('^S-1-5-80(?:-\d+){5}$')][string]$ServiceSid,
        [switch]$Directory,
        [switch]$AllowServiceWrite,
        [switch]$ExcludeService
    )

    if ($AllowServiceWrite -and -not $Directory) {
        throw 'AllowServiceWrite e'' consentito solo per cartelle.'
    }
    if ($AllowServiceWrite -and $ExcludeService) {
        throw 'AllowServiceWrite non e'' compatibile con ExcludeService.'
    }

    $allow = [System.Security.AccessControl.AccessControlType]::Allow
    $propagation = [System.Security.AccessControl.PropagationFlags]::None
    if ($Directory) {
        $acl = New-Object System.Security.AccessControl.DirectorySecurity
        $inheritance = [System.Security.AccessControl.InheritanceFlags]'ContainerInherit, ObjectInherit'
    }
    else {
        $acl = New-Object System.Security.AccessControl.FileSecurity
        $inheritance = [System.Security.AccessControl.InheritanceFlags]::None
    }

    $acl.SetAccessRuleProtection($true, $false)
    $acl.SetOwner((New-Object System.Security.Principal.SecurityIdentifier('S-1-5-32-544')))

    $serviceRights = if ($AllowServiceWrite) {
        [System.Security.AccessControl.FileSystemRights]::Modify
    }
    else {
        [System.Security.AccessControl.FileSystemRights]::ReadAndExecute
    }
    $entries = @(
        @{ Sid = 'S-1-5-18'; Rights = [System.Security.AccessControl.FileSystemRights]::FullControl },
        @{ Sid = 'S-1-5-32-544'; Rights = [System.Security.AccessControl.FileSystemRights]::FullControl }
    )
    if (-not $ExcludeService) {
        $entries += @{ Sid = $ServiceSid; Rights = $serviceRights }
    }
    foreach ($entry in $entries) {
        $sid = New-Object System.Security.Principal.SecurityIdentifier($entry.Sid)
        $rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
            $sid,
            $entry.Rights,
            $inheritance,
            $propagation,
            $allow)
        $acl.AddAccessRule($rule)
    }

    return $acl
}

function Set-RestrictedAcl {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$ServiceSid,
        [switch]$Directory,
        [switch]$AllowServiceWrite,
        [switch]$ExcludeService
    )
    $acl = New-RestrictedAcl -ServiceSid $ServiceSid -Directory:$Directory -AllowServiceWrite:$AllowServiceWrite -ExcludeService:$ExcludeService
    Set-Acl -LiteralPath $Path -AclObject $acl
}

function Write-Utf8FileAtomic {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$Content,
        [scriptblock]$ProtectTemp
    )
    $directory = [IO.Path]::GetDirectoryName($Path)
    if (-not [IO.Directory]::Exists($directory)) {
        throw "Cartella inesistente: $directory"
    }

    $temp = [IO.Path]::Combine($directory, '.' + [IO.Path]::GetFileName($Path) + '.' + [guid]::NewGuid().ToString('N') + '.tmp')
    $encoding = New-Object System.Text.UTF8Encoding($false)
    [IO.File]::WriteAllText($temp, $Content, $encoding)
    try {
        if ($null -ne $ProtectTemp) {
            & $ProtectTemp $temp
        }
        if ([IO.File]::Exists($Path)) {
            $backup = $temp + '.bak'
            [IO.File]::Replace($temp, $Path, $backup)
            if ([IO.File]::Exists($backup)) { [IO.File]::Delete($backup) }
        }
        else {
            [IO.File]::Move($temp, $Path)
        }
    }
    finally {
        if ([IO.File]::Exists($temp)) {
            try { [IO.File]::Delete($temp) } catch { }
        }
    }
}

function Write-RestrictedUtf8FileAtomic {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$Content,
        [Parameter(Mandatory = $true)][string]$ServiceSid,
        [switch]$ExcludeService
    )
    $exclude = [bool]$ExcludeService
    $sid = $ServiceSid
    Write-Utf8FileAtomic -Path $Path -Content $Content -ProtectTemp {
        param([string]$TempPath)
        Set-RestrictedAcl -Path $TempPath -ServiceSid $sid -ExcludeService:$exclude
    }
    Set-RestrictedAcl -Path $Path -ServiceSid $sid -ExcludeService:$exclude
}

function Get-TrayStartupCommand {
    param(
        [Parameter(Mandatory = $true)][string]$TrayExePath,
        [Parameter(Mandatory = $true)][string]$PackageRoot
    )
    foreach ($value in @($TrayExePath, $PackageRoot)) {
        if ([string]::IsNullOrWhiteSpace($value)) {
            throw 'Percorso dell''indicatore tray o radice del pacchetto mancante.'
        }
        if ($value.IndexOfAny([char[]]@('"', "`r", "`n", [char]0)) -ge 0) {
            throw 'Percorso dell''indicatore tray o radice del pacchetto con caratteri non validi.'
        }
    }
    $exe = [IO.Path]::GetFullPath($TrayExePath)
    $root = [IO.Path]::GetFullPath($PackageRoot)
    return ('"{0}" --package-root "{1}"' -f $exe, $root)
}

function Set-TrayStartupEntry {
    param(
        [Parameter(Mandatory = $true)][string]$Command,
        [string]$RegistryPath = $script:TrayRunRegistryPath,
        [string]$ValueName = $script:TrayRunValueName
    )
    if ([string]::IsNullOrWhiteSpace($Command)) { throw 'Comando di avvio tray mancante.' }
    if (-not (Test-Path -LiteralPath $RegistryPath)) {
        New-Item -Path $RegistryPath -Force | Out-Null
    }
    New-ItemProperty -Path $RegistryPath -Name $ValueName -PropertyType String -Value $Command -Force | Out-Null
}

function Remove-TrayStartupEntry {
    param(
        [string]$RegistryPath = $script:TrayRunRegistryPath,
        [string]$ValueName = $script:TrayRunValueName
    )
    if (-not (Test-Path -LiteralPath $RegistryPath)) { return $false }
    $existing = Get-ItemProperty -Path $RegistryPath -Name $ValueName -ErrorAction SilentlyContinue
    if ($null -eq $existing) { return $false }
    Remove-ItemProperty -Path $RegistryPath -Name $ValueName -ErrorAction Stop
    return $true
}

function Stop-TrayIndicatorProcess {
    param([Parameter(Mandatory = $true)][string]$TrayExePath)
    if ([string]::IsNullOrWhiteSpace($TrayExePath)) { return 0 }
    $expected = [IO.Path]::GetFullPath($TrayExePath)
    $stopped = 0
    try {
        $processes = @(Get-CimInstance -ClassName Win32_Process -Filter "Name='PFMonitor.Tray.exe'" -ErrorAction SilentlyContinue)
        foreach ($process in $processes) {
            $exe = ''
            if ($process.PSObject.Properties['ExecutablePath'] -and $null -ne $process.ExecutablePath) {
                $exe = [string]$process.ExecutablePath
            }
            if ([string]::IsNullOrWhiteSpace($exe)) { continue }
            try {
                if ([IO.Path]::GetFullPath($exe) -ieq $expected) {
                    $processId = [int]$process.ProcessId
                    Stop-Process -Id $processId -Force -ErrorAction Stop
                    try { Wait-Process -Id $processId -Timeout 5 -ErrorAction SilentlyContinue } catch { }
                    $stopped++
                }
            }
            catch { }
        }
    }
    catch { }
    return $stopped
}

function New-FirewallRuleParameters {
    param(
        [Parameter(Mandatory = $true)][int]$Port,
        [Parameter(Mandatory = $true)][string]$ProgramPath,
        [Parameter(Mandatory = $true)][string]$ListenAddress,
        [Parameter(Mandatory = $true)][string]$PanelIp
    )
    return @{
        Name = $script:FirewallRuleName
        DisplayName = "HomeCanvas Pc Stats HTTPS (TCP $Port)"
        Direction = 'Inbound'
        Action = 'Allow'
        Protocol = 'TCP'
        LocalPort = [string]$Port
        Program = $ProgramPath
        Profile = 'Private'
        LocalAddress = $ListenAddress
        RemoteAddress = $PanelIp
        EdgeTraversalPolicy = 'Block'
        Enabled = 'True'
    }
}
