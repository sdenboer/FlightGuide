namespace FlightGuide.Core.Services.App;

/// <summary>What came of choosing a key.</summary>
/// <param name="Key">The key now set (empty: none).</param>
/// <param name="Refused">Why the key you pressed was not taken, or null.</param>
public sealed record KeyAnswer(string Key, string? Refused = null);
