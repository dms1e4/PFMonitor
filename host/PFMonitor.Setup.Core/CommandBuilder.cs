using System.Text;

namespace PFMonitor.Setup.Core;

public sealed record ScriptArgument(string Name, string? Value);

public sealed record PowerShellScriptCall(string ScriptPath, IReadOnlyList<ScriptArgument> Arguments);

public sealed record ProcessCommand(string FileName, IReadOnlyList<string> Arguments);

public sealed record PanelCaCommands(
    string CaCertificatePath,
    string PanelCaScriptPath,
    string PanelIp,
    string PanelUser,
    string ScpCaCommand,
    string ScpScriptCommand,
    string SshCommand,
    string SshTtyCommand,
    string CopyableText,
    string ConsoleScriptContent);

/// <summary>
/// Costruisce i comandi per riusare gli script testati (install.ps1, uninstall.ps1, -Verify,
/// --rotate-token, pnputil/Restart-Service) e i comandi scp/ssh del Pi, senza duplicare la logica
/// di sicurezza e senza mai passare token o password sulla riga di comando.
/// </summary>
public static class CommandBuilder
{
    public const string RemoteCaPath = "/tmp/pfmonitor-ca.crt";
    public const string RemoteScriptPath = "/tmp/install-panel-ca.sh";
    public const string ServiceName = "HomeCanvasPcStats";
    public const string PawnIoDeviceInstanceId = @"ROOT\PAWNIO\0000";

    private static readonly string[] ForbiddenCaNames =
    {
        "ca.key", "server.key", "server.crt", "config.json", "token.json", "install.json",
    };

    public static PowerShellScriptCall BuildInstall(SetupPaths paths, WizardInput input)
    {
        var normalized = RequireValidInput(input);
        var args = BaseInstallArguments(normalized);
        if (normalized.GenerateToken)
            args.Add(new ScriptArgument("-GenerateToken", null));
        return new PowerShellScriptCall(paths.InstallScript, args);
    }

