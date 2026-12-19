using System.Text;
using HomeCanvasPcStats.Core.Hosting;

namespace HomeCanvasPcStats.Core;

/// <summary>Gestisce i soli endpoint del contratto con autenticazione bearer opzionale.</summary>
public sealed class StatsApi
{
    public const string HealthPath = "/v1/health";
    public const string StatsPath = "/v1/stats";

    private readonly string _version;
    private readonly Func<CancellationToken, ValueTask<StatsSnapshot>> _sample;
    private readonly Func<TokenHashRecord?> _loadToken;
    private readonly Action<string>? _logError;

    public StatsApi(
        string version,
        Func<CancellationToken, ValueTask<StatsSnapshot>> sample,
        Func<TokenHashRecord?> loadToken,
        Action<string>? logError = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        _version = version;
        _sample = sample ?? throw new ArgumentNullException(nameof(sample));
        _loadToken = loadToken ?? throw new ArgumentNullException(nameof(loadToken));
        _logError = logError;
    }

    public async ValueTask<ApiResponse> HandleAsync(ApiRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!string.Equals(request.Method, "GET", StringComparison.Ordinal))
            return JsonError(405, "Method Not Allowed", "method_not_allowed", ("Allow", "GET"));

        if (!string.Equals(request.Target, HealthPath, StringComparison.Ordinal) &&
            !string.Equals(request.Target, StatsPath, StringComparison.Ordinal))
            return JsonError(404, "Not Found", "not_found");

        TokenHashRecord? tokenRecord;
        try
        {
            tokenRecord = _loadToken();
        }
        catch (Exception)
        {
            LogError("Configurazione del token non leggibile.");
            return JsonError(500, "Internal Server Error", "internal");
        }

        if (tokenRecord is not null && !IsAuthorized(request, tokenRecord))
            return JsonError(401, "Unauthorized", "unauthorized", ("WWW-Authenticate", "Bearer"));

        if (string.Equals(request.Target, HealthPath, StringComparison.Ordinal))
            return Json(200, "OK", HealthJson.Serialize(new HealthStatus("ok", _version)));

        try
        {
            var snapshot = await _sample(cancellationToken).ConfigureAwait(false);
            return Json(200, "OK", StatsJson.Serialize(snapshot));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            LogError("Campionamento non riuscito.");
            return JsonError(500, "Internal Server Error", "internal");
        }
    }

    private static bool IsAuthorized(ApiRequest request, TokenHashRecord record)
    {
        string? authorization = null;
        var occurrences = 0;
        foreach (var header in request.Headers)
        {
            if (header.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase))
            {
                occurrences++;
                authorization = header.Value;
            }
        }

        if (occurrences != 1 || authorization is null)
            return false;

        const string prefix = "Bearer ";
        if (!authorization.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var candidate = authorization[prefix.Length..];
        return candidate.Length > 0 && TokenHasher.Verify(record, candidate);
    }

    private void LogError(string message)
    {
        try
        {
            _logError?.Invoke(message);
        }
        catch (Exception)
        {
            // Il logging non deve mai compromettere la risposta.
        }
    }

    private static ApiResponse JsonError(int status, string reason, string code, params (string Name, string Value)[] headers)
    {
        var extra = new List<KeyValuePair<string, string>>(headers.Length);
        foreach (var (name, value) in headers)
            extra.Add(new KeyValuePair<string, string>(name, value));
        return Json(status, reason, $"{{\"error\":\"{code}\"}}", extra);
    }

    private static ApiResponse Json(
        int status,
        string reason,
        string json,
        IReadOnlyList<KeyValuePair<string, string>>? extraHeaders = null)
    {
        var headers = new List<KeyValuePair<string, string>>
        {
            new("Content-Type", "application/json; charset=utf-8"),
            new("Cache-Control", "no-store"),
        };
        if (extraHeaders is not null)
            headers.AddRange(extraHeaders);

        return new ApiResponse(status, reason, Encoding.UTF8.GetBytes(json), headers.AsReadOnly());
    }
}
