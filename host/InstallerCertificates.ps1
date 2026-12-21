# Gestione idempotente del certificato server self-signed e dell'impronta SHA-256 (issue #58).
# Funzioni PowerShell 5.1 compatibili; il supporto crittografico PEM/ASN.1 e' in C#.
# Solo ASCII per compatibilita' con Windows PowerShell 5.1.

$script:LegacyCaCertificateFileName = 'ca.crt'
$script:LegacyCaPrivateKeyFileName = 'ca.key'
$script:InstallMetadataFileName = 'install.json'
$script:DefaultServerValidityDays = 397

$script:InstallerCertificateHelperSource = @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace HomeCanvasPcStats.Installer
{
    public static class CertificateHelper
    {
        public static string ExportCertificatePem(byte[] der)
        {
            if (der == null || der.Length == 0) throw new ArgumentException("Certificato vuoto.");
            return ToPem("CERTIFICATE", der);
        }

        public static string ExportRsaPrivateKeyPem(RSAParameters parameters, bool pkcs8)
        {
            byte[] pkcs1 = EncodeRsaPrivateKey(parameters);
            byte[] der = pkcs8 ? EncodePkcs8(pkcs1) : pkcs1;
            return ToPem(pkcs8 ? "PRIVATE KEY" : "RSA PRIVATE KEY", der);
        }

        public static X509Certificate2 LoadCertificateFromPem(string pem)
        {
            if (pem == null) throw new ArgumentNullException("pem");
            byte[] der = ExtractPemBlock(pem, "CERTIFICATE");
            return new X509Certificate2(der);
        }

        public static RSAParameters ParseRsaPrivateKeyPem(string pem)
        {
            if (pem == null) throw new ArgumentNullException("pem");
            string label;
            byte[] der = ExtractPrivateKeyBlock(pem, out label);
            if (label == "RSA PRIVATE KEY") return DecodeRsaPrivateKey(der);
            if (label == "PRIVATE KEY")
            {
                int offset = 0;
                byte tag;
                byte[] sequence = ReadTlv(der, ref offset, out tag);
                if (tag != 0x30) throw new CryptographicException("PKCS8 non valido.");
                int inner = 0;
                byte[] version = ReadTlv(sequence, ref inner, out tag);
                if (tag != 0x02) throw new CryptographicException("PKCS8 version non valida.");
                byte[] algorithm = ReadTlv(sequence, ref inner, out tag);
                if (tag != 0x30) throw new CryptographicException("PKCS8 algoritmo non valido.");
                CheckRsaAlgorithm(algorithm);
                byte[] octets = ReadTlv(sequence, ref inner, out tag);
                if (tag != 0x04) throw new CryptographicException("PKCS8 chiave non valida.");
                return DecodeRsaPrivateKey(octets);
            }
            throw new CryptographicException("Formato chiave privata non supportato.");
        }

        public static DateTimeOffset GetCertificateNotBefore(string certPem)
        {
            using (X509Certificate2 cert = LoadCertificateFromPem(certPem))
                return new DateTimeOffset(cert.NotBefore.ToUniversalTime());
        }

        public static DateTimeOffset GetCertificateNotAfter(string certPem)
        {
            using (X509Certificate2 cert = LoadCertificateFromPem(certPem))
                return new DateTimeOffset(cert.NotAfter.ToUniversalTime());
        }

        public static string GetCertificateSha256(string certPem)
        {
            using (X509Certificate2 cert = LoadCertificateFromPem(certPem))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(cert.RawData);
                StringBuilder builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) builder.Append(hash[i].ToString("x2"));
                return builder.ToString();
            }
        }

        public static string ValidateServerCertificate(string certPem, string keyPem, string ipv4, DateTimeOffset now)
        {
            X509Certificate2 cert = null;
            try
            {
                if (string.IsNullOrWhiteSpace(ipv4)) return "Indirizzo IP di ascolto mancante.";
                IPAddress expectedIp;
                if (!IPAddress.TryParse(ipv4, out expectedIp) || expectedIp.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                    return "Indirizzo IP di ascolto non valido.";
                cert = LoadCertificateFromPem(certPem);
                string validity = CheckValidity(cert, now);
                if (validity != null) return validity;

                bool isCa;
                if (!TryGetBasicConstraints(cert, out isCa))
                    return "Il certificato server non dichiara basicConstraints CA:FALSE.";
                if (isCa)
                    return "Il certificato server non puo' essere una CA.";
                if (!HasExtendedKeyUsage(cert, "1.3.6.1.5.5.7.3.1"))
                    return "Il certificato server non dichiara l'uso serverAuth.";
                if (!SubjectAlternativeNameContainsIp(cert, expectedIp))
                    return "Il certificato server non contiene il SAN con l'indirizzo IPv4 di ascolto.";

                bool isRsa = false;
                using (RSA publicRsa = RSACertificateExtensions.GetRSAPublicKey(cert))
                {
                    if (publicRsa != null)
                    {
                        isRsa = true;
                        if (publicRsa.KeySize < 2048)
                            return "La chiave RSA del certificato server deve essere di almeno 2048 bit.";
                    }
                }
                if (!isRsa)
                {
                    using (ECDsa ecdsa = ECDsaCertificateExtensions.GetECDsaPublicKey(cert))
                    {
                        if (ecdsa == null) return "Algoritmo della chiave del certificato server non supportato.";
                        if (ecdsa.KeySize < 256) return "La chiave ECDSA del certificato server deve essere di almeno 256 bit.";
                    }
                }

                byte keyUsageBits;
                if (!TryGetKeyUsageBits(cert, out keyUsageBits))
                    return "Il certificato server non dichiara keyUsage.";
                if ((keyUsageBits & 0x80) == 0)
                    return "Il certificato server non dichiara keyUsage digitalSignature.";
                if (isRsa && (keyUsageBits & 0x20) == 0)
                    return "La chiave RSA del certificato server non dichiara keyUsage keyEncipherment.";

                if (!string.IsNullOrWhiteSpace(keyPem))
                {
                    if (!isRsa)
                    {
                        if (keyPem.IndexOf("PRIVATE KEY", StringComparison.Ordinal) < 0)
                            return "Chiave privata del certificato server non valida.";
                    }
                    else
                    {
                        try
                        {
                            RSAParameters privateParams = ParseRsaPrivateKeyPem(keyPem);
                            if (!PrivateKeyMatchesCertificate(cert, privateParams))
                                return "La chiave privata non corrisponde al certificato server.";
                        }
                        catch (Exception ex)
                        {
                            return "Chiave privata del certificato server non valida: " + ex.Message;
                        }
                    }
                }

                return null;
            }
            catch (Exception ex)
            {
                return "Certificato server non valido: " + ex.Message;
            }
            finally
            {
                if (cert != null) cert.Dispose();
            }
        }

        public static string ValidateSelfSignedServerCertificate(string certPem, string keyPem, string ipv4, DateTimeOffset now)
        {
            string validation = ValidateServerCertificate(certPem, keyPem, ipv4, now);
            if (validation != null) return validation;
            X509Certificate2 cert = null;
            try
            {
                cert = LoadCertificateFromPem(certPem);
                if (!string.Equals(cert.Subject, cert.Issuer, StringComparison.Ordinal))
                    return "Il certificato server non e' self-signed (subject e issuer diversi).";
                using (RSA rsa = RSACertificateExtensions.GetRSAPublicKey(cert))
                {
                    if (rsa == null) return "Il certificato server self-signed deve usare una chiave RSA.";
                    string signatureError = VerifyCertificateSignature(cert, rsa);
                    if (signatureError != null) return "Firma self-signed non valida: " + signatureError;
                }
                return null;
            }
            catch (Exception ex)
            {
                return "Certificato server self-signed non valido: " + ex.Message;
            }
            finally
            {
                if (cert != null) cert.Dispose();
            }
        }

        private static string CheckValidity(X509Certificate2 cert, DateTimeOffset now)
        {
            DateTime utcNow = now.UtcDateTime;
            DateTime notBefore = cert.NotBefore.ToUniversalTime();
            DateTime notAfter = cert.NotAfter.ToUniversalTime();
            if (utcNow < notBefore) return "Il certificato non e' ancora valido.";
            if (utcNow > notAfter) return "Il certificato e' scaduto.";
            return null;
        }

        private static bool PrivateKeyMatchesCertificate(X509Certificate2 cert, RSAParameters privateParams)
        {
            using (RSA publicRsa = RSACertificateExtensions.GetRSAPublicKey(cert))
            {
                if (publicRsa == null) return false;
                RSAParameters publicParams = publicRsa.ExportParameters(false);
                return BytesEqual(publicParams.Modulus, privateParams.Modulus) &&
                       BytesEqual(publicParams.Exponent, privateParams.Exponent);
            }
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (left == null || right == null) return false;
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i]) return false;
            }
            return true;
        }

        private static bool TryFindExtension(X509Certificate2 cert, string oid, out byte[] rawData)
        {
            rawData = null;
            foreach (X509Extension extension in cert.Extensions)
            {
                if (extension.Oid != null && extension.Oid.Value == oid)
                {
                    rawData = extension.RawData;
                    return true;
                }
            }
            return false;
        }

        private static bool TryGetBasicConstraints(X509Certificate2 cert, out bool isCa)
        {
            isCa = false;
            byte[] raw;
            if (!TryFindExtension(cert, "2.5.29.19", out raw)) return false;
            try
            {
                int offset = 0;
                byte tag;
                byte[] sequence = ReadTlv(raw, ref offset, out tag);
                if (tag != 0x30) return false;
                int inner = 0;
                if (inner >= sequence.Length) return true;
                byte[] booleanValue = ReadTlv(sequence, ref inner, out tag);
                if (tag != 0x01 || booleanValue.Length != 1) return true;
                isCa = booleanValue[0] != 0;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool TryGetKeyUsageBits(X509Certificate2 cert, out byte bitsValue)
        {
            bitsValue = 0;
            byte[] raw;
            if (!TryFindExtension(cert, "2.5.29.15", out raw)) return false;
            try
            {
                int offset = 0;
                byte tag;
                byte[] bits = ReadTlv(raw, ref offset, out tag);
                if (tag != 0x03 || bits.Length < 2) return false;
                bitsValue = bits[1];
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool HasExtendedKeyUsage(X509Certificate2 cert, string oid)
        {
            byte[] raw;
            if (!TryFindExtension(cert, "2.5.29.37", out raw)) return false;
            try
            {
                int offset = 0;
                byte tag;
                byte[] sequence = ReadTlv(raw, ref offset, out tag);
                if (tag != 0x30) return false;
                int inner = 0;
                while (inner < sequence.Length)
                {
                    byte[] value = ReadTlv(sequence, ref inner, out tag);
                    if (tag == 0x06 && DecodeOid(value) == oid) return true;
                }
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool SubjectAlternativeNameContainsIp(X509Certificate2 cert, IPAddress expected)
        {
            byte[] raw;
            if (!TryFindExtension(cert, "2.5.29.17", out raw)) return false;
            try
            {
                int offset = 0;
                byte tag;
                byte[] sequence = ReadTlv(raw, ref offset, out tag);
                if (tag != 0x30) return false;
                int inner = 0;
                while (inner < sequence.Length)
                {
                    byte[] value = ReadTlv(sequence, ref inner, out tag);
                    if (tag == 0x87 && value.Length == 4)
                    {
                        IPAddress candidate = new IPAddress(value);
                        if (candidate.Equals(expected)) return true;
                    }
                }
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string VerifyCertificateSignature(X509Certificate2 cert, RSA issuerKey)
        {
            try
            {
                int outerOffset = 0;
                byte outerTag;
                byte[] outer = ReadTlv(cert.RawData, ref outerOffset, out outerTag);
                if (outerTag != 0x30) return "Certificato DER non valido.";
                int offset = 0;
                byte tag;
                byte[] tbsRaw = ReadTlvRaw(outer, ref offset, out tag);
                if (tag != 0x30) return "TBSCertificate non valido.";
                byte[] algorithm = ReadTlv(outer, ref offset, out tag);
                if (tag != 0x30) return "Algoritmo di firma non valido.";
                byte[] signatureBits = ReadTlv(outer, ref offset, out tag);
                if (tag != 0x03 || signatureBits.Length < 2) return "Firma non valida.";

                int algOffset = 0;
                byte[] algorithmOid = ReadTlv(algorithm, ref algOffset, out tag);
                if (tag != 0x06) return "OID algoritmo di firma assente.";
                string oid = DecodeOid(algorithmOid);
                HashAlgorithmName hashName;
                if (oid == "1.2.840.113549.1.1.11") hashName = HashAlgorithmName.SHA256;
                else if (oid == "1.2.840.113549.1.1.12") hashName = HashAlgorithmName.SHA384;
                else if (oid == "1.2.840.113549.1.1.13") hashName = HashAlgorithmName.SHA512;
                else return "Algoritmo di firma non supportato (" + oid + ").";

                byte[] signature = new byte[signatureBits.Length - 1];
                Buffer.BlockCopy(signatureBits, 1, signature, 0, signature.Length);
                if (!issuerKey.VerifyData(tbsRaw, signature, hashName, RSASignaturePadding.Pkcs1))
                    return "Firma RSA non valida.";
                return null;
            }
            catch (Exception ex)
            {
                return "Firma non verificabile: " + ex.Message;
            }
        }

        private static void CheckRsaAlgorithm(byte[] algorithmSequence)
        {
            int offset = 0;
            byte tag;
            byte[] oidBytes = ReadTlv(algorithmSequence, ref offset, out tag);
            if (tag != 0x06 || DecodeOid(oidBytes) != "1.2.840.113549.1.1.1")
                throw new CryptographicException("Algoritmo della chiave non RSA.");
        }

        private static RSAParameters DecodeRsaPrivateKey(byte[] der)
        {
            int offset = 0;
            byte tag;
            byte[] sequence = ReadTlv(der, ref offset, out tag);
            if (tag != 0x30) throw new CryptographicException("RSAPrivateKey non valido.");
            int inner = 0;
            byte[] version = ReadTlv(sequence, ref inner, out tag);
            if (tag != 0x02) throw new CryptographicException("Versione RSAPrivateKey non valida.");

            RSAParameters parameters = new RSAParameters();
            parameters.Modulus = ReadDerInteger(sequence, ref inner);
            parameters.Exponent = ReadDerInteger(sequence, ref inner);
            int modulusLength = parameters.Modulus.Length;
            if (modulusLength < 128 || (modulusLength % 2) != 0)
                throw new CryptographicException("Lunghezza modulo RSA non valida.");
            int halfLength = modulusLength / 2;
            parameters.D = PadLeft(ReadDerInteger(sequence, ref inner), modulusLength);
            parameters.P = PadLeft(ReadDerInteger(sequence, ref inner), halfLength);
            parameters.Q = PadLeft(ReadDerInteger(sequence, ref inner), halfLength);
            parameters.DP = PadLeft(ReadDerInteger(sequence, ref inner), halfLength);
            parameters.DQ = PadLeft(ReadDerInteger(sequence, ref inner), halfLength);
            parameters.InverseQ = PadLeft(ReadDerInteger(sequence, ref inner), halfLength);
            return parameters;
        }

        private static byte[] PadLeft(byte[] value, int length)
        {
            if (value.Length > length)
                throw new CryptographicException("Componente RSA piu' lunga del previsto.");
            if (value.Length == length) return value;
            byte[] padded = new byte[length];
            Buffer.BlockCopy(value, 0, padded, length - value.Length, value.Length);
            return padded;
        }

        private static byte[] ReadDerInteger(byte[] data, ref int offset)
        {
            byte tag;
            byte[] value = ReadTlv(data, ref offset, out tag);
            if (tag != 0x02) throw new CryptographicException("INTEGER DER atteso.");
            if (value.Length == 0) throw new CryptographicException("INTEGER DER vuoto.");
            if ((value[0] & 0x80) != 0) throw new CryptographicException("INTEGER DER negativo.");
            int start = 0;
            while (start < value.Length - 1 && value[start] == 0) start++;
            byte[] trimmed = new byte[value.Length - start];
            Buffer.BlockCopy(value, start, trimmed, 0, trimmed.Length);
            return trimmed;
        }

        private static byte[] ReadTlv(byte[] data, ref int offset, out byte tag)
        {
            byte[] value;
            ReadTlvRaw(data, ref offset, out tag, out value);
            return value;
        }

        private static byte[] ReadTlvRaw(byte[] data, ref int offset, out byte tag)
        {
            byte[] value;
            return ReadTlvRaw(data, ref offset, out tag, out value);
        }

        private static byte[] ReadTlvRaw(byte[] data, ref int offset, out byte tag, out byte[] value)
        {
            int start = offset;
            if (offset >= data.Length) throw new CryptographicException("DER troncato.");
            tag = data[offset++];
            if (offset >= data.Length) throw new CryptographicException("DER troncato.");
            int lengthByte = data[offset++];
            int length;
            if ((lengthByte & 0x80) == 0)
            {
                length = lengthByte;
            }
            else
            {
                int count = lengthByte & 0x7F;
                if (count == 0 || count > 4) throw new CryptographicException("Lunghezza DER non supportata.");
                length = 0;
                for (int i = 0; i < count; i++)
                {
                    if (offset >= data.Length) throw new CryptographicException("DER troncato.");
                    length = (length << 8) | data[offset++];
                }
            }
            if (length < 0 || length > data.Length - offset) throw new CryptographicException("Lunghezza DER non valida.");
            value = new byte[length];
            Buffer.BlockCopy(data, offset, value, 0, length);
            offset += length;
            int total = offset - start;
            byte[] raw = new byte[total];
            Buffer.BlockCopy(data, start, raw, 0, total);
            return raw;
        }

        private static byte[] EncodeRsaPrivateKey(RSAParameters parameters)
        {
            if (parameters.D == null || parameters.Modulus == null || parameters.Exponent == null)
                throw new ArgumentException("Parametri RSA privati incompleti.");
            MemoryStream body = new MemoryStream();
            WriteTlv(body, 0x02, EncodeInteger(new byte[] { 0 }));
            WriteTlv(body, 0x02, EncodeInteger(parameters.Modulus));
            WriteTlv(body, 0x02, EncodeInteger(parameters.Exponent));
            WriteTlv(body, 0x02, EncodeInteger(parameters.D));
            WriteTlv(body, 0x02, EncodeInteger(parameters.P));
            WriteTlv(body, 0x02, EncodeInteger(parameters.Q));
            WriteTlv(body, 0x02, EncodeInteger(parameters.DP));
            WriteTlv(body, 0x02, EncodeInteger(parameters.DQ));
            WriteTlv(body, 0x02, EncodeInteger(parameters.InverseQ));
            return WrapTlv(0x30, body.ToArray());
        }

        private static byte[] EncodePkcs8(byte[] pkcs1)
        {
            byte[] rsaOid = new byte[] { 0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x01 };
            byte[] nullValue = new byte[] { 0x05, 0x00 };
            MemoryStream algorithmBody = new MemoryStream();
            algorithmBody.Write(rsaOid, 0, rsaOid.Length);
            algorithmBody.Write(nullValue, 0, nullValue.Length);
            byte[] algorithm = WrapTlv(0x30, algorithmBody.ToArray());

            MemoryStream body = new MemoryStream();
            WriteTlv(body, 0x02, EncodeInteger(new byte[] { 0 }));
            body.Write(algorithm, 0, algorithm.Length);
            WriteTlv(body, 0x04, pkcs1);
            return WrapTlv(0x30, body.ToArray());
        }

        private static byte[] EncodeInteger(byte[] value)
        {
            int start = 0;
            while (start < value.Length - 1 && value[start] == 0) start++;
            int length = value.Length - start;
            bool needsZero = length > 0 && (value[start] & 0x80) != 0;
            byte[] result = new byte[length + (needsZero ? 1 : 0)];
            if (needsZero) result[0] = 0;
            Buffer.BlockCopy(value, start, result, needsZero ? 1 : 0, length);
            if (result.Length == 0) return new byte[] { 0 };
            return result;
        }

        private static void WriteTlv(Stream stream, byte tag, byte[] content)
        {
            byte[] encoded = WrapTlv(tag, content);
            stream.Write(encoded, 0, encoded.Length);
        }

        private static byte[] WrapTlv(byte tag, byte[] content)
        {
            byte[] length = EncodeLength(content.Length);
            byte[] result = new byte[1 + length.Length + content.Length];
            result[0] = tag;
            Buffer.BlockCopy(length, 0, result, 1, length.Length);
            Buffer.BlockCopy(content, 0, result, 1 + length.Length, content.Length);
            return result;
        }

        private static byte[] EncodeLength(int length)
        {
            if (length < 0x80)
            {
                return new byte[] { (byte)length };
            }
            if (length <= 0xFF)
            {
                return new byte[] { 0x81, (byte)length };
            }
            if (length <= 0xFFFF)
            {
                return new byte[] { 0x82, (byte)(length >> 8), (byte)length };
            }
            return new byte[] { 0x83, (byte)(length >> 16), (byte)(length >> 8), (byte)length };
        }

        private static string ToPem(string label, byte[] der)
        {
            string base64 = Convert.ToBase64String(der);
            StringBuilder builder = new StringBuilder();
            builder.Append("-----BEGIN ").Append(label).Append("-----\n");
            for (int i = 0; i < base64.Length; i += 64)
            {
                int count = Math.Min(64, base64.Length - i);
                builder.Append(base64, i, count).Append('\n');
            }
            builder.Append("-----END ").Append(label).Append("-----\n");
            return builder.ToString();
        }

        private static byte[] ExtractPemBlock(string pem, string wantedLabel)
        {
            string normalized = pem.Replace("\r\n", "\n").Replace('\r', '\n');
            int search = 0;
            while (true)
            {
                int begin = normalized.IndexOf("-----BEGIN ", search, StringComparison.Ordinal);
                if (begin < 0) break;
                int labelStart = begin + 11;
                int labelEnd = normalized.IndexOf("-----", labelStart, StringComparison.Ordinal);
                if (labelEnd < 0) break;
                string label = normalized.Substring(labelStart, labelEnd - labelStart);
                string endMarker = "-----END " + label + "-----";
                int end = normalized.IndexOf(endMarker, labelEnd + 5, StringComparison.Ordinal);
                if (end < 0) throw new CryptographicException("Blocco PEM non terminato.");
                if (label == wantedLabel)
                {
                    int bodyStart = normalized.IndexOf('\n', labelEnd + 5);
                    if (bodyStart < 0 || bodyStart > end) bodyStart = labelEnd + 5;
                    string body = normalized.Substring(bodyStart, end - bodyStart).Replace("\n", "").Replace(" ", "").Replace("\t", "");
                    return Convert.FromBase64String(body);
                }
                search = end + endMarker.Length;
            }
            throw new CryptographicException("Blocco PEM " + wantedLabel + " assente.");
        }

        private static byte[] ExtractPrivateKeyBlock(string pem, out string label)
        {
            string normalized = pem.Replace("\r\n", "\n").Replace('\r', '\n');
            int search = 0;
            bool sawEncrypted = false;
            while (true)
            {
                int begin = normalized.IndexOf("-----BEGIN ", search, StringComparison.Ordinal);
                if (begin < 0) break;
                int labelStart = begin + 11;
                int labelEnd = normalized.IndexOf("-----", labelStart, StringComparison.Ordinal);
                if (labelEnd < 0) break;
                string blockLabel = normalized.Substring(labelStart, labelEnd - labelStart);
                string endMarker = "-----END " + blockLabel + "-----";
                int end = normalized.IndexOf(endMarker, labelEnd + 5, StringComparison.Ordinal);
                if (end < 0) throw new CryptographicException("Blocco PEM non terminato.");
                if (blockLabel == "ENCRYPTED PRIVATE KEY") sawEncrypted = true;
                if (blockLabel == "RSA PRIVATE KEY" || blockLabel == "PRIVATE KEY")
                {
                    int bodyStart = normalized.IndexOf('\n', labelEnd + 5);
                    if (bodyStart < 0 || bodyStart > end) bodyStart = labelEnd + 5;
                    string body = normalized.Substring(bodyStart, end - bodyStart).Replace("\n", "").Replace(" ", "").Replace("\t", "");
                    label = blockLabel;
                    return Convert.FromBase64String(body);
                }
                search = end + endMarker.Length;
            }
            if (sawEncrypted) throw new CryptographicException("Chiavi private cifrate non supportate.");
            throw new CryptographicException("Blocco di chiave privata PEM assente.");
        }

        private static string DecodeOid(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return String.Empty;
            List<string> parts = new List<string>();
            int first = bytes[0];
            parts.Add((first / 40).ToString());
            parts.Add((first % 40).ToString());
            long value = 0;
            for (int i = 1; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                value = (value * 128) + (long)(b & 0x7F);
                if ((b & 0x80) == 0)
                {
                    parts.Add(value.ToString());
                    value = 0;
                }
            }
            return String.Join(".", parts.ToArray());
        }
    }
}
'@

function Initialize-InstallerCertificateHelper {
    $type = [System.Management.Automation.PSTypeName]'HomeCanvasPcStats.Installer.CertificateHelper'
    if ($null -eq $type.Type) {
        Add-Type -TypeDefinition $script:InstallerCertificateHelperSource -Language CSharp -ErrorAction Stop
    }
}

function Format-UtcTimestamp {
    param([DateTimeOffset]$Value)
    return $Value.ToUniversalTime().ToString('yyyy-MM-dd HH:mm', [Globalization.CultureInfo]::InvariantCulture) + ' UTC'
}

function New-ServerCertificate {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)][string]$ListenAddress,
        [ValidateRange(1, 3650)][int]$ValidityDays = $script:DefaultServerValidityDays,
        [DateTimeOffset]$Now = ([DateTimeOffset]::UtcNow)
    )

    Initialize-InstallerCertificateHelper
    if (-not (Test-PrivateIPv4 $ListenAddress)) {
        throw 'ListenAddress deve essere un indirizzo IPv4 privato.'
    }
    $listenIp = $ListenAddress.Trim()
    $utcNow = $Now.ToUniversalTime()
    $notBefore = $utcNow.AddMinutes(-5)
    $notAfter = $utcNow.AddDays($ValidityDays)
    $serverRsa = $null
    $cert = $null
    try {
        $serverRsa = [Security.Cryptography.RSA]::Create(2048)
        $request = New-Object Security.Cryptography.X509Certificates.CertificateRequest(
            ("CN=PFMonitor Host {0}" -f $listenIp),
            $serverRsa,
            [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $request.CertificateExtensions.Add((New-Object Security.Cryptography.X509Certificates.X509BasicConstraintsExtension($false, $false, 0, $true)))
        $request.CertificateExtensions.Add((New-Object Security.Cryptography.X509Certificates.X509KeyUsageExtension(
            ([Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature -bor [Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyEncipherment),
            $true)))
        $eku = New-Object Security.Cryptography.OidCollection
        [void]$eku.Add((New-Object Security.Cryptography.Oid('1.3.6.1.5.5.7.3.1')))
        $request.CertificateExtensions.Add((New-Object Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension($eku, $false)))
        $san = New-Object Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder
        $san.AddIpAddress([Net.IPAddress]::Parse($listenIp))
        $request.CertificateExtensions.Add($san.Build())
        $request.CertificateExtensions.Add((New-Object Security.Cryptography.X509Certificates.X509SubjectKeyIdentifierExtension($request.PublicKey, $false)))

        $cert = $request.CreateSelfSigned($notBefore, $notAfter)
        $certificatePem = [HomeCanvasPcStats.Installer.CertificateHelper]::ExportCertificatePem($cert.RawData)
        $privateKeyPem = [HomeCanvasPcStats.Installer.CertificateHelper]::ExportRsaPrivateKeyPem($serverRsa.ExportParameters($true), $true)
    }
    finally {
        if ($null -ne $cert) { $cert.Dispose() }
        if ($null -ne $serverRsa) { $serverRsa.Dispose() }
    }

    $validationError = [HomeCanvasPcStats.Installer.CertificateHelper]::ValidateSelfSignedServerCertificate(
        $certificatePem, $privateKeyPem, $listenIp, $utcNow)
    if (-not [string]::IsNullOrEmpty($validationError)) {
        throw "Generazione certificato server self-signed non valida: $validationError"
    }

    $actualNotAfter = [HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateNotAfter($certificatePem)
    return [pscustomobject]@{
        CertificatePem = $certificatePem
        PrivateKeyPem = $privateKeyPem
        NotBefore = $notBefore
        NotAfter = $actualNotAfter
        Sha256 = [HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateSha256($certificatePem)
    }
}

function Get-OptionalTextFile {
    param([Parameter(Mandatory = $true)][string]$Path)
    if (-not [IO.File]::Exists($Path)) { return $null }
    try { return [IO.File]::ReadAllText($Path) } catch { return $null }
}

function Remove-ObsoleteCaFiles {
    [CmdletBinding()]
    param([Parameter(Mandatory = $true)][string]$DataDirectory)

    $removed = New-Object System.Collections.Generic.List[string]
    if (-not [IO.Directory]::Exists($DataDirectory)) { return @() }
    foreach ($name in @($script:LegacyCaCertificateFileName, $script:LegacyCaPrivateKeyFileName)) {
        $path = Join-Path $DataDirectory $name
        if ([IO.File]::Exists($path)) {
            [IO.File]::Delete($path)
            $removed.Add($name)
        }
    }
    return $removed.ToArray()
}

function Resolve-CertificatePlan {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)][string]$DataDirectory,
        [Parameter(Mandatory = $true)][string]$ListenAddress,
        [switch]$RenewCertificate,
        [DateTimeOffset]$Now = ([DateTimeOffset]::UtcNow),
        [ValidateRange(1, 3650)][int]$ServerValidityDays = $script:DefaultServerValidityDays
    )

    Initialize-InstallerCertificateHelper
    if (-not (Test-PrivateIPv4 $ListenAddress)) {
        throw 'ListenAddress deve essere un indirizzo IPv4 privato.'
    }
    $listenIp = $ListenAddress.Trim()
    $utcNow = $Now.ToUniversalTime()

    $serverCertPath = Join-Path $DataDirectory 'server.crt'
    $serverKeyPath = Join-Path $DataDirectory 'server.key'
    $serverCertPem = Get-OptionalTextFile -Path $serverCertPath
    $serverKeyPem = Get-OptionalTextFile -Path $serverKeyPath
    $serverExisted = ($null -ne $serverCertPem) -or ($null -ne $serverKeyPem)

    $serverValidationError = $null
    $serverNotAfter = $null
    $serverUsable = $false
    if ($null -ne $serverCertPem -and $null -ne $serverKeyPem) {
        $serverValidationError = [HomeCanvasPcStats.Installer.CertificateHelper]::ValidateServerCertificate(
            $serverCertPem, $serverKeyPem, $listenIp, $utcNow)
        if ([string]::IsNullOrEmpty($serverValidationError)) {
            $serverNotAfter = [HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateNotAfter($serverCertPem)
            $serverUsable = $true
        }
    }

    $renewRequested = [bool]$RenewCertificate
    $renewNeeded = $renewRequested -or (-not $serverUsable)
    if ($renewNeeded) {
        $reason = if ($renewRequested) {
            'rinnovo certificato server richiesto (-RenewCertificate)'
        }
        elseif ($null -eq $serverCertPem -or $null -eq $serverKeyPem) {
            'certificato server o chiave privata assenti'
        }
        elseif (-not [string]::IsNullOrEmpty($serverValidationError)) {
            "certificato server non valido: $serverValidationError"
        }
        else {
            'certificato server da rigenerare'
        }

        $server = New-ServerCertificate -ListenAddress $listenIp -ValidityDays $ServerValidityDays -Now $utcNow
        $action = if ($serverExisted) { 'renewed-server' } else { 'created' }
        return [pscustomobject]@{
            Action = $action
            Reason = $reason
            WriteServerCertificate = $true
            WriteServerPrivateKey = $true
            ServerCertificatePem = $server.CertificatePem
            ServerPrivateKeyPem = $server.PrivateKeyPem
            ServerNotAfter = $server.NotAfter
            ServerSha256 = $server.Sha256
        }
    }

    return [pscustomobject]@{
        Action = 'kept'
        Reason = 'certificato server esistente valido'
        WriteServerCertificate = $false
        WriteServerPrivateKey = $false
        ServerCertificatePem = $serverCertPem
        ServerPrivateKeyPem = $null
        ServerNotAfter = $serverNotAfter
        ServerSha256 = [HomeCanvasPcStats.Installer.CertificateHelper]::GetCertificateSha256($serverCertPem)
    }
}

function New-InstallMetadataJson {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)][string]$ListenAddress,
        [Parameter(Mandatory = $true)][ValidateRange(1, 65535)][int]$Port,
        [Parameter(Mandatory = $true)][string]$PanelIp,
        [Parameter(Mandatory = $true)][string]$PanelUser,
        [switch]$ExternalCertificate,
        [AllowEmptyString()][string]$CertificateFingerprint = '',
        [AllowEmptyString()][string]$ServerExpiresUtc = '',
        $CertificatePlan = $null
    )

    $formatExpiry = {
        param($Value)
        if ($null -eq $Value) { return '' }
        return ([DateTimeOffset]$Value).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", [Globalization.CultureInfo]::InvariantCulture)
    }
    $fingerprint = $CertificateFingerprint.Trim().ToLowerInvariant()
    $serverExpires = $ServerExpiresUtc.Trim()
    if ($null -ne $CertificatePlan) {
        $fingerprint = ([string]$CertificatePlan.ServerSha256).Trim().ToLowerInvariant()
        $serverExpires = & $formatExpiry $CertificatePlan.ServerNotAfter
    }
    $metadata = [ordered]@{
        listenAddress = $ListenAddress
        port = $Port
        panelIp = $PanelIp
        panelUser = $PanelUser
        certificateFingerprint = $fingerprint
        serverExpiresUtc = $serverExpires
        externalCertificate = [bool]$ExternalCertificate
    }
    return ($metadata | ConvertTo-Json -Compress)
}

function Save-ManagedCertificatePlan {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]$Plan,
        [Parameter(Mandatory = $true)][string]$DataDirectory,
        [AllowNull()][string]$ServiceSid
    )

    $serverCertPath = Join-Path $DataDirectory 'server.crt'
    $serverKeyPath = Join-Path $DataDirectory 'server.key'

    $writeFile = {
        param([string]$Path, [string]$Content)
        if ([string]::IsNullOrWhiteSpace($ServiceSid)) {
            Write-Utf8FileAtomic -Path $Path -Content $Content
        }
        else {
            Write-RestrictedUtf8FileAtomic -Path $Path -Content $Content -ServiceSid $ServiceSid
        }
    }

    if ($Plan.WriteServerCertificate) {
        & $writeFile $serverCertPath ([string]$Plan.ServerCertificatePem)
    }
    elseif ([IO.File]::Exists($serverCertPath) -and -not [string]::IsNullOrWhiteSpace($ServiceSid)) {
        Set-RestrictedAcl -Path $serverCertPath -ServiceSid $ServiceSid
    }
    if ($Plan.WriteServerPrivateKey) {
        & $writeFile $serverKeyPath ([string]$Plan.ServerPrivateKeyPem)
    }
    elseif ([IO.File]::Exists($serverKeyPath) -and -not [string]::IsNullOrWhiteSpace($ServiceSid)) {
        Set-RestrictedAcl -Path $serverKeyPath -ServiceSid $ServiceSid
    }

    $removed = @(Remove-ObsoleteCaFiles -DataDirectory $DataDirectory)
    return $removed
}

function Get-InstallSummaryLines {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)][string]$ListenAddress,
        [Parameter(Mandatory = $true)][ValidateRange(1, 65535)][int]$Port,
        [Parameter(Mandatory = $true)][string]$PanelIp,
        [string]$PanelUser = 'pi',
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$CertificateFingerprint,
        [Parameter(Mandatory = $true)][string]$InstallScriptPath,
        [string]$ServerExpires = '',
        [switch]$ExternalCertificate,
        [switch]$TokenGenerated,
        [switch]$CertificateChanged
    )

    $scriptFull = [IO.Path]::GetFullPath($InstallScriptPath)
    $url = 'https://{0}:{1}/v1/stats' -f $ListenAddress, $Port
    $healthUrl = 'https://{0}:{1}/v1/health' -f $ListenAddress, $Port
    $renewCommand = 'powershell -NoProfile -ExecutionPolicy Bypass -File "{0}" -PanelIp {1} -ListenAddress {2} -Port {3} -PanelUser {4} -RenewCertificate' -f $scriptFull, $PanelIp, $ListenAddress, $Port, $PanelUser
    $verifyCommand = 'powershell -NoProfile -ExecutionPolicy Bypass -File "{0}" -Verify -PanelIp {1}' -f $scriptFull, $PanelIp
    $updateRuleCommand = 'powershell -NoProfile -ExecutionPolicy Bypass -File "{0}" -PanelIp <NUOVO_IP_PANNELLO> -ListenAddress {1} -Port {2}' -f $scriptFull, $ListenAddress, $Port
    $fingerprintText = if ([string]::IsNullOrWhiteSpace($CertificateFingerprint)) { 'n/d' } else { $CertificateFingerprint.Trim().ToLowerInvariant() }

    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('Riepilogo installazione HomeCanvasPcStats:')
    $lines.Add(("  URL widget (HTTPS): {0}" -f $url))
    $lines.Add(("  Verifica salute: {0}" -f $healthUrl))
    $lines.Add(("  Pannello autorizzato dal firewall: {0} (profilo Private, solo TCP/{1})" -f $PanelIp, $Port))
    $lines.Add(("  Certificate fingerprint (SHA-256): {0}" -f $fingerprintText))
    $lines.Add(("  Copiare l'impronta nell'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas (Address {0})." -f $url))
    $lines.Add(("  Scadenza certificato server: {0}" -f $(if ($ServerExpires) { $ServerExpires } else { 'n/d' })))
    if ($ExternalCertificate) {
        $lines.Add('  Certificato server: esterno fornito all''installer; nessuna CA locale generata o esportata.')
    }
    else {
        $lines.Add(('  Certificato server: self-signed per {0}; conservato fino a -RenewCertificate o cambio IP del PC.' -f $ListenAddress))
    }
    if ($CertificateChanged) {
        $lines.Add('  Certificato server nuovo o rigenerato: l''impronta SHA-256 e'' cambiata; aggiornare l''opzione Certificate fingerprint (SHA-256) nel tile e salvare.')
    }
    $lines.Add('  Se in passato era stata installata la CA pubblica sul Raspberry Pi, rimuoverla secondo la guida (pulizia della CA sul Pi).')
    $lines.Add(("  IP del pannello: mantenere {0} stabile con una prenotazione DHCP, perche' la regola firewall e' limitata a questo IP." -f $PanelIp))
    $lines.Add(("  Se l'IP del pannello cambia, aggiornare la regola firewall senza rigenerare il certificato con: {0}" -f $updateRuleCommand))
    if ($ExternalCertificate) {
        $lines.Add('  Certificato esterno: rinnovo e sostituzione sono gestiti manualmente; per la gestione automatica del certificato self-signed omettere -CertificatePath/-PrivateKeyPath.')
    }
    else {
        $lines.Add(("  Rinnovo esplicito certificato server (nuova impronta SHA-256 da aggiornare nel tile): {0}" -f $renewCommand))
    }
    $lines.Add(("  Verifica post-installazione: {0}" -f $verifyCommand))
    if ($TokenGenerated) {
        $lines.Add('  Il token generato e'' stato mostrato una sola volta in questa console; non e'' salvato in file di riepilogo, log o configurazione.')
    }
    $lines.Add('Installazione completata.')
    return $lines.ToArray()
}
