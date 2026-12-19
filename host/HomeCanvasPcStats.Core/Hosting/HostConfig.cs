using System.Net;
using System.Text.Json;

namespace HomeCanvasPcStats.Core.Hosting;

/// <summary>Configurazione minima dell'host: indirizzo IPv4 privato, porta HTTPS e token richiesto.</summary>
public sealed record HostConfig(string ListenAddress, int Port, bool TokenRequired = false)
{
    public const int DefaultPort = 8765;
    public const int MinPort = 1;
    public const int MaxPort = 65535;

    public IPAddress GetListenAddress()
    {
        if (!TryParsePrivateIPv4(ListenAddress, out var address) || address is null)
            throw new InvalidDataException("'listenAddress' must be a private IPv4 address.");
        return address;
    }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!TryParsePrivateIPv4(ListenAddress, out _))
            errors.Add("'listenAddress' must be a private IPv4 address.");
        if (Port < MinPort || Port > MaxPort)
            errors.Add($"'port' must be within [{MinPort}, {MaxPort}].");
        return errors;
    }

    public static bool TryParsePrivateIPv4(string? text, out IPAddress? address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var trimmed = text.Trim();
        var parts = trimmed.Split('.');
        if (parts.Length != 4)
            return false;

        var bytes = new byte[4];
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (part.Length is 0 or > 3)
                return false;
            if (part.Length > 1 && part[0] == '0')
                return false;
            if (!byte.TryParse(part, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out bytes[i]))
                return false;
        }

        if (!IPAddress.TryParse(trimmed, out var parsed) || parsed.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            return false;

        if (!IsPrivateIPv4(parsed))
            return false;

        address = parsed;
        return true;
    }

    public static bool IsPrivateIPv4(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            return false;

        Span<byte> bytes = stackalloc byte[4];
        if (!address.TryWriteBytes(bytes, out var written) || written != 4)
            return false;

        return bytes[0] == 10 ||
               (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
               (bytes[0] == 192 && bytes[1] == 168);
    }
}

/// <summary>Lettura e scrittura rigorosa di <c>config.json</c>.</summary>
public static class HostConfigStore
{
    public static HostConfig Load(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        var path = HostLayout.ConfigPath(dataDirectory);
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidDataException("Configuration file cannot be read.", ex);
        }

        return Parse(json);
    }

    public static HostConfig Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Configuration file is not valid JSON.", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Configuration root must be a JSON object.");

            if (!root.TryGetProperty("listenAddress", out var listenElement) || listenElement.ValueKind != JsonValueKind.String)
                throw new InvalidDataException("'listenAddress' must be a string.");

            if (!root.TryGetProperty("port", out var portElement) || portElement.ValueKind != JsonValueKind.Number || !portElement.TryGetInt32(out var port))
                throw new InvalidDataException("'port' must be an integer.");

            var tokenRequired = false;
            if (root.TryGetProperty("tokenRequired", out var tokenElement))
            {
                if (tokenElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new InvalidDataException("'tokenRequired' must be a boolean.");
                tokenRequired = tokenElement.GetBoolean();
            }

            var config = new HostConfig(listenElement.GetString() ?? string.Empty, port, tokenRequired);
            var errors = config.Validate();
            if (errors.Count > 0)
                throw new InvalidDataException(string.Join(" ", errors));

            return config;
        }
    }

    public static string Serialize(HostConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var errors = config.Validate();
        if (errors.Count > 0)
            throw new ArgumentException(string.Join(" ", errors), nameof(config));

        var tokenRequired = config.TokenRequired ? "true" : "false";
        return $"{{\"listenAddress\":\"{config.ListenAddress}\",\"port\":{config.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"tokenRequired\":{tokenRequired}}}";
    }
}
