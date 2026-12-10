using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Multimedia;
using Microsoft.Extensions.Logging;
using MidiPlayer.Services;

namespace MidiPlayer.Desktop.Services;

public sealed class DesktopMidiInputProvider : IMidiInputProvider
{
    private readonly ILogger<DesktopMidiInputProvider> _logger;
    private InputDevice? _device;

    public DesktopMidiInputProvider(ILogger<DesktopMidiInputProvider> logger)
    {
        _logger = logger;
        DevicesWatcher.Instance.DeviceAdded += OnDeviceListChanged;
        DevicesWatcher.Instance.DeviceRemoved += OnDeviceListChanged;
    }

    public event EventHandler<MidiMessage>? MessageReceived;

    public event EventHandler? DeviceListChanged;

    public event EventHandler<string>? ErrorOccurred;

    public bool IsConnected => _device is { IsEnabled: true };

    public string DeviceInfoText { get; private set; } = "No MIDI device connected";

    public int? BatteryLevel => null;

    public event EventHandler? DeviceInfoChanged;

    private void UpdateDeviceInfo(string text)
    {
        DeviceInfoText = text;
        DeviceInfoChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<string> GetDeviceNames()
    {
        try
        {
            var names = InputDevice.GetAll().Select(d => d.Name).ToList();
            foreach (var name in names)
                _logger.LogInformation("Found MIDI input device: {Name}", name);
            return names;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enumerate MIDI input devices");
            return [];
        }
    }

    public Task ConnectAsync(string deviceName)
    {
        Disconnect();

        var device = InputDevice.GetAll()
            .FirstOrDefault(d => string.Equals(d.Name, deviceName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"MIDI device '{deviceName}' was not found.");

        _device = device;
        _device.EventReceived += OnEventReceived;
        _device.ErrorOccurred += OnErrorOccurred;
        _device.StartEventsListening();
        _logger.LogInformation("Connected to MIDI input device '{Name}'", device.Name);
        UpdateDeviceInfo($"Name: {device.Name}\nTransport: Windows MIDI (WinMM)\nInput: ready");
        return Task.CompletedTask;
    }

    public void Disconnect()
    {
        if (_device is null)
            return;

        _device.StopEventsListening();
        _device.EventReceived -= OnEventReceived;
        _device.ErrorOccurred -= OnErrorOccurred;
        _device.Dispose();
        _device = null;
        UpdateDeviceInfo("No MIDI device connected");
    }

    public void Dispose()
    {
        Disconnect();
        DevicesWatcher.Instance.DeviceAdded -= OnDeviceListChanged;
        DevicesWatcher.Instance.DeviceRemoved -= OnDeviceListChanged;
    }

    private void OnDeviceListChanged(object? sender, DeviceAddedRemovedEventArgs e) =>
        DeviceListChanged?.Invoke(this, EventArgs.Empty);

    private void OnErrorOccurred(object? sender, ErrorOccurredEventArgs e)
    {
        _logger.LogError(e.Exception, "MIDI device error");
        ErrorOccurred?.Invoke(this, e.Exception.Message);
    }

    private void OnEventReceived(object? sender, MidiEventReceivedEventArgs e)
    {
        var message = e.Event switch
        {
            ControlChangeEvent cc => new MidiMessage(MidiMessageKind.ControlChange, cc.Channel, cc.ControlNumber, cc.ControlValue),
            PitchBendEvent pb => new MidiMessage(MidiMessageKind.PitchBend, pb.Channel, pb.PitchValue, 0),
            NoteOnEvent note => new MidiMessage(MidiMessageKind.NoteOn, note.Channel, note.NoteNumber, note.Velocity),
            NoteOffEvent note => new MidiMessage(MidiMessageKind.NoteOff, note.Channel, note.NoteNumber, 0),
            ProgramChangeEvent pc => new MidiMessage(MidiMessageKind.ProgramChange, pc.Channel, pc.ProgramNumber, 0),
            _ => null,
        };

        if (message is not null)
            MessageReceived?.Invoke(this, message);
    }
}
