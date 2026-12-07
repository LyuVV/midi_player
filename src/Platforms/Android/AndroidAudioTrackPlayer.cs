using Android.Media;
using MidiPlayer.Services;

namespace MidiPlayer.Platforms.Android;

public sealed class AndroidAudioTrackPlayer : IAudioTrackPlayer
{
    private readonly MediaPlayer _player = new();
    private double _volume = 1.0;

    public bool IsPlaying => _player.IsPlaying;

    public TimeSpan Position => TimeSpan.FromMilliseconds(_player.CurrentPosition);

    public TimeSpan Duration => TimeSpan.FromMilliseconds(_player.Duration);

    public void Load(string filePath)
    {
        _player.Reset();
        _player.SetDataSource(filePath);
        _player.Prepare();
    }

    public void Play()
    {
        if (!_player.IsPlaying)
            _player.Start();
    }

    public void Pause() => _player.Pause();

    public void Stop()
    {
        _player.Pause();
        _player.SeekTo(0);
    }

    public void SetPosition(TimeSpan position) => _player.SeekTo((int)position.TotalMilliseconds);

    public void Restart()
    {
        _player.SeekTo(0);
        _player.Start();
    }

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0.0, 1.0);
            _player.SetVolume((float)_volume, (float)_volume);
        }
    }

    public void SetLoop(bool loop) => _player.Looping = loop;

    public void Dispose() => _player.Release();
}