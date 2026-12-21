using PFMonitor.Setup.Core;

namespace PFMonitor.Setup.Core.Tests;

public class OutputParserAndTokenTests
{
    private const string SampleToken = "AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_abcd";
    private const string SampleFingerprint = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public void ParseInstallOutput_EstraeTokenEImprontaEMaiLiRiportaNelleRighe()
    {
        var stdout = string.Join("\r\n", new[]
        {
            "Generato certificato server self-signed con SAN IP:192.168.1.213.",
            "Certificate fingerprint (SHA-256): " + SampleFingerprint,
            "Scadenza certificato server: 2028-01-20 13:49 UTC.",
            "Nuovo token generato: viene mostrato una sola volta, conservarlo ora.",
            "Token: " + SampleToken,
            "ACL device PawnIO aggiornata: accesso completo solo a SYSTEM, Administrators e NT SERVICE\\HomeCanvasPcStats; riavviare il PC se cpu.temp resta n/d.",
            "[OK] Servizio Windows 'HomeCanvasPcStats' in esecuzione con account NT SERVICE\\HomeCanvasPcStats.",
            "[OK] Regola firewall 'HomeCanvasPcStats HTTPS' ristretta a TCP/8765, profilo Private, 192.168.1.213, IP pannello 192.168.1.221.",
            "[WARN] Device PawnIO non rilevato (ROOT\\PAWNIO\\0000): cpu.temp restera' n/d.",
            "[OK] Certificato server valido per 192.168.1.213; impronta SHA-256 " + SampleFingerprint + ".",
            "Certificate fingerprint (SHA-256): " + SampleFingerprint,
            "[OK] GET /v1/health su https://192.168.1.213:8765 con verifica TLS e pinning del certificato: HTTP 200, token accettato, versione 0.1.0.",
            "Verifica post-installazione completata: OK.",
            "Riepilogo installazione HomeCanvasPcStats:",
            "Installazione completata.",
        });

        var parsed = OutputParser.ParseInstallOutput(stdout, string.Empty);
        Assert.Equal(SampleToken, parsed.Token);
        Assert.Equal(SampleFingerprint, parsed.CertificateFingerprint);
        Assert.True(parsed.Completed);
        Assert.True(parsed.VerificationCompleted);
        Assert.False(parsed.HasProblems);
        Assert.Equal(4, parsed.Entries.Count(e => e.Level == OutputLevel.Ok));
        var warnEntry = Assert.Single(parsed.Entries, e => e.Level == OutputLevel.Warn);
        Assert.Contains("PawnIO", warnEntry.Message, StringComparison.Ordinal);
        var allText = string.Join("\n", parsed.Lines) + "\n" + string.Join("\n", parsed.Entries.Select(e => e.Message));
        Assert.DoesNotContain(SampleToken, allText);
        Assert.Contains(OutputParser.TokenPlaceholder, allText);
        Assert.Contains("Certificate fingerprint (SHA-256): " + SampleFingerprint, allText);
    }

    [Fact]
    public void ParseInstallOutput_NormalizzaImprontaConMaiuscoleDuePuntiESpazi()
    {
        var spaced = string.Join(":", Enumerable.Range(0, 32).Select(i => SampleFingerprint.Substring(i * 2, 2).ToUpperInvariant()));
        var parsed = OutputParser.ParseInstallOutput("Certificate fingerprint (SHA-256): " + spaced + "\r\n", string.Empty);
        Assert.Equal(SampleFingerprint, parsed.CertificateFingerprint);
        Assert.Contains("Certificate fingerprint (SHA-256): " + SampleFingerprint, parsed.Lines);
    }

