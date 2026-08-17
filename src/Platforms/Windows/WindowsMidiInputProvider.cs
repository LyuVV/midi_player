using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Multimedia;
using Microsoft.Extensions.Logging;
using MidiPlayer.Services;

namespace MidiPlayer.Platforms.Windows;

public sealed class WindowsMidiInputProvider : IMidiInputProvider
{
    private readonly ILogger<WindowsMidiInputProvider> _logger;
    private InputDevice? _device;

    public WindowsMidiInputProvider(ILogger<WindowsMidiInputProvider> logger)
    {
        _logger = logger;
        DevicesWatcher.Instance.DeviceAdded += OnDeviceListChanged;
        DevicesWatcher.Instance.DeviceRemoved += OnDeviceListChanged;
    }

    public event EventHandler<MidiMessage>? MessageReceived;

    public event EventHandler? DeviceListChanged;

    public event EventHandler<string>? ErrorOccurred;

    public bool IsConnected => _device is { IsEnabled: true };

    public IReadOnlyList<string> GetDeviceNames()
    {
        try
        {
            return InputDevice.GetAll().Select(d => d.Name).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enumerate MIDI input devices");
            return [];
        }
    }

    public Task ConnectAsync(string deviceName)
    {
        Connect(deviceName);
        return Task.CompletedTask;
    }

    public void Connect(string deviceName)
    {
        Disconnect();

        var device = InputDevice.GetAll().FirstOrDefault(d => string.Equals(d.Name, deviceName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"MIDI device '{deviceName}' was not found.");

        _device = device;
        _device.EventReceived += OnEventReceived;
        _device.ErrorOccurred += OnErrorOccurred;
        _device.StartEventsListening();
        _logger.LogInformation("Connected to MIDI input device '{Name}'", device.Name);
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
        _logger.LogInformation("Disconnected from MIDI input device");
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
        DeviceListChanged?.Invoke(this, EventArgs.Empty);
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