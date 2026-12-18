namespace HomeCanvasPcStats.Core;

/// <summary>Codici brevi e stabili del campo <c>issues</c> del contratto schema 1.</summary>
public static class IssueCodes
{
    public const string CpuUsageUnavailable = "cpu_usage_unavailable";
    public const string CpuTempUnavailable = "cpu_temp_unavailable";
    public const string GpuUsageUnavailable = "gpu_usage_unavailable";
    public const string GpuTempUnavailable = "gpu_temp_unavailable";

    public static readonly IReadOnlySet<string> Known = new HashSet<string>(StringComparer.Ordinal)
    {
        CpuUsageUnavailable,
        CpuTempUnavailable,
        GpuUsageUnavailable,
        GpuTempUnavailable,
    };
}
