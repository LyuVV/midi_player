using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using MidiPlayer.Models;
using MidiPlayer.Services;

namespace MidiPlayer.ViewModels;

public sealed class MainPageViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly MidiService _midiService;
    private readonly PlayerController _playerController;
    private readonly AppConfigLoader _configLoader;
    private readonly ILogger<MainPageViewModel> _logger;
    private string? _selectedDevice;
    private bool _isConnected;
    private bool _initialized;
    private string _statusText = "Connect a MIDI device to start.";
    private bool _statusIsError;
    private double _masterVolume = 1.0;

    public MainPageViewModel(
        MidiService midiService,
        PlayerController playerController,
        AppConfigLoader configLoader,
        ILogger<MainPageViewModel> logger)
    {
        _midiService = midiService;
        _playerController = playerController;
        _configLoader = configLoader;
        _logger = logger;

        ToggleConnectCommand = new RelayCommand(ToggleConnect);
        StopAllCommand = new RelayCommand(StopAll);
        RefreshDevicesCommand = new RelayCommand(RefreshDevices);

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
            OnPropertyChanged(nameof(ConnectionStatusColor));
            ToggleConnectCommand.NotifyCanExecuteChanged();
        }
    }

    public string ConnectButtonText => IsConnected ? "Disconnect" : "Connect";

    public string ConnectionStatusText => IsConnected ? $"Connected: {SelectedDevice}" : "Not connected";

    public Color ConnectionStatusColor => IsConnected ? Colors.Green : Colors.Red;

    public string StatusText
    {
        get => _statusText;
        private set
        {
            _statusText = value;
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

    private double _meterLevel;
    private double _meterSmoothed = double.NegativeInfinity;

    public double MasterLevelFraction { get; private set; }

    public string MasterLevelText { get; private set; } = "-∞ dB";

    public Color StatusColor => _statusIsError ? Colors.Red : Colors.Gray;

    public RelayCommand ToggleConnectCommand { get; }

    public RelayCommand StopAllCommand { get; }

    public RelayCommand RefreshDevicesCommand { get; }

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            RefreshDevices();
            return;
        }

        try
        {
            await EnsureBluetoothPermissionAsync();

            var config = await _configLoader.LoadAsync();
            _midiService.Configure(config);
            await _playerController.InitializeAsync(config);
            await RefreshFromConfigAsync(config);

            RefreshDevices();
            StatusText = $"Ready. {Tracks.Count} track(s) configured, {DeviceNames.Count} MIDI device(s) found.";
            StartLevelMeter();
            _initialized = true;
        }
        catch (Exception ex)
        {
            SetError($"Initialization failed: {ex.Message}");
            _logger.LogError(ex, "Application initialization failed");
        }
    }

    private async Task EnsureBluetoothPermissionAsync()
    {
#if ANDROID
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.Bluetooth>();
            if (status != PermissionStatus.Granted)
                await Permissions.RequestAsync<Permissions.Bluetooth>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to request Bluetooth permission");
        }
#endif
        await Task.CompletedTask;
    }

    private System.Threading.Timer? _levelTimer;

    private void StartLevelMeter()
    {
        _levelTimer = new System.Threading.Timer(
            _ => MainThread.BeginInvokeOnMainThread(UpdateLevelMeter),
            null,
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(100));
    }

    private void UpdateLevelMeter()
    {
        var raw = _playerController.GetOutputLevel();
        var decay = raw > 0.0 ? 0.9 : 0.75;
        _meterLevel = Math.Max(raw, _meterSmoothed * decay);
        _meterSmoothed = _meterLevel < 0.001 ? 0.0 : _meterLevel;

        var db = _meterSmoothed <= 0.0 ? double.NegativeInfinity : 20.0 * Math.Log10(_meterSmoothed);
        var fraction = double.IsNegativeInfinity(db) ? 0.0 : Math.Clamp((db + 60.0) / 60.0, 0.0, 1.0);
        var text = double.IsNegativeInfinity(db) ? "-∞ dB" : $"{db:F1} dB";

        MasterLevelFraction = fraction;
        MasterLevelText = text;
        OnPropertyChanged(nameof(MasterLevelFraction));
        OnPropertyChanged(nameof(MasterLevelText));
    }

    public Task RefreshFromConfigAsync(AppConfig config)
    {
        _configFaders = config.Faders;
        _configMasterFaders = config.MasterFaders;

        Tracks.Clear();
        foreach (var track in config.Tracks)
        {
            if (_playerController.Tracks.TryGetValue(track.Id, out var state))
            {
                Tracks.Add(new TrackViewModel(track.Id, track.Name, state.BaseVolume, () => TogglePlay(track.Id)));
            }
        }

        return Task.CompletedTask;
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

    private async void ToggleConnect()
    {
        try
        {
            if (IsConnected)
            {
                _midiService.Disconnect();
                IsConnected = false;
                StatusText = "Disconnected.";
            }
            else
            {
                if (string.IsNullOrWhiteSpace(SelectedDevice))
                {
                    SetError("Select a MIDI device first.");
                    return;
                }

                await EnsureBluetoothPermissionAsync();
                await _midiService.ConnectAsync(SelectedDevice!);
                IsConnected = true;
                SetInfo($"Connected to '{SelectedDevice}'. Move a fader or press a note button.");
            }
        }
        catch (Exception ex)
        {
            IsConnected = false;
            SetError(ex.Message);
            _logger.LogError(ex, "Failed to toggle MIDI connection");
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
        MainThread.BeginInvokeOnMainThread(() =>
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
        FindTrack(trackId)?.IsPlaying = _playerController.Tracks[trackId].Player.IsPlaying;
    }

    private void OnActivityObserved(object? sender, MidiActivity activity)
    {
        var text = $"MIDI: {MidiMessageFormatter.DescribeShort(activity)}";
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (activity.IsError)
                SetError(text);
            else
                SetInfo(text);
        });
    }

    private void OnFaderValueChanged(object? sender, FaderValueChangedEventArgs e)
    {
        var track = FindTrack(e.TrackId);
        if (track is null)
            return;

        var fader = _configFaders.FirstOrDefault(f => f.TrackId == e.TrackId);
        var volume = fader is null ? e.Value : fader.MinVolume + e.Value * (fader.MaxVolume - fader.MinVolume);
        _playerController.SetVolume(e.TrackId, volume);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            track.Volume = volume;
            track.IsPlaying = _playerController.Tracks[e.TrackId].Player.IsPlaying;
        });
    }

    private FaderOptions[] _configFaders = [];

    private FaderOptions[] _configMasterFaders = [];

    private void OnMasterFaderValueChanged(object? sender, MasterFaderValueChangedEventArgs e)
    {
        var masterFader = _configMasterFaders.FirstOrDefault();
        var value = masterFader is null ? e.Value : masterFader.MinVolume + e.Value * (masterFader.MaxVolume - masterFader.MinVolume);
        _playerController.SetMasterVolume(value);

        MainThread.BeginInvokeOnMainThread(() => MasterVolume = _playerController.MasterVolume);
    }

    private void OnNoteTriggered(object? sender, NoteTriggeredEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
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
            var track = FindTrack(trigger.TrackId);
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

    private TrackViewModel? FindTrack(string trackId) => Tracks.FirstOrDefault(t => t.Id == trackId);

    private void SetInfo(string message)
    {
        _statusIsError = false;
        StatusText = message;
    }

    private void SetError(string message)
    {
        _statusIsError = true;
        StatusText = message;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}