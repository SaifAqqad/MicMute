namespace MicMute.Platform.Linux.Input;

/// <summary>An absolute axis's range.</summary>
internal readonly record struct AxisRange(int Minimum, int Maximum)
{
    public double Normalize(int value) => Math.Clamp((value - Minimum) / (double)(Maximum - Minimum), 0, 1);
}