using HomeCanvasPcStats.Core;
using HomeCanvasPcStats.Core.Sampling;

namespace HomeCanvasPcStats.Tests;

public class StatsSamplerTests
{
    private static readonly GpuAdapterInfo AmdAdapter =
        new("AMD Radeon RX 7600", new GpuLuid(0, 0xFDB4), false, 8UL << 30);

    private static readonly GpuAdapterInfo SoftwareAdapter =
        new("Microsoft Basic Render Driver", new GpuLuid(0, 0x1171F), true, 16UL << 30);

    private sealed class Harness
    {
        public FakeSamplingClock Clock { get; } = new();
        public FakeCpuTimesProvider Cpu { get; } = new();
        public FakeSensorProvider Sensors { get; } = new();
        public FakeAdapterProvider Adapters { get; } = new();
        public FakeGpuEngineProvider Engines { get; } = new();
        public FakeHostEnvironment Environment { get; } = new();
        public StatsSampler Sampler { get; }

        public Harness(SamplingOptions? options = null)
        {
            Sampler = new StatsSampler(
                Cpu,
                Sensors,
                Adapters,
                Engines,
                Clock,
                Environment,
                options);
        }
    }

    private static HardwareSensorSnapshot RichSensors(
        double cpuPackage = 55,
        double gpuCore = 61,
        double? gpuLoad = 33)
    {
        var loads = gpuLoad is null
            ? Array.Empty<SensorReading>()
            : [new SensorReading("Load GPU Core", gpuLoad)];
        return new HardwareSensorSnapshot(
            "Intel Core i5-11400F",
            [new SensorReading("CPU Package", cpuPackage)],
            [
                new GpuSensorSet(
                    "AMD Radeon RX 7600",
                    loads,
                    [
                        new SensorReading("GPU Core", gpuCore),
                        new SensorReading("GPU Hot Spot", 70),
                    ]),
            ]);
    }

    private static void UseRichGpu(Harness h)
    {
        h.Sensors.Handler = _ => RichSensors();
        h.Adapters.Handler = _ => [SoftwareAdapter, AmdAdapter];
        h.Engines.Handler = _ => Array.Empty<GpuEngineCounter>();
    }

    private static void UseCpu75Percent(FakeCpuTimesProvider cpu)
    {
        cpu.Handler = call => call switch
        {
            1 => new CpuTimes(1000, 2000, 1000),
            2 => new CpuTimes(1250, 2500, 1500),
            _ => new CpuTimes(1300, 2600, 1600),
        };
    }

    [Fact]
    public async Task ColdSampleReadsTwiceComputesDeltaAndBuildsCompleteSnapshot()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        UseRichGpu(h);

        var snapshot = await h.Sampler.GetSnapshotAsync();

        Assert.Equal(1, snapshot.Schema);
        Assert.Equal("TEST-PC", snapshot.Host);
        Assert.Equal("2026-12-19T12:00:00Z", snapshot.Time);
        Assert.Equal(new CpuStats("Intel Core i5-11400F", 75.0, 55.0), snapshot.Cpu);
        Assert.Equal(new GpuStats("AMD Radeon RX 7600", 33.0, 61.0, "core"), snapshot.Gpu);
        Assert.Empty(snapshot.Issues);

        Assert.Equal(2, h.Cpu.Calls);
        Assert.Equal(2, h.Sensors.Calls);
        Assert.Equal(1, h.Adapters.Calls);
        Assert.Equal(0, h.Engines.Calls);
        Assert.Equal(1, h.Clock.DelayCalls);
        Assert.Equal(TimeSpan.FromMilliseconds(350), h.Clock.LastDelay);

