using PFMonitor.Setup.Core;

namespace PFMonitor.Setup.Core.Tests;

public class InputAndNetworkTests
{
    private static WizardInput ValidInput() => new()
    {
        PanelIp = "192.168.1.221",
        ListenAddress = "192.168.1.213",
        Port = 8765,
        PanelUser = "pi",
        GenerateToken = true,
    };

    [Theory]
    [InlineData("10.0.0.1", true)]
    [InlineData("10.255.255.254", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.31.255.254", true)]
    [InlineData("192.168.0.1", true)]
    [InlineData("192.168.1.221", true)]
    [InlineData("172.15.0.1", false)]
    [InlineData("172.32.0.1", false)]
    [InlineData("192.169.0.1", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("192.168.001.1", false)]
    [InlineData("192.168.1.1/24", false)]
    [InlineData("192.168.1", false)]
    [InlineData("192.168.1.256", false)]
    [InlineData("localhost", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsPrivateIPv4_RispettaLeRegoleDegliScript(string? value, bool expected)
        => Assert.Equal(expected, SetupInputRules.IsPrivateIPv4(value));

    [Theory]
    [InlineData("pi", true)]
    [InlineData("semos", true)]
    [InlineData("user.name-1_2", true)]
    [InlineData("pi;rm -rf /", false)]
    [InlineData("pi@host", false)]
    [InlineData("pi user", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidPanelUser_RifiutaMetacaratteri(string? user, bool expected)
        => Assert.Equal(expected, SetupInputRules.IsValidPanelUser(user));

    [Fact]
    public void ValidateInput_AccettaConfigurazioneValidaENormalizzaSpazi()
    {
        var input = ValidInput() with { PanelIp = " 192.168.1.221 ", ListenAddress = " 192.168.1.213 ", PanelUser = " semos " };
        var result = WizardInputValidator.Validate(input);
        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        var normalized = input.Normalized();
        Assert.Equal("192.168.1.221", normalized.PanelIp);
        Assert.Equal("192.168.1.213", normalized.ListenAddress);
        Assert.Equal("semos", normalized.PanelUser);
    }

    [Fact]
    public void ValidateInput_ErroriAzionabiliPerCampiNonValidi()
    {
        var result = WizardInputValidator.Validate(new WizardInput
        {
            PanelIp = "192.168.1.999",
            ListenAddress = "192.168.1.1",
            Port = 70000,
            PanelUser = "pi;boh",
        });
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("IP del pannello", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("porta TCP", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("utente SSH", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateInput_RifiutaStessoIpPerPcEPannello()
    {
        var result = WizardInputValidator.Validate(ValidInput() with { ListenAddress = "192.168.1.221" });
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("diversi", StringComparison.Ordinal));
    }

    [Fact]
    public void Preflight_RetePrivataUnicoIp_PuoProcedere()
    {
        var snapshot = new NetworkSnapshot(new[]
        {
            new NetworkAddressInfo("192.168.1.213", 15, "Ethernet", "Private", true),
        });
        var result = NetworkPreflight.Evaluate(snapshot, ValidInput(), portOccupiedByOtherProcess: false);
        Assert.True(result.CanProceed, result.ErrorText);
        Assert.Empty(result.Errors);
        Assert.Equal(new[] { "192.168.1.213" }, result.ListenCandidates);
        Assert.Equal("192.168.1.213", result.SuggestedListenAddress);
    }

    [Fact]
    public void Preflight_RetePubblica_ErroreAzionabileConComando()
    {
        var snapshot = new NetworkSnapshot(new[]
        {
            new NetworkAddressInfo("192.168.1.213", 15, "Ethernet", "Public", true),
        });
        var result = NetworkPreflight.Evaluate(snapshot, ValidInput(), portOccupiedByOtherProcess: false);
        Assert.False(result.CanProceed);
        var text = result.ErrorText;
        Assert.Contains("non è impostata come Privata", text);
        Assert.Contains("Set-NetConnectionProfile -InterfaceIndex 15 -NetworkCategory Private", text);
        Assert.Contains("Profilo di rete: Privata", text);
    }

    [Fact]
    public void Preflight_IpMultipli_WarningESceltaRichiesta()
    {
        var snapshot = new NetworkSnapshot(new[]
        {
            new NetworkAddressInfo("192.168.1.213", 15, "Ethernet", "Private", true),
            new NetworkAddressInfo("10.0.0.5", 7, "VPN", "Private", true),
            new NetworkAddressInfo("127.0.0.1", 1, "Loopback", "Private", true),
        });
        var result = NetworkPreflight.Evaluate(snapshot, ValidInput(), portOccupiedByOtherProcess: false);
        Assert.True(result.CanProceed, result.ErrorText);
        Assert.Equal(new[] { "192.168.1.213", "10.0.0.5" }, result.ListenCandidates);
        Assert.Null(result.SuggestedListenAddress);
        Assert.Contains(result.Warnings, w => w.Contains("più indirizzi IPv4 privati", StringComparison.Ordinal));

        var wrong = NetworkPreflight.Evaluate(snapshot, ValidInput() with { ListenAddress = "10.0.0.5" }, false);
        Assert.True(wrong.CanProceed, wrong.ErrorText);
    }

    [Fact]
    public void Preflight_IpNonRilevatoOPortaOccupata_ErroriAzionabili()
    {
        var snapshot = new NetworkSnapshot(new[]
        {
            new NetworkAddressInfo("192.168.1.213", 15, "Ethernet", "Private", true),
        });
        var missing = NetworkPreflight.Evaluate(snapshot, ValidInput() with { ListenAddress = "192.168.1.214" }, false);
        Assert.False(missing.CanProceed);
        Assert.Contains("non è tra gli indirizzi IPv4 privati attivi", missing.ErrorText);

        var occupied = NetworkPreflight.Evaluate(snapshot, ValidInput(), portOccupiedByOtherProcess: true);
        Assert.False(occupied.CanProceed);
        Assert.Contains("porta TCP 8765 è già occupata", occupied.ErrorText);
        Assert.Contains("Address del widget", occupied.ErrorText);
    }

    [Fact]
    public void Preflight_NessunIpPrivato_Errore()
    {
        var snapshot = new NetworkSnapshot(new[]
        {
            new NetworkAddressInfo("8.8.8.8", 4, "Wi-Fi", "Public", true),
        });
        var result = NetworkPreflight.Evaluate(snapshot, ValidInput(), false);
        Assert.False(result.CanProceed);
        Assert.Contains("Nessun indirizzo IPv4 privato attivo", result.ErrorText);
    }

    [Fact]
    public void Preflight_AdattatoreGiù_NonCompareTraICandidati()
    {
        var snapshot = new NetworkSnapshot(new[]
        {
            new NetworkAddressInfo("192.168.1.213", 15, "Ethernet", "Private", false),
        });
        var result = NetworkPreflight.Evaluate(snapshot, ValidInput(), false);
        Assert.False(result.CanProceed);
        Assert.Empty(result.ListenCandidates);
        Assert.Contains("Nessun indirizzo IPv4 privato attivo", result.ErrorText);
    }
}
