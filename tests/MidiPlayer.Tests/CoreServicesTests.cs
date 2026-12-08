using Microsoft.Extensions.Logging.Abstractions;
using MidiPlayer.Models;
using MidiPlayer.Services;
using Xunit;

namespace MidiPlayer.Tests;

public sealed class CoreServicesTests
{
    private const string SeedConfig = """
    {
      "Tracks": [ { "Id": "track1", "Name": "Track 1", "File": "Audio/test.wav", "DefaultVolume": 0.5 } ],
      "Faders": [],
      "MasterFaders": [],
      "NoteTriggers": []
    }
    """;

    private static TestAppEnvironment CreateEnvironment(string seed = SeedConfig)
    {
        var environment = new TestAppEnvironment(
            Path.Combine(Path.GetTempPath(), "midiplayer-tests-" + Guid.NewGuid().ToString("N")));
        environment.AddAsset("appsettings.json", seed);
        return environment;
    }

    [Fact]
    public async Task ConfigLoader_SeedsDefaultProfileAndRoundTripsChanges()
    {
        using var environment = CreateEnvironment();
        var loader = new AppConfigLoader(NullLogger<AppConfigLoader>.Instance, environment);

        var config = await loader.LoadAsync();

        Assert.Single(config.Tracks);
        Assert.Equal("Default", loader.ActiveProfile);
        Assert.Equal(1, config.SchemaVersion);
        Assert.True(File.Exists(Path.Combine(environment.AppDataDirectory, "profiles", "Default.json")));

        config.Tracks[0].Name = "Renamed";
        await loader.SaveAsync(config);
        var reloaded = await loader.LoadAsync();
        Assert.Equal("Renamed", reloaded.Tracks[0].Name);
    }

    [Fact]
    public async Task ConfigLoader_CreatesSwitchesAndDeletesProfiles()
    {
        using var environment = CreateEnvironment();
        var loader = new AppConfigLoader(NullLogger<AppConfigLoader>.Instance, environment);
        await loader.LoadAsync();

        await loader.CreateProfileAsync("Second", new AppConfig
        {
            Tracks = [new TrackOptions { Id = "t", Name = "T", File = "Audio/test.wav" }],
        });
        await loader.SwitchProfileAsync("Second");

        Assert.Equal("Second", loader.ActiveProfile);
        Assert.Equal(new[] { "Default", "Second" }, await loader.GetProfileNamesAsync());

        await loader.DeleteProfileAsync("Second");
        Assert.Equal("Default", loader.ActiveProfile);
        Assert.Equal(new[] { "Default" }, await loader.GetProfileNamesAsync());
    }

    [Fact]
    public async Task ConfigLoader_RejectsDuplicateTrackIds()
    {
        const string duplicateSeed = """
        {
          "Tracks": [
            { "Id": "track1", "Name": "A", "File": "Audio/a.wav" },
            { "Id": "track1", "Name": "B", "File": "Audio/b.wav" }
          ]
        }
        """;
        using var environment = CreateEnvironment(duplicateSeed);
        var loader = new AppConfigLoader(NullLogger<AppConfigLoader>.Instance, environment);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await loader.LoadAsync());
    }

    [Fact]
    public async Task ConfigLoader_PreservesUnicodePaths()
    {
        const string path = "D:\\Theatre\\Агата\\track.mp3";
        var seed = $$"""
        {
          "Tracks": [ { "Id": "t", "Name": "T", "File": {{System.Text.Json.JsonSerializer.Serialize(path)}} } ]
        }
        """;
        using var environment = CreateEnvironment(seed);
        var loader = new AppConfigLoader(NullLogger<AppConfigLoader>.Instance, environment);

        var config = await loader.LoadAsync();
        Assert.Equal(path, config.Tracks[0].File);

        await loader.SaveAsync(config);
        Assert.Equal(path, (await loader.LoadAsync()).Tracks[0].File);
    }

    [Fact]
    public async Task ConfigLoader_NormalizesCyrillicLookalikeTypes()
    {
        const string seed = """
        {
          "Tracks": [ { "Id": "t", "Name": "T", "File": "Audio/t.wav" } ],
          "Faders": [ { "Type": "СС", "Channel": 0, "Control": 7, "TrackId": "t" } ],
          "NoteTriggers": [ { "Type": "СС", "Channel": 0, "Control": 20, "TrackId": "t", "Action": "Toggle" } ]
        }
        """;
        using var environment = CreateEnvironment(seed);
        var loader = new AppConfigLoader(NullLogger<AppConfigLoader>.Instance, environment);

        var config = await loader.LoadAsync();

        Assert.Equal("CC", config.Faders[0].Type);
        Assert.Equal("CC", config.NoteTriggers[0].Type);
    }

    [Fact]
    public async Task TrackPathResolver_UsesBaseDirectoryAndCopiesPackagedAssets()
    {
        using var environment = CreateEnvironment();
        var audioDirectory = Path.Combine(environment.BaseDirectory, "Audio");
        Directory.CreateDirectory(audioDirectory);
        await File.WriteAllTextAsync(Path.Combine(audioDirectory, "base.wav"), "base");
        environment.AddAsset("Audio/packaged.wav", "packaged");

        var fromBase = await TrackPathResolver.ResolveAsync("Audio/base.wav", environment, NullLogger.Instance);
        var fromAsset = await TrackPathResolver.ResolveAsync("Audio/packaged.wav", environment, NullLogger.Instance);

        Assert.Equal("base", await File.ReadAllTextAsync(fromBase));
        Assert.Equal("packaged", await File.ReadAllTextAsync(fromAsset));
    }

    [Fact]
    public async Task PlayerController_AppliesTrackAndMasterVolume()
    {
        using var environment = CreateEnvironment();
        var players = new List<FakePlayer>();
        using var controller = new PlayerController(
            NullLogger<PlayerController>.Instance,
            environment,
            () =>
            {
                var player = new FakePlayer();
                players.Add(player);
                return player;
            });

        var audioDirectory = Path.Combine(environment.BaseDirectory, "Audio");
        Directory.CreateDirectory(audioDirectory);
        await File.WriteAllTextAsync(Path.Combine(audioDirectory, "test.wav"), "test");

        await controller.InitializeAsync(new AppConfig
        {
            Tracks = [new TrackOptions { Id = "t", Name = "T", File = "Audio/test.wav", DefaultVolume = 0.5 }],
        });

        controller.SetVolume("t", 0.8);
        controller.SetMasterVolume(0.5);
        Assert.Equal(0.4, players[0].Volume, 3);

        controller.Play("t");
        Assert.True(players[0].IsPlaying);
        controller.SetPosition("t", TimeSpan.FromSeconds(2));
        Assert.Equal(TimeSpan.FromSeconds(2), players[0].PositionValue);
        controller.StopAll();
        Assert.False(players[0].IsPlaying);
    }

    private sealed class FakePlayer : IAudioTrackPlayer
    {
        public bool IsPlaying { get; private set; }
        public TimeSpan PositionValue { get; private set; }
        public TimeSpan Position => PositionValue;
        public TimeSpan Duration => TimeSpan.FromSeconds(10);
        public double Volume { get; set; } = 1.0;
        public void Load(string filePath) { }
        public void Play() => IsPlaying = true;
        public void Pause() => IsPlaying = false;
        public void Stop() => IsPlaying = false;
        public void Restart() => IsPlaying = true;
        public void SetPosition(TimeSpan position) => PositionValue = position;
        public void SetLoop(bool loop) { }
        public void Dispose() { }
    }
}
