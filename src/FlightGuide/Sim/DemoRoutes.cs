namespace FlightGuide.Sim;

/// <summary>The demo flights: "--demo" is the low loop around Utrecht, "--demo 1" to "--demo 10" are in different kinds of areas.</summary>
internal static class DemoRoutes
{
    /// <summary>Nieuwegein, over the Dom tower, up the Vecht to Maarssen, past Kasteel de Haar and back via IJsselstein.</summary>
    public static DemoRoute Utrecht { get; } = new("Utrecht", SpeedKnots: 95, AltitudeFeet: 1200, HeightAboveGroundFeet: 1200,
    [
        new(52.0300, 5.0850), new(52.0907, 5.1214), new(52.1360, 5.0400),
        new(52.1210, 4.9910), new(52.0200, 5.0430), new(52.0300, 5.0850),
    ]);

    /// <summary>In order: the first one is "--demo 1".</summary>
    public static IReadOnlyList<DemoRoute> Numbered { get; } =
    [
        // Statue of Liberty, up the Hudson, George Washington Bridge, Central Park, Empire State Building, Brooklyn Bridge
        new("New York, a big city", SpeedKnots: 80, AltitudeFeet: 1500, HeightAboveGroundFeet: 1500,
        [
            new(40.6892, -74.0445), new(40.7650, -74.0030), new(40.8517, -73.9527), new(40.7829, -73.9654),
            new(40.7484, -73.9857), new(40.7061, -73.9969), new(40.6892, -74.0445),
        ]),

        // Luxor Temple, Karnak, down the Nile, Valley of the Kings, Medinet Habu, the Nile south of Luxor
        new("Luxor and the Nile, ruins in the desert", SpeedKnots: 80, AltitudeFeet: 1250, HeightAboveGroundFeet: 1000,
        [
            new(25.6995, 32.6391), new(25.7188, 32.6573), new(25.7900, 32.7100), new(25.7402, 32.6014),
            new(25.7197, 32.6006), new(25.6500, 32.6000), new(25.6995, 32.6391),
        ]),

        // Grand Canyon Village, Desert View, the Little Colorado, Point Imperial, Bright Angel Point, Powell Plateau
        new("Grand Canyon, a national park", SpeedKnots: 120, AltitudeFeet: 9500, HeightAboveGroundFeet: 2500,
        [
            new(36.0544, -112.1401), new(36.0440, -111.8260), new(36.1960, -111.8010), new(36.2790, -111.9780),
            new(36.1930, -112.0480), new(36.2900, -112.3900), new(36.0544, -112.1401),
        ]),

        // Interlaken, Lauterbrunnen, Mürren, Kleine Scheidegg, Grindelwald, Brienz
        new("Swiss Alps, high mountains and valleys", SpeedKnots: 120, AltitudeFeet: 9500, HeightAboveGroundFeet: 4500,
        [
            new(46.6863, 7.8632), new(46.5935, 7.9091), new(46.5590, 7.8920), new(46.5853, 7.9610),
            new(46.6242, 8.0414), new(46.7544, 8.0385), new(46.6863, 7.8632),
        ]),

        // Naples, Vesuvius, Pompeii, Salerno, Amalfi, Positano, Capri
        new("Naples and the Amalfi coast, a volcano by the sea", SpeedKnots: 180, AltitudeFeet: 5000, HeightAboveGroundFeet: 4000,
        [
            new(40.8359, 14.2488), new(40.8210, 14.4260), new(40.7497, 14.4869), new(40.6806, 14.7594),
            new(40.6340, 14.6027), new(40.6281, 14.4850), new(40.5507, 14.2426), new(40.8359, 14.2488),
        ]),

        // Bergen, Voss, Flåm, Sogndal, Balestrand, the mouth of the Sognefjord
        new("Norwegian fjords, few people and much water", SpeedKnots: 180, AltitudeFeet: 6500, HeightAboveGroundFeet: 4000,
        [
            new(60.3913, 5.3221), new(60.6280, 6.4150), new(60.8628, 7.1138), new(61.2296, 7.1006),
            new(61.2094, 6.5322), new(61.0900, 5.4000), new(60.3913, 5.3221),
        ]),

        // Honolulu, Diamond Head, Molokai (Kalaupapa), Maui (Lahaina, Kahului), Lanai, Pearl Harbor
        new("Hawaii, islands with sea between them", SpeedKnots: 240, AltitudeFeet: 7000, HeightAboveGroundFeet: 6000,
        [
            new(21.3069, -157.8583), new(21.2620, -157.8060), new(21.1890, -156.9820), new(20.8783, -156.6825),
            new(20.8893, -156.4729), new(20.8270, -156.9200), new(21.3649, -157.9500), new(21.3069, -157.8583),
        ]),

        // Cologne, Bonn, Koblenz, the Loreley, Rüdesheim, Mainz, Frankfurt, Limburg
        new("The Rhine, castles and cities along a river", SpeedKnots: 240, AltitudeFeet: 4500, HeightAboveGroundFeet: 3700,
        [
            new(50.9413, 6.9583), new(50.7374, 7.0982), new(50.3569, 7.5890), new(50.1394, 7.7290),
            new(49.9790, 7.9230), new(49.9929, 8.2473), new(50.1109, 8.6821), new(50.3836, 8.0503),
            new(50.9413, 6.9583),
        ]),

        // Kathmandu, Gaurishankar, Mount Everest, Lukla, Jiri
        new("The Himalayas, over the highest mountains", SpeedKnots: 300, AltitudeFeet: 31000, HeightAboveGroundFeet: 17000,
        [
            new(27.7172, 85.3240), new(27.9650, 86.3360), new(27.9881, 86.9250), new(27.6869, 86.7298),
            new(27.6300, 86.2300), new(27.7172, 85.3240),
        ]),

        // London, Canterbury, Dover, Calais, Amiens, Paris, Rouen, Brighton
        new("London to Paris and back, across the Channel", SpeedKnots: 300, AltitudeFeet: 15000, HeightAboveGroundFeet: 14700,
        [
            new(51.5007, -0.1246), new(51.2798, 1.0830), new(51.1290, 1.3210), new(50.9513, 1.8587),
            new(49.8941, 2.2958), new(48.8584, 2.2945), new(49.4431, 1.0993), new(50.8225, -0.1372),
            new(51.5007, -0.1246),
        ]),
    ];

    /// <summary>The route of "--demo" or "--demo 3", or null without --demo. A number that does not exist flies around Utrecht.</summary>
    public static DemoRoute? AskedFor(string[] arguments)
    {
        if (!arguments.Contains("--demo"))
        {
            return null;
        }

        var afterDemo = arguments.SkipWhile(argument => argument != "--demo").Skip(1).FirstOrDefault();
        var isNumbered = int.TryParse(afterDemo, out var number) && number >= 1 && number <= Numbered.Count;
        return isNumbered ? Numbered[number - 1] : Utrecht;
    }
}
