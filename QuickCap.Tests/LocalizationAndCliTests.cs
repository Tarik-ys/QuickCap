using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using QuickCap.Models;
using QuickCap.Services;
using Xunit;

namespace QuickCap.Tests;

[Collection("Sequential")]
public sealed class LocalizationAndCliTests : IDisposable
{
    private readonly CultureInfo _originalUiCulture;

    public LocalizationAndCliTests()
    {
        _originalUiCulture = CultureInfo.CurrentUICulture;
        LocalizationService.SetLanguage(LocalizationService.AutoLanguage);
        AppSettings.ForcePortableMode = false;
    }

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _originalUiCulture;
        LocalizationService.SetLanguage(LocalizationService.AutoLanguage);
        AppSettings.ForcePortableMode = false;
    }

    [Theory]
    [InlineData(null, "auto")]
    [InlineData("", "auto")]
    [InlineData("   ", "auto")]
    [InlineData("auto", "auto")]
    [InlineData("AUTO", "auto")]
    [InlineData("fr-FR", "auto")]
    [InlineData("en", "en")]
    [InlineData("EN-US", "en")]
    [InlineData("en_GB", "en")]
    [InlineData("tr", "tr")]
    [InlineData("TR", "tr")]
    [InlineData("tr-TR", "tr")]
    [InlineData("tr_TR", "tr")]
    public void NormalizeLanguage_ResolvesExpectedCode(string? input, string expected)
    {
        Assert.Equal(expected, LocalizationService.NormalizeLanguage(input));
    }

    [Fact]
    public void SetLanguage_AutoResolvesUsingCurrentUiCultureWithEnglishFallback()
    {
        LocalizationService.SetLanguage("auto");
        Assert.Equal("auto", LocalizationService.ConfiguredLanguage);

        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");
        Assert.Equal("tr", LocalizationService.CurrentLanguage);
        Assert.Equal("Atanmadı", LocalizationService.T("hotkey.unassigned"));

        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        Assert.Equal("en", LocalizationService.CurrentLanguage);
        Assert.Equal("Unassigned", LocalizationService.T("hotkey.unassigned"));

        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        Assert.Equal("en", LocalizationService.CurrentLanguage);
        Assert.Equal("Unassigned", LocalizationService.T("hotkey.unassigned"));
    }

    [Fact]
    public void SupportedLanguages_And_Translations_WorkForAllCoreKeys()
    {
        Assert.Contains("auto", LocalizationService.SupportedLanguages);
        Assert.Contains("en", LocalizationService.SupportedLanguages);
        Assert.Contains("tr", LocalizationService.SupportedLanguages);

        Assert.Equal("missing.translation.key", LocalizationService.T("missing.translation.key"));
        Assert.Equal("QuickCap — Ready (Auto)", LocalizationService.T("tray.status.ready", "Auto"));

        string[] requiredKeys =
        {
            "app.already_running",
            "hotkey.unassigned",
            "tray.full_screen",
            "tray.region",
            "tray.window",
            "tray.quick_gif",
            "tray.screenshot",
            "tray.pause",
            "tray.resume",
            "tray.stop",
            "tray.mic_on",
            "tray.mic_muted",
            "tray.replay_start",
            "tray.replay_stop",
            "tray.replay_save",
            "tray.annotation_open",
            "tray.keystroke_open",
            "tray.gallery",
            "tray.open_folder",
            "tray.settings",
            "tray.exit",
            "settings.general.language",
            "settings.language.auto",
            "settings.language.en",
            "settings.language.tr"
        };

        foreach (string lang in new[] { "en", "tr" })
        {
            LocalizationService.SetLanguage(lang);
            Assert.Equal(lang, LocalizationService.CurrentLanguage);

            foreach (string key in requiredKeys)
            {
                string value = LocalizationService.T(key);
                Assert.False(string.IsNullOrWhiteSpace(value));
                Assert.NotEqual(key, value);
            }

            HashSet<string> labels = new HashSet<string>(StringComparer.Ordinal);
            foreach (HotkeyAction action in Enum.GetValues<HotkeyAction>())
            {
                string label = AppSettings.GetHotkeyLabel(action);
                Assert.False(string.IsNullOrWhiteSpace(label));
                Assert.NotEqual(action.ToString(), label);
                Assert.True(labels.Add(label), $"Duplicate hotkey label for {action} in '{lang}'");
            }
        }
    }

    [Fact]
    public void AppSettings_Language_NormalizesAndRoundTripsWithForcePortableMode()
    {
        var defaults = new AppSettings { Language = "invalid-lang" };
        defaults.EnsureDefaults();
        Assert.Equal("auto", defaults.Language);

        var trSettings = new AppSettings { Language = "TR-tr" };
        trSettings.EnsureDefaults();
        Assert.Equal("tr", trSettings.Language);

        string baseDir = AppContext.BaseDirectory;
        string dataDir = Path.Combine(baseDir, "data");
        bool dataDirExisted = Directory.Exists(dataDir);
        string settingsPath = Path.Combine(dataDir, "settings.json");
        string? previousSettingsContent = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null;

        try
        {
            AppSettings.ForcePortableMode = true;
            Assert.True(AppSettings.IsPortableMode);
            Assert.Equal(dataDir, AppSettings.SettingsDirectory);

            var toSave = new AppSettings
            {
                Language = "tr",
                OutputDirectory = Path.Combine(Path.GetTempPath(), "QuickCapLangRoundTrip_" + Guid.NewGuid().ToString("N"))
            };
            toSave.Save();

            var loaded = AppSettings.Load();
            Assert.Equal("tr", loaded.Language);

            if (Directory.Exists(toSave.OutputDirectory))
            {
                Directory.Delete(toSave.OutputDirectory, recursive: true);
            }
        }
        finally
        {
            AppSettings.ForcePortableMode = false;
            if (previousSettingsContent != null)
            {
                File.WriteAllText(settingsPath, previousSettingsContent);
            }
            else if (!dataDirExisted && Directory.Exists(dataDir))
            {
                Directory.Delete(dataDir, recursive: true);
            }
            else if (File.Exists(settingsPath))
            {
                File.Delete(settingsPath);
            }
        }
    }

    [Fact]
    public void CliArguments_Parse_HandlesAllFlagsAndLanguageFormats()
    {
        CliOptions empty = CliArguments.Parse(Array.Empty<string>());
        Assert.False(empty.ShowHelp);
        Assert.False(empty.ShowVersion);
        Assert.False(empty.ShowDiagnostics);
        Assert.False(empty.ForcePortable);
        Assert.Null(empty.LanguageOverride);

        CliOptions helpShort = CliArguments.Parse(new[] { "-h" });
        Assert.True(helpShort.ShowHelp);

        CliOptions helpLong = CliArguments.Parse(new[] { "--help" });
        Assert.True(helpLong.ShowHelp);

        CliOptions versionShort = CliArguments.Parse(new[] { "-v" });
        Assert.True(versionShort.ShowVersion);

        CliOptions versionLong = CliArguments.Parse(new[] { "--version" });
        Assert.True(versionLong.ShowVersion);

        CliOptions combined = CliArguments.Parse(new[] { "--portable", "--lang", "tr", "--diagnostics" });
        Assert.True(combined.ForcePortable);
        Assert.True(combined.ShowDiagnostics);
        Assert.Equal("tr", combined.LanguageOverride);

        CliOptions equalsLang = CliArguments.Parse(new[] { "--lang=EN-us" });
        Assert.Equal("en", equalsLang.LanguageOverride);

        CliOptions autoLang = CliArguments.Parse(new[] { "--lang=auto" });
        Assert.Equal("auto", autoLang.LanguageOverride);

        Assert.StartsWith("QuickCap ", CliArguments.FormatVersion(), StringComparison.Ordinal);
        string helpText = CliArguments.FormatHelp();
        Assert.Contains("--help", helpText, StringComparison.Ordinal);
        Assert.Contains("--version", helpText, StringComparison.Ordinal);
        Assert.Contains("--diagnostics", helpText, StringComparison.Ordinal);
        Assert.Contains("--portable", helpText, StringComparison.Ordinal);
        Assert.Contains("--lang", helpText, StringComparison.Ordinal);
    }

    [Fact]
    public void CliArguments_BuildDiagnosticsReport_ProducesValidJsonMatchingEncoderSchema()
    {
        var settings = new AppSettings { Language = "tr" };
        settings.EnsureDefaults();

        var encoders = new List<EncoderInfo>
        {
            new EncoderInfo("h264_nvenc", "NVIDIA NVENC H.264 (GPU)", "nvenc", VideoCodecFamily.H264, IsHardware: true),
            new EncoderInfo("libx264", "x264 H.264 (CPU)", "cpu", VideoCodecFamily.H264, IsHardware: false)
        };

        string json = CliArguments.BuildDiagnosticsReport(settings, encoders);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        Assert.Equal(JsonValueKind.Object, root.ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("version").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("osDescription").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("runtimeDescription").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("processArchitecture").GetString()));
        Assert.Equal(JsonValueKind.False, root.GetProperty("portableMode").ValueKind);
        Assert.Equal("tr", root.GetProperty("configuredLanguage").GetString());
        Assert.Equal("tr", root.GetProperty("effectiveLanguage").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("ffmpegPath").GetString()));
        Assert.True(root.GetProperty("ffmpegAvailable").ValueKind is JsonValueKind.True or JsonValueKind.False);
        Assert.True(root.GetProperty("workingSetMb").GetDouble() >= 0.0);

        JsonElement detected = root.GetProperty("detectedEncoders");
        Assert.Equal(JsonValueKind.Array, detected.ValueKind);
        Assert.Equal(2, detected.GetArrayLength());

        JsonElement first = detected[0];
        Assert.Equal("h264_nvenc", first.GetProperty("codecName").GetString());
        Assert.Equal("NVIDIA NVENC H.264 (GPU)", first.GetProperty("displayName").GetString());
        Assert.Equal("nvenc", first.GetProperty("vendorKey").GetString());
        Assert.Equal("H264", first.GetProperty("family").GetString());
        Assert.True(first.GetProperty("isHardware").GetBoolean());

        JsonElement second = detected[1];
        Assert.Equal("libx264", second.GetProperty("codecName").GetString());
        Assert.False(second.GetProperty("isHardware").GetBoolean());
    }
}
