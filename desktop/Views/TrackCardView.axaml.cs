using Avalonia.Controls;
using Avalonia.Input;
using MidiPlayer.Desktop.ViewModels;

namespace MidiPlayer.Desktop.Views;

public partial class TrackCardView : UserControl
{
    public TrackCardView() => InitializeComponent();

    private void OnSeekPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (sender is Slider slider && slider.DataContext is TrackViewModel track)
            track.EndSeek();
    }
}
