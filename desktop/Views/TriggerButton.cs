using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace MidiPlayer.Desktop.Views;

/// <summary>Marker button carrying press/release commands (handled at window level).</summary>
public sealed class TriggerButton : Button
{
    public static readonly StyledProperty<ICommand?> PressedCommandProperty =
        AvaloniaProperty.Register<TriggerButton, ICommand?>(nameof(PressedCommand));

    public static readonly StyledProperty<ICommand?> ReleasedCommandProperty =
        AvaloniaProperty.Register<TriggerButton, ICommand?>(nameof(ReleasedCommand));

    public ICommand? PressedCommand
    {
        get => GetValue(PressedCommandProperty);
        set => SetValue(PressedCommandProperty, value);
    }

    public ICommand? ReleasedCommand
    {
        get => GetValue(ReleasedCommandProperty);
        set => SetValue(ReleasedCommandProperty, value);
    }
}
