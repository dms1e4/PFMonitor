using HomeCanvasPcStats.Core;
using HomeCanvasPcStats.Core.Sampling;
using HomeCanvasPcStats.Sampling;

namespace HomeCanvasPcStats.Host.Tests;

public class HostSamplingTests
{
    [Fact]
    public void WindowsHostEnvironmentReportsMachineNameAndAtLeastOneProcessorGroup()
    {
        var environment = new WindowsHostEnvironment();

        Assert.False(string.IsNullOrWhiteSpace(environment.HostName));
        Assert.True(environment.ProcessorGroupCount >= 1);
    }

    [Fact]
    public void WindowsCpuTimesProviderReadsMonotonicCounters()
    {
        var provider = new WindowsCpuTimesProvider();

        var first = provider.Read();
        Thread.Sleep(20);
        var second = provider.Read();

        Assert.True(second.Idle >= first.Idle);
        Assert.True(second.Kernel >= first.Kernel);
        Assert.True(second.User >= first.User);
        Assert.True((UInt128)second.Kernel + second.User > 0);
    }

    [Fact]
    public void DxgiAdapterProviderEnumeratesWithoutThrowing()
    {
        var provider = new DxgiAdapterProvider();

        var adapters = provider.Read();

        Assert.NotNull(adapters);
        foreach (var adapter in adapters)
        {
            Assert.NotNull(adapter);
            Assert.NotNull(adapter.Name);
        }
    }

    [Fact]
    public void HostComponentsCanBeCreatedAndDisposedIdempotently()
    {
        var sensors = new LhmSensorProvider();
        sensors.Dispose();
        sensors.Dispose();

        var engines = new PdhGpuEngineProvider();
        engines.Dispose();
        engines.Dispose();

        var service = new HostSamplingService();
        service.Dispose();
        service.Dispose();
    }

    [Fact]
    public async Task SamplerUsesRealWindowsCpuTimesAndProducesValidContract()
    {
        var environment = new WindowsHostEnvironment();
        var options = new SamplingOptions
        {
            ColdSampleGap = TimeSpan.FromMilliseconds(50),
        };
        using var sampler = new StatsSampler(
            new WindowsCpuTimesProvider(),
            new EmptySensors(),
            new EmptyAdapters(),
            new EmptyEngines(),
            new SystemSamplingClock(),
            environment,
            options);

        var snapshot = await sampler.GetSnapshotAsync();
        var json = StatsJson.Serialize(snapshot);
        var parsed = StatsJson.Parse(json);

        Assert.Equal(1, parsed.Schema);
        Assert.Equal(environment.HostName, parsed.Host);
        Assert.Null(parsed.Cpu.Temp);
        Assert.Null(parsed.Gpu.Temp);
        Assert.Null(parsed.Gpu.TempKind);
        Assert.Null(parsed.Cpu.Name);
        Assert.Null(parsed.Gpu.Name);
        Assert.Contains(IssueCodes.CpuTempUnavailable, parsed.Issues);
        Assert.Contains(IssueCodes.GpuTempUnavailable, parsed.Issues);
        Assert.Contains(IssueCodes.GpuUsageUnavailable, parsed.Issues);

        if (environment.ProcessorGroupCount > 1)
        {
            Assert.Null(parsed.Cpu.Usage);
            Assert.Contains(IssueCodes.CpuUsageUnavailable, parsed.Issues);
        }
        else
        {
            Assert.NotNull(parsed.Cpu.Usage);
            Assert.InRange(parsed.Cpu.Usage!.Value, 0.0, 100.0);
            Assert.DoesNotContain(IssueCodes.CpuUsageUnavailable, parsed.Issues);
        }

        Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class EmptySensors : IHardwareSensorProvider
    {
        public HardwareSensorSnapshot Read() =>
            new(null, Array.Empty<SensorReading>(), Array.Empty<GpuSensorSet>());
    }

    private sealed class EmptyAdapters : IGpuAdapterProvider
    {
        public IReadOnlyList<GpuAdapterInfo> Read() => Array.Empty<GpuAdapterInfo>();
    }

    private sealed class EmptyEngines : IGpuEngineUsageProvider
    {
        public IReadOnlyList<GpuEngineCounter> Read() => Array.Empty<GpuEngineCounter>();
    }
}
