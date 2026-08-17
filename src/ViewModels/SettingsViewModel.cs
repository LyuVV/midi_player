using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using MidiPlayer.Models;
using MidiPlayer.Services;

namespace MidiPlayer.ViewModels;

public sealed class SettingsViewModel : INotifyPropertyChanged
{
    private readonly AppConfigLoader _configLoader;
    private readonly MidiService _midiService;
    private readonly PlayerController _playerController;
    private readonly MainPageViewModel _mainViewModel;
    private readonly ILogger<SettingsViewModel> _logger;
    private string _statusText = "";
    private string _activeProfile = "";
    private string _newProfileName = "";
    private bool _initializing;
    private bool _switching;

    public SettingsViewModel(
        AppConfigLoader configLoader,
        MidiService midiService,
        PlayerController playerController,
        MainPageViewModel mainViewModel,
        ILogger<SettingsViewModel> logger)
    {
        _configLoader = configLoader;
        _midiService = midiService;
        _playerController = playerController;
        _mainViewModel = mainViewModel;
        _logger = logger;
    }

    public ObservableCollection<TrackOptions> Tracks { get; } = [];

    public ObservableCollection<FaderOptions> Faders { get; } = [];

    public ObservableCollection<FaderOptions> MasterFaders { get; } = [];

    public ObservableCollection<NoteTriggerOptions> NoteTriggers { get; } = [];

    public ObservableCollection<string> ProfileNames { get; } = [];

    private ObservableCollection<string> _trackIds = [];

    public ObservableCollection<string> TrackIds
    {
        get => _trackIds;
        private set
        {
            _trackIds = value;
            OnPropertyChanged();
        }
    }

