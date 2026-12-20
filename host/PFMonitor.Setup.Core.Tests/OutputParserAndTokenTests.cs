using PFMonitor.Setup.Core;

namespace PFMonitor.Setup.Core.Tests;

public class OutputParserAndTokenTests
{
    private const string SampleToken = "AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_abcd";

    [Fact]
    public void ParseInstallOutput_EstraeTokenEMaiLoRiportaNelleRighe()
    {
        var stdout = string.Join("\r\n", new[]
        {
            "Generati CA locale e certificato server con SAN IP:192.168.1.213.",
            "Scadenze certificati: CA 2036-12-16 13:49 UTC; server 2028-01-20 13:49 UTC.",
            "Nuovo token generato: viene mostrato una sola volta, conservarlo ora.",
            "Token: " + SampleToken,
            "ACL device PawnIO aggiornata: accesso completo solo a SYSTEM, Administrators e NT SERVICE\\HomeCanvasPcStats; riavviare il PC se cpu.temp resta n/d.",
            "[OK] Servizio Windows 'HomeCanvasPcStats' in esecuzione con account NT SERVICE\\HomeCanvasPcStats.",
            "[OK] Regola firewall 'HomeCanvasPcStats HTTPS' ristretta a TCP/8765, profilo Private, 192.168.1.213, IP pannello 192.168.1.221.",
            "[WARN] Device PawnIO non rilevato (ROOT\\PAWNIO\\0000): cpu.temp restera' n/d.",
            "[OK] Certificati locali validi per 192.168.1.213; CA pubblica in C:\\ProgramData\\HomeCanvasPcStats\\ca.crt.",
            "[OK] GET /v1/health su https://192.168.1.213:8765 con verifica TLS e CA: HTTP 200, token accettato, versione 0.1.0.",
            "Verifica post-installazione completata: OK.",
            "Riepilogo installazione HomeCanvasPcStats:",
            "Installazione completata.",
        });

        var parsed = OutputParser.ParseInstallOutput(stdout, string.Empty);
        Assert.Equal(SampleToken, parsed.Token);
        Assert.True(parsed.Completed);
        Assert.True(parsed.VerificationCompleted);
        Assert.False(parsed.HasProblems);
        Assert.Equal(4, parsed.Entries.Count(e => e.Level == OutputLevel.Ok));
        var warnEntry = Assert.Single(parsed.Entries, e => e.Level == OutputLevel.Warn);
        Assert.Contains("PawnIO", warnEntry.Message, StringComparison.Ordinal);
        var allText = string.Join("\n", parsed.Lines) + "\n" + string.Join("\n", parsed.Entries.Select(e => e.Message));
        Assert.DoesNotContain(SampleToken, allText);
        Assert.Contains(OutputParser.TokenPlaceholder, allText);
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
        });
        var parsed = OutputParser.ParseVerifyOutput(stdout, "ERRORE: Verifica post-installazione non riuscita:\n - Servizio non avviato");
        Assert.True(parsed.HasProblems);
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

    [Fact]
    public void ParsePanelCaOutput_RiconosceOkRiavvioESalto()
    {
        var ok = OutputParser.ParsePanelCaOutput(string.Join("\n", new[]
        {
            "CA pubblica da installare: /tmp/pfmonitor-ca.crt",
            "Verifica catena openssl: /usr/local/share/ca-certificates/pfmonitor-host-ca.crt: OK",
            "HomeCanvas riavviato: homecanvas.service attivo.",
            "OK: certificato pubblico CA installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt, trust store aggiornato e catena verificata con openssl verify.",
        }), 0);
        Assert.True(ok.Completed);
        Assert.False(ok.HasProblems);
        Assert.Contains("HomeCanvas riavviato", ok.Lines[2]);
        Assert.Contains(ok.Entries, e => e.Level == OutputLevel.Ok && e.Message.StartsWith("OK:", StringComparison.Ordinal));

        var skipped = OutputParser.ParsePanelCaOutput("Servizio systemd utente homecanvas.service non presente: riavvio di HomeCanvas saltato.\nOK: certificato pubblico CA installato", 0);
        Assert.Contains(skipped.Entries, e => e.Level == OutputLevel.Warn && e.Message.Contains("saltato", StringComparison.Ordinal));
        Assert.True(skipped.Completed);

        var failed = OutputParser.ParsePanelCaOutput("ERRORE: openssl verify non riuscito", 1);
        Assert.False(failed.Completed);
        Assert.True(failed.HasProblems);
        Assert.Contains(failed.Errors, e => e.Contains("openssl verify", StringComparison.Ordinal));
    }
}
