using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using MidiPlayer.Services;

namespace MidiPlayer.Desktop.ViewModels;

public sealed class MidiDebugViewModel : INotifyPropertyChanged, IDisposable
{
    private const int MaxLines = 500;
    private static readonly TimeSpan FlushInterval = TimeSpan.FromMilliseconds(80);

    private readonly MidiService _midiService;
    private readonly AppConfigLoader _configLoader;
    private readonly MainViewModel _mainViewModel;
    private readonly Func<IClipboard?> _clipboardProvider;
    private readonly ILogger<MidiDebugViewModel> _logger;
    private readonly ConcurrentQueue<MidiLogEntry> _pending = new();
    private readonly object _timerLock = new();
    private System.Threading.Timer? _flushTimer;

    private bool _isMonitoring = true;
    private bool _autoScroll = true;
    private int _totalMessages;
    private double _messagesPerSecond;
    private int _rateWindowCount;
    private DateTime _rateWindowStart = DateTime.UtcNow;
    private string _statsText = "Total: 0  |  0 msg/s";

    public MidiDebugViewModel(
        MidiService midiService,
        AppConfigLoader configLoader,
        MainViewModel mainViewModel,
        Func<IClipboard?> clipboardProvider,
        ILogger<MidiDebugViewModel> logger)
    {
        _midiService = midiService;
        _configLoader = configLoader;
        _mainViewModel = mainViewModel;
        _clipboardProvider = clipboardProvider;
        _logger = logger;
        _isMonitoring = configLoader.CurrentConfig?.MonitoringEnabled ?? true;

        _midiService.ActivityObserved += OnActivityObserved;
        _configLoader.ConfigChanged += OnConfigChanged;
        _mainViewModel.PropertyChanged += OnMainPropertyChanged;

        ToggleMonitoringCommand = new RelayCommand(() => IsMonitoring = !IsMonitoring);
        ClearCommand = new RelayCommand(Clear);
        CopyCommand = new RelayCommand(() => _ = CopyAsync());
        TestCommand = new RelayCommand(InjectTestEvents);
    }

    public ObservableCollection<MidiLogEntry> Lines { get; } = [];

    public bool IsMonitoring
    {
        get => _isMonitoring;
        private set
        {
            if (_isMonitoring == value)
                return;
            SetMonitoring(value);
            _ = PersistMonitoringAsync();
        }
    }

    private void SetMonitoring(bool value)
    {
        if (_isMonitoring == value)
            return;
        _isMonitoring = value;
        OnPropertyChanged(nameof(IsMonitoring));
        OnPropertyChanged(nameof(MonitorButtonText));
        OnPropertyChanged(nameof(MonitorAccessibilityText));
    }

    private void OnConfigChanged(object? sender, MidiPlayer.Models.AppConfig config) =>
        SetMonitoring(config.MonitoringEnabled);

    private async Task PersistMonitoringAsync()
    {
        try
        {
            var config = _configLoader.CurrentConfig;
            if (config is null)
                return;
            config.MonitoringEnabled = IsMonitoring;
            await _configLoader.SaveAsync(config);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist monitoring state");
        }
    }

    public string MonitorButtonText => IsMonitoring ? "⏸" : "▶";

    public string MonitorAccessibilityText => IsMonitoring ? "Pause monitoring" : "Resume monitoring";

    public bool AutoScroll
    {
        get => _autoScroll;
        set
        {
            if (_autoScroll == value)
                return;
            _autoScroll = value;
            OnPropertyChanged();
        }
    }

    public string StatsText
    {
        get => _statsText;
        private set
        {
            _statsText = value;
            OnPropertyChanged();
        }
    }

    public string ConnectionStatusText => _mainViewModel.ConnectionStatusText;

    public ICommand ToggleMonitoringCommand { get; }

    public ICommand ClearCommand { get; }

    public ICommand CopyCommand { get; }
    public ICommand TestCommand { get; }

