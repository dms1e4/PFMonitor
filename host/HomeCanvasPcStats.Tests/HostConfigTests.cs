using HomeCanvasPcStats.Core.Hosting;

namespace HomeCanvasPcStats.Tests;

public class HostConfigTests
{
    [Theory]
    [InlineData("10.0.0.1")]
    [InlineData("10.255.255.254")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.254")]
    [InlineData("192.168.0.1")]
    [InlineData("192.168.1.213")]
    public void AcceptsPrivateIPv4(string address)
    {
        Assert.True(HostConfig.TryParsePrivateIPv4(address, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("127.0.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("169.254.1.1")]
    [InlineData("172.15.0.1")]
    [InlineData("172.32.0.1")]
    [InlineData("8.8.8.8")]
    [InlineData("192.169.1.1")]
    [InlineData("224.0.0.1")]
    [InlineData("192.168.001.1")]
    [InlineData("192.168.1")]
    [InlineData("192.168.1.1/24")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("localhost")]
    public void RejectsNonPrivateOrMalformedIPv4(string address)
    {
        Assert.False(HostConfig.TryParsePrivateIPv4(address, out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void RejectsInvalidPort(int port)
    {
        var config = new HostConfig("192.168.1.213", port);

        Assert.NotEmpty(config.Validate());
    }

    [Fact]
    public void SerializesAndParsesConfig()
    {
        var config = new HostConfig("192.168.1.213", 8765, TokenRequired: true);

        var json = HostConfigStore.Serialize(config);
        var parsed = HostConfigStore.Parse(json);

        Assert.Equal(config, parsed);
        Assert.Equal("{\"listenAddress\":\"192.168.1.213\",\"port\":8765,\"tokenRequired\":true}", json);

        var withoutToken = HostConfigStore.Parse("{\"listenAddress\":\"192.168.1.213\",\"port\":8765}");
        Assert.False(withoutToken.TokenRequired);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{not json")]
    [InlineData("{\"listenAddress\":\"192.168.1.213\"}")]
    [InlineData("{\"listenAddress\":\"192.168.1.213\",\"port\":\"8765\"}")]
    [InlineData("{\"listenAddress\":\"192.168.1.213\",\"port\":0}")]
    [InlineData("{\"listenAddress\":\"8.8.8.8\",\"port\":8765}")]
    [InlineData("{\"listenAddress\":\"127.0.0.1\",\"port\":8765}")]
    [InlineData("{\"listenAddress\":\"192.168.1.213\",\"port\":8765,\"tokenRequired\":\"yes\"}")]
    public void RejectsInvalidConfigJson(string json)
    {
        Assert.Throws<InvalidDataException>(() => HostConfigStore.Parse(json));
    }

    [Fact]
    public void LoadReadsConfigFromDataDirectoryAndFailsWhenMissing()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"pfmonitor-config-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(directory);
            Assert.Throws<InvalidDataException>(() => HostConfigStore.Load(directory));

            File.WriteAllText(HostLayout.ConfigPath(directory), HostConfigStore.Serialize(new HostConfig("10.1.2.3", 9443)));
            var config = HostConfigStore.Load(directory);

            Assert.Equal(new HostConfig("10.1.2.3", 9443), config);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
