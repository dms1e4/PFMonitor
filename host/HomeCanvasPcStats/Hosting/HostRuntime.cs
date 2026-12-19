using System.Net;
using System.Security.Cryptography.X509Certificates;
using HomeCanvasPcStats.Core;
using HomeCanvasPcStats.Core.Hosting;
using HomeCanvasPcStats.Sampling;

namespace HomeCanvasPcStats.Hosting;

/// <summary>Composizione del servizio: configurazione, token, certificato, sampler e listener HTTPS.</summary>
public sealed class HostRuntime : IAsyncDisposable
{
    private readonly HostSamplingService _sampling;
    private readonly HttpsApiServer _server;
    private readonly X509Certificate2 _certificate;
    private int _disposed;

    private HostRuntime(HostSamplingService sampling, HttpsApiServer server, X509Certificate2 certificate)
    {
        _sampling = sampling;
        _server = server;
        _certificate = certificate;
    }

    public IPEndPoint? LocalEndPoint => _server.LocalEndPoint;

    public static async Task<HostRuntime> StartAsync(
        string dataDirectory,
        string version,
        Action<string>? logError = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);

        var config = HostConfigStore.Load(dataDirectory);
        var listenAddress = config.GetListenAddress();
        var certificate = HostCertificate.Load(dataDirectory, listenAddress);
        TokenFileStore? tokenStore = null;
        HostSamplingService? sampling = null;
        HttpsApiServer? server = null;
        try
        {
            tokenStore = new TokenFileStore(HostLayout.TokenPath(dataDirectory));
            if (config.TokenRequired && tokenStore.Read() is null)
                throw new InvalidDataException("Token richiesto ma token.json e' mancante.");

            Func<TokenHashRecord?> loadToken = config.TokenRequired
                ? () => tokenStore.Read() ?? throw new InvalidDataException("Token richiesto ma token.json e' mancante.")
                : () => null;

            sampling = new HostSamplingService();
            var api = new StatsApi(
                version,
                cancellationToken => sampling.Sampler.GetSnapshotAsync(cancellationToken),
                loadToken,
                logError);
            server = new HttpsApiServer(listenAddress, config.Port, certificate, api, logError);
            await server.StartAsync().ConfigureAwait(false);
            return new HostRuntime(sampling, server, certificate);
        }
        catch (Exception)
        {
            if (server is not null)
                await server.DisposeAsync().ConfigureAwait(false);
            sampling?.Dispose();
            certificate.Dispose();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        await _server.DisposeAsync().ConfigureAwait(false);
        _sampling.Dispose();
        _certificate.Dispose();
    }
}
