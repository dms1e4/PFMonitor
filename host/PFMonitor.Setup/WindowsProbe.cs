using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;
using PFMonitor.Setup.Core;

namespace PFMonitor.Setup;

internal sealed record PackageInspection(
    string PackageRoot,
    IReadOnlyList<string> MissingRequiredFiles,
    IReadOnlyList<string> MissingOptionalFiles,
    string? HostExePath,
    bool HostExeExists,
    string? HostVersion,
    string? HostSha256,
    string? HostVersionError,
    string? SshPath,
    string? ScpPath,
    bool PawnIoDevicePresent,
    bool HostInstalled,
    string? ServiceState,
    string? InstalledMetadataError)
{
    public bool PackageOk => MissingRequiredFiles.Count == 0;
    public bool OpenSshOk => !string.IsNullOrWhiteSpace(SshPath) && !string.IsNullOrWhiteSpace(ScpPath);
}

internal sealed class WindowsSystemProbe
{
    private readonly SetupPaths _paths;

    public WindowsSystemProbe(SetupPaths paths)
    {
        _paths = paths;
    }

    public PackageInspection CollectInspection()
    {
        var missingRequired = PackageLocator.FindMissingRequiredFiles(_paths.PackageRoot);
        var missingOptional = PackageLocator.FindMissingOptionalFiles(_paths.PackageRoot);

        string? hostVersion = null;
        string? hostSha = null;
        string? hostVersionError = null;
        var hostExe = _paths.PublishHostExe;
        var hostExists = File.Exists(hostExe);
        if (hostExists)
        {
            hostSha = TryComputeSha256(hostExe);
            var result = ProcessRunner.Run(hostExe, new[] { "--version" }, _paths.PackageRoot, 10000);
            if (!result.Started)
            {
                hostVersionError = "Avvio di --version non riuscito: " + result.StartError;
            }
            else if (result.TimedOut)
            {
                hostVersionError = "Timeout durante --version.";
            }
            else if (result.ExitCode != 0)
            {
                hostVersionError = $"HomeCanvasPcStats.exe --version ha restituito codice {result.ExitCode}.";
            }
            else
            {
                var match = System.Text.RegularExpressions.Regex.Match(result.StdOut, @"HomeCanvasPcStats\s+(?<version>\S+)");
                if (match.Success)
                    hostVersion = match.Groups["version"].Value;
                else
                    hostVersionError = "Output di --version inatteso: " + result.StdOut.Trim();
            }
        }

        var metadata = InstallMetadata.TryRead(SetupPaths.DataDirectory);
        var metadataError = metadata is null && File.Exists(SetupPaths.InstallMetadataPath)
            ? "install.json presente ma non leggibile; rieseguire install.ps1/il wizard."
            : null;
        var serviceState = QueryServiceState();
        var hostInstalled = File.Exists(SetupPaths.InstalledHostExe) &&
                            (metadata is not null || serviceState is not null);
        if (metadata is null && File.Exists(SetupPaths.InstallMetadataPath))
            hostInstalled = File.Exists(SetupPaths.InstalledHostExe);

        return new PackageInspection(
            _paths.PackageRoot,
            missingRequired,
            missingOptional,
            hostExe,
            hostExists,
            hostVersion,
            hostSha,
            hostVersionError,
            FindExecutableOnPath("ssh.exe"),
            FindExecutableOnPath("scp.exe"),
            IsPawnIoDevicePresent(),
            hostInstalled,
            serviceState,
            metadataError);
    }

