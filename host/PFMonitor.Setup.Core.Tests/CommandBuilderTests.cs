using PFMonitor.Setup.Core;

namespace PFMonitor.Setup.Core.Tests;

public class CommandBuilderTests
{
    private static SetupPaths MakePaths()
    {
        var root = Path.Combine(Path.GetTempPath(), "pfmonitor-setup-root");
        return new SetupPaths(root);
    }

    private static WizardInput Input() => new()
    {
        PanelIp = "192.168.1.221",
        ListenAddress = "192.168.1.213",
        Port = 8765,
        PanelUser = "semos",
        GenerateToken = true,
    };

    private static string ArgValue(PowerShellScriptCall call, string name)
    {
        var matches = call.Arguments.Where(a => a.Name == name).ToList();
        Assert.Single(matches);
        return matches[0].Value ?? string.Empty;
    }

    [Fact]
    public void BuildInstall_UsaGliStessiParametriDiInstallPs1()
    {
        var paths = MakePaths();
        var call = CommandBuilder.BuildInstall(paths, Input());
        Assert.Equal(paths.InstallScript, call.ScriptPath);
        Assert.Equal("192.168.1.221", ArgValue(call, "-PanelIp"));
        Assert.Equal("192.168.1.213", ArgValue(call, "-ListenAddress"));
        Assert.Equal("8765", ArgValue(call, "-Port"));
        Assert.Equal("semos", ArgValue(call, "-PanelUser"));
        Assert.Contains(call.Arguments, a => a.Name == "-GenerateToken" && a.Value is null);
        Assert.DoesNotContain(call.Arguments, a => a.Name is "-Verify" or "-RotateCa" or "-RenewCertificate");

        var withoutToken = CommandBuilder.BuildInstall(paths, Input() with { GenerateToken = false });
        Assert.DoesNotContain(withoutToken.Arguments, a => a.Name == "-GenerateToken");

        var wrapper = CommandBuilder.BuildScriptWrapperCommand(call);
        Assert.Contains("& '" + paths.InstallScript + "'", wrapper);
        Assert.Contains("-PanelIp '192.168.1.221'", wrapper);
        Assert.Contains("-GenerateToken", wrapper);
        Assert.Contains("ERRORE: ", wrapper);
        Assert.Contains("[System.Text.Encoding]::UTF8", wrapper);
    }

    [Fact]
    public void BuildVerify_Renew_RotateCa_UsanoSoloLeModalitaPreviste()
    {
        var paths = MakePaths();
        var verify = CommandBuilder.BuildVerify(paths, Input());
        Assert.Contains(verify.Arguments, a => a.Name == "-Verify");
        Assert.DoesNotContain(verify.Arguments, a => a.Name == "-GenerateToken" || a.Name == "-RenewCertificate" || a.Name == "-RotateCa");
        Assert.Equal("192.168.1.221", ArgValue(verify, "-PanelIp"));
        Assert.Equal("8765", ArgValue(verify, "-Port"));

        var renew = CommandBuilder.BuildRenewCertificate(paths, Input());
        Assert.Contains(renew.Arguments, a => a.Name == "-RenewCertificate");
        Assert.DoesNotContain(renew.Arguments, a => a.Name == "-GenerateToken" || a.Name == "-RotateCa");

        var rotate = CommandBuilder.BuildRotateCa(paths, Input());
        Assert.Contains(rotate.Arguments, a => a.Name == "-RotateCa");
        Assert.DoesNotContain(rotate.Arguments, a => a.Name == "-GenerateToken" || a.Name == "-RenewCertificate");
    }

    [Fact]
    public void BuildUninstall_RimuoveDatiSoloConFlagEsplicito()
    {
        var paths = MakePaths();
        var plain = CommandBuilder.BuildUninstall(paths, removeData: false);
        Assert.Equal(paths.UninstallScript, plain.ScriptPath);
        Assert.Empty(plain.Arguments);

        var remove = CommandBuilder.BuildUninstall(paths, removeData: true);
        Assert.Contains(remove.Arguments, a => a.Name == "-RemoveData");
    }

    [Fact]
    public void BuildRotateToken_UsaEseguibileInstallatoConArgomentoFisso()
    {
        var exe = @"C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe";
        var command = CommandBuilder.BuildRotateToken(exe);
        Assert.Equal(exe, command.FileName);
        Assert.Equal(new[] { "--rotate-token" }, command.Arguments);
    }

    [Fact]
    public void Wrapper_RifiutaInputNonValidoENonPermetteInjection()
    {
        var paths = MakePaths();
        var bad = Input() with { PanelUser = "pi;calc.exe" };
        Assert.Throws<ArgumentException>(() => CommandBuilder.BuildInstall(paths, bad));
        var badIp = Input() with { PanelIp = "192.168.1.221; rm" };
        Assert.Throws<ArgumentException>(() => CommandBuilder.BuildVerify(paths, badIp));

        var quoted = CommandBuilder.QuoteLiteral("C:\\cartella con spazi\\l'utente\\file.ps1");
        Assert.Equal("'C:\\cartella con spazi\\l''utente\\file.ps1'", quoted);
        Assert.Throws<ArgumentException>(() => CommandBuilder.QuoteLiteral("riga\nnuova"));
    }

