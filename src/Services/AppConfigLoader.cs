using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MidiPlayer.Models;

namespace MidiPlayer.Services;

public sealed class AppConfigLoader
{
    private const string ProfilesDirectoryName = "profiles";
    private const string DefaultProfileName = "Default";
    private const string ActiveProfileFileName = "active.txt";

    private readonly ILogger<AppConfigLoader> _logger;
    private AppConfig? _currentConfig;
    private bool _seeded;
    private string _activeProfile = DefaultProfileName;

    public AppConfigLoader(ILogger<AppConfigLoader> logger)
    {
        _logger = logger;
    }

    public string ActiveProfile => _activeProfile;

    public async Task<AppConfig> LoadAsync()
    {
        await EnsureSeededAsync();
        _activeProfile = ReadActiveProfile();
        _currentConfig = await ReadProfileAsync(_activeProfile);
        return _currentConfig;
    }

    public async Task<IReadOnlyList<string>> GetProfileNamesAsync()
    {
        await EnsureSeededAsync();
        return Directory.GetFiles(GetProfilesDirectory(), "*.json")
            .Select(path => Path.GetFileNameWithoutExtension(path) ?? "")
            .Where(name => name.Length > 0)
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
        _currentConfig = await ReadProfileAsync(name);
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

    public async Task SaveAsync(AppConfig config)
    {
        await EnsureSeededAsync();
        await WriteProfileAsync(_activeProfile, config);
        _currentConfig = config;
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

        var legacyPath = Path.Combine(FileSystem.AppDataDirectory, "appsettings.json");
        if (File.Exists(legacyPath))
        {
            File.Copy(legacyPath, GetProfilePath(DefaultProfileName));
            _logger.LogInformation("Seeded default profile from legacy configuration");
            return;
        }

        await using var source = await OpenSourceConfigStreamAsync();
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
        var configuration = new ConfigurationBuilder()
            .AddJsonStream(stream)
            .Build();

        var config = new AppConfig();
        configuration.Bind(config);
        Validate(config);
        return config;
    }

    private static async Task WriteProfileAsync(string profileName, AppConfig config)
    {
        var path = GetProfilePath(profileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, config, new JsonSerializerOptions { WriteIndented = true });
    }

    private static async Task<Stream> OpenSourceConfigStreamAsync()
    {
#if ANDROID
        return await FileSystem.OpenAppPackageFileAsync("appsettings.json");
#else
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (File.Exists(path))
            return File.OpenRead(path);
        throw new FileNotFoundException($"Configuration file not found: {path}");
#endif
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

    private static string GetProfilePath(string profileName) =>
        Path.Combine(GetProfilesDirectory(), $"{SanitizeProfileName(profileName)}.json");

    private static string GetActiveProfilePath() =>
        Path.Combine(GetProfilesDirectory(), ActiveProfileFileName);

    private static string GetProfilesDirectory() =>
        Path.Combine(FileSystem.AppDataDirectory, ProfilesDirectoryName);

    private static string SanitizeProfileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(name.Where(c => !invalid.Contains(c)).ToArray()).Trim();
        return string.IsNullOrEmpty(sanitized) ? "Profile" : sanitized;
    }

    private void Validate(AppConfig config)
    {
        if (config.Tracks.Length == 0)
            throw new InvalidOperationException("At least one track must be configured in appsettings.json.");

        foreach (var group in config.Tracks.GroupBy(t => t.Id))
            if (group.Count() > 1)
                throw new InvalidOperationException($"Duplicate track id '{group.Key}' in appsettings.json.");

        foreach (var fader in config.Faders)
            if (!string.IsNullOrEmpty(fader.TrackId) && config.Tracks.All(t => t.Id != fader.TrackId))
                throw new InvalidOperationException($"Fader references unknown track '{fader.TrackId}'.");

        foreach (var trigger in config.NoteTriggers)
            if (!string.IsNullOrEmpty(trigger.TrackId) && config.Tracks.All(t => t.Id != trigger.TrackId))
                throw new InvalidOperationException($"Note trigger references unknown track '{trigger.TrackId}'.");
    }
}