using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuickCap.Models;

namespace QuickCap.Services;

public static class RecordingProfileService
{
    public const string Gameplay = "Gameplay";
    public const string Tutorial = "Tutorial";
    public const string BugReport = "BugReport";
    public const string CleanScreen = "CleanScreen";

    public const int MaxNameLength = 40;
    public const int MaxCustomProfiles = 20;
    public const int MaxImportBytes = 16 * 1024;

    private static readonly SearchValues<char> InvalidNameChars = SearchValues.Create(Path.GetInvalidFileNameChars());
    private static readonly SearchValues<char> InvalidTemplateChars = SearchValues.Create(
        Path.GetInvalidFileNameChars().Where(static c => c != '{' && c != '}').ToArray());

    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static IReadOnlyList<RecordingProfile> BuiltInProfiles { get; } = new[]
    {
        new RecordingProfile
        {
            Name = Gameplay, FrameRate = 60, Quality = QualityProfile.High, EncoderPreset = EncoderSpeedPreset.Fast,
            RecordSystemAudio = true, RecordMicrophone = false, CaptureCursor = true, ShowHudDuringRecording = false,
            AutoStopSeconds = 0, FilenameTemplate = "Gameplay_{app}_{date}_{time}"
        },
        new RecordingProfile
        {
            Name = Tutorial, FrameRate = 30, Quality = QualityProfile.High, EncoderPreset = EncoderSpeedPreset.Balanced,
            RecordSystemAudio = true, RecordMicrophone = true, CaptureCursor = true, ShowHudDuringRecording = true,
            AutoStopSeconds = 0, FilenameTemplate = "Tutorial_{date}_{time}"
        },
        new RecordingProfile
        {
            Name = BugReport, FrameRate = 30, Quality = QualityProfile.Balanced, EncoderPreset = EncoderSpeedPreset.Fast,
            RecordSystemAudio = false, RecordMicrophone = true, CaptureCursor = true, ShowHudDuringRecording = true,
            AutoStopSeconds = 120, FilenameTemplate = "BugReport_{date}_{time}"
        },
        new RecordingProfile
        {
            Name = CleanScreen, FrameRate = 30, Quality = QualityProfile.High, EncoderPreset = EncoderSpeedPreset.Quality,
            RecordSystemAudio = false, RecordMicrophone = false, CaptureCursor = false, ShowHudDuringRecording = false,
            AutoStopSeconds = 0, FilenameTemplate = "Clean_{date}_{time}"
        }
    };

    public static bool IsBuiltInName(string? name)
    {
        return FindIn(BuiltInProfiles, name) != null;
    }

    /// <summary>Case-insensitive lookup ignoring spaces, dashes and underscores ("bug-report" == "BugReport").</summary>
    public static RecordingProfile? FindIn(IEnumerable<RecordingProfile>? profiles, string? name)
    {
        string key = ToKey(name);
        if (key.Length == 0 || profiles == null)
        {
            return null;
        }
        foreach (RecordingProfile p in profiles)
        {
            if (p != null && string.Equals(ToKey(p.Name), key, StringComparison.Ordinal))
            {
                return p;
            }
        }
        return null;
    }

    public static IReadOnlyList<RecordingProfile> GetAll(AppSettings? settings)
    {
        List<RecordingProfile> all = BuiltInProfiles.Select(p => p.Clone()).ToList();
        if (settings?.CustomProfiles != null)
        {
            all.AddRange(settings.CustomProfiles.Where(p => p != null).Select(p => p.Clone()));
        }
        return all;
    }

    public static RecordingProfile? Find(AppSettings? settings, string? name)
    {
        return FindIn(GetAll(settings), name)?.Clone();
    }

    public static string GetDisplayName(RecordingProfile profile)
    {
        string? key = ToKey(profile.Name) switch
        {
            "gameplay" => "profile.gameplay",
            "tutorial" => "profile.tutorial",
            "bugreport" => "profile.bugreport",
            "cleanscreen" => "profile.cleanscreen",
            _ => null,
        };
        return key != null && IsBuiltInName(profile.Name) ? LocalizationService.T(key) : profile.Name;
    }

    /// <summary>Copies the profile's recording options onto <paramref name="settings"/>.</summary>
    public static void Apply(RecordingProfile profile, AppSettings settings)
    {
        RecordingProfile safe = Sanitize(profile) ?? throw new ArgumentException("Invalid recording profile.", nameof(profile));
        settings.FrameRate = safe.FrameRate;
        settings.Quality = safe.Quality;
        settings.EncoderPreset = safe.EncoderPreset;
        settings.RecordSystemAudio = safe.RecordSystemAudio;
        settings.RecordMicrophone = safe.RecordMicrophone;
        settings.CaptureCursor = safe.CaptureCursor;
        settings.ShowHudDuringRecording = safe.ShowHudDuringRecording;
        settings.AutoStopSeconds = safe.AutoStopSeconds;
        settings.FilenameTemplate = safe.FilenameTemplate;
        settings.ActiveProfileName = safe.Name;
    }

    public static RecordingProfile CaptureFrom(AppSettings settings, string name)
    {
        return new RecordingProfile
        {
            Name = name,
            FrameRate = settings.FrameRate,
            Quality = settings.Quality,
            EncoderPreset = settings.EncoderPreset,
            RecordSystemAudio = settings.RecordSystemAudio,
            RecordMicrophone = settings.RecordMicrophone,
            CaptureCursor = settings.CaptureCursor,
            ShowHudDuringRecording = settings.ShowHudDuringRecording,
            AutoStopSeconds = settings.AutoStopSeconds,
            FilenameTemplate = settings.FilenameTemplate
        };
    }

