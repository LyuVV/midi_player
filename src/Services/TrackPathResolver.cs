using Microsoft.Extensions.Logging;

namespace MidiPlayer.Services;

public static class TrackPathResolver
{
    public static async Task<string> ResolveAsync(string configuredPath, ILogger logger)
    {
#if ANDROID
        var relative = configuredPath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        var localPath = Path.Combine(FileSystem.CacheDirectory, relative);
        if (File.Exists(localPath))
            return localPath;

        try
        {
            await using var input = await FileSystem.OpenAppPackageFileAsync(configuredPath);
            Directory.CreateDirectory(Path.GetDirectoryName(localPath)!);
            await using var output = File.Create(localPath);
            await input.CopyToAsync(output);
            logger.LogInformation("Copied packaged asset '{Asset}' to {Path}", configuredPath, localPath);
            return localPath;
        }
        catch (FileNotFoundException)
        {
            if (File.Exists(configuredPath))
                return configuredPath;
            throw new FileNotFoundException($"Audio track not found: '{configuredPath}'. Put the file into Resources/Raw/{configuredPath} and rebuild, or copy it to {FileSystem.AppDataDirectory}.");
        }
#else
        var fullPath = Path.GetFullPath(configuredPath);
        if (File.Exists(fullPath))
            return fullPath;

        var localPath = Path.Combine(AppContext.BaseDirectory, configuredPath);
        if (File.Exists(localPath))
            return localPath;

        throw new FileNotFoundException($"Audio track not found: '{configuredPath}'. Check the path in appsettings.json or place the file next to the application.");
#endif
    }
}
