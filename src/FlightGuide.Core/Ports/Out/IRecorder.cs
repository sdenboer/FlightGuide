namespace FlightGuide.Core.Ports.Out;

/// <summary>Records the microphone while you hold the push-to-talk key.</summary>
public interface IRecorder
{
    /// <summary>Starts recording on this microphone (or part of its name; empty: the Windows default).</summary>
    void Start(string microphoneName);

    /// <summary>Stops and gives what was recorded: mono, 16 kHz, between -1 and 1.</summary>
    float[] Stop();
}
