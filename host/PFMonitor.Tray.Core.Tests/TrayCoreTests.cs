using PFMonitor.Tray.Core;

namespace PFMonitor.Tray.Core.Tests;

public class ServiceStatusPolicyTests
{
    [Theory]
    [InlineData(ServiceStatusPolicy.ScStatusStopped, ServiceStatusKind.Stopped)]
    [InlineData(ServiceStatusPolicy.ScStatusStartPending, ServiceStatusKind.StartPending)]
    [InlineData(ServiceStatusPolicy.ScStatusStopPending, ServiceStatusKind.StopPending)]
    [InlineData(ServiceStatusPolicy.ScStatusRunning, ServiceStatusKind.Running)]
    [InlineData(ServiceStatusPolicy.ScStatusContinuePending, ServiceStatusKind.ContinuePending)]
    [InlineData(ServiceStatusPolicy.ScStatusPausePending, ServiceStatusKind.PausePending)]
    [InlineData(ServiceStatusPolicy.ScStatusPaused, ServiceStatusKind.Paused)]
    [InlineData(0u, ServiceStatusKind.Unavailable)]
    [InlineData(99u, ServiceStatusKind.Unavailable)]
    public void MapWin32State_MappaTuttiGliStati(uint state, ServiceStatusKind expected)
    {
        Assert.Equal(expected, ServiceStatusPolicy.MapWin32State(state));
    }

    [Fact]
    public void MapOpenServiceError_DistingueNonInstallatoDaNonDisponibile()
    {
        Assert.Equal(ServiceStatusKind.NotInstalled, ServiceStatusPolicy.MapOpenServiceError(ServiceStatusPolicy.ErrorServiceDoesNotExist));
        Assert.Equal(ServiceStatusKind.Unavailable, ServiceStatusPolicy.MapOpenServiceError(5));
        Assert.Equal(ServiceStatusKind.Unavailable, ServiceStatusPolicy.MapOpenServiceError(0));
    }

    [Fact]
    public void FallbackAccessDenied_DistingueNonInstallatoFermoEInEsecuzione()
    {
        Assert.Equal(ServiceStatusKind.NotInstalled, ServiceStatusPolicy.FromAccessDeniedFallback(serviceInstalled: false, serviceProcessRunning: false));
        Assert.Equal(ServiceStatusKind.NotInstalled, ServiceStatusPolicy.FromAccessDeniedFallback(serviceInstalled: false, serviceProcessRunning: true));
        Assert.Equal(ServiceStatusKind.Stopped, ServiceStatusPolicy.FromAccessDeniedFallback(serviceInstalled: true, serviceProcessRunning: false));
        Assert.Equal(ServiceStatusKind.Running, ServiceStatusPolicy.FromAccessDeniedFallback(serviceInstalled: true, serviceProcessRunning: true));
    }

    [Fact]
    public void StatiRichiesti_HannoEtichetteTooltipEIconeDistinti()
    {
        var running = ServiceStatusPolicy.Label(ServiceStatusKind.Running);
        var stopped = ServiceStatusPolicy.Label(ServiceStatusKind.Stopped);
        var notInstalled = ServiceStatusPolicy.Label(ServiceStatusKind.NotInstalled);
        Assert.Equal("In esecuzione", running);
        Assert.Equal("Fermo", stopped);
        Assert.Equal("Non installato", notInstalled);
        Assert.Equal(3, new[] { running, stopped, notInstalled }.Distinct().Count());

        Assert.Equal(TrayIconKind.Running, ServiceStatusPolicy.IconKindFor(ServiceStatusKind.Running));
        Assert.Equal(TrayIconKind.Stopped, ServiceStatusPolicy.IconKindFor(ServiceStatusKind.Stopped));
        Assert.Equal(TrayIconKind.NotInstalled, ServiceStatusPolicy.IconKindFor(ServiceStatusKind.NotInstalled));
        Assert.Equal(TrayIconKind.Pending, ServiceStatusPolicy.IconKindFor(ServiceStatusKind.StartPending));
        Assert.Equal(TrayIconKind.Pending, ServiceStatusPolicy.IconKindFor(ServiceStatusKind.Paused));
        Assert.Equal(TrayIconKind.Unavailable, ServiceStatusPolicy.IconKindFor(ServiceStatusKind.Unavailable));

        var tooltips = new[]
        {
            ServiceStatusPolicy.TooltipText(ServiceStatusKind.Running),
            ServiceStatusPolicy.TooltipText(ServiceStatusKind.Stopped),
            ServiceStatusPolicy.TooltipText(ServiceStatusKind.NotInstalled),
        };
        Assert.Equal(3, tooltips.Distinct().Count());
        Assert.All(Enum.GetValues<ServiceStatusKind>(), kind =>
        {
            Assert.InRange(ServiceStatusPolicy.TooltipText(kind).Length, 1, 63);
            Assert.StartsWith("HomeCanvasPcStats:", ServiceStatusPolicy.TooltipText(kind));
            Assert.StartsWith("HomeCanvasPcStats:", ServiceStatusPolicy.MenuStatusText(kind));
            Assert.False(string.IsNullOrWhiteSpace(ServiceStatusPolicy.Description(kind)));
        });
    }

