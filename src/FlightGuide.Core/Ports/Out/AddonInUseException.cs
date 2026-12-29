namespace FlightGuide.Core.Ports.Out;

/// <summary>The running sim is using the add-on, so it cannot be changed now.</summary>
public sealed class AddonInUseException(Exception cause) : Exception("The sim is using the add-on.", cause);
