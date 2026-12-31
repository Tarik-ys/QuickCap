using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using QuickCap.Models;
using QuickCap.Services;
using Xunit;

namespace QuickCap.Tests;

[Collection("Sequential")]
public sealed class ProfilesAndTimerTests
{
    private static AppSettings NewSettings()
    {
        AppSettings s = new AppSettings();
        s.EnsureDefaults();
        return s;
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    [InlineData(1, 10)]
    [InlineData(10, 10)]
    [InlineData(300, 300)]
    [InlineData(99999, 86400)]
    public void NormalizeSeconds_ClampsPositiveValuesAndKeepsZeroUnlimited(int input, int expected)
    {
        Assert.Equal(expected, RecordingTimerService.NormalizeSeconds(input));
    }

    [Fact]
    public void GetRemaining_ReturnsNullWhenUnlimited()
    {
        Assert.Null(RecordingTimerService.GetRemaining(TimeSpan.FromHours(5), 0));
        Assert.False(RecordingTimerService.IsExpired(TimeSpan.FromHours(5), 0));
    }

    [Fact]
    public void GetRemaining_CountsDownAndNeverGoesNegative()
    {
        Assert.Equal(TimeSpan.FromSeconds(50), RecordingTimerService.GetRemaining(TimeSpan.FromSeconds(10), 60));
        Assert.Equal(TimeSpan.Zero, RecordingTimerService.GetRemaining(TimeSpan.FromSeconds(500), 60));
    }

    [Fact]
    public void IsExpired_TriggersExactlyAtLimit()
    {
        Assert.False(RecordingTimerService.IsExpired(TimeSpan.FromSeconds(59.9), 60));
        Assert.True(RecordingTimerService.IsExpired(TimeSpan.FromSeconds(60), 60));
        Assert.True(RecordingTimerService.IsExpired(TimeSpan.FromSeconds(61), 60));
    }

    [Fact]
    public void GetRemaining_ClampsTinyConfiguredLimitToMinimum()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), RecordingTimerService.GetLimit(3));
    }

    [Theory]
    [InlineData(65, "01:05")]
    [InlineData(3600, "1:00:00")]
    [InlineData(0, "00:00")]
    [InlineData(3725, "1:02:05")]
    public void FormatRemaining_UsesCompactClock(int seconds, string expected)
    {
        Assert.Equal(expected, RecordingTimerService.FormatRemaining(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void FormatRemaining_RoundsPartialSecondsUp()
    {
        Assert.Equal("00:01", RecordingTimerService.FormatRemaining(TimeSpan.FromMilliseconds(400)));
    }

    [Theory]
    [InlineData("90", true, 90)]
    [InlineData(" 5 ", true, 10)]
    [InlineData("0", true, 0)]
    [InlineData("abc", false, 0)]
    [InlineData("", false, 0)]
    [InlineData(null, false, 0)]
    public void TryParseSeconds_ParsesInvariantly(string? text, bool ok, int expected)
    {
        Assert.Equal(ok, RecordingTimerService.TryParseSeconds(text, out int seconds));
        Assert.Equal(expected, seconds);
    }

    [Fact]
    public void BuiltInProfiles_ContainTheFourPresets()
    {
        string[] names = RecordingProfileService.BuiltInProfiles.Select(p => p.Name).ToArray();
        Assert.Equal(new[] { "Gameplay", "Tutorial", "BugReport", "CleanScreen" }, names);
    }

    [Theory]
    [InlineData("Gameplay")]
    [InlineData("Tutorial")]
    [InlineData("BugReport")]
    [InlineData("CleanScreen")]
    public void BuiltInProfiles_AreValidAndSurviveSanitize(string name)
    {
        RecordingProfile original = RecordingProfileService.FindIn(RecordingProfileService.BuiltInProfiles, name)!;
        RecordingProfile? safe = RecordingProfileService.Sanitize(original);
        Assert.NotNull(safe);
        Assert.Equal(original.FrameRate, safe!.FrameRate);
        Assert.Equal(original.AutoStopSeconds, safe.AutoStopSeconds);
        Assert.Equal(original.FilenameTemplate, safe.FilenameTemplate);
    }

    [Fact]
    public void BuiltInProfiles_HaveDistinctBehaviour()
    {
        RecordingProfile clean = RecordingProfileService.FindIn(RecordingProfileService.BuiltInProfiles, "CleanScreen")!;
        RecordingProfile bug = RecordingProfileService.FindIn(RecordingProfileService.BuiltInProfiles, "BugReport")!;
        RecordingProfile game = RecordingProfileService.FindIn(RecordingProfileService.BuiltInProfiles, "Gameplay")!;
        Assert.False(clean.CaptureCursor);
        Assert.False(clean.ShowHudDuringRecording);
        Assert.True(bug.AutoStopSeconds > 0);
        Assert.Equal(60, game.FrameRate);
    }

    [Theory]
    [InlineData("bug-report", "BugReport")]
    [InlineData("BUGREPORT", "BugReport")]
    [InlineData("clean screen", "CleanScreen")]
    [InlineData("gameplay", "Gameplay")]
    [InlineData("  Tutorial ", "Tutorial")]
    public void Find_MatchesLooselyAndCaseInsensitively(string query, string expected)
    {
        Assert.Equal(expected, RecordingProfileService.Find(NewSettings(), query)?.Name);
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("")]
    [InlineData(null)]
    public void Find_ReturnsNullForUnknown(string? query)
    {
        Assert.Null(RecordingProfileService.Find(NewSettings(), query));
    }

    [Fact]
    public void Apply_CopiesEveryProfileFieldOntoSettings()
    {
        AppSettings s = NewSettings();
        RecordingProfile p = RecordingProfileService.Find(s, "BugReport")!;
        RecordingProfileService.Apply(p, s);
        Assert.Equal(p.FrameRate, s.FrameRate);
        Assert.Equal(p.Quality, s.Quality);
        Assert.Equal(p.EncoderPreset, s.EncoderPreset);
        Assert.Equal(p.RecordSystemAudio, s.RecordSystemAudio);
        Assert.Equal(p.RecordMicrophone, s.RecordMicrophone);
        Assert.Equal(p.CaptureCursor, s.CaptureCursor);
        Assert.Equal(p.ShowHudDuringRecording, s.ShowHudDuringRecording);
        Assert.Equal(p.AutoStopSeconds, s.AutoStopSeconds);
        Assert.Equal(p.FilenameTemplate, s.FilenameTemplate);
        Assert.Equal("BugReport", s.ActiveProfileName);
    }

    [Fact]
    public void Apply_ClampsOutOfRangeValues()
    {
        AppSettings s = NewSettings();
        RecordingProfileService.Apply(new RecordingProfile { Name = "X", FrameRate = 9999, AutoStopSeconds = 2 }, s);
        Assert.Equal(240, s.FrameRate);
        Assert.Equal(10, s.AutoStopSeconds);
    }

    [Fact]
    public void SaveCustom_AddsReplacesAndDeletes()
    {
        AppSettings s = NewSettings();
        Assert.True(RecordingProfileService.SaveCustom(s, new RecordingProfile { Name = "Mine", FrameRate = 24 }));
        Assert.True(RecordingProfileService.SaveCustom(s, new RecordingProfile { Name = "mine", FrameRate = 48 }));
        Assert.Single(s.CustomProfiles);
        Assert.Equal(48, s.CustomProfiles[0].FrameRate);
        Assert.Contains(RecordingProfileService.GetAll(s), p => p.Name == "mine");
        Assert.True(RecordingProfileService.DeleteCustom(s, "MINE"));
        Assert.Empty(s.CustomProfiles);
        Assert.False(RecordingProfileService.DeleteCustom(s, "Mine"));
    }

    [Fact]
    public void SaveCustom_RejectsBuiltInAndBlankNames()
    {
        AppSettings s = NewSettings();
        Assert.False(RecordingProfileService.SaveCustom(s, new RecordingProfile { Name = "gameplay" }));
        Assert.False(RecordingProfileService.SaveCustom(s, new RecordingProfile { Name = "   " }));
        Assert.Empty(s.CustomProfiles);
    }

    [Fact]
    public void SaveCustom_EnforcesMaximumCount()
    {
        AppSettings s = NewSettings();
        for (int i = 0; i < RecordingProfileService.MaxCustomProfiles; i++)
        {
            Assert.True(RecordingProfileService.SaveCustom(s, new RecordingProfile { Name = "P" + i }));
        }
        Assert.False(RecordingProfileService.SaveCustom(s, new RecordingProfile { Name = "Overflow" }));
    }

    [Fact]
    public void ExportThenImport_RoundTrips()
    {
        RecordingProfile original = new RecordingProfile
        {
            Name = "Stream", FrameRate = 45, Quality = QualityProfile.Ultra, EncoderPreset = EncoderSpeedPreset.Quality,
            RecordSystemAudio = false, RecordMicrophone = true, CaptureCursor = false, ShowHudDuringRecording = false,
            AutoStopSeconds = 600, FilenameTemplate = "Stream_{date}"
        };
        string json = RecordingProfileService.ExportJson(original);
        Assert.Contains("\"Ultra\"", json);
        Assert.True(RecordingProfileService.TryImportJson(json, out RecordingProfile? imported, out string error), error);
        Assert.Equal("Stream", imported!.Name);
        Assert.Equal(45, imported.FrameRate);
        Assert.Equal(QualityProfile.Ultra, imported.Quality);
        Assert.Equal(600, imported.AutoStopSeconds);
        Assert.False(imported.CaptureCursor);
        Assert.Equal("Stream_{date}", imported.FilenameTemplate);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json at all")]
    [InlineData("[1,2,3]")]
    [InlineData("{\"Name\":\"\"}")]
    [InlineData("{\"Name\":\"Gameplay\"}")]
    [InlineData("{\"Name\":\"Bad\",\"Quality\":\"Nonsense\"}")]
    public void TryImportJson_RejectsInvalidInput(string json)
    {
        Assert.False(RecordingProfileService.TryImportJson(json, out RecordingProfile? profile, out string error));
        Assert.Null(profile);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void TryImportJson_RejectsOversizedPayload()
    {
        string json = "{\"Name\":\"Big\",\"FilenameTemplate\":\"" + new string('a', RecordingProfileService.MaxImportBytes) + "\"}";
        Assert.False(RecordingProfileService.TryImportJson(json, out _, out _));
    }

    [Fact]
    public void TryImportJson_SanitizesHostileValues()
    {
        string json = "{\"Name\":\"a<b>:c|d\",\"FrameRate\":1,\"AutoStopSeconds\":99999999,\"FilenameTemplate\":\"..\\\\evil/{date}\"}";
        Assert.True(RecordingProfileService.TryImportJson(json, out RecordingProfile? p, out string error), error);
        Assert.Equal("abcd", p!.Name);
        Assert.Equal(15, p.FrameRate);
        Assert.Equal(86400, p.AutoStopSeconds);
        Assert.DoesNotContain("/", p.FilenameTemplate);
        Assert.DoesNotContain("\\", p.FilenameTemplate);
    }

    [Fact]
    public void SanitizeCustomProfiles_DropsNullsBuiltInsAndDuplicates()
    {
        List<RecordingProfile> clean = RecordingProfileService.SanitizeCustomProfiles(new RecordingProfile?[]
        {
            null,
            new RecordingProfile { Name = "Tutorial" },
            new RecordingProfile { Name = "A" },
            new RecordingProfile { Name = "a" },
            new RecordingProfile { Name = "B" }
        });
        Assert.Equal(new[] { "A", "B" }, clean.Select(p => p.Name).ToArray());
    }

    [Fact]
    public void EnsureDefaults_NormalizesAutoStopAndCustomProfiles()
    {
        AppSettings s = new AppSettings { AutoStopSeconds = 4, ActiveProfileName = "  Gameplay " };
        s.CustomProfiles.Add(new RecordingProfile { Name = "Gameplay" });
        s.CustomProfiles.Add(new RecordingProfile { Name = "Mine", FrameRate = 1000 });
        s.EnsureDefaults();
        Assert.Equal(10, s.AutoStopSeconds);
        Assert.Equal("Gameplay", s.ActiveProfileName);
        Assert.Single(s.CustomProfiles);
        Assert.Equal(240, s.CustomProfiles[0].FrameRate);
    }

    [Fact]
    public void Settings_CloneKeepsProfilesAndAutoStop()
    {
        AppSettings s = NewSettings();
        s.AutoStopSeconds = 120;
        RecordingProfileService.SaveCustom(s, new RecordingProfile { Name = "Keep", FrameRate = 30 });
        AppSettings clone = s.Clone();
        Assert.Equal(120, clone.AutoStopSeconds);
        Assert.Equal("Keep", clone.CustomProfiles.Single().Name);
    }

    [Fact]
    public void Cli_ParsesProfileInBothForms()
    {
        Assert.Equal("Gameplay", CliArguments.Parse(new[] { "--profile", "Gameplay" }).ProfileName);
        Assert.Equal("Bug Report", CliArguments.Parse(new[] { "--profile=Bug Report" }).ProfileName);
        Assert.Null(CliArguments.Parse(new[] { "--profile" }).ProfileName);
    }

    [Fact]
    public void Cli_ParsesListProfiles()
    {
        Assert.True(CliArguments.Parse(new[] { "--list-profiles" }).ListProfiles);
        Assert.False(CliArguments.Parse(new[] { "--version" }).ListProfiles);
    }

    [Theory]
    [InlineData("--duration=90", 90)]
    [InlineData("--duration=5", 10)]
    [InlineData("--duration=0", 0)]
    [InlineData("--duration=999999", 86400)]
    public void Cli_ParsesDurationEqualsForm(string arg, int expected)
    {
        Assert.Equal(expected, CliArguments.Parse(new[] { arg }).DurationSeconds);
    }

    [Fact]
    public void Cli_ParsesDurationSeparatedFormAndIgnoresGarbage()
    {
        Assert.Equal(45, CliArguments.Parse(new[] { "--duration", "45" }).DurationSeconds);
        Assert.Null(CliArguments.Parse(new[] { "--duration", "soon" }).DurationSeconds);
        Assert.Null(CliArguments.Parse(Array.Empty<string>()).DurationSeconds);
    }

    [Fact]
    public void Cli_HelpDocumentsNewFlags()
    {
        string help = CliArguments.FormatHelp();
        Assert.Contains("--profile", help);
        Assert.Contains("--list-profiles", help);
        Assert.Contains("--duration", help);
    }

    [Fact]
    public void Cli_ProfileListIncludesBuiltInsAndCustom()
    {
        AppSettings s = NewSettings();
        RecordingProfileService.SaveCustom(s, new RecordingProfile { Name = "Mine" });
        string list = CliArguments.FormatProfileList(s);
        foreach (string n in new[] { "Gameplay", "Tutorial", "BugReport", "CleanScreen", "Mine (custom)" })
        {
            Assert.Contains(n, list);
        }
    }

    [Fact]
    public void Diagnostics_ReportsProfilesAndAutoStop()
    {
        AppSettings s = NewSettings();
        s.AutoStopSeconds = 90;
        string json = CliArguments.BuildDiagnosticsReport(s);
        using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(90, doc.RootElement.GetProperty("autoStopSeconds").GetInt32());
        Assert.Equal(4, doc.RootElement.GetProperty("availableProfiles").GetArrayLength());
    }

    [Fact]
    public void Version_IsBumpedTo230()
    {
        Assert.Equal("2.4.0", CliArguments.GetAppVersion());
    }

    [Fact]
    public void WebmPreset_BuildsVp9OpusArgsWithAudio()
    {
        MediaInfo info = new MediaInfo("in.mp4", 12.0, 1921, 1081, "h264", true, 1000);
        string args = MediaToolsService.BuildCompressArgs("in.mp4", "out.webm", CompressionPreset.WebmVp9, "libx264", info);
        Assert.Contains("-c:v libvpx-vp9", args);
        Assert.Contains("-c:a libopus", args);
        Assert.Contains("trunc(iw/2)*2:trunc(ih/2)*2", args);
        Assert.Contains("\"out.webm\"", args);
        Assert.DoesNotContain("libx264", args);
        Assert.DoesNotContain("-movflags", args);
    }

    [Fact]
    public void WebmPreset_DropsAudioWhenSourceHasNone()
    {
        MediaInfo info = new MediaInfo("in.mp4", 5.0, 640, 360, "h264", false, 1000);
        string args = MediaToolsService.BuildCompressArgs("in.mp4", "out.webm", CompressionPreset.WebmVp9, "libx264", info);
        Assert.Contains("-an", args);
        Assert.DoesNotContain("libopus", args);
    }

    [Fact]
    public void WebmPreset_IsCultureInvariant()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            MediaInfo info = new MediaInfo("in.mp4", 12.5, 1280, 720, "h264", true, 1000);
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            string en = MediaToolsService.BuildCompressArgs("in.mp4", "o.webm", CompressionPreset.WebmVp9, "libx264", info);
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            string tr = MediaToolsService.BuildCompressArgs("in.mp4", "o.webm", CompressionPreset.WebmVp9, "libx264", info);
            Assert.Equal(en, tr);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void WebmPreset_DoesNotChangeExistingPresetArgs()
    {
        MediaInfo info = new MediaInfo("in.mp4", 20.0, 1920, 1080, "h264", true, 1000);
        string discord = MediaToolsService.BuildCompressArgs("in.mp4", "o.mp4", CompressionPreset.Discord8MB, "libx264", info);
        Assert.Contains("libx264", discord);
        Assert.DoesNotContain("vp9", discord);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("tr")]
    [InlineData("de")]
    public void NewLocalizationKeys_ExistInEveryLanguage(string lang)
    {
        IReadOnlyDictionary<string, string> dict = LocalizationService.GetDictionaryForLanguage(lang);
        foreach (string key in NewKeys)
        {
            Assert.True(dict.ContainsKey(key) && !string.IsNullOrWhiteSpace(dict[key]), $"{lang} missing {key}");
        }
    }

    [Fact]
    public void NewLocalizationKeys_HaveMatchingPlaceholdersAcrossLanguages()
    {
        Regex ph = new Regex(@"\{(\d+)\}");
        foreach (string key in NewKeys)
        {
            string[] sets = new[] { "en", "tr", "de" }
                .Select(l => string.Join(",", ph.Matches(LocalizationService.GetDictionaryForLanguage(l)[key]).Select(m => m.Value).OrderBy(x => x)))
                .ToArray();
            Assert.True(sets[0] == sets[1] && sets[1] == sets[2], $"placeholder mismatch for {key}");
        }
    }

    [Fact]
    public void BuiltInProfileDisplayNames_AreLocalized()
    {
        try
        {
            LocalizationService.SetLanguage("tr");
            Assert.Equal("Oyun", RecordingProfileService.GetDisplayName(RecordingProfileService.BuiltInProfiles[0]));
            LocalizationService.SetLanguage("de");
            Assert.Equal("Fehlerbericht", RecordingProfileService.GetDisplayName(RecordingProfileService.BuiltInProfiles[2]));
            Assert.Equal("MyCustom", RecordingProfileService.GetDisplayName(new RecordingProfile { Name = "MyCustom" }));
        }
        finally
        {
            LocalizationService.SetLanguage(LocalizationService.AutoLanguage);
        }
    }

    private static readonly string[] NewKeys =
    {
        "post.compress.webm", "tray.profiles", "profile.none", "profile.gameplay", "profile.tutorial", "profile.bugreport",
        "profile.cleanscreen", "settings.profile.card_title", "settings.profile.selector_label", "settings.autostop.label",
        "hud.remaining", "notify.autostop_title", "notify.autostop_body", "notify.profile_applied_title",
        "notify.profile_applied_body", "notify.profile_missing_title", "notify.profile_missing_body"
    };
}
