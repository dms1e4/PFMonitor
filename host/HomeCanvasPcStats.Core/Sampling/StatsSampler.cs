using System.Globalization;

namespace HomeCanvasPcStats.Core.Sampling;

/// <summary>
/// Coordina il campionamento CPU, GPU e temperature: serializza le letture,
/// condivide la cache breve tra richieste concorrenti, isola gli errori per
/// metrica e gestisce baseline e campione freddo.
/// </summary>
public sealed class StatsSampler : IDisposable
{
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    private readonly ICpuTimesProvider _cpuTimes;
    private readonly IHardwareSensorProvider _sensors;
    private readonly IGpuAdapterProvider _adapters;
    private readonly IGpuEngineUsageProvider _gpuEngines;
    private readonly ISamplingClock _clock;
    private readonly IHostEnvironment _environment;
    private readonly SamplingOptions _options;
    private readonly CpuUsageTracker _cpuTracker;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private StatsSnapshot? _cached;
    private TimeSpan _cachedAt;
    private bool _hasSampled;
    private TimeSpan _lastSampleMonotonic;
    private TimeSpan? _lastCpuMonotonic;

    public StatsSampler(
        ICpuTimesProvider cpuTimes,
        IHardwareSensorProvider sensors,
        IGpuAdapterProvider adapters,
        IGpuEngineUsageProvider gpuEngines,
        ISamplingClock clock,
        IHostEnvironment environment,
        SamplingOptions? options = null)
    {
        _cpuTimes = cpuTimes ?? throw new ArgumentNullException(nameof(cpuTimes));
        _sensors = sensors ?? throw new ArgumentNullException(nameof(sensors));
        _adapters = adapters ?? throw new ArgumentNullException(nameof(adapters));
        _gpuEngines = gpuEngines ?? throw new ArgumentNullException(nameof(gpuEngines));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _options = options ?? new SamplingOptions();
        _options.Validate();
        _cpuTracker = new CpuUsageTracker(_options.CpuBaselineMaxGap);
    }

    public async ValueTask<StatsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = _clock.Monotonic;
            if (_cached is not null && now - _cachedAt <= _options.CacheDuration)
                return _cached;

            var gap = _hasSampled ? now - _lastSampleMonotonic : TimeSpan.MaxValue;
            var cold = !_hasSampled || gap > _options.IdleTimeout || gap > _options.CpuBaselineMaxGap;

            var snapshot = cold
                ? await SampleColdAsync(cancellationToken).ConfigureAwait(false)
                : SampleWarm();

            _cached = snapshot;
            _cachedAt = _clock.Monotonic;
            _lastSampleMonotonic = _cachedAt;
            _hasSampled = true;
            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private async ValueTask<StatsSnapshot> SampleColdAsync(CancellationToken cancellationToken)
    {
        _cpuTracker.Reset();
        _lastCpuMonotonic = null;

        // Prima lettura dei sensori e degli adattatori: serve anche a capire se
        // il fallback PDH è necessario. I tempi lenti di apertura LHM/PDH restano
        // fuori dall'intervallo tra le due letture CPU.
        var sensorsFirst = TryReadSensors();
        var adapters = TryReadAdapters();
        var needsPdh = NeedsPdhFallback(sensorsFirst, adapters);
        var primedPdh = false;
        if (needsPdh)
            primedPdh = TryReadGpuEngines() is not null;

        // Baseline CPU.
        var cpuFirst = ReadCpuSupported ? TryReadCpuTimes() : null;
        if (cpuFirst is { } first)
        {
            _cpuTracker.Update(first, TimeSpan.Zero);
            _lastCpuMonotonic = _clock.Monotonic;
        }

        await _clock.DelayAsync(_options.ColdSampleGap, cancellationToken).ConfigureAwait(false);

        // Seconda lettura: delta CPU e valori correnti.
        double? cpuUsage = null;
        if (ReadCpuSupported)
        {
            var cpuSecond = TryReadCpuTimes();
            if (cpuSecond is { } second)
            {
                var now = _clock.Monotonic;
                var elapsed = _lastCpuMonotonic is { } last ? now - last : TimeSpan.Zero;
                var update = _cpuTracker.Update(second, elapsed);
                cpuUsage = update.Usage;
                _lastCpuMonotonic = now;
            }
        }

        var sensors = TryReadSensors();
        var engines = primedPdh ? TryReadGpuEngines() : null;

        return BuildSnapshot(cpuUsage, sensors, adapters, engines);
    }

