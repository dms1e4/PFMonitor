using System.ComponentModel;
using System.Diagnostics;
using HomeCanvasPcStats.Core.Sampling;

namespace HomeCanvasPcStats.Sampling;

/// <summary>
/// Lettura dei contatori PDH <c>GPU Engine</c> tramite <see cref="PerformanceCounter"/>.
/// I contatori di istanza vengono riusati tra letture perché <c>NextValue()</c> richiede
/// due campioni per i contatori di frequenza; il campione freddo del sampler fa da priming.
/// </summary>
public sealed class PdhGpuEngineProvider : IGpuEngineUsageProvider, IDisposable
{
    private const string CategoryName = "GPU Engine";
    private const string CounterName = "Utilization Percentage";

    private readonly Dictionary<string, PerformanceCounter> _counters = new(StringComparer.Ordinal);
    private bool _disposed;

    public IReadOnlyList<GpuEngineCounter> Read()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var category = new PerformanceCounterCategory(CategoryName);
        var instances = category.GetInstanceNames();
        var present = new HashSet<string>(instances, StringComparer.Ordinal);

        var stale = new List<string>();
        foreach (var name in _counters.Keys)
            if (!present.Contains(name))
                stale.Add(name);
        foreach (var name in stale)
            RemoveCounter(name);

        var readings = new List<GpuEngineCounter>(instances.Length);
        foreach (var instance in instances)
        {
            var created = false;
            if (!_counters.TryGetValue(instance, out var counter))
            {
                try
                {
                    counter = new PerformanceCounter(CategoryName, CounterName, instance, readOnly: true);
                }
                catch (Exception)
                {
                    continue;
                }

                _counters[instance] = counter;
                created = true;
            }

            try
            {
                // NextValue() richiede due campioni: il primo su un contatore nuovo
                // serve solo da priming e non viene esposto (niente 0 artificiali).
                var value = counter.NextValue();
                if (!created && float.IsFinite(value))
                    readings.Add(new GpuEngineCounter(instance, value));
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                RemoveCounter(instance);
            }
        }

        return readings;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        foreach (var name in _counters.Keys.ToList())
            RemoveCounter(name);
    }

    private void RemoveCounter(string instance)
    {
        if (_counters.Remove(instance, out var counter))
            counter.Dispose();
    }
}
