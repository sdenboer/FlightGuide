using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Domain.Geography;
using FlightGuide.Core.Domain.Places;
using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Services.Guide;

/// <summary>The highest peaks visible ahead, from the cached list of distant peaks.</summary>
internal static class Skyline
{
    private const double RangeSlackNm = 5;
    private const double AngleSlackDegrees = 5;

    /// <param name="peaksHighestFirst">The distant peaks, highest first.</param>
    public static List<SkylinePeak> VisiblePeaks(FlightReading plane, IEnumerable<DistantPeak> peaksHighestFirst, GuideSettings settings)
    {
        var visible = new List<SkylinePeak>();
        foreach (var peak in peaksHighestFirst)
        {
            var seen = plane.See(peak.Location);
            var distanceNm = seen.DistanceNm;
            var isInView = distanceNm > settings.AroundNm && distanceNm <= settings.SkylineNm + RangeSlackNm
                           && seen.IsOffTheNose(settings.SkylineHalfAngleDegrees + AngleSlackDegrees)
                           && distanceNm <= EarthMath.HorizonNm(plane.AltitudeFeet) + EarthMath.HorizonNm(peak.ElevationFeet);
            if (isInView)
            {
                visible.Add(new SkylinePeak(
                    peak.Name,
                    (int)GuideBookNumbers.ToTens(peak.ElevationFeet),
                    (int)Math.Round(distanceNm),
                    seen.Clock,
                    seen.Side,
                    peak.HasWikipediaArticle ? true : null));
            }
        }

        return visible.Take(settings.SkylineShow).ToList();
    }
}
