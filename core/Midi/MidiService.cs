using Microsoft.Extensions.Logging;
using MidiPlayer.Models;

namespace MidiPlayer.Services;

public sealed class MidiService : IDisposable
{
    private readonly ILogger<MidiService> _logger;
    private readonly IMidiInputProvider _midiInputProvider;
    private AppConfig? _config;

    public MidiService(ILogger<MidiService> logger, IMidiInputProvider midiInputProvider)
    {
        _logger = logger;
        _midiInputProvider = midiInputProvider;
        _midiInputProvider.MessageReceived += OnMessageReceived;
        _midiInputProvider.DeviceListChanged += OnDeviceListChanged;
        _midiInputProvider.ErrorOccurred += OnErrorOccurred;
    }

    public event EventHandler<FaderValueChangedEventArgs>? FaderValueChanged;

    public event EventHandler<NoteTriggeredEventArgs>? NoteTriggered;

    public event EventHandler<MasterFaderValueChangedEventArgs>? MasterFaderValueChanged;

    public event EventHandler<MidiActivity>? ActivityObserved;

    public event EventHandler? DeviceListChanged;

    public bool IsConnected => _midiInputProvider.IsConnected;

    public MidiMessage? LastMessage { get; private set; }

    public string DeviceInfoText => _midiInputProvider.DeviceInfoText;

    public int? BatteryLevel => _midiInputProvider.BatteryLevel;

    public event EventHandler? DeviceInfoChanged
    {
        add => _midiInputProvider.DeviceInfoChanged += value;
        remove => _midiInputProvider.DeviceInfoChanged -= value;
    }

    public void Configure(AppConfig config)
    {
        _config = config;
    }

    public IReadOnlyList<string> GetDeviceNames() => _midiInputProvider.GetDeviceNames();

    public async Task ConnectAsync(string deviceName)
    {
        ActivityObserved?.Invoke(this, MidiActivity.ForInfo($"Connecting to '{deviceName}'..."));
        try
        {
            await _midiInputProvider.ConnectAsync(deviceName);
            _logger.LogInformation("Connected to MIDI input device '{Name}'", deviceName);
            ActivityObserved?.Invoke(this, MidiActivity.ForInfo($"Connected to '{deviceName}'."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to MIDI input device '{Name}'", deviceName);
            ActivityObserved?.Invoke(this, MidiActivity.ForError($"Connection to '{deviceName}' failed: {ex.Message}"));
            throw;
        }
    }

    /// <summary>Publishes a synthetic message for diagnostics (used by the debug tab).</summary>
    public void InjectTestMessage(MidiMessage message) =>
        ActivityObserved?.Invoke(this, MidiActivity.ForMessage(message));

    public void Disconnect()
    {
        _midiInputProvider.Disconnect();
        ActivityObserved?.Invoke(this, MidiActivity.ForInfo("Disconnected from MIDI device."));
    }

    public void Dispose()
    {
        _midiInputProvider.MessageReceived -= OnMessageReceived;
        _midiInputProvider.DeviceListChanged -= OnDeviceListChanged;
        _midiInputProvider.ErrorOccurred -= OnErrorOccurred;
        _midiInputProvider.Dispose();
    }

    private void OnErrorOccurred(object? sender, string message)
    {
        _logger.LogError("MIDI device error: {Message}", message);
        ActivityObserved?.Invoke(this, MidiActivity.ForError(message));
    }

    private void OnDeviceListChanged(object? sender, EventArgs e) =>
        DeviceListChanged?.Invoke(this, EventArgs.Empty);

    private void OnMessageReceived(object? sender, MidiMessage message)
    {
        var config = _config;
        var activity = MidiActivity.ForMessage(message);
        LastMessage = message;
        ActivityObserved?.Invoke(this, activity);
        _logger.LogDebug("MIDI in: {Description}", MidiMessageFormatter.DescribeShort(activity));

        if (config is null)
            return;

        switch (message.Kind)
        {
            case MidiMessageKind.ControlChange:
                foreach (var fader in FindFaders(config.Faders, message.Channel, message.Value1))
                    FaderValueChanged?.Invoke(this, new FaderValueChangedEventArgs(fader.TrackId, message.Value2 / (double)127));
                foreach (var fader in FindFaders(config.MasterFaders, message.Channel, message.Value1))
                    MasterFaderValueChanged?.Invoke(this, new MasterFaderValueChangedEventArgs(message.Value2 / (double)127));
                foreach (var trigger in FindCcTriggers(config, message.Channel, message.Value1))
                    NoteTriggered?.Invoke(this, new NoteTriggeredEventArgs(trigger, message.Value2 > 0));
                break;

            case MidiMessageKind.PitchBend:
                foreach (var fader in FindPitchBendFaders(config.Faders, message.Channel))
                    FaderValueChanged?.Invoke(this, new FaderValueChangedEventArgs(fader.TrackId, message.Value1 / (double)16383));
                foreach (var fader in FindPitchBendFaders(config.MasterFaders, message.Channel))
                    MasterFaderValueChanged?.Invoke(this, new MasterFaderValueChangedEventArgs(message.Value1 / (double)16383));
                break;

            case MidiMessageKind.NoteOn when message.Value2 > 0:
                foreach (var trigger in FindTriggers(config, message.Channel, message.Value1))
                    NoteTriggered?.Invoke(this, new NoteTriggeredEventArgs(trigger, true));
                break;

            case MidiMessageKind.NoteOn:
                foreach (var trigger in FindTriggers(config, message.Channel, message.Value1))
                    NoteTriggered?.Invoke(this, new NoteTriggeredEventArgs(trigger, false));
                break;

            case MidiMessageKind.NoteOff:
                foreach (var trigger in FindTriggers(config, message.Channel, message.Value1))
                    NoteTriggered?.Invoke(this, new NoteTriggeredEventArgs(trigger, false));
                break;
        }
    }

    private static IEnumerable<FaderOptions> FindFaders(FaderOptions[] faders, int channel, int controlNumber) =>
        faders.Where(fader =>
            fader.Type.Equals("CC", StringComparison.OrdinalIgnoreCase) &&
            (fader.Channel < 0 || fader.Channel == channel) &&
            fader.Control == controlNumber);

    private static IEnumerable<FaderOptions> FindPitchBendFaders(FaderOptions[] faders, int channel) =>
        faders.Where(fader =>
            fader.Type.Equals("PitchBend", StringComparison.OrdinalIgnoreCase) &&
            (fader.Channel < 0 || fader.Channel == channel));

    private static IEnumerable<NoteTriggerOptions> FindTriggers(AppConfig config, int channel, int noteNumber) =>
        config.NoteTriggers.Where(trigger =>
            trigger.Type.Equals("Note", StringComparison.OrdinalIgnoreCase) &&
            (trigger.Channel < 0 || trigger.Channel == channel) &&
            trigger.Note == noteNumber);

    private static IEnumerable<NoteTriggerOptions> FindCcTriggers(AppConfig config, int channel, int controlNumber) =>
        config.NoteTriggers.Where(trigger =>
            trigger.Type.Equals("CC", StringComparison.OrdinalIgnoreCase) &&
            (trigger.Channel < 0 || trigger.Channel == channel) &&
            trigger.Control == controlNumber);
}