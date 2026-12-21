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
/// Supporta keep-alive HTTP/1.1 (una richiesta alla volta, risposta
/// Connection: keep-alive/close), nessun listener HTTP, limiti su connessioni,
/// header, richieste per connessione e tempi (handshake/richiesta, idle
/// keep-alive e durata massima della connessione).
/// </summary>
public sealed class HttpsApiServer : IAsyncDisposable
{
    private const int ReadBufferSize = 1024;
    private const int DefaultMaxRequestsPerConnection = 64;
    private static readonly TimeSpan DefaultKeepAliveIdleTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan DefaultMaxConnectionLifetime = TimeSpan.FromMinutes(5);
    private static readonly byte[] HeaderTerminator = "\r\n\r\n"u8.ToArray();

    private readonly IPAddress _address;
    private readonly int _port;
    private readonly X509Certificate2 _certificate;
    private readonly StatsApi _api;
    private readonly Action<string>? _logError;
    private readonly int _maxConnections;
    private readonly TimeSpan _connectionTimeout;
    private readonly TimeSpan _keepAliveIdleTimeout;
    private readonly int _maxRequestsPerConnection;
    private readonly TimeSpan _maxConnectionLifetime;
    private readonly ConcurrentDictionary<Task, byte> _handlers = new();
    private readonly SslServerAuthenticationOptions _tlsOptions;

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;
    private SemaphoreSlim? _connections;
    private int _stopping;
    private int _disposed;
    private long _tlsHandshakeCount;

    public HttpsApiServer(
        IPAddress address,
        int port,
        X509Certificate2 certificate,
        StatsApi api,
        Action<string>? logError = null,
        int maxConnections = 16,
        TimeSpan? connectionTimeout = null,
        TimeSpan? keepAliveIdleTimeout = null,
        int maxRequestsPerConnection = DefaultMaxRequestsPerConnection,
        TimeSpan? maxConnectionLifetime = null)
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
        if (keepAliveIdleTimeout is { } idle && idle <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(keepAliveIdleTimeout));
        if (maxRequestsPerConnection < 1)
            throw new ArgumentOutOfRangeException(nameof(maxRequestsPerConnection));
        if (maxConnectionLifetime is { } lifetime && lifetime <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(maxConnectionLifetime));

        _address = address;
        _port = port;
        _certificate = certificate ?? throw new ArgumentNullException(nameof(certificate));
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _logError = logError;
        _maxConnections = maxConnections;
        _connectionTimeout = connectionTimeout ?? TimeSpan.FromSeconds(10);
        _keepAliveIdleTimeout = keepAliveIdleTimeout ?? DefaultKeepAliveIdleTimeout;
        _maxRequestsPerConnection = maxRequestsPerConnection;
        _maxConnectionLifetime = maxConnectionLifetime ?? DefaultMaxConnectionLifetime;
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

    /// <summary>Numero di handshake TLS completati (solo osservabilità/test).</summary>
    public long TlsHandshakeCount => Interlocked.Read(ref _tlsHandshakeCount);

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
            using var lifetimeCts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
            lifetimeCts.CancelAfter(_maxConnectionLifetime);
            var lifetimeToken = lifetimeCts.Token;

            try
            {
                await using var ssl = new SslStream(client.GetStream(), leaveInnerStreamOpen: false);
                using (var handshakeCts = CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken))
                {
                    handshakeCts.CancelAfter(_connectionTimeout);
                    await ssl.AuthenticateAsServerAsync(_tlsOptions, handshakeCts.Token).ConfigureAwait(false);
                }
                Interlocked.Increment(ref _tlsHandshakeCount);

                byte[]? pending = null;
                var requestCount = 0;
                while (!lifetimeToken.IsCancellationRequested)
                {
                    using var requestCts = CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken);
                    requestCts.CancelAfter(requestCount == 0 ? _connectionTimeout : _keepAliveIdleTimeout);
                    var cancellationToken = requestCts.Token;

                    var read = await ReadHeaderBlockAsync(ssl, pending, cancellationToken).ConfigureAwait(false);
                    pending = null;
                    if (read.TooLarge)
                    {
                        await WriteErrorAsync(ssl, 431, ReasonFor(431), cancellationToken).ConfigureAwait(false);
                        return;
                    }

