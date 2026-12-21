using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using HomeCanvasPcStats.Core.Hosting;

namespace HomeCanvasPcStats.Hosting;

/// <summary>Caricamento e validazione del certificato server self-signed PEM con chiave privata.</summary>
public static class HostCertificate
{
    public const string ServerAuthOid = "1.3.6.1.5.5.7.3.1";

    public static X509Certificate2 Load(string dataDirectory, IPAddress listenAddress, DateTimeOffset? now = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentNullException.ThrowIfNull(listenAddress);

        var certPath = HostLayout.CertificatePath(dataDirectory);
        var keyPath = HostLayout.PrivateKeyPath(dataDirectory);
        if (!File.Exists(certPath) || !File.Exists(keyPath))
            throw new InvalidDataException("Certificato server o chiave privata mancanti nella cartella dati.");

        X509Certificate2 certificate;
        try
        {
            using var pem = X509Certificate2.CreateFromPemFile(certPath, keyPath);
            // Schannel non supporta chiavi ephemeral lato server: reimporta la chiave
            // nel key store macchina (contenitore temporaneo, rimosso alla dispose).
            var pkcs12 = pem.Export(X509ContentType.Pkcs12);
            certificate = X509CertificateLoader.LoadPkcs12(pkcs12, password: null, X509KeyStorageFlags.MachineKeySet);
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new InvalidDataException("Certificato server o chiave privata non validi.", ex);
        }

        try
        {
            Validate(certificate, listenAddress, now ?? DateTimeOffset.UtcNow);
            return certificate;
        }
        catch (Exception)
        {
            certificate.Dispose();
            throw;
        }
    }

    public static void Validate(X509Certificate2 certificate, IPAddress listenAddress, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(listenAddress);

        if (!certificate.HasPrivateKey)
            throw new InvalidDataException("Il certificato server non contiene la chiave privata.");

        var notBefore = new DateTimeOffset(certificate.NotBefore.ToUniversalTime());
        var notAfter = new DateTimeOffset(certificate.NotAfter.ToUniversalTime());
        if (now < notBefore || now > notAfter)
            throw new InvalidDataException("Il certificato server non e' valido nell'istante corrente.");

        var basicConstraints = certificate.Extensions.OfType<X509BasicConstraintsExtension>().FirstOrDefault();
        if (basicConstraints is null)
            throw new InvalidDataException("Il certificato server non dichiara basicConstraints CA:FALSE.");
        if (basicConstraints.CertificateAuthority)
            throw new InvalidDataException("Il certificato server non puo' essere un certificato CA.");

        var enhancedKeyUsage = certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().FirstOrDefault();
        if (enhancedKeyUsage is null || !HasServerAuth(enhancedKeyUsage))
            throw new InvalidDataException("Il certificato server non dichiara l'uso serverAuth.");

        var subjectAlternativeName = certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>().FirstOrDefault();
        if (subjectAlternativeName is null || !subjectAlternativeName.EnumerateIPAddresses().Any(ip => ip.Equals(listenAddress)))
            throw new InvalidDataException("Il certificato server non contiene il SAN con l'indirizzo IPv4 di ascolto.");

        var keyUsage = certificate.Extensions.OfType<X509KeyUsageExtension>().FirstOrDefault();
        if (keyUsage is null)
            throw new InvalidDataException("Il certificato server non dichiara keyUsage.");
        if (!keyUsage.KeyUsages.HasFlag(X509KeyUsageFlags.DigitalSignature))
            throw new InvalidDataException("Il certificato server non dichiara keyUsage digitalSignature.");

        using var rsa = certificate.GetRSAPublicKey();
        if (rsa is not null)
        {
            if (!keyUsage.KeyUsages.HasFlag(X509KeyUsageFlags.KeyEncipherment))
                throw new InvalidDataException("Il certificato server non dichiara keyUsage keyEncipherment.");
            if (rsa.KeySize < 2048)
                throw new InvalidDataException("La chiave RSA del certificato server deve essere di almeno 2048 bit.");
            return;
        }

        using var ecdsa = certificate.GetECDsaPublicKey();
        if (ecdsa is not null)
        {
            if (ecdsa.KeySize < 256)
                throw new InvalidDataException("La chiave ECDSA del certificato server deve essere di almeno 256 bit.");
            return;
        }

        throw new InvalidDataException("Algoritmo della chiave del certificato server non supportato.");
    }

    private static bool HasServerAuth(X509EnhancedKeyUsageExtension extension)
    {
        foreach (var oid in extension.EnhancedKeyUsages)
        {
            if (oid is not null && string.Equals(oid.Value, ServerAuthOid, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
