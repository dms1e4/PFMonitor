using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using HomeCanvasPcStats.Core;
using HomeCanvasPcStats.Core.Hosting;

namespace HomeCanvasPcStats.Hosting;

/// <summary>
/// Listener HTTPS/1.1 minimale basato su TcpListener + SslStream.
/// Una sola richiesta per connessione, risposta sempre con Connection: close,
/// nessun listener HTTP, limiti su connessioni, header e tempi.
/// </summary>
public sealed class HttpsApiServer : IAsyncDisposable
{
    private const int ReadBufferSize = 1024;
    private static readonly byte[] HeaderTerminator = "\r\n\r\n"u8.ToArray();

    private readonly IPAddress _address;
    private readonly int _port;
    private readonly X509Certificate2 _certificate;
    private readonly StatsApi _api;
    private readonly Action<string>? _logError;
    private readonly int _maxConnections;
    private readonly TimeSpan _connectionTimeout;
    private readonly ConcurrentDictionary<Task, byte> _handlers = new();
    private readonly SslServerAuthenticationOptions _tlsOptions;

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;
    private SemaphoreSlim? _connections;
    private int _stopping;
    private int _disposed;

    public HttpsApiServer(
        IPAddress address,
        int port,
        X509Certificate2 certificate,
        StatsApi api,
        Action<string>? logError = null,
        int maxConnections = 16,
        TimeSpan? connectionTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("Only IPv4 listeners are supported.", nameof(address));
        if (port is < 0 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port));
        if (maxConnections < 1)
            throw new ArgumentOutOfRangeException(nameof(maxConnections));
        if (connectionTimeout is { } timeout && timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(connectionTimeout));

