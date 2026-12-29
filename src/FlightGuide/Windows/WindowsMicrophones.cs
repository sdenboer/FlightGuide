using FlightGuide.Core.Ports.Out;
using NAudio.CoreAudioApi;

namespace FlightGuide.Windows;

/// <summary>The microphones of Windows (Core Audio).</summary>
internal sealed class WindowsMicrophones : IMicrophones
{
    public IReadOnlyList<string> Names() => Connected().Select(device => device.FriendlyName).ToList();

    public IMicrophone? Find(string name)
    {
        var connected = Connected();
        var wanted = connected.FirstOrDefault(device => name.Length > 0 && device.FriendlyName.Contains(name, StringComparison.OrdinalIgnoreCase));
        var chosen = wanted ?? connected.FirstOrDefault();
        return chosen is null ? null : new WindowsMicrophone(chosen);
    }

    /// <summary>The Windows default microphone first.</summary>
    private static List<MMDevice> Connected()
    {
        using var devices = new MMDeviceEnumerator();
        var all = devices.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active).ToList();
        var defaultId = devices.HasDefaultAudioEndpoint(DataFlow.Capture, Role.Console)
            ? devices.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console).ID
            : null;
        return all.OrderBy(device => device.ID != defaultId).ToList();
    }

    private sealed class WindowsMicrophone(MMDevice device) : IMicrophone
    {
        private const double SilentBelow = 0.01;

        public string Name => device.FriendlyName;

        public string Id => device.ID;

        public double Volume => device.AudioEndpointVolume.MasterVolumeLevelScalar;

        public bool IsSilent => device.AudioEndpointVolume.Mute && Volume < SilentBelow;

        public void Silence(bool silent, double volumeWhenOpen)
        {
            device.AudioEndpointVolume.Mute = silent;
            device.AudioEndpointVolume.MasterVolumeLevelScalar = silent ? 0f : (float)volumeWhenOpen;
        }

        public bool IsSameAs(IMicrophone other) => other is WindowsMicrophone mic && mic.Id == device.ID;
    }
}
