namespace CryptoToolkit.Core;

public static class SafeFiles
{
    public const int BufferSize = 128 * 1024;

    public static FileStream OpenRead(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan);

    public static void Write(string path, bool overwrite, Action<Stream> write, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        var destination = Path.GetFullPath(path);
        if (File.Exists(destination) && (File.GetAttributes(destination) &
                (FileAttributes.ReadOnly | FileAttributes.ReparsePoint)) != 0)
            throw new IOException("Choose a writable file that is not a link.");
        var staging = Path.Combine(Path.GetDirectoryName(destination)!, $".cryptotoolkit-{Guid.NewGuid():N}.tmp");
        var created = false;
        try
        {
            using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize))
            {
                created = true;
                write(stream);
                cancellation.ThrowIfCancellationRequested();
                stream.Flush(flushToDisk: true);
            }
            cancellation.ThrowIfCancellationRequested();
            File.Move(staging, destination, overwrite);
            created = false;
        }
        finally
        {
            if (created && File.Exists(staging))
                File.Delete(staging);
        }
    }

    public static void ReadBlocks(Stream input, Action<byte[], int> consume, CancellationToken cancellation)
    {
        var buffer = new byte[BufferSize];
        try
        {
            while (true)
            {
                cancellation.ThrowIfCancellationRequested();
                var count = input.Read(buffer);
                if (count == 0)
                    break;
                consume(buffer, count);
            }
        }
        finally
        {
            ByteText.Clear(buffer);
        }
    }

    public static void Copy(Stream input, Stream output, CancellationToken cancellation) =>
        ReadBlocks(input, (buffer, count) => output.Write(buffer, 0, count), cancellation);
}
