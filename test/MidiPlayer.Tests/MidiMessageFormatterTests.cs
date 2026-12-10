using MidiPlayer.Services;
using Xunit;

namespace MidiPlayer.Tests;

public sealed class MidiMessageFormatterTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 1, 2, 3, 4, 5, 678, TimeSpan.Zero);

    private static MidiActivity Activity(MidiMessageKind kind, int channel, int value1, int value2 = 0) =>
        new(Timestamp, new MidiMessage(kind, channel, value1, value2), null);

    [Fact]
    public void Error_IsDescribedInBothFormats()
    {
        var activity = new MidiActivity(Timestamp, null, "USB permission denied");

        Assert.True(activity.IsError);
        Assert.Equal("Error: USB permission denied", MidiMessageFormatter.DescribeShort(activity));
        Assert.Contains("03:04:05.678", MidiMessageFormatter.DescribeDetailed(activity));
        Assert.Contains("ERROR", MidiMessageFormatter.DescribeDetailed(activity));
        Assert.Contains("USB permission denied", MidiMessageFormatter.DescribeDetailed(activity));
    }

    [Fact]
    public void NoteOn_ShowsNoteNameButtonCodeVelocityAndRawBytes()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.NoteOn, 0, 60, 100));

        Assert.Equal("NoteOn 60 ch 1 vel 100", MidiMessageFormatter.DescribeShort(Activity(MidiMessageKind.NoteOn, 0, 60, 100)));
        Assert.Contains("NOTE ON / button", detailed);
        Assert.Contains("note C4 (60)", detailed);
        Assert.Contains("velocity 100/127 (79%)", detailed);
        Assert.Contains("button pressed", detailed);
        Assert.Contains("raw 90 3C 64", detailed);
    }

    [Fact]
    public void NoteOnWithZeroVelocity_IsShownAsSilentNoteOff()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.NoteOn, 1, 61, 0));

        Assert.Equal("NoteOff 61 ch 2", MidiMessageFormatter.DescribeShort(Activity(MidiMessageKind.NoteOn, 1, 61, 0)));
        Assert.Contains("NOTE OFF / button", detailed);
        Assert.Contains("velocity 0 (silent note off)", detailed);
        Assert.Contains("button released", detailed);
        Assert.Contains("raw 91 3D 00", detailed);
    }

    [Fact]
    public void NoteOff_ShowsReleaseVelocity()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.NoteOff, 0, 48, 64));

        Assert.Contains("release velocity 64/127", detailed);
        Assert.Contains("button released", detailed);
        Assert.Contains("raw 80 30 40", detailed);
    }

    [Fact]
    public void ControlChange_ShowsKnownControlNameAndFaderHint()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.ControlChange, 0, 7, 100));

        Assert.Equal("CC 7 ch 1 val 100", MidiMessageFormatter.DescribeShort(Activity(MidiMessageKind.ControlChange, 0, 7, 100)));
        Assert.Contains("CC 7 (Channel Volume)", detailed);
        Assert.Contains("value 100/127 (79%)", detailed);
        Assert.Contains("fader / knob / slider", detailed);
        Assert.Contains("raw B0 07 64", detailed);
    }

    [Fact]
    public void ControlChange_ForPedal_ShowsSwitchHint()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.ControlChange, 2, 64, 127));

        Assert.Contains("CC 64 (Sustain Pedal)", detailed);
        Assert.Contains("switch / pedal (on/off)", detailed);
        Assert.Contains("raw B2 40 7F", detailed);
    }

    [Fact]
    public void ControlChange_WithUnknownNumber_IsMarkedUndefined()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.ControlChange, 0, 14, 10));

        Assert.Contains("CC 14 (undefined)", detailed);
    }

    [Fact]
    public void PitchBend_Shows14BitValueAndRawBytes()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.PitchBend, 3, 8192));

        Assert.Contains("PITCH BEND", detailed);
        Assert.Contains("14-bit value 8192/16383 (50%)", detailed);
        Assert.Contains("fader / slider (14-bit)", detailed);
        Assert.Contains("raw E3 00 40", detailed);
    }

    [Fact]
    public void PitchBend_AtMaximum_Shows100Percent()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.PitchBend, 0, 16383));

        Assert.Contains("14-bit value 16383/16383 (100%)", detailed);
        Assert.Contains("raw E0 7F 7F", detailed);
    }

    [Fact]
    public void ProgramChange_UsesTwoByteRawMessage()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.ProgramChange, 15, 5));

        Assert.Equal("ProgramChange 5 ch 16", MidiMessageFormatter.DescribeShort(Activity(MidiMessageKind.ProgramChange, 15, 5)));
        Assert.Contains("program / preset 5", detailed);
        Assert.Contains("patch change", detailed);
        Assert.Contains("raw CF 05", detailed);
        Assert.DoesNotContain("raw CF 05 00", detailed);
    }

    [Theory]
    [InlineData(-1, -5, 0)]
    [InlineData(99, 999, 100)]
    public void Values_AreClamped(int channel, int value, int percent)
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity(MidiMessageKind.ControlChange, channel, 7, value));

        Assert.Contains($"ch {(percent == 0 ? 1 : 16):00}", detailed);
        Assert.Contains($"({percent}%)", detailed);
    }

    [Fact]
    public void ShortDescription_CoversRemainingMessageKinds()
    {
        Assert.Equal("NoteOff 48 ch 1", MidiMessageFormatter.DescribeShort(Activity(MidiMessageKind.NoteOff, 0, 48)));
        Assert.Equal("PitchBend ch 4 val 100", MidiMessageFormatter.DescribeShort(Activity(MidiMessageKind.PitchBend, 3, 100)));
        Assert.Equal("12345", MidiMessageFormatter.DescribeShort(Activity((MidiMessageKind)12345, 0, 0)));
    }

    [Fact]
    public void UnknownMessageKind_IsShownInDetailedFormat()
    {
        var detailed = MidiMessageFormatter.DescribeDetailed(Activity((MidiMessageKind)12345, 0, 1, 2));

        Assert.Contains("12345", detailed);
        Assert.Contains("raw 00 01 02", detailed);
    }

    [Fact]
    public void InfoActivity_IsShownInBothFormats()
    {
        var activity = MidiActivity.ForInfo("Connecting to 'FBK25'...");

        Assert.True(activity.IsInfo);
        Assert.Equal("Connecting to 'FBK25'...", MidiMessageFormatter.DescribeShort(activity));
        Assert.Contains("INFO", MidiMessageFormatter.DescribeDetailed(activity));
        Assert.Contains("Connecting to 'FBK25'...", MidiMessageFormatter.DescribeDetailed(activity));
    }

    [Fact]
    public void LongErrorText_IsTruncated()
    {
        var activity = new MidiActivity(Timestamp, null, new string('x', 600));

        var detailed = MidiMessageFormatter.DescribeDetailed(activity);

        Assert.Contains("...", detailed);
        Assert.DoesNotContain(new string('x', 600), detailed);
    }
}
