using System.Security.Cryptography;
using FlightGuide.Downloads;

namespace FlightGuide.Builds.Publishing;

/// <summary>Writes one long stream as several files of at most so many bytes.</summary>
internal sealed class PartsWriter(string folder, string name, long mostBytes) : Stream
{
    private readonly List<FilePart> parts = [];
    private FileStream? current;
    private IncrementalHash? hash;

    /// <summary>All the parts, once this is disposed.</summary>
    public IReadOnlyList<FilePart> Parts => parts;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> bytes)
    {
        while (bytes.Length > 0)
        {
            if (current is null || current.Length == mostBytes)
            {
                StartNextPart();
            }

            var now = bytes[..(int)Math.Min(bytes.Length, mostBytes - current!.Length)];
            current.Write(now);
            hash!.AppendData(now);
            bytes = bytes[now.Length..];
        }
    }

    public override void Flush() => current?.Flush();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            FinishPart();
        }

        base.Dispose(disposing);
    }

    private void StartNextPart()
    {
        FinishPart();
        current = File.Create(Path.Combine(folder, $"{name}.part{parts.Count + 1}"));
        hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    }

    private void FinishPart()
    {
        if (current is null)
        {
            return;
        }

        parts.Add(new FilePart(Path.GetFileName(current.Name), current.Length, Convert.ToHexStringLower(hash!.GetHashAndReset())));
        current.Dispose();
        hash.Dispose();
        current = null;
    }
}
