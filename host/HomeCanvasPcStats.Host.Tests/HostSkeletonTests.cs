using HomeCanvasPcStats;
using HomeCanvasPcStats.Core;

namespace HomeCanvasPcStats.Host.Tests;

public class HostSkeletonTests
{
    [Fact]
    public void HostInfoExposesSemanticVersion()
    {
        Assert.Equal("HomeCanvasPcStats", HostInfo.Product);
        Assert.Equal("0.2.0", HostInfo.Version);
        Assert.Equal("HomeCanvasPcStats 0.2.0", HostInfo.Banner);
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

        Assert.Equal("HomeCanvasPcStats 0.2.0", stdout.ToString().Trim());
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

        Assert.Contains("--once", stdout.ToString(), StringComparison.Ordinal);
        Assert.Contains("--rotate-token", stdout.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void OncePrintsValidSchema1StatsWithoutSecrets()
    {
        using var stdout = new StringWriter();
        var original = Console.Out;
        try
        {
            Console.SetOut(stdout);
            Assert.Equal(0, Program.Main(["--once"]));
        }
        finally
        {
            Console.SetOut(original);
        }

        var output = stdout.ToString().Trim();
        var stats = StatsJson.Parse(output);
        Assert.Equal(StatsSnapshot.CurrentSchema, stats.Schema);
        Assert.False(string.IsNullOrWhiteSpace(stats.Host));
        Assert.DoesNotContain("token", output, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cpu", output, StringComparison.Ordinal);
        Assert.Contains("gpu", output, StringComparison.Ordinal);
    }

    [Fact]
    public void RotateTokenRequiresAdministratorInNonElevatedProcess()
    {
        if (AdminCheck.IsAdministrator())
            return;

        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            Console.SetOut(stdout);
            Console.SetError(stderr);
            Assert.Equal(5, Program.Main(["--rotate-token"]));
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }

        Assert.Equal(string.Empty, stdout.ToString());
        Assert.Contains("amministrativi", stderr.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
