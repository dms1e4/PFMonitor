using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HomeCanvasPcStats.Core;

/// <summary>Parser e serializzatore del contratto JSON schema 1 (vedi <c>docs/api.md</c>).</summary>
public static class StatsJson
{
    public const double MinUsage = 0;
    public const double MaxUsage = 100;
    public const double MinTemp = -50;
    public const double MaxTemp = 200;
    public const int MaxHostLength = 255;

    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Indented = false,
    };

    /// <summary>Vero se <paramref name="value"/> è un istante UTC nel formato <c>YYYY-MM-DDTHH:MM:SSZ</c>.</summary>
    public static bool IsValidTime(string? value) =>
        value is not null &&
        DateTimeOffset.TryParseExact(
            value,
            TimeFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out _);

    public static StatsSnapshot Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new StatsFormatException("Body is not valid JSON.", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new StatsFormatException("Root must be a JSON object.");

            var schemaElement = RequireProperty(root, "schema");
            if (schemaElement.ValueKind != JsonValueKind.Number || !schemaElement.TryGetInt32(out var schema))
                throw new StatsFormatException("'schema' must be an integer.");
            if (schema != StatsSnapshot.CurrentSchema)
                throw new UnsupportedSchemaException(schema);

            var hostElement = RequireProperty(root, "host");
            var host = hostElement.ValueKind == JsonValueKind.String
                ? hostElement.GetString()!
                : throw new StatsFormatException("'host' must be a string.");
            if (string.IsNullOrWhiteSpace(host) || host.Length > MaxHostLength)
                throw new StatsFormatException($"'host' must be non-empty and at most {MaxHostLength} characters.");

            var timeElement = RequireProperty(root, "time");
            var time = timeElement.ValueKind == JsonValueKind.String
                ? timeElement.GetString()!
                : throw new StatsFormatException("'time' must be a string.");
            if (!IsValidTime(time))
                throw new StatsFormatException("'time' must be UTC in the format YYYY-MM-DDTHH:MM:SSZ.");

            var cpuElement = RequireProperty(root, "cpu");
            if (cpuElement.ValueKind != JsonValueKind.Object)
                throw new StatsFormatException("'cpu' must be an object.");
            var cpu = new CpuStats(
                Name: ReadName(cpuElement, "cpu"),
                Usage: ReadUsage(cpuElement, "cpu"),
                Temp: ReadTemp(cpuElement, "cpu"));

            var gpuElement = RequireProperty(root, "gpu");
            if (gpuElement.ValueKind != JsonValueKind.Object)
                throw new StatsFormatException("'gpu' must be an object.");
            var gpuTemp = ReadTemp(gpuElement, "gpu");
            var gpuTempKind = ReadTempKind(gpuElement);
            if (gpuTemp is null)
                gpuTempKind = null; // normalizzato: nessuna temperatura, nessun tipo
            else if (gpuTempKind is null)
                throw new StatsFormatException("'gpu.tempKind' must be 'core' or 'hotspot' when 'gpu.temp' is present.");
            var gpu = new GpuStats(
                Name: ReadName(gpuElement, "gpu"),
                Usage: ReadUsage(gpuElement, "gpu"),
                Temp: gpuTemp,
                TempKind: gpuTempKind);

            var issues = ReadIssues(root);

            return new StatsSnapshot(StatsSnapshot.CurrentSchema, host, time, cpu, gpu, issues);
        }
    }

    public static string Serialize(StatsSnapshot stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        if (stats.Schema != StatsSnapshot.CurrentSchema)
            throw new UnsupportedSchemaException(stats.Schema);
        if (string.IsNullOrWhiteSpace(stats.Host) || stats.Host.Length > MaxHostLength)
            throw new ArgumentException("Host must be non-empty and at most 255 characters.", nameof(stats));
        if (!IsValidTime(stats.Time))
            throw new ArgumentException("Time must be UTC in the format YYYY-MM-DDTHH:MM:SSZ.", nameof(stats));
        ArgumentNullException.ThrowIfNull(stats.Cpu);
        ArgumentNullException.ThrowIfNull(stats.Gpu);
        RequireUsage(stats.Cpu.Usage, nameof(stats));
        RequireTemp(stats.Cpu.Temp, nameof(stats));
        RequireUsage(stats.Gpu.Usage, nameof(stats));
        RequireTemp(stats.Gpu.Temp, nameof(stats));
        if (stats.Gpu.TempKind is not (null or "core" or "hotspot"))
            throw new ArgumentException("gpu.tempKind must be 'core', 'hotspot' or null.", nameof(stats));
        if (stats.Gpu.Temp is null && stats.Gpu.TempKind is not null)
            throw new ArgumentException("gpu.tempKind must be null when gpu.temp is null.", nameof(stats));
        if (stats.Gpu.Temp is not null && stats.Gpu.TempKind is null)
            throw new ArgumentException("gpu.tempKind must be 'core' or 'hotspot' when gpu.temp is present.", nameof(stats));
        if (stats.Issues is null)
            throw new ArgumentException("Issues must not be null.", nameof(stats));
        foreach (var issue in stats.Issues)
        {
            if (issue is null)
                throw new ArgumentException("Issues must contain strings.", nameof(stats));
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schema", stats.Schema);
            writer.WriteString("host", stats.Host);
            writer.WriteString("time", stats.Time);

            writer.WriteStartObject("cpu");
            WriteNullableString(writer, "name", stats.Cpu.Name);
            WriteNullableNumber(writer, "usage", stats.Cpu.Usage);
            WriteNullableNumber(writer, "temp", stats.Cpu.Temp);
            writer.WriteEndObject();

            writer.WriteStartObject("gpu");
            WriteNullableString(writer, "name", stats.Gpu.Name);
            WriteNullableNumber(writer, "usage", stats.Gpu.Usage);
            WriteNullableNumber(writer, "temp", stats.Gpu.Temp);
            WriteNullableString(writer, "tempKind", stats.Gpu.TempKind);
            writer.WriteEndObject();

            writer.WriteStartArray("issues");
            foreach (var issue in stats.Issues)
                writer.WriteStringValue(issue);
            writer.WriteEndArray();

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static JsonElement RequireProperty(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value)
            ? value
            : throw new StatsFormatException($"Missing required property '{name}'.");

    private static string? ReadName(JsonElement parent, string group)
    {
        var element = RequireProperty(parent, "name");
        return element.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String => element.GetString(),
            _ => throw new StatsFormatException($"'{group}.name' must be a string or null."),
        };
    }

    private static double? ReadUsage(JsonElement parent, string group)
    {
        var value = ReadNumberOrNull(RequireProperty(parent, "usage"), $"{group}.usage");
        if (value is not null)
            ValidateUsage(value, $"{group}.usage");
        return value;
    }

    private static double? ReadTemp(JsonElement parent, string group)
    {
        var value = ReadNumberOrNull(RequireProperty(parent, "temp"), $"{group}.temp");
        if (value is not null)
            ValidateTemp(value, $"{group}.temp");
        return value;
    }

    private static string? ReadTempKind(JsonElement gpu)
    {
        var element = RequireProperty(gpu, "tempKind");
        return element.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String when element.GetString() is "core" or "hotspot" => element.GetString(),
            _ => throw new StatsFormatException("'gpu.tempKind' must be 'core', 'hotspot' or null."),
        };
    }

    private static double? ReadNumberOrNull(JsonElement element, string what)
    {
        if (element.ValueKind == JsonValueKind.Null)
            return null;
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out var value) || !double.IsFinite(value))
            throw new StatsFormatException($"'{what}' must be a finite number or null.");
        return value;
    }

    private static IReadOnlyList<string> ReadIssues(JsonElement root)
    {
        if (!root.TryGetProperty("issues", out var element))
            return Array.Empty<string>();
        if (element.ValueKind != JsonValueKind.Array)
            throw new StatsFormatException("'issues' must be an array of strings.");

        var issues = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
                throw new StatsFormatException("'issues' must contain only strings.");
            issues.Add(item.GetString()!);
        }

        return issues.AsReadOnly();
    }

    private static void ValidateUsage(double? value, string what)
    {
        if (value is null)
            return;
        if (!double.IsFinite(value.Value) || value.Value < MinUsage || value.Value > MaxUsage)
            throw new StatsFormatException($"'{what}' must be within [{MinUsage}, {MaxUsage}].");
    }

    private static void ValidateTemp(double? value, string what)
    {
        if (value is null)
            return;
        if (!double.IsFinite(value.Value) || value.Value < MinTemp || value.Value > MaxTemp)
            throw new StatsFormatException($"'{what}' must be within [{MinTemp}, {MaxTemp}].");
    }

    private static void RequireUsage(double? value, string paramName)
    {
        if (value is not null && (!double.IsFinite(value.Value) || value.Value < MinUsage || value.Value > MaxUsage))
            throw new ArgumentOutOfRangeException(paramName, "usage must be within [0, 100].");
    }

    private static void RequireTemp(double? value, string paramName)
    {
        if (value is not null && (!double.IsFinite(value.Value) || value.Value < MinTemp || value.Value > MaxTemp))
            throw new ArgumentOutOfRangeException(paramName, "temperature must be within [-50, 200].");
    }

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
            writer.WriteNull(name);
        else
            writer.WriteString(name, value);
    }

    private static void WriteNullableNumber(Utf8JsonWriter writer, string name, double? value)
    {
        if (value is null)
            writer.WriteNull(name);
        else
            writer.WriteNumber(name, value.Value);
    }
}

