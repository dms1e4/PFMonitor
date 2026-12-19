using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace HomeCanvasPcStats.Host.Tests;

internal sealed class TestCertificateAuthority : IDisposable
{
    private readonly RSA _key;
    private readonly X509Certificate2 _certificate;

    public TestCertificateAuthority()
    {
        _key = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=PFMonitor Test Root CA",
            _key,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign,
            critical: true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, critical: false));

        var now = DateTimeOffset.UtcNow;
        _certificate = request.CreateSelfSigned(now.AddDays(-60), now.AddDays(30));
    }

    public X509Certificate2 Certificate => _certificate;

    public TestServerCertificate IssueServerCertificate(
        IPAddress san,
        DateTimeOffset? notBefore = null,
        DateTimeOffset? notAfter = null,
        bool includeServerAuth = true,
        bool isCertificateAuthority = false,
        int rsaKeySize = 2048)
    {
        using var key = RSA.Create(rsaKeySize);
        var request = new CertificateRequest(
            "CN=PFMonitor Test Server",
            key,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(isCertificateAuthority, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,
            critical: true));
        if (includeServerAuth)
        {
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
                new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") },
                critical: false));
        }

        var sanBuilder = new SubjectAlternativeNameBuilder();
        sanBuilder.AddIpAddress(san);
        request.CertificateExtensions.Add(sanBuilder.Build());
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, critical: false));

        var serial = RandomNumberGenerator.GetBytes(12);
        serial[0] &= 0x7F;
        if (serial.All(b => b == 0))
            serial[^1] = 1;

        var now = DateTimeOffset.UtcNow;
        using var certificate = request.Create(
            _certificate,
            notBefore ?? now.AddMinutes(-5),
            notAfter ?? now.AddDays(2),
            serial);

        return new TestServerCertificate(certificate.ExportCertificatePem(), key.ExportPkcs8PrivateKeyPem());
    }

    public void Dispose()
    {
        _certificate.Dispose();
        _key.Dispose();
    }
}

internal sealed record TestServerCertificate(string CertificatePem, string PrivateKeyPem)
{
    public X509Certificate2 CreatePublicCertificate() => X509Certificate2.CreateFromPem(CertificatePem);

    public X509Certificate2 CreateCertificateWithKey() => X509Certificate2.CreateFromPem(CertificatePem, PrivateKeyPem);
}
