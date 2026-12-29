namespace FlightGuide;

/// <summary>
/// Copies a download that can take hours. The time limit of the client only counts until the answer begins, so a connection that is lost
/// without a word would otherwise keep the download waiting for ever.
/// </summary>
internal static class SteadyDownload
{
    private const int BufferBytes = 1024 * 1024;
    private static readonly TimeSpan LongestSilence = TimeSpan.FromMinutes(2);

    /// <summary>Throws a <see cref="TimeoutException"/> when nothing comes in for too long.</summary>
    /// <param name="longestSilence">Only a test has another one.</param>
    /// <param name="cameIn">Gets how many bytes were added, each time.</param>
    public static async Task CopyAsync(
        Stream download, Stream file, CancellationToken cancel, TimeSpan? longestSilence = null, Action<int>? cameIn = null)
    {
        var buffer = new byte[BufferBytes];
        int read;
        while ((read = await ReadAsync(download, buffer, longestSilence ?? LongestSilence, cancel)) > 0)
        {
            await file.WriteAsync(buffer.AsMemory(0, read), cancel);
            cameIn?.Invoke(read);
        }
    }

    private static async Task<int> ReadAsync(Stream download, Memory<byte> buffer, TimeSpan longestSilence, CancellationToken cancel)
    {
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        silence.CancelAfter(longestSilence);
        try
        {
            return await download.ReadAsync(buffer, silence.Token);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            throw new TimeoutException($"The download stopped halfway: nothing came in for {longestSilence.TotalSeconds:N0} seconds.");
        }
    }
}
