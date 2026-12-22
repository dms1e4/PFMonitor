using System.Net;
using System.Net.Http;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using PFMonitor.Setup.Core;

namespace PFMonitor.Setup.Core.Tests;

public class PawnIoDownloadTests
{
    private sealed class TempDir : IDisposable
    {
        public TempDir()
        {
            Root = Path.Combine(Path.GetTempPath(), "pfmonitor-dl-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root))
                    Directory.Delete(Root, true);
            }
            catch
            {
                // Pulizia best effort.
            }
        }
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, HttpResponseMessage> _responder;

        public StubHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        public List<string> RequestUris { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestUris.Add(request.RequestUri!.AbsoluteUri);
            try
            {
                return Task.FromResult(_responder(request, RequestUris.Count));
            }
            catch (Exception ex)
            {
                return Task.FromException<HttpResponseMessage>(ex);
            }
        }
    }

    private sealed class RecordingProgress : IProgress<PawnIoDownloadProgress>
    {
        public List<PawnIoDownloadProgress> Values { get; } = new();

        public void Report(PawnIoDownloadProgress value) => Values.Add(value);
    }

    private sealed class UnknownLengthContent : HttpContent
    {
        private readonly byte[] _bytes;

        public UnknownLengthContent(byte[] bytes)
        {
            _bytes = bytes;
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => stream.WriteAsync(_bytes, 0, _bytes.Length);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private static byte[] SamplePayload() => Encoding.UTF8.GetBytes("contenuto-finto-pawnio-per-test-senza-rete");

    private static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static HttpResponseMessage Ok(byte[] payload)
    {
        var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static HttpResponseMessage Redirect(string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Found);
        response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return response;
    }

    [Fact]
    public void Policy_UrlFissoSoloHttpsGitHubEHostDiRedirectConsentiti()
    {
        Assert.Equal(
            "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe",
            PawnIoDownloadPolicy.OfficialDownloadUrl);
        Assert.Equal(PawnIoDownloadPolicy.OfficialDownloadUrl, PawnIoPolicy.OfficialDownloadUrl);
        Assert.Equal(3410960, PawnIoDownloadPolicy.ExpectedSizeBytes);
        Assert.Equal("1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032", PawnIoPolicy.ExpectedSha256);

        Assert.True(PawnIoDownloadPolicy.IsAllowedInitialUrl(PawnIoDownloadPolicy.OfficialDownloadUrl));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("http://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("https://github.com/namazso/PawnIO.Setup/releases/latest/download/PawnIO_setup.exe"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.1/PawnIO_setup.exe"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("https://github.com/namazso/PawnIO/releases/latest/download/PawnIO_setup.exe"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("https://evil.example/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe?x=1"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe#x"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("https://user@github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("https://github.com:8443/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/other.exe"));
        Assert.False(PawnIoDownloadPolicy.IsAllowedInitialUrl(""));

        Assert.True(PawnIoDownloadPolicy.IsAllowedRedirectUri(new Uri("https://release-assets.githubusercontent.com/github-production-release-asset/1?token=dummy")));
        Assert.True(PawnIoDownloadPolicy.IsAllowedRedirectUri(new Uri("https://objects.githubusercontent.com/asset")));
        Assert.True(PawnIoDownloadPolicy.IsAllowedRedirectUri(new Uri("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe")));
        Assert.False(PawnIoDownloadPolicy.IsAllowedRedirectUri(new Uri("http://release-assets.githubusercontent.com/asset")));
        Assert.False(PawnIoDownloadPolicy.IsAllowedRedirectUri(new Uri("https://evil.example/asset")));
        Assert.False(PawnIoDownloadPolicy.IsAllowedRedirectUri(new Uri("https://github.com.evil.example/asset")));
        Assert.False(PawnIoDownloadPolicy.IsAllowedRedirectUri(new Uri("https://user@release-assets.githubusercontent.com/asset")));
        Assert.False(PawnIoDownloadPolicy.IsAllowedRedirectUri(new Uri("https://release-assets.githubusercontent.com:8443/asset")));
        Assert.False(PawnIoDownloadPolicy.IsAllowedRedirectUri(null));
    }

    [Fact]
    public void Testi_ConsensoEsplicitoEIlCorsoDiSceltaDescrivonoDownloadSoloSuConsensoEVerifica()
    {
        var temp = PawnIoDownloadPolicy.BuildTempDestinationPath(@"C:\Temp\PFMonitorTest");
        Assert.Equal(Path.Combine(@"C:\Temp\PFMonitorTest", "PFMonitor-Setup", "PawnIO_setup-2.2.0.exe"), temp);
        var consent = PawnIoDownloadPolicy.BuildConsentText(temp);
        Assert.Contains(PawnIoDownloadPolicy.OfficialDownloadUrl, consent);
        Assert.Contains("consenso esplicito", consent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("NON", consent);
        Assert.Contains("hash SHA-256", consent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("versione file", consent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("firma Authenticode", consent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("seconda conferma esplicita separata", consent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("predefinita No", consent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Nessun artefatto PawnIO è incluso nel pacchetto", consent);
        Assert.Contains("HVCI", consent);

        var explanation = PawnIoPolicy.BuildExplanationText();
        Assert.Contains("solo dopo", explanation, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("consenso esplicito", explanation, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("nessun download automatico", explanation, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("non include l'artefatto", explanation, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("HVCI", explanation);
        Assert.Contains(PawnIoDownloadPolicy.OfficialDownloadUrl, PawnIoPolicy.BuildVerifiedDataText());
    }

    [Fact]
    public async Task Download_Diretto200_ScriveFileVerificaHashESegnalaAvanzamento()
    {
        var payload = SamplePayload();
        var sha = Sha256(payload);
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "sub", "PawnIO_setup-2.2.0.exe");
        var handler = new StubHandler((_, _) => Ok(payload));
        var downloader = new PawnIoDownloader(handler, sha, payload.LongLength);
        var progress = new RecordingProgress();

        var result = await downloader.DownloadAsync(destination, progress);

        Assert.True(result.Success, result.ProblemText);
        Assert.Equal(destination, result.FilePath);
        Assert.Equal(sha, result.Sha256);
        Assert.Equal(payload, File.ReadAllBytes(destination));
        Assert.False(File.Exists(destination + ".part"));
        Assert.Single(handler.RequestUris);
        Assert.Equal(PawnIoDownloadPolicy.OfficialDownloadUrl, handler.RequestUris[0]);
        Assert.NotEmpty(progress.Values);
        Assert.Equal(payload.LongLength, progress.Values[^1].BytesReceived);
        Assert.Equal(payload.LongLength, progress.Values[^1].TotalBytes);
        Assert.Empty(result.Problems);
    }

    [Fact]
    public async Task Download_SegueSoloRedirectConsentitoDiGitHub()
    {
        var payload = SamplePayload();
        var sha = Sha256(payload);
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "PawnIO_setup-2.2.0.exe");
        var redirectUri = "https://release-assets.githubusercontent.com/github-production-release-asset/1?token=dummy";
        var handler = new StubHandler((_, count) => count == 1 ? Redirect(redirectUri) : Ok(payload));
        var downloader = new PawnIoDownloader(handler, sha, payload.LongLength);

        var result = await downloader.DownloadAsync(destination);

        Assert.True(result.Success, result.ProblemText);
        Assert.Equal(2, handler.RequestUris.Count);
        Assert.Equal(PawnIoDownloadPolicy.OfficialDownloadUrl, handler.RequestUris[0]);
        Assert.Equal(redirectUri, handler.RequestUris[1]);
        Assert.Equal(payload, File.ReadAllBytes(destination));
    }

    [Fact]
    public async Task Download_RedirectNonConsentito_NonEffettuaLaSecondaRichiestaENonLasciaFile()
    {
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "PawnIO_setup-2.2.0.exe");
        var handler = new StubHandler((_, _) => Redirect("https://evil.example/PawnIO_setup.exe"));
        var downloader = new PawnIoDownloader(handler, new string('a', 64), 10);

        var result = await downloader.DownloadAsync(destination);

        Assert.False(result.Success);
        Assert.Contains("Redirect non consentito", result.ProblemText, StringComparison.OrdinalIgnoreCase);
        Assert.Single(handler.RequestUris);
        Assert.False(File.Exists(destination));
        Assert.False(File.Exists(destination + ".part"));
    }

    [Fact]
    public async Task Download_RedirectHttpERtroppiRedirect_Bloccati()
    {
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "PawnIO_setup-2.2.0.exe");
        var httpHandler = new StubHandler((_, _) => Redirect("http://release-assets.githubusercontent.com/asset"));
        var httpResult = await new PawnIoDownloader(httpHandler, new string('a', 64), 10).DownloadAsync(destination);
        Assert.False(httpResult.Success);
        Assert.Contains("Redirect non consentito", httpResult.ProblemText, StringComparison.OrdinalIgnoreCase);
        Assert.Single(httpHandler.RequestUris);
        Assert.False(File.Exists(destination));

        var loopHandler = new StubHandler((_, _) => Redirect("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe"));
        var loopResult = await new PawnIoDownloader(loopHandler, new string('a', 64), 10, maxRedirects: 2).DownloadAsync(destination);
        Assert.False(loopResult.Success);
        Assert.Contains("Troppi redirect", loopResult.ProblemText, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, loopHandler.RequestUris.Count);
        Assert.False(File.Exists(destination));
    }

    [Fact]
    public async Task Download_ErroriHttp404SonoChiariEAzionabili()
    {
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "PawnIO_setup-2.2.0.exe");
        File.WriteAllText(destination, "vecchio file da non riusare");
        var handler = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.NotFound));
        var result = await new PawnIoDownloader(handler, new string('a', 64), 10).DownloadAsync(destination);

        Assert.False(result.Success);
        Assert.Contains("HTTP 404", result.ProblemText);
        Assert.Contains("Sfoglia", result.ProblemText);
        Assert.Contains("fonte ufficiale", result.ProblemText, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(destination));
        Assert.False(File.Exists(destination + ".part"));
    }

    [Fact]
    public async Task Download_HashNonCorrispondente_EliminaIlFile()
    {
        var payload = SamplePayload();
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "PawnIO_setup-2.2.0.exe");
        var handler = new StubHandler((_, _) => Ok(payload));
        var result = await new PawnIoDownloader(handler, new string('0', 64), payload.LongLength).DownloadAsync(destination);

        Assert.False(result.Success);
        Assert.Contains("Hash SHA-256 non corrispondente", result.ProblemText);
        Assert.Contains("eliminato", result.ProblemText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("NON verrà eseguito", result.ProblemText);
        Assert.False(File.Exists(destination));
        Assert.False(File.Exists(destination + ".part"));
        Assert.Empty(Directory.GetFiles(temp.Root));
    }

    [Fact]
    public async Task Download_DimensioneNonCorrispondenteODichiarataTroppoGrande_Bloccata()
    {
        var payload = SamplePayload();
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "PawnIO_setup-2.2.0.exe");
        var handler = new StubHandler((_, _) => Ok(payload));
        var wrongLength = await new PawnIoDownloader(handler, Sha256(payload), payload.LongLength + 5).DownloadAsync(destination);
        Assert.False(wrongLength.Success);
        Assert.Contains("Dimensione file non corrispondente", wrongLength.ProblemText);
        Assert.False(File.Exists(destination));

        var hugeContent = new ByteArrayContent(payload);
        var hugeHandler = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = hugeContent });
        var tooBig = await new PawnIoDownloader(hugeHandler, Sha256(payload), 4, maxBytes: 8).DownloadAsync(destination);
        Assert.False(tooBig.Success);
        Assert.Contains("Dimensione dichiarata del file non valida", tooBig.ProblemText);
        Assert.False(File.Exists(destination));
    }

    [Fact]
    public async Task Download_LimiteStreamSenzaContentLength_InterrompeElimina()
    {
        var payload = SamplePayload();
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "PawnIO_setup-2.2.0.exe");
        var handler = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new UnknownLengthContent(payload) });
        var result = await new PawnIoDownloader(handler, Sha256(payload), payload.LongLength - 1, maxBytes: payload.LongLength).DownloadAsync(destination);
        Assert.False(result.Success);
        Assert.Contains("oltre il limite consentito", result.ProblemText);
        Assert.False(File.Exists(destination));
        Assert.False(File.Exists(destination + ".part"));
    }

