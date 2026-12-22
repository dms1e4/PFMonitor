using System.Net;
using System.Net.Http;
using PFMonitor.Setup.Core;

namespace PFMonitor.Setup;

/// <summary>
/// Download reale dell'installer ufficiale PawnIO 2.2.0 (#43) usato dal wizard.
/// TLS standard sempre attivo (nessun callback di bypass), redirect gestiti manualmente
/// solo verso host GitHub consentiti e solo HTTPS.
/// </summary>
internal sealed class PawnIoDownloadService
{
    public async Task<PawnIoDownloadResult> DownloadAsync(
        string destinationPath,
        IProgress<PawnIoDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(20),
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        };
        var downloader = new PawnIoDownloader(handler);
        return await downloader.DownloadAsync(destinationPath, progress, cancellationToken).ConfigureAwait(false);
    }
}
