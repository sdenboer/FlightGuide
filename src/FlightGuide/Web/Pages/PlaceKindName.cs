namespace FlightGuide.Web.Pages;

/// <summary>What a place without a description is, from its type: "historic castle" is a Castle.</summary>
internal static class PlaceKindName
{
    private const string Unknown = "No description";

    private static readonly Dictionary<string, string> Names = new()
    {
        ["adm1st"] = "Region",
        ["adm2nd"] = "Municipality",
        ["adm3rd"] = "Municipality",
        ["city"] = "Town or village",
        ["edu"] = "School or university",
        ["isle"] = "Island",
        ["railwaystation"] = "Railway station",
        ["waterbody"] = "Water",
        // These say nothing about the place.
        ["article"] = Unknown,
        ["yes"] = Unknown,
        [""] = Unknown,
    };

    public static string Of(string? type)
    {
        var afterFirstWord = (type ?? "")[((type ?? "").IndexOf(' ') + 1)..];
        var kind = afterFirstWord.Split(':', ';')[0];
        return Names.GetValueOrDefault(kind) ?? char.ToUpperInvariant(kind[0]) + kind[1..];
    }
}
