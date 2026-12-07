using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace MidiPlayer.Desktop.ViewModels;

public sealed class TrackViewModel : INotifyPropertyChanged
{
    private bool _isPlaying;
    private double _volume;
    private readonly Action<double> _setVolume;

    public TrackViewModel(string id, string name, double volume, Action<double> setVolume, Action toggle)
    {
        Id = id;
        Name = name;
        _volume = volume;
        _setVolume = setVolume;
        ToggleCommand = new RelayCommand(toggle);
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

    public ICommand ToggleCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
