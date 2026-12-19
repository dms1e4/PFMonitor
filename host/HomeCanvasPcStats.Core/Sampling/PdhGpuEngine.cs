using System.Globalization;
using System.Text.RegularExpressions;

namespace HomeCanvasPcStats.Core.Sampling;

/// <summary>LUID DXGI nel formato alto/basso usato anche nei nomi istanza PDH.</summary>
public readonly record struct GpuLuid(uint High, uint Low)
{
    public static bool TryParse(string? text, out GpuLuid luid)
    {
        luid = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var parts = text.Trim().Split('_');
        if (parts.Length != 2)
            return false;
        if (!TryParsePart(parts[0], out var high) || !TryParsePart(parts[1], out var low))
            return false;

        luid = new GpuLuid(high, low);
        return true;
    }

    public static bool TryParseInstance(string? instanceName, out GpuLuid luid)
    {
        luid = default;
        if (!PdhGpuEngine.TryParseInstanceName(instanceName, out var key))
            return false;
        luid = key.Luid;
        return true;
    }

    public override string ToString() => $"0x{High:X8}_0x{Low:X8}";

    private static bool TryParsePart(string part, out uint value)
    {
        value = 0;
        if (part.Length is < 3 or > 10 || part[0] != '0' || (part[1] != 'x' && part[1] != 'X'))
            return false;

        return uint.TryParse(
            part.AsSpan(2),
            NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture,
            out value);
    }
}

/// <summary>Nome istanza PDH <c>GPU Engine</c> scomposto nelle sue parti.</summary>
public readonly record struct GpuEngineInstanceKey(
    int ProcessId,
    GpuLuid Luid,
    int PhysicalEngine,
    int Engine,
    string EngineType);

/// <summary>Lettura grezza di un contatore di istanza PDH <c>GPU Engine</c>.</summary>
public sealed record GpuEngineCounter(string InstanceName, double Value);

/// <summary>
/// Parsing dei nomi istanza PDH <c>GPU Engine</c> e aggregazione dell'utilizzo
/// per engine fisico dell'adattatore selezionato.
/// </summary>
public static class PdhGpuEngine
{
    // Esempio: pid_1234_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D
    private static readonly Regex InstancePattern = new(
        @"^pid_(?<pid>\d+)_luid_(?<high>0[xX][0-9a-fA-F]{1,8})_(?<low>0[xX][0-9a-fA-F]{1,8})_phys_(?<phys>\d+)_eng_(?<eng>\d+)_engtype_(?<type>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool TryParseInstanceName(string? instanceName, out GpuEngineInstanceKey key)
    {
        key = default;
        if (string.IsNullOrEmpty(instanceName))
            return false;

        var match = InstancePattern.Match(instanceName);
        if (!match.Success)
            return false;

        if (!int.TryParse(match.Groups["pid"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var pid) ||
            !int.TryParse(match.Groups["phys"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var phys) ||
            !int.TryParse(match.Groups["eng"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var eng) ||
            !GpuLuid.TryParse($"{match.Groups["high"].Value}_{match.Groups["low"].Value}", out var luid))
        {
            return false;
        }

        key = new GpuEngineInstanceKey(pid, luid, phys, eng, match.Groups["type"].Value);
        return true;
    }

    /// <summary>
    /// Filtra le istanze per il LUID indicato, somma i valori dei processi per ogni
    /// engine fisico <c>(phys, eng)</c> e restituisce il massimo tra gli engine.
    /// Restituisce <c>null</c> se non ci sono letture valide per il LUID.
    /// </summary>
    public static double? AggregateForLuid(IEnumerable<GpuEngineCounter>? counters, GpuLuid targetLuid)
    {
        if (counters is null)
            return null;

        var perEngine = new Dictionary<(int PhysicalEngine, int Engine), double>();
        foreach (var counter in counters)
        {
            if (counter is null || string.IsNullOrEmpty(counter.InstanceName))
                continue;
            if (!double.IsFinite(counter.Value) || counter.Value < 0)
                continue;
            if (!TryParseInstanceName(counter.InstanceName, out var key) || key.Luid != targetLuid)
                continue;

            var engineKey = (key.PhysicalEngine, key.Engine);
            perEngine.TryGetValue(engineKey, out var sum);
            perEngine[engineKey] = sum + counter.Value;
        }

        if (perEngine.Count == 0)
            return null;

        double max = 0;
        foreach (var value in perEngine.Values)
            if (value > max)
                max = value;

        if (!double.IsFinite(max))
            return null;

        return Math.Clamp(max, 0.0, 100.0);
    }
}
