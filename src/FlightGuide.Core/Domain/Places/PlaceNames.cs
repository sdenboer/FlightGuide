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

    /// <summary>By Wikidata number; when one of the two has no number, by the simple name.</summary>
    public static bool AreSamePlace(string name, string? wikidata, string otherName, string? otherWikidata) =>
        wikidata is not null && otherWikidata is not null ? wikidata == otherWikidata : Simplify(name) == Simplify(otherName);
}
