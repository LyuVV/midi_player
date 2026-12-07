using MidiPlayer.Services;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MidiPlayer.Desktop.Services;

/// <summary>Single-track WASAPI player. Windows mixes several instances through the shared audio session.</summary>
public sealed class WasapiAudioTrackPlayer : IAudioTrackPlayer
{
    private readonly object _gate = new();
    private AudioFileReader? _reader;
    private VolumeSampleProvider? _volume;
    private WasapiOut? _output;
    private bool _loop;
    private bool _isPlaying;
    private bool _manualStop;
    private bool _disposed;
    private double _volumeValue = 1.0;

    public bool IsPlaying
    {
        get { lock (_gate) return _isPlaying; }
    }

    public TimeSpan Position
    {
        get { lock (_gate) return _reader?.CurrentTime ?? TimeSpan.Zero; }
    }

    public void Load(string filePath)
    {
        lock (_gate)
        {
            DisposeCore();
            _reader = new AudioFileReader(filePath);
            _volume = new VolumeSampleProvider(_reader.ToSampleProvider())
            {
                Volume = (float)_volumeValue,
            };
        }
    }

    public void Play()
    {
        lock (_gate)
        {
            if (_reader is null || _volume is null)
                throw new InvalidOperationException("Load must be called before Play.");

            if (_output is null)
            {
                _output = new WasapiOut();
                _output.Init(_volume);
                _output.PlaybackStopped += OnPlaybackStopped;
            }

            if (_loop && _reader.Position >= _reader.Length)
                _reader.Position = 0;

            _manualStop = false;
            _output.Play();
            _isPlaying = true;
        }
    }

    public void Pause()
    {
        lock (_gate)
        {
            if (_output is null)
                return;

            _output.Pause();
            _isPlaying = false;
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_output is null)
                return;

            _manualStop = true;
            _output.Stop();
            _isPlaying = false;
        }
    }

    public void Restart()
    {
        Stop();
        lock (_gate)
        {
            if (_reader is not null)
                _reader.Position = 0;
        }
        Play();
    }

    public double Volume
    {
        get { lock (_gate) return _volumeValue; }
        set
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            lock (_gate)
            {
                _volumeValue = clamped;
                if (_volume is not null)
                    _volume.Volume = (float)clamped;
            }
        }
    }

    public void SetLoop(bool loop)
    {
        lock (_gate)
            _loop = loop;
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        lock (_gate)
        {
            if (_disposed || _manualStop || !_loop || _reader is null || _output is null)
            {
                _isPlaying = false;
                return;
            }

            _reader.Position = 0;
            _manualStop = false;
            _output.Play();
            _isPlaying = true;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            DisposeCore();
        }
    }

    private void DisposeCore()
    {
        if (_output is not null)
        {
            _output.PlaybackStopped -= OnPlaybackStopped;
            _output.Dispose();
            _output = null;
        }

        _volume = null;
        _reader?.Dispose();
        _reader = null;
        _isPlaying = false;
    }
}