    /// <summary>Returns a validated copy (clamped values, safe name/template) or null when the name is unusable.</summary>
    public static RecordingProfile? Sanitize(RecordingProfile? profile)
    {
        if (profile == null)
        {
            return null;
        }
        string name = SanitizeName(profile.Name);
        if (name.Length == 0)
        {
            return null;
        }
        string template = SanitizeTemplate(profile.FilenameTemplate);
        return new RecordingProfile
        {
            Name = name,
            FrameRate = Math.Clamp(profile.FrameRate, 15, 240),
            Quality = Enum.IsDefined(profile.Quality) ? profile.Quality : QualityProfile.Balanced,
            EncoderPreset = Enum.IsDefined(profile.EncoderPreset) ? profile.EncoderPreset : EncoderSpeedPreset.Balanced,
            RecordSystemAudio = profile.RecordSystemAudio,
            RecordMicrophone = profile.RecordMicrophone,
            CaptureCursor = profile.CaptureCursor,
            ShowHudDuringRecording = profile.ShowHudDuringRecording,
            AutoStopSeconds = RecordingTimerService.NormalizeSeconds(profile.AutoStopSeconds),
            FilenameTemplate = template
        };
    }

    public static string SanitizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }
        StringBuilder sb = new StringBuilder(Math.Min(name.Length, MaxNameLength));
        foreach (char c in name)
        {
            if (!char.IsControl(c) && !InvalidNameChars.Contains(c))
            {
                sb.Append(c);
            }
        }
        string cleaned = sb.ToString().Trim();
        return cleaned.Length > MaxNameLength ? cleaned.Substring(0, MaxNameLength).TrimEnd() : cleaned;
    }

    public static string SanitizeTemplate(string? template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return FilenameTemplateService.DefaultTemplate;
        }
        ReadOnlySpan<char> span = template.AsSpan();
        int firstInvalid = span.IndexOfAny(InvalidTemplateChars);
        string cleaned;
        if (firstInvalid < 0)
        {
            cleaned = template.Trim();
        }
        else
        {
            StringBuilder sb = new StringBuilder(template.Length - 1);
            sb.Append(span.Slice(0, firstInvalid));
            for (int i = firstInvalid + 1; i < span.Length; i++)
            {
                char c = span[i];
                if (!InvalidTemplateChars.Contains(c))
                {
                    sb.Append(c);
                }
            }
            cleaned = sb.ToString().Trim();
        }
        if (cleaned.Length > 80)
        {
            cleaned = cleaned.Substring(0, 80);
        }
        return cleaned.Length == 0 ? FilenameTemplateService.DefaultTemplate : cleaned;
    }

    /// <summary>Drops null/invalid entries, built-in name collisions and duplicates; caps the list size.</summary>
    public static List<RecordingProfile> SanitizeCustomProfiles(IEnumerable<RecordingProfile?>? profiles)
    {
        List<RecordingProfile> result = new List<RecordingProfile>();
        if (profiles == null)
        {
            return result;
        }
        foreach (RecordingProfile? candidate in profiles)
        {
            RecordingProfile? safe = Sanitize(candidate);
            if (safe == null || IsBuiltInName(safe.Name) || FindIn(result, safe.Name) != null)
            {
                continue;
            }
            result.Add(safe);
            if (result.Count >= MaxCustomProfiles)
            {
                break;
            }
        }
        return result;
    }

    /// <summary>Adds or replaces a custom profile. Returns false for built-in/invalid names or when the list is full.</summary>
    public static bool SaveCustom(AppSettings settings, RecordingProfile profile)
    {
        RecordingProfile? safe = Sanitize(profile);
        if (safe == null || IsBuiltInName(safe.Name))
        {
            return false;
        }
        settings.CustomProfiles ??= new List<RecordingProfile>();
        RecordingProfile? existing = FindIn(settings.CustomProfiles, safe.Name);
        if (existing != null)
        {
            settings.CustomProfiles.Remove(existing);
        }
        else if (settings.CustomProfiles.Count >= MaxCustomProfiles)
        {
            return false;
        }
        settings.CustomProfiles.Add(safe);
        return true;
    }

    public static bool DeleteCustom(AppSettings settings, string? name)
    {
        RecordingProfile? existing = FindIn(settings.CustomProfiles, name);
        return existing != null && settings.CustomProfiles.Remove(existing);
    }

    public static string ExportJson(RecordingProfile profile)
    {
        RecordingProfile safe = Sanitize(profile) ?? throw new ArgumentException("Invalid recording profile.", nameof(profile));
        return JsonSerializer.Serialize(safe, JsonOptions);
    }

    public static bool TryImportJson(string? json, out RecordingProfile? profile, out string error)
    {
        profile = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "Profile JSON is empty.";
            return false;
        }
        if (json.Length > MaxImportBytes)
        {
            error = "Profile JSON is too large.";
            return false;
        }
        try
        {
            RecordingProfile? parsed = JsonSerializer.Deserialize<RecordingProfile>(json, JsonOptions);
            RecordingProfile? safe = Sanitize(parsed);
            if (safe == null)
            {
                error = "Profile has no valid name.";
                return false;
            }
            if (IsBuiltInName(safe.Name))
            {
                error = "Profile name is reserved for a built-in preset.";
                return false;
            }
            profile = safe;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            error = "Profile JSON is invalid: " + ex.Message;
            return false;
        }
    }

    private static string ToKey(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }
        Span<char> buffer = name.Length <= 128 ? stackalloc char[name.Length] : new char[name.Length];
        int written = 0;
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsLetterOrDigit(c))
            {
                buffer[written++] = char.ToLowerInvariant(c);
            }
        }
        return written == 0 ? string.Empty : new string(buffer.Slice(0, written));
    }
}
