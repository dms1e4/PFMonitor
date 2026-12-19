# Gestione della security descriptor del device PawnIO per la temperatura CPU (issue #22).
# La modifica e' una deroga esplicita e limitata: il servizio resta non amministratore,
# ma il solo SID del service account virtuale ottiene accesso al device oltre a
# SYSTEM e Administrators. Nessuna ACE per Users, Everyone, Authenticated Users o INTERACTIVE.
# Solo ASCII per compatibilita' con Windows PowerShell 5.1.

$script:PawnIoDeviceInstanceId = 'ROOT\PAWNIO\0000'
$script:PawnIoDeviceRegistryPath = 'HKLM:\SYSTEM\CurrentControlSet\Enum\ROOT\PAWNIO\0000'
$script:PawnIoDefaultSddl = 'D:P(A;;GA;;;SY)(A;;GA;;;BA)'
$script:PawnIoForbiddenSids = @('S-1-5-32-545', 'S-1-1-0', 'S-1-5-11', 'S-1-5-4')

$script:InstallerPawnIoHelperSource = @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace HomeCanvasPcStats.Installer
{
    public static class PawnIoAclHelper
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(
            string stringSecurityDescriptor,
            uint stringSdRevision,
            out IntPtr securityDescriptor,
            out uint securityDescriptorSize);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr hMem);

        public static byte[] SddlToSecurityDescriptorBytes(string sddl)
        {
            if (String.IsNullOrWhiteSpace(sddl)) throw new ArgumentException("SDDL vuoto.");
            IntPtr descriptor;
            uint size;
            if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, 1, out descriptor, out size))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Conversione SDDL non riuscita.");
            try
            {
                if (size == 0 || size > 65536)
                    throw new InvalidOperationException("Dimensione security descriptor non valida.");
                byte[] bytes = new byte[size];
                Marshal.Copy(descriptor, bytes, 0, (int)size);
                return bytes;
            }
            finally
            {
                LocalFree(descriptor);
            }
        }
    }
}
'@

function Initialize-PawnIoAclHelper {
    $type = [System.Management.Automation.PSTypeName]'HomeCanvasPcStats.Installer.PawnIoAclHelper'
    if ($null -eq $type.Type) {
        Add-Type -TypeDefinition $script:InstallerPawnIoHelperSource -Language CSharp -ErrorAction Stop
    }
}

function Assert-ServiceSid {
    param([Parameter(Mandatory = $true)][AllowEmptyString()][string]$ServiceSid)
    if ($ServiceSid -cnotmatch '^S-1-5-80(?:-\d+){5}$') {
        throw "SID del servizio non valido: $ServiceSid"
    }
}

function New-PawnIoAclSddl {
    param([Parameter(Mandatory = $true)][AllowEmptyString()][string]$ServiceSid)
    Assert-ServiceSid -ServiceSid $ServiceSid
    return ($script:PawnIoDefaultSddl + '(A;;GA;;;' + $ServiceSid + ')')
}

function ConvertFrom-SddlToSecurityDescriptorBytes {
    param([Parameter(Mandatory = $true)][AllowEmptyString()][string]$Sddl)
    Initialize-PawnIoAclHelper
    return [HomeCanvasPcStats.Installer.PawnIoAclHelper]::SddlToSecurityDescriptorBytes($Sddl)
}

function ConvertFrom-SecurityDescriptorBytesToSddl {
    param([Parameter(Mandatory = $true)][AllowEmptyCollection()][byte[]]$Bytes)
    if ($null -eq $Bytes -or $Bytes.Length -lt 20) {
        throw 'Security descriptor binario troppo corto.'
    }
    try {
        $descriptor = New-Object System.Security.AccessControl.RawSecurityDescriptor($Bytes, 0)
        return $descriptor.GetSddlForm([System.Security.AccessControl.AccessControlSections]::Access)
    }
    catch {
        throw "Security descriptor binario non valido: $($_.Exception.Message)"
    }
}

