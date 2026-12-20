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
    public void InstallMetadata_ParseLeggeConfigurazioneSenzaSegretiEUsaCaPredefinita()
    {
        var json = "{\"listenAddress\":\"192.168.1.213\",\"port\":8765,\"panelIp\":\"192.168.1.221\",\"panelUser\":\"semos\",\"managedCa\":true,\"caExportPath\":\"\",\"caExpiresUtc\":\"2036-12-16T13:49:00Z\",\"serverExpiresUtc\":\"2028-01-20T13:49:00Z\"}";
        Assert.True(InstallMetadata.TryParse(json, out var metadata));
        Assert.NotNull(metadata);
        Assert.Equal("192.168.1.213", metadata!.ListenAddress);
        Assert.Equal(8765, metadata.Port);
        Assert.Equal("192.168.1.221", metadata.PanelIp);
        Assert.Equal("semos", metadata.PanelUser);
        Assert.True(metadata.ManagedCa);
        var expectedCa = Path.Combine(@"C:\data", "ca.crt");
        Assert.Equal(expectedCa, metadata.GetEffectiveCaPath(@"C:\data"));
        Assert.Equal("semos", metadata.ToWizardInput().PanelUser);
        Assert.False(metadata.ToWizardInput().GenerateToken);

        var external = json.Replace("\"managedCa\":true", "\"managedCa\":false").Replace("\"panelUser\":\"semos\"", "\"panelUser\":\"semos\"");
        Assert.True(InstallMetadata.TryParse(external, out var externalMeta));
        Assert.Null(externalMeta!.GetEffectiveCaPath(@"C:\data"));

        Assert.False(InstallMetadata.TryParse("{\"listenAddress\":\"8.8.8.8\",\"port\":8765,\"panelIp\":\"192.168.1.221\",\"panelUser\":\"pi\",\"managedCa\":true}", out _));
        Assert.False(InstallMetadata.TryParse("non json", out _));
        Assert.False(InstallMetadata.TryParse("{\"listenAddress\":\"192.168.1.213\",\"port\":0,\"panelIp\":\"192.168.1.221\",\"panelUser\":\"pi\"}", out _));
    }

    [Fact]
    public void CaCertificateGuard_AccettaSoloUnCertificatoPubblicoERifiutaChiaviPrivate()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pfmonitor-ca-guard-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var publicCa = Path.Combine(dir, "ca.crt");
            File.WriteAllText(publicCa, "-----BEGIN CERTIFICATE-----\nMIIB\n-----END CERTIFICATE-----\n");
            Assert.Empty(CaCertificateGuard.ValidatePublicCaFile(publicCa));

            var customPublic = Path.Combine(dir, "ca-pubblica.crt");
            File.WriteAllText(customPublic, "-----BEGIN CERTIFICATE-----\nMIIB\n-----END CERTIFICATE-----\n");
            Assert.Empty(CaCertificateGuard.ValidatePublicCaFile(customPublic));

            var privateKey = Path.Combine(dir, "ca.key");
            File.WriteAllText(privateKey, "-----BEGIN PRIVATE KEY-----\nMIIB\n-----END PRIVATE KEY-----\n");
            Assert.NotEmpty(CaCertificateGuard.ValidatePublicCaFile(privateKey));

            var mixed = Path.Combine(dir, "misto.crt");
            File.WriteAllText(mixed, "-----BEGIN CERTIFICATE-----\nMIIB\n-----END CERTIFICATE-----\n-----BEGIN PRIVATE KEY-----\nMIIB\n-----END PRIVATE KEY-----\n");
            Assert.Contains(CaCertificateGuard.ValidatePublicCaFile(mixed), p => p.Contains("chiave privata", StringComparison.Ordinal));

            var two = Path.Combine(dir, "due.crt");
            File.WriteAllText(two, "-----BEGIN CERTIFICATE-----\nA\n-----END CERTIFICATE-----\n-----BEGIN CERTIFICATE-----\nB\n-----END CERTIFICATE-----\n");
            Assert.NotEmpty(CaCertificateGuard.ValidatePublicCaFile(two));

            Assert.NotEmpty(CaCertificateGuard.ValidatePublicCaFile(Path.Combine(dir, "assente.crt")));
            var forbiddenName = Path.Combine(dir, "server.crt");
            File.WriteAllText(forbiddenName, "-----BEGIN CERTIFICATE-----\nA\n-----END CERTIFICATE-----\n");
            Assert.Contains(CaCertificateGuard.ValidatePublicCaFile(forbiddenName), p => p.Contains("non è il certificato pubblico", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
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
    public void RiepilogoFinale_NonContieneTokenEIndicaIPassiHomeCanvas()
    {
        var model = new SummaryModel(
            "192.168.1.213",
            8765,
            "192.168.1.221",
            "semos",
            @"C:\ProgramData\HomeCanvasPcStats\ca.crt",
            ManagedCa: true,
            TokenAvailable: true,
            PawnIoDevicePresent: false,
            PawnIoInstallChosen: false,
            HostVersion: "0.1.0");
        var text = HomeCanvasInstructions.BuildNextStepsText(model);
        Assert.Contains("https://192.168.1.213:8765", text);
        Assert.Contains("http://192.168.1.221:8090", text);
        Assert.Contains("Settings", text);
        Assert.Contains("Display", text);
        Assert.Contains("Dashboard", text);
        Assert.Contains("Widgets written in Dart", text);
        Assert.Contains("dms1e4_pc_stats_custom.dart", text);
        Assert.Contains("PC stats", text);
        Assert.Contains("cpu_temp_unavailable", text);
        Assert.Contains("Save to panel", text);
        Assert.DoesNotContain("PRIVATE KEY", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(@"Token:\s*[A-Za-z0-9_-]{16,}", text);
        Assert.Contains("Ruota token", text);
        Assert.Equal("https://192.168.1.213:8765/v1/stats", HomeCanvasInstructions.BuildWidgetStatsUrl("192.168.1.213", 8765));
        Assert.Equal("https://192.168.1.213:8765/v1/health", HomeCanvasInstructions.BuildHealthUrl("192.168.1.213", 8765));

        var external = HomeCanvasInstructions.BuildNextStepsText(model with { ManagedCa = false, CaCertificatePath = null, TokenAvailable = false });
        Assert.Contains("Certificato server esterno", external);
        Assert.Contains("in questa sessione non è stato generato", external);
    }
}
