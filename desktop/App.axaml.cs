using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MidiPlayer.Desktop.Services;
using MidiPlayer.Desktop.ViewModels;
using MidiPlayer.Desktop.Views;
using MidiPlayer.Services;

namespace MidiPlayer.Desktop;

public partial class App : Application
{
    private ServiceProvider? _services;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        _services = BuildServices();
        var window = _services.GetRequiredService<MainWindow>();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = window;
            desktop.Exit += (_, _) => _services.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAppEnvironment, DesktopAppEnvironment>();
        services.AddSingleton(typeof(ILogger<>), typeof(TraceLogger<>));
        services.AddSingleton<IMidiInputProvider, DesktopMidiInputProvider>();
        services.AddSingleton<SystemVolumeService>();
        services.AddSingleton<MidiService>();
        services.AddSingleton<Func<IAudioTrackPlayer>>(_ => () => new WasapiAudioTrackPlayer());
        services.AddSingleton<AppConfigLoader>();
        services.AddSingleton<PlayerController>();
        services.AddSingleton<Func<IClipboard?>>(_ => () =>
            Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop &&
            desktop.MainWindow is not null
                ? TopLevel.GetTopLevel(desktop.MainWindow)?.Clipboard
                : null);
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MidiDebugViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainWindow>();
        return services.BuildServiceProvider();
    }
}
