using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MidiPlayer.Models;

public sealed class AppConfig
{
    public int SchemaVersion { get; set; } = 1;

    public TrackOptions[] Tracks { get; set; } = [];
    public FaderOptions[] Faders { get; set; } = [];
    public FaderOptions[] MasterFaders { get; set; } = [];
    public NoteTriggerOptions[] NoteTriggers { get; set; } = [];

    public ScrollFaderOptions[] ScrollFaders { get; set; } = [];

    public Dictionary<string, bool> ExpandedSections { get; set; } = [];
}

public sealed class ScrollFaderOptions
{
    public string Type { get; set; } = "CC";
    public int Channel { get; set; } = -1;
    public int Control { get; set; }
    public string Action { get; set; } = "Next"; // Next | Previous
}

public sealed class TrackOptions
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string File { get; set; } = "";
    public bool Loop { get; set; }
    public double DefaultVolume { get; set; } = 1.0;
}

public sealed class FaderOptions : INotifyPropertyChanged
{
    private string _trackId = "";

    public string Type { get; set; } = "CC";
    public int Channel { get; set; } = -1;
    public int Control { get; set; }

    public string TrackId
    {
        get => _trackId;
        set
        {
            if (value is null)
                return;
            _trackId = value;
            OnPropertyChanged();
        }
    }

    public double MinVolume { get; set; } = 0.0;
    public double MaxVolume { get; set; } = 1.0;

    public void NotifyTrackId() => OnPropertyChanged(nameof(TrackId));

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class NoteTriggerOptions : INotifyPropertyChanged
{
    private string _trackId = "";

    public string Type { get; set; } = "Note";
    public int Channel { get; set; } = -1;
    public int Note { get; set; }
    public int Control { get; set; }

    public string TrackId
    {
        get => _trackId;
        set
        {
            if (value is null)
                return;
            _trackId = value;
            OnPropertyChanged();
        }
    }

    public string Action { get; set; } = "Toggle";

    public void NotifyTrackId() => OnPropertyChanged(nameof(TrackId));

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record FaderValueChangedEventArgs(string TrackId, double Value);

public sealed record NoteTriggeredEventArgs(NoteTriggerOptions Trigger, bool Pressed);

public sealed record MasterFaderValueChangedEventArgs(double Value);
