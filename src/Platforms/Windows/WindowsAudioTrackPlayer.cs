using Windows.Media.Core;
using Windows.Media.Playback;
using MidiPlayer.Services;

namespace MidiPlayer.Platforms.Windows;

public sealed class WindowsAudioTrackPlayer : IAudioTrackPlayer
{
    private readonly MediaPlayer _player = new();

    public bool IsPlaying => _player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing;

    public TimeSpan Position => _player.PlaybackSession.Position;

    public TimeSpan Duration => _player.PlaybackSession.NaturalDuration;

    public void Load(string filePath)
    {
        _player.Source = MediaSource.CreateFromUri(new Uri(filePath, UriKind.Absolute));
    }

    public void Play() => _player.Play();

    public void Pause() => _player.Pause();

    public void Stop()
    {
        _player.Pause();
        _player.Position = TimeSpan.Zero;
    }

    public void SetPosition(TimeSpan position) => _player.Position = position;

    public void Restart()
    {
        _player.Position = TimeSpan.Zero;
        _player.Play();
    }

    public double Volume
    {
        get => _player.Volume;
        set => _player.Volume = Math.Clamp(value, 0.0, 1.0);
    }

    public void SetLoop(bool loop) => _player.IsLoopingEnabled = loop;

    public void Dispose() => _player.Dispose();
}