    public string ActiveProfile
    {
        get => _activeProfile;
        set
        {
            if (_initializing || string.Equals(_activeProfile, value, StringComparison.Ordinal))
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

    public string StatusText
    {
        get => _statusText;
        private set
        {
            _statusText = value;
            OnPropertyChanged();
        }
    }

    public async Task LoadAsync()
    {
        try
        {
            _initializing = true;
            _activeProfile = _configLoader.ActiveProfile;
            var profileNames = await _configLoader.GetProfileNamesAsync();
            ProfileNames.Clear();
            foreach (var name in profileNames)
                ProfileNames.Add(name);

            var config = await _configLoader.LoadAsync();
            _activeProfile = _configLoader.ActiveProfile;
            OnPropertyChanged(nameof(ActiveProfile));

            await ApplyConfigAsync(config);
            StatusText = $"Profile '{_activeProfile}'. Edit the entries below, then press 'Save and Apply'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Load failed: {ex.Message}";
            _logger.LogError(ex, "Failed to load settings");
        }
        finally
        {
            _initializing = false;
        }
    }

    public void AddTrack()
    {
        Tracks.Add(new TrackOptions { Id = $"track{Tracks.Count + 1}", Name = "New Track", DefaultVolume = 1.0 });
        RefreshTrackIds();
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

    public void AddFader() => Faders.Add(new FaderOptions { Channel = 0, Control = 0, Type = "CC" });

    public void RemoveFader(FaderOptions fader) => Faders.Remove(fader);

    public void AddMasterFader() => MasterFaders.Add(new FaderOptions { Channel = 0, Type = "PitchBend" });

    public void RemoveMasterFader(FaderOptions fader) => MasterFaders.Remove(fader);

    public void AddNoteTrigger() =>
        NoteTriggers.Add(new NoteTriggerOptions { Channel = 0, Note = 60, Action = "Toggle" });

    public void RemoveNoteTrigger(NoteTriggerOptions trigger) => NoteTriggers.Remove(trigger);

    public async Task SaveAsync()
    {
        try
        {
            var config = BuildConfigFromEditors();
            await _configLoader.SaveAsync(config);
            await ApplyConfigAsync(config, refreshEditors: false);
            StatusText = $"Saved and applied to profile '{_activeProfile}'.";
            _logger.LogInformation("Settings saved to profile '{Name}'", _activeProfile);
        }
        catch (Exception ex)
        {
            StatusText = $"Save failed: {ex.Message}";
            _logger.LogError(ex, "Failed to save settings");
        }
    }

    public async Task CreateProfileAsync()
    {
        try
        {
            var name = NewProfileName?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                StatusText = "Enter a profile name first.";
                return;
            }

            var config = BuildConfigFromEditors();
            await _configLoader.CreateProfileAsync(name, config);
            await _configLoader.SwitchProfileAsync(name);
            _activeProfile = _configLoader.ActiveProfile;
            OnPropertyChanged(nameof(ActiveProfile));
            await RefreshProfileNamesAsync();
            await ApplyConfigAsync(config);
            NewProfileName = "";
            StatusText = $"Profile '{_activeProfile}' created and activated.";
        }
        catch (Exception ex)
        {
            StatusText = $"Create failed: {ex.Message}";
            _logger.LogError(ex, "Failed to create profile");
        }
    }

    public async Task DeleteProfileAsync()
    {
        try
        {
            var name = _activeProfile;
            await _configLoader.DeleteProfileAsync(name);
            _activeProfile = _configLoader.ActiveProfile;
            OnPropertyChanged(nameof(ActiveProfile));
            await RefreshProfileNamesAsync();

            var config = await _configLoader.LoadAsync();
            await ApplyConfigAsync(config);
            StatusText = $"Profile '{name}' deleted. Active profile: '{_activeProfile}'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Delete failed: {ex.Message}";
            _logger.LogError(ex, "Failed to delete profile");
        }
    }

    private async Task SwitchProfileAsync(string name)
    {
        if (_switching)
            return;

        _switching = true;
        try
        {
            await _configLoader.SwitchProfileAsync(name);
            var config = await _configLoader.LoadAsync();
            _activeProfile = _configLoader.ActiveProfile;
            OnPropertyChanged(nameof(ActiveProfile));
            await ApplyConfigAsync(config);
            StatusText = $"Switched to profile '{_activeProfile}'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Switch failed: {ex.Message}";
            _logger.LogError(ex, "Failed to switch profile");
        }
        finally
        {
            _switching = false;
        }
    }

    private async Task RefreshProfileNamesAsync()
    {
        var names = await _configLoader.GetProfileNamesAsync();
        ProfileNames.Clear();
        foreach (var name in names)
            ProfileNames.Add(name);
    }

    private async Task ApplyConfigAsync(AppConfig config, bool refreshEditors = true)
    {
        _midiService.Configure(config);
        await _playerController.ReinitializeAsync(config);
        await _mainViewModel.RefreshFromConfigAsync(config);

        if (!refreshEditors)
            return;

        Tracks.Clear();
        foreach (var track in config.Tracks)
            Tracks.Add(track);
        RefreshTrackIds();

        Faders.Clear();
        foreach (var fader in config.Faders)
        {
            Faders.Add(fader);
            fader.NotifyTrackId();
        }
        MasterFaders.Clear();
        foreach (var fader in config.MasterFaders)
        {
            MasterFaders.Add(fader);
            fader.NotifyTrackId();
        }
        NoteTriggers.Clear();
        foreach (var trigger in config.NoteTriggers)
        {
            NoteTriggers.Add(trigger);
            trigger.NotifyTrackId();
        }
    }

    private void RefreshTrackIds()
    {
        var ids = Tracks.Where(t => !string.IsNullOrWhiteSpace(t.Id)).Select(t => t.Id).ToList();

        foreach (var id in _trackIds.ToList())
            if (!ids.Contains(id))
                _trackIds.Remove(id);
        foreach (var id in ids)
            if (!_trackIds.Contains(id))
                _trackIds.Add(id);
    }

    private AppConfig BuildConfigFromEditors() => new()
    {
        Tracks = Tracks.ToArray(),
        Faders = Faders.ToArray(),
        MasterFaders = MasterFaders.ToArray(),
        NoteTriggers = NoteTriggers.ToArray(),
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}