namespace MidiPlayer.Services;

public sealed record MidiActivity(DateTimeOffset Timestamp, MidiMessage? Message, string? Error)
{
    public bool IsError => Error is not null;

    public static MidiActivity ForMessage(MidiMessage message) => new(DateTimeOffset.Now, message, null);

    public static MidiActivity ForError(string error) => new(DateTimeOffset.Now, null, error);
}