                    if (read.HeaderBlock is null)
                        return;

                    pending = read.Leftover;
                    // Once the request header block is complete, bound parsing,
                    // sampling and the response by the normal request timeout.
                    requestCts.CancelAfter(_connectionTimeout);

                    if (!HttpRequestParser.TryParse(read.HeaderBlock, out var request, out var parseErrorStatus))
                    {
                        await WriteErrorAsync(ssl, parseErrorStatus, ReasonFor(parseErrorStatus), cancellationToken).ConfigureAwait(false);
                        return;
                    }

                    var response = await _api.HandleAsync(request!, cancellationToken).ConfigureAwait(false);
                    requestCount++;
                    var keepAlive =
                        requestCount < _maxRequestsPerConnection &&
                        !WantsClose(request!) &&
                        !requestCts.IsCancellationRequested;
                    await WriteResponseAsync(ssl, response, keepAlive, cancellationToken).ConfigureAwait(false);
                    if (!keepAlive)
                        return;
                }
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

    private static bool WantsClose(ApiRequest request)
    {
        foreach (var header in request.Headers)
        {
            if (!header.Key.Equals("Connection", StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (var token in header.Value.Split(','))
            {
                if (token.Trim().Equals("close", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    private static async Task<HeaderReadResult> ReadHeaderBlockAsync(
        SslStream ssl,
        byte[]? pending,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[ReadBufferSize];
        using var collected = new MemoryStream(ReadBufferSize);
        if (pending is { Length: > 0 })
        {
            if (pending.Length > HttpRequestParser.MaxHeaderBytes + HeaderTerminator.Length)
                return new HeaderReadResult(null, true, null);
            collected.Write(pending, 0, pending.Length);
            var pendingData = collected.GetBuffer().AsSpan(0, (int)collected.Length);
            var pendingDelimiter = pendingData.IndexOf(HeaderTerminator);
            if (pendingDelimiter >= 0)
            {
                if (pendingDelimiter > HttpRequestParser.MaxHeaderBytes)
                    return new HeaderReadResult(null, true, null);
                var header = pendingData[..pendingDelimiter].ToArray();
                var leftover = pendingData[(pendingDelimiter + HeaderTerminator.Length)..].ToArray();
                return new HeaderReadResult(header, false, leftover.Length == 0 ? null : leftover);
            }
        }

        while (true)
        {
            var read = await ssl.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (read == 0)
                return new HeaderReadResult(null, false, null);

            collected.Write(buffer, 0, read);
            var data = collected.GetBuffer().AsSpan(0, (int)collected.Length);
            var delimiterIndex = data.IndexOf(HeaderTerminator);
            if (delimiterIndex >= 0)
            {
                if (delimiterIndex > HttpRequestParser.MaxHeaderBytes)
                    return new HeaderReadResult(null, true, null);
                var header = data[..delimiterIndex].ToArray();
                var leftover = data[(delimiterIndex + HeaderTerminator.Length)..].ToArray();
                if (leftover.Length > HttpRequestParser.MaxHeaderBytes + HeaderTerminator.Length)
                    return new HeaderReadResult(null, true, null);
                return new HeaderReadResult(header, false, leftover.Length == 0 ? null : leftover);
            }

            if (collected.Length > HttpRequestParser.MaxHeaderBytes + HeaderTerminator.Length)
                return new HeaderReadResult(null, true, null);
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
        await WriteResponseAsync(ssl, response, keepAlive: false, cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteResponseAsync(
        SslStream ssl,
        ApiResponse response,
        bool keepAlive,
        CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        builder.Append("HTTP/1.1 ").Append(response.StatusCode).Append(' ').Append(response.ReasonPhrase).Append("\r\n");
        foreach (var header in response.Headers)
            builder.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");
        builder.Append("Content-Length: ").Append(response.Body.Length).Append("\r\n");
        builder.Append("X-Content-Type-Options: nosniff\r\n");
        builder.Append(keepAlive ? "Connection: keep-alive\r\n\r\n" : "Connection: close\r\n\r\n");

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

    private readonly record struct HeaderReadResult(byte[]? HeaderBlock, bool TooLarge, byte[]? Leftover);
}
