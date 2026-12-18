using HomeCanvasPcStats.Core;

namespace HomeCanvasPcStats.Tests;

public class StatsJsonTests
{
    private const string CompleteJson = """
        {
          "schema": 1,
          "host": "DESKTOP-PC",
          "time": "2026-12-16T22:30:00Z",
          "cpu": { "name": "AMD Ryzen 7 5800X", "usage": 12.4, "temp": 54.0 },
          "gpu": { "name": "NVIDIA GeForce RTX 4070", "usage": 33.0, "temp": 61.0, "tempKind": "core" },
          "issues": []
        }
        """;

    [Fact]
    public void ParsesCompleteSchema1Response()
    {
        var stats = StatsJson.Parse(CompleteJson);

        Assert.Equal(1, stats.Schema);
        Assert.Equal("DESKTOP-PC", stats.Host);
        Assert.Equal("2026-12-16T22:30:00Z", stats.Time);
        Assert.Equal(new CpuStats("AMD Ryzen 7 5800X", 12.4, 54.0), stats.Cpu);
        Assert.Equal(new GpuStats("NVIDIA GeForce RTX 4070", 33.0, 61.0, "core"), stats.Gpu);
        Assert.Empty(stats.Issues);
    }

    [Fact]
    public void ParsesCpuTempUnavailableLikeCurrentLowPrivilegeHost()
    {
        const string json = """
            {
              "schema": 1,
              "host": "SIMONE",
              "time": "2026-12-18T17:21:22Z",
              "cpu": { "name": "11th Gen Intel(R) Core(TM) i5-11400F @ 2.60GHz", "usage": 3.5, "temp": null },
              "gpu": { "name": "AMD Radeon RX 7600", "usage": 1.0, "temp": 35.0, "tempKind": "core" },
              "issues": ["cpu_temp_unavailable"]
            }
            """;

        var stats = StatsJson.Parse(json);

        Assert.Null(stats.Cpu.Temp);
        Assert.Equal(3.5, stats.Cpu.Usage);
        Assert.Equal(35.0, stats.Gpu.Temp);
        Assert.Equal(["cpu_temp_unavailable"], stats.Issues);
    }

    [Fact]
    public void ParsesAllNullMetricsWithAllIssues()
    {
        const string json = """
            {
              "schema": 1,
              "host": "DESKTOP-PC",
              "time": "2026-12-16T22:30:00Z",
              "cpu": { "name": null, "usage": null, "temp": null },
              "gpu": { "name": null, "usage": null, "temp": null, "tempKind": null },
              "issues": ["cpu_usage_unavailable", "cpu_temp_unavailable", "gpu_usage_unavailable", "gpu_temp_unavailable"]
            }
            """;

        var stats = StatsJson.Parse(json);

        Assert.Equal(new CpuStats(null, null, null), stats.Cpu);
        Assert.Equal(new GpuStats(null, null, null, null), stats.Gpu);
        Assert.Equal(4, stats.Issues.Count);
    }

    [Fact]
    public void MissingIssuesDefaultsToEmptyAndUnknownIssueCodesAreKept()
    {
        var withoutIssues = StatsJson.Parse("""
            {"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z",
             "cpu":{"name":null,"usage":0,"temp":-50},
             "gpu":{"name":null,"usage":100,"temp":200,"tempKind":"hotspot"}}
            """);
        Assert.Empty(withoutIssues.Issues);
        Assert.Equal(0, withoutIssues.Cpu.Usage);
        Assert.Equal(-50, withoutIssues.Cpu.Temp);
        Assert.Equal(100, withoutIssues.Gpu.Usage);
        Assert.Equal(200, withoutIssues.Gpu.Temp);
        Assert.Equal("hotspot", withoutIssues.Gpu.TempKind);

        var unknown = StatsJson.Parse("""
            {"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","future":true,
             "cpu":{"name":"CPU","usage":1,"temp":2,"extra":1},
             "gpu":{"name":"GPU","usage":3,"temp":4,"tempKind":"core"},
             "issues":["future_code"]}
            """);
        Assert.Equal(["future_code"], unknown.Issues);
    }

