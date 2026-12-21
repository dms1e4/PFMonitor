using System.Text;

namespace PFMonitor.Setup.Core;

public sealed record ScriptArgument(string Name, string? Value);

public sealed record PowerShellScriptCall(string ScriptPath, IReadOnlyList<ScriptArgument> Arguments);

public sealed record ProcessCommand(string FileName, IReadOnlyList<string> Arguments);

/// <summary>
/// Costruisce i comandi per riusare gli script testati (install.ps1, uninstall.ps1, -Verify,
/// -RenewCertificate, --rotate-token, pnputil/Restart-Service) senza duplicare la logica
/// di sicurezza e senza mai passare token o password sulla riga di comando.
/// </summary>
public static class CommandBuilder
{
    public const string ServiceName = "HomeCanvasPcStats";
    public const string PawnIoDeviceInstanceId = @"ROOT\PAWNIO\0000";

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

    public static string BuildInlinePowerShellCommand(string command)
    {
        ValidateValueText(command);
        return "& { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8; try { " + command + " } catch { Write-Output ('ERRORE: ' + $_.Exception.Message); exit 1 } }";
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
