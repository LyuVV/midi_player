namespace MidiPlayer.Services;

/// <summary>Replaces Cyrillic look-alike characters that are easy to type by mistake in config values.</summary>
public static class ConfigTextNormalizer
{
    private static readonly Dictionary<char, char> Lookalikes = new()
    {
        ['А'] = 'A', ['В'] = 'B', ['Е'] = 'E', ['К'] = 'K', ['М'] = 'M',
        ['Н'] = 'H', ['О'] = 'O', ['Р'] = 'P', ['С'] = 'C', ['Т'] = 'T',
        ['У'] = 'Y', ['Х'] = 'X', ['а'] = 'a', ['в'] = 'b', ['е'] = 'e',
        ['к'] = 'k', ['м'] = 'm', ['н'] = 'h', ['о'] = 'o', ['р'] = 'p',
        ['с'] = 'c', ['т'] = 't', ['у'] = 'y', ['х'] = 'x',
    };

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value ?? string.Empty;

        return new string(value.Select(c => Lookalikes.TryGetValue(c, out var replacement) ? replacement : c).ToArray()).Trim();
    }
}
