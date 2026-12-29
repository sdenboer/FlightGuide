using FlightGuide.Builds;

namespace FlightGuide.Tests.Builds;

public sealed class CheckedReplacementTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flightguide-replacement-");
    private readonly List<string> said = [];

    private string Old => Path.Combine(folder.FullName, "map");

    private string New => Path.Combine(folder.FullName, "map.new");

    public void Dispose() => folder.Delete(recursive: true);

    [Theory]
    [InlineData(1000, 1200)]
    [InlineData(1000, 900)]
    [InlineData(99, 0)]                                      // too few to judge
    public void A_normal_change_replaces_the_old_file(int before, int now)
    {
        Replace(new() { ["castles"] = before }, new() { ["castles"] = now });

        Assert.Equal("new", File.ReadAllText(Old));
        Assert.Equal([$"  castles: {now:N0}, was {before:N0}"], said);
    }

    [Fact]
    public void The_old_file_stays_when_a_lot_of_one_kind_is_missing()
    {
        var problem = Assert.Throws<InvalidOperationException>(
            () => Replace(new() { ["castles"] = 1000, ["peaks"] = 50_000 }, new() { ["castles"] = 899, ["peaks"] = 60_000 }));

        Assert.Contains($"castles: 899, was {1000:N0}", problem.Message);
        Assert.Equal("old", File.ReadAllText(Old));
    }

    [Fact]
    public void A_filter_that_was_taken_away_is_no_loss()
    {
        Replace(new() { ["castles"] = 1000, ["farms"] = 1000 }, new() { ["castles"] = 1000 });

        Assert.Equal("new", File.ReadAllText(Old));
    }

    [Fact]
    public void The_first_file_has_nothing_to_compare_with()
    {
        File.WriteAllText(New, "new");

        CheckedReplacement.Replace(New, Old, _ => throw new InvalidOperationException("It compared."), said.Add);

        Assert.Equal("new", File.ReadAllText(Old));
    }

    private void Replace(Dictionary<string, long> before, Dictionary<string, long> now)
    {
        File.WriteAllText(Old, "old");
        File.WriteAllText(New, "new");
        CheckedReplacement.Replace(New, Old, path => path == Old ? before : now, said.Add);
    }
}
