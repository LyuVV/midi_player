using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace MidiPlayer.Desktop.ViewModels;

public sealed class TrackViewModel : INotifyPropertyChanged
{
    private bool _isPlaying;
    private bool _isSelected;
    private double _volume;
    private double _positionFraction;
    private double _seekPosition;
    private readonly Action<double> _setVolume;
    private readonly Action<double> _seek;

    public TrackViewModel(
        string id,
        string name,
        int number,
        double volume,
        double[] waveform,
        IEnumerable<TrackButtonViewModel> buttons,
        Action<double> setVolume,
        Action<double> seek)
    {
        Id = id;
        Name = name;
        Number = number;
        _volume = volume;
        Waveform = waveform;
        Buttons = new ObservableCollection<TrackButtonViewModel>(buttons);
        _setVolume = setVolume;
        _seek = seek;
    }

    public string Id { get; }

    public string Name { get; }

    public int Number { get; }

    public bool IsPlaying
    {
        get => _isPlaying;
        set
        {
            if (_isPlaying == value)
                return;
            _isPlaying = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Displayed volume, updated from MIDI or controller code.</summary>
    public double Volume
    {
        get => _volume;
        set
        {
            if (Math.Abs(_volume - value) < 0.0001)
                return;
            _volume = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SliderVolume));
            OnPropertyChanged(nameof(VolumeText));
        }
    }

    /// <summary>Bound to the UI slider; changes are forwarded to the audio player.</summary>
    public double SliderVolume
    {
        get => _volume;
        set
        {
            if (Math.Abs(_volume - value) < 0.0001)
                return;
            _volume = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Volume));
            OnPropertyChanged(nameof(VolumeText));
            _setVolume(value);
        }
    }

    public string VolumeText => $"{_volume * 100:F0}%";

    public ObservableCollection<TrackButtonViewModel> Buttons { get; }

    /// <summary>Bound to the slider over the waveform. Moving it scrubs the track.</summary>
    public double SeekPosition
    {
        get => _seekPosition;
        set
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(_seekPosition - clamped) < 0.00001)
                return;
            _seekPosition = clamped;
            OnPropertyChanged();
            IsScrubbing = true;
            LastSeekChangeUtc = DateTime.UtcNow;
            PositionFraction = clamped;
            _seek(clamped);
        }
    }

    public double[] Waveform { get; }

    public double PositionFraction
    {
        get => _positionFraction;
        private set
        {
            if (Math.Abs(_positionFraction - value) < 0.001)
                return;
            _positionFraction = value;
            OnPropertyChanged();
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public TimeSpan? PendingPosition { get; private set; }

    public bool IsScrubbing { get; private set; }

    public DateTime LastSeekChangeUtc { get; private set; }

    public void SetPosition(double fraction)
    {
        var clamped = Math.Clamp(fraction, 0.0, 1.0);
        PositionFraction = clamped;
        if (IsScrubbing)
            return;
        if (Math.Abs(_seekPosition - clamped) < 0.00001)
            return;
        _seekPosition = clamped;
        OnPropertyChanged(nameof(SeekPosition));
    }

    public void EndSeek() => IsScrubbing = false;

    public double LevelAtPosition()
    {
        if (Waveform.Length == 0)
            return 0.0;
        var index = Math.Clamp((int)(PositionFraction * Waveform.Length), 0, Waveform.Length - 1);
        return Waveform[index];
    }

    public void SetPendingPosition(TimeSpan position, double fraction)
    {
        PendingPosition = position;
        SetPosition(fraction);
    }

    public void ClearPendingPosition() => PendingPosition = null;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
