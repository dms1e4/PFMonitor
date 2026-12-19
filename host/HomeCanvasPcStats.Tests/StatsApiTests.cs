using System.Text;
using System.Text.Json;
using HomeCanvasPcStats.Core;
using HomeCanvasPcStats.Core.Hosting;

namespace HomeCanvasPcStats.Tests;

public class StatsApiTests
{
    private static readonly StatsSnapshot Sample = new(
        Schema: 1,
        Host: "TEST-PC",
        Time: "2026-12-19T12:00:00Z",
        Cpu: new CpuStats("Test CPU", 12.5, null),
        Gpu: new GpuStats("Test GPU", 34.0, 55.0, "core"),
        Issues: ["cpu_temp_unavailable"]);

    private static ApiRequest Request(
        string method = "GET",
        string target = "/v1/stats",
        params (string Name, string Value)[] headers)
    {
        var list = headers.Select(h => new KeyValuePair<string, string>(h.Name, h.Value)).ToList();
        return new ApiRequest(method, target, list);
    }

    private sealed class CountingSampler
    {
        public int Calls { get; private set; }

        public ValueTask<StatsSnapshot> GetSnapshot(CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult(Sample);
        }
    }

    private static StatsApi CreateApi(
        CountingSampler sampler,
        Func<TokenHashRecord?>? loadToken = null,
        List<string>? logs = null,
        Func<CancellationToken, ValueTask<StatsSnapshot>>? sampleOverride = null)
    {
        return new StatsApi(
            "1.2.3",
            sampleOverride ?? (cancellationToken => sampler.GetSnapshot(cancellationToken)),
            loadToken ?? (() => null),
            logs is null ? null : logs.Add);
    }

    [Fact]
    public async Task HealthReturnsVersionWithoutSamplingOrHardwareData()
    {
        var sampler = new CountingSampler();
        var api = CreateApi(sampler);

        var response = await api.HandleAsync(Request(target: "/v1/health"));

        Assert.Equal(200, response.StatusCode);
        Assert.Equal("{\"status\":\"ok\",\"version\":\"1.2.3\"}", Encoding.UTF8.GetString(response.Body));
        Assert.Equal(0, sampler.Calls);
        Assert.Contains(response.Headers, h => h.Key == "Content-Type" && h.Value == "application/json; charset=utf-8");
        Assert.Contains(response.Headers, h => h.Key == "Cache-Control" && h.Value == "no-store");
    }

    [Fact]
    public async Task StatsReturnsValidSchema1Json()
    {
        var sampler = new CountingSampler();
        var api = CreateApi(sampler);

        var response = await api.HandleAsync(Request());

        Assert.Equal(200, response.StatusCode);
        Assert.Equal(1, sampler.Calls);
        var parsed = StatsJson.Parse(Encoding.UTF8.GetString(response.Body));
        Assert.Equal(Sample.Schema, parsed.Schema);
        Assert.Equal(Sample.Host, parsed.Host);
        Assert.Equal(Sample.Time, parsed.Time);
        Assert.Equal(Sample.Cpu, parsed.Cpu);
        Assert.Equal(Sample.Gpu, parsed.Gpu);
        Assert.Equal(Sample.Issues, parsed.Issues);
    }

    [Fact]
    public async Task UnknownPathsQueriesAndMethodsAreRejected()
    {
        var sampler = new CountingSampler();
        var api = CreateApi(sampler);

        var notFound = await api.HandleAsync(Request(target: "/other"));
        Assert.Equal(404, notFound.StatusCode);
        Assert.Equal("{\"error\":\"not_found\"}", Encoding.UTF8.GetString(notFound.Body));

        Assert.Equal(404, (await api.HandleAsync(Request(target: "/v1/health?x=1"))).StatusCode);
        Assert.Equal(404, (await api.HandleAsync(Request(target: "/v1/stats/"))).StatusCode);

        foreach (var method in new[] { "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS" })
        {
            var response = await api.HandleAsync(Request(method, "/v1/stats"));
            Assert.Equal(405, response.StatusCode);
            Assert.Contains(response.Headers, h => h.Key == "Allow" && h.Value == "GET");
        }

        Assert.Equal(0, sampler.Calls);
    }

