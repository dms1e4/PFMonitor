namespace PFMonitor.Setup.Core;

/// <summary>
/// Custodia in memoria del solo token mostrato una volta dal wizard.
/// Non salva nulla su disco, non espone il valore in ToString/MaskedDisplay e non accetta token malformati.
/// </summary>
public sealed class TokenVault
{
    private string? _token;

    public bool HasToken => !string.IsNullOrEmpty(_token);

    public string MaskedDisplay => HasToken ? new string('•', 12) : string.Empty;

    public void Set(string? token)
    {
        if (string.IsNullOrEmpty(token))
        {
            _token = null;
            return;
        }
        if (token.Length < 20 || token.Length > 64 || !token.All(IsTokenChar))
            throw new ArgumentException("Formato del token non valido.", nameof(token));
        _token = token;
    }

    public void Clear() => _token = null;

    public bool TryCopyTo(Action<string> copyAction)
    {
        ArgumentNullException.ThrowIfNull(copyAction);
        if (!HasToken)
            return false;
        copyAction(_token!);
        return true;
    }

    public string Redact(string? text) => OutputParser.Sanitize(text, _token);

    public override string ToString()
        => HasToken ? "Token presente in memoria (mascherato)" : "Nessun token in memoria";

    private static bool IsTokenChar(char c)
        => (c >= 'A' && c <= 'Z') ||
           (c >= 'a' && c <= 'z') ||
           (c >= '0' && c <= '9') ||
           c == '_' || c == '-';
}
