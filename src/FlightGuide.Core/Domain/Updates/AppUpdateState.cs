namespace FlightGuide.Core.Domain.Updates;

/// <summary>What is known about a newer FlightGuide.</summary>
/// <param name="NewVersion">"1.1.0". Null: this is the newest one, or it is not known yet.</param>
/// <param name="Percent">How far the download is, while <paramref name="IsRunning"/>.</param>
/// <param name="Error">What went wrong the last time.</param>
public sealed record AppUpdateState(string? NewVersion = null, bool IsRunning = false, int Percent = 0, string? Error = null);
