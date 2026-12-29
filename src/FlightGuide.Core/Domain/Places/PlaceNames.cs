namespace FlightGuide.Core.Domain.Places;

public static class PlaceNames
{
    /// <summary>As you say it aloud: Wikipedia calls it "Brittany (administrative region)" when there is another Brittany.</summary>
    public static string WithoutNote(string name) => name.Split(" (")[0];

    /// <summary>For spotting duplicates: "Bee Hive (peak)", "Bee Hive" and "bee-hive" are the same name.</summary>
    public static string Simplify(string name)
    {
        return new string(WithoutNote(name).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    }
}
