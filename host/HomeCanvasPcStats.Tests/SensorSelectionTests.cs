using HomeCanvasPcStats.Core.Sampling;

namespace HomeCanvasPcStats.Tests;

public class SensorSelectionTests
{
    private static SensorReading T(string name, double? value) => new(name, value);

    [Fact]
    public void CpuTemperaturePrefersPackage()
    {
        var sensors = new[]
        {
            T("Core (Tctl/Tdie)", 70),
            T("Core Average", 60),
            T("CPU Core #1", 65),
            T("CPU Package", 55),
        };

        Assert.Equal(55, SensorSelector.SelectCpuTemperature(sensors));
    }

    [Fact]
    public void CpuTemperatureSkipsInvalidPackageAndUsesTctlTdie()
    {
        var sensors = new[]
        {
            T("CPU Package", null),
            T("Core (Tctl/Tdie)", 61.5),
            T("Core Average", 55),
        };

        Assert.Equal(61.5, SensorSelector.SelectCpuTemperature(sensors));

        var withInvalidTctl = new[]
        {
            T("CPU Package", double.NaN),
            T("Tdie", 250),
            T("Core Average", 55),
        };
        Assert.Equal(55, SensorSelector.SelectCpuTemperature(withInvalidTctl));
    }

    [Fact]
    public void CpuTemperatureUsesExplicitCoreAverageBeforeHottestCore()
    {
        var sensors = new[]
        {
            T("CPU Core #1", 80),
            T("Core Average", 58),
            T("Core Max", 82),
        };

        Assert.Equal(58, SensorSelector.SelectCpuTemperature(sensors));
    }

    [Fact]
    public void CpuTemperatureFallsBackToCoreMaxThenHottestCore()
    {
        var withCoreMax = new[]
        {
            T("CPU Core #1", 80),
            T("Core Max", 82),
            T("Distance to TjMax", 18),
        };
        Assert.Equal(82, SensorSelector.SelectCpuTemperature(withCoreMax));

        var onlyCores = new[]
        {
            T("CPU Core #1", 45),
            T("CPU Core #2", 63),
            T("CPU Core #3", 51),
            T("Distance to TjMax", 30),
        };
        Assert.Equal(63, SensorSelector.SelectCpuTemperature(onlyCores));
    }

    [Fact]
    public void CpuTemperatureRejectsMissingAndOutOfRangeValues()
    {
        var sensors = new[]
        {
            T("CPU Package", 200.1),
            T("Core (Tctl/Tdie)", double.PositiveInfinity),
            T("Core Average", -50.1),
            T("CPU Core #1", double.NaN),
        };

        Assert.Null(SensorSelector.SelectCpuTemperature(sensors));
        Assert.Null(SensorSelector.SelectCpuTemperature(null));
        Assert.Null(SensorSelector.SelectCpuTemperature(Array.Empty<SensorReading>()));
        Assert.Equal(200, SensorSelector.SelectCpuTemperature([T("CPU Package", 200)]));
        Assert.Equal(-50, SensorSelector.SelectCpuTemperature([T("CPU Package", -50)]));
    }

    [Fact]
    public void GpuTemperaturePrefersCoreWithoutHotspot()
    {
        var sensors = new[]
        {
            T("GPU Hot Spot", 75),
            T("GPU Memory", 80),
            T("GPU Core", 61),
        };

        Assert.Equal(new GpuTemperatureSelection(61, "core"), SensorSelector.SelectGpuTemperature(sensors));
    }

    [Fact]
    public void GpuTemperatureUsesHotspotWithKindWhenCoreMissingOrInvalid()
    {
        var missingCore = new[]
        {
            T("GPU Core", null),
            T("GPU Hot Spot", 75),
        };
        Assert.Equal(new GpuTemperatureSelection(75, "hotspot"), SensorSelector.SelectGpuTemperature(missingCore));

        var junctionOnly = new[] { T("GPU Junction", 72) };
        Assert.Equal(new GpuTemperatureSelection(72, "hotspot"), SensorSelector.SelectGpuTemperature(junctionOnly));
    }

