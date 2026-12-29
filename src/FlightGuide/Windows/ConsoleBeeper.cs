using FlightGuide.Core.Ports.Out;

namespace FlightGuide.Windows;

internal sealed class ConsoleBeeper : IBeeper
{
    private const int BeepMilliseconds = 40;

    public void Beep(int hertz)
    {
        try
        {
            Console.Beep(hertz, BeepMilliseconds);
        }
        catch (Exception problem) when (problem is IOException or PlatformNotSupportedException)
        {
            // No sound device: the mic works without the click.
        }
    }
}
