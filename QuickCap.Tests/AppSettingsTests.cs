using System.IO;
using System.Text.Json;
using QuickCap.Models;
using Xunit;

namespace QuickCap.Tests;

[Collection("Sequential")]
public sealed class AppSettingsTests : IDisposable
{
    private readonly string _tempDir;

    public AppSettingsTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "QuickCapTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    [Fact]
    public void EnsureDefaults_ClampsOutOfRangeValuesAndPopulatesHotkeys()
    {
        var settings = new AppSettings
        {
            OutputDirectory = "   ",
            PreferredEncoder = "",
            FrameRate = 999,
            GifFrameRate = 1,
            GifMaxWidth = 50,
            AudioBitrateKbps = 999,
            SystemAudioGainPercent = -10,
            MicrophoneGainPercent = 500,
            MicNoiseGateThresholdDb = 0,
            InstantReplayDurationSeconds = 5,
            Hotkeys = new Dictionary<HotkeyAction, HotkeyBinding>()
        };

        settings.EnsureDefaults();

        Assert.False(string.IsNullOrWhiteSpace(settings.OutputDirectory));
        Assert.Equal("auto", settings.PreferredEncoder);
        Assert.Equal(240, settings.FrameRate);
        Assert.Equal(5, settings.GifFrameRate);
        Assert.Equal(240, settings.GifMaxWidth);
        Assert.Equal(320, settings.AudioBitrateKbps);
        Assert.Equal(0, settings.SystemAudioGainPercent);
        Assert.Equal(200, settings.MicrophoneGainPercent);
        Assert.Equal(-15, settings.MicNoiseGateThresholdDb);
        Assert.Equal(10, settings.InstantReplayDurationSeconds);
        Assert.Equal(10, settings.Hotkeys.Count);
    }

    [Fact]
    public void SaveAndLoad_AtomicSaveRoundTripAndCorruptBackupRecovery()
    {
        string baseDir = AppContext.BaseDirectory;
        string flagPath = Path.Combine(baseDir, "portable.flag");
        string dataDir = Path.Combine(baseDir, "data");
        bool flagExisted = File.Exists(flagPath);
        bool dataExisted = Directory.Exists(dataDir);

        try
        {
            File.WriteAllText(flagPath, "test");
            Directory.CreateDirectory(dataDir);

            Assert.True(AppSettings.IsPortableMode);
            Assert.Equal(Path.Combine(dataDir, "settings.json"), AppSettings.SettingsFilePath);

            var original = new AppSettings
            {
                OutputDirectory = _tempDir,
                PreferredEncoder = "h264_amf",
                VideoCodec = VideoCodecFamily.Hevc,
                Quality = QualityProfile.High,
                EncoderPreset = EncoderSpeedPreset.Fast,
                FrameRate = 144,
                OrganizeByActiveApp = true,
                InstantReplayDurationSeconds = 120
            };
            original.Save();

            Assert.True(File.Exists(AppSettings.SettingsFilePath));
            Assert.Empty(Directory.GetFiles(dataDir, "*.tmp.*"));

            var loaded = AppSettings.Load();
            Assert.Equal(original.OutputDirectory, loaded.OutputDirectory);
            Assert.Equal("h264_amf", loaded.PreferredEncoder);
            Assert.Equal(VideoCodecFamily.Hevc, loaded.VideoCodec);
            Assert.Equal(QualityProfile.High, loaded.Quality);
            Assert.Equal(EncoderSpeedPreset.Fast, loaded.EncoderPreset);
            Assert.Equal(144, loaded.FrameRate);
            Assert.True(loaded.OrganizeByActiveApp);
            Assert.Equal(120, loaded.InstantReplayDurationSeconds);

            // Corrupt JSON should back up to settings.json.corrupt.* and recover cleanly
            File.WriteAllText(AppSettings.SettingsFilePath, "{ invalid json !!!");
            var recovered = AppSettings.Load();
            Assert.NotNull(recovered);
            Assert.Equal(60, recovered.FrameRate);

            string[] backups = Directory.GetFiles(dataDir, "settings.json.corrupt.*");
            Assert.NotEmpty(backups);
            Assert.Equal("{ invalid json !!!", File.ReadAllText(backups[0]));
        }
        finally
        {
            if (!flagExisted && File.Exists(flagPath)) File.Delete(flagPath);
            if (!dataExisted && Directory.Exists(dataDir)) Directory.Delete(dataDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../evil")]
    [InlineData("a/b\\c")]
    [InlineData("CON")]
    [InlineData("NUL")]
    [InlineData("COM1")]
    [InlineData("LPT1")]
    [InlineData(".")]
    public void ResolveOutputSubfolder_SanitizesTraversalAndReservedNames(string unsafeAppName)
    {
        var settings = new AppSettings
        {
            OutputDirectory = _tempDir,
            OrganizeByActiveApp = true
        };

        string resolved = settings.ResolveOutputSubfolder(unsafeAppName);
        string fullRoot = Path.GetFullPath(_tempDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string fullResolved = Path.GetFullPath(resolved);

        Assert.StartsWith(fullRoot, fullResolved, StringComparison.OrdinalIgnoreCase);
        Assert.False(fullResolved.Contains("..", StringComparison.Ordinal));
        Assert.DoesNotContain(Path.DirectorySeparatorChar + "CON", fullResolved, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Path.DirectorySeparatorChar + "NUL", fullResolved, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SanitizeSubfolderName_PrefixesReservedNamesAndRejectsSeparators()
    {
        Assert.Null(AppSettings.SanitizeSubfolderName(".."));
        Assert.Null(AppSettings.SanitizeSubfolderName("."));
        Assert.Null(AppSettings.SanitizeSubfolderName("foo/bar"));
        Assert.Null(AppSettings.SanitizeSubfolderName("foo\\bar"));
        Assert.Equal("_CON", AppSettings.SanitizeSubfolderName("CON"));
        Assert.Equal("_NUL", AppSettings.SanitizeSubfolderName("NUL"));
        Assert.Equal("_COM1.txt", AppSettings.SanitizeSubfolderName("COM1.txt"));
        Assert.Equal("notepad", AppSettings.SanitizeSubfolderName("notepad"));
    }
}
