namespace MidiPlayer.Services;

public enum MidiMessageKind
{
    NoteOff,
    NoteOn,
    ControlChange,
    ProgramChange,
    PitchBend,
}

public sealed record MidiMessage(MidiMessageKind Kind, int Channel, int Value1, int Value2);

public interface IMidiInputProvider : IDisposable
{
    event EventHandler<MidiMessage>? MessageReceived;

    event EventHandler? DeviceListChanged;

    event EventHandler<string>? ErrorOccurred;

    bool IsConnected { get; }

    IReadOnlyList<string> GetDeviceNames();

    Task ConnectAsync(string deviceName);

    void Disconnect();
}