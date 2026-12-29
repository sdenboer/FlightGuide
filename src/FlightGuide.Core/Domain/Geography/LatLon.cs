namespace FlightGuide.Core.Domain.Geography;

/// <summary>A spot on Earth, in degrees.</summary>
public readonly record struct LatLon(double Latitude, double Longitude)
{
    /// <summary>Five decimals is about a metre: as exact as the page needs it.</summary>
    private const int DecimalsOnThePage = 5;

    public LatLon Rounded() => new(Math.Round(Latitude, DecimalsOnThePage), Math.Round(Longitude, DecimalsOnThePage));
}

/// <summary>A rectangle on the map, in degrees.</summary>
public readonly record struct MapBox(double MinLatitude, double MaxLatitude, double MinLongitude, double MaxLongitude);

/// <summary>Where a feature comes closest to a straight line ahead of the plane. Sideways above zero means right of the line.</summary>
public readonly record struct PassingPoint(double AlongNm, double SidewaysNm);
