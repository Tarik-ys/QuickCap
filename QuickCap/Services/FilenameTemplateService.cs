using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace QuickCap.Services;

public static class FilenameTemplateService
{
    public const string DefaultTemplate = "QuickCap_{date}_{time}_{mode}";

    public static IReadOnlyList<string> SupportedTokens { get; } =
        ["{date}", "{time}", "{datetime}", "{mode}", "{app}", "{fps}", "{encoder}"];

    private static readonly HashSet<char> InvalidChars = BuildInvalidCharSet();

    private static readonly HashSet<string> ReservedWindowsNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    private static readonly Regex TokenRegex = new Regex(
        @"\{(date|time|datetime|mode|app|fps|encoder)\}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static HashSet<char> BuildInvalidCharSet()
    {
        var set = new HashSet<char>(Path.GetInvalidFileNameChars())
        {
            '<', '>', ':', '"', '/', '\\', '|', '?', '*'
        };
        for (int i = 0; i < 32; i++)
        {
            set.Add((char)i);
        }
        return set;
    }

    public static string SanitizeSegment(string? raw, string fallback = "clip")
    {
        string cleaned = SanitizeCore(raw);
        if (string.IsNullOrEmpty(cleaned))
        {
            cleaned = SanitizeCore(fallback);
        }
        if (string.IsNullOrEmpty(cleaned))
        {
            cleaned = "clip";
        }
        return GuardReservedWindowsName(cleaned);
    }

    public static string FormatFileName(
        string? template,
        DateTime timestamp,
        string mode,
        string? activeApp = null,
        int fps = 60,
        string? encoder = null)
    {
        string effectiveTemplate = string.IsNullOrWhiteSpace(template) ? DefaultTemplate : template;
        string dateText = timestamp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string timeText = timestamp.ToString("HH-mm-ss", CultureInfo.InvariantCulture);
        string dateTimeText = timestamp.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        string safeMode = SanitizeSegment(mode, "clip");
        string safeApp = SanitizeSegment(activeApp, "desktop");
        string safeFps = Math.Max(1, fps).ToString(CultureInfo.InvariantCulture);
        string safeEncoder = SanitizeSegment(encoder, "auto");

        string expanded = TokenRegex.Replace(effectiveTemplate, match =>
        {
            return match.Groups[1].Value.ToLowerInvariant() switch
            {
                "date" => dateText,
                "time" => timeText,
                "datetime" => dateTimeText,
                "mode" => safeMode,
                "app" => safeApp,
                "fps" => safeFps,
                "encoder" => safeEncoder,
                _ => string.Empty
            };
        });

        string defaultFallback = $"QuickCap_{dateText}_{timeText}_{safeMode}";
        return SanitizeSegment(expanded, defaultFallback);
    }

    public static string BuildUniquePath(
        string directory,
        string? template,
        string extension,
        DateTime timestamp,
        string mode,
        string? activeApp = null,
        int fps = 60,
        string? encoder = null)
    {
        string targetDir = string.IsNullOrWhiteSpace(directory)
            ? Environment.CurrentDirectory
            : directory;

        string normalizedExt = NormalizeExtension(extension);
        string stem = FormatFileName(template, timestamp, mode, activeApp, fps, encoder);

        string candidate = Path.Combine(targetDir, stem + normalizedExt);
        if (!File.Exists(candidate))
        {
            return candidate;
        }

        int suffix = 2;
        while (true)
        {
            string numbered = Path.Combine(targetDir, $"{stem}_{suffix}{normalizedExt}");
            if (!File.Exists(numbered))
            {
                return numbered;
            }
            suffix++;
        }
    }

    private static string SanitizeCore(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(raw.Length);
        foreach (char ch in raw)
        {
            if (!InvalidChars.Contains(ch))
            {
                sb.Append(ch);
            }
        }

        string cleaned = sb.ToString();
        while (cleaned.Contains("..", StringComparison.Ordinal))
        {
            cleaned = cleaned.Replace("..", string.Empty, StringComparison.Ordinal);
        }

        return TrimWhitespaceAndDots(cleaned);
    }

    private static string TrimWhitespaceAndDots(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        int start = 0;
        int end = value.Length - 1;
        while (start <= end && (char.IsWhiteSpace(value[start]) || value[start] == '.'))
        {
            start++;
        }
        while (end >= start && (char.IsWhiteSpace(value[end]) || value[end] == '.'))
        {
            end--;
        }
        return start > end ? string.Empty : value.Substring(start, end - start + 1);
    }

    private static string GuardReservedWindowsName(string value)
    {
        int dotIndex = value.IndexOf('.');
        string basePart = dotIndex >= 0 ? value.Substring(0, dotIndex) : value;
        if (ReservedWindowsNames.Contains(value) || ReservedWindowsNames.Contains(basePart))
        {
            return "_" + value;
        }
        return value;
    }

    private static string NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return ".mp4";
        }

        string raw = extension.Trim().TrimStart('.');
        string sanitized = SanitizeCore(raw);
        if (string.IsNullOrEmpty(sanitized))
        {
            return ".mp4";
        }
        return "." + sanitized;
    }
}
