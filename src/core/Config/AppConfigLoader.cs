using System.Text.Json;
using Microsoft.Extensions.Logging;
using MidiPlayer.Models;

namespace MidiPlayer.Services;

public sealed class AppConfigLoader
{
    private const string ProfilesDirectoryName = "profiles";
    private const string DefaultProfileName = "Default";
    private const string ActiveProfileFileName = "active.txt";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private readonly ILogger<AppConfigLoader> _logger;
    private readonly IAppEnvironment _environment;
    private bool _seeded;
    private string _activeProfile = DefaultProfileName;

    public AppConfigLoader(ILogger<AppConfigLoader> logger, IAppEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    public string ActiveProfile => _activeProfile;

    public AppConfig? CurrentConfig { get; private set; }

    public event EventHandler<AppConfig>? ConfigChanged;

    public async Task<AppConfig> LoadAsync()
    {
        await EnsureSeededAsync();
        _activeProfile = ReadActiveProfile();
        var config = await ReadProfileAsync(_activeProfile);
        CurrentConfig = config;
        ConfigChanged?.Invoke(this, config);
        return config;
    }

    public async Task<IReadOnlyList<string>> GetProfileNamesAsync()
    {
        await EnsureSeededAsync();
        return Directory.GetFiles(GetProfilesDirectory(), "*.json")
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .Where(name => !string.IsNullOrEmpty(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task SwitchProfileAsync(string profileName)
    {
        await EnsureSeededAsync();
        var name = SanitizeProfileName(profileName);
        if (!ProfileExists(name))
            throw new InvalidOperationException($"Profile '{name}' does not exist.");

        _activeProfile = name;
        File.WriteAllText(GetActiveProfilePath(), name);
        _logger.LogInformation("Switched to profile '{Name}'", name);
    }

    public async Task CreateProfileAsync(string profileName, AppConfig config)
    {
        await EnsureSeededAsync();
        var name = SanitizeProfileName(profileName);
        if (ProfileExists(name))
            throw new InvalidOperationException($"Profile '{name}' already exists.");

        await WriteProfileAsync(name, config);
        _logger.LogInformation("Created profile '{Name}'", name);
    }

    public async Task DeleteProfileAsync(string profileName)
    {
        await EnsureSeededAsync();
        var name = SanitizeProfileName(profileName);
        if (!ProfileExists(name))
            throw new InvalidOperationException($"Profile '{name}' does not exist.");
        if ((await GetProfileNamesAsync()).Count <= 1)
            throw new InvalidOperationException("Cannot delete the last profile.");

        File.Delete(GetProfilePath(name));
        if (name == _activeProfile)
        {
            var fallback = (await GetProfileNamesAsync()).First();
            _activeProfile = fallback;
            File.WriteAllText(GetActiveProfilePath(), fallback);
            _logger.LogInformation("Deleted active profile; switched to '{Name}'", fallback);
        }
    }

    public async Task ResetToDefaultAsync()
    {
        await EnsureSeededAsync();
        await using var source = await _environment.OpenAssetAsync("appsettings.json");
        await using var destination = File.Create(GetProfilePath(DefaultProfileName));
        await source.CopyToAsync(destination);

        _activeProfile = DefaultProfileName;
        File.WriteAllText(GetActiveProfilePath(), DefaultProfileName);
        await LoadAsync();
        _logger.LogInformation("Reset active profile to shipped defaults");
    }

    public async Task SaveAsync(AppConfig config)
    {
        await EnsureSeededAsync();
        await WriteProfileAsync(_activeProfile, config);
        CurrentConfig = config;
        ConfigChanged?.Invoke(this, config);
        _logger.LogInformation("Configuration saved to profile '{Name}'", _activeProfile);
    }

    private async Task EnsureSeededAsync()
    {
        if (_seeded)
            return;

        _seeded = true;
        var directory = GetProfilesDirectory();
        Directory.CreateDirectory(directory);
        if (Directory.GetFiles(directory, "*.json").Length > 0)
            return;

        var legacyPath = Path.Combine(_environment.AppDataDirectory, "appsettings.json");
        if (File.Exists(legacyPath))
        {
            File.Copy(legacyPath, GetProfilePath(DefaultProfileName));
            _logger.LogInformation("Seeded default profile from legacy configuration");
            return;
        }

        await using var source = await _environment.OpenAssetAsync("appsettings.json");
        await using var destination = File.Create(GetProfilePath(DefaultProfileName));
        await source.CopyToAsync(destination);
        _logger.LogInformation("Seeded default profile from packaged configuration");
    }

    private async Task<AppConfig> ReadProfileAsync(string profileName)
    {
        var path = GetProfilePath(profileName);
        if (!File.Exists(path))
            throw new InvalidOperationException($"Profile file not found: {path}");

        _logger.LogInformation("Loading profile '{Name}' from {Path}", profileName, path);
        await using var stream = File.OpenRead(path);
        var config = await JsonSerializer.DeserializeAsync<AppConfig>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"Profile '{profileName}' is empty.");
        config.SchemaVersion = 1;
        Normalize(config);
        NormalizeSections(config);
        Validate(config);
        return config;
    }

    private async Task WriteProfileAsync(string profileName, AppConfig config)
    {
        var path = GetProfilePath(profileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, config, JsonOptions);
    }

    private string ReadActiveProfile()
    {
        var path = GetActiveProfilePath();
        if (!File.Exists(path))
            return DefaultProfileName;

        var name = File.ReadAllText(path).Trim();
        return ProfileExists(name) ? name : DefaultProfileName;
    }

    private bool ProfileExists(string profileName) => File.Exists(GetProfilePath(profileName));

    private string GetProfilePath(string profileName) =>
        Path.Combine(GetProfilesDirectory(), $"{SanitizeProfileName(profileName)}.json");

    private string GetActiveProfilePath() =>
        Path.Combine(GetProfilesDirectory(), ActiveProfileFileName);

    private string GetProfilesDirectory() =>
        Path.Combine(_environment.AppDataDirectory, ProfilesDirectoryName);

    private static string SanitizeProfileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(name.Where(c => !invalid.Contains(c)).ToArray()).Trim();
        return string.IsNullOrEmpty(sanitized) ? "Profile" : sanitized;
    }

    private static void NormalizeSections(AppConfig config)
    {
        string[] sections = ["Profiles", "Tracks", "Faders", "MasterFaders", "Triggers", "ScrollFaders"];
        foreach (var section in sections)
            config.ExpandedSections.TryAdd(section, true);
    }

    private static void Normalize(AppConfig config)
    {
        foreach (var fader in config.Faders.Concat(config.MasterFaders))
        {
            fader.Type = ConfigTextNormalizer.Normalize(fader.Type);
            if (fader.Channel < -1 || fader.Channel > 15)
                fader.Channel = -1;
        }
        foreach (var trigger in config.NoteTriggers)
        {
            trigger.Type = ConfigTextNormalizer.Normalize(trigger.Type);
            trigger.Action = ConfigTextNormalizer.Normalize(trigger.Action);
            if (trigger.Channel < -1 || trigger.Channel > 15)
                trigger.Channel = -1;
        }
        foreach (var scrollFader in config.ScrollFaders)
        {
            scrollFader.Type = ConfigTextNormalizer.Normalize(scrollFader.Type);
            if (scrollFader.Channel < -1 || scrollFader.Channel > 15)
                scrollFader.Channel = -1;
            if (scrollFader.Speed <= 0.0 || scrollFader.Speed > 5.0)
                scrollFader.Speed = 1.0;
        }
    }

    private static void Validate(AppConfig config)
    {
        if (config.Tracks.Length == 0)
            throw new InvalidOperationException("At least one track must be configured.");

        foreach (var group in config.Tracks.GroupBy(t => t.Id))
            if (group.Count() > 1)
                throw new InvalidOperationException($"Duplicate track id '{group.Key}'.");

        foreach (var fader in config.Faders)
            if (!string.IsNullOrEmpty(fader.TrackId) && config.Tracks.All(t => t.Id != fader.TrackId))
                throw new InvalidOperationException($"Fader references unknown track '{fader.TrackId}'.");

        foreach (var trigger in config.NoteTriggers)
            if (!string.IsNullOrEmpty(trigger.TrackId) && config.Tracks.All(t => t.Id != trigger.TrackId))
                throw new InvalidOperationException($"Note trigger references unknown track '{trigger.TrackId}'.");
    }
}
