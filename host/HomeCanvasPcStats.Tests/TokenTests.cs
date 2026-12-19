using System.Text;
using HomeCanvasPcStats.Core.Hosting;

namespace HomeCanvasPcStats.Tests;

public class TokenTests
{
    [Fact]
    public void GeneratesHighEntropyBase64UrlTokens()
    {
        var first = TokenHasher.GenerateToken();
        var second = TokenHasher.GenerateToken();

        Assert.Matches("^[A-Za-z0-9_-]{43}$", first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void HashRecordVerifiesOnlyTheOriginalToken()
    {
        var token = TokenHasher.GenerateToken();
        var record = TokenHasher.CreateRecord(token);

        Assert.Equal(TokenHasher.Algorithm, record.Algorithm);
        Assert.Equal(TokenHasher.SaltBytes, record.Salt.Length);
        Assert.Equal(TokenHasher.HashBytes, record.Hash.Length);
        Assert.True(TokenHasher.Verify(record, token));
        Assert.False(TokenHasher.Verify(record, token + "x"));
        Assert.False(TokenHasher.Verify(record, token[..^1]));
        Assert.False(TokenHasher.Verify(record, string.Empty));
        Assert.False(TokenHasher.Verify(record, null));
        Assert.False(TokenHasher.Verify(null, token));
    }

    [Fact]
    public void VerifyRejectsTamperedRecord()
    {
        var token = TokenHasher.GenerateToken();
        var record = TokenHasher.CreateRecord(token);

        Assert.False(TokenHasher.Verify(record with { Algorithm = "sha256" }, token));
        var badHash = (byte[])record.Hash.Clone();
        badHash[0] ^= 0xFF;
        Assert.False(TokenHasher.Verify(record with { Hash = badHash }, token));
        var badSalt = (byte[])record.Salt.Clone();
        badSalt[0] ^= 0xFF;
        Assert.False(TokenHasher.Verify(record with { Salt = badSalt }, token));
        Assert.False(TokenHasher.Verify(record with { Hash = [1, 2, 3] }, token));
    }

    [Fact]
    public void CodecRoundTripsAndNeverContainsPlaintextToken()
    {
        var token = TokenHasher.GenerateToken();
        var record = TokenHasher.CreateRecord(token);

        var json = TokenHashCodec.Serialize(record);
        var parsed = TokenHashCodec.Parse(json);

        Assert.Equal(TokenHasher.Algorithm, parsed.Algorithm);
        Assert.Equal(record.Salt, parsed.Salt);
        Assert.Equal(record.Hash, parsed.Hash);
        Assert.DoesNotContain(token, json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("not json")]
    [InlineData("{\"algorithm\":\"sha256-salted\"}")]
    [InlineData("{\"algorithm\":\"other\",\"salt\":\"AAAAAAAAAAAAAAAAAAAAAA==\",\"hash\":\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=\"}")]
    [InlineData("{\"algorithm\":\"sha256-salted\",\"salt\":\"AA==\",\"hash\":\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=\"}")]
    [InlineData("{\"algorithm\":\"sha256-salted\",\"salt\":\"AAAA\",\"hash\":\"AAAA\"}")]
    [InlineData("{\"algorithm\":\"sha256-salted\",\"salt\":\"***\",\"hash\":\"***\"}")]
    public void CodecRejectsMalformedRecords(string json)
    {
        Assert.Throws<InvalidDataException>(() => TokenHashCodec.Parse(json));
    }

    [Fact]
    public void FileStoreReturnsNullWhenTokenFileIsAbsent()
    {
        var directory = CreateTempDirectory();
        try
        {
            var store = new TokenFileStore(HostLayout.TokenPath(directory));

            Assert.Null(store.Read());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FileStoreWritesAtomicallyAndRotationInvalidatesOldToken()
    {
        var directory = CreateTempDirectory();
        try
        {
            var store = new TokenFileStore(HostLayout.TokenPath(directory));
            var firstToken = store.Rotate();
            var firstRecord = store.Read();

            Assert.NotNull(firstRecord);
            Assert.True(TokenHasher.Verify(firstRecord, firstToken));
            var raw = File.ReadAllText(store.FilePath, Encoding.UTF8);
            Assert.DoesNotContain(firstToken, raw, StringComparison.Ordinal);
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));

            using (var heldOpen = new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var secondToken = store.Rotate();
                Assert.NotEqual(firstToken, secondToken);

                var secondRecord = store.Read();
                Assert.NotNull(secondRecord);
                Assert.True(TokenHasher.Verify(secondRecord, secondToken));
                Assert.False(TokenHasher.Verify(secondRecord, firstToken));
                Assert.False(TokenHasher.Verify(firstRecord, secondToken));
                Assert.True(heldOpen.Length > 0);
            }

            Assert.Single(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FileStoreThrowsOnCorruptTokenFile()
    {
        var directory = CreateTempDirectory();
        try
        {
            var store = new TokenFileStore(HostLayout.TokenPath(directory));
            File.WriteAllText(store.FilePath, "{corrupt");

            Assert.Throws<InvalidDataException>(() => store.Read());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"pfmonitor-token-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
