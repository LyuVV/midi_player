namespace MidiPlayer.Services;

public static class AudioTrackPlayerFactory
{
    public static IAudioTrackPlayer Create() =>
#if ANDROID
        new Platforms.Android.AndroidAudioTrackPlayer();
#else
        new Platforms.Windows.WindowsAudioTrackPlayer();
#endif
}
