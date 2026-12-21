using PFMonitor.Setup.Core;

namespace PFMonitor.Setup.Core.Tests;

public class DataAndPolicyTests
{
    [Fact]
    public void PackageLocator_TrovaRadiceDaSottocartellaEVerificaFileRichiesti()
    {
        var root = Path.Combine(Path.GetTempPath(), "pfmonitor-pkg-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "host", "artifacts", "publish", "win-x64"));
            Directory.CreateDirectory(Path.Combine(root, "tools"));
            Directory.CreateDirectory(Path.Combine(root, "exports"));
            foreach (var relative in PackageLocator.GetRequiredRelativeFiles().Concat(PackageLocator.GetOptionalRelativeFiles()))
            {
                var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                File.WriteAllText(full, "test");
            }
            var nested = Path.Combine(root, "host", "artifacts", "publish", "wizard-win-x64");
            Directory.CreateDirectory(nested);

            var found = PackageLocator.FindRoot(new[] { nested, Path.Combine(root, "inesistente") });
            Assert.Equal(Path.GetFullPath(root), found);
            Assert.Empty(PackageLocator.FindMissingRequiredFiles(root));
            Assert.Empty(PackageLocator.FindMissingOptionalFiles(root));

            File.Delete(Path.Combine(root, "host", "install.ps1"));
            Assert.False(PackageLocator.LooksLikePackageRoot(root));
            Assert.Contains("host/install.ps1", PackageLocator.FindMissingRequiredFiles(root));
            Assert.Null(PackageLocator.FindRoot(new[] { nested }));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void InstallMetadata_ParseLeggeConfigurazioneSenzaSegretiENormalizzaFingerprint()
    {
        var fingerprint = new string('a', 64);
        var json = "{\"listenAddress\":\"192.168.1.213\",\"port\":8765,\"panelIp\":\"192.168.1.221\",\"panelUser\":\"semos\",\"certificateFingerprint\":\"" + fingerprint + "\",\"serverExpiresUtc\":\"2028-01-20T13:49:00Z\",\"externalCertificate\":false}";
        Assert.True(InstallMetadata.TryParse(json, out var metadata));
        Assert.NotNull(metadata);
        Assert.Equal("192.168.1.213", metadata!.ListenAddress);
        Assert.Equal(8765, metadata.Port);
        Assert.Equal("192.168.1.221", metadata.PanelIp);
        Assert.Equal("semos", metadata.PanelUser);
        Assert.Equal(fingerprint, metadata.CertificateFingerprint);
        Assert.True(metadata.HasCertificateFingerprint);
        Assert.Equal("2028-01-20T13:49:00Z", metadata.ServerExpiresUtc);
        Assert.False(metadata.ExternalCertificate);
        Assert.Equal("semos", metadata.ToWizardInput().PanelUser);
        Assert.False(metadata.ToWizardInput().GenerateToken);

        var spaced = json.Replace("\"certificateFingerprint\":\"" + fingerprint + "\"", "\"certificateFingerprint\":\"" + string.Join(":", Enumerable.Range(0, 32).Select(_ => "AA")).ToUpperInvariant() + "\"");
        Assert.True(InstallMetadata.TryParse(spaced, out var spacedMeta));
        Assert.Equal(new string('a', 64), spacedMeta!.CertificateFingerprint);

        var legacy = "{\"listenAddress\":\"192.168.1.213\",\"port\":8765,\"panelIp\":\"192.168.1.221\",\"panelUser\":\"semos\",\"managedCa\":false,\"caExportPath\":\"C:\\\\old\\\\ca.crt\",\"caExpiresUtc\":\"2036-12-16T13:49:00Z\",\"serverExpiresUtc\":\"2028-01-20T13:49:00Z\"}";
        Assert.True(InstallMetadata.TryParse(legacy, out var legacyMeta));
        Assert.NotNull(legacyMeta);
        Assert.Equal(string.Empty, legacyMeta!.CertificateFingerprint);
        Assert.False(legacyMeta.HasCertificateFingerprint);
        Assert.True(legacyMeta.ExternalCertificate);

        Assert.False(InstallMetadata.TryParse("{\"listenAddress\":\"8.8.8.8\",\"port\":8765,\"panelIp\":\"192.168.1.221\",\"panelUser\":\"pi\"}", out _));
        Assert.False(InstallMetadata.TryParse("non json", out _));
        Assert.False(InstallMetadata.TryParse("{\"listenAddress\":\"192.168.1.213\",\"port\":0,\"panelIp\":\"192.168.1.221\",\"panelUser\":\"pi\"}", out _));
    }

    [Fact]
    public void CertificateFingerprint_NormalizzaMaiuscoleDuePuntiSpaziERifiutaValoriNonValidi()
    {
        var raw = string.Concat(Enumerable.Repeat("0123456789abcdef", 4));
        Assert.Equal(raw, CertificateFingerprint.Normalize(raw));
        Assert.Equal(raw, CertificateFingerprint.Normalize(raw.ToUpperInvariant()));
        Assert.Equal(raw, CertificateFingerprint.Normalize(string.Join(":", Enumerable.Range(0, 32).Select(i => raw.Substring(i * 2, 2).ToUpperInvariant()))));
        Assert.Equal(raw, CertificateFingerprint.Normalize(" " + string.Join(" ", Enumerable.Range(0, 16).Select(i => raw.Substring(i * 4, 4))) + " "));
        Assert.True(CertificateFingerprint.IsValid(raw));
        Assert.Null(CertificateFingerprint.Normalize(null));
        Assert.Null(CertificateFingerprint.Normalize(string.Empty));
        Assert.Null(CertificateFingerprint.Normalize(new string('a', 63)));
        Assert.Null(CertificateFingerprint.Normalize(new string('a', 65)));
        Assert.Null(CertificateFingerprint.Normalize(new string('g', 64)));
        Assert.False(CertificateFingerprint.IsValid("non-hex"));
    }

    [Fact]
    public void PawnIoPolicy_ValidaHashVersioneFirmaEFirmatario()
    {
        var file = Path.Combine(Path.GetTempPath(), "pawnio-test-" + Guid.NewGuid().ToString("N") + ".exe");
        File.WriteAllBytes(file, new byte[] { 1, 2, 3 });
        try
        {
            var info = new PawnIoArtifactInfo(
                file,
                PawnIoPolicy.ExpectedSha256.ToUpperInvariant(),
                "2.2.0.0",
                "2.2.0",
                "Valid",
                "E=admin@namazso.eu, CN=namazso.eu, O=namazso, L=Debrecen, C=HU",
                "namazso.eu");
            var result = PawnIoPolicy.Validate(info);
            Assert.True(result.IsValid, result.ProblemText);
            Assert.Empty(result.Problems);
            Assert.Contains("PawnIO 2.2.0 verificato", result.Summary);

            var wrongHash = PawnIoPolicy.Validate(info with { Sha256 = new string('0', 64) });
            Assert.False(wrongHash.IsValid);
            Assert.Contains(wrongHash.Problems, p => p.Contains("Hash SHA-256 non corrispondente", StringComparison.Ordinal));

            var wrongVersion = PawnIoPolicy.Validate(info with { FileVersion = "2.3.0.0" });
            Assert.False(wrongVersion.IsValid);
            Assert.Contains(wrongVersion.Problems, p => p.Contains("Versione file non corrispondente", StringComparison.Ordinal));

            var unsigned = PawnIoPolicy.Validate(info with { SignatureStatus = "NotSigned" });
            Assert.False(unsigned.IsValid);
            Assert.Contains(unsigned.Problems, p => p.Contains("Firma Authenticode non valida o assente", StringComparison.Ordinal));

            var wrongSigner = PawnIoPolicy.Validate(info with { SignerSubject = "CN=altro, O=altro" });
            Assert.False(wrongSigner.IsValid);
            Assert.Contains(wrongSigner.Problems, p => p.Contains("Firmatario Authenticode inatteso", StringComparison.Ordinal));

            File.Delete(file);
            var missing = PawnIoPolicy.Validate(info);
            Assert.False(missing.IsValid);
            Assert.Contains(missing.Problems, p => p.Contains("non trovato", StringComparison.Ordinal));
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [Theory]
    [InlineData("1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032", "2.2.0.0", "Valid", "CN=namazso.eu, O=namazso, L=Debrecen, C=HU", true)]
    [InlineData("1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032", "2.2.0", "Valid", "CN=namazso.eu, O=namazso", true)]
    [InlineData("1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032", "2.2.0.0", "Valid", "CN=altro, O=altro", false)]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000", "2.2.0.0", "Valid", "CN=namazso.eu, O=namazso", false)]
    [InlineData("1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032", "2.3.0.0", "Valid", "CN=namazso.eu, O=namazso", false)]
    [InlineData("1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032", "2.2.0.0", "NotSigned", "CN=namazso.eu, O=namazso", false)]
    public void PawnIoPolicy_ControlliCombinati(string sha, string version, string status, string subject, bool expectedValid)
    {
        var file = Path.Combine(Path.GetTempPath(), "pawnio-test-" + Guid.NewGuid().ToString("N") + ".exe");
        File.WriteAllBytes(file, new byte[] { 1, 2, 3 });
        try
        {
            var result = PawnIoPolicy.Validate(new PawnIoArtifactInfo(file, sha, version, version, status, subject));
            Assert.Equal(expectedValid, result.IsValid);
            if (!expectedValid)
                Assert.NotEmpty(result.Problems);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void PawnIoPolicy_TestoSpiegazioneERiferimentiUfficiali()
    {
        var explanation = PawnIoPolicy.BuildExplanationText();
        Assert.Contains("driver di terze parti", explanation, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("open source", explanation, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("non è un programma malevolo", explanation, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("scarica", explanation.Split('.')[0], StringComparison.OrdinalIgnoreCase);
        Assert.Equal("https://github.com/namazso/PawnIO", PawnIoPolicy.OfficialRepositoryUrl);
        Assert.Equal("https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO", PawnIoPolicy.OfficialWikiUrl);
        Assert.Equal("1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032", PawnIoPolicy.ExpectedSha256);
        Assert.Contains(PawnIoPolicy.ExpectedSha256, PawnIoPolicy.BuildVerifiedDataText());
        Assert.Contains("cpu_temp_unavailable", PawnIoPolicy.BuildWithoutPawnIoText());
        Assert.Contains("n/d", PawnIoPolicy.BuildWithoutPawnIoText());
    }

    [Fact]
    public void RiepilogoFinale_NonContieneTokenEIndicaImprontaEPassiHomeCanvas()
    {
        var fingerprint = string.Concat(Enumerable.Repeat("0123456789abcdef", 4));
        var model = new SummaryModel(
            "192.168.1.213",
            8765,
            "192.168.1.221",
            "semos",
            fingerprint,
            ExternalCertificate: false,
            TokenAvailable: true,
            PawnIoDevicePresent: false,
            PawnIoInstallChosen: false,
            HostVersion: "0.1.0");
        var text = HomeCanvasInstructions.BuildNextStepsText(model);
        Assert.Contains("https://192.168.1.213:8765", text);
        Assert.Contains("http://192.168.1.221:8090", text);
        Assert.Contains("Certificate fingerprint (SHA-256): " + fingerprint, text);
        Assert.Contains("Certificate fingerprint (SHA-256)", text);
        Assert.Contains("nessuna CA va installata sul Raspberry Pi", text);
        Assert.Contains("update-ca-certificates --fresh", text);
        Assert.Contains("pfmonitor-host-ca.crt", text);
        Assert.Contains("Settings", text);
        Assert.Contains("Display", text);
        Assert.Contains("Dashboard", text);
        Assert.Contains("Widgets written in Dart", text);
        Assert.Contains("dms1e4_pc_stats_custom.dart", text);
        Assert.Contains("PC stats", text);
        Assert.Contains("cpu_temp_unavailable", text);
        Assert.Contains("Save to panel", text);
        Assert.DoesNotContain("Installare sul Pi la CA", text);
        Assert.DoesNotContain("PRIVATE KEY", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(@"Token:\s*[A-Za-z0-9_-]{16,}", text);
        Assert.Contains("Ruota token", text);
        Assert.Equal("https://192.168.1.213:8765/v1/stats", HomeCanvasInstructions.BuildWidgetStatsUrl("192.168.1.213", 8765));
        Assert.Equal("https://192.168.1.213:8765/v1/health", HomeCanvasInstructions.BuildHealthUrl("192.168.1.213", 8765));

        var missing = HomeCanvasInstructions.BuildNextStepsText(model with { CertificateFingerprint = null, TokenAvailable = false });
        Assert.Contains("non disponibile in questa sessione", missing);
        Assert.Contains("in questa sessione non è stato generato", missing);

        var external = HomeCanvasInstructions.BuildNextStepsText(model with { ExternalCertificate = true });
        Assert.Contains("Certificato server esterno", external);

        var fingerprintText = HomeCanvasInstructions.BuildFingerprintText(fingerprint.ToUpperInvariant(), "2028-01-20T13:49:00Z", "192.168.1.213", 8765, false);
        Assert.Contains("Certificate fingerprint (SHA-256): " + fingerprint, fingerprintText);
        Assert.Contains("Scadenza certificato server: 2028-01-20T13:49:00Z", fingerprintText);
        Assert.Contains("non serve installare alcuna CA", fingerprintText);
        var missingFingerprintText = HomeCanvasInstructions.BuildFingerprintText("AA:BB", "", "192.168.1.213", 8765, false);
        Assert.Contains("non ancora disponibile", missingFingerprintText);
        var validFpText = HomeCanvasInstructions.BuildFingerprintText(fingerprint, "", "192.168.1.213", 8765, false);
        Assert.Contains(fingerprint, validFpText);
        Assert.Contains("non serve installare alcuna CA", validFpText);

        var cleanup = HomeCanvasInstructions.BuildLegacyCaCleanupText("192.168.1.221", "semos");
        Assert.Contains("ssh semos@192.168.1.221", cleanup);
        Assert.Contains("/usr/local/share/ca-certificates/pfmonitor-host-ca.crt", cleanup);
        Assert.Contains("update-ca-certificates --fresh", cleanup);
        Assert.Contains("/tmp/pfmonitor-ca.crt", cleanup);
        Assert.Contains("/tmp/install-panel-ca.sh", cleanup);
        Assert.Contains("restart homecanvas.service", cleanup);
        var genericCleanup = HomeCanvasInstructions.BuildLegacyCaCleanupText("8.8.8.8", "pi;rm");
        Assert.Contains("<UTENTE_PI>@<IP_PI>", genericCleanup);
    }
}