    [Fact]
    public void ComandiCA_PiTrasferisconoSoloCaPubblicaeScriptConComandiEsatti()
    {
        var caPath = "C:\\ProgramData\\HomeCanvasPcStats\\ca.crt";
        var scriptPath = "C:\\PFMonitor\\tools\\install-panel-ca.sh";
        var commands = CommandBuilder.BuildPanelCaCommands(caPath, scriptPath, "192.168.1.221", "semos");

        Assert.Equal($"scp \"{caPath}\" semos@192.168.1.221:/tmp/pfmonitor-ca.crt", commands.ScpCaCommand);
        Assert.Equal($"scp \"{scriptPath}\" semos@192.168.1.221:/tmp/install-panel-ca.sh", commands.ScpScriptCommand);
        Assert.Equal("ssh semos@192.168.1.221 \"chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt\"", commands.SshCommand);
        Assert.Equal("ssh -t semos@192.168.1.221 \"chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt\"", commands.SshTtyCommand);
        Assert.Contains("ssh -t", commands.CopyableText);

        var all = commands.CopyableText + "\n" + commands.ConsoleScriptContent;
        Assert.DoesNotContain("ca.key", all, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("server.key", all, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("server.crt", all, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PRIVATE KEY", all, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("& scp '" + caPath + "' 'semos@192.168.1.221:/tmp/pfmonitor-ca.crt'", commands.ConsoleScriptContent);
        Assert.Contains("& ssh -t 'semos@192.168.1.221' 'chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt'", commands.ConsoleScriptContent);
        Assert.Contains("Read-Host", commands.ConsoleScriptContent);
        Assert.DoesNotContain("password=", commands.ConsoleScriptContent, StringComparison.OrdinalIgnoreCase);

        // Il file temporaneo dello script deve poter essere solo ASCII (PowerShell 5.1).
        Assert.All(commands.ConsoleScriptContent, c => Assert.True(c <= 127, $"carattere non ASCII nello script generato: {(int)c}"));
    }

    [Fact]
    public void ComandiCA_RifiutanoChiaviPrivateOScriptSbagliato()
    {
        var scriptPath = "C:\\PFMonitor\\tools\\install-panel-ca.sh";
        Assert.Throws<ArgumentException>(() => CommandBuilder.BuildPanelCaCommands("C:\\ProgramData\\HomeCanvasPcStats\\ca.key", scriptPath, "192.168.1.221", "pi"));
        Assert.Throws<ArgumentException>(() => CommandBuilder.BuildPanelCaCommands("C:\\ProgramData\\HomeCanvasPcStats\\server.key", scriptPath, "192.168.1.221", "pi"));
        Assert.Throws<ArgumentException>(() => CommandBuilder.BuildPanelCaCommands("C:\\ProgramData\\HomeCanvasPcStats\\ca.crt", "C:\\PFMonitor\\tools\\altro.sh", "192.168.1.221", "pi"));
        Assert.Throws<ArgumentException>(() => CommandBuilder.BuildPanelCaCommands("C:\\Temp\\ca.crt", scriptPath, "8.8.8.8", "pi"));
        Assert.Throws<ArgumentException>(() => CommandBuilder.BuildPanelCaCommands("C:\\Temp\\ca.crt", scriptPath, "192.168.1.221", "pi;rm"));
    }

    [Fact]
    public void ComandiRiavvioPawnIo_UsanoPnputilERestartService()
    {
        var device = CommandBuilder.BuildRestartPawnIoDevice();
        Assert.Equal("pnputil.exe", device.FileName);
        Assert.Equal(new[] { "/restart-device", @"ROOT\PAWNIO\0000" }, device.Arguments);
        var service = CommandBuilder.BuildRestartService();
        Assert.Equal("powershell.exe", service.FileName);
        Assert.Contains(service.Arguments, a => a.Contains("Restart-Service -Name 'HomeCanvasPcStats' -ErrorAction Stop", StringComparison.Ordinal));
    }

    [Fact]
    public void BuildFileInvocationArguments_QuotaPercorsoConSpazi()
    {
        var args = CommandBuilder.BuildFileInvocationArguments("C:\\Users\\nome utente\\Temp\\script.ps1");
        Assert.Equal("-NoProfile -ExecutionPolicy Bypass -File \"C:\\Users\\nome utente\\Temp\\script.ps1\"", args);
        Assert.Throws<ArgumentException>(() => CommandBuilder.BuildFileInvocationArguments("C:\\Temp\\a\"b.ps1"));
    }
}