    public bool IsPawnIoDevicePresent()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\ROOT\PAWNIO\0000");
            return key is not null;
        }
        catch
        {
            return false;
        }
    }

    public NetworkSnapshot GetNetworkSnapshot()
    {
        var profiles = ReadConnectionProfiles();
        var addresses = new List<NetworkAddressInfo>();
        try
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                    continue;
                var up = adapter.OperationalStatus == OperationalStatus.Up;
                var index = -1;
                try
                {
                    var props = adapter.GetIPProperties();
                    index = props.GetIPv4Properties()?.Index ?? -1;
                    foreach (var unicast in props.UnicastAddresses)
                    {
                        if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                            continue;
                        var ip = unicast.Address.ToString();
                        if (!SetupInputRules.IsPrivateIPv4(ip))
                            continue;
                        if (addresses.Any(a => string.Equals(a.IpAddress, ip, StringComparison.Ordinal) && a.InterfaceIndex == index))
                            continue;
                        profiles.TryGetValue(index, out var category);
                        addresses.Add(new NetworkAddressInfo(
                            ip,
                            index,
                            adapter.Name,
                            string.IsNullOrWhiteSpace(category) ? "Sconosciuto" : category!,
                            up));
                    }
                }
                catch
                {
                    // Interfacce senza IPv4 o non interrogabili: ignorate.
                }
            }
        }
        catch
        {
            // Snapshot vuoto: il preflight mostra l'errore azionabile.
        }
        return new NetworkSnapshot(addresses);
    }

    public bool IsPortOccupiedByOtherProcess(string listenAddress, int port)
    {
        if (!IPAddress.TryParse(listenAddress?.Trim(), out var ip) || port < 1 || port > 65535)
            return false;
        try
        {
            using var listener = new TcpListener(ip, port);
            listener.Server.ExclusiveAddressUse = true;
            listener.Start();
            listener.Stop();
            return false;
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied)
        {
            return !IsOwnServiceUsingPort(listenAddress.Trim(), port);
        }
        catch
        {
            return false;
        }
    }

    private bool IsOwnServiceUsingPort(string listenAddress, int port)
    {
        if (!IsOwnHostProcessRunning())
            return false;
        var metadata = InstallMetadata.TryRead(SetupPaths.DataDirectory);
        return metadata is not null &&
               metadata.Port == port &&
               string.Equals(metadata.ListenAddress, listenAddress, StringComparison.OrdinalIgnoreCase);
    }

    public PawnIoArtifactInfo InspectPawnIoArtifact(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return new PawnIoArtifactInfo(path ?? string.Empty, null, null, null, null, null, null);

        var sha = TryComputeSha256(path);
        string? fileVersion = null;
        string? productVersion = null;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            fileVersion = string.IsNullOrWhiteSpace(info.FileVersion) ? null : info.FileVersion.Trim();
            productVersion = string.IsNullOrWhiteSpace(info.ProductVersion) ? null : info.ProductVersion.Trim();
        }
        catch
        {
            // Versione non leggibile: la validazione fallisce con messaggio azionabile.
        }

        string? status = null;
        string? subject = null;
        string? signerName = null;
        try
        {
            var quoted = CommandBuilder.QuoteLiteral(path);
            var command = "$s = Get-AuthenticodeSignature -LiteralPath " + quoted + ";" +
                          " $cert = $s.SignerCertificate;" +
                          " [pscustomobject]@{" +
                          " Status = [string]$s.Status;" +
                          " Subject = $(if ($cert) { [string]$cert.Subject } else { '' });" +
                          " Name = $(if ($cert) { [string]$cert.GetNameInfo([System.Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $false) } else { '' })" +
                          " } | ConvertTo-Json -Compress";
            var wrapper = CommandBuilder.BuildInlinePowerShellCommand(command);
            var result = ProcessRunner.Run(
                "powershell.exe",
                new[]
                {
                    "-NoProfile",
                    "-NonInteractive",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-Command",
                    wrapper,
                },
                _paths.PackageRoot,
                60000);
            if (result.Started && result.ExitCode == 0)
            {
                var json = ExtractJsonObject(result.StdOut);
                if (!string.IsNullOrEmpty(json))
                {
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;
                    status = ReadJsonString(root, "Status");
                    subject = ReadJsonString(root, "Subject");
                    signerName = ReadJsonString(root, "Name");
                }
            }
        }
        catch
        {
            // Firma non verificabile: status resta null e la validazione rifiuta.
        }

        return new PawnIoArtifactInfo(path, sha, fileVersion, productVersion, status, subject, signerName);
    }

    public int RunPawnIoInstaller(string path)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(path) ?? Environment.CurrentDirectory,
            };
            using var process = Process.Start(startInfo);
            if (process is null)
                return -1;
            process.WaitForExit();
            return process.ExitCode;
        }
        catch
        {
            return -1;
        }
    }

    public void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Impossibile aprire il browser: {ex.Message}. Aprire manualmente {url}", ex);
        }
    }

    public static string? TryComputeSha256(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
        catch
        {
            return null;
        }
    }

    private bool IsOwnHostProcessRunning()
    {
        try
        {
            var processes = Process.GetProcessesByName("HomeCanvasPcStats");
            var running = processes.Length > 0;
            foreach (var process in processes)
                process.Dispose();
            return running;
        }
        catch
        {
            return false;
        }
    }

    private string? QueryServiceState()
    {
        var result = ProcessRunner.Run("sc.exe", new[] { "query", "HomeCanvasPcStats" }, _paths.PackageRoot, 10000);
        if (!result.Started || result.ExitCode != 0)
            return null;
        var text = result.StdOut;
        if (text.Contains("RUNNING", StringComparison.OrdinalIgnoreCase))
            return "Running";
        if (text.Contains("STOPPED", StringComparison.OrdinalIgnoreCase))
            return "Stopped";
        return "Presente";
    }

    private Dictionary<int, string> ReadConnectionProfiles()
    {
        var map = new Dictionary<int, string>();
        try
        {
            const string command = "Get-NetConnectionProfile | ForEach-Object { [pscustomobject]@{ InterfaceIndex = [int]$_.InterfaceIndex; NetworkCategory = [string]$_.NetworkCategory } } | ConvertTo-Json -Compress";
            var wrapper = CommandBuilder.BuildInlinePowerShellCommand(command);
            var result = ProcessRunner.Run(
                "powershell.exe",
                new[]
                {
                    "-NoProfile",
                    "-NonInteractive",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-Command",
                    wrapper,
                },
                _paths.PackageRoot,
                20000);
            if (!result.Started || result.ExitCode != 0)
                return map;
            var text = result.StdOut.Trim();
            if (text.Length == 0)
                return map;
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in doc.RootElement.EnumerateArray())
                    AddProfile(map, item);
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                AddProfile(map, doc.RootElement);
            }
        }
        catch
        {
            // Profilo non determinabile: il preflight lo segnala.
        }
        return map;
    }

    private static void AddProfile(Dictionary<int, string> map, JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
            return;
        if (!item.TryGetProperty("InterfaceIndex", out var indexElement) || !indexElement.TryGetInt32(out var index))
            return;
        var category = ReadJsonString(item, "NetworkCategory");
        if (!string.IsNullOrWhiteSpace(category))
            map[index] = category!;
    }

    private static string? ReadJsonString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
            return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null => null,
            _ => value.ToString(),
        };
    }

    private static string? ExtractJsonObject(string stdout)
    {
        var trimmed = stdout.Trim();
        if (trimmed.Length == 0)
            return null;
        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        if (start < 0 || end <= start)
            return null;
        return trimmed.Substring(start, end - start + 1);
    }

    private static string? FindExecutableOnPath(string fileName)
    {
        var paths = new List<string>();
        var envPath = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(envPath))
            paths.AddRange(envPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
        var systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
        if (!string.IsNullOrWhiteSpace(systemDir))
            paths.Add(Path.Combine(systemDir, "OpenSSH"));
        paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "OpenSSH"));

        foreach (var dir in paths)
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), fileName);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch
            {
                // Voce PATH non valida: ignorata.
            }
        }
        return null;
    }
}
