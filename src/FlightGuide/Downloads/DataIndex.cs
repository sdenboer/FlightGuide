using System.Text.Json;
using System.Text.Json.Serialization;
using FlightGuide.Core.Domain.Data;

namespace FlightGuide.Downloads;

/// <summary>data.json, beside the data files on GitHub: what there is. FlightGuide.Builds writes it and FlightGuide reads it.</summary>
/// <param name="Format">Goes up when an older FlightGuide cannot read the files any more.</param>
internal sealed record DataIndex(int Format, IReadOnlyList<PackedFile> Files)
{
    public const string FileName = "data.json";
    public const int CurrentFormat = 1;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static DataIndex Read(string json) => JsonSerializer.Deserialize<DataIndex>(json, Options)!;

    public string Write() => JsonSerializer.Serialize(this, Options);
}

/// <summary>One data file, packed with gzip and cut in parts, because GitHub takes no file of 2 GiB or more.</summary>
/// <param name="Bytes">The size of the unpacked file.</param>
internal sealed record PackedFile(DataKind Kind, string Built, long Bytes, IReadOnlyList<FilePart> Parts)
{
    [JsonIgnore]
    public long PackedBytes => Parts.Sum(part => part.Bytes);
}

internal sealed record FilePart(string Name, long Bytes, string Sha256);