    [Fact]
    public void ParseInstallOutput_RiconosceErroriEIgnoraRumorePowerShell()
    {
        var stdout = string.Join("\n", new[]
        {
            "[FAIL] Regola firewall 'HomeCanvasPcStats HTTPS': IP del pannello atteso 192.168.1.222, trovato 192.168.1.221.",
            "ERRORE: Verifica post-installazione non riuscita:",
            " - [FAIL] Regola firewall errata",
        });
        var stderr = string.Join("\r\n", new[]
        {
            "At line:1 char:1",
            "+ & { ... }",
            "    + CategoryInfo          : NotSpecified: ([string]:String) [], RemoteException",
            "    + FullyQualifiedErrorId : NativeCommandError",
            "",
        });
        var parsed = OutputParser.ParseInstallOutput(stdout, stderr);
        Assert.True(parsed.HasProblems);
        Assert.Contains(parsed.Failures, f => f.Contains("IP del pannello atteso", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, e => e.Contains("Verifica post-installazione non riuscita", StringComparison.Ordinal));
        Assert.DoesNotContain(parsed.Errors, e => e.Contains("CategoryInfo", StringComparison.Ordinal));
        Assert.DoesNotContain(parsed.Lines, l => l.Contains("CategoryInfo", StringComparison.Ordinal));
        Assert.False(parsed.Completed);
    }

    [Fact]
    public void ParseVerifyOutput_RiconosceFallimentiEMessaggiAzionabili()
    {
        var stdout = string.Join("\n", new[]
        {
            "[OK] Servizio Windows 'HomeCanvasPcStats' in esecuzione con account NT SERVICE\\HomeCanvasPcStats.",
            "[FAIL] Servizio Windows 'HomeCanvasPcStats' non in esecuzione (stato: Stopped). Avviarlo con Start-Service HomeCanvasPcStats oppure rieseguire install.ps1.",
            "[WARN] Device PawnIO non rilevato (ROOT\\PAWNIO\\0000): cpu.temp restera' n/d.",
            "Certificate fingerprint (SHA-256): " + SampleFingerprint,
        });
        var parsed = OutputParser.ParseVerifyOutput(stdout, "ERRORE: Verifica post-installazione non riuscita:\n - Servizio non avviato");
        Assert.True(parsed.HasProblems);
        Assert.Equal(SampleFingerprint, parsed.CertificateFingerprint);
        Assert.NotEmpty(parsed.Failures);
        Assert.Contains(parsed.Errors, e => e.Contains("Verifica post-installazione non riuscita", StringComparison.Ordinal));
        Assert.Contains(parsed.Entries, e => e.Level == OutputLevel.Ok);
        Assert.Contains(parsed.Entries, e => e.Level == OutputLevel.Warn);
    }

    [Fact]
    public void ParseRotateTokenOutput_EstraeSoloIlTokenEMaiLoMostra()
    {
        var parsed = OutputParser.ParseRotateTokenOutput("  " + SampleToken + "\r\n", string.Empty);
        Assert.Equal(SampleToken, parsed.Token);
        Assert.True(parsed.Completed);
        Assert.Single(parsed.Lines);
        Assert.DoesNotContain(SampleToken, string.Join("\n", parsed.Lines));
        Assert.Contains("mascherato", parsed.Lines[0], StringComparison.OrdinalIgnoreCase);

        var notConfigured = OutputParser.ParseRotateTokenOutput("", "Token non configurato: usare install.ps1 -GenerateToken.\r\n");
        Assert.Null(notConfigured.Token);
        Assert.False(notConfigured.Completed);
        Assert.Contains(notConfigured.Errors, e => e.Contains("Token non configurato", StringComparison.Ordinal));
        Assert.Contains(notConfigured.Errors, e => e.Contains("-GenerateToken", StringComparison.Ordinal));
    }

    [Fact]
    public void Sanitize_RimuoveTokenAncheSeComparsoInQualsiasiRiga()
    {
        var text = $"Token: {SampleToken}\nqualcosa {SampleToken} e Token: altrovalorelungo123";
        var sanitized = OutputParser.Sanitize(text, SampleToken);
        Assert.DoesNotContain(SampleToken, sanitized);
        Assert.DoesNotContain("altrovalorelungo123", sanitized);
        Assert.Contains(OutputParser.TokenPlaceholder, sanitized);
    }

    [Fact]
    public void TokenVault_MostraSoloMascheratoEConsenteCopiaSenzaToString()
    {
        var vault = new TokenVault();
        Assert.False(vault.HasToken);
        Assert.Equal(string.Empty, vault.MaskedDisplay);
        Assert.False(vault.TryCopyTo(_ => { }));

        vault.Set(SampleToken);
        Assert.True(vault.HasToken);
        Assert.DoesNotContain(SampleToken, vault.MaskedDisplay);
        Assert.DoesNotContain(SampleToken, vault.ToString());
        Assert.DoesNotContain(SampleToken, vault.Redact("log con " + SampleToken));

        string? copied = null;
        Assert.True(vault.TryCopyTo(t => copied = t));
        Assert.Equal(SampleToken, copied);

        Assert.Throws<ArgumentException>(() => vault.Set("token con spazi non validi!!"));
        vault.Clear();
        Assert.False(vault.HasToken);
    }
}
