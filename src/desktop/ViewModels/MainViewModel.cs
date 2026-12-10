using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using MidiPlayer.Desktop.Services;
using MidiPlayer.Models;
using MidiPlayer.Services;

namespace MidiPlayer.Desktop.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly MidiService _midiService;
    private readonly PlayerController _playerController;
    private readonly AppConfigLoader _configLoader;
    private readonly IAppEnvironment _environment;
    private readonly SystemVolumeService _systemVolume;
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
    private TrackOptions[] _configTracks = [];
    private double _cardWidth = 320.0;

    public MainViewModel(
        MidiService midiService,
        PlayerController playerController,
        AppConfigLoader configLoader,
        IAppEnvironment environment,
        SystemVolumeService systemVolume,
        ILogger<MainViewModel> logger)
    {
        _midiService = midiService;
        _playerController = playerController;
        _configLoader = configLoader;
        _environment = environment;
        _systemVolume = systemVolume;
        _logger = logger;

        ToggleConnectCommand = new RelayCommand(() => _ = ToggleConnectAsync());
        StopAllCommand = new RelayCommand(StopAll);
        RefreshDevicesCommand = new RelayCommand(RefreshDevices);
        IncreaseCardWidthCommand = new RelayCommand(() => CardWidth += 40);
        DecreaseCardWidthCommand = new RelayCommand(() => CardWidth -= 40);

        _midiService.FaderValueChanged += OnFaderValueChanged;
        _midiService.NoteTriggered += OnNoteTriggered;
        _midiService.MasterFaderValueChanged += OnMasterFaderValueChanged;
        _midiService.ActivityObserved += OnActivityObserved;
        _midiService.DeviceListChanged += OnDeviceListChanged;
        _midiService.DeviceInfoChanged += OnDeviceInfoChanged;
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
            OnPropertyChanged(nameof(StatusIndicatorColor));
            OnPropertyChanged(nameof(DeviceInfoText));
            OnPropertyChanged(nameof(BatteryText));
            ToggleConnectCommand.NotifyCanExecuteChanged();
        }
    }

    public string ConnectButtonText => IsConnected ? "Disconnect" : "Connect";

    public string ConnectionStatusText => IsConnected ? $"Connected: {SelectedDevice}" : "Not connected";

    public string StatusIndicatorColor => IsConnected ? "#4ADE80" : "#F87171";

    public string DeviceInfoText => _midiService.DeviceInfoText;

    public string BatteryText => _midiService.BatteryLevel is int level
        ? $"Battery: {level}%"
        : "Battery: n/a";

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
        set
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            _playerController.SetMasterVolume(clamped);
            _masterVolume = _playerController.MasterVolume;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MasterVolumeText));
        }
    }

    public string MasterVolumeText => $"Master volume: {_masterVolume * 100:F0}%";

    public double MasterLevelFraction { get; private set; }

    public string MasterLevelText { get; private set; } = "-∞ dB";

    public double SystemVolume
    {
        get => _systemVolume.Volume;
        set
        {
            _systemVolume.Volume = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SystemVolumeText));
        }
    }

    public string SystemVolumeText => $"System: {_systemVolume.Volume * 100:F0}%";

    public double CardWidth
    {
        get => _cardWidth;
        private set => SetCardWidth(value);
    }

    public void SetCardWidth(double value)
    {
        var clamped = Math.Clamp(value, 220.0, 600.0);
        if (Math.Abs(_cardWidth - clamped) < 0.5)
            return;
        _cardWidth = clamped;
        OnPropertyChanged(nameof(CardWidth));
        _ = PersistCardWidthAsync();
    }

    private async Task PersistCardWidthAsync()
    {
        try
        {
            var config = _configLoader.CurrentConfig;
            if (config is null)
                return;
            config.CardWidth = CardWidth;
            await _configLoader.SaveAsync(config);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist card width");
        }
    }

    public RelayCommand ToggleConnectCommand { get; }
    public RelayCommand StopAllCommand { get; }
    public RelayCommand RefreshDevicesCommand { get; }
    public RelayCommand IncreaseCardWidthCommand { get; }
    public RelayCommand DecreaseCardWidthCommand { get; }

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
            await _playerController.InitializeAsync(config);
            ApplyConfig(config);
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
        _configTracks = config.Tracks;
        _midiService.Configure(config);
        SetCardWidth(config.CardWidth > 0 ? config.CardWidth : 320.0);

        Tracks.Clear();
        for (var index = 0; index < config.Tracks.Length; index++)
        {
            var track = config.Tracks[index];
            _playerController.Tracks.TryGetValue(track.Id, out var state);
            var waveform = state?.Envelope?.Samples.ToArray()
                ?? (state is not null ? WaveformLoader.Load(state.Path) : []);

            var buttons = config.NoteTriggers
                .Where(t => t.TrackId == track.Id)
                .Select(t => new TrackButtonViewModel(
                    TriggerLabel(t.Action),
                    new RelayCommand(() => ApplyTrigger(t, true)),
                    t.Action.Equals("Hold", StringComparison.OrdinalIgnoreCase)
                        ? new RelayCommand(() => ApplyTrigger(t, false))
                        : null))
                .ToList();
            if (buttons.Count == 0)
                buttons.Add(new TrackButtonViewModel("⏯", new RelayCommand(() => TogglePlay(track.Id))));

            Tracks.Add(new TrackViewModel(
                track.Id,
                track.Name,
                index + 1,
                state?.BaseVolume ?? Math.Clamp(track.DefaultVolume, 0.0, 1.0),
                waveform,
                buttons,
                volume => _playerController.SetVolume(track.Id, volume),
                fraction => SeekTrack(track.Id, fraction)));
        }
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
        var now = DateTime.UtcNow;
        foreach (var track in Tracks)
        {
            if (track.IsScrubbing)
            {
                if ((now - track.LastSeekChangeUtc).TotalMilliseconds > 400)
                    track.EndSeek();
                else
                    continue;
            }
            var duration = _playerController.GetDuration(track.Id).TotalSeconds;
            var position = _playerController.GetPosition(track.Id).TotalSeconds;
            track.SetPosition(duration > 0.0 ? position / duration : 0.0);
        }

        var raw = 0.0;
        foreach (var track in Tracks)
        {
            if (!track.IsPlaying)
                continue;
            raw = Math.Max(raw, track.LevelAtPosition() * track.Volume * _masterVolume);
        }
        _meterSmoothed = Math.Max(raw, _meterSmoothed * (raw > 0.0 ? 0.9 : 0.75));
        if (_meterSmoothed < 0.001)
            _meterSmoothed = 0.0;

        var db = _meterSmoothed <= 0.0 ? double.NegativeInfinity : 20.0 * Math.Log10(_meterSmoothed);
        MasterLevelFraction = double.IsNegativeInfinity(db) ? 0.0 : Math.Clamp((db + 60.0) / 60.0, 0.0, 1.0);
        MasterLevelText = double.IsNegativeInfinity(db) ? "-∞ dB" : $"{db:F1} dB";
        OnPropertyChanged(nameof(MasterLevelFraction));
        OnPropertyChanged(nameof(MasterLevelText));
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

    private void OnDeviceInfoChanged(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            OnPropertyChanged(nameof(DeviceInfoText));
            OnPropertyChanged(nameof(BatteryText));
        });

    private void OnDeviceListChanged(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            IsConnected = _midiService.IsConnected;
            RefreshDevices();
        });

    private static string TriggerLabel(string action) => action.ToUpperInvariant() switch
    {
        "PLAY" => "▶",
        "STOP" => "⏹️",
        "HOLD" => "⏺️",
        _ => "⏯️",
    };

    private void ApplyTrigger(NoteTriggerOptions trigger, bool pressed)
    {
        _logger.LogInformation("Trigger {Action} on {Track}: pressed={Pressed}",
            trigger.Action, trigger.TrackId, pressed);
        ApplyPendingPosition(trigger.TrackId);
        switch (trigger.Action.ToUpperInvariant())
        {
            case "HOLD":
                if (pressed)
                    _playerController.Restart(trigger.TrackId);
                else
                    _playerController.Stop(trigger.TrackId);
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
        if (track is not null && _playerController.Tracks.TryGetValue(trigger.TrackId, out var state))
            track.IsPlaying = state.Player.IsPlaying;
    }

    private void OnNoteTriggered(object? sender, NoteTriggeredEventArgs e)
    {
        if (!e.Pressed && e.Trigger.Action.ToUpperInvariant() != "HOLD")
            return;
        Dispatcher.UIThread.Post(() => ApplyTrigger(e.Trigger, e.Pressed));
    }

    private void TogglePlay(string trackId)
    {
        if (!IsConnected)
        {
            SetError("MIDI device is not connected.");
            return;
        }

        ApplyPendingPosition(trackId);
        _playerController.TogglePlay(trackId);
        var track = Tracks.FirstOrDefault(t => t.Id == trackId);
        if (track is not null && _playerController.Tracks.TryGetValue(trackId, out var state))
            track.IsPlaying = state.Player.IsPlaying;
    }

    private void StopAll()
    {
        _playerController.StopAll();
        foreach (var track in Tracks)
            track.IsPlaying = false;
        SetInfo("All tracks stopped.");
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

    private readonly Dictionary<string, (int Value, long Ticks)> _lastSeekStates = new(StringComparer.Ordinal);

    private string? ResolveAudioPath(string file)
    {
        if (File.Exists(file))
            return Path.GetFullPath(file);

        var relative = file.Replace('/', Path.DirectorySeparatorChar);
        var basePath = Path.Combine(_environment.BaseDirectory, relative);
        if (File.Exists(basePath))
            return basePath;

        var cached = Path.Combine(_environment.AppDataDirectory, "cache", relative);
        return File.Exists(cached) ? cached : null;
    }

    private void HandleScrollFaders(MidiActivity activity)
    {
        var message = activity.Message;
        if (activity.IsError || message is null)
            return;

        var now = DateTime.UtcNow.Ticks;
        foreach (var fader in _configScrollFaders)
        {
            if (fader.Channel >= 0 && fader.Channel != message.Channel)
                continue;
            if (string.IsNullOrWhiteSpace(fader.TrackId))
                continue;

            var isPitchBend = fader.Type.Equals("PitchBend", StringComparison.OrdinalIgnoreCase);
            if (!isPitchBend && fader.Control != message.Value1)
                continue;

            var value = isPitchBend ? message.Value1 : message.Value2;
            var key = $"{fader.Type}:{fader.Channel}:{fader.Control}:{fader.TrackId}";
            _lastSeekStates.TryGetValue(key, out var last);
            _lastSeekStates[key] = (value, now);

            int direction;
            double magnitude;
            if (isPitchBend)
            {
                var diff = value - last.Value;
                direction = Math.Sign(diff);
                magnitude = Math.Abs(diff) / 16383.0;
            }
            else if (last.Value == 0 && value > 0)
            {
                direction = 1;
                magnitude = 1.0;
            }
            else if (last.Value > 0 && value == 0)
            {
                direction = -1;
                magnitude = 1.0;
            }
            else
            {
                var diff = value - last.Value;
                direction = Math.Sign(diff);
                magnitude = Math.Abs(diff) / 127.0;
            }

            if (direction == 0)
                continue;

            var elapsedMs = last.Ticks == 0 ? 200.0 : Math.Max(10.0, (now - last.Ticks) / (double)TimeSpan.TicksPerMillisecond);
            var velocity = Math.Clamp(200.0 / elapsedMs, 0.25, 6.0);
            var step = Math.Clamp(0.01 * fader.Speed * velocity * magnitude * direction, -0.05, 0.05);
            if (Math.Abs(step) < 0.0000001)
                continue;

            var duration = _playerController.GetDuration(fader.TrackId);
            if (duration <= TimeSpan.Zero)
            {
                var configured = _configTracks.FirstOrDefault(t => t.Id == fader.TrackId);
                if (configured is not null)
                {
                    var path = ResolveAudioPath(configured.File);
                    if (path is not null)
                        duration = WaveformLoader.GetDuration(path);
                }
            }
            if (duration <= TimeSpan.Zero)
                continue;

            var track = Tracks.FirstOrDefault(t => t.Id == fader.TrackId);
            var hasPlayer = _playerController.Tracks.ContainsKey(fader.TrackId);
            var current = hasPlayer
                ? _playerController.GetPosition(fader.TrackId)
                : track?.PendingPosition ?? TimeSpan.Zero;
            var targetTicks = Math.Clamp(current.Ticks + (long)(duration.Ticks * step), 0, duration.Ticks);
            var target = TimeSpan.FromTicks(targetTicks);
            var fraction = (double)targetTicks / duration.Ticks;

            if (hasPlayer)
                _playerController.SetPosition(fader.TrackId, target);
            track?.SetPendingPosition(target, fraction);
            if (hasPlayer)
                track?.SetPosition(fraction);

            _logger.LogInformation(
                "Encoder seek {TrackId}: dir={Dir} speed={Speed:0.000} velocity={Velocity:0.0} -> {Position}",
                fader.TrackId, direction, fader.Speed, velocity, target);
        }
    }

    private void SeekTrack(string trackId, double fraction)
    {
        var duration = _playerController.GetDuration(trackId);
        if (duration <= TimeSpan.Zero)
        {
            var configured = _configTracks.FirstOrDefault(t => t.Id == trackId);
            if (configured is not null)
            {
                var path = ResolveAudioPath(configured.File);
                if (path is not null)
                    duration = WaveformLoader.GetDuration(path);
            }
        }
        if (duration <= TimeSpan.Zero)
            return;

        var target = TimeSpan.FromTicks((long)(duration.Ticks * Math.Clamp(fraction, 0.0, 1.0)));
        var track = Tracks.FirstOrDefault(t => t.Id == trackId);
        var hasPlayer = _playerController.Tracks.ContainsKey(trackId);
        if (hasPlayer)
            _playerController.SetPosition(trackId, target);
        track?.SetPendingPosition(target, fraction);
        if (hasPlayer)
            track?.SetPosition(fraction);
    }

    private void ApplyPendingPosition(string trackId)
    {
        var track = Tracks.FirstOrDefault(t => t.Id == trackId);
        if (track?.PendingPosition is not TimeSpan pending)
            return;

        _playerController.SetPosition(trackId, pending);
        track.ClearPendingPosition();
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
            track.IsPlaying = _playerController.Tracks.TryGetValue(e.TrackId, out var state) && state.Player.IsPlaying;
        });
    }

    private void OnMasterFaderValueChanged(object? sender, MasterFaderValueChangedEventArgs e)
    {
        var fader = _configMasterFaders.FirstOrDefault();
        var value = fader is null ? e.Value : fader.MinVolume + e.Value * (fader.MaxVolume - fader.MinVolume);
        _playerController.SetMasterVolume(value);
        Dispatcher.UIThread.Post(() => MasterVolume = _playerController.MasterVolume);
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
        _midiService.DeviceInfoChanged -= OnDeviceInfoChanged;
        _midiService.Dispose();
        _playerController.Dispose();
        _systemVolume.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