    [Fact]
    public async Task TokenProtectsBothEndpointsAndDoesNotSampleUnauthorizedStats()
    {
        var sampler = new CountingSampler();
        var token = TokenHasher.GenerateToken();
        var record = TokenHasher.CreateRecord(token);
        var api = CreateApi(sampler, () => record);

        foreach (var target in new[] { "/v1/health", "/v1/stats" })
        {
            var missing = await api.HandleAsync(Request(target: target));
            Assert.Equal(401, missing.StatusCode);
            Assert.Contains(missing.Headers, h => h.Key == "WWW-Authenticate" && h.Value == "Bearer");

            var wrong = await api.HandleAsync(Request(target: target, headers: ("Authorization", "Bearer wrong-token")));
            Assert.Equal(401, wrong.StatusCode);

            var basic = await api.HandleAsync(Request(target: target, headers: ("Authorization", "Basic dXNlcjpwYXNz")));
            Assert.Equal(401, basic.StatusCode);

            var duplicate = await api.HandleAsync(Request(
                target: target,
                headers: [("Authorization", "Bearer " + token), ("authorization", "Bearer " + token)]));
            Assert.Equal(401, duplicate.StatusCode);

            var valid = await api.HandleAsync(Request(target: target, headers: ("authorization", "Bearer " + token)));
            Assert.Equal(200, valid.StatusCode);
        }

        Assert.Equal(1, sampler.Calls);
    }

    [Fact]
    public async Task TokenIsReloadedForEachRequestSoRotationAppliesImmediately()
    {
        var sampler = new CountingSampler();
        var firstToken = TokenHasher.GenerateToken();
        var secondToken = TokenHasher.GenerateToken();
        var current = TokenHasher.CreateRecord(firstToken);
        var api = CreateApi(sampler, () => current);

        Assert.Equal(200, (await api.HandleAsync(Request(headers: ("Authorization", "Bearer " + firstToken)))).StatusCode);

        current = TokenHasher.CreateRecord(secondToken);

        Assert.Equal(401, (await api.HandleAsync(Request(headers: ("Authorization", "Bearer " + firstToken)))).StatusCode);
        Assert.Equal(200, (await api.HandleAsync(Request(headers: ("Authorization", "Bearer " + secondToken)))).StatusCode);
    }

    [Fact]
    public async Task TokenLoaderFailureFailsClosedWithoutLeakingSecrets()
    {
        var sampler = new CountingSampler();
        var logs = new List<string>();
        var api = CreateApi(sampler, () => throw new InvalidDataException("token=secret-value"), logs);
        var token = "super-secret-test-token";

        var response = await api.HandleAsync(Request(headers: ("Authorization", "Bearer " + token)));

        Assert.Equal(500, response.StatusCode);
        Assert.Equal(0, sampler.Calls);
        Assert.DoesNotContain(token, Encoding.UTF8.GetString(response.Body), StringComparison.Ordinal);
        Assert.DoesNotContain(logs, entry => entry.Contains(token, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, entry => entry.Contains("secret-value", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SamplingFailureReturnsGeneric500AndLogsNoToken()
    {
        var sampler = new CountingSampler();
        var logs = new List<string>();
        var token = "another-secret-test-token";
        var api = CreateApi(
            sampler,
            () => TokenHasher.CreateRecord(token),
            logs,
            _ => throw new InvalidOperationException("boom " + token));

        var response = await api.HandleAsync(Request(headers: ("Authorization", "Bearer " + token)));

        Assert.Equal(500, response.StatusCode);
        Assert.Equal("{\"error\":\"internal\"}", Encoding.UTF8.GetString(response.Body));
        Assert.Single(logs);
        Assert.DoesNotContain(token, logs[0], StringComparison.Ordinal);
        Assert.DoesNotContain(token, Encoding.UTF8.GetString(response.Body), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StatsJsonBodyIsValidJson()
    {
        var sampler = new CountingSampler();
        var api = CreateApi(sampler);

        var response = await api.HandleAsync(Request());

        using var document = JsonDocument.Parse(response.Body);
        Assert.Equal(1, document.RootElement.GetProperty("schema").GetInt32());
    }
}
