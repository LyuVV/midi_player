using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace MidiPlayer.Desktop.ViewModels;

public sealed class TrackViewModel : INotifyPropertyChanged
{
    private bool _isPlaying;
    private double _volume;

    public TrackViewModel(string id, string name, double volume, Action toggle)
    {
        Id = id;
        Name = name;
        _volume = volume;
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

    public double Volume
    {
        get => _volume;
        set
        {
            if (Math.Abs(_volume - value) < 0.0001)
                return;
            _volume = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(VolumeText));
        }
    }

    public string VolumeText => $"{_volume * 100:F0}%";

    public ICommand ToggleCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
