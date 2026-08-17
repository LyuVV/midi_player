using Melanchall.DryWetMidi.Common;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Multimedia;
using Microsoft.Extensions.Logging;
using MidiPlayer.Models;

namespace MidiPlayer.Services;

public sealed class MidiService : IDisposable
{
    private readonly ILogger<MidiService> _logger;
    private AppConfig? _config;
    private InputDevice? _device;

    public MidiService(ILogger<MidiService> logger)
    {
        _logger = logger;
    }

    public event EventHandler<FaderValueChangedEventArgs>? FaderValueChanged;

    public event EventHandler<NoteTriggeredEventArgs>? NoteTriggered;

    public event EventHandler<MasterFaderValueChangedEventArgs>? MasterFaderValueChanged;

    public event EventHandler<string>? MidiEventObserved;

    public bool IsConnected => _device is { IsEnabled: true };

    public void Configure(AppConfig config)
    {
        _config = config;
    }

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

    public void Dispose() => Disconnect();

    private void OnErrorOccurred(object? sender, ErrorOccurredEventArgs e)
    {
        _logger.LogError(e.Exception, "MIDI device error");
    }

    private void OnEventReceived(object? sender, MidiEventReceivedEventArgs e)
    {
        var config = _config;
        var description = DescribeEvent(e.Event);
        MidiEventObserved?.Invoke(this, description);
        _logger.LogDebug("MIDI in: {Description}", description);

        if (config is null)
            return;

        switch (e.Event)
        {
            case ControlChangeEvent cc:
                foreach (var fader in FindFaders(config.Faders, cc.Channel, cc.ControlNumber))
                    FaderValueChanged?.Invoke(this, new FaderValueChangedEventArgs(fader.TrackId, cc.ControlValue / (double)SevenBitNumber.MaxValue));
                foreach (var fader in FindFaders(config.MasterFaders, cc.Channel, cc.ControlNumber))
                    MasterFaderValueChanged?.Invoke(this, new MasterFaderValueChangedEventArgs(cc.ControlValue / (double)SevenBitNumber.MaxValue));
                foreach (var trigger in FindCcTriggers(config, cc.Channel, cc.ControlNumber))
                    NoteTriggered?.Invoke(this, new NoteTriggeredEventArgs(trigger, cc.ControlValue > 0));
                break;

            case PitchBendEvent pb:
                foreach (var fader in FindPitchBendFaders(config.Faders, pb.Channel))
                    FaderValueChanged?.Invoke(this, new FaderValueChangedEventArgs(fader.TrackId, pb.PitchValue / (double)16383));
                foreach (var fader in FindPitchBendFaders(config.MasterFaders, pb.Channel))
                    MasterFaderValueChanged?.Invoke(this, new MasterFaderValueChangedEventArgs(pb.PitchValue / (double)16383));
                break;

            case NoteOnEvent note when note.Velocity > 0:
                foreach (var trigger in FindTriggers(config, note.Channel, note.NoteNumber))
                    NoteTriggered?.Invoke(this, new NoteTriggeredEventArgs(trigger, true));
                break;

            case NoteOnEvent note:
                foreach (var trigger in FindTriggers(config, note.Channel, note.NoteNumber))
                    NoteTriggered?.Invoke(this, new NoteTriggeredEventArgs(trigger, false));
                break;

            case NoteOffEvent note:
                foreach (var trigger in FindTriggers(config, note.Channel, note.NoteNumber))
                    NoteTriggered?.Invoke(this, new NoteTriggeredEventArgs(trigger, false));
                break;
        }
    }

    private static string DescribeEvent(MidiEvent midiEvent) =>
        midiEvent switch
        {
            ControlChangeEvent cc => $"CC {cc.ControlNumber} ch {cc.Channel} val {cc.ControlValue}",
            NoteOnEvent note when note.Velocity > 0 => $"NoteOn {note.NoteNumber} ch {note.Channel} vel {note.Velocity}",
            NoteOffEvent note => $"NoteOff {note.NoteNumber} ch {note.Channel}",
            ProgramChangeEvent pc => $"ProgramChange {pc.ProgramNumber} ch {pc.Channel}",
            PitchBendEvent pb => $"PitchBend ch {pb.Channel} val {pb.PitchValue}",
            _ => midiEvent.EventType.ToString(),
        };

    private static IEnumerable<FaderOptions> FindFaders(FaderOptions[] faders, FourBitNumber channel, SevenBitNumber controlNumber) =>
        faders.Where(fader =>
            fader.Type.Equals("CC", StringComparison.OrdinalIgnoreCase) &&
            (fader.Channel < 0 || fader.Channel == channel) &&
            fader.Control == controlNumber);

    private static IEnumerable<FaderOptions> FindPitchBendFaders(FaderOptions[] faders, FourBitNumber channel) =>
        faders.Where(fader =>
            fader.Type.Equals("PitchBend", StringComparison.OrdinalIgnoreCase) &&
            (fader.Channel < 0 || fader.Channel == channel));

    private static IEnumerable<NoteTriggerOptions> FindTriggers(AppConfig config, FourBitNumber channel, SevenBitNumber noteNumber) =>
        config.NoteTriggers.Where(trigger =>
            trigger.Type.Equals("Note", StringComparison.OrdinalIgnoreCase) &&
            (trigger.Channel < 0 || trigger.Channel == channel) &&
            trigger.Note == noteNumber);

    private static IEnumerable<NoteTriggerOptions> FindCcTriggers(AppConfig config, FourBitNumber channel, SevenBitNumber controlNumber) =>
        config.NoteTriggers.Where(trigger =>
            trigger.Type.Equals("CC", StringComparison.OrdinalIgnoreCase) &&
            (trigger.Channel < 0 || trigger.Channel == channel) &&
            trigger.Control == controlNumber);
}
