namespace MidiPlayer.Services;

/// <summary>Converts decoded MIDI messages into human-readable text for the status bar and debug log.</summary>
public static class MidiMessageFormatter
{
    private const int MaxLineLength = 500;

    private static readonly string[] NoteNames =
    [
        "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B",
    ];

    private static readonly Dictionary<int, string> ControlNames = new()
    {
        [0] = "Bank Select",
        [1] = "Modulation",
        [2] = "Breath",
        [4] = "Foot Pedal",
        [5] = "Portamento Time",
        [6] = "Data Entry",
        [7] = "Channel Volume",
        [8] = "Balance",
        [10] = "Pan",
        [11] = "Expression",
        [12] = "Effect Control 1",
        [13] = "Effect Control 2",
        [16] = "General Purpose 1",
        [17] = "General Purpose 2",
        [18] = "General Purpose 3",
        [19] = "General Purpose 4",
        [20] = "General Purpose 5",
        [21] = "General Purpose 6",
        [22] = "General Purpose 7",
        [23] = "General Purpose 8",
        [32] = "Bank Select (LSB)",
        [33] = "Modulation (LSB)",
        [64] = "Sustain Pedal",
        [65] = "Portamento",
        [66] = "Sostenuto",
        [67] = "Soft Pedal",
        [68] = "Legato",
        [69] = "Hold",
        [71] = "Resonance",
        [72] = "Release Time",
        [73] = "Attack Time",
        [74] = "Brightness",
        [75] = "Decay Time",
        [76] = "Vibrato Rate",
        [77] = "Vibrato Depth",
        [78] = "Vibrato Delay",
        [80] = "General Purpose 9",
        [81] = "General Purpose 10",
        [82] = "General Purpose 11",
        [83] = "General Purpose 12",
        [91] = "Reverb",
        [92] = "Tremolo",
        [93] = "Chorus",
        [94] = "Celeste",
        [95] = "Phaser",
        [96] = "Data Increment",
        [97] = "Data Decrement",
        [98] = "Non-Registered Parameter (LSB)",
        [99] = "Non-Registered Parameter (MSB)",
        [100] = "Registered Parameter (LSB)",
        [101] = "Registered Parameter (MSB)",
        [120] = "All Sound Off",
        [121] = "Reset All Controllers",
        [122] = "Local Control",
        [123] = "All Notes Off",
        [124] = "Omni Off",
        [125] = "Omni On",
        [126] = "Monophonic",
        [127] = "Polyphonic",
    };

    private static readonly HashSet<int> SwitchControls =
    [
        64, 65, 66, 67, 68, 69, 120, 121, 122, 123, 124, 125, 126, 127,
    ];

    public static string DescribeShort(MidiActivity activity)
    {
        if (activity.IsError)
            return $"Error: {activity.Error}";
        if (activity.IsInfo)
            return activity.Info!;

        var message = activity.Message!;
        return message.Kind switch
        {
            MidiMessageKind.ControlChange =>
                $"CC {message.Value1} ch {Channel(message)} val {message.Value2}",
            MidiMessageKind.NoteOn when message.Value2 > 0 =>
                $"NoteOn {message.Value1} ch {Channel(message)} vel {message.Value2}",
            MidiMessageKind.NoteOn => $"NoteOff {message.Value1} ch {Channel(message)}",
            MidiMessageKind.NoteOff => $"NoteOff {message.Value1} ch {Channel(message)}",
            MidiMessageKind.ProgramChange =>
                $"ProgramChange {message.Value1} ch {Channel(message)}",
            MidiMessageKind.PitchBend =>
                $"PitchBend ch {Channel(message)} val {message.Value1}",
            _ => message.Kind.ToString(),
        };
    }

    public static string DescribeDetailed(MidiActivity activity)
    {
        var timestamp = activity.Timestamp.ToString("HH:mm:ss.fff");
        if (activity.IsError)
            return $"{timestamp}  ERROR             {Trim(activity.Error!)}";
        if (activity.IsInfo)
            return $"{timestamp}  INFO              {Trim(activity.Info!)}";

        var message = activity.Message!;
        var (type, detail, hint) = DescribeMessage(message);
        return $"{timestamp}  {type,-17} ch {Channel(message):00}  {detail}{Environment.NewLine}" +
               $"{new string(' ', 22)}{hint}  |  raw {FormatRaw(message)}";
    }

    private static (string Type, string Detail, string Hint) DescribeMessage(MidiMessage message)
    {
        var number = message.Value1;
        return message.Kind switch
        {
            MidiMessageKind.NoteOn when message.Value2 > 0 => (
                "NOTE ON / button",
                $"note {NoteName(number)} ({number})  velocity {message.Value2}/127 ({Percent(message.Value2, 127)}%)",
                "button pressed"),
            MidiMessageKind.NoteOn => (
                "NOTE OFF / button",
                $"note {NoteName(number)} ({number})  velocity 0 (silent note off)",
                "button released"),
            MidiMessageKind.NoteOff => (
                "NOTE OFF / button",
                $"note {NoteName(number)} ({number})  release velocity {message.Value2}/127",
                "button released"),
            MidiMessageKind.ControlChange => (
                "CONTROL CHANGE",
                $"CC {number}{ControlSuffix(number)}  value {message.Value2}/127 ({Percent(message.Value2, 127)}%)",
                SwitchControls.Contains(number) ? "switch / pedal (on/off)" : "fader / knob / slider"),
            MidiMessageKind.PitchBend => (
                "PITCH BEND",
                $"14-bit value {number}/16383 ({Percent(number, 16383)}%)",
                "fader / slider (14-bit)"),
            MidiMessageKind.ProgramChange => (
                "PROGRAM CHANGE",
                $"program / preset {number}",
                "patch change"),
            _ => (message.Kind.ToString().ToUpperInvariant(), string.Empty, string.Empty),
        };
    }

    private static string ControlSuffix(int control) =>
        ControlNames.TryGetValue(control, out var name) ? $" ({name})" : " (undefined)";

    private static string NoteName(int note)
    {
        var index = Math.Clamp(note, 0, 127);
        return $"{NoteNames[index % 12]}{index / 12 - 1}";
    }

    private static int Percent(int value, int maximum) =>
        (int)Math.Round(100.0 * Math.Clamp(value, 0, maximum) / maximum);

    private static int Channel(MidiMessage message) => Math.Clamp(message.Channel + 1, 1, 16);

    private static string FormatRaw(MidiMessage message)
    {
        var status = message.Kind switch
        {
            MidiMessageKind.NoteOff => 0x80,
            MidiMessageKind.NoteOn => 0x90,
            MidiMessageKind.ControlChange => 0xB0,
            MidiMessageKind.ProgramChange => 0xC0,
            MidiMessageKind.PitchBend => 0xE0,
            _ => 0,
        } | (message.Channel & 0x0F);

        var data1 = message.Value1 & 0x7F;
        if (message.Kind == MidiMessageKind.ProgramChange)
            return $"{status:X2} {data1:X2}";

        var data2 = message.Kind == MidiMessageKind.PitchBend
            ? (message.Value1 >> 7) & 0x7F
            : message.Value2 & 0x7F;
        return $"{status:X2} {data1:X2} {data2:X2}";
    }

    private static string Trim(string value) =>
        value.Length <= MaxLineLength ? value : value[..MaxLineLength] + "...";
}
