using HomeCanvasPcStats.Core.Sampling;

namespace HomeCanvasPcStats.Tests;

public class PdhGpuEngineTests
{
    private const string TargetInstance = "pid_1234_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D";

    [Fact]
    public void ParsesPdhGpuEngineInstanceName()
    {
        Assert.True(PdhGpuEngine.TryParseInstanceName(TargetInstance, out var key));

        Assert.Equal(1234, key.ProcessId);
        Assert.Equal(new GpuLuid(0, 0xFDB4), key.Luid);
        Assert.Equal(0, key.PhysicalEngine);
        Assert.Equal(0, key.Engine);
        Assert.Equal("3D", key.EngineType);
    }

    [Theory]
    [InlineData("pid_7_luid_0X00000000_0X0001171F_phys_1_eng_2_engtype_Video Decode", 7, 0, 0x1171F, 1, 2, "Video Decode")]
    [InlineData("pid_0_luid_0x1_0x2_phys_0_eng_0_engtype_Copy", 0, 1, 2, 0, 0, "Copy")]
    [InlineData("pid_99_luid_0xffffffff_0xabcdef01_phys_9_eng_8_engtype_Compute_0", 99, 0xffffffff, 0xabcdef01, 9, 8, "Compute_0")]
    public void ParsesVariantsCaseInsensitively(
        string instance,
        int pid,
        uint high,
        uint low,
        int phys,
        int eng,
        string engineType)
    {
        Assert.True(PdhGpuEngine.TryParseInstanceName(instance, out var key));
        Assert.Equal(pid, key.ProcessId);
        Assert.Equal(new GpuLuid(high, low), key.Luid);
        Assert.Equal(phys, key.PhysicalEngine);
        Assert.Equal(eng, key.Engine);
        Assert.Equal(engineType, key.EngineType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("GPU Engine")]
    [InlineData("pid_abc_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D")]
    [InlineData("pid_1_luid_00000000_0x0000FDB4_phys_0_eng_0_engtype_3D")]
    [InlineData("pid_1_luid_0x00000000_phys_0_eng_0_engtype_3D")]
    [InlineData("pid_1_luid_0x00000000_0x0000FDB4_phys_0_eng_0")]
    [InlineData("pid_1_luid_0x00000000_0x0000FDB4_phys_x_eng_0_engtype_3D")]
    [InlineData("pid_-1_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D")]
    public void RejectsMalformedInstanceNames(string? instance)
    {
        Assert.False(PdhGpuEngine.TryParseInstanceName(instance, out _));
    }

    [Theory]
    [InlineData("0x00000000_0x0000FDB4", 0u, 0xFDB4u)]
    [InlineData("0X1_0X2", 1u, 2u)]
    [InlineData(" 0x00000000_0x0000fdb4 ", 0u, 0xFDB4u)]
    public void ParsesLuid(string text, uint high, uint low)
    {
        Assert.True(GpuLuid.TryParse(text, out var luid));
        Assert.Equal(new GpuLuid(high, low), luid);
        Assert.Equal(high, luid.High);
        Assert.Equal(low, luid.Low);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0x1")]
    [InlineData("0x1_0x2_0x3")]
    [InlineData("0x100000000_0x1")]
    [InlineData("1_2")]
    public void RejectsMalformedLuid(string? text)
    {
        Assert.False(GpuLuid.TryParse(text, out _));
    }

    [Fact]
    public void ParsesLuidFromInstanceName()
    {
        Assert.True(GpuLuid.TryParseInstance(TargetInstance, out var luid));
        Assert.Equal(new GpuLuid(0, 0xFDB4), luid);
    }

    [Fact]
    public void AggregatesProcessesPerPhysicalEngineAndTakesMaximum()
    {
        var target = new GpuLuid(0, 0xFDB4);
        var counters = new[]
        {
            new GpuEngineCounter("pid_1_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", 40),
            new GpuEngineCounter("pid_2_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", 25),
            new GpuEngineCounter("pid_3_luid_0x00000000_0x0000FDB4_phys_0_eng_1_engtype_Copy", 50),
            new GpuEngineCounter("pid_4_luid_0x00000000_0x0000FDB4_phys_0_eng_1_engtype_Copy", 10),
            new GpuEngineCounter("pid_5_luid_0x00000000_0x0000FDB4_phys_1_eng_0_engtype_3D", 80),
            new GpuEngineCounter("pid_6_luid_0x00000000_0x0001171F_phys_0_eng_0_engtype_3D", 99),
        };

        // Engine (phys 0, eng 0) = 65; (phys 0, eng 1) = 60; (phys 1, eng 0) = 80.
        // Massimo = 80, non la somma tra engine o tra LUID.
        Assert.Equal(80, PdhGpuEngine.AggregateForLuid(counters, target));
    }

    [Fact]
    public void IgnoresOtherLuidsAndClampsToHundred()
    {
        var target = new GpuLuid(0, 0xFDB4);
        var counters = new[]
        {
            new GpuEngineCounter("pid_1_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", 80),
            new GpuEngineCounter("pid_2_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", 80),
            new GpuEngineCounter("pid_3_luid_0x00000000_0x0000AAAA_phys_0_eng_0_engtype_3D", 100),
        };

        Assert.Equal(100, PdhGpuEngine.AggregateForLuid(counters, target));
    }

    [Fact]
    public void SkipsInvalidCounterValues()
    {
        var target = new GpuLuid(0, 0xFDB4);
        var counters = new[]
        {
            new GpuEngineCounter("pid_1_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", double.NaN),
            new GpuEngineCounter("pid_2_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", double.PositiveInfinity),
            new GpuEngineCounter("pid_3_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", -5),
            new GpuEngineCounter("pid_4_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", 12.5),
        };

        Assert.Equal(12.5, PdhGpuEngine.AggregateForLuid(counters, target));
    }

    [Fact]
    public void ReturnsNullWithoutUsableCounters()
    {
        var target = new GpuLuid(0, 0xFDB4);
        Assert.Null(PdhGpuEngine.AggregateForLuid(null, target));
        Assert.Null(PdhGpuEngine.AggregateForLuid(Array.Empty<GpuEngineCounter>(), target));
        Assert.Null(PdhGpuEngine.AggregateForLuid(
            [
                new GpuEngineCounter("pid_1_luid_0x00000000_0x0001171F_phys_0_eng_0_engtype_3D", 50),
                new GpuEngineCounter("not-an-instance", 50),
                new GpuEngineCounter("pid_2_luid_0x00000000_0x0000FDB4_phys_0_eng_0_engtype_3D", -1),
            ],
            target));
    }
}
