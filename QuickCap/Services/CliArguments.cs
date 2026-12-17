using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
    string? LanguageOverride);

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
            else if (arg.Equals("--lang", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    languageOverride = LocalizationService.NormalizeLanguage(args[++i]);
                }
            }
        }

        return new CliOptions(showHelp, showVersion, showDiagnostics, forcePortable, languageOverride);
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
        return version != null ? $"{version.Major}.{version.Minor}.{version.Build}" : "2.2.0";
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
