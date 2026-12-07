using Microsoft.Extensions.Logging;
using MidiPlayer.Services;
using MidiPlayer.ViewModels;

namespace MidiPlayer;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if DEBUG
		builder.Logging.AddDebug();
#endif

		builder.Services.AddSingleton<Services.IAppEnvironment, MauiAppEnvironment>();
		builder.Services.AddSingleton<AppConfigLoader>();
		builder.Services.AddSingleton<Func<IAudioTrackPlayer>>(_ => () => AudioTrackPlayerFactory.Create());
#if ANDROID
		builder.Services.AddSingleton<IMidiInputProvider, MidiPlayer.Platforms.Android.AndroidMidiInputProvider>();
#else
		builder.Services.AddSingleton<IMidiInputProvider, MidiPlayer.Platforms.Windows.WindowsMidiInputProvider>();
#endif
		builder.Services.AddSingleton<MidiService>();
		builder.Services.AddSingleton<PlayerController>();
		builder.Services.AddSingleton<MainPageViewModel>();
		builder.Services.AddSingleton<SettingsViewModel>();
		builder.Services.AddSingleton<MidiDebugViewModel>();
		builder.Services.AddSingleton<TracksPage>();
		builder.Services.AddSingleton<MidiSetupPage>();
		builder.Services.AddSingleton<MidiDebugPage>();
		builder.Services.AddSingleton<SettingsPage>();
		builder.Services.AddSingleton<MainTabbedPage>();

		return builder.Build();
	}
}
