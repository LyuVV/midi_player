using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using MidiPlayer.Models;
using MidiPlayer.Services;

namespace MidiPlayer.Desktop.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly MidiService _midiService;
    private readonly PlayerController _playerController;
    private readonly AppConfigLoader _configLoader;
    private readonly ILogger<MainViewModel> _logger;
    private string? _selectedDevice;
    private bool _isConnected;
    private bool _initialized;
    private string _statusText = "Connect a MIDI device to start.";
    private bool _statusIsError;
    private double _masterVolume = 1.0;
    private double _meterSmoothed = double.NegativeInfinity;
    private System.Threading.Timer? _levelTimer;
    private FaderOptions[] _configFaders = [];
    private FaderOptions[] _configMasterFaders = [];
    private ScrollFaderOptions[] _configScrollFaders = [];
    private string? _selectedTrackId;

    public MainViewModel(
        MidiService midiService,
        PlayerController playerController,
        AppConfigLoader configLoader,
        ILogger<MainViewModel> logger)
    {
        _midiService = midiService;
        _playerController = playerController;
        _configLoader = configLoader;
        _logger = logger;

        ToggleConnectCommand = new RelayCommand(() => _ = ToggleConnectAsync());
        StopAllCommand = new RelayCommand(StopAll);
        RefreshDevicesCommand = new RelayCommand(RefreshDevices);
        SelectNextTrackCommand = new RelayCommand(SelectNextTrack);
        SelectPreviousTrackCommand = new RelayCommand(SelectPreviousTrack);

        _midiService.FaderValueChanged += OnFaderValueChanged;
        _midiService.NoteTriggered += OnNoteTriggered;
        _midiService.MasterFaderValueChanged += OnMasterFaderValueChanged;
        _midiService.ActivityObserved += OnActivityObserved;
        _midiService.DeviceListChanged += OnDeviceListChanged;
    }

    public ObservableCollection<string> DeviceNames { get; } = [];

    public ObservableCollection<TrackViewModel> Tracks { get; } = [];

    public string? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            _selectedDevice = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ConnectionStatusText));
            ToggleConnectCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            _isConnected = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ConnectButtonText));
            OnPropertyChanged(nameof(ConnectionStatusText));
            ToggleConnectCommand.NotifyCanExecuteChanged();
        }
    }

    public string ConnectButtonText => IsConnected ? "Disconnect" : "Connect";

    public string ConnectionStatusText => IsConnected ? $"Connected: {SelectedDevice}" : "Not connected";

    public string StatusText
    {
        get => _statusText;
        private set
        {
            _statusText = value;
            OnPropertyChanged();
        }
    }

    public bool StatusIsError
    {
        get => _statusIsError;
        private set
        {
            _statusIsError = value;
            OnPropertyChanged();
        }
    }

    public double MasterVolume
    {
        get => _masterVolume;
        private set
        {
            _masterVolume = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MasterVolumeText));
        }
    }

    public string MasterVolumeText => $"Master volume: {_masterVolume * 100:F0}%";

    public double MasterLevelFraction { get; private set; }

    public string MasterLevelText { get; private set; } = "-∞ dB";

    public RelayCommand ToggleConnectCommand { get; }

    public RelayCommand StopAllCommand { get; }

    public RelayCommand RefreshDevicesCommand { get; }
    public RelayCommand SelectNextTrackCommand { get; }
    public RelayCommand SelectPreviousTrackCommand { get; }

    public string? SelectedTrackId
    {
        get => _selectedTrackId;
        private set
        {
            _selectedTrackId = value;
            OnPropertyChanged();
            foreach (var track in Tracks)
                track.IsSelected = track.Id == value;
        }
    }

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            RefreshDevices();
            return;
        }

        try
        {
            var config = await _configLoader.LoadAsync();
            ApplyConfig(config);
            await _playerController.InitializeAsync(config);
            RefreshDevices();
            StatusText = $"Ready. {Tracks.Count} track(s) configured, {DeviceNames.Count} MIDI device(s) found.";
            _levelTimer = new System.Threading.Timer(
                _ => Dispatcher.UIThread.Post(UpdateLevelMeter),
                null,
                TimeSpan.FromMilliseconds(100),
                TimeSpan.FromMilliseconds(100));
            _initialized = true;
        }
        catch (Exception ex)
        {
            SetError($"Initialization failed: {ex.Message}");
            _logger.LogError(ex, "Application initialization failed");
        }
    }

    public void ApplyConfig(AppConfig config)
    {
        _configFaders = config.Faders;
        _configMasterFaders = config.MasterFaders;
        _configScrollFaders = config.ScrollFaders;
        _midiService.Configure(config);

        Tracks.Clear();
        foreach (var track in config.Tracks)
        {
            if (_playerController.Tracks.TryGetValue(track.Id, out var state))
            {
                var waveform = state.Envelope?.Samples.ToArray() ?? [];
                Tracks.Add(new TrackViewModel(
                    track.Id,
                    track.Name,
                    state.BaseVolume,
                    waveform,
                    volume => _playerController.SetVolume(track.Id, volume),
                    () => TogglePlay(track.Id)));
            }
        }

        if (!Tracks.Any(t => t.Id == SelectedTrackId))
            SelectedTrackId = Tracks.FirstOrDefault()?.Id;
    }

    public async Task ReloadConfigAsync()
    {
        var config = await _configLoader.LoadAsync();
        await _playerController.ReinitializeAsync(config);
        ApplyConfig(config);
        StatusText = $"Profile '{_configLoader.ActiveProfile}' loaded.";
    }

    private void UpdateLevelMeter()
    {
        var raw = _playerController.GetOutputLevel();
        _meterSmoothed = Math.Max(raw, _meterSmoothed * (raw > 0.0 ? 0.9 : 0.75));
        if (_meterSmoothed < 0.001)
            _meterSmoothed = 0.0;

        var db = _meterSmoothed <= 0.0 ? double.NegativeInfinity : 20.0 * Math.Log10(_meterSmoothed);
        MasterLevelFraction = double.IsNegativeInfinity(db) ? 0.0 : Math.Clamp((db + 60.0) / 60.0, 0.0, 1.0);
        MasterLevelText = double.IsNegativeInfinity(db) ? "-∞ dB" : $"{db:F1} dB";
        OnPropertyChanged(nameof(MasterLevelFraction));
        OnPropertyChanged(nameof(MasterLevelText));

        foreach (var track in Tracks)
        {
            var duration = _playerController.GetDuration(track.Id).TotalSeconds;
            var position = _playerController.GetPosition(track.Id).TotalSeconds;
            track.SetPosition(duration > 0.0 ? position / duration : 0.0);
        }
    }

    private async Task ToggleConnectAsync()
    {
        try
        {
            if (IsConnected)
            {
                _midiService.Disconnect();
                IsConnected = false;
                SetInfo("Disconnected.");
            }
            else
            {
                if (string.IsNullOrWhiteSpace(SelectedDevice))
                {
                    SetError("Select a MIDI device first.");
                    return;
                }

                await _midiService.ConnectAsync(SelectedDevice!);
                IsConnected = true;
                SetInfo($"Connected to '{SelectedDevice}'. Move a fader or press a note button.");
            }
        }
        catch (Exception ex)
        {
            IsConnected = false;
            SetError(ex.Message);
            _logger.LogError(ex, "MIDI connection failed");
        }
    }

    private void RefreshDevices()
    {
        var current = SelectedDevice;
        DeviceNames.Clear();
        foreach (var name in _midiService.GetDeviceNames())
            DeviceNames.Add(name);
        SelectedDevice = DeviceNames.Contains(current ?? string.Empty) ? current : DeviceNames.FirstOrDefault();
    }

    private void OnDeviceListChanged(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            IsConnected = _midiService.IsConnected;
            RefreshDevices();
        });

    private void TogglePlay(string trackId)
    {
        if (!IsConnected)
        {
            SetError("MIDI device is not connected.");
            return;
        }

        _playerController.TogglePlay(trackId);
        var track = Tracks.FirstOrDefault(t => t.Id == trackId);
        if (track is not null)
            track.IsPlaying = _playerController.Tracks[trackId].Player.IsPlaying;
    }

    private void OnActivityObserved(object? sender, MidiActivity activity)
    {
        HandleScrollFaders(activity);
        var text = $"MIDI: {MidiMessageFormatter.DescribeShort(activity)}";
        Dispatcher.UIThread.Post(() =>
        {
            if (activity.IsError)
                SetError(text);
            else
                SetInfo(text);
        });
    }

    private readonly Dictionary<string, int> _lastScrollValues = new(StringComparer.Ordinal);

    private void HandleScrollFaders(MidiActivity activity)
    {
        var message = activity.Message;
        if (activity.IsError || message is null)
            return;

        foreach (var fader in _configScrollFaders)
        {
            if (fader.Channel >= 0 && fader.Channel != message.Channel)
                continue;

            var isPitchBend = fader.Type.Equals("PitchBend", StringComparison.OrdinalIgnoreCase);
            if (!isPitchBend && fader.Control != message.Value1)
                continue;

            var value = isPitchBend ? message.Value1 : message.Value2;
            var key = $"{fader.Type}:{fader.Channel}:{fader.Control}";
            var previous = _lastScrollValues.GetValueOrDefault(key);
            _lastScrollValues[key] = value;

            // Trigger on a new press / step, not on every continuous movement.
            var isNewStep = isPitchBend ? Math.Abs(value - previous) >= 128 : previous <= 0 && value > 0;
            if (!isNewStep)
                continue;

            if (fader.Action.Equals("Previous", StringComparison.OrdinalIgnoreCase))
                SelectPreviousTrack();
            else
                SelectNextTrack();
        }
    }

    private void SelectNextTrack() => SelectTrack(1);

    private void SelectPreviousTrack() => SelectTrack(-1);

    private void SelectTrack(int step)
    {
        if (Tracks.Count == 0)
            return;

        var index = SelectedTrackId is null ? 0 : Tracks.ToList().FindIndex(t => t.Id == SelectedTrackId);
        if (index < 0)
            index = 0;
        var next = (index + step + Tracks.Count) % Tracks.Count;
        SelectedTrackId = Tracks[next].Id;
    }

    private void OnFaderValueChanged(object? sender, FaderValueChangedEventArgs e)
    {
        var track = Tracks.FirstOrDefault(t => t.Id == e.TrackId);
        if (track is null)
            return;

        var fader = _configFaders.FirstOrDefault(f => f.TrackId == e.TrackId);
        var volume = fader is null ? e.Value : fader.MinVolume + e.Value * (fader.MaxVolume - fader.MinVolume);
        _playerController.SetVolume(e.TrackId, volume);
        Dispatcher.UIThread.Post(() =>
        {
            track.Volume = volume;
            track.IsPlaying = _playerController.Tracks[e.TrackId].Player.IsPlaying;
        });
    }

    private void OnMasterFaderValueChanged(object? sender, MasterFaderValueChangedEventArgs e)
    {
        var fader = _configMasterFaders.FirstOrDefault();
        var value = fader is null ? e.Value : fader.MinVolume + e.Value * (fader.MaxVolume - fader.MinVolume);
        _playerController.SetMasterVolume(value);
        Dispatcher.UIThread.Post(() => MasterVolume = _playerController.MasterVolume);
    }

    private void OnNoteTriggered(object? sender, NoteTriggeredEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var trigger = e.Trigger;
            if (!e.Pressed && trigger.Action.ToUpperInvariant() != "HOLD")
                return;

            switch (trigger.Action.ToUpperInvariant())
            {
                case "HOLD":
                    if (e.Pressed)
                        _playerController.Restart(trigger.TrackId);
                    else
                        _playerController.Pause(trigger.TrackId);
                    break;
                case "PLAY":
                    _playerController.Play(trigger.TrackId);
                    break;
                case "STOP":
                    _playerController.Stop(trigger.TrackId);
                    break;
                default:
                    _playerController.TogglePlay(trigger.TrackId);
                    break;
            }

            var track = Tracks.FirstOrDefault(t => t.Id == trigger.TrackId);
            if (track is not null)
                track.IsPlaying = _playerController.Tracks[trigger.TrackId].Player.IsPlaying;
        });
    }

    private void StopAll()
    {
        _playerController.StopAll();
        foreach (var track in Tracks)
            track.IsPlaying = false;
        SetInfo("All tracks stopped.");
    }

    private void SetInfo(string message)
    {
        StatusIsError = false;
        StatusText = message;
    }

    private void SetError(string message)
    {
        StatusIsError = true;
        StatusText = message;
    }

    public void Dispose()
    {
        _levelTimer?.Dispose();
        _levelTimer = null;
        _midiService.FaderValueChanged -= OnFaderValueChanged;
        _midiService.NoteTriggered -= OnNoteTriggered;
        _midiService.MasterFaderValueChanged -= OnMasterFaderValueChanged;
        _midiService.ActivityObserved -= OnActivityObserved;
        _midiService.DeviceListChanged -= OnDeviceListChanged;
        _midiService.Dispose();
        _playerController.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
