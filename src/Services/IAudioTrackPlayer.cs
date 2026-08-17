namespace MidiPlayer.Services;

public interface IAudioTrackPlayer : IDisposable
{
    bool IsPlaying { get; }

    TimeSpan Position { get; }

    void Load(string filePath);

    void Play();

    void Pause();

    void Stop();

    void Restart();

    double Volume { get; set; }

    void SetLoop(bool loop);
}

public static class AudioTrackPlayerFactory
{
    public static IAudioTrackPlayer Create()
    {
#if ANDROID
        return new Platforms.Android.AndroidAudioTrackPlayer();
#else
        return new Platforms.Windows.WindowsAudioTrackPlayer();
#endif
    }
}
