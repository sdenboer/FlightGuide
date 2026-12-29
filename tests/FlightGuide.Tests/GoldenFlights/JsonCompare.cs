using System.Globalization;
using System.Text.Json.Nodes;

namespace FlightGuide.Tests.GoldenFlights;

/// <summary>Finds the differences between two JSON values, allowing small differences in numbers.</summary>
internal static class JsonCompare
{
    /// <summary>Numbers are in nautical miles, degrees or minutes; rounding at the last digit may differ.</summary>
    private const double NumberTolerance = 0.011;

    public static List<string> Differences(JsonNode? expected, JsonNode? actual, string path = "")
    {
        var differences = new List<string>();
        Compare(expected, actual, path, differences);
        return differences;
    }

    private static void Compare(JsonNode? expected, JsonNode? actual, string path, List<string> differences)
    {
        switch (expected, actual)
        {
            case (null, null):
                return;
            case (JsonObject expectedObject, JsonObject actualObject):
                CompareObjects(expectedObject, actualObject, path, differences);
                return;
            case (JsonArray expectedArray, JsonArray actualArray):
                CompareArrays(expectedArray, actualArray, path, differences);
                return;
            case (JsonValue expectedValue, JsonValue actualValue):
                CompareValues(expectedValue, actualValue, path, differences);
                return;
            default:
                differences.Add($"{path}: expected {Show(expected)}, got {Show(actual)}");
                return;
        }
    }

    private static void CompareObjects(JsonObject expected, JsonObject actual, string path, List<string> differences)
    {
        foreach (var (name, expectedValue) in expected)
        {
            if (!actual.TryGetPropertyValue(name, out var actualValue))
            {
                differences.Add($"{path}.{name}: missing, expected {Show(expectedValue)}");
                continue;
            }

            Compare(expectedValue, actualValue, $"{path}.{name}", differences);
        }

        differences.AddRange(actual.Where(property => !expected.ContainsKey(property.Key))
            .Select(property => $"{path}.{property.Key}: unexpected {Show(property.Value)}"));
    }

    private static void CompareArrays(JsonArray expected, JsonArray actual, string path, List<string> differences)
    {
        if (expected.Count != actual.Count)
        {
            differences.Add($"{path}: expected {expected.Count} items {Show(expected)}, got {actual.Count} {Show(actual)}");
            return;
        }

        for (var i = 0; i < expected.Count; i++)
        {
            Compare(expected[i], actual[i], $"{path}[{i}]", differences);
        }
    }

    private static void CompareValues(JsonValue expected, JsonValue actual, string path, List<string> differences)
    {
        var bothNumbers = expected.TryGetValue<double>(out var expectedNumber) && actual.TryGetValue<double>(out _);
        var isSame = bothNumbers
            ? Math.Abs(expectedNumber - actual.GetValue<double>()) <= NumberTolerance
            : Show(expected) == Show(actual);
        if (!isSame)
        {
            differences.Add($"{path}: expected {Show(expected)}, got {Show(actual)}");
        }
    }

    private static string Show(JsonNode? node) => node is null ? "null" : node.ToJsonString().ToString(CultureInfo.InvariantCulture);
}
