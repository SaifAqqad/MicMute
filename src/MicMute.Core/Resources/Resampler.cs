namespace MicMute.Core.Resources;

/// <summary>
/// Converts sounds between sample rates with a windowed-sinc filter, so they come out as clean as the
/// original. Meant for short sounds converted once, not for streaming.
/// </summary>
public static class Resampler
{
    /// <summary>Zero crossings on each side of the filter: more is sharper and slower.</summary>
    private const int Crossings = 32;

    /// <summary>Filter table entries per zero crossing; values in between are interpolated.</summary>
    private const int Steps = 512;

    /// <summary>Kaiser window shape: keeps what the filter rejects about 90 dB down.</summary>
    private const double Beta = 9;

    /// <summary>Passband edge relative to the lower rate's limit, leaving the filter room to fall off.</summary>
    private const double Rolloff = 0.94;

    private static readonly float[] Table = BuildTable();

    /// <summary>Resamples interleaved audio.</summary>
    public static float[] Convert(float[] samples, int channels, int fromRate, int toRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(channels, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(fromRate, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(toRate, 1);
        if (fromRate == toRate)
        {
            return samples;
        }

        var frames = samples.Length / channels;
        var outFrames = (int)((((long)frames * toRate) + fromRate - 1) / fromRate);
        var cutoff = Math.Min(1.0, (double)toRate / fromRate) * Rolloff;
        var reach = Crossings / cutoff;
        var result = new float[outFrames * channels];
        for (var i = 0; i < outFrames; i++)
        {
            var center = (double)i * fromRate / toRate;
            var first = Math.Max(0, (int)Math.Ceiling(center - reach));
            var last = Math.Min(frames - 1, (int)Math.Floor(center + reach));
            for (var j = first; j <= last; j++)
            {
                var at = Math.Abs(j - center) * cutoff * Steps;
                var index = (int)at;
                var weight = (Table[index] + ((Table[index + 1] - Table[index]) * (float)(at - index))) * (float)cutoff;
                for (var c = 0; c < channels; c++)
                {
                    result[(i * channels) + c] += samples[(j * channels) + c] * weight;
                }
            }
        }

        return result;
    }

    private static float[] BuildTable()
    {
        var table = new float[(Crossings * Steps) + 2]; // zeros at the end for the interpolation
        table[0] = 1;
        for (var i = 1; i < Crossings * Steps; i++)
        {
            var x = Math.PI * i / Steps;
            var edge = (double)i / (Crossings * Steps);
            table[i] = (float)(Math.Sin(x) / x * Bessel(Beta * Math.Sqrt(1 - (edge * edge))) / Bessel(Beta));
        }

        return table;
    }

    /// <summary>Modified Bessel function of the first kind, order zero.</summary>
    private static double Bessel(double x)
    {
        double sum = 1, term = 1;
        for (var k = 1; term > sum * 1e-12; k++)
        {
            term *= x / (2 * k) * (x / (2 * k));
            sum += term;
        }

        return sum;
    }
}