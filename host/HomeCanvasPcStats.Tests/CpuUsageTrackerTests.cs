using HomeCanvasPcStats.Core.Sampling;

namespace HomeCanvasPcStats.Tests;

public class CpuUsageTrackerTests
{
    [Fact]
    public void FirstSampleIsBaselineWithoutUsage()
    {
        var tracker = new CpuUsageTracker();

        var update = tracker.Update(new CpuTimes(1000, 2000, 1000), TimeSpan.FromSeconds(1));

        Assert.True(update.Baseline);
        Assert.Null(update.Usage);
        Assert.True(tracker.HasBaseline);
    }

    [Fact]
    public void ComputesDeltaExcludingIdleIncludedInKernel()
    {
        var tracker = new CpuUsageTracker();
        tracker.Update(new CpuTimes(1000, 2000, 1000), TimeSpan.Zero);

        // delta kernel 1500 (di cui 1000 idle), delta user 500 => totale 2000, busy 1000 => 50%.
        var update = tracker.Update(new CpuTimes(2000, 3500, 1500), TimeSpan.FromSeconds(1));

        Assert.False(update.Baseline);
        Assert.Equal(50.0, update.Usage!.Value, 6);
    }

    [Fact]
    public void ComputesZeroAndHundredPercent()
    {
        Assert.True(CpuUsageTracker.TryCompute(
            new CpuTimes(100, 200, 100),
            new CpuTimes(500, 600, 100),
            out var idle));
        Assert.Equal(0.0, idle, 6);

        Assert.True(CpuUsageTracker.TryCompute(
            new CpuTimes(100, 200, 100),
            new CpuTimes(100, 400, 200),
            out var busy));
        Assert.Equal(100.0, busy, 6);
    }

    [Fact]
    public void GapBeyondMaxResetsBaselineInsteadOfProducingArtificialUsage()
    {
        var tracker = new CpuUsageTracker(TimeSpan.FromSeconds(5));
        tracker.Update(new CpuTimes(1000, 2000, 1000), TimeSpan.Zero);

        var afterSleep = tracker.Update(new CpuTimes(100_000, 200_000, 100_000), TimeSpan.FromSeconds(6));
        Assert.True(afterSleep.Baseline);
        Assert.Null(afterSleep.Usage);

        // La nuova baseline è il campione dopo il sonno: il delta successivo parte da lì.
        var next = tracker.Update(new CpuTimes(101_000, 201_500, 100_500), TimeSpan.FromSeconds(1));
        Assert.False(next.Baseline);
        Assert.Equal(50.0, next.Usage!.Value, 6);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 1, 0)]
    public void DecreasingCountersResetBaseline(ulong idle, ulong kernel, ulong user)
    {
        var tracker = new CpuUsageTracker();
        tracker.Update(new CpuTimes(1000, 2000, 1000), TimeSpan.Zero);

        var update = tracker.Update(new CpuTimes(idle, kernel, user), TimeSpan.FromSeconds(1));

        Assert.True(update.Baseline);
        Assert.Null(update.Usage);
    }

    [Fact]
    public void ZeroDeltaTotalResetsBaseline()
    {
        var tracker = new CpuUsageTracker();
        tracker.Update(new CpuTimes(1000, 2000, 1000), TimeSpan.Zero);

        var update = tracker.Update(new CpuTimes(1000, 2000, 1000), TimeSpan.FromSeconds(1));

        Assert.True(update.Baseline);
        Assert.Null(update.Usage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveElapsedResetsBaseline(double seconds)
    {
        var tracker = new CpuUsageTracker();
        tracker.Update(new CpuTimes(1000, 2000, 1000), TimeSpan.Zero);

        var update = tracker.Update(
            new CpuTimes(1500, 3000, 1500),
            TimeSpan.FromSeconds(seconds));

        Assert.True(update.Baseline);
        Assert.Null(update.Usage);
    }

    [Fact]
    public void IdleGreaterThanTotalIsRejected()
    {
        Assert.False(CpuUsageTracker.TryCompute(
            new CpuTimes(100, 200, 100),
            new CpuTimes(500, 300, 200),
            out _));
    }

    [Fact]
    public void LargeCountersDoNotOverflow()
    {
        ulong high = ulong.MaxValue - 10_000;
        Assert.True(CpuUsageTracker.TryCompute(
            new CpuTimes(ulong.MaxValue - 10_000, ulong.MaxValue - 10_000, ulong.MaxValue - 10_000),
            new CpuTimes(high + 3000, high + 2000, high + 2000),
            out var usage));
        Assert.Equal(25.0, usage, 6);
    }

    [Fact]
    public void ResetClearsBaseline()
    {
        var tracker = new CpuUsageTracker();
        tracker.Update(new CpuTimes(1000, 2000, 1000), TimeSpan.Zero);
        tracker.Reset();

        Assert.False(tracker.HasBaseline);
        var update = tracker.Update(new CpuTimes(2000, 4000, 2000), TimeSpan.FromSeconds(1));
        Assert.True(update.Baseline);
        Assert.Null(update.Usage);
    }

    [Fact]
    public void InvalidMaxGapIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CpuUsageTracker(TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CpuUsageTracker(TimeSpan.FromSeconds(-1)));
    }
}
