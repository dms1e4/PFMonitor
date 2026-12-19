using System.Text;
using HomeCanvasPcStats.Core.Hosting;

namespace HomeCanvasPcStats.Tests;

public class HttpRequestParserTests
{
    private static bool Parse(string raw, out ApiRequest? request, out int errorStatus)
    {
        return HttpRequestParser.TryParse(Encoding.Latin1.GetBytes(raw), out request, out errorStatus);
    }

    [Fact]
    public void ParsesValidGetWithHeaders()
    {
        var ok = Parse(
            "GET /v1/stats HTTP/1.1\r\nHost: 192.168.1.213:8765\r\nAuthorization: Bearer abc.def-123\r\nX-Empty:\r\n",
            out var request,
            out var error);

        Assert.True(ok);
        Assert.Equal(0, error);
        Assert.NotNull(request);
        Assert.Equal("GET", request!.Method);
        Assert.Equal("/v1/stats", request.Target);
        Assert.Equal(3, request.Headers.Count);
        Assert.Equal("Host", request.Headers[0].Key);
        Assert.Equal("Bearer abc.def-123", request.Headers[1].Value);
        Assert.Equal(string.Empty, request.Headers[2].Value);
    }

    [Fact]
    public void ParsesQueryInTargetForRouterToReject()
    {
        Assert.True(Parse("GET /v1/stats?x=1 HTTP/1.1\r\nHost: pc\r\n", out var request, out _));
        Assert.Equal("/v1/stats?x=1", request!.Target);
    }

    [Fact]
    public void ParsesNonGetMethodForRouterToReturn405()
    {
        Assert.True(Parse("POST /v1/health HTTP/1.1\r\nContent-Length: 0\r\n", out var request, out _));
        Assert.Equal("POST", request!.Method);
    }

    [Theory]
    [InlineData("")]
    [InlineData("GET /v1/stats HTTP/1.1 extra")]
    [InlineData("GET  /v1/stats HTTP/1.1")]
    [InlineData("GET /v1/stats")]
    [InlineData("G@T /v1/stats HTTP/1.1")]
    [InlineData("GET v1/stats HTTP/1.1")]
    [InlineData("GET /v1/stats HTTP/1.0")]
    [InlineData("GET /v1/stats HTTP/2.0")]
    public void RejectsMalformedRequestLineOrUnsupportedVersion(string requestLine)
    {
        var ok = Parse(requestLine + "\r\nHost: pc\r\n", out var request, out var error);

        Assert.False(ok);
        Assert.Null(request);
        Assert.Equal(requestLine.Contains("HTTP/1.0", StringComparison.Ordinal) || requestLine.Contains("HTTP/2.0", StringComparison.Ordinal) ? 505 : 400, error);
    }

    [Fact]
    public void RejectsHeaderWithoutColonInvalidNameAndObsFold()
    {
        Assert.Equal(400, ParseError("GET / HTTP/1.1\r\nBroken\r\n"));
        Assert.Equal(400, ParseError("GET / HTTP/1.1\r\nBad Name: value\r\n"));
        Assert.Equal(400, ParseError("GET / HTTP/1.1\r\nBad(Name): value\r\n"));
        Assert.Equal(400, ParseError("GET / HTTP/1.1\r\nHost: pc\r\n folded\r\n"));
        Assert.Equal(400, ParseError("GET / HTTP/1.1\r\nHost: pc\r\n\r\n"));
    }

    [Fact]
    public void RejectsControlCharactersInHeaderValues()
    {
        Assert.Equal(400, ParseError("GET / HTTP/1.1\r\nX-Test: a\u0001b\r\n"));
        Assert.Equal(400, ParseError("GET / HTTP/1.1\r\nX-Test: a\u007Fb\r\n"));
        Assert.Equal(400, ParseError("GET / HTTP/1.1\r\nX-Test: valore-non-ascii-\u00E8\r\n"));
    }

    [Fact]
    public void RejectsBodiesAndTransferEncoding()
    {
        Assert.Equal(400, ParseError("POST / HTTP/1.1\r\nContent-Length: 1\r\n"));
        Assert.Equal(400, ParseError("POST / HTTP/1.1\r\nContent-Length: 0\r\nContent-Length: 0\r\n"));
        Assert.Equal(400, ParseError("POST / HTTP/1.1\r\nTransfer-Encoding: chunked\r\n"));
        Assert.Equal(400, ParseError("POST / HTTP/1.1\r\nTransfer-Encoding: identity\r\n"));
    }

    [Fact]
    public void EnforcesHeaderAndRequestLineLimits()
    {
        var manyHeaders = new StringBuilder("GET / HTTP/1.1\r\n");
        for (var i = 0; i < HttpRequestParser.MaxHeaders + 1; i++)
            manyHeaders.Append("X-H").Append(i).Append(": v\r\n");
        Assert.Equal(431, ParseError(manyHeaders.ToString()));

        var longLine = "GET /" + new string('a', HttpRequestParser.MaxRequestLineBytes) + " HTTP/1.1\r\n";
        Assert.Equal(414, ParseError(longLine));
    }

    private static int ParseError(string raw)
    {
        var ok = Parse(raw, out _, out var error);
        Assert.False(ok);
        return error;
    }
}
