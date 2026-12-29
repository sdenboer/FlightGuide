using System.Text;

namespace FlightGuide.Tests.Fakes;

/// <summary>A stream that makes each line only when it is read, like an answer that comes in over the web.</summary>
internal sealed class LinesAsTheyCome(IEnumerable<string> lines) : Stream
{
    private readonly IEnumerator<string> lines = lines.GetEnumerator();
    private ReadOnlyMemory<byte> left;

    /// <summary>These lines, and then the connection is lost.</summary>
    public static LinesAsTheyCome ThenLost(params IEnumerable<string> lines) => new(LostAfter(lines));

    private static IEnumerable<string> LostAfter(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            yield return line;
        }

        throw new IOException("connection lost");
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (left.IsEmpty)
        {
            if (!lines.MoveNext())
            {
                return 0;
            }

            left = Encoding.UTF8.GetBytes(lines.Current + "\n");
        }

        var read = Math.Min(count, left.Length);
        left[..read].CopyTo(buffer.AsMemory(offset));
        left = left[read..];
        return read;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
