using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using MidiPlayer.Models;
using MidiPlayer.Services;

namespace MidiPlayer.Desktop.ViewModels;

public sealed class SettingsViewModel : INotifyPropertyChanged
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly AppConfigLoader _configLoader;
    private readonly MidiService _midiService;
    private readonly MainViewModel _mainViewModel;
    private readonly IAppEnvironment _environment;
    private readonly Func<IClipboard?> _clipboardProvider;
    private readonly ILogger<SettingsViewModel> _logger;
    private bool _loading;
    private ScrollFaderOptions? _learningFader;
    private string? _learningSection;
    private string _activeProfile = "";
    private string _newProfileName = "";
    private string _editorText = "";
    private string _statusText = "";

    public SettingsViewModel(
        AppConfigLoader configLoader,
        MidiService midiService,
        MainViewModel mainViewModel,
        IAppEnvironment environment,
        Func<IClipboard?> clipboardProvider,
        ILogger<SettingsViewModel> logger)
    {
        _configLoader = configLoader;
        _midiService = midiService;
        _mainViewModel = mainViewModel;
        _midiService.ActivityObserved += OnActivityForLearn;
        _environment = environment;
        _clipboardProvider = clipboardProvider;
        _logger = logger;

        SaveCommand = new RelayCommand(() => _ = SaveAsync());
        CreateProfileCommand = new RelayCommand(() => _ = CreateProfileAsync());
        DeleteProfileCommand = new RelayCommand(() => _ = DeleteProfileAsync());
        OpenFolderCommand = new RelayCommand(OpenProfilesFolder);
        ExportCommand = new RelayCommand(() => _ = ExportAsync());
        ResetCommand = new RelayCommand(() => _ = ResetAsync());

        AddTrackCommand = new RelayCommand(AddTrack);
        AddFaderCommand = new RelayCommand(() => Faders.Add(new FaderOptions { Type = "CC", Channel = 0 }));
        AddMasterFaderCommand = new RelayCommand(() => MasterFaders.Add(new FaderOptions { Type = "PitchBend", Channel = 0 }));
        AddTriggerCommand = new RelayCommand(() =>
            NoteTriggers.Add(new NoteTriggerOptions { Type = "Note", Channel = 0, Note = 60, Action = "Toggle" }));
        AddScrollFaderCommand = new RelayCommand(() =>
            ScrollFaders.Add(new ScrollFaderOptions
            {
                Type = "CC",
                Channel = 0,
                Control = 0,
                TrackId = Tracks.FirstOrDefault()?.Id ?? "",
            }));

        RemoveTrackCommand = new ParameterRelayCommand(parameter =>
        {
            if (parameter is TrackOptions track)
                RemoveTrack(track);
        });
        RemoveFaderCommand = new ParameterRelayCommand(parameter =>
        {
            if (parameter is FaderOptions fader)
                Faders.Remove(fader);
        });
        RemoveMasterFaderCommand = new ParameterRelayCommand(parameter =>
        {
            if (parameter is FaderOptions fader)
                MasterFaders.Remove(fader);
        });
        RemoveTriggerCommand = new ParameterRelayCommand(parameter =>
        {
            if (parameter is NoteTriggerOptions trigger)
                NoteTriggers.Remove(trigger);
        });
        RemoveScrollFaderCommand = new ParameterRelayCommand(parameter =>
        {
            if (parameter is ScrollFaderOptions fader)
                ScrollFaders.Remove(fader);
        });
        ToggleFaderLearnCommand = new RelayCommand(() => ToggleLearn("Faders"));
        ToggleMasterFaderLearnCommand = new RelayCommand(() => ToggleLearn("MasterFaders"));
        ToggleTriggerLearnCommand = new RelayCommand(() => ToggleLearn("Triggers"));
        ToggleScrollFaderLearnCommand = new RelayCommand(() => ToggleLearn("ScrollFaders"));

        LearnSeekFaderCommand = new ParameterRelayCommand(parameter =>
        {
            if (parameter is not ScrollFaderOptions fader)
                return;
            _learningFader = fader;
            StatusText = "Rotate the encoder / move the fader to capture its CC code...";
        });
    }

    public ObservableCollection<string> ProfileNames { get; } = [];

    public ObservableCollection<TrackOptions> Tracks { get; } = [];
    public ObservableCollection<FaderOptions> Faders { get; } = [];
    public ObservableCollection<FaderOptions> MasterFaders { get; } = [];
    public ObservableCollection<NoteTriggerOptions> NoteTriggers { get; } = [];
    public ObservableCollection<ScrollFaderOptions> ScrollFaders { get; } = [];
    public ObservableCollection<string> TrackIds { get; } = [];

    public string[] FaderTypes { get; } = ["CC", "PitchBend"];
    public string[] TriggerTypes { get; } = ["Note", "CC"];
    public string[] Actions { get; } = ["Toggle", "Play", "Stop", "Hold"];

    private readonly Dictionary<string, bool> _expandedSections = new(StringComparer.Ordinal);

    public bool ProfilesExpanded { get => IsExpanded("Profiles"); set => SetExpanded("Profiles", value); }
    public bool TracksExpanded { get => IsExpanded("Tracks"); set => SetExpanded("Tracks", value); }
    public bool FadersExpanded { get => IsExpanded("Faders"); set => SetExpanded("Faders", value); }
    public bool MasterFadersExpanded { get => IsExpanded("MasterFaders"); set => SetExpanded("MasterFaders", value); }
    public bool TriggersExpanded { get => IsExpanded("Triggers"); set => SetExpanded("Triggers", value); }
    public bool ScrollFadersExpanded { get => IsExpanded("ScrollFaders"); set => SetExpanded("ScrollFaders", value); }

    private bool IsExpanded(string key) => _expandedSections.GetValueOrDefault(key, true);

    private void SetExpanded(string key, bool value)
    {
        if (_expandedSections.GetValueOrDefault(key, true) == value)
            return;
        _expandedSections[key] = value;
        _ = SaveExpandedSectionsAsync();
    }

    private async Task SaveExpandedSectionsAsync()
    {
        try
        {
            await _configLoader.SaveAsync(BuildConfigFromEditors());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist settings section state");
        }
    }

    public string ActiveProfile
    {
        get => _activeProfile;
        set
        {
            if (_loading || string.Equals(_activeProfile, value, StringComparison.Ordinal) || string.IsNullOrWhiteSpace(value))
                return;

            _activeProfile = value;
            OnPropertyChanged();
            _ = SwitchProfileAsync(value);
        }
    }

    public string NewProfileName
    {
        get => _newProfileName;
        set
        {
            _newProfileName = value;
            OnPropertyChanged();
        }
    }

    public string EditorText
    {
        get => _editorText;
        private set
        {
            _editorText = value;
            OnPropertyChanged();
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set
        {
            _statusText = value;
            OnPropertyChanged();
        }
    }

    public ICommand SaveCommand { get; }
    public ICommand CreateProfileCommand { get; }
    public ICommand DeleteProfileCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand ExportCommand { get; }
    public ICommand ResetCommand { get; }
    public ICommand AddTrackCommand { get; }
    public ICommand AddFaderCommand { get; }
    public ICommand AddMasterFaderCommand { get; }
    public ICommand AddTriggerCommand { get; }
    public ICommand RemoveTrackCommand { get; }
    public ICommand RemoveFaderCommand { get; }
    public ICommand RemoveMasterFaderCommand { get; }
    public ICommand RemoveTriggerCommand { get; }
    public ICommand AddScrollFaderCommand { get; }
    public ICommand RemoveScrollFaderCommand { get; }
    public ICommand LearnSeekFaderCommand { get; }
    public ICommand ToggleFaderLearnCommand { get; }
    public ICommand ToggleMasterFaderLearnCommand { get; }
    public ICommand ToggleTriggerLearnCommand { get; }
    public ICommand ToggleScrollFaderLearnCommand { get; }

    public bool IsFaderLearning => _learningSection == "Faders";
    public bool IsMasterFaderLearning => _learningSection == "MasterFaders";
    public bool IsTriggerLearning => _learningSection == "Triggers";
    public bool IsScrollFaderLearning => _learningSection == "ScrollFaders";

    public string FaderLearnButtonText => IsFaderLearning ? "⏹ Stop" : "🎯 Add from MIDI";
    public string MasterFaderLearnButtonText => IsMasterFaderLearning ? "⏹ Stop" : "🎯 Add from MIDI";
    public string TriggerLearnButtonText => IsTriggerLearning ? "⏹ Stop" : "🎯 Add from MIDI";
    public string ScrollFaderLearnButtonText => IsScrollFaderLearning ? "⏹ Stop" : "🎯 Add from MIDI";

    private void ToggleLearn(string section)
    {
        _learningSection = _learningSection == section ? null : section;
        _learningFader = null;
        StatusText = _learningSection is null
            ? "MIDI add mode stopped."
            : $"MIDI add mode: {section}. Press a button / move a control to add it.";
        OnPropertyChanged(nameof(IsFaderLearning));
        OnPropertyChanged(nameof(IsMasterFaderLearning));
        OnPropertyChanged(nameof(IsTriggerLearning));
        OnPropertyChanged(nameof(IsScrollFaderLearning));
        OnPropertyChanged(nameof(FaderLearnButtonText));
        OnPropertyChanged(nameof(MasterFaderLearnButtonText));
        OnPropertyChanged(nameof(TriggerLearnButtonText));
        OnPropertyChanged(nameof(ScrollFaderLearnButtonText));
    }

    public async Task LoadAsync()
    {
        _loading = true;
        try
        {
            await RefreshProfileNamesAsync();
            _activeProfile = _configLoader.ActiveProfile;
            OnPropertyChanged(nameof(ActiveProfile));
            var config = await _configLoader.LoadAsync();
            LoadConfig(config);
            StatusText = $"Profile '{_activeProfile}'. Edit the entries below, then press Save and Apply.";
        }
        catch (Exception ex)
        {
            StatusText = $"Load failed: {ex.Message}";
            _logger.LogError(ex, "Failed to load settings");
        }
        finally
        {
            _loading = false;
        }
    }

    private void LoadConfig(AppConfig config)
    {
        Tracks.Clear();
        foreach (var track in config.Tracks)
            Tracks.Add(track);

        Faders.Clear();
        foreach (var fader in config.Faders)
            Faders.Add(fader);

        MasterFaders.Clear();
        foreach (var fader in config.MasterFaders)
            MasterFaders.Add(fader);

        NoteTriggers.Clear();
        foreach (var trigger in config.NoteTriggers)
            NoteTriggers.Add(trigger);

        ScrollFaders.Clear();
        foreach (var fader in config.ScrollFaders)
            ScrollFaders.Add(fader);

        _expandedSections.Clear();
        foreach (var pair in config.ExpandedSections)
            _expandedSections[pair.Key] = pair.Value;
        foreach (var name in new[] { "Profiles", "Tracks", "Faders", "MasterFaders", "Triggers", "ScrollFaders" })
            _expandedSections.TryAdd(name, true);
        foreach (var name in new[] { "Profiles", "Tracks", "Faders", "MasterFaders", "Triggers", "ScrollFaders" })
            OnPropertyChanged(name + "Expanded");

        RefreshTrackIds();
        EditorText = JsonSerializer.Serialize(BuildConfigFromEditors(), JsonOptions);
    }

    private void RefreshTrackIds()
    {
        TrackIds.Clear();
        TrackIds.Add("");
        foreach (var id in Tracks.Select(t => t.Id).Where(id => !string.IsNullOrWhiteSpace(id)))
            TrackIds.Add(id);
    }

    public void SetTrackFile(TrackOptions track, string path)
    {
        track.File = path;
        var name = Path.GetFileNameWithoutExtension(path);
        if (!string.IsNullOrWhiteSpace(name))
            track.Name = name;
        OnPropertyChanged(nameof(Tracks));
        _ = SaveAsync();
    }

    public void RemoveTrack(TrackOptions track)
    {
        var id = track.Id;
        Tracks.Remove(track);
        foreach (var fader in Faders.Where(f => f.TrackId == id))
            fader.TrackId = "";
        foreach (var trigger in NoteTriggers.Where(t => t.TrackId == id))
            trigger.TrackId = "";
        RefreshTrackIds();
    }

    private void AddTrack()
    {
        Tracks.Add(new TrackOptions
        {
            Id = $"track{Tracks.Count + 1}",
            Name = "New Track",
            File = Tracks.FirstOrDefault()?.File ?? "Audio/demo_track_1.wav",
        });
        RefreshTrackIds();
    }

    private AppConfig BuildConfigFromEditors() => new()
    {
        SchemaVersion = 1,
        Tracks = Tracks.ToArray(),
        Faders = Faders.ToArray(),
        MasterFaders = MasterFaders.ToArray(),
        NoteTriggers = NoteTriggers.ToArray(),
        ScrollFaders = ScrollFaders.ToArray(),
        ExpandedSections = new Dictionary<string, bool>(_expandedSections),
        CardWidth = _mainViewModel.CardWidth,
        MonitoringEnabled = _configLoader.CurrentConfig?.MonitoringEnabled ?? true,
    };

    private async Task RefreshProfileNamesAsync()
    {
        var names = await _configLoader.GetProfileNamesAsync();
        ProfileNames.Clear();
        foreach (var name in names)
            ProfileNames.Add(name);
    }

    private async Task SwitchProfileAsync(string name)
    {
        try
        {
            await _configLoader.SwitchProfileAsync(name);
            await _mainViewModel.ReloadConfigAsync();
            await LoadAsync();
            StatusText = $"Switched to profile '{name}'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Switch failed: {ex.Message}";
            _logger.LogError(ex, "Failed to switch profile");
        }
    }

    private void OnActivityForLearn(object? sender, MidiActivity activity)
    {
        var fader = _learningFader;
        var message = activity.Message;
        if (activity.IsError || message is null)
            return;

        var section = _learningSection;
        if (fader is null && section is not null)
        {
            Dispatcher.UIThread.Post(() => AddFromMidi(section, message));
            return;
        }

        if (fader is null)
            return;

        if (message.Kind == MidiMessageKind.ControlChange)
        {
            fader.Type = "CC";
            fader.Channel = message.Channel;
            fader.Control = message.Value1;
        }
        else if (message.Kind == MidiMessageKind.PitchBend)
        {
            fader.Type = "PitchBend";
            fader.Channel = message.Channel;
        }
        else
        {
            return;
        }

        _learningFader = null;
        var code = fader.Type == "CC" ? $"CC {fader.Control}" : "Pitch Bend";
        Dispatcher.UIThread.Post(() =>
        {
            StatusText = $"Captured {code} on channel {fader.Channel + 1}.";
            OnPropertyChanged(nameof(ScrollFaders));
        });
        _ = SaveAsync();
    }

    private void AddFromMidi(string section, MidiMessage message)
    {
        if (_learningSection != section)
            return;

        var trackId = Tracks.FirstOrDefault()?.Id ?? "";
        string? added = null;

        if (section is "Faders" or "MasterFaders")
        {
            var target = section == "Faders" ? Faders : MasterFaders;
            if (message.Kind == MidiMessageKind.ControlChange &&
                !target.Any(f => f.Type == "CC" && f.Channel == message.Channel && f.Control == message.Value1))
            {
                target.Add(new FaderOptions
                {
                    Type = "CC",
                    Channel = message.Channel,
                    Control = message.Value1,
                    TrackId = section == "Faders" ? trackId : "",
                });
                added = $"CC {message.Value1}";
            }
            else if (message.Kind == MidiMessageKind.PitchBend &&
                     !target.Any(f => f.Type == "PitchBend" && f.Channel == message.Channel))
            {
                target.Add(new FaderOptions { Type = "PitchBend", Channel = message.Channel, TrackId = trackId });
                added = "Pitch Bend";
            }
        }
        else if (section == "Triggers")
        {
            if (message.Kind == MidiMessageKind.ControlChange &&
                !NoteTriggers.Any(t => t.Type == "CC" && t.Channel == message.Channel && t.Control == message.Value1))
            {
                NoteTriggers.Add(new NoteTriggerOptions
                {
                    Type = "CC", Channel = message.Channel, Control = message.Value1,
                    TrackId = trackId, Action = "Toggle",
                });
                added = $"CC button {message.Value1}";
            }
            else if (message.Kind == MidiMessageKind.NoteOn && message.Value2 > 0 &&
                     !NoteTriggers.Any(t => t.Type == "Note" && t.Channel == message.Channel && t.Note == message.Value1))
            {
                NoteTriggers.Add(new NoteTriggerOptions
                {
                    Type = "Note", Channel = message.Channel, Note = message.Value1,
                    TrackId = trackId, Action = "Toggle",
                });
                added = $"Note {message.Value1}";
            }
        }
        else if (section == "ScrollFaders")
        {
            if (message.Kind == MidiMessageKind.ControlChange &&
                !ScrollFaders.Any(f => f.Type == "CC" && f.Channel == message.Channel && f.Control == message.Value1))
            {
                ScrollFaders.Add(new ScrollFaderOptions
                {
                    Type = "CC", Channel = message.Channel, Control = message.Value1,
                    TrackId = trackId, Speed = 1.0,
                });
                added = $"CC encoder {message.Value1}";
            }
            else if (message.Kind == MidiMessageKind.PitchBend &&
                     !ScrollFaders.Any(f => f.Type == "PitchBend" && f.Channel == message.Channel))
            {
                ScrollFaders.Add(new ScrollFaderOptions
                {
                    Type = "PitchBend", Channel = message.Channel, TrackId = trackId, Speed = 1.0,
                });
                added = "Pitch Bend encoder";
            }
        }

        if (added is null)
            return;

        StatusText = $"Added {added} (ch {message.Channel + 1}) to {section}. Press Save and Apply to keep it.";
        OnPropertyChanged(nameof(Faders));
        OnPropertyChanged(nameof(MasterFaders));
        OnPropertyChanged(nameof(NoteTriggers));
        OnPropertyChanged(nameof(ScrollFaders));
    }

    private async Task SaveAsync()
    {
        try
        {
            var config = BuildConfigFromEditors();
            await _configLoader.SaveAsync(config);
            await _mainViewModel.ReloadConfigAsync();
            EditorText = JsonSerializer.Serialize(config, JsonOptions);
            StatusText = $"Saved and applied profile '{_configLoader.ActiveProfile}'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Save failed: {ex.Message}";
            _logger.LogError(ex, "Failed to save settings");
        }
    }

    private async Task ExportAsync()
    {
        try
        {
            var clipboard = _clipboardProvider();
            if (clipboard is null)
            {
                StatusText = "Clipboard is unavailable.";
                return;
            }

            await clipboard.SetTextAsync(JsonSerializer.Serialize(BuildConfigFromEditors(), JsonOptions));
            StatusText = "Configuration copied to clipboard.";
        }
        catch (Exception ex)
        {
            StatusText = $"Export failed: {ex.Message}";
        }
    }

    private async Task ResetAsync()
    {
        try
        {
            await _configLoader.ResetToDefaultAsync();
            await _mainViewModel.ReloadConfigAsync();
            await LoadAsync();
            StatusText = "Default configuration restored.";
        }
        catch (Exception ex)
        {
            StatusText = $"Reset failed: {ex.Message}";
            _logger.LogError(ex, "Failed to reset settings");
        }
    }

    private async Task CreateProfileAsync()
    {
        try
        {
            var name = NewProfileName.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                StatusText = "Enter a profile name first.";
                return;
            }

            await _configLoader.CreateProfileAsync(name, BuildConfigFromEditors());
            await RefreshProfileNamesAsync();
            await SwitchProfileAsync(name);
            NewProfileName = "";
        }
        catch (Exception ex)
        {
            StatusText = $"Create failed: {ex.Message}";
            _logger.LogError(ex, "Failed to create profile");
        }
    }

    private async Task DeleteProfileAsync()
    {
        try
        {
            await _configLoader.DeleteProfileAsync(_activeProfile);
            await RefreshProfileNamesAsync();
            _activeProfile = _configLoader.ActiveProfile;
            OnPropertyChanged(nameof(ActiveProfile));
            await LoadAsync();
            StatusText = $"Deleted profile. Active profile: '{_activeProfile}'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Delete failed: {ex.Message}";
            _logger.LogError(ex, "Failed to delete profile");
        }
    }

    private void OpenProfilesFolder()
    {
        try
        {
            var path = Path.Combine(_environment.AppDataDirectory, "profiles");
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText = $"Cannot open folder: {ex.Message}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
