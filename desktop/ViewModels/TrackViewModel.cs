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
    private readonly Action<double> _setVolume;

    public TrackViewModel(
        string id,
        string name,
        double volume,
        double[] waveform,
        IEnumerable<TrackButtonViewModel> buttons,
        Action<double> setVolume,
        Action<double> seek)
    {
        Id = id;
        Name = name;
        _volume = volume;
        Waveform = waveform;
        Buttons = new ObservableCollection<TrackButtonViewModel>(buttons);
        _setVolume = setVolume;
        SeekCommand = new ParameterRelayCommand(parameter =>
        {
            var value = Convert.ToDouble(parameter);
            if (value < 0)
            {
                IsScrubbing = false;
                return;
            }
            IsScrubbing = true;
            seek(value);
        });
    }

    public string Id { get; }

    public string Name { get; }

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

    public ICommand SeekCommand { get; }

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

    public void SetPosition(double fraction) => PositionFraction = Math.Clamp(fraction, 0.0, 1.0);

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
