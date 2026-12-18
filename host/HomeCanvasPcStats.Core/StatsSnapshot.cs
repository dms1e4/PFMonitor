namespace HomeCanvasPcStats.Core;

/// <summary>Metriche CPU del contratto schema 1. I valori <c>null</c> indicano dato non disponibile.</summary>
public sealed record CpuStats(string? Name, double? Usage, double? Temp);

/// <summary>Metriche GPU del contratto schema 1. <c>TempKind</c> è <c>core</c>, <c>hotspot</c> o <c>null</c>.</summary>
public sealed record GpuStats(string? Name, double? Usage, double? Temp, string? TempKind);

/// <summary>Risposta di <c>GET /v1/stats</c>, schema 1.</summary>
public sealed record StatsSnapshot(
    int Schema,
    string Host,
    string Time,
    CpuStats Cpu,
    GpuStats Gpu,
    IReadOnlyList<string> Issues)
{
    public const int CurrentSchema = 1;
}

/// <summary>Risposta di <c>GET /v1/health</c>.</summary>
public sealed record HealthStatus(string Status, string Version);

/// <summary>JSON sintatticamente valido ma non conforme al contratto (campi mancanti, tipi o valori errati).</summary>
public sealed class StatsFormatException : FormatException
{
    public StatsFormatException(string message) : base(message) { }

    public StatsFormatException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>Il campo <c>schema</c> è un intero diverso da quello supportato (1).</summary>
public sealed class UnsupportedSchemaException : Exception
{
    public UnsupportedSchemaException(int schema)
        : base($"Unsupported stats schema {schema}; this client supports schema {StatsSnapshot.CurrentSchema}.")
    {
        Schema = schema;
    }

    public int Schema { get; }
}
