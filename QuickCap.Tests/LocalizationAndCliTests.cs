using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using QuickCap.Models;
using QuickCap.Services;
using Xunit;

namespace QuickCap.Tests;

[Collection("Sequential")]
public sealed class LocalizationAndCliTests : IDisposable
{
    private static readonly Regex FormatPlaceholderRegex = new Regex(
        @"\{(\d+)(?:,[^:}]+)?(?::[^}]+)?\}",
        RegexOptions.Compiled);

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
    [InlineData("de", "de")]
    [InlineData("DE", "de")]
    [InlineData("de-DE", "de")]
    [InlineData("de_AT", "de")]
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

        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        Assert.Equal("de", LocalizationService.CurrentLanguage);
        Assert.Equal("Nicht zugewiesen", LocalizationService.T("hotkey.unassigned"));

        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        Assert.Equal("en", LocalizationService.CurrentLanguage);
        Assert.Equal("Unassigned", LocalizationService.T("hotkey.unassigned"));

        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
        Assert.Equal("en", LocalizationService.CurrentLanguage);
        Assert.Equal("Unassigned", LocalizationService.T("hotkey.unassigned"));
    }

    [Fact]
    public void SupportedLanguages_And_Translations_WorkForAllCoreKeys()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        Assert.Contains("auto", LocalizationService.SupportedLanguages);
        Assert.Contains("en", LocalizationService.SupportedLanguages);
        Assert.Contains("tr", LocalizationService.SupportedLanguages);
        Assert.Contains(LocalizationService.GermanLanguage, LocalizationService.SupportedLanguages);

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
            "tray.check_updates",
            "tray.exit",
            "settings.general.language",
            "settings.language.auto",
            "settings.language.en",
            "settings.language.tr",
            "settings.language.de"
        };

        foreach (string lang in new[] { "en", "tr", "de" })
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
    public void AllLanguages_HaveIdenticalKeysNonEmptyValuesAndMatchingPlaceholders()
    {
        IReadOnlyDictionary<string, string> en = LocalizationService.GetDictionaryForLanguage(LocalizationService.EnglishLanguage);
        IReadOnlyDictionary<string, string> tr = LocalizationService.GetDictionaryForLanguage(LocalizationService.TurkishLanguage);
        IReadOnlyDictionary<string, string> de = LocalizationService.GetDictionaryForLanguage(LocalizationService.GermanLanguage);

        Assert.NotEmpty(en);

        List<string> missingInTr = en.Keys.Except(tr.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
        List<string> extraInTr = tr.Keys.Except(en.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
        Assert.True(missingInTr.Count == 0, "Keys missing in TurkishStrings: " + string.Join(", ", missingInTr));
        Assert.True(extraInTr.Count == 0, "Extra keys in TurkishStrings: " + string.Join(", ", extraInTr));

        List<string> missingInDe = en.Keys.Except(de.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
        List<string> extraInDe = de.Keys.Except(en.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
        Assert.True(missingInDe.Count == 0, "Keys missing in GermanStrings: " + string.Join(", ", missingInDe));
        Assert.True(extraInDe.Count == 0, "Extra keys in GermanStrings: " + string.Join(", ", extraInDe));

        object[] dummyArgs = { 10, 2.5, "alpha", "beta", "gamma", "delta" };

        foreach (string key in en.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            string enVal = en[key];
            string trVal = tr[key];
            string deVal = de[key];

            Assert.False(string.IsNullOrWhiteSpace(enVal), $"Empty English value for '{key}'");
            Assert.False(string.IsNullOrWhiteSpace(trVal), $"Empty Turkish value for '{key}'");
            Assert.False(string.IsNullOrWhiteSpace(deVal), $"Empty German value for '{key}'");

            string[] enPlaceholders = ExtractSortedPlaceholders(enVal);
            string[] trPlaceholders = ExtractSortedPlaceholders(trVal);
            string[] dePlaceholders = ExtractSortedPlaceholders(deVal);

            Assert.True(
                enPlaceholders.SequenceEqual(trPlaceholders),
                $"Placeholder mismatch for key '{key}' between en [{string.Join(", ", enPlaceholders)}] and tr [{string.Join(", ", trPlaceholders)}]");
            Assert.True(
                enPlaceholders.SequenceEqual(dePlaceholders),
                $"Placeholder mismatch for key '{key}' between en [{string.Join(", ", enPlaceholders)}] and de [{string.Join(", ", dePlaceholders)}]");

            if (enPlaceholders.Length > 0)
            {
                _ = string.Format(CultureInfo.InvariantCulture, enVal, dummyArgs);
                _ = string.Format(CultureInfo.InvariantCulture, trVal, dummyArgs);
                _ = string.Format(CultureInfo.InvariantCulture, deVal, dummyArgs);
            }
        }
    }

    private static string[] ExtractSortedPlaceholders(string template)
    {
        return FormatPlaceholderRegex.Matches(template)
            .Select(m => m.Value)
            .OrderBy(v => v, StringComparer.Ordinal)
            .ToArray();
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

        var deSettings = new AppSettings { Language = "DE-at" };
        deSettings.EnsureDefaults();
        Assert.Equal("de", deSettings.Language);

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
                Language = "de",
                OutputDirectory = Path.Combine(Path.GetTempPath(), "QuickCapLangRoundTrip_" + Guid.NewGuid().ToString("N"))
            };
            toSave.Save();

            var loaded = AppSettings.Load();
            Assert.Equal("de", loaded.Language);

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

        CliOptions germanFlag = CliArguments.Parse(new[] { "--lang", "de" });
        Assert.Equal("de", germanFlag.LanguageOverride);

        CliOptions germanEquals = CliArguments.Parse(new[] { "--lang=DE-de" });
        Assert.Equal("de", germanEquals.LanguageOverride);

        CliOptions equalsLang = CliArguments.Parse(new[] { "--lang=EN-us" });
        Assert.Equal("en", equalsLang.LanguageOverride);

        CliOptions autoLang = CliArguments.Parse(new[] { "--lang=auto" });
        Assert.Equal("auto", autoLang.LanguageOverride);

        Assert.StartsWith("QuickCap 2.4", CliArguments.FormatVersion(), StringComparison.Ordinal);
        string helpText = CliArguments.FormatHelp();
        Assert.Contains("--help", helpText, StringComparison.Ordinal);
        Assert.Contains("--version", helpText, StringComparison.Ordinal);
        Assert.Contains("--diagnostics", helpText, StringComparison.Ordinal);
        Assert.Contains("--portable", helpText, StringComparison.Ordinal);
        Assert.Contains("--lang <en|tr|de|auto>", helpText, StringComparison.Ordinal);
    }

    [Fact]
    public void CliArguments_BuildDiagnosticsReport_ProducesValidJsonMatchingEncoderSchema()
    {
        var settings = new AppSettings
        {
            Language = "de",
            FilenameTemplate = "Clip_{date}_{app}",
            MaxStorageMb = 2048,
            AutoCleanupOldRecordings = true
        };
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
        Assert.StartsWith("2.4", root.GetProperty("version").GetString(), StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("osDescription").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("runtimeDescription").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("processArchitecture").GetString()));
        Assert.Equal(JsonValueKind.False, root.GetProperty("portableMode").ValueKind);
        Assert.Equal("Clip_{date}_{app}", root.GetProperty("filenameTemplate").GetString());
        Assert.Equal(2048, root.GetProperty("maxStorageMb").GetInt32());
        Assert.True(root.GetProperty("autoCleanupOldRecordings").GetBoolean());
        Assert.Equal("de", root.GetProperty("configuredLanguage").GetString());
        Assert.Equal("de", root.GetProperty("effectiveLanguage").GetString());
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
