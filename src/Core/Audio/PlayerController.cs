using Microsoft.Extensions.Logging;
using MidiPlayer.Models;

namespace MidiPlayer.Services;

public sealed class PlayerController : IDisposable
{
    private readonly ILogger<PlayerController> _logger;
    private readonly IAppEnvironment _environment;
    private readonly Func<IAudioTrackPlayer> _playerFactory;
    private readonly Dictionary<string, TrackState> _tracks = new(StringComparer.Ordinal);
    private double _masterVolume = 1.0;
    private bool _initialized;

    public PlayerController(
        ILogger<PlayerController> logger,
        IAppEnvironment environment,
        Func<IAudioTrackPlayer> playerFactory)
    {
        _logger = logger;
        _environment = environment;
        _playerFactory = playerFactory;
    }

    public IReadOnlyDictionary<string, TrackState> Tracks => _tracks;

    public async Task InitializeAsync(AppConfig config)
    {
        if (_initialized)
            return;

        foreach (var track in config.Tracks)
        {
            try
            {
                var path = await TrackPathResolver.ResolveAsync(track.File, _environment, _logger);
                var player = _playerFactory();
                player.Load(path);
                player.SetLoop(track.Loop);
                var baseVolume = Math.Clamp(track.DefaultVolume, 0.0, 1.0);
                player.Volume = baseVolume * _masterVolume;
                var envelope = RmsEnvelope.FromFile(path);
                _tracks.Add(track.Id, new TrackState(track, player, envelope) { BaseVolume = baseVolume });
                _logger.LogInformation("Loaded track '{Id}' from {Path}", track.Id, path);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load track '{Id}' from '{File}'", track.Id, track.File);
            }
        }

        _initialized = true;
    }

    public async Task ReinitializeAsync(AppConfig config)
    {
        Dispose();
        _initialized = false;
        await InitializeAsync(config);
    }

    public void TogglePlay(string trackId)
    {
        if (!TryGetState(trackId, out var state))
            return;

        if (state.Player.IsPlaying)
            state.Player.Pause();
        else
            state.Player.Play();
    }

    public void Play(string trackId)
    {
        if (TryGetState(trackId, out var state))
            state.Player.Play();
    }

    public void Stop(string trackId)
    {
        if (TryGetState(trackId, out var state))
            state.Player.Stop();
    }

    public void Pause(string trackId)
    {
        if (TryGetState(trackId, out var state))
            state.Player.Pause();
    }

    public void Restart(string trackId)
    {
        if (TryGetState(trackId, out var state))
            state.Player.Restart();
    }

    public void StopAll()
    {
        foreach (var state in _tracks.Values)
            state.Player.Stop();
    }

    public void SetVolume(string trackId, double value)
    {
        if (!TryGetState(trackId, out var state))
            return;

        state.BaseVolume = Math.Clamp(value, 0.0, 1.0);
        state.Player.Volume = state.BaseVolume * _masterVolume;
    }

    public void SetMasterVolume(double value)
    {
        _masterVolume = Math.Clamp(value, 0.0, 1.0);
        foreach (var state in _tracks.Values)
            state.Player.Volume = state.BaseVolume * _masterVolume;
    }

    public TimeSpan GetPosition(string trackId) =>
        _tracks.TryGetValue(trackId, out var state) ? state.Player.Position : TimeSpan.Zero;

    public void SetPosition(string trackId, TimeSpan position)
    {
        if (!TryGetState(trackId, out var state))
            return;

        var duration = state.Envelope is null
            ? TimeSpan.Zero
            : TimeSpan.FromSeconds(state.Envelope.Samples.Count * state.Envelope.WindowSeconds);
        var target = duration > TimeSpan.Zero
            ? TimeSpan.FromTicks(Math.Clamp(position.Ticks, 0, duration.Ticks))
            : position;
        state.Player.SetPosition(target);
    }

    public TimeSpan GetDuration(string trackId) =>
        _tracks.TryGetValue(trackId, out var state) && state.Envelope is not null
            ? TimeSpan.FromSeconds(state.Envelope.Samples.Count * state.Envelope.WindowSeconds)
            : TimeSpan.Zero;

    public double GetOutputLevel()
    {
        double max = 0.0;
        foreach (var state in _tracks.Values)
        {
            if (!state.Player.IsPlaying || state.Envelope is null)
                continue;

            var rms = state.Envelope.RmsAt(state.Player.Position) * state.BaseVolume * _masterVolume;
            max = Math.Max(max, rms);
        }
        return max;
    }

    public double GetVolume(string trackId) => TryGetState(trackId, out var state) ? state.BaseVolume : 0.0;

    public double MasterVolume => _masterVolume;

    public void Dispose()
    {
        foreach (var state in _tracks.Values)
            state.Player.Dispose();
        _tracks.Clear();
    }

    private bool TryGetState(string trackId, out TrackState state) =>
        _tracks.TryGetValue(trackId, out state!);

    public sealed class TrackState(TrackOptions options, IAudioTrackPlayer player, RmsEnvelope? envelope)
    {
        public TrackOptions Options { get; } = options;

        public IAudioTrackPlayer Player { get; } = player;

        public RmsEnvelope? Envelope { get; } = envelope;

        public double BaseVolume { get; set; }
    }
}
