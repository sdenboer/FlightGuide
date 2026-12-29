using FlightGuide.Core.Ports.Out;
using FlightGuide.Core.Services.Logging;
using NAudio.CoreAudioApi;

namespace FlightGuide.Windows;

/// <summary>Records the microphone (Core Audio). NAudio 2.x, because the voice (KokoroSharp) plays with that version.</summary>
internal sealed class WindowsRecorder(ActivityLog log) : IRecorder
{
    private Recording? recording;

    public void Start(string microphoneName)
    {
        using var devices = new MMDeviceEnumerator();
        var microphones = devices.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active).ToList();
        var named = microphones.FirstOrDefault(device => microphoneName.Length > 0
            && device.FriendlyName.Contains(microphoneName, StringComparison.OrdinalIgnoreCase));
        var chosen = named ?? devices.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console);
        var isMissing = named is null && microphoneName.Length > 0;

        var capture = new WasapiCapture(chosen);
        log.Detail($"microphone: {chosen.FriendlyName}, {capture.WaveFormat.SampleRate} Hz, {capture.WaveFormat.Channels} channel(s)"
            + (isMissing ? $"; \"{microphoneName}\" is not connected, so this is the Windows default" : ""));
        recording = new Recording(capture);
        recording.Start();
    }

    public float[] Stop()
    {
        var finished = recording;
        recording = null;
        return finished?.Stop() ?? [];
    }
}
