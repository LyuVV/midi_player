namespace MidiPlayer.Services;

public interface IAudioTrackPlayer : IDisposable
{
    bool IsPlaying { get; }

    TimeSpan Position { get; }

    TimeSpan Duration { get; }

    void Load(string filePath);

    void Play();

    void Pause();

    void Stop();

    void Restart();

    void SetPosition(TimeSpan position);

    double Volume { get; set; }

    void SetLoop(bool loop);
}
