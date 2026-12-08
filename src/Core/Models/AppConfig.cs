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

    public double CardWidth { get; set; } = 320.0;

    public bool MonitoringEnabled { get; set; } = true;
}

public sealed class ScrollFaderOptions
{
    public string Type { get; set; } = "CC";
    public int Channel { get; set; } = -1;
    public int Control { get; set; }
    public string TrackId { get; set; } = "";
    public double Speed { get; set; } = 1.0;
}

public sealed class TrackOptions : INotifyPropertyChanged
{
    private string _id = "";
    private string _name = "";
    private string _file = "";
    private bool _loop;
    private double _defaultVolume = 1.0;

    public string Id
    {
        get => _id;
        set { if (_id == value) return; _id = value; OnPropertyChanged(); }
    }

    public string Name
    {
        get => _name;
        set { if (_name == value) return; _name = value; OnPropertyChanged(); }
    }

    public string File
    {
        get => _file;
        set { if (_file == value) return; _file = value; OnPropertyChanged(); }
    }

    public bool Loop
    {
        get => _loop;
        set { if (_loop == value) return; _loop = value; OnPropertyChanged(); }
    }

    public double DefaultVolume
    {
        get => _defaultVolume;
        set { if (Math.Abs(_defaultVolume - value) < 0.00001) return; _defaultVolume = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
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
