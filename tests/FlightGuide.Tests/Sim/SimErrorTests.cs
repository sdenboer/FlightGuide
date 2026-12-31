using System.Runtime.InteropServices;
using FlightGuide.Sim;

namespace FlightGuide.Tests.Sim;

/// <summary>An error that MSFS sends when it refuses something, with bytes laid out as SIMCONNECT_RECV_EXCEPTION.</summary>
public class SimErrorTests
{
    private static readonly Dictionary<uint, string> Asked = new() { [4] = "PLANE LATITUDE in Degrees" };

    [Theory]
    [InlineData(4, "SimConnect error 7, asked for: PLANE LATITUDE in Degrees")]
    [InlineData(99, "SimConnect error 7, asked for: unknown")]
    public void It_says_the_number_and_what_was_asked(int about, string expected)
    {
        int[] message = [24, 5, 1, 7, about, 0];                      // size, version, kind, error, what it is about, which part of it
        var memory = Marshal.AllocHGlobal(message.Length * sizeof(int));
        try
        {
            Marshal.Copy(message, 0, memory, message.Length);

            Assert.Equal(expected, MsfsFlightSource.ErrorText(memory, Asked));
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }
}
