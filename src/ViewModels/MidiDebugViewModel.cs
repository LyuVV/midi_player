using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using MidiPlayer.Services;

namespace MidiPlayer.ViewModels;

/// <summary>Passive MIDI monitor: buffers incoming events and shows them as readable text.</summary>
public sealed class MidiDebugViewModel : INotifyPropertyChanged, IDisposable
{
    private const int MaxLines = 500;
    private static readonly TimeSpan FlushInterval = TimeSpan.FromMilliseconds(80);

    private readonly MidiService _midiService;
    private readonly MainPageViewModel _mainViewModel;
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

    public MidiDebugViewModel(MidiService midiService, MainPageViewModel mainViewModel)
    {
        _midiService = midiService;
        _mainViewModel = mainViewModel;
        _midiService.ActivityObserved += OnActivityObserved;
        _mainViewModel.PropertyChanged += OnMainViewModelPropertyChanged;

        ToggleMonitoringCommand = new RelayCommand(() => IsMonitoring = !IsMonitoring);
        ClearCommand = new RelayCommand(Clear);
        CopyCommand = new RelayCommand(() => _ = CopyAsync());

    }

    public ObservableCollection<MidiLogEntry> Lines { get; } = [];

    public bool IsMonitoring
    {
        get => _isMonitoring;
        private set
        {
            if (_isMonitoring == value)
                return;

            _isMonitoring = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MonitorButtonText));
            OnPropertyChanged(nameof(MonitorAccessibilityText));
        }
    }

    public string MonitorButtonText => IsMonitoring ? "⏸️" : "▶️";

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

    public Color ConnectionStatusColor => _mainViewModel.ConnectionStatusColor;

    public ICommand ToggleMonitoringCommand { get; }

    public ICommand ClearCommand { get; }

    public ICommand CopyCommand { get; }

    public event EventHandler? ScrollToEndRequested;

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
                        MainThread.BeginInvokeOnMainThread(Flush);
                    }
                    catch (InvalidOperationException)
                    {
                        // The app window is not ready yet or is already closing.
                    }
                },
                null,
                FlushInterval,
                FlushInterval);
        }
    }

    private void OnMainViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainPageViewModel.ConnectionStatusText))
            OnPropertyChanged(nameof(ConnectionStatusText));
        else if (e.PropertyName is nameof(MainPageViewModel.ConnectionStatusColor))
            OnPropertyChanged(nameof(ConnectionStatusColor));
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
            var text = string.Join(Environment.NewLine, Lines.Select(line => line.Text));
            if (text.Length == 0)
            {
                StatsText = "Nothing to copy yet.";
                return;
            }

            await Clipboard.Default.SetTextAsync(text);
            StatsText = $"Copied {Lines.Count} line(s) to clipboard.";
        }
        catch (Exception ex)
        {
            StatsText = $"Copy failed: {ex.Message}";
        }
    }

    public void Dispose()
    {
        _flushTimer?.Dispose();
        _flushTimer = null;
        _midiService.ActivityObserved -= OnActivityObserved;
        _mainViewModel.PropertyChanged -= OnMainViewModelPropertyChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
