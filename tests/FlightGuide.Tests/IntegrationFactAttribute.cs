namespace FlightGuide.Tests;

/// <summary>
/// A test that needs the real thing (downloads, native libraries, a speech synthesizer). It runs only when
/// the environment variable FLIGHTGUIDE_INTEGRATION is set to 1, so the normal test run stays quick and offline.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("FLIGHTGUIDE_INTEGRATION") != "1")
        {
            Skip = "Set FLIGHTGUIDE_INTEGRATION=1 to run tests that need downloads and native libraries.";
        }
    }
}
