namespace FlightGuide.Core.Ports.Out;

/// <summary>No connection to the AI, or it was lost halfway through the answer.</summary>
public sealed class ChatNotReachableException(string api, Exception reason) : Exception($"{api} API not reachable: {reason.Message}", reason);