    [Fact]
    public void DetailLines_DescrivonoStatoEServizioSenzaSegreti()
    {
        var now = DateTimeOffset.Parse("2026-12-22T10:11:12Z");
        var snapshot = new ServiceStatusSnapshot(ServiceStatusKind.Running, now);
        var lines = ServiceStatusPolicy.DetailLines(snapshot);
        var text = string.Join("\n", lines);
        Assert.Contains("Servizio: HomeCanvasPcStats", text);
        Assert.Contains("Stato: In esecuzione", text);
        Assert.Contains(@"Account: NT SERVICE\HomeCanvasPcStats", text);
        Assert.Contains("Ultimo controllo:", text);
        Assert.DoesNotContain("token.json", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("server.key", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("server.crt", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PRIVATE KEY", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Servizi Windows", ServiceStatusPolicy.ManualCheckHint);
        Assert.Contains("Get-Service HomeCanvasPcStats", ServiceStatusPolicy.ManualCheckHint);
        Assert.Contains("Manutenzione", ServiceStatusPolicy.ManualCheckHint);
        Assert.Contains("non richiede privilegi di amministratore", ServiceStatusPolicy.SecurityNote);
        Assert.Contains("non mostra token", ServiceStatusPolicy.SecurityNote);
    }
}

public class TrayLaunchTests
{
    [Fact]
    public void Parse_AccettaPackageRootSoloConValoreSicuro()
    {
        var options = TrayArguments.Parse(new[] { "--package-root", @"C:\PFMonitor\PFMonitor-0.1.0" });
        Assert.Equal(@"C:\PFMonitor\PFMonitor-0.1.0", options.PackageRoot);

        Assert.Null(TrayArguments.Parse(Array.Empty<string>()).PackageRoot);
        Assert.Null(TrayArguments.Parse(new[] { "--package-root" }).PackageRoot);
        Assert.Null(TrayArguments.Parse(new[] { "--package-root", "   " }).PackageRoot);
        Assert.Null(TrayArguments.Parse(new[] { "--package-root", "C:\\bad\"path" }).PackageRoot);
        Assert.Null(TrayArguments.Parse(new[] { "--package-root", "C:\\bad\npath" }).PackageRoot);
        Assert.Null(TrayArguments.Parse(new[] { "--unknown", "x" }).PackageRoot);
    }

    [Fact]
    public void TrayPaths_TrovanoRootEComandoWizard()
    {
        var temp = Path.Combine(Path.GetTempPath(), "pfmonitor-tray-core-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(temp, "host", "sub"));
        try
        {
            File.WriteAllText(Path.Combine(temp, "host", "install.ps1"), "# test\n");
            File.WriteAllText(Path.Combine(temp, "host", "uninstall.ps1"), "# test\n");
            var start = Path.Combine(temp, "host", "sub");
            var root = TrayPaths.FindPackageRoot(new[] { start });
            Assert.Equal(Path.GetFullPath(temp), root);
            Assert.True(TrayPaths.LooksLikePackageRoot(temp));
            Assert.False(TrayPaths.LooksLikePackageRoot(Path.Combine(temp, "host")));

            var wizard = TrayPaths.WizardExePath(temp);
            Assert.EndsWith(Path.Combine("wizard-win-x64", "PFMonitor.Setup.exe"), wizard);
            Assert.Contains(Path.Combine("host", "artifacts", "publish"), wizard);
            var args = TrayPaths.BuildWizardArguments(temp);
            Assert.Contains("--maintenance", args);
            Assert.Contains("--root", args);
            Assert.Contains(Path.GetFullPath(temp), args);
            Assert.DoesNotContain("token", args, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(Path.GetFullPath(temp), TrayPaths.NormalizePackageRoot("  " + temp + "  "));
            Assert.Null(TrayPaths.NormalizePackageRoot("bad\"path"));
            Assert.Null(TrayPaths.NormalizePackageRoot(""));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void StartupPolicy_CostruisceComandoRunConPercorsiQuotati()
    {
        var trayExe = Path.Combine(Path.GetTempPath(), "PFMonitor", "PFMonitor.Tray.exe");
        var root = Path.Combine(Path.GetTempPath(), "PFMonitor", "PFMonitor-0.1.0");
        var command = TrayStartupPolicy.BuildRunCommand(trayExe, root);
        Assert.Equal(
            $"\"{Path.GetFullPath(trayExe)}\" --package-root \"{Path.GetFullPath(root)}\"",
            command);
        Assert.Equal($"\"{Path.GetFullPath(trayExe)}\"", TrayStartupPolicy.BuildRunCommand(trayExe, null));
        Assert.Throws<ArgumentException>(() => TrayStartupPolicy.BuildRunCommand("", root));
        Assert.Throws<ArgumentException>(() => TrayStartupPolicy.BuildRunCommand("C:\\bad\"exe", root));
        Assert.Throws<ArgumentException>(() => TrayStartupPolicy.BuildRunCommand(trayExe, "C:\\bad\nroot"));
        Assert.Equal("PFMonitor.Tray", TrayStartupPolicy.RunValueName);
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Run", TrayStartupPolicy.RunKeyPath);
    }
}
