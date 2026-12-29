namespace FlightGuide.Builds;

/// <summary>Says how far a long step is, once for every whole percent.</summary>
internal sealed class PercentReport(Action<int> report)
{
    private int lastShown = -1;

    /// <param name="share">From 0 to 1.</param>
    public void Update(double share)
    {
        var percent = (int)(share * 100);
        if (percent > lastShown)
        {
            lastShown = percent;
            report(percent);
        }
    }
}
