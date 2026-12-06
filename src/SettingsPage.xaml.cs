using MidiPlayer.Models;
using MidiPlayer.ViewModels;

namespace MidiPlayer;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel _viewModel;
    private bool _loaded;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_loaded)
            return;

        _loaded = true;
        await _viewModel.LoadAsync();
    }

    private void OnAddTrackClicked(object? sender, EventArgs e) => _viewModel.AddTrack();

    private async void OnBrowseTrackClicked(object? sender, EventArgs e)
    {
        var track = GetItem<TrackOptions>(sender);
        try
        {
            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select audio file",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    [DevicePlatform.Android] = (string[])["*/*"],
                    [DevicePlatform.WinUI] = (string[])[".mp3", ".wav", ".ogg", ".flac", ".m4a", ".aac", ".wma"],
                }),
            });
            if (result is null)
                return;

#if ANDROID
            var targetDirectory = Path.Combine(FileSystem.AppDataDirectory, "audio");
            Directory.CreateDirectory(targetDirectory);
            var targetPath = Path.Combine(targetDirectory, result.FileName);
            await using var source = await result.OpenReadAsync();
            await using var destination = File.Create(targetPath);
            await source.CopyToAsync(destination);
            track.File = targetPath;
#else
            track.File = result.FullPath;
#endif
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", $"Failed to pick file: {ex.Message}", "OK");
        }
    }

    private void OnRemoveTrackClicked(object? sender, EventArgs e) =>
        _viewModel.RemoveTrack(GetItem<TrackOptions>(sender));

    private void OnAddFaderClicked(object? sender, EventArgs e) => _viewModel.AddFader();

    private void OnRemoveFaderClicked(object? sender, EventArgs e) =>
        _viewModel.RemoveFader(GetItem<FaderOptions>(sender));

    private void OnAddMasterFaderClicked(object? sender, EventArgs e) => _viewModel.AddMasterFader();

    private void OnRemoveMasterFaderClicked(object? sender, EventArgs e) =>
        _viewModel.RemoveMasterFader(GetItem<FaderOptions>(sender));

    private void OnAddNoteTriggerClicked(object? sender, EventArgs e) => _viewModel.AddNoteTrigger();

    private void OnRemoveNoteTriggerClicked(object? sender, EventArgs e) =>
        _viewModel.RemoveNoteTrigger(GetItem<NoteTriggerOptions>(sender));

    private async void OnCreateProfileClicked(object? sender, EventArgs e) => await _viewModel.CreateProfileAsync();

    private async void OnDeleteProfileClicked(object? sender, EventArgs e) => await _viewModel.DeleteProfileAsync();

    private async void OnSaveClicked(object? sender, EventArgs e) => await _viewModel.SaveAsync();

    private static T GetItem<T>(object? sender) where T : class =>
        ((sender as Button)?.BindingContext as T)
        ?? throw new InvalidOperationException($"Expected {typeof(T).Name} as button binding context.");
}