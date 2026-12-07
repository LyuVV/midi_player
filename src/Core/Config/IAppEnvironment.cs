namespace MidiPlayer.Services;

/// <summary>Platform-specific file locations used by the shared configuration and track services.</summary>
public interface IAppEnvironment
{
    string AppDataDirectory { get; }

    string BaseDirectory { get; }

    Task<Stream> OpenAssetAsync(string relativePath);
}
