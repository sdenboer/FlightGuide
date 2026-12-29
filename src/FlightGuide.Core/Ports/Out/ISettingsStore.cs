using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Core.Ports.Out;

/// <summary>Your settings, which can change while the app runs.</summary>
public interface ISettingsStore
{
    GuideSettings Current { get; }

    /// <summary>What is wrong with your settings files, in words for the page. Empty: nothing.</summary>
    IReadOnlyList<string> Problems { get; }

    void Save(GuideSettings settings);
}
