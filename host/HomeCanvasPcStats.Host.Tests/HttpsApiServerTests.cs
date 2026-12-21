using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using HomeCanvasPcStats.Core;
using HomeCanvasPcStats.Core.Hosting;
using HomeCanvasPcStats.Hosting;

namespace HomeCanvasPcStats.Host.Tests;

public class HttpsApiServerTests
{
    private static readonly StatsSnapshot Sample = new(
        Schema: 1,
        Host: "TEST-PC",
        Time: "2026-12-19T12:00:00Z",
        Cpu: new CpuStats("Test CPU", 12.5, null),
        Gpu: new GpuStats("Test GPU", 34.0, 55.0, "core"),
        Issues: ["cpu_temp_unavailable"]);

    [Fact]
    public async Task ServesHealthAndStatsOverHttpsWithPinnedSelfSignedCertificate()
    {
        await using var context = await StartAsync();

        using var health = await context.Client.GetAsync("/v1/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("application/json", health.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", health.Content.Headers.ContentType?.CharSet);
        Assert.True(health.Headers.CacheControl?.NoStore);
        Assert.Equal("{\"status\":\"ok\",\"version\":\"1.0.0\"}", await health.Content.ReadAsStringAsync());
        Assert.Equal(0, context.SampleCount);

        using var stats = await context.Client.GetAsync("/v1/stats");
        Assert.Equal(HttpStatusCode.OK, stats.StatusCode);
        Assert.True(stats.Headers.CacheControl?.NoStore);
        var parsed = StatsJson.Parse(await stats.Content.ReadAsStringAsync());
        Assert.Equal(Sample.Schema, parsed.Schema);
        Assert.Equal(Sample.Host, parsed.Host);
        Assert.Equal(Sample.Time, parsed.Time);
        Assert.Equal(Sample.Cpu, parsed.Cpu);
        Assert.Equal(Sample.Gpu, parsed.Gpu);
        Assert.Equal(Sample.Issues, parsed.Issues);
        Assert.Equal(1, context.SampleCount);
        Assert.Empty(context.Logs);
    }

