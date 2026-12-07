using NAudio.Wave;

namespace MidiPlayer.Desktop.Services;

/// <summary>Builds an RMS waveform for any format NAudio can decode (WAV, MP3, etc.).</summary>
public static class WaveformLoader
{
    private const int BarCount = 200;
    private const double WindowSeconds = 0.1;

    public static TimeSpan GetDuration(string filePath)
    {
        try
        {
            using var reader = new AudioFileReader(filePath);
            return reader.TotalTime;
        }
        catch
        {
            return TimeSpan.Zero;
        }
    }

    public static double[] Load(string filePath)
    {
        try
        {
            using var reader = new AudioFileReader(filePath);
            var samplesPerWindow = Math.Max(1, (int)(reader.WaveFormat.SampleRate * WindowSeconds));
            var buffer = new float[samplesPerWindow];
            var totals = new double[BarCount];
            var counts = new int[BarCount];
            var totalSamples = Math.Max(1.0, reader.Length / 4.0);
            var readTotal = 0.0;

            int read;
            while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
            {
                double sum = 0.0;
                for (var i = 0; i < read; i++)
                    sum += buffer[i] * buffer[i];

                var rms = Math.Sqrt(sum / read);
                var bar = Math.Clamp((int)(readTotal / totalSamples * BarCount), 0, BarCount - 1);
                totals[bar] = Math.Max(totals[bar], rms);
                counts[bar]++;
                readTotal += read;
            }

            var max = totals.Max();
            if (max <= 0.0)
                return new double[BarCount];

            return totals.Select(value => Math.Clamp(value / max, 0.0, 1.0)).ToArray();
        }
        catch
        {
            return new double[BarCount];
        }
    }
}
