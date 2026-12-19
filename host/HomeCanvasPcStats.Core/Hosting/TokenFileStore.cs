using System.Text;

namespace HomeCanvasPcStats.Core.Hosting;

/// <summary>
/// Accesso al file <c>token.json</c>. La lettura avviene a ogni richiesta così
/// la rotazione atomica invalida subito il token precedente senza riavviare il servizio.
/// </summary>
public sealed class TokenFileStore
{
    public TokenFileStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (string.IsNullOrWhiteSpace(Path.GetDirectoryName(filePath)))
            throw new ArgumentException("Token file path must include a directory.", nameof(filePath));
        FilePath = filePath;
    }

    public string FilePath { get; }

    public TokenHashRecord? Read()
    {
        try
        {
            using var stream = new FileStream(
                FilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return TokenHashCodec.Parse(reader.ReadToEnd());
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            throw new InvalidDataException("Token file cannot be read.", ex);
        }
    }

    public void WriteAtomic(TokenHashRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var directory = Path.GetDirectoryName(FilePath)!;
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException("Token directory does not exist.");

        var bytes = Encoding.UTF8.GetBytes(TokenHashCodec.Serialize(record));
        var tempPath = Path.Combine(directory, $".{Path.GetFileName(FilePath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(FilePath))
                File.Replace(tempPath, FilePath, destinationBackupFileName: null);
            else
                File.Move(tempPath, FilePath);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (Exception)
                {
                    // Il file temporaneo verrà rimosso al prossimo tentativo.
                }
            }
        }
    }

    public string Rotate()
    {
        var token = TokenHasher.GenerateToken();
        WriteAtomic(TokenHasher.CreateRecord(token));
        return token;
    }
}
