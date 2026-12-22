using System.Text;

namespace PFMonitor.Tray.Core;

public sealed record TrayLaunchOptions(string? PackageRoot);

/// <summary>Argomenti e percorso del pacchetto per l'indicatore tray (nessun segreto).</summary>
public static class TrayArguments
{
    public const string PackageRootOption = "--package-root";

    public static TrayLaunchOptions Parse(IReadOnlyList<string>? args)
    {
        string? packageRoot = null;
        if (args is not null)
        {
            for (var i = 0; i < args.Count; i++)
            {
                if (!string.Equals(args[i], PackageRootOption, StringComparison.Ordinal))
                    continue;
                if (i + 1 >= args.Count)
                    break;
                var candidate = args[i + 1].Trim();
                if (candidate.Length > 0 && IsSafePathText(candidate))
                    packageRoot = candidate;
                i++;
            }
        }
        return new TrayLaunchOptions(packageRoot);
    }

    internal static bool IsSafePathText(string value)
        => !string.IsNullOrWhiteSpace(value) &&
           value.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) < 0;
}

/// <summary>Percorsi del pacchetto e del wizard di manutenzione.</summary>
public static class TrayPaths
{
    public static string WizardExeRelativePath =>
        Path.Combine("host", "artifacts", "publish", "wizard-win-x64", "PFMonitor.Setup.exe");
    public const string InstalledDirectoryName = "PFMonitor";
    public const string TrayExeFileName = "PFMonitor.Tray.exe";

    public static string WizardExePath(string packageRoot)
    {
        if (string.IsNullOrWhiteSpace(packageRoot))
            throw new ArgumentException("Radice del pacchetto mancante.", nameof(packageRoot));
        return Path.GetFullPath(Path.Combine(packageRoot, WizardExeRelativePath));
    }

    public static string BuildWizardArguments(string packageRoot)
    {
        if (string.IsNullOrWhiteSpace(packageRoot))
            throw new ArgumentException("Radice del pacchetto mancante.", nameof(packageRoot));
        var fullRoot = Path.GetFullPath(packageRoot);
        if (!TrayArguments.IsSafePathText(fullRoot))
            throw new ArgumentException("La radice del pacchetto contiene caratteri non validi.", nameof(packageRoot));
        return $"--root \"{fullRoot}\" --maintenance";
    }

    public static string? NormalizePackageRoot(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate) || !TrayArguments.IsSafePathText(candidate.Trim()))
            return null;
        try
        {
            return Path.GetFullPath(candidate.Trim());
        }
        catch
        {
            return null;
        }
    }

    public static bool LooksLikePackageRoot(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return false;
        try
        {
            var host = Path.Combine(directory, "host");
            return File.Exists(Path.Combine(host, "install.ps1")) &&
                   File.Exists(Path.Combine(host, "uninstall.ps1"));
        }
        catch
        {
            return false;
        }
    }

    public static string? FindPackageRoot(IEnumerable<string>? startDirectories, int maxParentLevels = 8)
    {
        if (startDirectories is null)
            return null;
        foreach (var start in startDirectories)
        {
            if (string.IsNullOrWhiteSpace(start))
                continue;
            string fullStart;
            try
            {
                fullStart = Path.GetFullPath(start);
                if (File.Exists(fullStart))
                    fullStart = Path.GetDirectoryName(fullStart) ?? fullStart;
            }
            catch
            {
                continue;
            }

            var current = fullStart.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            for (var level = 0; level <= maxParentLevels; level++)
            {
                if (LooksLikePackageRoot(current))
                    return current;
                var parent = Path.GetDirectoryName(current);
                if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                    break;
                current = parent;
            }
        }
        return null;
    }
}

/// <summary>
/// Avvio automatico dell'indicatore tray per tutti gli utenti (voce Run HKLM),
/// installata da install.ps1 e rimossa da uninstall.ps1. Non tocca il servizio.
/// </summary>
public static class TrayStartupPolicy
{
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string RunValueName = "PFMonitor.Tray";

    public static string BuildRunCommand(string trayExePath, string? packageRoot)
    {
        if (string.IsNullOrWhiteSpace(trayExePath))
            throw new ArgumentException("Percorso dell'eseguibile tray mancante.", nameof(trayExePath));
        var exe = Path.GetFullPath(trayExePath);
        if (!TrayArguments.IsSafePathText(exe))
            throw new ArgumentException("Il percorso dell'eseguibile tray contiene caratteri non validi.", nameof(trayExePath));

        var builder = new StringBuilder();
        builder.Append('"').Append(exe).Append('"');
        if (!string.IsNullOrWhiteSpace(packageRoot))
        {
            var root = Path.GetFullPath(packageRoot);
            if (!TrayArguments.IsSafePathText(root))
                throw new ArgumentException("La radice del pacchetto contiene caratteri non validi.", nameof(packageRoot));
            builder.Append(' ').Append(TrayArguments.PackageRootOption).Append(" \"").Append(root).Append('"');
        }
        return builder.ToString();
    }
}
