# Verifica post-installazione dell'host HomeCanvasPcStats (issue #23).
# Controlla servizio, regola firewall, certificati/CA e GET /v1/health via HTTPS
# con verifica TLS ancorata alla CA locale e al certificato server installato.
# Nessun token viene stampato o salvato.

function Get-InstalledHostConfiguration {
    param([Parameter(Mandatory = $true)][string]$DataDirectory)

    $configPath = Join-Path $DataDirectory 'config.json'
    if (-not [IO.File]::Exists($configPath)) {
        throw "Configurazione non trovata: $configPath. Eseguire install.ps1 per installare il servizio."
    }
    try {
        $config = [IO.File]::ReadAllText($configPath) | ConvertFrom-Json
    }
    catch {
        throw "config.json non valido in ${DataDirectory}: rieseguire install.ps1."
    }
    $listenAddress = ''
    $port = 0
    $tokenRequired = $false
    if ($config.PSObject.Properties['listenAddress']) { $listenAddress = [string]$config.listenAddress }
    if ($config.PSObject.Properties['port']) { $port = [int]$config.port }
    if ($config.PSObject.Properties['tokenRequired']) { $tokenRequired = [bool]$config.tokenRequired }
    if (-not (Test-PrivateIPv4 $listenAddress)) {
        throw "listenAddress non valido in config.json: eseguire install.ps1 -ListenAddress <IP privato>."
    }
    if ($port -lt 1 -or $port -gt 65535) {
        throw 'port non valida in config.json: eseguire install.ps1.'
    }
    return [pscustomobject]@{
        ListenAddress = $listenAddress.Trim()
        Port = $port
        TokenRequired = $tokenRequired
    }
}

function Get-InstallState {
    param([Parameter(Mandatory = $true)][string]$DataDirectory)

    $statePath = Join-Path $DataDirectory 'install.json'
    if (-not [IO.File]::Exists($statePath)) { return $null }
    try {
        return [IO.File]::ReadAllText($statePath) | ConvertFrom-Json
    }
    catch {
        return $null
    }
}

