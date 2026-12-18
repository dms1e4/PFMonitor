using HomeCanvasPcStats;

namespace HomeCanvasPcStats.Host.Tests;

public class HostSkeletonTests
{
    [Fact]
    public void HostInfoExposesSemanticVersion()
    {
        Assert.Equal("HomeCanvasPcStats", HostInfo.Product);
        Assert.Equal("0.1.0", HostInfo.Version);
        Assert.Equal("HomeCanvasPcStats 0.1.0", HostInfo.Banner);
    }

    [Fact]
    public void VersionFlagPrintsBannerAndSucceeds()
    {
        using var stdout = new StringWriter();
        var original = Console.Out;
        try
        {
            Console.SetOut(stdout);
            Assert.Equal(0, Program.Main(["--version"]));
        }
        finally
        {
            Console.SetOut(original);
        }

        Assert.Equal("HomeCanvasPcStats 0.1.0", stdout.ToString().Trim());
    }

    [Fact]
    public void HelpSucceedsAndUnknownArgumentsFail()
    {
        using var stdout = new StringWriter();
        var original = Console.Out;
        try
        {
            Console.SetOut(stdout);
            Assert.Equal(0, Program.Main(["--help"]));
            Assert.Equal(2, Program.Main([]));
            Assert.Equal(2, Program.Main(["--not-an-option"]));
        }
        finally
        {
            Console.SetOut(original);
        }
    }
}
