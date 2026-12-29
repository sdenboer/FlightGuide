namespace FlightGuide.Core.Ports.Out;

/// <summary>The microphones that are connected.</summary>
public interface IMicrophones
{
    /// <summary>Names of the connected microphones, the Windows default one first.</summary>
    IReadOnlyList<string> Names();

    /// <summary>The microphone whose name contains this; the Windows default one when the name is empty or not found. Null: no microphone at all.</summary>
    IMicrophone? Find(string name);
}

public interface IMicrophone
{
    string Name { get; }

    /// <summary>The volume it was at when it was found, 0 to 1.</summary>
    double Volume { get; }

    /// <summary>Mutes it and turns its volume to zero (some headsets ignore Windows' mute switch), or gives it its volume back.</summary>
    void Silence(bool silent, double volumeWhenOpen);

    /// <summary>Muted and at volume zero.</summary>
    bool IsSilent { get; }

    /// <summary>Is this the same microphone as that one?</summary>
    bool IsSameAs(IMicrophone other);
}
