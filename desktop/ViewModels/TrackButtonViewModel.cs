using System.Windows.Input;

namespace MidiPlayer.Desktop.ViewModels;

public sealed record TrackButtonViewModel(string Label, ICommand Command);
