namespace FlightGuide.Core.Domain.Places;

/// <summary>The main picture of a Wikipedia article.</summary>
/// <param name="Image">The picture itself, as an address that a page can show without the internet: "data:image/jpeg;base64,...".</param>
/// <param name="Credit">Who made it and its licence, to show with the picture.</param>
public sealed record ArticlePicture(string Image, string Credit);
