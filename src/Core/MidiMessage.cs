namespace MidiPlayer.Services;

public enum MidiMessageKind
{
    NoteOff,
    NoteOn,
    ControlChange,
    ProgramChange,
    PitchBend,
}

public sealed record MidiMessage(MidiMessageKind Kind, int Channel, int Value1, int Value2);
