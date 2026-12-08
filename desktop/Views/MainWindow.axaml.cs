using System.Reflection;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MidiPlayer.Desktop.ViewModels;

namespace MidiPlayer.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _mainViewModel;
    private readonly MidiDebugViewModel _debugViewModel;
    private readonly SettingsViewModel _settingsViewModel;

    public MainWindow(
        MainViewModel mainViewModel,
        MidiDebugViewModel debugViewModel,
        SettingsViewModel settingsViewModel)
    {
        InitializeComponent();

        var version = typeof(MainWindow).Assembly.GetName().Version;
        Title = version is null ? "MidiPlayer" : $"MidiPlayer {version.Major}.{version.Minor}.{version.Build}";
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://MidiPlayer.Desktop/Assets/appicon.ico")));

        _mainViewModel = mainViewModel;
        _debugViewModel = debugViewModel;
        _settingsViewModel = settingsViewModel;

        TracksView.DataContext = mainViewModel;
        SetupView.DataContext = mainViewModel;
        DebugView.DataContext = debugViewModel;
        SettingsView.DataContext = settingsViewModel;

        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private async void OnLoaded(object? sender, EventArgs e)
    {
        await _mainViewModel.InitializeAsync();
        await _settingsViewModel.LoadAsync();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _debugViewModel.Dispose();
        _mainViewModel.Dispose();
    }
}
