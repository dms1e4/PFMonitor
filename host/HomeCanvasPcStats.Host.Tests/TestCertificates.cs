using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace HomeCanvasPcStats.Host.Tests;

internal static class TestServerCertificates
{
    public static TestServerCertificate CreateSelfSigned(
        IPAddress san,
        DateTimeOffset? notBefore = null,
        DateTimeOffset? notAfter = null,
        bool includeServerAuth = true,
        bool isCertificateAuthority = false,
        int rsaKeySize = 2048,
        bool includeBasicConstraints = true,
        bool includeKeyUsage = true,
        bool includeKeyEncipherment = true)
    {
        using var key = RSA.Create(rsaKeySize);
        var request = new CertificateRequest(
            "CN=PFMonitor Test Server",
            key,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        if (includeBasicConstraints)
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(isCertificateAuthority, false, 0, true));
        if (includeKeyUsage)
        {
            var flags = X509KeyUsageFlags.DigitalSignature;
            if (includeKeyEncipherment)
                flags |= X509KeyUsageFlags.KeyEncipherment;
            request.CertificateExtensions.Add(new X509KeyUsageExtension(flags, critical: true));
        }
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

        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(
            notBefore ?? now.AddMinutes(-5),
            notAfter ?? now.AddDays(2));

        return new TestServerCertificate(certificate.ExportCertificatePem(), key.ExportPkcs8PrivateKeyPem());
    }
}

internal sealed record TestServerCertificate(string CertificatePem, string PrivateKeyPem)
{
    public X509Certificate2 CreatePublicCertificate() => X509Certificate2.CreateFromPem(CertificatePem);

    public X509Certificate2 CreateCertificateWithKey() => X509Certificate2.CreateFromPem(CertificatePem, PrivateKeyPem);
}
