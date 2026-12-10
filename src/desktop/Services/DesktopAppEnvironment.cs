using MidiPlayer.Services;

namespace MidiPlayer.Desktop.Services;

public sealed class DesktopAppEnvironment : IAppEnvironment
{
    public DesktopAppEnvironment()
    {
        AppDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MidiPlayer");
        Directory.CreateDirectory(AppDataDirectory);
        BaseDirectory = AppContext.BaseDirectory;
    }

    public string AppDataDirectory { get; }

    public string BaseDirectory { get; }

    public Task<Stream> OpenAssetAsync(string relativePath)
    {
        var path = Path.Combine(BaseDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
            throw new FileNotFoundException($"Packaged asset not found: {path}");

        return Task.FromResult<Stream>(File.OpenRead(path));
    }
}
