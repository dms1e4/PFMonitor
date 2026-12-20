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
        "tools/install-panel-ca.sh",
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
            var tools = Path.Combine(directory, "tools");
            return File.Exists(Path.Combine(host, "install.ps1")) &&
                   File.Exists(Path.Combine(host, "uninstall.ps1")) &&
                   File.Exists(Path.Combine(host, "InstallerCommon.ps1")) &&
                   File.Exists(Path.Combine(tools, "install-panel-ca.sh"));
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
    public string PanelCaScript => Path.Combine(PackageRoot, "tools", "install-panel-ca.sh");
    public string WidgetExportFile => Path.Combine(PackageRoot, "exports", "dms1e4_pc_stats_custom.dart");
    public string PublishHostExe => Path.Combine(PackageRoot, "host", "artifacts", "publish", "win-x64", "HomeCanvasPcStats.exe");

    public static string InstallDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "HomeCanvasPcStats");
    public static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "HomeCanvasPcStats");
    public static string InstalledHostExe => Path.Combine(InstallDirectory, "HomeCanvasPcStats.exe");
    public static string InstallMetadataPath => Path.Combine(DataDirectory, "install.json");
    public static string TokenFilePath => Path.Combine(DataDirectory, "token.json");
    public static string DefaultCaCertificatePath => Path.Combine(DataDirectory, "ca.crt");

    public static bool HasExistingTokenFile() => File.Exists(TokenFilePath);
}

public sealed record InstallMetadata(
    string ListenAddress,
    int Port,
    string PanelIp,
    string PanelUser,
    bool ManagedCa,
    string CaExportPath,
    string CaExpiresUtc,
    string ServerExpiresUtc)
{
    public string? GetEffectiveCaPath(string dataDirectory)
    {
        if (!ManagedCa)
            return null;
        if (!string.IsNullOrWhiteSpace(CaExportPath))
            return CaExportPath;
        return Path.Combine(dataDirectory, "ca.crt");
    }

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
            var managed = true;
            if (root.TryGetProperty("managedCa", out var managedElement) &&
                (managedElement.ValueKind == System.Text.Json.JsonValueKind.True || managedElement.ValueKind == System.Text.Json.JsonValueKind.False))
                managed = managedElement.GetBoolean();

            var listen = GetString("listenAddress").Trim();
            var panelIp = GetString("panelIp").Trim();
            var panelUser = GetString("panelUser").Trim();
            if (!SetupInputRules.IsPrivateIPv4(listen) || !SetupInputRules.IsValidPort(port) || !SetupInputRules.IsPrivateIPv4(panelIp))
                return false;
            if (string.IsNullOrEmpty(panelUser) || !SetupInputRules.IsValidPanelUser(panelUser))
                panelUser = WizardInput.DefaultPanelUser;

            var caExportPath = GetString("caExportPath").Trim();
            metadata = new InstallMetadata(
                listen,
                port,
                panelIp,
                panelUser,
                managed,
                caExportPath,
                GetString("caExpiresUtc").Trim(),
                GetString("serverExpiresUtc").Trim());
            return true;
        }
        catch
        {
            metadata = null;
            return false;
        }
    }
}

/// <summary>
/// Controllo preliminare che il percorso scelto per il Pi contenga solo un certificato pubblico
/// della CA (mai chiavi private o file di dati dell'host). Lo script sul Pi ripete comunque i controlli.
/// </summary>
public static class CaCertificateGuard
{
    private static readonly string[] ForbiddenNames =
    {
        "ca.key", "server.key", "server.crt", "config.json", "token.json", "install.json",
    };

    public static IReadOnlyList<string> ValidatePublicCaFile(string? path)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(path))
        {
            problems.Add("Percorso del certificato pubblico CA mancante.");
            return problems;
        }
        var full = path.Trim();
        var fileName = GetFileNamePortable(full);
        foreach (var forbidden in ForbiddenNames)
        {
            if (string.Equals(fileName, forbidden, StringComparison.OrdinalIgnoreCase))
            {
                problems.Add($"Il file {fileName} non è il certificato pubblico della CA: trasferire sul Pi solo ca.crt (mai chiavi private o file di dati).");
                return problems;
            }
        }
        if (!File.Exists(full))
        {
            problems.Add($"Certificato pubblico CA non trovato: {full}. Eseguire prima l'installazione dell'host.");
            return problems;
        }
        string text;
        try
        {
            text = File.ReadAllText(full);
        }
        catch (Exception ex)
        {
            problems.Add($"Certificato pubblico CA non leggibile ({full}): {ex.Message}");
            return problems;
        }
        problems.AddRange(ValidatePublicCaText(text, full));
        return problems;
    }

    public static IReadOnlyList<string> ValidatePublicCaText(string? text, string? path = null)
    {
        var problems = new List<string>();
        var suffix = string.IsNullOrWhiteSpace(path) ? string.Empty : $" ({path})";
        if (string.IsNullOrWhiteSpace(text))
        {
            problems.Add("Il file del certificato pubblico CA è vuoto" + suffix + ".");
            return problems;
        }
        if (text.Contains("PRIVATE KEY", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add("Il file selezionato contiene una chiave privata: trasferire sul Pi solo il certificato pubblico ca.crt" + suffix + ".");
            return problems;
        }
        var beginCount = CountOccurrences(text, "-----BEGIN CERTIFICATE-----");
        var endCount = CountOccurrences(text, "-----END CERTIFICATE-----");
        if (beginCount != 1 || endCount != 1)
        {
            problems.Add($"Il file selezionato deve contenere un solo certificato pubblico PEM (trovati BEGIN={beginCount}, END={endCount}){suffix}.");
        }
        return problems;
    }

    private static string GetFileNamePortable(string path)
    {
        var index = path.LastIndexOfAny(new[] { '\\', '/' });
        return index >= 0 ? path[(index + 1)..] : path;
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }
}