function Test-PawnIoAclSecurityDescriptor {
    param(
        [Parameter(Mandatory = $true)][AllowEmptyCollection()][byte[]]$Bytes,
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$ServiceSid
    )

    $problems = New-Object System.Collections.Generic.List[string]
    Assert-ServiceSid -ServiceSid $ServiceSid
    $expected = New-PawnIoAclSddl -ServiceSid $ServiceSid
    $sddl = ''
    try {
        $descriptor = New-Object System.Security.AccessControl.RawSecurityDescriptor($Bytes, 0)
        $sddl = $descriptor.GetSddlForm([System.Security.AccessControl.AccessControlSections]::Access)
        $acl = $descriptor.DiscretionaryAcl
        if ($null -ne $acl) {
            foreach ($ace in $acl) {
                if ($ace -is [System.Security.AccessControl.KnownAce]) {
                    $ruleSid = $ace.SecurityIdentifier.Value
                    foreach ($forbidden in $script:PawnIoForbiddenSids) {
                        if ($ruleSid -ieq $forbidden) {
                            $problems.Add("ACL PawnIO non valida: contiene una ACE per il SID vietato $forbidden.")
                        }
                    }
                }
            }
        }
    }
    catch {
        $problems.Add("Security descriptor binario non valido: $($_.Exception.Message)")
        return [pscustomobject]@{
            Ok = $false
            Sddl = ''
            Expected = $expected
            Problems = $problems.ToArray()
        }
    }

    if ($sddl -cne $expected) {
        $problems.Add(("ACL PawnIO non conforme: attesa {0}, trovata {1}." -f $expected, $sddl))
    }
    return [pscustomobject]@{
        Ok = ($problems.Count -eq 0)
        Sddl = $sddl
        Expected = $expected
        Problems = $problems.ToArray()
    }
}

function Get-PawnIoDeviceSecurityValue {
    param([string]$RegistryPath = $script:PawnIoDeviceRegistryPath)

    $key = Get-Item -LiteralPath $RegistryPath -ErrorAction SilentlyContinue
    if ($null -eq $key) {
        return [pscustomobject]@{
            Present = $false
            ValuePresent = $false
            Bytes = $null
        }
    }
    $valuePresent = $false
    $bytes = $null
    $names = @($key.GetValueNames())
    if ($names -contains 'Security') {
        $valuePresent = $true
        $raw = $key.GetValue('Security', $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
        if ($raw -is [byte[]]) {
            $bytes = [byte[]]$raw
        }
        else {
            throw 'Il valore Security del device PawnIO non e'' di tipo REG_BINARY.'
        }
    }
    return [pscustomobject]@{
        Present = $true
        ValuePresent = $valuePresent
        Bytes = $bytes
    }
}

function Set-PawnIoDeviceSecurityValue {
    param(
        [Parameter(Mandatory = $true)][byte[]]$Bytes,
        [Parameter(Mandatory = $true)][string]$RegistryPath
    )

    Set-ItemProperty -LiteralPath $RegistryPath -Name 'Security' -Type Binary -Value ([byte[]]$Bytes) -ErrorAction Stop
}

function Set-PawnIoAcl {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$ServiceSid,
        [string]$RegistryPath = $script:PawnIoDeviceRegistryPath
    )

    Assert-ServiceSid -ServiceSid $ServiceSid
    $sddl = New-PawnIoAclSddl -ServiceSid $ServiceSid
    $desiredBytes = ConvertFrom-SddlToSecurityDescriptorBytes -Sddl $sddl
    $state = Get-PawnIoDeviceSecurityValue -RegistryPath $RegistryPath
    if (-not $state.Present) {
        return [pscustomobject]@{
            Status = 'device-missing'
            Changed = $false
            Present = $false
            Sddl = $sddl
        }
    }
    if ($state.ValuePresent) {
        $current = Test-PawnIoAclSecurityDescriptor -Bytes $state.Bytes -ServiceSid $ServiceSid
        if ($current.Ok) {
            return [pscustomobject]@{
                Status = 'unchanged'
                Changed = $false
                Present = $true
                Sddl = $current.Sddl
            }
        }
    }

    Set-PawnIoDeviceSecurityValue -Bytes $desiredBytes -RegistryPath $RegistryPath
    $verifyState = Get-PawnIoDeviceSecurityValue -RegistryPath $RegistryPath
    if (-not $verifyState.Present -or -not $verifyState.ValuePresent) {
        throw 'Scrittura della security descriptor del device PawnIO non verificabile dopo l''applicazione.'
    }
    $verify = Test-PawnIoAclSecurityDescriptor -Bytes $verifyState.Bytes -ServiceSid $ServiceSid
    if (-not $verify.Ok) {
        throw ("Applicazione ACL PawnIO non riuscita: " + ($verify.Problems -join ' '))
    }
    return [pscustomobject]@{
        Status = 'applied'
        Changed = $true
        Present = $true
        Sddl = $verify.Sddl
    }
}

