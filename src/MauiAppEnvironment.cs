namespace MidiPlayer;

/// <summary>Legacy MAUI implementation of the shared file-location abstraction.</summary>
public sealed class MauiAppEnvironment : Services.IAppEnvironment
{
    public string AppDataDirectory => FileSystem.AppDataDirectory;

    public string BaseDirectory => AppContext.BaseDirectory;

    public Task<Stream> OpenAssetAsync(string relativePath) => FileSystem.OpenAppPackageFileAsync(relativePath);
}
