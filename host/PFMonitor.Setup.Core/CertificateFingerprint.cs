namespace PFMonitor.Setup.Core;

/// <summary>
/// Normalizzazione dell'impronta SHA-256 del certificato server (stessa regola del widget #57):
/// accetta maiuscole/minuscole, due punti e spazi, restituisce 64 caratteri hex minuscoli.
/// </summary>
public static class CertificateFingerprint
{
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var builder = new System.Text.StringBuilder(64);
        foreach (var c in value.Trim())
        {
            if (c == ':' || char.IsWhiteSpace(c))
                continue;
            if (c is >= '0' and <= '9')
                builder.Append(c);
            else if (c is >= 'a' and <= 'f')
                builder.Append(c);
            else if (c is >= 'A' and <= 'F')
                builder.Append(char.ToLowerInvariant(c));
            else
                return null;
        }
        return builder.Length == 64 ? builder.ToString() : null;
    }

    public static bool IsValid(string? value) => Normalize(value) is not null;
}
