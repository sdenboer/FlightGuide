namespace FlightGuide.Tests.Fakes;

/// <summary>A connection that gives this and then nothing any more, without closing.</summary>
internal sealed class SilentAfter(byte[] start) : MemoryStream(start)
{
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (Position == Length)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        return Read(buffer.Span);
    }
}
