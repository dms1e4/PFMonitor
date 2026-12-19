using HomeCanvasPcStats.Core.Sampling;

namespace HomeCanvasPcStats.Sampling;

/// <summary>
/// Composizione predefinita delle sorgenti Windows per il campionamento.
/// Il servizio HTTPS e la CLI <c>--once</c> verranno collegati nella Fase 3.
/// </summary>
public sealed class HostSamplingService : IDisposable
{
    private readonly LhmSensorProvider _sensors;
    private readonly PdhGpuEngineProvider _gpuEngines;

    public HostSamplingService(SamplingOptions? options = null)
    {
        _sensors = new LhmSensorProvider();
        _gpuEngines = new PdhGpuEngineProvider();
        Sampler = new StatsSampler(
            new WindowsCpuTimesProvider(),
            _sensors,
            new DxgiAdapterProvider(),
            _gpuEngines,
            new SystemSamplingClock(),
            new WindowsHostEnvironment(),
            options);
    }

    public StatsSampler Sampler { get; }

    public void Dispose()
    {
        Sampler.Dispose();
        _sensors.Dispose();
        _gpuEngines.Dispose();
    }
}
