using System.Net;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Downloads;

public sealed class DownloadedFileTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-download");

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public async Task A_download_that_falls_silent_stops_and_keeps_what_came_in()
    {
        var path = Path.Combine(folder.FullName, "map");
        using var answer = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new SilentAfter("01234"u8.ToArray())) };

        var problem = await Assert.ThrowsAsync<TimeoutException>(() => DownloadedFile.SaveAsync(
            answer, path, reportEveryBytes: 100, _ => { }, CancellationToken.None, longestSilence: TimeSpan.FromMilliseconds(50)));

        Assert.StartsWith("The download stopped halfway", problem.Message);
        Assert.False(File.Exists(path));
        Assert.Equal("01234", File.ReadAllText(DownloadedFile.PartOf(path)));
    }

    [Fact]
    public async Task A_download_that_is_cancelled_is_not_called_a_lost_connection()
    {
        using var cancel = new CancellationTokenSource();
        using var answer = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new SilentAfter("01234"u8.ToArray())) };
        var save = DownloadedFile.SaveAsync(answer, Path.Combine(folder.FullName, "map"), reportEveryBytes: 1, _ => cancel.Cancel(), cancel.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => save);
    }
}
