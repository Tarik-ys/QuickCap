using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuickCap.Models;

namespace QuickCap.Services;

public sealed record CliOptions(
    bool ShowHelp,
    bool ShowVersion,
    bool ShowDiagnostics,
    bool ForcePortable,
    string? LanguageOverride,
    string? ProfileName = null,
    bool ListProfiles = false,
    int? DurationSeconds = null);

public static class CliArguments
{
    private static readonly JsonSerializerOptions DiagnosticsJsonOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static CliOptions Parse(string[]? args)
    {
        if (args == null || args.Length == 0)
        {
            return new CliOptions(false, false, false, false, null);
        }

        bool showHelp = false;
        bool showVersion = false;
        bool showDiagnostics = false;
        bool forcePortable = false;
        string? languageOverride = null;
        string? profileName = null;
        bool listProfiles = false;
        int? durationSeconds = null;

        for (int i = 0; i < args.Length; i++)
        {
            string? raw = args[i];
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string arg = raw.Trim();
            if (arg.Equals("--help", StringComparison.OrdinalIgnoreCase)
                || arg.Equals("-h", StringComparison.OrdinalIgnoreCase)
                || arg.Equals("/?", StringComparison.OrdinalIgnoreCase))
            {
                showHelp = true;
            }
            else if (arg.Equals("--version", StringComparison.OrdinalIgnoreCase)
                || arg.Equals("-v", StringComparison.OrdinalIgnoreCase))
            {
                showVersion = true;
            }
            else if (arg.Equals("--diagnostics", StringComparison.OrdinalIgnoreCase))
            {
                showDiagnostics = true;
            }
            else if (arg.Equals("--portable", StringComparison.OrdinalIgnoreCase))
            {
                forcePortable = true;
            }
            else if (arg.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase))
            {
                string value = arg.Substring("--lang=".Length);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    languageOverride = LocalizationService.NormalizeLanguage(value);
                }
            }
            else if (arg.Equals("--list-profiles", StringComparison.OrdinalIgnoreCase))
            {
                listProfiles = true;
            }
            else if (arg.StartsWith("--profile=", StringComparison.OrdinalIgnoreCase))
            {
                string value = arg.Substring("--profile=".Length).Trim();
                profileName = value.Length > 0 ? value : null;
            }
            else if (arg.Equals("--profile", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    profileName = args[++i].Trim();
                }
            }
            else if (arg.StartsWith("--duration=", StringComparison.OrdinalIgnoreCase))
            {
                if (RecordingTimerService.TryParseSeconds(arg.Substring("--duration=".Length), out int parsedSeconds))
                {
                    durationSeconds = parsedSeconds;
                }
            }
            else if (arg.Equals("--duration", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length && RecordingTimerService.TryParseSeconds(args[i + 1], out int parsedSeconds))
                {
                    durationSeconds = parsedSeconds;
                    i++;
                }
            }
            else if (arg.Equals("--lang", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    languageOverride = LocalizationService.NormalizeLanguage(args[++i]);
                }
            }
        }

        return new CliOptions(showHelp, showVersion, showDiagnostics, forcePortable, languageOverride, profileName, listProfiles, durationSeconds);
    }

    public static string GetAppVersion()
    {
        Assembly assembly = typeof(CliArguments).Assembly;
        string? informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            int plusIndex = informational.IndexOf('+');
            return plusIndex >= 0 ? informational.Substring(0, plusIndex) : informational;
        }

        Version? version = assembly.GetName().Version;
        return version != null ? $"{version.Major}.{version.Minor}.{version.Build}" : "2.4.0";
    }

    public static string FormatVersion()
    {
        return $"QuickCap {GetAppVersion()}";
    }

    public static string FormatHelp()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine(FormatVersion());
        sb.AppendLine("Ultra-lightweight, GPU-accelerated Windows screen recorder and Instant Replay tool.");
        sb.AppendLine();
        sb.AppendLine("Usage:");
        sb.AppendLine("  QuickCap.exe [options]");
        sb.AppendLine();
        sb.AppendLine("Options:");
        sb.AppendLine("  -h, --help             Show this help message and exit");
        sb.AppendLine("  -v, --version          Show version information and exit");
        sb.AppendLine("  --diagnostics          Print system, language, FFmpeg, and encoder diagnostics as JSON");
        sb.AppendLine("  --portable             Store settings and logs in ./data beside the executable");
        sb.AppendLine("  --lang <en|tr|de|auto> Override UI language (en, tr, de, or auto)");
        sb.AppendLine("  --profile <name>       Start with a recording profile (Gameplay, Tutorial, BugReport, CleanScreen or custom)");
        sb.AppendLine("  --list-profiles        List available recording profiles and exit");
        sb.AppendLine("  --duration <sec>       Auto-stop recordings after N seconds (0 = unlimited, 10..86400)");
        return sb.ToString().TrimEnd();
    }

    public static string FormatProfileList(AppSettings? settings)
    {
        StringBuilder sb = new StringBuilder();
        foreach (RecordingProfile p in RecordingProfileService.GetAll(settings))
        {
            string kind = RecordingProfileService.IsBuiltInName(p.Name) ? "built-in" : "custom";
            string stop = p.AutoStopSeconds == 0 ? "unlimited" : p.AutoStopSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + "s";
            sb.AppendLine(System.FormattableString.Invariant($"{p.Name} ({kind}): {p.FrameRate} FPS, {p.Quality}, preset {p.EncoderPreset}, auto-stop {stop}"));
        }
        return sb.ToString().TrimEnd();
    }

    public static string BuildDiagnosticsReport(AppSettings? settings, IReadOnlyList<EncoderInfo>? encoders = null)
    {
        AppSettings effectiveSettings = settings ?? new AppSettings();
        if (settings == null)
        {
            effectiveSettings.EnsureDefaults();
        }
        string filenameTemplate = string.IsNullOrWhiteSpace(effectiveSettings.FilenameTemplate)
            ? FilenameTemplateService.DefaultTemplate
            : effectiveSettings.FilenameTemplate;
        string configuredLanguage = LocalizationService.NormalizeLanguage(effectiveSettings.Language);
        string effectiveLanguage = LocalizationService.ResolveLanguage(configuredLanguage);
        string ffmpegPath = FfmpegLocator.FindFfmpeg();
        bool ffmpegAvailable = File.Exists(ffmpegPath);

        double workingSetMb;
        using (Process current = Process.GetCurrentProcess())
        {
            workingSetMb = Math.Round(current.WorkingSet64 / (1024.0 * 1024.0), 2);
        }

        var payload = new
        {
            AppName = "QuickCap",
            Version = GetAppVersion(),
            OsDescription = RuntimeInformation.OSDescription,
            RuntimeDescription = RuntimeInformation.FrameworkDescription,
            ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
            PortableMode = AppSettings.IsPortableMode,
            SettingsDirectory = AppSettings.SettingsDirectory,
            OutputDirectory = effectiveSettings.OutputDirectory,
            FilenameTemplate = filenameTemplate,
            ActiveProfile = effectiveSettings.ActiveProfileName,
            AutoStopSeconds = effectiveSettings.AutoStopSeconds,
            AvailableProfiles = RecordingProfileService.GetAll(effectiveSettings).Select(p => p.Name).ToArray(),
            MaxStorageMb = effectiveSettings.MaxStorageMb,
            AutoCleanupOldRecordings = effectiveSettings.AutoCleanupOldRecordings,
            ConfiguredLanguage = configuredLanguage,
            EffectiveLanguage = effectiveLanguage,
            FfmpegPath = ffmpegPath,
            FfmpegAvailable = ffmpegAvailable,
            DetectedEncoders = encoders ?? Array.Empty<EncoderInfo>(),
            WorkingSetMb = workingSetMb
        };

        return JsonSerializer.Serialize(payload, DiagnosticsJsonOptions);
    }
}