    private void InjectTestEvents()
    {
        _midiService.InjectTestMessage(new MidiMessage(MidiMessageKind.NoteOn, 0, 60, 127));
        _midiService.InjectTestMessage(new MidiMessage(MidiMessageKind.ControlChange, 0, 7, 100));
        _midiService.InjectTestMessage(new MidiMessage(MidiMessageKind.ControlChange, 0, 1, 0));
        _midiService.InjectTestMessage(new MidiMessage(MidiMessageKind.ControlChange, 0, 1, 127));
        _midiService.InjectTestMessage(new MidiMessage(MidiMessageKind.ControlChange, 0, 1, 64));
        _midiService.InjectTestMessage(new MidiMessage(MidiMessageKind.PitchBend, 0, 12000, 0));
        _midiService.InjectTestMessage(new MidiMessage(MidiMessageKind.NoteOff, 0, 60, 0));
    }

    public event EventHandler? ScrollToEndRequested;

    private void OnMainPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.ConnectionStatusText))
            OnPropertyChanged(nameof(ConnectionStatusText));
    }

    private void OnActivityObserved(object? sender, MidiActivity activity)
    {
        if (!IsMonitoring)
            return;

        if (!activity.IsError)
            Interlocked.Increment(ref _totalMessages);

        _pending.Enqueue(new MidiLogEntry(MidiMessageFormatter.DescribeDetailed(activity), activity.IsError));
        StartFlushTimer();
    }

    private void StartFlushTimer()
    {
        if (_flushTimer is not null)
            return;

        lock (_timerLock)
        {
            if (_flushTimer is not null)
                return;

            _flushTimer = new System.Threading.Timer(
                _ =>
                {
                    try
                    {
                        Dispatcher.UIThread.Post(Flush);
                    }
                    catch (InvalidOperationException)
                    {
                        // Application is shutting down.
                    }
                },
                null,
                FlushInterval,
                FlushInterval);
        }
    }

    private void Flush()
    {
        var batch = new List<MidiLogEntry>();
        while (batch.Count < 200 && _pending.TryDequeue(out var entry))
            batch.Add(entry);

        if (batch.Count == 0)
            return;

        foreach (var entry in batch)
        {
            if (Lines.Count >= MaxLines)
                Lines.RemoveAt(0);
            Lines.Add(entry);
        }

        _rateWindowCount += batch.Count;
        var elapsed = (DateTime.UtcNow - _rateWindowStart).TotalSeconds;
        if (elapsed >= 1.0)
        {
            _messagesPerSecond = _rateWindowCount / elapsed;
            _rateWindowCount = 0;
            _rateWindowStart = DateTime.UtcNow;
        }

        StatsText = $"Total: {_totalMessages}  |  {_messagesPerSecond:F0} msg/s  |  {Lines.Count}/{MaxLines} lines";
        if (AutoScroll)
            ScrollToEndRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Clear()
    {
        _pending.Clear();
        Lines.Clear();
        _totalMessages = 0;
        _rateWindowCount = 0;
        _rateWindowStart = DateTime.UtcNow;
        _messagesPerSecond = 0;
        StatsText = "Total: 0  |  0 msg/s";
    }

    private async Task CopyAsync()
    {
        try
        {
            if (Lines.Count == 0)
            {
                StatsText = "Nothing to copy yet.";
                return;
            }

            var text = string.Join(Environment.NewLine, Lines.Select(line => line.Text));
            var clipboard = _clipboardProvider();
            if (clipboard is null)
            {
                StatsText = "Clipboard is unavailable.";
                return;
            }

            await clipboard.SetTextAsync(text);
            StatsText = $"Copied {Lines.Count} line(s) to clipboard.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to copy MIDI log");
            StatsText = $"Copy failed: {ex.Message}";
        }
    }

    public void Dispose()
    {
        _flushTimer?.Dispose();
        _flushTimer = null;
        _midiService.ActivityObserved -= OnActivityObserved;
        _configLoader.ConfigChanged -= OnConfigChanged;
        _mainViewModel.PropertyChanged -= OnMainPropertyChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