    private StatsSnapshot SampleWarm()
    {
        double? cpuUsage = null;
        if (ReadCpuSupported)
        {
            var cpu = TryReadCpuTimes();
            if (cpu is { } times)
            {
                var now = _clock.Monotonic;
                var elapsed = _lastCpuMonotonic is { } last ? now - last : TimeSpan.Zero;
                var update = _cpuTracker.Update(times, elapsed);
                cpuUsage = update.Usage;
                _lastCpuMonotonic = now;
            }
        }

        var sensors = TryReadSensors();
        var adapters = TryReadAdapters();
        var engines = NeedsPdhFallback(sensors, adapters) ? TryReadGpuEngines() : null;

        return BuildSnapshot(cpuUsage, sensors, adapters, engines);
    }

    private static bool NeedsPdhFallback(
        HardwareSensorSnapshot? sensors,
        IReadOnlyList<GpuAdapterInfo>? adapters)
    {
        var adapter = GpuAdapterSelector.SelectPrimary(adapters);
        if (adapter is null)
            return false;
        var gpu = SensorSelector.SelectPrimaryGpu(sensors?.Gpus, adapter.Name);
        return gpu is null || SensorSelector.SelectGpuLoad(gpu.Loads) is null;
    }

    private bool ReadCpuSupported => _environment.ProcessorGroupCount <= 1;

    private StatsSnapshot BuildSnapshot(
        double? cpuUsage,
        HardwareSensorSnapshot? sensors,
        IReadOnlyList<GpuAdapterInfo>? adapters,
        IReadOnlyList<GpuEngineCounter>? engines)
    {
        var issues = new List<string>();

        if (cpuUsage is null)
            issues.Add(IssueCodes.CpuUsageUnavailable);
        var cpuTemp = sensors is null ? null : SensorSelector.SelectCpuTemperature(sensors.CpuTemperatures);
        if (cpuTemp is null)
            issues.Add(IssueCodes.CpuTempUnavailable);

        var adapter = GpuAdapterSelector.SelectPrimary(adapters);
        var gpu = SensorSelector.SelectPrimaryGpu(sensors?.Gpus, adapter?.Name);

        double? gpuUsage = gpu is null ? null : SensorSelector.SelectGpuLoad(gpu.Loads);
        if (gpuUsage is null && adapter is not null && engines is not null)
            gpuUsage = PdhGpuEngine.AggregateForLuid(engines, adapter.Luid);
        if (gpuUsage is null)
            issues.Add(IssueCodes.GpuUsageUnavailable);

        GpuTemperatureSelection gpuTemperature = gpu is null
            ? new GpuTemperatureSelection(null, null)
            : SensorSelector.SelectGpuTemperature(gpu.Temperatures);
        if (gpuTemperature.Temp is null)
            issues.Add(IssueCodes.GpuTempUnavailable);

        var cpuName = CleanName(sensors?.CpuName);
        var gpuName = CleanName(gpu?.Name) ?? CleanName(adapter?.Name);
        var host = NormalizeHostName(_environment.HostName);
        var time = _clock.UtcNow.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture);

        return new StatsSnapshot(
            StatsSnapshot.CurrentSchema,
            host,
            time,
            new CpuStats(cpuName, cpuUsage, cpuTemp),
            new GpuStats(
                gpuName,
                gpuUsage,
                gpuTemperature.Temp,
                gpuTemperature.Temp is null ? null : gpuTemperature.TempKind),
            issues);
    }

    private CpuTimes? TryReadCpuTimes()
    {
        try
        {
            return _cpuTimes.Read();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private HardwareSensorSnapshot? TryReadSensors()
    {
        try
        {
            return _sensors.Read();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private IReadOnlyList<GpuAdapterInfo>? TryReadAdapters()
    {
        try
        {
            return _adapters.Read();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private IReadOnlyList<GpuEngineCounter>? TryReadGpuEngines()
    {
        try
        {
            return _gpuEngines.Read();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? CleanName(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NormalizeHostName(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return "unknown";
        return trimmed.Length <= StatsJson.MaxHostLength ? trimmed : trimmed[..StatsJson.MaxHostLength];
    }
}