    [Fact]
    public void NullGpuTempNormalizesTempKindToNull()
    {
        var stats = StatsJson.Parse("""
            {"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z",
             "cpu":{"name":"CPU","usage":1,"temp":2},
             "gpu":{"name":"GPU","usage":null,"temp":null,"tempKind":"core"},
             "issues":["gpu_temp_unavailable"]}
            """);

        Assert.Null(stats.Gpu.Temp);
        Assert.Null(stats.Gpu.TempKind);
    }

    [Fact]
    public void PresentGpuTempRequiresTempKind()
    {
        const string json = """
            {"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z",
             "cpu":{"name":"CPU","usage":1,"temp":2},
             "gpu":{"name":"GPU","usage":3,"temp":40.0,"tempKind":null}}
            """;

        Assert.Throws<StatsFormatException>(() => StatsJson.Parse(json));
    }

    [Theory]
    [InlineData("""{"schema":2,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""", 2)]
    [InlineData("""{"schema":0,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""", 0)]
    public void UnsupportedSchemaIsReportedSeparately(string json, int schema)
    {
        var ex = Assert.Throws<UnsupportedSchemaException>(() => StatsJson.Parse(json));
        Assert.Equal(schema, ex.Schema);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"schema":"1","host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    [InlineData("""{"schema":1.5,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    [InlineData("""{"schema":true,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    public void MalformedBodiesAreRejected(string json)
    {
        Assert.Throws<StatsFormatException>(() => StatsJson.Parse(json));
    }

    [Fact]
    public void MissingRequiredPropertiesAreRejected()
    {
        var required = new (string Name, string Json)[]
        {
            ("host", """{"schema":1,"time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}"""),
            ("time", """{"schema":1,"host":"PC","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}"""),
            ("cpu", """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}"""),
            ("gpu", """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null}}"""),
            ("cpu.name", """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}"""),
            ("cpu.usage", """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}"""),
            ("cpu.temp", """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}"""),
            ("gpu.name", """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"usage":null,"temp":null,"tempKind":null}}"""),
            ("gpu.usage", """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"temp":null,"tempKind":null}}"""),
            ("gpu.temp", """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"tempKind":null}}"""),
            ("gpu.tempKind", """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null}}"""),
        };

        foreach (var (name, json) in required)
        {
            var ex = Record.Exception(() => StatsJson.Parse(json));
            Assert.True(ex is StatsFormatException, $"Expected StatsFormatException for missing {name}, got {ex?.GetType().Name ?? "none"}");
        }
    }

    [Theory]
    [InlineData("""{"schema":1,"host":123,"time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    [InlineData("""{"schema":1,"host":"PC","time":20261216,"cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    [InlineData("""{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":[],"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    [InlineData("""{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":5,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    [InlineData("""{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":"1","temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    [InlineData("""{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":"junction"}}""")]
    [InlineData("""{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":40,"tempKind":"hot"}}""")]
    [InlineData("""{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null},"issues":"none"}""")]
    [InlineData("""{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null},"issues":[1]}""")]
    public void WrongTypesAreRejected(string json)
    {
        Assert.Throws<StatsFormatException>(() => StatsJson.Parse(json));
    }

    [Theory]
    [InlineData("2026-12-16 22:30:00")]
    [InlineData("2026-12-16T22:30:00+01:00")]
    [InlineData("2026-12-16T22:30:00")]
    [InlineData("2026-13-40T22:30:00Z")]
    [InlineData("not-a-date")]
    public void InvalidTimeIsRejected(string time)
    {
        var json = $$$"""{"schema":1,"host":"PC","time":"{{{time}}}","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""";
        Assert.Throws<StatsFormatException>(() => StatsJson.Parse(json));
    }

    [Theory]
    [InlineData("""{"schema":1,"host":"","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    [InlineData("""{"schema":1,"host":"   ","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    [InlineData("""{"schema":1,"host":"0123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""")]
    public void InvalidHostIsRejected(string json)
    {
        Assert.Throws<StatsFormatException>(() => StatsJson.Parse(json));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    [InlineData(-1)]
    [InlineData(250)]
    public void UsageOutOfRangeIsRejected(double usage)
    {
        var json = $$$"""{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":{{{usage.ToString(System.Globalization.CultureInfo.InvariantCulture)}}},"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""";
        Assert.Throws<StatsFormatException>(() => StatsJson.Parse(json));
    }

    [Theory]
    [InlineData(-50.1)]
    [InlineData(200.1)]
    [InlineData(999)]
    public void TemperatureOutOfRangeIsRejected(double temp)
    {
        var json = $$$"""{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":{{{temp.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null}}""";
        Assert.Throws<StatsFormatException>(() => StatsJson.Parse(json));
    }

    [Fact]
    public void SerializesExplicitNullsAndRoundTrips()
    {
        var original = new StatsSnapshot(
            1,
            "SIMONE",
            "2026-12-18T17:21:22Z",
            new CpuStats("11th Gen Intel(R) Core(TM) i5-11400F @ 2.60GHz", 3.5, null),
            new GpuStats("AMD Radeon RX 7600", 1.0, 35.0, "core"),
            ["cpu_temp_unavailable"]);

        var json = StatsJson.Serialize(original);

        Assert.Contains("\"temp\":null", json);
        Assert.Contains("\"schema\":1", json);
        Assert.Contains("\"tempKind\":\"core\"", json);
        Assert.Contains("\"issues\":[\"cpu_temp_unavailable\"]", json);

        var parsed = StatsJson.Parse(json);
        Assert.Equal(original.Host, parsed.Host);
        Assert.Equal(original.Time, parsed.Time);
        Assert.Equal(original.Cpu, parsed.Cpu);
        Assert.Equal(original.Gpu, parsed.Gpu);
        Assert.Equal(original.Issues, parsed.Issues);
    }

    [Fact]
    public void SerializesAllNullsRoundTrip()
    {
        var original = new StatsSnapshot(
            1,
            "PC",
            "2026-12-16T22:30:00Z",
            new CpuStats(null, null, null),
            new GpuStats(null, null, null, null),
            []);

        var json = StatsJson.Serialize(original);
        Assert.Equal(
            """{"schema":1,"host":"PC","time":"2026-12-16T22:30:00Z","cpu":{"name":null,"usage":null,"temp":null},"gpu":{"name":null,"usage":null,"temp":null,"tempKind":null},"issues":[]}""",
            json);

        var parsed = StatsJson.Parse(json);
        Assert.Equal(new CpuStats(null, null, null), parsed.Cpu);
        Assert.Equal(new GpuStats(null, null, null, null), parsed.Gpu);
        Assert.Empty(parsed.Issues);
    }

    [Fact]
    public void SerializerRejectsInvalidSnapshots()
    {
        var cpu = new CpuStats("CPU", 1, 40);
        var gpu = new GpuStats("GPU", 1, 40, "core");
        Assert.Throws<UnsupportedSchemaException>(() => StatsJson.Serialize(new StatsSnapshot(2, "PC", "2026-12-16T22:30:00Z", cpu, gpu, [])));
        Assert.Throws<ArgumentException>(() => StatsJson.Serialize(new StatsSnapshot(1, "PC", "bad", cpu, gpu, [])));
        Assert.ThrowsAny<ArgumentException>(() => StatsJson.Serialize(new StatsSnapshot(1, "PC", "2026-12-16T22:30:00Z", new CpuStats("CPU", 101, 40), gpu, [])));
        Assert.Throws<ArgumentException>(() => StatsJson.Serialize(new StatsSnapshot(1, "PC", "2026-12-16T22:30:00Z", cpu, new GpuStats("GPU", 1, 40, null), [])));
        Assert.Throws<ArgumentException>(() => StatsJson.Serialize(new StatsSnapshot(1, "PC", "2026-12-16T22:30:00Z", cpu, new GpuStats("GPU", 1, null, "core"), [])));
    }
}

public class HealthJsonTests
{
    [Fact]
    public void ParsesAndSerializesHealth()
    {
        var health = HealthJson.Parse("""{"status":"ok","version":"0.1.0"}""");
        Assert.Equal(new HealthStatus("ok", "0.1.0"), health);
        Assert.Equal("""{"status":"ok","version":"0.1.0"}""", HealthJson.Serialize(health));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"status":"degraded","version":"0.1.0"}""")]
    [InlineData("""{"status":"ok","version":"1.0"}""")]
    [InlineData("""{"status":"ok"}""")]
    [InlineData("""{"status":"ok","version":1}""")]
    public void RejectsMalformedHealth(string json)
    {
        Assert.Throws<StatsFormatException>(() => HealthJson.Parse(json));
    }
}
