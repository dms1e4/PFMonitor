namespace HomeCanvasPcStats.Core.Sampling;

/// <summary>Descrizione neutra di un adattatore DXGI.</summary>
public sealed record GpuAdapterInfo(
    string Name,
    GpuLuid Luid,
    bool IsSoftware,
    ulong DedicatedVideoMemoryBytes);

/// <summary>Selezione deterministica dell'adattatore GPU principale.</summary>
public static class GpuAdapterSelector
{
    /// <summary>
    /// Esclude gli adattatori software (es. Microsoft Basic Render Driver) e sceglie
    /// quello con più memoria video dedicata; a parità mantiene l'ordine di enumerazione.
    /// </summary>
    public static GpuAdapterInfo? SelectPrimary(IReadOnlyList<GpuAdapterInfo>? adapters)
    {
        if (adapters is null)
            return null;

        GpuAdapterInfo? best = null;
        foreach (var adapter in adapters)
        {
            if (adapter is null || adapter.IsSoftware)
                continue;
            if (best is null || adapter.DedicatedVideoMemoryBytes > best.DedicatedVideoMemoryBytes)
                best = adapter;
        }

        return best;
    }
}
