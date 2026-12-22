using System.Net;
using System.Net.Http;
using System.Security.Authentication;
using System.Security.Cryptography;

namespace PFMonitor.Setup.Core;

/// <summary>Avanzamento del download guidato dell'installer ufficiale PawnIO.</summary>
public sealed record PawnIoDownloadProgress(long BytesReceived, long? TotalBytes);

/// <summary>Esito del download guidato: nessun file eseguibile viene restituito in caso di errore.</summary>
public sealed record PawnIoDownloadResult(
    bool Success,
    string? FilePath,
    string? Sha256,
    string Summary,
    IReadOnlyList<string> Problems)
{
    public string ProblemText => Problems.Count > 0 ? string.Join(Environment.NewLine, Problems) : Summary;
}

/// <summary>
/// Regole statiche della fonte ufficiale PawnIO 2.2.0 (#43): URL fisso e verificato,
/// nessun URL "latest", solo HTTPS con verifica TLS standard (nessun bypass).
/// </summary>
public static class PawnIoDownloadPolicy
{
    public const string OfficialDownloadUrl = "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe";
    public const long ExpectedSizeBytes = 3410960;
    public const long DefaultMaxBytes = 32L * 1024 * 1024;
    public const int MaxRedirects = 5;

    private static readonly Uri OfficialUri = new(OfficialDownloadUrl, UriKind.Absolute);

    private static readonly string[] AllowedRedirectHosts =
    {
        "github.com",
        "release-assets.githubusercontent.com",
        "objects.githubusercontent.com",
    };

    public static bool IsAllowedInitialUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return false;
        if (!IsAllowedHttps(uri))
            return false;
        if (!string.Equals(uri.Host, OfficialUri.Host, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(uri.AbsolutePath, OfficialUri.AbsolutePath, StringComparison.Ordinal))
            return false;
        return string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && string.IsNullOrEmpty(uri.UserInfo);
    }

