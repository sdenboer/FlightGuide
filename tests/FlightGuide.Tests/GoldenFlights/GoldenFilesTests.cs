using System.Text.Json;
using FlightGuide.Core.Domain.Flight;

namespace FlightGuide.Tests.GoldenFlights;

public class GoldenFilesTests
{
    [Fact]
    public void Demo_flight_has_a_step_every_second_for_fifteen_minutes()
    {
        var steps = TestFiles.GoldenSteps("demo.jsonl").ToList();

        Assert.Equal(900, steps.Count);
        Assert.Equal(1.0, steps[1].GetProperty("t").GetDouble() - steps[0].GetProperty("t").GetDouble());
    }

    [Fact]
    public void Demo_flight_starts_over_Utrecht_heading_north_northeast()
    {
        var first = TestFiles.GoldenSteps("demo.jsonl").First();

        var sample = ReadSample(first.GetProperty("sample"));
        var snapshot = first.GetProperty("snapshot");

        Assert.InRange(sample.Latitude, 52.0, 52.1);
        Assert.Equal("ok", snapshot.GetProperty("status").GetString());
        Assert.Equal("north-northeast", snapshot.GetProperty("course_name").GetString());
    }

    [Fact]
    public void Fixture_databases_and_borders_are_there()
    {
        Assert.True(File.Exists(TestFiles.Fixture("map.sqlite")));
        Assert.True(File.Exists(TestFiles.Fixture("wiki.sqlite")));
        Assert.True(File.Exists(TestFiles.Fixture("regions.json")));
    }

    private static FlightReading ReadSample(JsonElement json) => new(
        Latitude: json.GetProperty("lat").GetDouble(),
        Longitude: json.GetProperty("lon").GetDouble(),
        AltitudeFeet: json.GetProperty("alt_ft").GetDouble(),
        HeightAboveGroundFeet: json.GetProperty("agl_ft").GetDouble(),
        HeadingDegrees: json.GetProperty("heading").GetDouble(),
        TrackDegrees: json.GetProperty("track").GetDouble(),
        SpeedKnots: json.GetProperty("speed_kt").GetDouble(),
        OnGround: json.GetProperty("on_ground").GetBoolean());
}
