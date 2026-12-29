namespace FlightGuide.Core.Ports.Out;

/// <summary>This part of the data (map, Wikipedia or borders) has not been built yet.</summary>
public sealed class DataNotBuiltException(string message) : Exception(message);
