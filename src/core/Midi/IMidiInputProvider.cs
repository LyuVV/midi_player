namespace MidiPlayer.Services;

public interface IMidiInputProvider : IDisposable
{
    event EventHandler<MidiMessage>? MessageReceived;

    event EventHandler? DeviceListChanged;

    event EventHandler<string>? ErrorOccurred;

    bool IsConnected { get; }

    string DeviceInfoText => string.Empty;

    int? BatteryLevel => null;

    event EventHandler? DeviceInfoChanged
    {
        add { }
        remove { }
    }

    IReadOnlyList<string> GetDeviceNames();

    Task ConnectAsync(string deviceName);

    void Disconnect();
}
