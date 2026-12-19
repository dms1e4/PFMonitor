using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HomeCanvasPcStats.Core.Hosting;

/// <summary>Hash salato del token bearer; non contiene mai il token in chiaro.</summary>
public sealed record TokenHashRecord(string Algorithm, byte[] Salt, byte[] Hash);

/// <summary>Generazione, hash e verifica a tempo costante del token bearer.</summary>
public static class TokenHasher
{
    public const string Algorithm = "sha256-salted";
    public const int TokenBytes = 32;
    public const int SaltBytes = 16;
    public const int HashBytes = 32;

    public static string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(TokenBytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static TokenHashRecord CreateRecord(string token, byte[]? salt = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);
        var saltBytes = salt is null ? RandomNumberGenerator.GetBytes(SaltBytes) : (byte[])salt.Clone();
        if (saltBytes.Length != SaltBytes)
            throw new ArgumentException($"Salt must be {SaltBytes} bytes.", nameof(salt));

        return new TokenHashRecord(Algorithm, saltBytes, ComputeHash(saltBytes, token));
    }

    public static bool Verify(TokenHashRecord? record, string? token)
    {
        if (record is null || string.IsNullOrEmpty(token))
            return false;
        if (!string.Equals(record.Algorithm, Algorithm, StringComparison.Ordinal))
            return false;
        if (record.Salt.Length != SaltBytes || record.Hash.Length != HashBytes)
            return false;

        var computed = ComputeHash(record.Salt, token);
        return CryptographicOperations.FixedTimeEquals(computed, record.Hash);
    }

    private static byte[] ComputeHash(byte[] salt, string token)
    {
        var tokenBytes = Encoding.UTF8.GetBytes(token);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(salt);
        hash.AppendData(tokenBytes);
        CryptographicOperations.ZeroMemory(tokenBytes);
        return hash.GetHashAndReset();
    }
}

/// <summary>Serializzazione e parsing rigorosi di <c>token.json</c>.</summary>
public static class TokenHashCodec
{
    public static string Serialize(TokenHashRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        Validate(record.Algorithm, record.Salt, record.Hash);
        return JsonSerializer.Serialize(new TokenWire
        {
            Algorithm = record.Algorithm,
            Salt = Convert.ToBase64String(record.Salt),
            Hash = Convert.ToBase64String(record.Hash),
        });
    }

    public static TokenHashRecord Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        TokenWire? wire;
        try
        {
            wire = JsonSerializer.Deserialize<TokenWire>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = false,
                ReadCommentHandling = JsonCommentHandling.Disallow,
                AllowTrailingCommas = false,
            });
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Token file is not valid JSON.", ex);
        }

        if (wire is null)
            throw new InvalidDataException("Token file must contain a JSON object.");

        byte[] salt;
        byte[] hash;
        try
        {
            salt = Convert.FromBase64String(wire.Salt ?? string.Empty);
            hash = Convert.FromBase64String(wire.Hash ?? string.Empty);
        }
        catch (FormatException ex)
        {
            throw new InvalidDataException("Token file contains invalid base64 data.", ex);
        }

        try
        {
            Validate(wire.Algorithm, salt, hash);
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException("Token file is invalid.", ex);
        }

        return new TokenHashRecord(wire.Algorithm!, salt, hash);
    }

    private static void Validate(string? algorithm, byte[] salt, byte[] hash)
    {
        if (!string.Equals(algorithm, TokenHasher.Algorithm, StringComparison.Ordinal))
            throw new InvalidDataException("Unsupported token hash algorithm.");
        if (salt.Length != TokenHasher.SaltBytes)
            throw new InvalidDataException($"Token salt must be {TokenHasher.SaltBytes} bytes.");
        if (hash.Length != TokenHasher.HashBytes)
            throw new InvalidDataException($"Token hash must be {TokenHasher.HashBytes} bytes.");
    }

    private sealed class TokenWire
    {
        [System.Text.Json.Serialization.JsonPropertyName("algorithm")]
        public string? Algorithm { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("salt")]
        public string? Salt { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("hash")]
        public string? Hash { get; set; }
    }
}
