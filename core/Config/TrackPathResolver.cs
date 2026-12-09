using Microsoft.Extensions.Logging;

namespace MidiPlayer.Services;

public static class TrackPathResolver
{
    public static async Task<string> ResolveAsync(string configuredPath, IAppEnvironment environment, ILogger logger)
    {
        var relative = configuredPath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

        if (File.Exists(configuredPath))
            return Path.GetFullPath(configuredPath);

        var basePath = Path.Combine(environment.BaseDirectory, relative);
        if (File.Exists(basePath))
            return basePath;

        var cached = Path.Combine(environment.AppDataDirectory, "cache", relative);
        if (File.Exists(cached))
            return cached;

        try
        {
            await using var input = await environment.OpenAssetAsync(configuredPath);
            Directory.CreateDirectory(Path.GetDirectoryName(cached)!);
            await using var output = File.Create(cached);
            await input.CopyToAsync(output);
            logger.LogInformation("Copied packaged asset '{Asset}' to {Path}", configuredPath, cached);
            return cached;
        }
        catch (FileNotFoundException)
        {
            throw new FileNotFoundException(
                $"Audio track not found: '{configuredPath}'. Put the file next to the application or in its assets.");
        }
    }
}