    [Fact]
    public async Task RejectsWrongPinnedSelfSignedCertificate()
    {
        await using var context = await StartAsync(pinnedFingerprintOverride: new string('0', 64));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => context.Client.GetAsync("/v1/health"));
        Assert.NotNull(ex.InnerException);
    }

    [Fact]
    public async Task RejectsCertificateWithWrongSan()
    {
        await using var context = await StartAsync(
            serverCertificateFactory: () => TestServerCertificates.CreateSelfSigned(IPAddress.Parse("127.0.0.2")));

        await Assert.ThrowsAsync<HttpRequestException>(() => context.Client.GetAsync("/v1/health"));
    }

    [Fact]
    public async Task DoesNotServePlainHttp()
    {
        await using var context = await StartAsync();
        using var plain = new HttpClient
        {
            BaseAddress = new Uri($"http://127.0.0.1:{context.Port}"),
            Timeout = TimeSpan.FromSeconds(5),
        };

        await Assert.ThrowsAnyAsync<Exception>(() => plain.GetAsync("/v1/health"));

        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, context.Port);
        var request = Encoding.ASCII.GetBytes("GET /v1/health HTTP/1.1\r\nHost: localhost\r\n\r\n");
        await tcp.GetStream().WriteAsync(request);
        var buffer = new byte[128];
        int read;
        try
        {
            read = await tcp.GetStream().ReadAsync(buffer);
        }
        catch (IOException)
        {
            read = 0;
        }

        Assert.Equal(0, read);

        using var health = await context.Client.GetAsync("/v1/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task EnforcesRoutesMethodsQueriesAndResponseHeaders()
    {
        await using var context = await StartAsync();

        using var unknown = await context.Client.GetAsync("/other");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("{\"error\":\"not_found\"}", await unknown.Content.ReadAsStringAsync());

        using var query = await context.Client.GetAsync("/v1/health?x=1");
        Assert.Equal(HttpStatusCode.NotFound, query.StatusCode);

        using var post = await context.Client.PostAsync("/v1/health", new StringContent(string.Empty));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, post.StatusCode);
        Assert.Contains("GET", post.Content.Headers.Allow);

        using var delete = await context.Client.DeleteAsync("/v1/stats");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, delete.StatusCode);
        Assert.Contains("GET", delete.Content.Headers.Allow);
        Assert.Equal(0, context.SampleCount);
    }

    [Fact]
    public async Task EnforcesBearerTokenAndAppliesRotationWithoutRestart()
    {
        var initialToken = "test-only-token-" + Guid.NewGuid().ToString("N");
        await using var context = await StartAsync(initialToken: initialToken);

        using var missing = await context.Client.GetAsync("/v1/health");
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Contains("Bearer", missing.Headers.WwwAuthenticate.ToString());

        using var wrong = await SendWithTokenAsync(context.Client, "/v1/stats", "wrong-token");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(0, context.SampleCount);

        using var validHealth = await SendWithTokenAsync(context.Client, "/v1/health", initialToken);
        Assert.Equal(HttpStatusCode.OK, validHealth.StatusCode);

        using var validStats = await SendWithTokenAsync(context.Client, "/v1/stats", initialToken);
        Assert.Equal(HttpStatusCode.OK, validStats.StatusCode);

        var duplicateRequest = new HttpRequestMessage(HttpMethod.Get, "/v1/health");
        duplicateRequest.Headers.TryAddWithoutValidation("Authorization", new[] { "Bearer " + initialToken, "Bearer " + initialToken });
        using var duplicate = await context.Client.SendAsync(duplicateRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, duplicate.StatusCode);

        var rotatedToken = context.TokenStore.Rotate();
        Assert.NotEqual(initialToken, rotatedToken);

        using var oldToken = await SendWithTokenAsync(context.Client, "/v1/health", initialToken);
        Assert.Equal(HttpStatusCode.Unauthorized, oldToken.StatusCode);

        using var newToken = await SendWithTokenAsync(context.Client, "/v1/health", rotatedToken);
        Assert.Equal(HttpStatusCode.OK, newToken.StatusCode);

        Assert.Empty(context.Logs);
        Assert.DoesNotContain(initialToken, context.Logs);
    }

    [Fact]
    public async Task ErrorsNeverLeakTheConfiguredToken()
    {
        var token = "test-only-secret-" + Guid.NewGuid().ToString("N");
        await using var context = await StartAsync(initialToken: token);

        using var response = await SendWithTokenAsync(context.Client, "/v1/stats", token);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(token, body, StringComparison.Ordinal);

        var raw = await SendRawAsync(
            context.Port,
            context.ExpectedFingerprint,
            $"GET /v1/stats HTTP/1.1\r\nHost: localhost\r\nAuthorization: Bearer {token}\r\nX-Junk: \u0001\r\n\r\n");
        Assert.StartsWith("HTTP/1.1 400", raw, StringComparison.Ordinal);
        Assert.DoesNotContain(token, raw, StringComparison.Ordinal);
        Assert.Empty(context.Logs);
    }

    [Fact]
    public async Task RejectsMalformedRequestsAndOversizedHeadersOverTls()
    {
        await using var context = await StartAsync();

        var bad = await SendRawAsync(context.Port, context.ExpectedFingerprint, "BAD\r\n\r\n");
        Assert.StartsWith("HTTP/1.1 400", bad, StringComparison.Ordinal);

        var oldVersion = await SendRawAsync(context.Port, context.ExpectedFingerprint, "GET /v1/health HTTP/1.0\r\nHost: localhost\r\n\r\n");
        Assert.StartsWith("HTTP/1.1 505", oldVersion, StringComparison.Ordinal);

        var huge = "GET /v1/health HTTP/1.1\r\nHost: localhost\r\nX-Big: " + new string('a', HttpRequestParser.MaxHeaderBytes) + "\r\n\r\n";
        var tooLarge = await SendRawAsync(context.Port, context.ExpectedFingerprint, huge);
        Assert.StartsWith("HTTP/1.1 431", tooLarge, StringComparison.Ordinal);

        using var health = await context.Client.GetAsync("/v1/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task HandlesConcurrentRequestsAndStopsCleanly()
    {
        await using var context = await StartAsync();
        var tasks = Enumerable.Range(0, 12)
            .Select(_ => context.Client.GetAsync("/v1/health"))
            .ToArray();
        var responses = await Task.WhenAll(tasks);
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            response.Dispose();
        }

        await context.Server.StopAsync();

        await Assert.ThrowsAnyAsync<Exception>(() => context.Client.GetAsync("/v1/health"));
    }

    [Fact]
    public async Task ReusesOneTlsHandshakeAcrossSequentialHttpRequests()
    {
        await using var context = await StartAsync();

        for (var i = 0; i < 5; i++)
        {
            var body = await context.Client.GetStringAsync("/v1/health");
            Assert.Contains("\"status\":\"ok\"", body, StringComparison.Ordinal);
        }

        Assert.Equal(1, context.Server.TlsHandshakeCount);
    }

    [Fact]
    public async Task KeepsTlsConnectionAliveForSequentialRequestsAndHonoursConnectionClose()
    {
        await using var context = await StartAsync();
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, context.Port);
        using var ssl = await OpenPinnedSslAsync(tcp, context.ExpectedFingerprint);

        await ssl.WriteAsync(Encoding.ASCII.GetBytes("GET /v1/health HTTP/1.1\r\nHost: localhost\r\n\r\n"));
        var first = await ReadHttpResponseAsync(ssl);
        Assert.Equal(200, first.Status);
        Assert.Equal("keep-alive", first.Headers["Connection"]);

        await ssl.WriteAsync(Encoding.ASCII.GetBytes(
            "GET /v1/stats HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n"));
        var second = await ReadHttpResponseAsync(ssl);
        Assert.Equal(200, second.Status);
        Assert.Equal("close", second.Headers["Connection"]);
        Assert.Contains("\"schema\":1", second.Body, StringComparison.Ordinal);

        var eof = await ssl.ReadAsync(new byte[1]);
        Assert.Equal(0, eof);
        Assert.Equal(1, context.Server.TlsHandshakeCount);
    }

    [Fact]
    public async Task ClosesIdleKeepAliveConnectionsAfterIdleTimeout()
    {
        await using var context = await StartAsync(
            keepAliveIdleTimeout: TimeSpan.FromMilliseconds(200));
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, context.Port);
        using var ssl = await OpenPinnedSslAsync(tcp, context.ExpectedFingerprint);

        await ssl.WriteAsync(Encoding.ASCII.GetBytes("GET /v1/health HTTP/1.1\r\nHost: localhost\r\n\r\n"));
        var first = await ReadHttpResponseAsync(ssl);
        Assert.Equal(200, first.Status);
        Assert.Equal("keep-alive", first.Headers["Connection"]);

        await Task.Delay(TimeSpan.FromMilliseconds(700));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        int read;
        try
        {
            read = await ssl.ReadAsync(new byte[1], timeout.Token);
        }
        catch (IOException)
        {
            read = 0;
        }
        Assert.Equal(0, read);
    }

    [Fact]
    public async Task ClosesConnectionAfterMaxRequestsPerConnection()
    {
        await using var context = await StartAsync(maxRequestsPerConnection: 2);
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, context.Port);
        using var ssl = await OpenPinnedSslAsync(tcp, context.ExpectedFingerprint);

        await ssl.WriteAsync(Encoding.ASCII.GetBytes("GET /v1/health HTTP/1.1\r\nHost: localhost\r\n\r\n"));
        var first = await ReadHttpResponseAsync(ssl);
        Assert.Equal("keep-alive", first.Headers["Connection"]);

        await ssl.WriteAsync(Encoding.ASCII.GetBytes("GET /v1/health HTTP/1.1\r\nHost: localhost\r\n\r\n"));
        var second = await ReadHttpResponseAsync(ssl);
        Assert.Equal("close", second.Headers["Connection"]);

        var eof = await ssl.ReadAsync(new byte[1]);
        Assert.Equal(0, eof);
        Assert.Equal(1, context.Server.TlsHandshakeCount);
    }

    private static async Task<SslStream> OpenPinnedSslAsync(TcpClient tcp, string expectedFingerprint)
    {
        var ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false, (_, certificate, _, _) =>
        {
            if (certificate is null)
                return false;
            using var leaf = new X509Certificate2(certificate);
            return MatchesPinnedServerCertificate(leaf, IPAddress.Loopback, expectedFingerprint);
        });
        await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "127.0.0.1",
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
        });
        return ssl;
    }

    private static async Task<HttpResponseData> ReadHttpResponseAsync(SslStream ssl)
    {
        var collected = new List<byte>();
        var buffer = new byte[4096];
        var headerEnd = -1;
        while (headerEnd < 0)
        {
            var read = await ssl.ReadAsync(buffer);
            if (read == 0)
                throw new EndOfStreamException("Connection closed before the response headers.");
            collected.AddRange(buffer.Take(read));
            headerEnd = FindHeaderEnd(collected);
        }

        var headerText = Encoding.ASCII.GetString(collected.GetRange(0, headerEnd).ToArray());
        var lines = headerText.Split("\r\n");
        var statusParts = lines[0].Split(' ');
        Assert.True(statusParts.Length >= 2);
        var status = int.Parse(statusParts[1], System.Globalization.CultureInfo.InvariantCulture);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < lines.Length; i++)
        {
            var colon = lines[i].IndexOf(':');
            if (colon <= 0)
                continue;
            headers[lines[i][..colon].Trim()] = lines[i][(colon + 1)..].Trim();
        }
        var contentLength = headers.TryGetValue("Content-Length", out var lengthValue)
            ? int.Parse(lengthValue, System.Globalization.CultureInfo.InvariantCulture)
            : 0;
        var bodyStart = headerEnd + 4;
        while (collected.Count < bodyStart + contentLength)
        {
            var read = await ssl.ReadAsync(buffer);
            if (read == 0)
                throw new EndOfStreamException("Connection closed before the response body.");
            collected.AddRange(buffer.Take(read));
        }
        var body = Encoding.UTF8.GetString(collected.GetRange(bodyStart, contentLength).ToArray());
        return new HttpResponseData(status, headers, body);
    }

    private static int FindHeaderEnd(List<byte> bytes)
    {
        for (var i = 0; i <= bytes.Count - 4; i++)
        {
            if (bytes[i] == '\r' && bytes[i + 1] == '\n' && bytes[i + 2] == '\r' && bytes[i + 3] == '\n')
                return i;
        }
        return -1;
    }

    private sealed record HttpResponseData(int Status, Dictionary<string, string> Headers, string Body);

    private static async Task<HttpResponseMessage> SendWithTokenAsync(HttpClient client, string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static string ComputeFingerprint(X509Certificate2 certificate)
        => Convert.ToHexString(SHA256.HashData(certificate.RawData)).ToLowerInvariant();

    private static bool MatchesPinnedServerCertificate(X509Certificate2 leaf, IPAddress expectedIp, string expectedFingerprint)
    {
        if (!string.Equals(ComputeFingerprint(leaf), expectedFingerprint, StringComparison.Ordinal))
            return false;
        var basicConstraints = leaf.Extensions.OfType<X509BasicConstraintsExtension>().FirstOrDefault();
        if (basicConstraints is null || basicConstraints.CertificateAuthority)
            return false;
        var eku = leaf.Extensions.OfType<X509EnhancedKeyUsageExtension>().FirstOrDefault();
        if (eku is null || !eku.EnhancedKeyUsages.Cast<Oid>().Any(o => o.Value == HostCertificate.ServerAuthOid))
            return false;
        var san = leaf.Extensions.OfType<X509SubjectAlternativeNameExtension>().FirstOrDefault();
        if (san is null || !san.EnumerateIPAddresses().Any(ip => ip.Equals(expectedIp)))
            return false;
        using var rsa = leaf.GetRSAPublicKey();
        return rsa is not null && rsa.KeySize >= 2048;
    }

    private static async Task<string> SendRawAsync(int port, string expectedFingerprint, string request)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, port);
        using var ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false, (_, certificate, _, _) =>
        {
            if (certificate is null)
                return false;
            using var leaf = new X509Certificate2(certificate);
            return MatchesPinnedServerCertificate(leaf, IPAddress.Loopback, expectedFingerprint);
        });
        await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "127.0.0.1",
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
        });
        await ssl.WriteAsync(Encoding.ASCII.GetBytes(request));
        await ssl.FlushAsync();
        using var response = new MemoryStream();
        var buffer = new byte[4096];
        try
        {
            while (true)
            {
                var read = await ssl.ReadAsync(buffer);
                if (read == 0)
                    break;
                response.Write(buffer, 0, read);
            }
        }
        catch (IOException)
        {
        }

        return Encoding.UTF8.GetString(response.ToArray());
    }

    private static async Task<ServerContext> StartAsync(
        string? initialToken = null,
        string? pinnedFingerprintOverride = null,
        Func<TestServerCertificate>? serverCertificateFactory = null,
        TimeSpan? keepAliveIdleTimeout = null,
        int maxRequestsPerConnection = 64,
        TimeSpan? maxConnectionLifetime = null)
    {
        var dataDirectory = Path.Combine(Path.GetTempPath(), $"pfmonitor-https-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dataDirectory);
        var material = serverCertificateFactory is null
            ? TestServerCertificates.CreateSelfSigned(IPAddress.Loopback)
            : serverCertificateFactory();
        File.WriteAllText(HostLayout.CertificatePath(dataDirectory), material.CertificatePem);
        File.WriteAllText(HostLayout.PrivateKeyPath(dataDirectory), material.PrivateKeyPem);
        var certificate = serverCertificateFactory is null
            ? HostCertificate.Load(dataDirectory, IPAddress.Loopback)
            : material.CreateCertificateWithKey();
        using var publicCertificate = material.CreatePublicCertificate();
        var expectedFingerprint = pinnedFingerprintOverride ?? ComputeFingerprint(publicCertificate);
        var tokenStore = new TokenFileStore(HostLayout.TokenPath(dataDirectory));
        if (initialToken is not null)
            tokenStore.WriteAtomic(TokenHasher.CreateRecord(initialToken));

        var logs = new List<string>();
        var sampleCount = 0;
        var api = new StatsApi(
            "1.0.0",
            _ =>
            {
                Interlocked.Increment(ref sampleCount);
                return ValueTask.FromResult(Sample);
            },
            tokenStore.Read,
            message => logs.Add(message));
        var server = new HttpsApiServer(
            IPAddress.Loopback,
            0,
            certificate,
            api,
            message => logs.Add(message),
            keepAliveIdleTimeout: keepAliveIdleTimeout,
            maxRequestsPerConnection: maxRequestsPerConnection,
            maxConnectionLifetime: maxConnectionLifetime);
        await server.StartAsync();

        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(3),
        };
        handler.SslOptions.RemoteCertificateValidationCallback = (_, serverCertificate, _, _) =>
        {
            if (serverCertificate is null)
                return false;
            using var leaf = new X509Certificate2(serverCertificate);
            return MatchesPinnedServerCertificate(leaf, IPAddress.Loopback, expectedFingerprint);
        };

        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri($"https://127.0.0.1:{server.LocalEndPoint!.Port}"),
            Timeout = TimeSpan.FromSeconds(5),
        };
        return new ServerContext(dataDirectory, certificate, expectedFingerprint, tokenStore, server, client, logs, () => Volatile.Read(ref sampleCount));
    }

    private sealed class ServerContext : IAsyncDisposable
    {
        private readonly Func<int> _getSampleCount;

        public ServerContext(
            string dataDirectory,
            X509Certificate2 certificate,
            string expectedFingerprint,
            TokenFileStore tokenStore,
            HttpsApiServer server,
            HttpClient client,
            List<string> logs,
            Func<int> getSampleCount)
        {
            DataDirectory = dataDirectory;
            Certificate = certificate;
            ExpectedFingerprint = expectedFingerprint;
            TokenStore = tokenStore;
            Server = server;
            Client = client;
            Logs = logs;
            _getSampleCount = getSampleCount;
        }

        public string DataDirectory { get; }

        public X509Certificate2 Certificate { get; }

        public string ExpectedFingerprint { get; }

        public TokenFileStore TokenStore { get; }

        public HttpsApiServer Server { get; }

        public HttpClient Client { get; }

        public List<string> Logs { get; }

        public int Port => Server.LocalEndPoint!.Port;

        public int SampleCount => _getSampleCount();

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Server.DisposeAsync();
            Certificate.Dispose();
            try
            {
                Directory.Delete(DataDirectory, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
