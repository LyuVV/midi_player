using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace MidiPlayer.ViewModels;

public sealed class TrackViewModel : INotifyPropertyChanged
{
    private bool _isPlaying;
    private double _volume;

    public TrackViewModel(string id, string name, double volume, Action togglePlay)
    {
        Id = id;
        Name = name;
        _volume = volume;
        PlayCommand = new RelayCommand(togglePlay);
    }

    public string Id { get; }

    public string Name { get; }

    public ICommand PlayCommand { get; }

    public bool IsPlaying
    {
        get => _isPlaying;
        set
        {
            if (_isPlaying == value)
                return;
            _isPlaying = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PlayButtonText));
        }
    }

    public string PlayButtonText => IsPlaying ? "Pause" : "Play";

    public double Volume
    {
        get => _volume;
        set
        {
            value = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(_volume - value) < 0.0001)
                return;
            _volume = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(VolumeText));
        }
    }

    public string VolumeText => $"Volume: {_volume * 100:F0}%";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}