using System.Globalization;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;

namespace FlightGuide.Web.Pages;

/// <summary>How to get from the plane to a place, in words.</summary>
internal static class WayThere
{
    private const int LeastKnotsForMinutes = 30;
    private const double WholeMilesFrom = 10;

    /// <summary>
    /// "12 nm, 318°, 7 min": the distance, the magnetic heading to fly (true, marked T, when the sim gives no variation) and the minutes at
    /// your speed. Empty without a plane.
    /// </summary>
    public static string Text(FlightMap plane, double latitude, double longitude, ListWording? wording = null)
    {
        if (plane is not { Lat: { } planeLatitude, Lon: { } planeLongitude })
        {
            return "";
        }

        wording ??= ListWording.FlightPage;
        var from = new LatLon(planeLatitude, planeLongitude);
        var to = new LatLon(latitude, longitude);
        var miles = EarthMath.DistanceNm(from, to);
        var heading = (int)Math.Round((EarthMath.Bearing(from, to) - (plane.MagVar ?? 0) + 360) % 360);
        var headingText = $"{(heading == 0 ? 360 : heading):000}°{(plane.MagVar is null ? "T" : "")}";
        var minutes = plane.SpeedKt >= LeastKnotsForMinutes ? $"{Math.Max(1, (int)Math.Round(miles / plane.SpeedKt.Value * 60))} min" : "";
        var milesText = miles < WholeMilesFrom
            ? Math.Round(miles, 1).ToString(wording.ShortMiles, CultureInfo.InvariantCulture)
            : Math.Round(miles).ToString(CultureInfo.InvariantCulture);
        return Join(wording, $"{milesText} nm", headingText, minutes);
    }

    public static string Miles(double? miles) => miles is null ? "" : FormattableString.Invariant($"{miles} nm");

    public static string Join(params string[] parts) => Join(ListWording.FlightPage, parts);

    public static string Join(ListWording wording, params string[] parts) => string.Join(wording.Separator, parts.Where(part => part.Length > 0));
}