function Get-FirewallRuleCheck {
    param(
        [Parameter(Mandatory = $true)][string]$RuleName,
        [Parameter(Mandatory = $true)][int]$Port,
        [Parameter(Mandatory = $true)][string]$ProgramPath,
        [Parameter(Mandatory = $true)][string]$ListenAddress,
        [Parameter(Mandatory = $true)][string]$PanelIp
    )

    $problems = New-Object System.Collections.Generic.List[string]
    $rules = @(Get-NetFirewallRule -Name $RuleName -ErrorAction SilentlyContinue)
    if ($rules.Count -eq 0) {
        $problems.Add(("Regola firewall '{0}' assente. Eseguire install.ps1 -PanelIp {1} -ListenAddress {2} -Port {3}." -f $RuleName, $PanelIp, $ListenAddress, $Port))
        return [pscustomobject]@{ Ok = $false; Problems = $problems.ToArray() }
    }
    if ($rules.Count -gt 1) {
        $problems.Add(("Trovate {0} regole firewall con nome '{1}': rimuovere i duplicati e rieseguire install.ps1." -f $rules.Count, $RuleName))
        return [pscustomobject]@{ Ok = $false; Problems = $problems.ToArray() }
    }

    $rule = $rules[0]
    $portFilter = @($rule | Get-NetFirewallPortFilter | Select-Object -First 1)
    $addressFilter = @($rule | Get-NetFirewallAddressFilter | Select-Object -First 1)
    $applicationFilter = @($rule | Get-NetFirewallApplicationFilter | Select-Object -First 1)

    $normalize = {
        param($Value)
        if ($null -eq $Value) { return '' }
        return (@($Value | ForEach-Object { ([string]$_).Trim() }) -join ',')
    }
    $ruleProfile = & $normalize ([string]$rule.Profile)
    $ruleEnabled = & $normalize ([string]$rule.Enabled)
    $ruleDirection = & $normalize ([string]$rule.Direction)
    $ruleAction = & $normalize ([string]$rule.Action)
    $edgeTraversal = ''
    if ($rule.PSObject.Properties['EdgeTraversalPolicy']) {
        $edgeTraversal = & $normalize ([string]$rule.EdgeTraversalPolicy)
    }

    if ($ruleEnabled -ine 'True') { $problems.Add(("Regola firewall '{0}' non abilitata (Enabled={1})." -f $RuleName, $ruleEnabled)) }
    if ($ruleDirection -ine 'Inbound') { $problems.Add(("Regola firewall '{0}' con direzione inattesa ({1})." -f $RuleName, $ruleDirection)) }
    if ($ruleAction -ine 'Allow') { $problems.Add(("Regola firewall '{0}' con azione inattesa ({1})." -f $RuleName, $ruleAction)) }
    if ($ruleProfile -ine 'Private') { $problems.Add(("Regola firewall '{0}' non limitata al profilo Private ({1})." -f $RuleName, $ruleProfile)) }
    if ($edgeTraversal -and $edgeTraversal -ine 'Block') { $problems.Add(("Regola firewall '{0}' consente edge traversal ({1})." -f $RuleName, $edgeTraversal)) }

    $protocol = ''
    $localPort = ''
    if ($portFilter.Count -gt 0) {
        $protocol = & $normalize ([string]$portFilter[0].Protocol)
        $localPort = & $normalize ($portFilter[0].LocalPort)
    }
    if ($protocol -ine 'TCP' -or $localPort -ne [string]$Port) {
        $problems.Add(("Regola firewall '{0}': atteso TCP/{1}, trovato {2}/{3}." -f $RuleName, $Port, $protocol, $localPort))
    }

    $localAddress = ''
    $remoteAddress = ''
    if ($addressFilter.Count -gt 0) {
        $localAddress = & $normalize ($addressFilter[0].LocalAddress)
        $remoteAddress = & $normalize ($addressFilter[0].RemoteAddress)
    }
    if ($localAddress -ine $ListenAddress) {
        $problems.Add(("Regola firewall '{0}': LocalAddress atteso {1}, trovato {2}." -f $RuleName, $ListenAddress, $localAddress))
    }
    if ($remoteAddress -ne $PanelIp) {
        $problems.Add(("Regola firewall '{0}': IP del pannello atteso {1}, trovato {2}. Se l'IP del pannello e' cambiato, rieseguire install.ps1 -PanelIp {1} -ListenAddress {3} -Port {4}." -f $RuleName, $PanelIp, $remoteAddress, $ListenAddress, $Port))
    }

    $program = ''
    if ($applicationFilter.Count -gt 0) {
        $program = & $normalize ([string]$applicationFilter[0].Program)
    }
    if ($program -ine [IO.Path]::GetFullPath($ProgramPath)) {
        $problems.Add(("Regola firewall '{0}': programma atteso {1}, trovato {2}." -f $RuleName, [IO.Path]::GetFullPath($ProgramPath), $program))
    }

    if ($problems.Count -gt 0) {
        $problems.Add(("Ricreare la regola con: install.ps1 -PanelIp {0} -ListenAddress {1} -Port {2}" -f $PanelIp, $ListenAddress, $Port))
    }
    return [pscustomobject]@{
        Ok = ($problems.Count -eq 0)
        Problems = $problems.ToArray()
        Description = ("Regola firewall '{0}' ristretta a TCP/{1}, profilo Private, {2}, IP pannello {3}." -f $RuleName, $Port, $ListenAddress, $PanelIp)
    }
}

function Get-HostServiceCheck {
    param([Parameter(Mandatory = $true)][string]$ExecutablePath)

    $problems = New-Object System.Collections.Generic.List[string]
    $service = Get-CimInstance -ClassName Win32_Service -Filter "Name='$($script:ServiceName)'" -ErrorAction SilentlyContinue
    if ($null -eq $service) {
        $problems.Add(("Servizio Windows '{0}' non installato. Eseguire install.ps1 come amministratore." -f $script:ServiceName))
        return [pscustomobject]@{ Ok = $false; Problems = $problems.ToArray(); Description = '' }
    }
    if ([string]$service.State -ne 'Running') {
        $problems.Add(("Servizio Windows '{0}' non in esecuzione (stato: {1}). Avviarlo con Start-Service {0} oppure rieseguire install.ps1." -f $script:ServiceName, $service.State))
    }
    $serviceExe = Get-ExecutableFromServicePath -PathName ([string]$service.PathName)
    if ($null -eq $serviceExe -or [IO.Path]::GetFullPath($serviceExe) -ine [IO.Path]::GetFullPath($ExecutablePath)) {
        $problems.Add(("Servizio Windows '{0}' punta a un eseguibile inatteso ({1}); atteso {2}. Rieseguire install.ps1." -f $script:ServiceName, $service.PathName, $ExecutablePath))
    }
    if ([string]$service.StartName -ine $script:ServiceAccount) {
        $problems.Add(("Servizio Windows '{0}' usa un account inatteso ({1}); atteso {2}. Rieseguire install.ps1." -f $script:ServiceName, $service.StartName, $script:ServiceAccount))
    }
    return [pscustomobject]@{
        Ok = ($problems.Count -eq 0)
        Problems = $problems.ToArray()
        Description = ("Servizio Windows '{0}' in esecuzione con account {1}." -f $script:ServiceName, $script:ServiceAccount)
    }
}