    [Fact]
    public void GpuTemperatureIgnoresMemoryAndInvalidValues()
    {
        Assert.Equal(
            new GpuTemperatureSelection(null, null),
            SensorSelector.SelectGpuTemperature([T("GPU Memory", 80), T("GPU Core", 999), T("GPU Hot Spot", double.NaN)]));
        Assert.Equal(new GpuTemperatureSelection(null, null), SensorSelector.SelectGpuTemperature(null));
    }

    [Fact]
    public void GpuLoadSelectsOverallGpuCoreLoad()
    {
        var sensors = new[]
        {
            T("Load GPU Memory", 50),
            T("Load D3D 3D", 20),
            T("Load GPU Core", 33.5),
        };

        Assert.Equal(33.5, SensorSelector.SelectGpuLoad(sensors));
    }

    [Fact]
    public void GpuLoadReturnsNullToTriggerPdhFallback()
    {
        Assert.Null(SensorSelector.SelectGpuLoad([T("Load D3D 3D", 20), T("Load GPU Memory", 50)]));
        Assert.Null(SensorSelector.SelectGpuLoad([T("Load GPU Core", double.NaN)]));
        Assert.Null(SensorSelector.SelectGpuLoad(null));
    }

    [Fact]
    public void SelectPrimaryGpuMatchesPreferredNameOrFirstWithSensors()
    {
        var gpus = new[]
        {
            new GpuSensorSet("Intel UHD", Array.Empty<SensorReading>(), Array.Empty<SensorReading>()),
            new GpuSensorSet("AMD Radeon RX 7600", [T("Load GPU Core", 10)], [T("GPU Core", 40)]),
        };

        Assert.Same(gpus[1], SensorSelector.SelectPrimaryGpu(gpus, "amd radeon rx 7600"));
        Assert.Same(gpus[1], SensorSelector.SelectPrimaryGpu(gpus, "AMD Radeon"));
        Assert.Same(gpus[1], SensorSelector.SelectPrimaryGpu(gpus));
        Assert.Same(gpus[0], SensorSelector.SelectPrimaryGpu([gpus[0]]));
        Assert.Null(SensorSelector.SelectPrimaryGpu(null));
        Assert.Null(SensorSelector.SelectPrimaryGpu(Array.Empty<GpuSensorSet>()));
    }
}

public class GpuAdapterSelectorTests
{
    [Fact]
    public void ExcludesSoftwareAdaptersAndChoosesMostDedicatedMemory()
    {
        var adapters = new[]
        {
            new GpuAdapterInfo("Microsoft Basic Render Driver", new GpuLuid(0, 0x1171F), true, 16UL << 30),
            new GpuAdapterInfo("Intel iGPU", new GpuLuid(0, 1), false, 128UL << 20),
            new GpuAdapterInfo("AMD Radeon RX 7600", new GpuLuid(0, 0xFDB4), false, 8UL << 30),
        };

        var selected = GpuAdapterSelector.SelectPrimary(adapters);

        Assert.NotNull(selected);
        Assert.Equal("AMD Radeon RX 7600", selected.Name);
        Assert.Equal(new GpuLuid(0, 0xFDB4), selected.Luid);
    }

    [Fact]
    public void TieKeepsEnumerationOrderAndAllSoftwareReturnsNull()
    {
        var first = new GpuAdapterInfo("GPU A", new GpuLuid(0, 1), false, 1024);
        var second = new GpuAdapterInfo("GPU B", new GpuLuid(0, 2), false, 1024);
        Assert.Same(first, GpuAdapterSelector.SelectPrimary([first, second]));

        Assert.Null(GpuAdapterSelector.SelectPrimary(
            [new GpuAdapterInfo("Basic", new GpuLuid(0, 3), true, 4096)]));
        Assert.Null(GpuAdapterSelector.SelectPrimary(Array.Empty<GpuAdapterInfo>()));
        Assert.Null(GpuAdapterSelector.SelectPrimary(null));
    }
}
