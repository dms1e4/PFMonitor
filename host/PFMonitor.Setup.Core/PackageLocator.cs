namespace PFMonitor.Setup.Core;

/// <summary>
/// Individua la radice del pacchetto PFMonitor (cartella che contiene host/ e tools/)
/// partendo dalla posizione dell'eseguibile o dalla cartella corrente.
/// </summary>
public static class PackageLocator
{
    private static readonly string[] RequiredRelativeFiles =
    {
        "host/install.ps1",
        "host/uninstall.ps1",
        "host/InstallerCommon.ps1",
        "host/InstallerCertificates.ps1",
        "host/InstallerPawnio.ps1",
        "host/InstallerVerify.ps1",
        "host/artifacts/publish/win-x64/HomeCanvasPcStats.exe",
    };

    private static readonly string[] OptionalRelativeFiles =
    {
        "exports/dms1e4_pc_stats_custom.dart",
    };

    public static string? FindRoot(IEnumerable<string>? startDirectories, int maxParentLevels = 8)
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

    public static bool LooksLikePackageRoot(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return false;
        try
        {
            var host = Path.Combine(directory, "host");
            return File.Exists(Path.Combine(host, "install.ps1")) &&
                   File.Exists(Path.Combine(host, "uninstall.ps1")) &&
                   File.Exists(Path.Combine(host, "InstallerCommon.ps1")) &&
                   File.Exists(Path.Combine(host, "InstallerCertificates.ps1")) &&
                   File.Exists(Path.Combine(host, "InstallerVerify.ps1"));
        }
        catch
        {
            return false;
        }
    }

    public static IReadOnlyList<string> GetRequiredRelativeFiles() => RequiredRelativeFiles;

    public static IReadOnlyList<string> GetOptionalRelativeFiles() => OptionalRelativeFiles;

    public static IReadOnlyList<string> FindMissingRequiredFiles(string packageRoot)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(packageRoot))
        {
            missing.AddRange(RequiredRelativeFiles);
            return missing;
        }
        foreach (var relative in RequiredRelativeFiles)
        {
            var full = Path.Combine(packageRoot, relative.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full))
                missing.Add(relative);
        }
        return missing;
    }

    public static IReadOnlyList<string> FindMissingOptionalFiles(string packageRoot)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(packageRoot))
            return missing;
        foreach (var relative in OptionalRelativeFiles)
        {
            var full = Path.Combine(packageRoot, relative.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full))
                missing.Add(relative);
        }
        return missing;
    }
}

/// <summary>Percorsi standard del pacchetto, dei dati e dell'installazione Windows.</summary>
public sealed class SetupPaths
{
    public SetupPaths(string packageRoot)
    {
        if (string.IsNullOrWhiteSpace(packageRoot))
            throw new ArgumentException("Radice del pacchetto mancante.", nameof(packageRoot));
        PackageRoot = Path.GetFullPath(packageRoot);
    }

    public string PackageRoot { get; }
    public string InstallScript => Path.Combine(PackageRoot, "host", "install.ps1");
    public string UninstallScript => Path.Combine(PackageRoot, "host", "uninstall.ps1");
    public string WidgetExportFile => Path.Combine(PackageRoot, "exports", "dms1e4_pc_stats_custom.dart");
    public string PublishHostExe => Path.Combine(PackageRoot, "host", "artifacts", "publish", "win-x64", "HomeCanvasPcStats.exe");

    public static string InstallDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "HomeCanvasPcStats");
    public static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "HomeCanvasPcStats");
    public static string InstalledHostExe => Path.Combine(InstallDirectory, "HomeCanvasPcStats.exe");
    public static string TrayDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PFMonitor");
    public static string InstalledTrayExe => Path.Combine(TrayDirectory, "PFMonitor.Tray.exe");
    public static string InstallMetadataPath => Path.Combine(DataDirectory, "install.json");
    public static string TokenFilePath => Path.Combine(DataDirectory, "token.json");
    public static string ServerCertificatePath => Path.Combine(DataDirectory, "server.crt");

    public static bool HasExistingTokenFile() => File.Exists(TokenFilePath);
}

public sealed record InstallMetadata(
    string ListenAddress,
    int Port,
    string PanelIp,
    string PanelUser,
    string CertificateFingerprint,
    string ServerExpiresUtc,
    bool ExternalCertificate = false)
{
    public bool HasCertificateFingerprint => CertificateFingerprint.Length == 64;

    public WizardInput ToWizardInput(bool generateToken = false) => new()
    {
        PanelIp = PanelIp,
        ListenAddress = ListenAddress,
        Port = Port,
        PanelUser = PanelUser,
        GenerateToken = generateToken,
    };

    public static InstallMetadata? TryRead(string dataDirectory)
        => TryReadFile(Path.Combine(dataDirectory, "install.json"));

    public static InstallMetadata? TryReadFile(string metadataPath)
    {
        if (string.IsNullOrWhiteSpace(metadataPath) || !File.Exists(metadataPath))
            return null;
        try
        {
            return TryParse(File.ReadAllText(metadataPath), out var metadata) ? metadata : null;
        }
        catch
        {
            return null;
        }
    }

    public static bool TryParse(string? json, out InstallMetadata? metadata)
    {
        metadata = null;
        if (string.IsNullOrWhiteSpace(json))
            return false;
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != System.Text.Json.JsonValueKind.Object)
                return false;
            string GetString(string name)
                => root.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
                    ? value.GetString() ?? string.Empty
                    : string.Empty;
            var port = 0;
            if (root.TryGetProperty("port", out var portElement) && portElement.ValueKind == System.Text.Json.JsonValueKind.Number)
                portElement.TryGetInt32(out port);
            var externalCertificate = false;
            if (root.TryGetProperty("externalCertificate", out var externalElement) &&
                (externalElement.ValueKind == System.Text.Json.JsonValueKind.True || externalElement.ValueKind == System.Text.Json.JsonValueKind.False))
            {
                externalCertificate = externalElement.GetBoolean();
            }
            else if (root.TryGetProperty("managedCa", out var managedElement) &&
                     (managedElement.ValueKind == System.Text.Json.JsonValueKind.True || managedElement.ValueKind == System.Text.Json.JsonValueKind.False))
            {
                // Compatibilità con install.json precedenti: managedCa=false indicava certificato esterno.
                externalCertificate = !managedElement.GetBoolean();
            }

            var listen = GetString("listenAddress").Trim();
            var panelIp = GetString("panelIp").Trim();
            var panelUser = GetString("panelUser").Trim();
            if (!SetupInputRules.IsPrivateIPv4(listen) || !SetupInputRules.IsValidPort(port) || !SetupInputRules.IsPrivateIPv4(panelIp))
                return false;
            if (string.IsNullOrEmpty(panelUser) || !SetupInputRules.IsValidPanelUser(panelUser))
                panelUser = WizardInput.DefaultPanelUser;

            var fingerprint = PFMonitor.Setup.Core.CertificateFingerprint.Normalize(GetString("certificateFingerprint")) ?? string.Empty;
            metadata = new InstallMetadata(
                listen,
                port,
                panelIp,
                panelUser,
                fingerprint,
                GetString("serverExpiresUtc").Trim(),
                externalCertificate);
            return true;
        }
        catch
        {
            metadata = null;
            return false;
        }
    }
}