function Invoke-HostHealthRequest {
    param(
        [Parameter(Mandatory = $true)][string]$ListenAddress,
        [Parameter(Mandatory = $true)][int]$Port,
        [Parameter(Mandatory = $true)][string]$CaCertificatePath,
        [Parameter(Mandatory = $true)][string]$ExpectedServerCertificatePath,
        [AllowNull()][string]$Token,
        [Parameter(Mandatory = $true)][bool]$TokenRequired,
        [int]$TimeoutMilliseconds = 5000
    )

    Initialize-InstallerCertificateHelper
    if (-not [IO.File]::Exists($CaCertificatePath)) {
        return [pscustomobject]@{ Ok = $false; Reason = ("Certificato pubblico CA mancante ({0}): eseguire install.ps1." -f $CaCertificatePath); Summary = '' }
    }
    if (-not [IO.File]::Exists($ExpectedServerCertificatePath)) {
        return [pscustomobject]@{ Ok = $false; Reason = ("Certificato server mancante ({0}): eseguire install.ps1." -f $ExpectedServerCertificatePath); Summary = '' }
    }

    $caPem = [IO.File]::ReadAllText($CaCertificatePath)
    $expectedServerPem = [IO.File]::ReadAllText($ExpectedServerCertificatePath)
    $caValidation = [HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate(
        $expectedServerPem,
        $null,
        $caPem,
        $ListenAddress,
        [DateTimeOffset]::UtcNow)
    if (-not [string]::IsNullOrEmpty($caValidation)) {
        return [pscustomobject]@{ Ok = $false; Reason = ("Certificati locali non validi: {0}. Eseguire install.ps1 -RenewCertificate oppure -RotateCa." -f $caValidation); Summary = '' }
    }
    $expectedServerSha = [HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateSha256($expectedServerPem)

    $script:pfVerifyCaPem = $caPem
    $script:pfVerifyListenAddress = $ListenAddress
    $script:pfVerifyExpectedServerSha = $expectedServerSha
    $script:pfVerifyTlsError = $null
    $callback = [System.Net.Security.RemoteCertificateValidationCallback]{
        param($sender, $certificate, $chain, $policyErrors)
        try {
            if ($null -eq $certificate) {
                $script:pfVerifyTlsError = 'nessun certificato presentato dal listener'
                return $false
            }
            $remote = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($certificate)
            try {
                $remotePem = [HomeCanvasPcStats.Installer.CertificateHelper]::ExportCertificatePem($remote.RawData)
                $remoteSha = [HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateSha256($remotePem)
                if ($remoteSha -ne $script:pfVerifyExpectedServerSha) {
                    $script:pfVerifyTlsError = 'il certificato presentato dal listener non coincide con server.crt installato'
                    return $false
                }
                $validation = [HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate(
                    $remotePem,
                    $null,
                    $script:pfVerifyCaPem,
                    $script:pfVerifyListenAddress,
                    [DateTimeOffset]::UtcNow)
                if (-not [string]::IsNullOrEmpty($validation)) {
                    $script:pfVerifyTlsError = $validation
                    return $false
                }
                return $true
            }
            finally {
                $remote.Dispose()
            }
        }
        catch {
            $script:pfVerifyTlsError = "errore di validazione TLS: $($_.Exception.Message)"
            return $false
        }
    }

    $tcp = $null
    $ssl = $null
    try {
        $tcp = New-Object System.Net.Sockets.TcpClient
        try {
            $async = $tcp.BeginConnect($ListenAddress, $Port, $null, $null)
            if (-not $async.AsyncWaitHandle.WaitOne($TimeoutMilliseconds)) {
                return [pscustomobject]@{
                    Ok = $false
                    Reason = ("Connessione a {0}:{1} scaduta. Verificare che il servizio sia in esecuzione, che l'IP del PC sia {0} e che il firewall consenta l'IP del pannello." -f $ListenAddress, $Port)
                    Summary = ''
                }
            }
            $tcp.EndConnect($async)
        }
        catch {
            return [pscustomobject]@{
                Ok = $false
                Reason = ("Listener HTTPS non raggiungibile su {0}:{1} ({2}). Verificare servizio e regola firewall." -f $ListenAddress, $Port, $_.Exception.Message)
                Summary = ''
            }
        }
        $tcp.ReceiveTimeout = $TimeoutMilliseconds
        $tcp.SendTimeout = $TimeoutMilliseconds

        $ssl = New-Object System.Net.Security.SslStream($tcp.GetStream(), $false, $callback)
        try {
            $protocols = [Security.Authentication.SslProtocols]::Tls12 -bor [Security.Authentication.SslProtocols]::Tls13
            $ssl.AuthenticateAsClient($ListenAddress, $null, $protocols, $false)
        }
        catch {
            $tlsDetail = if (-not [string]::IsNullOrEmpty($script:pfVerifyTlsError)) { $script:pfVerifyTlsError } else { $_.Exception.Message }
            return [pscustomobject]@{
                Ok = $false
                Reason = ("Verifica TLS fallita su {0}:{1}: {2}. Verificare SAN IP del certificato server, scadenze e CA pubblica." -f $ListenAddress, $Port, $tlsDetail)
                Summary = ''
            }
        }

        $tokenSupplied = -not [string]::IsNullOrEmpty($Token)
        $requestBuilder = "GET /v1/health HTTP/1.1`r`nHost: {0}:{1}`r`nAccept: application/json`r`nConnection: close`r`n" -f $ListenAddress, $Port
        if ($tokenSupplied) {
            $requestBuilder += "Authorization: Bearer $Token`r`n"
        }
        $requestText = $requestBuilder + "`r`n"
        $requestBytes = [Text.Encoding]::ASCII.GetBytes($requestText)
        try {
            $ssl.Write($requestBytes, 0, $requestBytes.Length)
            $ssl.Flush()
            $ssl.ReadTimeout = $TimeoutMilliseconds
            $buffer = New-Object byte[] 4096
            $memory = New-Object IO.MemoryStream
            while ($true) {
                $read = $ssl.Read($buffer, 0, $buffer.Length)
                if ($read -le 0) { break }
                $memory.Write($buffer, 0, $read)
                if ($memory.Length -gt 65536) { break }
            }
            $responseText = [Text.Encoding]::UTF8.GetString($memory.ToArray())
        }
        catch {
            return [pscustomobject]@{
                Ok = $false
                Reason = ("Lettura risposta HTTPS da {0}:{1} non riuscita: {2}" -f $ListenAddress, $Port, $_.Exception.Message)
                Summary = ''
            }
        }

        $separatorMatch = [regex]::Match($responseText, "`r?`n`r?`n")
        if (-not $separatorMatch.Success) {
            return [pscustomobject]@{ Ok = $false; Reason = 'Risposta HTTP vuota o malformata da /v1/health.'; Summary = '' }
        }
        $headerText = $responseText.Substring(0, $separatorMatch.Index)
        $body = $responseText.Substring($separatorMatch.Index + $separatorMatch.Length)
        $headerLines = $headerText -split "`r?`n"
        $statusMatch = [regex]::Match($headerLines[0], '^HTTP/1\.[01]\s+(\d{3})')
        if (-not $statusMatch.Success) {
            return [pscustomobject]@{ Ok = $false; Reason = 'Status line HTTP non valida da /v1/health.'; Summary = '' }
        }
        $statusCode = [int]$statusMatch.Groups[1].Value
        $headers = @{}
        for ($i = 1; $i -lt $headerLines.Count; $i++) {
            $line = $headerLines[$i]
            $colon = $line.IndexOf(':')
            if ($colon -gt 0) {
                $name = $line.Substring(0, $colon).Trim().ToLowerInvariant()
                $value = $line.Substring($colon + 1).Trim()
                if ($headers.ContainsKey($name)) { $headers[$name] = $headers[$name] + ', ' + $value } else { $headers[$name] = $value }
            }
        }

        $summaryPrefix = "GET /v1/health su https://{0}:{1} con verifica TLS e CA" -f $ListenAddress, $Port
        if ($TokenRequired) {
            if ($tokenSupplied) {
                if ($statusCode -ne 200) {
                    if ($statusCode -eq 401) {
                        return [pscustomobject]@{ Ok = $false; Reason = 'Token rifiutato (401) da /v1/health: aggiornare l''opzione token nel widget (o ruotare il token) e rieseguire la verifica.'; Summary = '' }
                    }
                    return [pscustomobject]@{ Ok = $false; Reason = ("{0}: atteso HTTP 200 con token, ricevuto {1}." -f $summaryPrefix, $statusCode); Summary = '' }
                }
                $bodyCheck = Test-HealthResponseBody -Body $body
                if (-not $bodyCheck.Ok) {
                    return [pscustomobject]@{ Ok = $false; Reason = ("$summaryPrefix`: $($bodyCheck.Reason)"); Summary = '' }
                }
                return [pscustomobject]@{ Ok = $true; Reason = ''; Summary = ("{0}: HTTP 200, token accettato, versione {1}." -f $summaryPrefix, $bodyCheck.Version) }
            }
            if ($statusCode -ne 401) {
                return [pscustomobject]@{ Ok = $false; Reason = ("{0}: configurazione con token richiesto ma senza token inviato ha ricevuto HTTP {1} invece di 401." -f $summaryPrefix, $statusCode); Summary = '' }
            }
            $wwwAuthenticate = ''
            if ($headers.ContainsKey('www-authenticate')) { $wwwAuthenticate = [string]$headers['www-authenticate'] }
            if ($wwwAuthenticate -notmatch 'Bearer') {
                return [pscustomobject]@{ Ok = $false; Reason = ("{0}: 401 senza WWW-Authenticate Bearer." -f $summaryPrefix); Summary = '' }
            }
            return [pscustomobject]@{ Ok = $true; Reason = ''; Summary = ("{0}: HTTP 401 atteso senza token, autenticazione Bearer attiva (token non disponibile in questa verifica)." -f $summaryPrefix) }
        }

        if ($statusCode -ne 200) {
            return [pscustomobject]@{ Ok = $false; Reason = ("{0}: atteso HTTP 200, ricevuto {1}." -f $summaryPrefix, $statusCode); Summary = '' }
        }
        $bodyCheck = Test-HealthResponseBody -Body $body
        if (-not $bodyCheck.Ok) {
            return [pscustomobject]@{ Ok = $false; Reason = ("$summaryPrefix`: $($bodyCheck.Reason)"); Summary = '' }
        }
        return [pscustomobject]@{ Ok = $true; Reason = ''; Summary = ("{0}: HTTP 200, versione {1}." -f $summaryPrefix, $bodyCheck.Version) }
    }
    finally {
        $script:pfVerifyCaPem = $null
        $script:pfVerifyExpectedServerSha = $null
        $script:pfVerifyListenAddress = $null
        $script:pfVerifyTlsError = $null
        if ($null -ne $ssl) { $ssl.Dispose() }
        if ($null -ne $tcp) { $tcp.Close() }
    }
}

function Test-HealthResponseBody {
    param([AllowEmptyString()][string]$Body)
    try {
        $json = $Body | ConvertFrom-Json
    }
    catch {
        return [pscustomobject]@{ Ok = $false; Reason = 'corpo JSON di /v1/health non valido.'; Version = '' }
    }
    if (-not $json.PSObject.Properties['status'] -or [string]$json.status -ne 'ok') {
        return [pscustomobject]@{ Ok = $false; Reason = 'status di /v1/health inatteso.'; Version = '' }
    }
    if (-not $json.PSObject.Properties['version'] -or [string]::IsNullOrWhiteSpace([string]$json.version)) {
        return [pscustomobject]@{ Ok = $false; Reason = 'version mancante in /v1/health.'; Version = '' }
    }
    return [pscustomobject]@{ Ok = $true; Reason = ''; Version = [string]$json.version }
}

function Invoke-PostInstallVerification {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)][string]$DataDirectory,
        [Parameter(Mandatory = $true)][string]$InstallDirectory,
        [string]$PanelIp,
        [string]$ListenAddress,
        [int]$Port = 0,
        [AllowNull()][string]$Token,
        [switch]$QuietSuccess
    )

    Initialize-InstallerCertificateHelper
    $config = Get-InstalledHostConfiguration -DataDirectory $DataDirectory
    $state = Get-InstallState -DataDirectory $DataDirectory
    $failures = New-Object System.Collections.Generic.List[string]

    $expectedListen = $config.ListenAddress
    if (-not [string]::IsNullOrWhiteSpace($ListenAddress)) {
        if ($ListenAddress.Trim() -ine $config.ListenAddress) {
            $failures.Add(("ListenAddress indicato ({0}) diverso da config.json ({1}). Rieseguire install.ps1 -ListenAddress {0}." -f $ListenAddress.Trim(), $config.ListenAddress))
        }
        else {
            $expectedListen = $ListenAddress.Trim()
        }
    }
    $expectedPort = $config.Port
    if ($Port -gt 0) {
        if ($Port -ne $config.Port) {
            $failures.Add(("Porta indicata ({0}) diversa da config.json ({1}). Rieseguire install.ps1 -Port {0}." -f $Port, $config.Port))
        }
        else {
            $expectedPort = $Port
        }
    }

    $statePanelIp = ''
    $managedCa = $true
    $stateCaExportPath = ''
    if ($null -ne $state) {
        if ($state.PSObject.Properties['panelIp']) { $statePanelIp = [string]$state.panelIp }
        if ($state.PSObject.Properties['managedCa']) { $managedCa = [bool]$state.managedCa }
        if ($state.PSObject.Properties['caExportPath']) { $stateCaExportPath = [string]$state.caExportPath }
    }
    $expectedPanel = $PanelIp
    if ([string]::IsNullOrWhiteSpace($expectedPanel)) { $expectedPanel = $statePanelIp }
    if ([string]::IsNullOrWhiteSpace($expectedPanel) -or -not (Test-PrivateIPv4 $expectedPanel)) {
        throw 'PanelIp non indicato o non valido e install.json assente: eseguire install.ps1 -Verify -PanelIp <IP privato del pannello>.'
    }
    $expectedPanel = $expectedPanel.Trim()

    $exePath = Join-Path $InstallDirectory 'HomeCanvasPcStats.exe'
    $serviceCheck = Get-HostServiceCheck -ExecutablePath $exePath
    if ($serviceCheck.Ok) {
        if (-not $QuietSuccess) { Write-Output ("[OK] " + $serviceCheck.Description) }
    }
    else {
        foreach ($problem in $serviceCheck.Problems) { $failures.Add($problem) }
        if (-not $QuietSuccess) { foreach ($problem in $serviceCheck.Problems) { Write-Output ("[FAIL] " + $problem) } }
    }

    $firewallCheck = Get-FirewallRuleCheck -RuleName $script:FirewallRuleName -Port $expectedPort -ProgramPath $exePath -ListenAddress $expectedListen -PanelIp $expectedPanel
    if ($firewallCheck.Ok) {
        if (-not $QuietSuccess) { Write-Output ("[OK] " + $firewallCheck.Description) }
    }
    else {
        foreach ($problem in $firewallCheck.Problems) { $failures.Add($problem) }
        if (-not $QuietSuccess) { foreach ($problem in $firewallCheck.Problems) { Write-Output ("[FAIL] " + $problem) } }
    }

    $pawnIoCheck = Get-PawnIoAclCheck
    if ($pawnIoCheck.Status -eq 'ok') {
        if (-not $QuietSuccess) { Write-Output ("[OK] " + $pawnIoCheck.Description) }
    }
    elseif ($pawnIoCheck.Status -eq 'warning') {
        if (-not $QuietSuccess) { Write-Output ("[WARN] " + $pawnIoCheck.Description) }
    }
    else {
        $problems = @($pawnIoCheck.Problems)
        if ($problems.Count -eq 0) { $problems = @("ACL del device PawnIO non verificata: eseguire install.ps1 come amministratore.") }
        foreach ($problem in $problems) {
            $failures.Add($problem)
            if (-not $QuietSuccess) { Write-Output ("[FAIL] " + $problem) }
        }
    }

    $caPath = Join-Path $DataDirectory $script:CaCertificateFileName
    $serverCertPath = Join-Path $DataDirectory 'server.crt'
    $serverKeyPath = Join-Path $DataDirectory 'server.key'
    $certificatesOk = $false
    if ($managedCa) {
        if (-not [IO.File]::Exists($caPath) -or -not [IO.File]::Exists($serverCertPath) -or -not [IO.File]::Exists($serverKeyPath)) {
            $problem = ("File certificati/CA mancanti in {0}: eseguire install.ps1." -f $DataDirectory)
            $failures.Add($problem)
            if (-not $QuietSuccess) { Write-Output ("[FAIL] " + $problem) }
        }
        else {
            try {
                $caPem = [IO.File]::ReadAllText($caPath)
                $serverPem = [IO.File]::ReadAllText($serverCertPath)
                $serverKeyPem = [IO.File]::ReadAllText($serverKeyPath)
                $validation = [HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate(
                    $serverPem, $serverKeyPem, $caPem, $expectedListen, [DateTimeOffset]::UtcNow)
                if (-not [string]::IsNullOrEmpty($validation)) {
                    throw $validation
                }
                $certificatesOk = $true
            }
            catch {
                $problem = ("Certificati locali non validi: {0}. Eseguire install.ps1 -RenewCertificate oppure -RotateCa." -f $_.Exception.Message)
                $failures.Add($problem)
                if (-not $QuietSuccess) { Write-Output ("[FAIL] " + $problem) }
            }
        }

        $exportPath = $caPath
        if (-not [string]::IsNullOrWhiteSpace($stateCaExportPath)) { $exportPath = $stateCaExportPath }
        if (-not [IO.File]::Exists($exportPath)) {
            $problem = ("Certificato pubblico CA esportato mancante in {0}: rieseguire install.ps1 (o indicare -ExportCaTo)." -f $exportPath)
            $failures.Add($problem)
            if (-not $QuietSuccess) { Write-Output ("[FAIL] " + $problem) }
        }
        elseif ([IO.File]::Exists($caPath)) {
            $exportText = [IO.File]::ReadAllText($exportPath)
            $caText = [IO.File]::ReadAllText($caPath)
            if ($exportText -ne $caText) {
                $problem = ("Il certificato pubblico CA esportato ({0}) non coincide con ca.crt: rieseguire install.ps1." -f $exportPath)
                $failures.Add($problem)
                if (-not $QuietSuccess) { Write-Output ("[FAIL] " + $problem) }
            }
            elseif ($exportText -match 'PRIVATE KEY') {
                $problem = ("Il file CA esportato ({0}) contiene una chiave privata: sostituirlo con il solo certificato pubblico." -f $exportPath)
                $failures.Add($problem)
                if (-not $QuietSuccess) { Write-Output ("[FAIL] " + $problem) }
            }
        }
        if ($certificatesOk) {
            if (-not $QuietSuccess) {
                Write-Output ("[OK] Certificati locali validi per {0}; CA pubblica in {1}." -f $expectedListen, $caPath)
            }
        }
    }

    if ($managedCa -and [IO.File]::Exists($caPath) -and [IO.File]::Exists($serverCertPath)) {
        $health = Invoke-HostHealthRequest `
            -ListenAddress $expectedListen `
            -Port $expectedPort `
            -CaCertificatePath $caPath `
            -ExpectedServerCertificatePath $serverCertPath `
            -Token $Token `
            -TokenRequired $config.TokenRequired
        if ($health.Ok) {
            if (-not $QuietSuccess) { Write-Output ("[OK] " + $health.Summary) }
        }
        else {
            $failures.Add($health.Reason)
            if (-not $QuietSuccess) { Write-Output ("[FAIL] " + $health.Reason) }
        }
    }

    if ($failures.Count -gt 0) {
        $message = 'Verifica post-installazione non riuscita:' + [Environment]::NewLine + ' - ' + ($failures.ToArray() -join ([Environment]::NewLine + ' - '))
        throw $message
    }
    if (-not $QuietSuccess) {
        Write-Output 'Verifica post-installazione completata: OK.'
    }
}
