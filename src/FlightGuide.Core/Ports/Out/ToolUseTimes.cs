namespace FlightGuide.Core.Ports.Out;

/// <summary>Times as they are shown on the page, for example "16 Dec 10:38". Null: never.</summary>
public sealed record ToolUseTimes(string? Started, string? Used);
