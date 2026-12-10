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
    private string? _filePath;

    public bool IsPlaying
    {
        get { lock (_gate) return _isPlaying; }
    }

    public TimeSpan Position
    {
        get { lock (_gate) return _reader?.CurrentTime ?? TimeSpan.Zero; }
    }

    public TimeSpan Duration
    {
        get { lock (_gate) return _reader?.TotalTime ?? TimeSpan.Zero; }
    }

    public void Load(string filePath)
    {
        lock (_gate)
        {
            DisposeCore();
            _filePath = filePath;
            _reader = new AudioFileReader(filePath);
            _volume = new VolumeSampleProvider(_reader.ToSampleProvider())
            {
                Volume = (float)_volumeValue,
            };
            _disposed = false;
        }
    }

    public void Play()
    {
        lock (_gate)
        {
            if (_reader is null || _volume is null)
                throw new InvalidOperationException("Load must be called before Play.");

            if (_reader.CurrentTime >= _reader.TotalTime - TimeSpan.FromMilliseconds(20))
                ResetReader();

            if (_output is null)
            {
                _output = new WasapiOut();
                _output.Init(_volume);
                _output.PlaybackStopped += OnPlaybackStopped;
            }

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
            _manualStop = true;
            _isPlaying = false;
            DisposeOutput();
        }
    }

    public void Restart()
    {
        Stop();
        SetPosition(TimeSpan.Zero);
        Play();
    }

    public void SetPosition(TimeSpan position)
    {
        lock (_gate)
        {
            if (_reader is null)
                return;
            _reader.CurrentTime = TimeSpan.FromTicks(
                Math.Clamp(position.Ticks, 0, Math.Max(0L, _reader.TotalTime.Ticks)));
        }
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
            if (_disposed || _output is null)
                return;

            if (_manualStop || !_loop || _reader is null)
            {
                _isPlaying = false;
                DisposeOutput();
                return;
            }

            _reader.Position = 0;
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

    private void DisposeOutput()
    {
        if (_output is null)
            return;

        _output.PlaybackStopped -= OnPlaybackStopped;
        _output.Dispose();
        _output = null;
    }

    private void ResetReader()
    {
        if (_filePath is null)
            return;

        DisposeOutput();
        _volume = null;
        _reader?.Dispose();
        _reader = new AudioFileReader(_filePath);
        _volume = new VolumeSampleProvider(_reader.ToSampleProvider())
        {
            Volume = (float)_volumeValue,
        };
    }

    private void DisposeCore()
    {
        DisposeOutput();
        _volume = null;
        _reader?.Dispose();
        _reader = null;
        _isPlaying = false;
    }
}
