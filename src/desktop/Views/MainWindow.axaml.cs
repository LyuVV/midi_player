using System.Reflection;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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

        DataContext = mainViewModel;
        TracksView.DataContext = mainViewModel;
        SetupView.DataContext = mainViewModel;
        DebugView.DataContext = debugViewModel;
        SettingsView.DataContext = settingsViewModel;

        AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Bubble, true);
        AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Bubble, true);
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private async void OnLoaded(object? sender, EventArgs e)
    {
        await _mainViewModel.InitializeAsync();
        await _settingsViewModel.LoadAsync();
    }

    private static TriggerButton? FindTriggerButton(object? source)
    {
        var control = source as Control;
        while (control is not null)
        {
            if (control is TriggerButton button)
                return button;
            control = control.Parent as Control;
        }
        return null;
    }

    private void OnPointerPressed(object? sender, PointerEventArgs e)
    {
        var button = FindTriggerButton(e.Source);
        if (button?.PressedCommand?.CanExecute(null) == true)
            button.PressedCommand.Execute(null);
    }

    private void OnPointerReleased(object? sender, PointerEventArgs e)
    {
        var button = FindTriggerButton(e.Source);
        if (button?.ReleasedCommand?.CanExecute(null) == true)
            button.ReleasedCommand.Execute(null);
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _debugViewModel.Dispose();
        _mainViewModel.Dispose();
    }
}
