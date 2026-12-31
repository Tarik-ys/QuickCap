using System;
using System.Globalization;

namespace QuickCap.Services;

/// <summary>
/// Pure helpers for the optional timed auto-stop feature (0 = unlimited).
/// </summary>
public static class RecordingTimerService
{
    public const int MinSeconds = 10;

    public const int MaxSeconds = 86400;

    public static int NormalizeSeconds(int seconds)
    {
        return seconds <= 0 ? 0 : Math.Clamp(seconds, MinSeconds, MaxSeconds);
    }

    public static TimeSpan? GetLimit(int seconds)
    {
        int normalized = NormalizeSeconds(seconds);
        return normalized == 0 ? null : TimeSpan.FromSeconds(normalized);
    }

    public static TimeSpan? GetRemaining(TimeSpan elapsed, int seconds)
    {
        TimeSpan? limit = GetLimit(seconds);
        if (limit == null)
        {
            return null;
        }
        TimeSpan remaining = limit.Value - elapsed;
        return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
    }

    public static bool IsExpired(TimeSpan elapsed, int seconds)
    {
        TimeSpan? remaining = GetRemaining(elapsed, seconds);
        return remaining.HasValue && remaining.Value <= TimeSpan.Zero;
    }

    /// <summary>Formats as mm:ss, or h:mm:ss when an hour or more remains (rounded up to whole seconds).</summary>
    public static string FormatRemaining(TimeSpan remaining)
    {
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }
        long total = (long)Math.Ceiling(remaining.TotalSeconds);
        long hours = total / 3600;
        long minutes = total % 3600 / 60;
        long secs = total % 60;
        return hours > 0
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:D2}:{2:D2}", hours, minutes, secs)
            : string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", minutes, secs);
    }

    public static bool TryParseSeconds(string? text, out int seconds)
    {
        seconds = 0;
        if (!int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            return false;
        }
        seconds = NormalizeSeconds(parsed);
        return true;
    }
}