    [Fact]
    public async Task Download_ErroriReteTlsETimeout_DannoMessaggiAzionabiliSenzaBypass()
    {
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "PawnIO_setup-2.2.0.exe");

        var tlsHandler = new StubHandler((_, _) => throw new HttpRequestException("handshake failed", new AuthenticationException("certificate")));
        var tlsResult = await new PawnIoDownloader(tlsHandler, new string('a', 64), 10).DownloadAsync(destination);
        Assert.False(tlsResult.Success);
        Assert.Contains("Errore TLS", tlsResult.ProblemText);
        Assert.Contains("non disabilita la verifica TLS", tlsResult.ProblemText);
        Assert.Contains("Sfoglia", tlsResult.ProblemText);
        Assert.False(File.Exists(destination));

        var netHandler = new StubHandler((_, _) => throw new HttpRequestException("name resolution failed"));
        var netResult = await new PawnIoDownloader(netHandler, new string('a', 64), 10).DownloadAsync(destination);
        Assert.False(netResult.Success);
        Assert.Contains("Errore di rete", netResult.ProblemText);
        Assert.Contains("connessione Internet", netResult.ProblemText);
        Assert.Contains("Sfoglia", netResult.ProblemText);

        var cancelHandler = new StubHandler((_, _) => throw new OperationCanceledException("timeout"));
        var cancelResult = await new PawnIoDownloader(cancelHandler, new string('a', 64), 10).DownloadAsync(destination);
        Assert.False(cancelResult.Success);
        Assert.Contains("timeout", cancelResult.ProblemText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Sfoglia", cancelResult.ProblemText);
        Assert.False(File.Exists(destination));
    }

    [Fact]
    public async Task Download_DestinazioneNonValidaOConfigurazioneLimitiNonValida_FallisceSenzaRete()
    {
        using var temp = new TempDir();
        var destination = Path.Combine(temp.Root, "PawnIO_setup-2.2.0.exe");
        var handler = new StubHandler((_, _) => Ok(SamplePayload()));
        var emptyDestination = await new PawnIoDownloader(handler).DownloadAsync(" ");
        Assert.False(emptyDestination.Success);
        Assert.Contains("Percorso di destinazione", emptyDestination.ProblemText);

        var invalidLimits = await new PawnIoDownloader(handler, maxBytes: 10).DownloadAsync(destination);
        Assert.False(invalidLimits.Success);
        Assert.Contains("Limiti di dimensione", invalidLimits.ProblemText);
        Assert.Empty(handler.RequestUris);
    }
}
