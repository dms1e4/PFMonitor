using HomeCanvasPcStats.Core.Sampling;

namespace HomeCanvasPcStats.Tests;

internal sealed class FakeSamplingClock : ISamplingClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    public TimeSpan Monotonic { get; private set; }

    public int DelayCalls { get; private set; }

    public TimeSpan LastDelay { get; private set; }

    public Func<TimeSpan, CancellationToken, Task>? DelayOverride { get; set; }

    public void Advance(TimeSpan by) => Monotonic += by;

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        DelayCalls++;
        LastDelay = delay;
        cancellationToken.ThrowIfCancellationRequested();
        if (DelayOverride is { } over)
            return over(delay, cancellationToken);
        Monotonic += delay;
        return Task.CompletedTask;
    }
}

internal sealed class FakeCpuTimesProvider : ICpuTimesProvider
{
    public Func<int, CpuTimes> Handler { get; set; } = _ => new CpuTimes(1000, 2000, 1000);

    public Func<int, Exception?>? ErrorOnCall { get; set; }

    public int Calls { get; private set; }

    public CpuTimes Read()
    {
        Calls++;
        var error = ErrorOnCall?.Invoke(Calls);
        if (error is not null)
            throw error;
        return Handler(Calls);
    }
}

internal sealed class FakeSensorProvider : IHardwareSensorProvider
{
    public Func<int, HardwareSensorSnapshot> Handler { get; set; } = _ => EmptySnapshot;

    public Func<int, Exception?>? ErrorOnCall { get; set; }

    public int Calls { get; private set; }

    public static HardwareSensorSnapshot EmptySnapshot { get; } =
        new(null, Array.Empty<SensorReading>(), Array.Empty<GpuSensorSet>());

    public HardwareSensorSnapshot Read()
    {
        Calls++;
        var error = ErrorOnCall?.Invoke(Calls);
        if (error is not null)
            throw error;
        return Handler(Calls);
    }
}

internal sealed class FakeAdapterProvider : IGpuAdapterProvider
{
    public Func<int, IReadOnlyList<GpuAdapterInfo>> Handler { get; set; } =
        _ => Array.Empty<GpuAdapterInfo>();

    public Func<int, Exception?>? ErrorOnCall { get; set; }

    public int Calls { get; private set; }

    public IReadOnlyList<GpuAdapterInfo> Read()
    {
        Calls++;
        var error = ErrorOnCall?.Invoke(Calls);
        if (error is not null)
            throw error;
        return Handler(Calls);
    }
}

internal sealed class FakeGpuEngineProvider : IGpuEngineUsageProvider
{
    public Func<int, IReadOnlyList<GpuEngineCounter>> Handler { get; set; } =
        _ => Array.Empty<GpuEngineCounter>();

    public Func<int, Exception?>? ErrorOnCall { get; set; }

    public int Calls { get; private set; }

    public IReadOnlyList<GpuEngineCounter> Read()
    {
        Calls++;
        var error = ErrorOnCall?.Invoke(Calls);
        if (error is not null)
            throw error;
        return Handler(Calls);
    }
}

internal sealed class FakeHostEnvironment : IHostEnvironment
{
    public string HostName { get; set; } = "TEST-PC";

    public int ProcessorGroupCount { get; set; } = 1;
}
