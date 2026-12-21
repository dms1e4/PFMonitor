using System.Net;
using HomeCanvasPcStats.Core.Hosting;
using HomeCanvasPcStats.Hosting;

namespace HomeCanvasPcStats.Host.Tests;

public class HostCertificateTests
{
    [Fact]
    public void LoadsAndValidatesSelfSignedPemCertificateWithMatchingSan()
    {
        var server = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback);
        var directory = CreateTempDirectory(server);
        try
        {
            using var certificate = HostCertificate.Load(directory, IPAddress.Loopback);

            Assert.True(certificate.HasPrivateKey);
            Assert.Equal(certificate.Subject, certificate.Issuer);
            HostCertificate.Validate(certificate, IPAddress.Loopback, DateTimeOffset.UtcNow);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RejectsCertificateForDifferentIp()
    {
        var server = TestServerCertificates.CreateSelfSigned(IPAddress.Parse("192.168.1.222"));
        var directory = CreateTempDirectory(server);
        try
        {
            var ex = Assert.Throws<InvalidDataException>(() => HostCertificate.Load(directory, IPAddress.Parse("192.168.1.213")));
            Assert.Contains("SAN", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RejectsExpiredAndNotYetValidCertificates()
    {
        var now = DateTimeOffset.UtcNow;

        using var expired = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback, now.AddDays(-3), now.AddDays(-1))
            .CreateCertificateWithKey();
        Assert.Throws<InvalidDataException>(() => HostCertificate.Validate(expired, IPAddress.Loopback, now));

        using var future = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback, now.AddDays(1), now.AddDays(2))
            .CreateCertificateWithKey();
        Assert.Throws<InvalidDataException>(() => HostCertificate.Validate(future, IPAddress.Loopback, now));
    }

    [Fact]
    public void RejectsCertificateWithoutServerAuthOrWithoutPrivateKeyOrAsCa()
    {
        using var noEku = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback, includeServerAuth: false).CreateCertificateWithKey();
        Assert.Throws<InvalidDataException>(() => HostCertificate.Validate(noEku, IPAddress.Loopback, DateTimeOffset.UtcNow));

        using var publicOnly = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback).CreatePublicCertificate();
        Assert.Throws<InvalidDataException>(() => HostCertificate.Validate(publicOnly, IPAddress.Loopback, DateTimeOffset.UtcNow));

        using var caLeaf = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback, isCertificateAuthority: true).CreateCertificateWithKey();
        Assert.Throws<InvalidDataException>(() => HostCertificate.Validate(caLeaf, IPAddress.Loopback, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RejectsCertificateWithoutBasicConstraintsOrKeyUsage()
    {
        using var noBasicConstraints = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback, includeBasicConstraints: false).CreateCertificateWithKey();
        Assert.Throws<InvalidDataException>(() => HostCertificate.Validate(noBasicConstraints, IPAddress.Loopback, DateTimeOffset.UtcNow));

        using var noKeyUsage = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback, includeKeyUsage: false).CreateCertificateWithKey();
        Assert.Throws<InvalidDataException>(() => HostCertificate.Validate(noKeyUsage, IPAddress.Loopback, DateTimeOffset.UtcNow));

        using var noKeyEncipherment = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback, includeKeyEncipherment: false).CreateCertificateWithKey();
        Assert.Throws<InvalidDataException>(() => HostCertificate.Validate(noKeyEncipherment, IPAddress.Loopback, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RejectsWeakRsaKey()
    {
        using var weak = TestServerCertificates.CreateSelfSigned(IPAddress.Loopback, rsaKeySize: 1024).CreateCertificateWithKey();

        Assert.Throws<InvalidDataException>(() => HostCertificate.Validate(weak, IPAddress.Loopback, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RejectsMissingOrCorruptFiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"pfmonitor-cert-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            Assert.Throws<InvalidDataException>(() => HostCertificate.Load(directory, IPAddress.Loopback));

            File.WriteAllText(HostLayout.CertificatePath(directory), "not a certificate");
            File.WriteAllText(HostLayout.PrivateKeyPath(directory), "not a key");
            Assert.Throws<InvalidDataException>(() => HostCertificate.Load(directory, IPAddress.Loopback));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory(TestServerCertificate server)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"pfmonitor-cert-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        File.WriteAllText(HostLayout.CertificatePath(directory), server.CertificatePem);
        File.WriteAllText(HostLayout.PrivateKeyPath(directory), server.PrivateKeyPem);
        return directory;
    }
}