        var json = StatsJson.Serialize(snapshot);
        Assert.Contains("\"usage\":75", json);
        Assert.Contains("\"tempKind\":\"core\"", json);
        var parsed = StatsJson.Parse(json);
        Assert.Equal(snapshot.Cpu, parsed.Cpu);
        Assert.Equal(snapshot.Gpu, parsed.Gpu);
    }

    [Fact]
    public async Task CacheReusesRecentSampleThenWarmSampleUsesOneRead()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        UseRichGpu(h);

        var first = await h.Sampler.GetSnapshotAsync();
        var cached = await h.Sampler.GetSnapshotAsync();

        Assert.Same(first, cached);
        Assert.Equal(2, h.Cpu.Calls);
        Assert.Equal(2, h.Sensors.Calls);
        Assert.Equal(1, h.Clock.DelayCalls);

        h.Clock.Advance(TimeSpan.FromMilliseconds(1001));
        h.Clock.UtcNow = h.Clock.UtcNow.AddSeconds(2);
        var warm = await h.Sampler.GetSnapshotAsync();

        Assert.NotSame(first, warm);
        Assert.Equal(75.0, warm.Cpu.Usage!.Value, 6);
        Assert.Equal("2026-12-19T12:00:02Z", warm.Time);
        Assert.Equal(3, h.Cpu.Calls);
        Assert.Equal(3, h.Sensors.Calls);
        Assert.Equal(1, h.Clock.DelayCalls);
    }

    [Fact]
    public async Task IdleBeyondFifteenSecondsRebuildsBaselineWithColdSample()
    {
        var h = new Harness();
        h.Cpu.Handler = call => call switch
        {
            1 => new CpuTimes(1000, 2000, 1000),
            2 => new CpuTimes(1250, 2500, 1500), // 75%
            3 => new CpuTimes(10_000, 20_000, 10_000),
            4 => new CpuTimes(10_000, 21_500, 10_500), // 100% con la nuova baseline
            5 => new CpuTimes(11_000, 23_000, 11_500), // 60% delta caldo
            _ => throw new InvalidOperationException("Unexpected read"),
        };
        UseRichGpu(h);

        var first = await h.Sampler.GetSnapshotAsync();
        Assert.Equal(75.0, first.Cpu.Usage!.Value, 6);

        h.Clock.Advance(TimeSpan.FromSeconds(16));
        var afterIdle = await h.Sampler.GetSnapshotAsync();

        Assert.Equal(100.0, afterIdle.Cpu.Usage!.Value, 6);
        Assert.Equal(4, h.Cpu.Calls);
        Assert.Equal(2, h.Clock.DelayCalls);

        h.Clock.Advance(TimeSpan.FromSeconds(2));
        var warm = await h.Sampler.GetSnapshotAsync();
        Assert.Equal(60.0, warm.Cpu.Usage!.Value, 6);
        Assert.Equal(5, h.Cpu.Calls);
        Assert.Equal(2, h.Clock.DelayCalls);
    }

    [Fact]
    public async Task GapBeyondCpuBaselineMaxGapIsColdEvenBeforeIdleTimeout()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        UseRichGpu(h);

        await h.Sampler.GetSnapshotAsync();
        h.Clock.Advance(TimeSpan.FromSeconds(6));
        await h.Sampler.GetSnapshotAsync();

        Assert.Equal(4, h.Cpu.Calls);
        Assert.Equal(2, h.Clock.DelayCalls);
    }

    [Fact]
    public async Task MoreThanOneProcessorGroupMakesCpuUsageUnavailableWithoutReading()
    {
        var h = new Harness();
        h.Environment.ProcessorGroupCount = 2;
        UseRichGpu(h);

        var snapshot = await h.Sampler.GetSnapshotAsync();

        Assert.Null(snapshot.Cpu.Usage);
        Assert.Equal(["cpu_usage_unavailable"], snapshot.Issues);
        Assert.Equal(0, h.Cpu.Calls);
        Assert.Equal(33.0, snapshot.Gpu.Usage);
        Assert.Equal(61.0, snapshot.Gpu.Temp);
    }

    [Fact]
    public async Task CpuErrorDoesNotPreventGpuCollection()
    {
        var h = new Harness();
        h.Cpu.ErrorOnCall = _ => new InvalidOperationException("cpu failure");
        UseRichGpu(h);

        var snapshot = await h.Sampler.GetSnapshotAsync();

        Assert.Null(snapshot.Cpu.Usage);
        Assert.Equal(55.0, snapshot.Cpu.Temp);
        Assert.Equal(new GpuStats("AMD Radeon RX 7600", 33.0, 61.0, "core"), snapshot.Gpu);
        Assert.Equal(["cpu_usage_unavailable"], snapshot.Issues);
    }

    [Fact]
    public async Task SensorErrorKeepsCpuUsageAndUsesPdhFallbackWithAdapterName()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        h.Sensors.ErrorOnCall = _ => new InvalidOperationException("lhm failure");
        h.Adapters.Handler = _ => [SoftwareAdapter, AmdAdapter];
        h.Engines.Handler = _ =>
        [
            new GpuEngineCounter("pid_1_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", 40),
            new GpuEngineCounter("pid_2_luid_0x00000000_0x0000FDB4_phys_0_eng_1_engtype_Copy", 20),
            new GpuEngineCounter("pid_3_luid_0x00000000_0x0001171F_phys_0_eng_0_engtype_3D", 90),
        ];

        var snapshot = await h.Sampler.GetSnapshotAsync();

        Assert.Equal(new CpuStats(null, 75.0, null), snapshot.Cpu);
        Assert.Equal(new GpuStats("AMD Radeon RX 7600", 40.0, null, null), snapshot.Gpu);
        Assert.Equal(["cpu_temp_unavailable", "gpu_temp_unavailable"], snapshot.Issues);
    }

    [Fact]
    public async Task MissingLhmGpuLoadFallsBackToPdhWhileKeepingLhmTemperatures()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        h.Sensors.Handler = _ => RichSensors(gpuLoad: null);
        h.Adapters.Handler = _ => [SoftwareAdapter, AmdAdapter];
        h.Engines.Handler = _ =>
        [
            new GpuEngineCounter("pid_1_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", 25),
            new GpuEngineCounter("pid_2_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", 15),
            new GpuEngineCounter("pid_3_luid_0x00000000_0x0000FDB4_phys_0_eng_1_engtype_Copy", 30),
        ];

        var snapshot = await h.Sampler.GetSnapshotAsync();

        Assert.Equal(new GpuStats("AMD Radeon RX 7600", 40.0, 61.0, "core"), snapshot.Gpu);
        Assert.Equal(55.0, snapshot.Cpu.Temp);
        Assert.Empty(snapshot.Issues);
        Assert.Equal(2, h.Engines.Calls);
    }

    [Fact]
    public async Task PdhErrorAndMissingGpuAdapterOnlyAffectGpuUsage()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        h.Sensors.Handler = _ => RichSensors(gpuLoad: null);
        h.Adapters.ErrorOnCall = _ => new InvalidOperationException("dxgi failure");
        h.Engines.ErrorOnCall = _ => new InvalidOperationException("pdh failure");

        var snapshot = await h.Sampler.GetSnapshotAsync();

        Assert.Equal(new CpuStats("Intel Core i5-11400F", 75.0, 55.0), snapshot.Cpu);
        Assert.Equal(new GpuStats("AMD Radeon RX 7600", null, 61.0, "core"), snapshot.Gpu);
        Assert.Equal(["gpu_usage_unavailable"], snapshot.Issues);
    }

    [Fact]
    public async Task AdapterErrorStillUsesLhmGpuUsage()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        UseRichGpu(h);
        h.Adapters.ErrorOnCall = _ => new InvalidOperationException("dxgi failure");

        var snapshot = await h.Sampler.GetSnapshotAsync();

        Assert.Equal(33.0, snapshot.Gpu.Usage);
        Assert.Empty(snapshot.Issues);
    }

    [Fact]
    public async Task InvalidSensorReadingsBecomeNullWithIssuesAndHotspotKindIsPreserved()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        h.Sensors.Handler = _ => new HardwareSensorSnapshot(
            "CPU",
            [new SensorReading("CPU Package", 500)],
            [
                new GpuSensorSet(
                    "AMD Radeon RX 7600",
                    [new SensorReading("Load GPU Core", 150)],
                    [new SensorReading("GPU Core", null), new SensorReading("GPU Hot Spot", 77)]),
            ]);
        h.Adapters.Handler = _ => [AmdAdapter];
        h.Engines.Handler = _ => Array.Empty<GpuEngineCounter>();

        var snapshot = await h.Sampler.GetSnapshotAsync();

        Assert.Equal(new CpuStats("CPU", 75.0, null), snapshot.Cpu);
        Assert.Equal(new GpuStats("AMD Radeon RX 7600", null, 77.0, "hotspot"), snapshot.Gpu);
        Assert.Equal(["cpu_temp_unavailable", "gpu_usage_unavailable"], snapshot.Issues);
    }

    [Fact]
    public async Task AllFailuresProduceNullJsonWithAllIssues()
    {
        var h = new Harness();
        h.Cpu.ErrorOnCall = _ => new InvalidOperationException("cpu");
        h.Sensors.ErrorOnCall = _ => new InvalidOperationException("lhm");
        h.Adapters.ErrorOnCall = _ => new InvalidOperationException("dxgi");
        h.Engines.ErrorOnCall = _ => new InvalidOperationException("pdh");

        var snapshot = await h.Sampler.GetSnapshotAsync();

        Assert.Equal(new CpuStats(null, null, null), snapshot.Cpu);
        Assert.Equal(new GpuStats(null, null, null, null), snapshot.Gpu);
        Assert.Equal(
            ["cpu_usage_unavailable", "cpu_temp_unavailable", "gpu_usage_unavailable", "gpu_temp_unavailable"],
            snapshot.Issues);

        const string expected =
            """{"schema":1,"host":"TEST-PC","time":"2026-12-19T12:00:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null},"issues":["cpu_usage_unavailable","cpu_temp_unavailable","gpu_usage_unavailable","gpu_temp_unavailable"]}""";
        var json = StatsJson.Serialize(snapshot);
        Assert.Equal(expected, json);

        var parsed = StatsJson.Parse(json);
        Assert.Equal(new CpuStats(null, null, null), parsed.Cpu);
        Assert.Equal(new GpuStats(null, null, null, null), parsed.Gpu);
        Assert.Equal(snapshot.Issues, parsed.Issues);
    }

    [Fact]
    public async Task ConcurrentRequestsShareOneInFlightSample()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        UseRichGpu(h);

        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Clock.DelayOverride = async (delay, _) =>
        {
            entered.TrySetResult(true);
            await release.Task.ConfigureAwait(false);
            h.Clock.Advance(delay);
        };

        var firstTask = h.Sampler.GetSnapshotAsync().AsTask();
        await entered.Task;

        var secondTask = h.Sampler.GetSnapshotAsync().AsTask();
        Assert.False(firstTask.IsCompleted);

        release.SetResult(true);
        var results = await Task.WhenAll(firstTask, secondTask);

        Assert.Same(results[0], results[1]);
        Assert.Equal(2, h.Cpu.Calls);
        Assert.Equal(2, h.Sensors.Calls);
        Assert.Equal(1, h.Clock.DelayCalls);
        Assert.Equal(75.0, results[0].Cpu.Usage!.Value, 6);
    }

    [Fact]
    public async Task CancellationDuringColdDelayReleasesGateAndPropagates()
    {
        var h = new Harness();
        UseCpu75Percent(h.Cpu);
        UseRichGpu(h);

        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Clock.DelayOverride = async (_, cancellationToken) =>
        {
            entered.TrySetResult(true);
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        };

        using var cts = new CancellationTokenSource();
        var canceledTask = h.Sampler.GetSnapshotAsync(cts.Token).AsTask();
        await entered.Task;
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceledTask);

        h.Clock.DelayOverride = null;
        var snapshot = await h.Sampler.GetSnapshotAsync();
        Assert.Equal(75.0, snapshot.Cpu.Usage!.Value, 6);
    }

    [Fact]
    public void InvalidOptionsAreRejected()
    {
        var clock = new FakeSamplingClock();
        var cpu = new FakeCpuTimesProvider();
        var sensors = new FakeSensorProvider();
        var adapters = new FakeAdapterProvider();
        var engines = new FakeGpuEngineProvider();
        var env = new FakeHostEnvironment();

        Assert.Throws<ArgumentOutOfRangeException>(() => new StatsSampler(
            cpu, sensors, adapters, engines, clock, env,
            new SamplingOptions { ColdSampleGap = TimeSpan.Zero }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StatsSampler(
            cpu, sensors, adapters, engines, clock, env,
            new SamplingOptions { CacheDuration = TimeSpan.Zero }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StatsSampler(
            cpu, sensors, adapters, engines, clock, env,
            new SamplingOptions { IdleTimeout = TimeSpan.Zero }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StatsSampler(
            cpu, sensors, adapters, engines, clock, env,
            new SamplingOptions { CpuBaselineMaxGap = TimeSpan.Zero }));
    }
}
