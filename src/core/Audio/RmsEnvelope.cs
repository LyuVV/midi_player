using System.IO;
using System.Text;

namespace MidiPlayer.Services;

public sealed class RmsEnvelope
{
    private readonly double[] _rms;

    private RmsEnvelope(double[] rms)
    {
        _rms = rms;
    }

    public IReadOnlyList<double> Samples => _rms;

    public double WindowSeconds => WindowSecondsValue;

    private const double WindowSecondsValue = 0.1;

    public double RmsAt(TimeSpan position)
    {
        var index = (int)(position.TotalSeconds / WindowSecondsValue);
        if (index < 0)
            return 0.0;
        return _rms[index % _rms.Length];
    }

    public static RmsEnvelope? FromFile(string filePath)
    {
        try
        {
            var bytes = File.ReadAllBytes(filePath);
            if (bytes.Length < 44 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
                return null;

            ushort channels = 0;
            int sampleRate = 0;
            ushort bitsPerSample = 0;
            ushort audioFormat = 0;
            var dataOffset = -1;
            var dataLength = 0;

            var offset = 12;
            while (offset + 8 <= bytes.Length)
            {
                var chunkId = Encoding.ASCII.GetString(bytes, offset, 4);
                var chunkSize = BitConverter.ToInt32(bytes, offset + 4);
                var chunkStart = offset + 8;
                if (chunkId == "fmt ")
                {
                    if (chunkStart + 16 > bytes.Length)
                        return null;
                    audioFormat = BitConverter.ToUInt16(bytes, chunkStart);
                    channels = BitConverter.ToUInt16(bytes, chunkStart + 2);
                    sampleRate = BitConverter.ToInt32(bytes, chunkStart + 4);
                    bitsPerSample = BitConverter.ToUInt16(bytes, chunkStart + 14);
                }
                else if (chunkId == "data")
                {
                    dataOffset = chunkStart;
                    dataLength = chunkSize;
                    break;
                }
                offset = chunkStart + chunkSize + (chunkSize % 2);
            }

            if (dataOffset < 0 || dataLength <= 0 || channels == 0 || sampleRate <= 0)
                return null;

            var isPcm = audioFormat == 1;
            var isFloat = audioFormat == 3;
            if (!isPcm && !isFloat)
                return null;

            var bytesPerSample = bitsPerSample / 8;
            if (bytesPerSample == 0)
                return null;

            var sampleCount = Math.Min(dataLength / bytesPerSample, (bytes.Length - dataOffset) / bytesPerSample);
            if (sampleCount <= 0)
                return null;

            var samplesPerWindow = Math.Max(1, (int)(sampleRate * WindowSecondsValue) * channels);
            var windowCount = (sampleCount + samplesPerWindow - 1) / samplesPerWindow;
            var rms = new double[windowCount];

            var windowIndex = 0;
            double sum = 0;
            var count = 0;
            for (var i = 0; i < sampleCount; i++)
            {
                var sample = ReadSample(bytes, dataOffset + i * bytesPerSample, bytesPerSample, isFloat);
                sum += sample * sample;
                count++;
                if (count == samplesPerWindow)
                {
                    rms[windowIndex++] = Math.Sqrt(sum / count);
                    sum = 0;
                    count = 0;
                }
            }
            if (count > 0 && windowIndex < windowCount)
                rms[windowIndex] = Math.Sqrt(sum / count);

            return new RmsEnvelope(rms);
        }
        catch
        {
            return null;
        }
    }

    private static double ReadSample(byte[] bytes, int offset, int bytesPerSample, bool isFloat)
    {
        if (isFloat)
            return BitConverter.ToSingle(bytes, offset);

        if (bytesPerSample == 2)
        {
            var value = BitConverter.ToInt16(bytes, offset);
            return value / 32768.0;
        }

        if (bytesPerSample == 3)
        {
            var value = bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
            if (value >= 0x800000)
                value -= 0x1000000;
            return value / 8388608.0;
        }

        if (bytesPerSample == 4)
        {
            var value = BitConverter.ToInt32(bytes, offset);
            return value / 2147483648.0;
        }

        return 0.0;
    }
}