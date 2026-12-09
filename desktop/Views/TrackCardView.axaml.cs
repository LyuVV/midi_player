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

    private void OnTriggerPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Button button && e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
            e.Pointer.Capture(button);
    }

    private void OnTriggerPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        ReleaseHold(sender);
    }

    private void OnTriggerPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        ReleaseHold(sender);
    }

    private static void ReleaseHold(object? sender)
    {
        if (sender is Button button &&
            button.DataContext is TrackButtonViewModel trigger &&
            trigger.ReleasedCommand?.CanExecute(null) == true)
        {
            trigger.ReleasedCommand.Execute(null);
        }
    }
}
