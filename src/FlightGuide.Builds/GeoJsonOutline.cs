using System.Text.Json;

namespace FlightGuide.Builds;

/// <summary>The polygons of one feature in a GeoJSON file, with their bounding box.</summary>
internal sealed class GeoJsonOutline
{
    private readonly List<JsonElement> polygons;
    private readonly double minLat = double.MaxValue, minLon = double.MaxValue, maxLat = double.MinValue, maxLon = double.MinValue;

    private GeoJsonOutline(List<JsonElement> polygons)
    {
        this.polygons = polygons;
        foreach (var point in polygons.Where(polygon => polygon.GetArrayLength() > 0).SelectMany(polygon => polygon[0].EnumerateArray()))
        {
            var (lon, lat) = (point[0].GetDouble(), point[1].GetDouble());
            (minLat, maxLat, minLon, maxLon) = (Math.Min(minLat, lat), Math.Max(maxLat, lat), Math.Min(minLon, lon), Math.Max(maxLon, lon));
        }
    }

    /// <summary>Null when the feature has no polygons.</summary>
    public static GeoJsonOutline? Of(JsonElement feature)
    {
        if (!feature.TryGetProperty("geometry", out var geometry) || geometry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var coordinates = geometry.GetProperty("coordinates");
        var hasMorePolygons = geometry.GetProperty("type").GetString() == "MultiPolygon";
        var outline = new GeoJsonOutline(hasMorePolygons ? [.. coordinates.EnumerateArray()] : [coordinates]);
        return outline.minLat > outline.maxLat ? null : outline;
    }

    /// <summary>To compare outlines with each other: the surface on the globe, in no particular unit.</summary>
    public double Size() => polygons.Sum(polygon => 2 * SizeOf(polygon[0]) - polygon.EnumerateArray().Sum(SizeOf));    // without the holes

    /// <summary>The bounding box, and the polygons with their rings as flat lists: lon, lat, lon, lat, ...</summary>
    public void WriteTo(Utf8JsonWriter writer)
    {
        writer.WriteNumber("minLat", minLat);
        writer.WriteNumber("minLon", minLon);
        writer.WriteNumber("maxLat", maxLat);
        writer.WriteNumber("maxLon", maxLon);
        writer.WriteStartArray("polygons");
        foreach (var polygon in polygons)
        {
            writer.WriteStartArray();
            foreach (var ring in polygon.EnumerateArray())
            {
                WriteRing(writer, ring);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteRing(Utf8JsonWriter writer, JsonElement ring)
    {
        writer.WriteStartArray();
        foreach (var point in ring.EnumerateArray())
        {
            writer.WriteNumberValue(point[0].GetDouble());
            writer.WriteNumberValue(point[1].GetDouble());
        }

        writer.WriteEndArray();
    }

    /// <summary>The usual sum over the sides of a ring on a globe; near the poles a degree of longitude counts for less.</summary>
    private static double SizeOf(JsonElement ring)
    {
        var points = ring.EnumerateArray().Select(point => (Lon: point[0].GetDouble(), Lat: double.DegreesToRadians(point[1].GetDouble()))).ToList();
        return Math.Abs(points.Zip(points.Skip(1), (from, to) => (to.Lon - from.Lon) * (Math.Sin(from.Lat) + Math.Sin(to.Lat))).Sum());
    }
}
