using System.Diagnostics;
using System.Runtime.InteropServices;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;

namespace FlightGuide.Sim;

/// <summary>
/// Reads MSFS through SimConnect (SimConnect.dll of the MSFS SDK, called directly): the plane's position and speed, once a second.
/// Connects when MSFS is running, and again after it was closed.
/// </summary>
internal sealed class MsfsFlightSource(ActivityLog log) : IFlightSource, IDisposable
{
    private const uint DefinitionId = 1;
    private const uint RequestId = 1;
    private const uint UserAircraft = 0;
    private const double MinSpeedForTrackKnots = 3;

    /// <summary>
    /// The values of CAMERA STATE that you fly in: the cockpit, the chase view and the other views of your flight. Anything else is a menu,
    /// the world map or the like. After you leave a flight MSFS can keep sending the plane's last position, so the position cannot tell.
    /// </summary>
    private static readonly int[] FlightCameraStates = [2, 3, 4, 5, 6];

    /// <summary>MSFS does not always say that it closed. Data comes every second, so this long without any means it is gone.</summary>
    private static readonly TimeSpan SilentTooLong = TimeSpan.FromSeconds(10);

    /// <summary>The SimVars to ask for, in this order, with the units asked for explicitly.</summary>
    private static readonly (string Name, string Units)[] Variables =
    [
        ("PLANE LATITUDE", "Degrees"),
        ("PLANE LONGITUDE", "Degrees"),
        ("PLANE ALTITUDE", "Feet"),
        ("PLANE ALT ABOVE GROUND", "Feet"),
        ("PLANE HEADING DEGREES TRUE", "Degrees"),
        ("GPS GROUND TRUE TRACK", "Degrees"),
        ("GROUND VELOCITY", "Knots"),
        ("SIM ON GROUND", "Bool"),
        ("MAGVAR", "Degrees"),
        ("CAMERA STATE", "Enum"),
    ];

    /// <summary>What was asked, by the number that MSFS gives in an error about it.</summary>
    private readonly Dictionary<uint, string> asked = [];

    private nint connection;
    private double[]? latest;
    private long heardAt;

    public FlightReading ReadLatest()
    {
        if (connection == 0)
        {
            Connect();
        }

        ReceiveWhatArrived();
        if (Stopwatch.GetElapsedTime(heardAt) > SilentTooLong)
        {
            Disconnect();
            throw new SimNotAvailableException("MSFS stopped sending data");
        }

        if (latest is null)
        {
            throw new SimNotAvailableException("no data yet");
        }

        var cameraState = (int)latest[9];
        if (!IsFlightCamera(cameraState))
        {
            throw new SimNotAvailableException($"not in a flight, camera state {cameraState}");
        }

        return ToSample(latest);
    }

    public void Dispose() => Disconnect();

    internal static bool IsFlightCamera(int cameraState) => FlightCameraStates.Contains(cameraState);

    private void Connect()
    {
        if (Native.Open(out var opened, "FlightGuide", 0, 0, 0, 0) != 0)
        {
            throw new SimNotAvailableException("MSFS is not running");
        }

        connection = opened;
        asked.Clear();
        heardAt = Stopwatch.GetTimestamp();
        for (uint index = 0; index < Variables.Length; index++)
        {
            Native.AddToDataDefinition(connection, DefinitionId, Variables[index].Name, Variables[index].Units, Native.DataTypeFloat64, 0, index);
            RememberAsked($"{Variables[index].Name} in {Variables[index].Units}");
        }

        Native.RequestDataOnSimObject(connection, RequestId, DefinitionId, UserAircraft, Native.PeriodSecond, 0, 0, 0, 0);
        RememberAsked("the flight data every second");
    }

    private void RememberAsked(string what)
    {
        if (Native.GetLastSentPacketId(connection, out var number) == 0)
        {
            asked[number] = what;
        }
    }

    private void ReceiveWhatArrived()
    {
        while (Native.GetNextDispatch(connection, out var message, out _) == 0 && message != 0)
        {
            var kind = Marshal.ReadInt32(message, Native.KindOffset);
            if (kind == Native.MessageQuit)
            {
                Disconnect();
                throw new SimNotAvailableException("MSFS closed");
            }

            if (kind == Native.MessageError)
            {
                log.Failure("MSFS", ErrorText(message, asked));
            }

            if (kind == Native.MessageSimObjectData)
            {
                latest = ReadValues(message);
                heardAt = Stopwatch.GetTimestamp();
            }
        }
    }

    /// <summary>The number is a SIMCONNECT_EXCEPTION, explained in the documentation of the MSFS SDK.</summary>
    internal static string ErrorText(nint message, IReadOnlyDictionary<uint, string> asked)
    {
        var error = Marshal.ReadInt32(message, Native.ErrorOffset);
        var number = (uint)Marshal.ReadInt32(message, Native.ErrorAboutOffset);
        return $"SimConnect error {error}, asked for: {asked.GetValueOrDefault(number, "unknown")}";
    }

    private static double[] ReadValues(nint message)
    {
        var values = new double[Variables.Length];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(message, Native.DataOffset + (index * sizeof(double))));
        }

        return values;
    }

    private static FlightReading ToSample(double[] values)
    {
        var heading = Wrap(values[4]);
        var speed = values[6];
        var isStandingStill = speed < MinSpeedForTrackKnots;      // the track means nothing then
        return new FlightReading(
            Latitude: values[0], Longitude: values[1], AltitudeFeet: values[2], HeightAboveGroundFeet: values[3],
            HeadingDegrees: heading, TrackDegrees: isStandingStill ? heading : Wrap(values[5]),
            SpeedKnots: speed, OnGround: values[7] != 0) { MagneticVariationDegrees = values[8] };
    }

    private static double Wrap(double degrees) => ((degrees % 360) + 360) % 360;

    private void Disconnect()
    {
        if (connection != 0)
        {
            Native.Close(connection);
        }

        connection = 0;
        latest = null;
    }

    private static class Native
    {
        public const uint DataTypeFloat64 = 4;
        public const uint PeriodSecond = 4;
        public const int MessageError = 1;
        public const int MessageQuit = 3;
        public const int MessageSimObjectData = 8;

        /// <summary>SIMCONNECT_RECV: size, version, then the id of the kind of message.</summary>
        public const int KindOffset = 8;

        /// <summary>SIMCONNECT_RECV_EXCEPTION: the 12 bytes of SIMCONNECT_RECV, the error, and the number of what was asked.</summary>
        public const int ErrorOffset = 12;
        public const int ErrorAboutOffset = 16;

        /// <summary>SIMCONNECT_RECV_SIMOBJECT_DATA: the 12 bytes of SIMCONNECT_RECV and 7 numbers, then the values.</summary>
        public const int DataOffset = 40;

        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Open", CharSet = CharSet.Ansi)]
        public static extern int Open(out nint connection, string name, nint window, uint userEvent, nint eventHandle, uint configIndex);

        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Close")]
        public static extern int Close(nint connection);

        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToDataDefinition", CharSet = CharSet.Ansi)]
        public static extern int AddToDataDefinition(nint connection, uint definition, string name, string units, uint type, float epsilon, uint datumId);

        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestDataOnSimObject")]
        public static extern int RequestDataOnSimObject(
            nint connection, uint request, uint definition, uint objectId, uint period, uint flags, uint origin, uint interval, uint limit);

        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_GetLastSentPacketID")]
        public static extern int GetLastSentPacketId(nint connection, out uint number);

        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_GetNextDispatch")]
        public static extern int GetNextDispatch(nint connection, out nint message, out uint size);
    }
}
