using System.Globalization;

namespace FlightGuide.Core.Domain.Geography;

/// <summary>Numbers as the notes write them, whatever the language of the PC.</summary>
internal static class NoteNumbers
{
    /// <summary>Heights in feet, to the nearest ten.</summary>
    public static double ToTens(double value) => Math.Round(value / 10) * 10;

    public static string OneDecimal(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
}
