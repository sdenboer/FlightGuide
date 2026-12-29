namespace FlightGuide.Core.Ports.Out;

public interface IBeeper
{
    /// <summary>A short beep at this pitch.</summary>
    void Beep(int hertz);
}
