using NAudio.CoreAudioApi;

namespace MidiPlayer.Desktop.Services;

/// <summary>Controls the Windows system output volume (default render endpoint).</summary>
public sealed class SystemVolumeService : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private MMDevice? _device;

    private MMDevice Device => _device ??= _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

    public double Volume
    {
        get
        {
            try
            {
                return Device.AudioEndpointVolume.MasterVolumeLevelScalar;
            }
            catch
            {
                return 0.0;
            }
        }
        set
        {
            try
            {
                Device.AudioEndpointVolume.MasterVolumeLevelScalar = (float)Math.Clamp(value, 0.0, 1.0);
            }
            catch
            {
                // No active audio endpoint.
            }
        }
    }

    public void Dispose()
    {
        _device?.Dispose();
        _enumerator.Dispose();
    }
}
