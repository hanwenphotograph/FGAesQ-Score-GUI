using System.Globalization;

namespace Fgaesq.Desktop.Inference;

internal static class RatingSampling
{
    public const int DefaultPasses = 3;
    public const int MaximumPasses = 10;
    public const double WarningVariance = 0.04;

    public static bool IsValid(int passes) => passes is >= 1 and <= MaximumPasses;

    public static bool HasWarning(double? variance) => variance is >= WarningVariance;

    public static string? Warning(double? variance) => variance is { } value && HasWarning(value)
        ? $"多次评分波动较大（方差 {value.ToString("0.0000", CultureInfo.InvariantCulture)}）。可结合照片内容判断。"
        : null;
}