/// <summary>Parser e serializzatore della risposta di <c>GET /v1/health</c>.</summary>
public static class HealthJson
{
    private static readonly Regex VersionPattern = new(@"^\d+\.\d+\.\d+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static HealthStatus Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new StatsFormatException("Body is not valid JSON.", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new StatsFormatException("Root must be a JSON object.");

            if (!root.TryGetProperty("status", out var statusElement) || statusElement.ValueKind != JsonValueKind.String ||
                statusElement.GetString() != "ok")
                throw new StatsFormatException("'status' must be \"ok\".");

            if (!root.TryGetProperty("version", out var versionElement) || versionElement.ValueKind != JsonValueKind.String)
                throw new StatsFormatException("'version' must be a string.");
            var version = versionElement.GetString()!;
            if (!VersionPattern.IsMatch(version))
                throw new StatsFormatException("'version' must be MAJOR.MINOR.PATCH.");

            return new HealthStatus("ok", version);
        }
    }

    public static string Serialize(HealthStatus health)
    {
        ArgumentNullException.ThrowIfNull(health);
        if (health.Status != "ok")
            throw new ArgumentException("Status must be \"ok\".", nameof(health));
        if (health.Version is null || !VersionPattern.IsMatch(health.Version))
            throw new ArgumentException("Version must be MAJOR.MINOR.PATCH.", nameof(health));
        return $"{{\"status\":\"ok\",\"version\":\"{health.Version}\"}}";
    }
}
