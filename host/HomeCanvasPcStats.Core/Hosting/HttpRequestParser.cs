using System.Text;

namespace HomeCanvasPcStats.Core.Hosting;

/// <summary>Richiesta HTTP già parsata, limitata agli header (nessun corpo).</summary>
public sealed record ApiRequest(string Method, string Target, IReadOnlyList<KeyValuePair<string, string>> Headers);

/// <summary>Risposta HTTP del contratto API; il trasporto aggiunge Content-Length e Connection.</summary>
public sealed record ApiResponse(
    int StatusCode,
    string ReasonPhrase,
    byte[] Body,
    IReadOnlyList<KeyValuePair<string, string>> Headers);

/// <summary>Parser HTTP/1.1 minimale e rigoroso per richieste GET senza corpo.</summary>
public static class HttpRequestParser
{
    public const int MaxHeaderBytes = 8192;
    public const int MaxHeaders = 32;
    public const int MaxRequestLineBytes = 2048;

    /// <summary>
    /// Parsa il blocco header (senza il terminatore <c>\r\n\r\n</c>).
    /// Restituisce false e lo stato HTTP da inviare se la richiesta è malformata.
    /// </summary>
    public static bool TryParse(ReadOnlySpan<byte> headerBlock, out ApiRequest? request, out int errorStatus)
    {
        request = null;
        errorStatus = 0;
        if (headerBlock.IsEmpty)
        {
            errorStatus = 400;
            return false;
        }

        var text = Encoding.Latin1.GetString(headerBlock);
        if (text.EndsWith("\r\n", StringComparison.Ordinal))
            text = text[..^2];
        var lines = text.Split("\r\n");
        if (lines.Length == 0 || lines[0].Length == 0)
        {
            errorStatus = 400;
            return false;
        }

        var requestLine = lines[0];
        if (requestLine.Length > MaxRequestLineBytes)
        {
            errorStatus = 414;
            return false;
        }

        var parts = requestLine.Split(' ');
        if (parts.Length != 3 || parts[0].Length == 0 || parts[1].Length == 0 || parts[2].Length == 0)
        {
            errorStatus = 400;
            return false;
        }

        var method = parts[0];
        var target = parts[1];
        var version = parts[2];
        if (!IsToken(method) || !IsVisibleTarget(target))
        {
            errorStatus = 400;
            return false;
        }

        if (!string.Equals(version, "HTTP/1.1", StringComparison.Ordinal))
        {
            errorStatus = 505;
            return false;
        }

        if (target[0] != '/')
        {
            errorStatus = 400;
            return false;
        }

        var headers = new List<KeyValuePair<string, string>>();
        var contentLengthSeen = false;
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Length == 0)
            {
                errorStatus = 400;
                return false;
            }

            if (line[0] is ' ' or '\t')
            {
                errorStatus = 400; // obs-fold non ammesso
                return false;
            }

            var colon = line.IndexOf(':');
            if (colon <= 0)
            {
                errorStatus = 400;
                return false;
            }

            var name = line[..colon];
            if (!IsToken(name))
            {
                errorStatus = 400;
                return false;
            }

            var value = TrimOptionalWhitespace(line[(colon + 1)..]);
            if (!IsValidHeaderValue(value))
            {
                errorStatus = 400;
                return false;
            }

            if (headers.Count >= MaxHeaders)
            {
                errorStatus = 431;
                return false;
            }

            if (name.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
            {
                errorStatus = 400;
                return false;
            }

            if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
            {
                if (contentLengthSeen || value != "0")
                {
                    errorStatus = 400;
                    return false;
                }

                contentLengthSeen = true;
            }

            headers.Add(new KeyValuePair<string, string>(name, value));
        }

        request = new ApiRequest(method, target, headers.AsReadOnly());
        return true;
    }

    private static string TrimOptionalWhitespace(string value)
    {
        var start = 0;
        var end = value.Length;
        while (start < end && value[start] is ' ' or '\t')
            start++;
        while (end > start && value[end - 1] is ' ' or '\t')
            end--;
        return value[start..end];
    }

    private static bool IsToken(string value)
    {
        if (value.Length == 0)
            return false;
        foreach (var c in value)
        {
            if (!IsTokenChar(c))
                return false;
        }

        return true;
    }

    private static bool IsTokenChar(char c) =>
        c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or
            '!' or '#' or '$' or '%' or '&' or '\'' or '*' or '+' or '-' or '.' or '^' or '_' or '`' or '|' or '~';

    private static bool IsVisibleTarget(string value)
    {
        if (value.Length == 0)
            return false;
        foreach (var c in value)
        {
            if (c is < (char)0x21 or > (char)0x7E)
                return false;
        }

        return true;
    }

    private static bool IsValidHeaderValue(string value)
    {
        foreach (var c in value)
        {
            if (c != '\t' && c is < (char)0x20 or > (char)0x7E)
                return false;
        }

        return true;
    }
}