        _address = address;
        _port = port;
        _certificate = certificate ?? throw new ArgumentNullException(nameof(certificate));
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _logError = logError;
        _maxConnections = maxConnections;
        _connectionTimeout = connectionTimeout ?? TimeSpan.FromSeconds(10);
        _tlsOptions = new SslServerAuthenticationOptions
        {
            ServerCertificate = _certificate,
            ClientCertificateRequired = false,
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
            EncryptionPolicy = EncryptionPolicy.RequireEncryption,
        };
    }

    public IPEndPoint? LocalEndPoint { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (_listener is not null)
            throw new InvalidOperationException("Server already started.");

        var listener = new TcpListener(_address, _port);
        listener.Start(backlog: 16);
        _listener = listener;
        LocalEndPoint = (IPEndPoint)listener.LocalEndpoint;
        _cts = new CancellationTokenSource();
        _connections = new SemaphoreSlim(_maxConnections, _maxConnections);
        _acceptLoop = Task.Run(() => AcceptLoopAsync(listener, _cts.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (Interlocked.Exchange(ref _stopping, 1) != 0)
            return;

        var cts = _cts;
        var listener = _listener;
        var acceptLoop = _acceptLoop;
        if (cts is not null)
        {
            try
            {
                await cts.CancelAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
            }
        }

        if (listener is not null)
        {
            try
            {
                listener.Stop();
            }
            catch (SocketException)
            {
            }
        }

        if (acceptLoop is not null)
        {
            try
            {
                await acceptLoop.ConfigureAwait(false);
            }
            catch (Exception)
            {
            }
        }

        var pending = _handlers.Keys.ToArray();
        if (pending.Length > 0)
        {
            try
            {
                await Task.WhenAll(pending).ConfigureAwait(false);
            }
            catch (Exception)
            {
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        await StopAsync().ConfigureAwait(false);
        _cts?.Dispose();
        _connections?.Dispose();
        _cts = null;
        _connections = null;
        _listener = null;
        _acceptLoop = null;
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (SocketException)
            {
                LogError("Accettazione di una connessione non riuscita.");
                break;
            }

            var connections = _connections;
            if (connections is null)
            {
                client.Dispose();
                break;
            }

            if (!connections.Wait(0))
            {
                client.Dispose();
                continue;
            }

            var handler = RunConnectionAsync(client, cancellationToken, connections);
            _handlers.TryAdd(handler, 0);
            _ = handler.ContinueWith(
                completed => _handlers.TryRemove(completed, out _),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    private async Task RunConnectionAsync(TcpClient client, CancellationToken serverToken, SemaphoreSlim connections)
    {
        try
        {
            await HandleConnectionAsync(client, serverToken).ConfigureAwait(false);
        }
        finally
        {
            connections.Release();
        }
    }

    private async Task HandleConnectionAsync(TcpClient client, CancellationToken serverToken)
    {
        using (client)
        {
            client.NoDelay = true;
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
            timeoutCts.CancelAfter(_connectionTimeout);
            var cancellationToken = timeoutCts.Token;

            try
            {
                await using var ssl = new SslStream(client.GetStream(), leaveInnerStreamOpen: false);
                await ssl.AuthenticateAsServerAsync(_tlsOptions, cancellationToken).ConfigureAwait(false);

                var read = await ReadHeaderBlockAsync(ssl, cancellationToken).ConfigureAwait(false);
                if (read.TooLarge)
                {
                    await WriteErrorAsync(ssl, 431, ReasonFor(431), cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (read.HeaderBlock is null)
                    return;

                if (!HttpRequestParser.TryParse(read.HeaderBlock, out var request, out var parseErrorStatus))
                {
                    await WriteErrorAsync(ssl, parseErrorStatus, ReasonFor(parseErrorStatus), cancellationToken).ConfigureAwait(false);
                    return;
                }

                var response = await _api.HandleAsync(request!, cancellationToken).ConfigureAwait(false);
                await WriteResponseAsync(ssl, response, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or AuthenticationException or SocketException or ObjectDisposedException)
            {
                // Handshake TLS non valido, timeout, client disconnesso o arresto del server.
            }
            catch (Exception)
            {
                LogError("Errore interno nella gestione di una richiesta.");
            }
        }
    }

    private static async Task<HeaderReadResult> ReadHeaderBlockAsync(SslStream ssl, CancellationToken cancellationToken)
    {
        var buffer = new byte[ReadBufferSize];
        using var collected = new MemoryStream(ReadBufferSize);
        while (true)
        {
            var read = await ssl.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (read == 0)
                return new HeaderReadResult(null, false);

            collected.Write(buffer, 0, read);
            var data = collected.GetBuffer().AsSpan(0, (int)collected.Length);
            var delimiterIndex = data.IndexOf(HeaderTerminator);
            if (delimiterIndex >= 0)
            {
                if (delimiterIndex > HttpRequestParser.MaxHeaderBytes)
                    return new HeaderReadResult(null, true);
                return new HeaderReadResult(data[..delimiterIndex].ToArray(), false);
            }

            if (collected.Length > HttpRequestParser.MaxHeaderBytes + HeaderTerminator.Length)
                return new HeaderReadResult(null, true);
        }
    }

    private async Task WriteErrorAsync(SslStream ssl, int status, string reason, CancellationToken cancellationToken)
    {
        var body = status switch
        {
            414 => "{\"error\":\"uri_too_long\"}",
            431 => "{\"error\":\"request_headers_too_large\"}",
            505 => "{\"error\":\"http_version_not_supported\"}",
            _ => "{\"error\":\"bad_request\"}",
        };
        var response = new ApiResponse(
            status,
            reason,
            Encoding.UTF8.GetBytes(body),
            new[]
            {
                new KeyValuePair<string, string>("Content-Type", "application/json; charset=utf-8"),
                new KeyValuePair<string, string>("Cache-Control", "no-store"),
            });
        await WriteResponseAsync(ssl, response, cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteResponseAsync(SslStream ssl, ApiResponse response, CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        builder.Append("HTTP/1.1 ").Append(response.StatusCode).Append(' ').Append(response.ReasonPhrase).Append("\r\n");
        foreach (var header in response.Headers)
            builder.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");
        builder.Append("Content-Length: ").Append(response.Body.Length).Append("\r\n");
        builder.Append("X-Content-Type-Options: nosniff\r\n");
        builder.Append("Connection: close\r\n\r\n");

        var headerBytes = Encoding.ASCII.GetBytes(builder.ToString());
        await ssl.WriteAsync(headerBytes, cancellationToken).ConfigureAwait(false);
        if (response.Body.Length > 0)
            await ssl.WriteAsync(response.Body, cancellationToken).ConfigureAwait(false);
        await ssl.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string ReasonFor(int status) => status switch
    {
        400 => "Bad Request",
        414 => "URI Too Long",
        431 => "Request Header Fields Too Large",
        505 => "HTTP Version Not Supported",
        _ => "Bad Request",
    };

    private void LogError(string message)
    {
        try
        {
            _logError?.Invoke(message);
        }
        catch (Exception)
        {
            // Il logging non deve interrompere il listener.
        }
    }

    private readonly record struct HeaderReadResult(byte[]? HeaderBlock, bool TooLarge);
}