    public static bool IsAllowedRedirectUri(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri || !IsAllowedHttps(uri))
            return false;
        if (!string.IsNullOrEmpty(uri.UserInfo))
            return false;
        foreach (var host in AllowedRedirectHosts)
        {
            if (string.Equals(uri.Host, host, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool IsAllowedHttps(Uri uri)
        => string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
           uri.Port == 443 &&
           string.IsNullOrEmpty(uri.UserInfo);

    public static string BuildTempDestinationPath(string? tempRoot = null)
        => Path.Combine(tempRoot ?? Path.GetTempPath(), "PFMonitor-Setup", "PawnIO_setup-2.2.0.exe");

    public static string BuildConsentText(string destinationPath)
    {
        var destination = string.IsNullOrWhiteSpace(destinationPath)
            ? BuildTempDestinationPath()
            : destinationPath;
        return
            "Scaricare ora l'installer ufficiale PawnIO 2.2.0 dal repository ufficiale delle release PawnIO su GitHub?\n\n" +
            $"URL: {OfficialDownloadUrl}\n" +
            $"File temporaneo: {destination}\n\n" +
            "Il download parte SOLO dopo questa azione e un consenso esplicito dell'utente e non viene eseguito automaticamente: il file NON viene eseguito. " +
            "Il file verrà poi verificato in modo obbligatorio (hash SHA-256, versione file e firma Authenticode namazso.eu); " +
            "solo se la verifica riesce sarà possibile installarlo con una seconda conferma esplicita separata (predefinita No). " +
            "Nessun artefatto PawnIO è incluso nel pacchetto; HVCI e blocklist dei driver non vengono modificati. " +
            "In alternativa è possibile annullare, scaricare manualmente PawnIO 2.2.0 dalla fonte ufficiale oppure scegliere 'Continua senza PawnIO'.";
    }
}

/// <summary>
/// Download guidato dell'installer ufficiale PawnIO 2.2.0 (#43).
/// - accetta solo l'URL ufficiale fisso e redirect HTTPS verso host GitHub consentiti;
/// - non segue redirect automatici (necessario un handler configurato con AllowAutoRedirect=false);
/// - scrive solo un file temporaneo .part, calcola lo SHA-256 durante lo streaming ed elimina
///   il file in caso di errore; controlla dimensione massima e dimensione attesa;
/// - non esegue nulla e non altera configurazione, driver, ACL o firewall.
/// </summary>
public sealed class PawnIoDownloader
{
    private readonly HttpMessageHandler _handler;
    private readonly string _expectedSha256;
    private readonly long _expectedSizeBytes;
    private readonly long _maxBytes;
    private readonly int _maxRedirects;
    private readonly TimeSpan _timeout;

    /// <summary>
    /// I parametri opzionali sono pensati per i test senza rete reale; il wizard usa i valori
    /// predefiniti derivati da <see cref="PawnIoPolicy"/> e <see cref="PawnIoDownloadPolicy"/>.
    /// </summary>
    public PawnIoDownloader(
        HttpMessageHandler handler,
        string? expectedSha256 = null,
        long? expectedSizeBytes = null,
        long maxBytes = PawnIoDownloadPolicy.DefaultMaxBytes,
        int maxRedirects = PawnIoDownloadPolicy.MaxRedirects,
        TimeSpan? timeout = null)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
        _expectedSha256 = (expectedSha256 ?? PawnIoPolicy.ExpectedSha256).Trim().ToLowerInvariant();
        _expectedSizeBytes = expectedSizeBytes ?? PawnIoDownloadPolicy.ExpectedSizeBytes;
        _maxBytes = maxBytes;
        _maxRedirects = maxRedirects;
        _timeout = timeout ?? TimeSpan.FromMinutes(2);
    }

    public async Task<PawnIoDownloadResult> DownloadAsync(
        string destinationPath,
        IProgress<PawnIoDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
            return Failure("Percorso di destinazione del download non valido. Riprovare oppure usare il flusso manuale con Sfoglia... / Verifica artefatto.");

        if (!PawnIoDownloadPolicy.IsAllowedInitialUrl(PawnIoDownloadPolicy.OfficialDownloadUrl))
            return Failure($"URL ufficiale PawnIO non consentito: configurazione non valida. Usare il flusso manuale dalla fonte ufficiale {PawnIoPolicy.OfficialRepositoryUrl}.");

        if (_maxBytes <= 0 || _expectedSizeBytes <= 0 || _maxBytes < _expectedSizeBytes)
            return Failure("Limiti di dimensione del download PawnIO non validi: configurazione non valida.");

        var fullDestination = Path.GetFullPath(destinationPath);
        var partPath = fullDestination + ".part";
        try
        {
            var directory = Path.GetDirectoryName(fullDestination);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            TryDeleteFile(fullDestination);
            TryDeleteFile(partPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return Failure($"Impossibile preparare la cartella temporanea per il download PawnIO ({ex.Message}). Verificare i permessi della cartella temporanea oppure scaricare manualmente PawnIO 2.2.0 dalla fonte ufficiale e usare Sfoglia... / Verifica artefatto.");
        }

        using var client = new HttpClient(_handler, disposeHandler: false)
        {
            Timeout = _timeout,
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PFMonitor-Setup/0.2.0");

        var currentUri = new Uri(PawnIoDownloadPolicy.OfficialDownloadUrl, UriKind.Absolute);
        var moved = false;
        try
        {
            for (var redirect = 0; redirect <= _maxRedirects; redirect++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

                if (IsRedirect(response.StatusCode))
                {
                    if (redirect >= _maxRedirects)
                        return Failure($"Troppi redirect durante il download dall'URL ufficiale PawnIO. Riprovare più tardi oppure scaricare manualmente PawnIO 2.2.0 da {PawnIoPolicy.OfficialRepositoryUrl} e usare Sfoglia... / Verifica artefatto.");

                    var location = response.Headers.Location;
                    if (location is null)
                        return Failure("Redirect senza destinazione durante il download PawnIO: download interrotto. Riprovare oppure usare il flusso manuale dalla fonte ufficiale.");

                    var nextUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
                    if (!PawnIoDownloadPolicy.IsAllowedRedirectUri(nextUri))
                        return Failure($"Redirect non consentito verso {nextUri.Host}: il download PawnIO è ammesso solo da GitHub (https) e dai suoi asset di release. Nessun file è stato eseguito; riprovare oppure usare il flusso manuale dalla fonte ufficiale.");

                    currentUri = nextUri;
                    continue;
                }

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    return Failure($"Download non riuscito: il server ufficiale ha risposto HTTP {(int)response.StatusCode} {response.ReasonPhrase}. Verificare la disponibilità della versione 2.2.0 sulla fonte ufficiale e riprovare; in alternativa scaricare manualmente l'installer e usare Sfoglia... / Verifica artefatto.");
                }

                var contentLength = response.Content.Headers.ContentLength;
                if (contentLength.HasValue && contentLength.Value > _maxBytes)
                    return Failure($"Dimensione dichiarata del file non valida ({contentLength} byte, limite {_maxBytes}). Download interrotto; nessun file è stato eseguito. Riprovare oppure usare il flusso manuale dalla fonte ufficiale.");
                if (contentLength.HasValue && contentLength.Value > 0 && contentLength.Value != _expectedSizeBytes)
                    return Failure($"Dimensione file non corrispondente: attesi {_expectedSizeBytes} byte per PawnIO {PawnIoPolicy.ExpectedVersionDisplay}, il server dichiara {contentLength.Value} byte. Download interrotto; il file NON verrà eseguito. Riprovare dalla fonte ufficiale oppure usare il flusso manuale.");

                long total = 0;
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
                await using (var output = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await input.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
                    {
                        total += read;
                        if (total > _maxBytes || total > _expectedSizeBytes)
                        {
                            return Failure($"Dimensione del file oltre il limite consentito (attesi {_expectedSizeBytes} byte per PawnIO {PawnIoPolicy.ExpectedVersionDisplay}, massimo {_maxBytes}). Download interrotto; il file NON verrà eseguito e verrà eliminato. Riprovare dalla fonte ufficiale oppure usare il flusso manuale.");
                        }
                        hash.AppendData(buffer, 0, read);
                        await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                        progress?.Report(new PawnIoDownloadProgress(total, contentLength ?? _expectedSizeBytes));
                    }
                    await output.FlushAsync(cancellationToken).ConfigureAwait(false);
                }

                if (total != _expectedSizeBytes)
                {
                    return Failure($"Dimensione file non corrispondente: attesi {_expectedSizeBytes} byte per PawnIO {PawnIoPolicy.ExpectedVersionDisplay}, scaricati {total} byte. Il file è stato eliminato e NON verrà eseguito. Riprovare dalla fonte ufficiale oppure usare il flusso manuale.");
                }

                var actualSha256 = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
                if (!string.Equals(actualSha256, _expectedSha256, StringComparison.Ordinal))
                {
                    return Failure($"Hash SHA-256 non corrispondente: atteso {_expectedSha256} per PawnIO {PawnIoPolicy.ExpectedVersionDisplay}, calcolato {actualSha256}. Il file scaricato è stato eliminato e NON verrà eseguito. Riprovare dalla fonte ufficiale oppure usare il flusso manuale con Sfoglia... / Verifica artefatto.");
                }

                File.Move(partPath, fullDestination, overwrite: true);
                moved = true;
                return new PawnIoDownloadResult(
                    true,
                    fullDestination,
                    actualSha256,
                    $"Download completato e SHA-256 verificato per PawnIO {PawnIoPolicy.ExpectedVersionDisplay}.",
                    Array.Empty<string>());
            }

            return Failure("Troppi redirect durante il download PawnIO. Riprovare oppure usare il flusso manuale dalla fonte ufficiale.");
        }
        catch (OperationCanceledException)
        {
            return Failure("Download PawnIO annullato o scaduto per timeout. Verificare la connessione e riprovare; in alternativa scaricare manualmente l'installer ufficiale 2.2.0 e usare Sfoglia... / Verifica artefatto.");
        }
        catch (HttpRequestException ex) when (IsTlsFailure(ex))
        {
            return Failure($"Errore TLS durante il download dell'installer ufficiale PawnIO: {ex.Message}. Verificare data/ora di sistema, proxy/firewall e certificati di sistema; il wizard non disabilita la verifica TLS. Riprovare oppure scaricare manualmente PawnIO 2.2.0 dalla fonte ufficiale e usare Sfoglia... / Verifica artefatto.");
        }
        catch (HttpRequestException ex)
        {
            return Failure($"Errore di rete durante il download dell'installer ufficiale PawnIO: {ex.Message}. Verificare connessione Internet, DNS, proxy o firewall e riprovare; in alternativa scaricare manualmente PawnIO 2.2.0 dalla fonte ufficiale e usare Sfoglia... / Verifica artefatto.");
        }
        catch (IOException ex)
        {
            return Failure($"Errore di I/O durante il download dell'installer ufficiale PawnIO: {ex.Message}. Verificare spazio libero e permessi della cartella temporanea e riprovare; in alternativa scaricare manualmente PawnIO 2.2.0 dalla fonte ufficiale e usare Sfoglia... / Verifica artefatto.");
        }
        catch (UnauthorizedAccessException ex)
        {
            return Failure($"Permesso negato durante il download dell'installer ufficiale PawnIO: {ex.Message}. Verificare i permessi della cartella temporanea e riprovare; in alternativa scaricare manualmente PawnIO 2.2.0 dalla fonte ufficiale e usare Sfoglia... / Verifica artefatto.");
        }
        finally
        {
            if (!moved)
                TryDeleteFile(partPath);
        }
    }

    private static bool IsRedirect(HttpStatusCode status)
        => status is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;

    private static bool IsTlsFailure(HttpRequestException ex)
    {
        if (ex.HttpRequestError == HttpRequestError.SecureConnectionError)
            return true;
        for (Exception? inner = ex.InnerException; inner is not null; inner = inner.InnerException)
        {
            if (inner is AuthenticationException)
                return true;
        }
        return false;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Pulizia best effort: il file non viene mai eseguito in caso di errore.
        }
    }

    private static PawnIoDownloadResult Failure(string message)
        => new(false, null, null, message, new[] { message });
}
