namespace HomeCanvasPcStats.Core.Sampling;

/// <summary>Lettura neutra di un sensore hardware (nome e valore grezzo).</summary>
public sealed record SensorReading(string Name, double? Value);

/// <summary>Sensori di un singolo adattatore GPU esposti da LHM.</summary>
public sealed record GpuSensorSet(
    string? Name,
    IReadOnlyList<SensorReading> Loads,
    IReadOnlyList<SensorReading> Temperatures);

/// <summary>Fotografia dei sensori hardware letta da LHM.</summary>
public sealed record HardwareSensorSnapshot(
    string? CpuName,
    IReadOnlyList<SensorReading> CpuTemperatures,
    IReadOnlyList<GpuSensorSet> Gpus);

/// <summary>Selezione della temperatura GPU con il relativo tipo (<c>core</c> o <c>hotspot</c>).</summary>
public readonly record struct GpuTemperatureSelection(double? Temp, string? TempKind);

/// <summary>
/// Selezione pura dei sensori LHM secondo le preferenze del piano.
/// Valori mancanti, non finiti o fuori dai range del contratto vengono ignorati.
/// </summary>
public static class SensorSelector
{
    public const string CoreTempKind = "core";
    public const string HotspotTempKind = "hotspot";

    /// <summary>
    /// Preferisce <c>CPU Package</c>, poi <c>Tctl/Tdie</c>, poi la media core esplicita,
    /// infine la core più calda (<c>Core Max</c> o massimo tra i sensori per-core).
    /// </summary>
    public static double? SelectCpuTemperature(IReadOnlyList<SensorReading>? sensors)
    {
        var valid = ValidTemperatures(sensors);
        if (valid.Count == 0)
            return null;

        // 1. Package
        foreach (var (name, value) in valid)
            if (name.Contains("package", StringComparison.Ordinal))
                return value;

        // 2. Tctl / Tdie
        foreach (var (name, value) in valid)
            if (name.Contains("tctl", StringComparison.Ordinal) || name.Contains("tdie", StringComparison.Ordinal))
                return value;

        // 3. Media core esplicita (es. "Core Average")
        foreach (var (name, value) in valid)
            if (name.Contains("average", StringComparison.Ordinal))
                return value;

        // 4. Core più calda: sensore esplicito Core Max oppure massimo tra i core.
        foreach (var (name, value) in valid)
            if (name.Contains("core max", StringComparison.Ordinal) || name == "max")
                return value;

        double? hottest = null;
        foreach (var (name, value) in valid)
        {
            if (!IsPerCoreSensor(name))
                continue;
            if (hottest is null || value > hottest)
                hottest = value;
        }

        return hottest;
    }

    /// <summary>
    /// Preferisce il sensore di load complessivo della GPU (es. "Load GPU Core");
    /// se assente restituisce <c>null</c> per lasciare spazio al fallback PDH.
    /// </summary>
    public static double? SelectGpuLoad(IReadOnlyList<SensorReading>? sensors)
    {
        if (sensors is null)
            return null;

        foreach (var sensor in sensors)
        {
            if (sensor is null || string.IsNullOrWhiteSpace(sensor.Name))
                continue;
            var name = Normalize(sensor.Name);
            if (!name.Contains("gpu core", StringComparison.Ordinal) && name != "gpu")
                continue;
            if (TryUsage(sensor, out var value))
                return value;
        }

        return null;
    }

