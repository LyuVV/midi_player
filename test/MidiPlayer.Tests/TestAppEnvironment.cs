using System.Text;
using MidiPlayer.Services;

namespace MidiPlayer.Tests;

internal sealed class TestAppEnvironment : IAppEnvironment, IDisposable
{
    private readonly Dictionary<string, byte[]> _assets = new(StringComparer.OrdinalIgnoreCase);

    public TestAppEnvironment(string baseDirectory)
    {
        BaseDirectory = baseDirectory;
        AppDataDirectory = Path.Combine(baseDirectory, "appdata");
        Directory.CreateDirectory(BaseDirectory);
        Directory.CreateDirectory(AppDataDirectory);
    }

    public string AppDataDirectory { get; }

    public string BaseDirectory { get; }

    public void AddAsset(string relativePath, string content) =>
        _assets[relativePath] = Encoding.UTF8.GetBytes(content);

    public Task<Stream> OpenAssetAsync(string relativePath)
    {
        if (!_assets.TryGetValue(relativePath, out var bytes))
            throw new FileNotFoundException(relativePath);
        return Task.FromResult<Stream>(new MemoryStream(bytes));
    }

    public void Dispose() => Directory.Delete(BaseDirectory, recursive: true);
}
