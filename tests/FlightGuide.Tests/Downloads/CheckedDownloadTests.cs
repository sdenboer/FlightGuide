using System.Net;
using System.Security.Cryptography;
using FlightGuide.Tests.Fakes;

namespace FlightGuide.Tests.Downloads;

public sealed class CheckedDownloadTests : IDisposable
{
    private static readonly byte[] Whole = "the whole model"u8.ToArray();
    private static readonly CheckedFile Online = new("https://example.com/model.bin", Whole.Length, Convert.ToHexStringLower(SHA256.HashData(Whole)));

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-download");
    private readonly List<long?> askedFrom = [];

    public void Dispose() => folder.Delete(recursive: true);

    private string Model => Path.Combine(folder.FullName, "model.bin");

    [Fact]
    public void A_download_that_stops_halfway_goes_on_where_it_was()
    {
        var problem = Assert.Throws<InvalidOperationException>(() => Save(_ => new StreamContent(new SilentAfter(Whole[..4]))));
        Assert.Contains("The connection was lost", problem.Message);
        Assert.False(File.Exists(Model));

        Save(from => new ByteArrayContent(Whole[from..]));

        Assert.Equal([null, 4], askedFrom);
        Assert.Equal(Whole, File.ReadAllBytes(Model));
        Assert.Equal([Model], Directory.GetFiles(folder.FullName));
    }

    [Fact]
    public void A_damaged_download_is_thrown_away_and_the_next_try_starts_over()
    {
        var problem = Assert.Throws<InvalidOperationException>(() => Save(_ => new ByteArrayContent(new byte[Whole.Length])));
        Assert.Contains("damaged", problem.Message);
        Assert.Empty(Directory.GetFiles(folder.FullName));

        Save(from => new ByteArrayContent(Whole[from..]));

        Assert.Equal([null, null], askedFrom);
        Assert.Equal(Whole, File.ReadAllBytes(Model));
    }

    private void Save(Func<int, HttpContent> answer)
    {
        using var http = new HttpClient(new FakeHttpHandler((request, _) =>
        {
            var from = request.Headers.Range?.Ranges.Single().From;
            askedFrom.Add(from);
            return new HttpResponseMessage(from is null ? HttpStatusCode.OK : HttpStatusCode.PartialContent) { Content = answer((int)(from ?? 0)) };
        }));
        new CheckedDownload(http, longestSilence: TimeSpan.FromMilliseconds(50)).Save(Online, Model, _ => { });
    }
}