    /// <summary>
    /// Preferisce il sensore core della GPU; usa l'hotspot solo se non esiste un core
    /// valido, indicando <c>tempKind: "hotspot"</c>. Ignora memoria e altri sensori.
    /// </summary>
    public static GpuTemperatureSelection SelectGpuTemperature(IReadOnlyList<SensorReading>? sensors)
    {
        var valid = ValidTemperatures(sensors);
        if (valid.Count == 0)
            return new GpuTemperatureSelection(null, null);

        foreach (var (name, value) in valid)
        {
            if (name.Contains("memory", StringComparison.Ordinal) ||
                name.Contains("hot spot", StringComparison.Ordinal) ||
                name.Contains("hotspot", StringComparison.Ordinal) ||
                name.Contains("junction", StringComparison.Ordinal))
                continue;
            if (name.Contains("core", StringComparison.Ordinal))
                return new GpuTemperatureSelection(value, CoreTempKind);
        }

        foreach (var (name, value) in valid)
        {
            if (name.Contains("hot spot", StringComparison.Ordinal) ||
                name.Contains("hotspot", StringComparison.Ordinal) ||
                name.Contains("junction", StringComparison.Ordinal))
                return new GpuTemperatureSelection(value, HotspotTempKind);
        }

        return new GpuTemperatureSelection(null, null);
    }

    /// <summary>
    /// Sceglie il set sensori GPU corrispondente all'adattatore preferito (nome DXGI),
    /// altrimenti il primo con sensori disponibili.
    /// </summary>
    public static GpuSensorSet? SelectPrimaryGpu(IReadOnlyList<GpuSensorSet>? gpus, string? preferredName = null)
    {
        if (gpus is null || gpus.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(preferredName))
        {
            var wanted = preferredName.Trim();
            foreach (var gpu in gpus)
            {
                if (gpu is null || string.IsNullOrWhiteSpace(gpu.Name))
                    continue;
                var name = gpu.Name.Trim();
                if (string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase) ||
                    name.Contains(wanted, StringComparison.OrdinalIgnoreCase) ||
                    wanted.Contains(name, StringComparison.OrdinalIgnoreCase))
                    return gpu;
            }
        }

        GpuSensorSet? first = null;
        foreach (var gpu in gpus)
        {
            if (gpu is null)
                continue;
            first ??= gpu;
            if ((gpu.Loads?.Count ?? 0) > 0 || (gpu.Temperatures?.Count ?? 0) > 0)
                return gpu;
        }

        return first;
    }

    private static List<(string Name, double Value)> ValidTemperatures(IReadOnlyList<SensorReading>? sensors)
    {
        var valid = new List<(string Name, double Value)>();
        if (sensors is null)
            return valid;

        foreach (var sensor in sensors)
        {
            if (sensor is null || string.IsNullOrWhiteSpace(sensor.Name))
                continue;
            if (!TryTemperature(sensor, out var value))
                continue;
            valid.Add((Normalize(sensor.Name), value));
        }

        return valid;
    }

    private static string Normalize(string name) => name.Trim().ToLowerInvariant();

    private static bool IsPerCoreSensor(string lowerName)
    {
        if (lowerName.Contains("average", StringComparison.Ordinal) ||
            lowerName.Contains("max", StringComparison.Ordinal) ||
            lowerName.Contains("package", StringComparison.Ordinal) ||
            lowerName.Contains("tctl", StringComparison.Ordinal) ||
            lowerName.Contains("tdie", StringComparison.Ordinal) ||
            lowerName.Contains("distance", StringComparison.Ordinal) ||
            lowerName.Contains("tjmax", StringComparison.Ordinal))
            return false;

        return lowerName.Contains("core #", StringComparison.Ordinal) ||
               lowerName.Contains("core ", StringComparison.Ordinal) ||
               lowerName == "core";
    }

    private static bool TryTemperature(SensorReading sensor, out double value)
    {
        value = 0;
        if (sensor.Value is not { } raw)
            return false;
        if (!double.IsFinite(raw) || raw < StatsJson.MinTemp || raw > StatsJson.MaxTemp)
            return false;
        value = raw;
        return true;
    }

    private static bool TryUsage(SensorReading sensor, out double value)
    {
        value = 0;
        if (sensor.Value is not { } raw)
            return false;
        if (!double.IsFinite(raw) || raw < StatsJson.MinUsage || raw > StatsJson.MaxUsage)
            return false;
        value = raw;
        return true;
    }
}