    public static PowerShellScriptCall BuildVerify(SetupPaths paths, WizardInput input)
    {
        var normalized = RequireValidInput(input);
        return new PowerShellScriptCall(paths.InstallScript, new[]
        {
            new ScriptArgument("-Verify", null),
            new ScriptArgument("-PanelIp", normalized.PanelIp),
            new ScriptArgument("-ListenAddress", normalized.ListenAddress),
            new ScriptArgument("-Port", normalized.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        });
    }

    public static PowerShellScriptCall BuildRenewCertificate(SetupPaths paths, WizardInput input)
    {
        var normalized = RequireValidInput(input);
        var args = BaseInstallArguments(normalized);
        args.Add(new ScriptArgument("-RenewCertificate", null));
        return new PowerShellScriptCall(paths.InstallScript, args);
    }

    public static PowerShellScriptCall BuildRotateCa(SetupPaths paths, WizardInput input)
    {
        var normalized = RequireValidInput(input);
        var args = BaseInstallArguments(normalized);
        args.Add(new ScriptArgument("-RotateCa", null));
        return new PowerShellScriptCall(paths.InstallScript, args);
    }

    public static PowerShellScriptCall BuildUninstall(SetupPaths paths, bool removeData)
    {
        var args = new List<ScriptArgument>();
        if (removeData)
            args.Add(new ScriptArgument("-RemoveData", null));
        return new PowerShellScriptCall(paths.UninstallScript, args);
    }

    public static ProcessCommand BuildRotateToken(string installedHostExePath)
    {
        if (string.IsNullOrWhiteSpace(installedHostExePath))
            throw new ArgumentException("Percorso dell'eseguibile installato mancante.", nameof(installedHostExePath));
        ValidatePathText(installedHostExePath, nameof(installedHostExePath));
        return new ProcessCommand(installedHostExePath, new[] { "--rotate-token" });
    }

    public static ProcessCommand BuildRestartPawnIoDevice()
        => new("pnputil.exe", new[] { "/restart-device", PawnIoDeviceInstanceId });

    public static ProcessCommand BuildRestartService()
    {
        var command = CommandBuilder.BuildInlinePowerShellCommand("Restart-Service -Name 'HomeCanvasPcStats' -ErrorAction Stop");
        return new("powershell.exe", new[]
        {
            "-NoProfile",
            "-NonInteractive",
            "-Command",
            command,
        });
    }

    public static string BuildScriptWrapperCommand(PowerShellScriptCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        ValidatePathText(call.ScriptPath, nameof(call.ScriptPath));
        var builder = new StringBuilder();
        builder.Append("& { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8; try { & ");
        builder.Append(QuoteLiteral(call.ScriptPath));
        foreach (var argument in call.Arguments)
        {
            if (string.IsNullOrWhiteSpace(argument.Name) || !IsParameterName(argument.Name))
                throw new ArgumentException($"Nome parametro PowerShell non valido: {argument.Name}", nameof(call));
            builder.Append(' ').Append(argument.Name);
            if (argument.Value is not null)
            {
                ValidateValueText(argument.Value);
                builder.Append(' ').Append(QuoteLiteral(argument.Value));
            }
        }
        builder.Append(" } catch { Write-Output ('ERRORE: ' + $_.Exception.Message); exit 1 } }");
        return builder.ToString();
    }

    public static ProcessCommand ToPowerShellProcess(PowerShellScriptCall call)
    {
        var wrapper = BuildScriptWrapperCommand(call);
        return new ProcessCommand("powershell.exe", new[]
        {
            "-NoProfile",
            "-NonInteractive",
            "-ExecutionPolicy",
            "Bypass",
            "-Command",
            wrapper,
        });
    }

    public static string BuildFileInvocationArguments(string scriptPath)
    {
        ValidatePathText(scriptPath, nameof(scriptPath));
        if (scriptPath.Contains('"', StringComparison.Ordinal))
            throw new ArgumentException("Il percorso dello script non può contenere virgolette.", nameof(scriptPath));
        return $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"";
    }

    public static string QuoteLiteral(string value)
    {
        ValidateValueText(value);
        return "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
    }

    public static PanelCaCommands BuildPanelCaCommands(
        string caCertificatePath,
        string panelCaScriptPath,
        string panelIp,
        string panelUser)
    {
        ValidatePathText(caCertificatePath, nameof(caCertificatePath));
        ValidatePathText(panelCaScriptPath, nameof(panelCaScriptPath));
        if (!SetupInputRules.IsPrivateIPv4(panelIp))
            throw new ArgumentException("IP del pannello non valido: deve essere un IPv4 privato.", nameof(panelIp));
        if (!SetupInputRules.IsValidPanelUser(panelUser))
            throw new ArgumentException("Utente SSH del pannello non valido.", nameof(panelUser));

        var caPath = caCertificatePath.Trim();
        var scriptPath = panelCaScriptPath.Trim();
        var caFileName = GetFileNamePortable(caPath);
        foreach (var forbidden in ForbiddenCaNames)
        {
            if (string.Equals(caFileName, forbidden, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"Il percorso CA non può essere {forbidden}: trasferire sul Pi solo il certificato pubblico ca.crt.", nameof(caCertificatePath));
        }
        if (!string.Equals(GetFileNamePortable(scriptPath), "install-panel-ca.sh", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Lo script da trasferire sul Pi deve essere tools/install-panel-ca.sh.", nameof(panelCaScriptPath));

        var ip = panelIp.Trim();
        var user = panelUser.Trim();
        var target = $"{user}@{ip}";
        var caFull = caPath;
        var scriptFull = scriptPath;

        var scpCa = $"scp \"{caFull}\" {target}:{RemoteCaPath}";
        var scpScript = $"scp \"{scriptFull}\" {target}:{RemoteScriptPath}";
        var remoteCommand = $"chmod +x {RemoteScriptPath} && {RemoteScriptPath} {RemoteCaPath}";
        var ssh = $"ssh {target} \"{remoteCommand}\"";
        var sshTty = $"ssh -t {target} \"{remoteCommand}\"";

        var copyable = string.Join(Environment.NewLine, new[]
        {
            scpCa,
            scpScript,
            ssh,
            "# Se sudo chiede la password e il comando remoto non ha un terminale interattivo, usare ssh -t:",
            sshTty,
        });

        var script = BuildPanelCaConsoleScript(caFull, scriptFull, ip, user);

        return new PanelCaCommands(
            caFull,
            scriptFull,
            ip,
            user,
            scpCa,
            scpScript,
            ssh,
            sshTty,
            copyable,
            script);
    }

    public static string BuildPanelCaConsoleScript(string caPath, string scriptPath, string panelIp, string panelUser)
    {
        var target = $"{panelUser}@{panelIp}";
        var remoteCommand = $"chmod +x {RemoteScriptPath} && {RemoteScriptPath} {RemoteCaPath}";
        var builder = new StringBuilder();
        builder.AppendLine("# PFMonitor wizard - installazione CA pubblica sul Pi via OpenSSH (nessun segreto salvato).");
        builder.AppendLine("$ErrorActionPreference = 'Stop'");
        builder.AppendLine("$exitCode = 0");
        builder.AppendLine("try {");
        builder.AppendLine("    Write-Host 'PFMonitor: installazione del solo certificato pubblico ca.crt sul Raspberry Pi.'");
        builder.AppendLine("    Write-Host 'Verranno chieste la password SSH e, se serve, la password sudo. Le password non vengono salvate dal wizard.'");
        builder.AppendLine("    Write-Host ''");
        builder.AppendLine("    Write-Host 'Passo 1/3: copia del certificato pubblico ca.crt...'");
        builder.AppendLine($"    & scp {QuoteLiteral(caPath)} {QuoteLiteral(target + ":" + RemoteCaPath)}");
        builder.AppendLine("    if ($LASTEXITCODE -ne 0) { throw \"scp di ca.crt non riuscito (codice $LASTEXITCODE).\" }");
        builder.AppendLine("    Write-Host 'Passo 2/3: copia dello script tools/install-panel-ca.sh...'");
        builder.AppendLine($"    & scp {QuoteLiteral(scriptPath)} {QuoteLiteral(target + ":" + RemoteScriptPath)}");
        builder.AppendLine("    if ($LASTEXITCODE -ne 0) { throw \"scp di install-panel-ca.sh non riuscito (codice $LASTEXITCODE).\" }");
        builder.AppendLine("    Write-Host 'Passo 3/3: installazione della CA pubblica sul Pi (ssh -t per consentire sudo)...'");
        builder.AppendLine($"    & ssh -t {QuoteLiteral(target)} {QuoteLiteral(remoteCommand)}");
        builder.AppendLine("    if ($LASTEXITCODE -ne 0) { throw \"install-panel-ca.sh non riuscito (codice $LASTEXITCODE).\" }");
        builder.AppendLine("    Write-Host ''");
        builder.AppendLine("    Write-Host 'OK: comando SSH completato con successo (codice 0).'");
        builder.AppendLine("    Write-Host 'Controllare nell''output sopra la riga OK: certificato pubblico CA installato... e HomeCanvas riavviato... (oppure riavvio saltato se il servizio utente non esiste).'");
        builder.AppendLine("} catch {");
        builder.AppendLine("    Write-Host ''");
        builder.AppendLine("    Write-Host ('ERRORE: ' + $_.Exception.Message)");
        builder.AppendLine("    Write-Host 'Usare i comandi copiabili nel wizard come fallback.'");
        builder.AppendLine("    $exitCode = 1");
        builder.AppendLine("}");
        builder.AppendLine("Write-Host ''");
        builder.AppendLine("Read-Host 'Premere INVIO per chiudere questa finestra'");
        builder.AppendLine("exit $exitCode");
        return builder.ToString();
    }

    public static string BuildInlinePowerShellCommand(string command)
    {
        ValidateValueText(command);
        return "& { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8; try { " + command + " } catch { Write-Output ('ERRORE: ' + $_.Exception.Message); exit 1 } }";
    }

    private static string GetFileNamePortable(string path)
    {
        var index = path.LastIndexOfAny(new[] { '\\', '/' });
        return index >= 0 ? path[(index + 1)..] : path;
    }

    private static WizardInput RequireValidInput(WizardInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var normalized = input.Normalized();
        var validation = WizardInputValidator.Validate(normalized);
        if (!validation.IsValid)
            throw new ArgumentException(validation.ErrorText, nameof(input));
        return normalized;
    }

    private static List<ScriptArgument> BaseInstallArguments(WizardInput input)
        => new()
        {
            new ScriptArgument("-PanelIp", input.PanelIp),
            new ScriptArgument("-ListenAddress", input.ListenAddress),
            new ScriptArgument("-Port", input.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new ScriptArgument("-PanelUser", input.PanelUser),
        };

    private static bool IsParameterName(string name)
    {
        if (name.Length < 2 || name[0] != '-')
            return false;
        for (var i = 1; i < name.Length; i++)
        {
            var c = name[i];
            var ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
            if (!ok)
                return false;
        }
        return true;
    }

    private static void ValidatePathText(string path, string paramName)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Percorso mancante.", paramName);
        ValidateValueText(path);
    }

    private static void ValidateValueText(string value)
    {
        if (value is null)
            throw new ArgumentNullException(nameof(value));
        if (value.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
            throw new ArgumentException("Il valore non può contenere caratteri di controllo o newline.");
    }
}
