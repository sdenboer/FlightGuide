using System.Reflection;
using System.Text.Json;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Data;

/// <summary>languages.json, part of the exe: the language of the local names in each country and in some provinces.</summary>
internal static class LanguagesFile
{
    private const string ResourceName = "FlightGuide.Data.languages.json";

    public static LocalLanguages Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)!;
        return JsonSerializer.Deserialize<LocalLanguages>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
}
