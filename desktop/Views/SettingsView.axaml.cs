using Avalonia.Controls;
using Avalonia.Platform.Storage;
using MidiPlayer.Models;
using MidiPlayer.Desktop.ViewModels;

namespace MidiPlayer.Desktop.Views;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void OnFileLostFocus(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is not TextBox textBox || textBox.DataContext is not TrackOptions track)
            return;
        if (DataContext is SettingsViewModel viewModel)
            viewModel.SetTrackFile(track, track.File);
    }

    private async void OnBrowseAudioClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not TrackOptions track)
            return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider.CanOpen != true)
            return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select audio file",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Audio")
                {
                    Patterns = ["*.wav", "*.mp3", "*.ogg", "*.flac", "*.m4a", "*.aac"],
                },
            ],
        });

        var file = files.FirstOrDefault();
        if (file is null)
            return;

        var path = file.TryGetLocalPath() ?? file.Path.AbsolutePath;
        if (DataContext is SettingsViewModel viewModel)
            viewModel.SetTrackFile(track, path);
        else
            track.File = path;
    }
}
