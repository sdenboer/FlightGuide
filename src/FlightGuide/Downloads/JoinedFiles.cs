namespace FlightGuide.Downloads;

/// <summary>Reads files one after the other, as if they were one.</summary>
internal sealed class JoinedFiles(IReadOnlyList<string> paths) : Stream
{
    private int next;
    private FileStream? current;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        while (true)
        {
            var read = current?.Read(buffer) ?? 0;
            if (read > 0 || next == paths.Count || buffer.Length == 0)
            {
                return read;
            }

            current?.Dispose();
            current = File.OpenRead(paths[next++]);
        }
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            current?.Dispose();
        }

        base.Dispose(disposing);
    }
}