function Restore-PawnIoAcl {
    [CmdletBinding()]
    param([string]$RegistryPath = $script:PawnIoDeviceRegistryPath)

    $defaultBytes = ConvertFrom-SddlToSecurityDescriptorBytes -Sddl $script:PawnIoDefaultSddl
    $state = Get-PawnIoDeviceSecurityValue -RegistryPath $RegistryPath
    if (-not $state.Present) {
        return [pscustomobject]@{
            Status = 'device-missing'
            Changed = $false
            Present = $false
            Sddl = $script:PawnIoDefaultSddl
        }
    }
    if ($state.ValuePresent) {
        try {
            $currentSddl = ConvertFrom-SecurityDescriptorBytesToSddl -Bytes $state.Bytes
        }
        catch {
            $currentSddl = ''
        }
        if ($currentSddl -ceq $script:PawnIoDefaultSddl) {
            return [pscustomobject]@{
                Status = 'unchanged'
                Changed = $false
                Present = $true
                Sddl = $currentSddl
            }
        }
    }

    Set-PawnIoDeviceSecurityValue -Bytes $defaultBytes -RegistryPath $RegistryPath
    $verifyState = Get-PawnIoDeviceSecurityValue -RegistryPath $RegistryPath
    if (-not $verifyState.Present -or -not $verifyState.ValuePresent) {
        throw 'Ripristino della security descriptor del device PawnIO non verificabile.'
    }
    $verifySddl = ConvertFrom-SecurityDescriptorBytesToSddl -Bytes $verifyState.Bytes
    if ($verifySddl -cne $script:PawnIoDefaultSddl) {
        throw ("Ripristino ACL PawnIO non riuscito: attesa {0}, trovata {1}." -f $script:PawnIoDefaultSddl, $verifySddl)
    }
    return [pscustomobject]@{
        Status = 'restored'
        Changed = $true
        Present = $true
        Sddl = $verifySddl
    }
}

function Get-PawnIoAclCheck {
    [CmdletBinding()]
    param(
        [AllowEmptyString()][string]$ServiceSid = '',
        [string]$RegistryPath = $script:PawnIoDeviceRegistryPath
    )

    $problems = New-Object System.Collections.Generic.List[string]
    $state = $null
    try {
        $state = Get-PawnIoDeviceSecurityValue -RegistryPath $RegistryPath
    }
    catch {
        $problems.Add(("Device PawnIO non verificabile: {0}" -f $_.Exception.Message))
        return [pscustomobject]@{
            Status = 'failed'
            Present = $false
            Problems = @($problems.ToArray())
            Description = ''
        }
    }
    if (-not $state.Present) {
        return [pscustomobject]@{
            Status = 'warning'
            Present = $false
            Problems = @()
            Description = "Device PawnIO non rilevato (ROOT\PAWNIO\0000): cpu.temp resta n/d finche' PawnIO non viene installato separatamente con consenso esplicito e install.ps1 non viene rieseguito per applicare l'ACL."
        }
    }

    $sid = $ServiceSid
    if ([string]::IsNullOrWhiteSpace($sid)) {
        try {
            $sidOutput = & sc.exe showsid $script:ServiceName 2>&1 | Out-String
            if ($LASTEXITCODE -ne 0) {
                throw ("sc.exe showsid non riuscito (codice {0})." -f $LASTEXITCODE)
            }
            $sid = Get-ServiceSidFromScOutput -Output $sidOutput
            if ($null -eq $sid) {
                throw 'SID del servizio non trovato nell''output di sc.exe showsid.'
            }
        }
        catch {
            $problems.Add(("Impossibile determinare il SID del servizio {0} per verificare l'ACL PawnIO: {1} Eseguire install.ps1 come amministratore." -f $script:ServiceName, $_.Exception.Message))
            return [pscustomobject]@{
                Status = 'failed'
                Present = $true
                Problems = @($problems.ToArray())
                Description = ''
            }
        }
    }

    if (-not $state.ValuePresent) {
        $problems.Add("Valore Security del device PawnIO assente: eseguire install.ps1 come amministratore per applicare l'ACL ristretta; se cpu.temp resta n/d riavviare il PC.")
        return [pscustomobject]@{
            Status = 'failed'
            Present = $true
            Problems = @($problems.ToArray())
            Description = ''
        }
    }

    $result = Test-PawnIoAclSecurityDescriptor -Bytes $state.Bytes -ServiceSid $sid
    if (-not $result.Ok) {
        foreach ($problem in $result.Problems) {
            $problems.Add(("$problem Eseguire install.ps1 come amministratore per applicare l'ACL ristretta; se cpu.temp resta n/d riavviare il PC."))
        }
        return [pscustomobject]@{
            Status = 'failed'
            Present = $true
            Problems = @($problems.ToArray())
            Description = ''
        }
    }
    return [pscustomobject]@{
        Status = 'ok'
        Present = $true
        Problems = @()
        Description = ("ACL device PawnIO ristretta a SYSTEM, Administrators e account del servizio {0}." -f $sid)
    }
}
