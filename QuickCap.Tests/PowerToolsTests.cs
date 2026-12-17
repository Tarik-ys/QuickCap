using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using QuickCap.Models;
using QuickCap.Services;
using Xunit;

namespace QuickCap.Tests;

[Collection("Sequential")]
public sealed class PowerToolsTests : IDisposable
{
    private readonly string _tempDir;

    public PowerToolsTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "QuickCapPowerTools_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        AppSettings.ForcePortableMode = false;
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public HttpRequestMessage? LastRequest { get; private set; }

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(_handler(request));
        }
    }

    [Fact]
    public void FilenameTemplateService_SupportedTokens_And_FormatFileName_ExpandAllTokensCleanly()
    {
        Assert.Equal("QuickCap_{date}_{time}_{mode}", FilenameTemplateService.DefaultTemplate);
        Assert.Equal(
            new[] { "{date}", "{time}", "{datetime}", "{mode}", "{app}", "{fps}", "{encoder}" },
            FilenameTemplateService.SupportedTokens);

        DateTime timestamp = new DateTime(2026, 12, 17, 19, 42, 10, DateTimeKind.Local);

        string defaultFormatted = FilenameTemplateService.FormatFileName(null, timestamp, "replay");
        Assert.Equal("QuickCap_2026-12-17_19-42-10_replay", defaultFormatted);

        string fullFormatted = FilenameTemplateService.FormatFileName(
            "{date}_{time}_{datetime}_{mode}_{app}_{fps}_{encoder}",
            timestamp,
            "region",
            "Valorant",
            120,
            "h264_nvenc");
        Assert.Equal(
            "2026-12-17_19-42-10_2026-12-17_19-42-10_region_Valorant_120_h264_nvenc",
            fullFormatted);

        // Active app literal braces must not be double-expanded into another token.
        string noDoubleExpand = FilenameTemplateService.FormatFileName(
            "Clip_{app}_{mode}",
            timestamp,
            "screen",
            "{date}");
        Assert.Equal("Clip_{date}_screen", noDoubleExpand);
    }

    [Theory]
    [InlineData(null, "clip")]
    [InlineData("", "clip")]
    [InlineData("   ", "clip")]
    [InlineData(".", "clip")]
    [InlineData("..", "clip")]
    [InlineData("...", "clip")]
    [InlineData("../../etc/passwd", "etcpasswd")]
    [InlineData("..\\..\\Windows\\System32", "WindowsSystem32")]
    [InlineData("my:app*name?<>|\"", "myappname")]
    [InlineData(" . . game . . ", "game")]
    [InlineData("CON", "_CON")]
    [InlineData("con", "_con")]
    [InlineData("PRN", "_PRN")]
    [InlineData("AUX", "_AUX")]
    [InlineData("NUL", "_NUL")]
    [InlineData("NUL.txt", "_NUL.txt")]
    [InlineData("COM1", "_COM1")]
    [InlineData("COM9.mp4", "_COM9.mp4")]
    [InlineData("LPT1", "_LPT1")]
    [InlineData("LPT9", "_LPT9")]
    public void FilenameTemplateService_SanitizeSegment_NeutralizesTraversalInvalidCharsAndReservedNames(
        string? raw,
        string expected)
    {
        string sanitized = FilenameTemplateService.SanitizeSegment(raw);
        Assert.Equal(expected, sanitized);
        Assert.DoesNotContain("/", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("\\", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("..", sanitized, StringComparison.Ordinal);
    }

    [Fact]
    public void FilenameTemplateService_FormatFileName_GuardsTemplateLevelTraversalAndReservedOutput()
    {
        DateTime timestamp = new DateTime(2026, 12, 17, 19, 42, 10, DateTimeKind.Local);

        string traversalResult = FilenameTemplateService.FormatFileName(
            "../../{mode}/../{app}",
            timestamp,
            "replay",
            "../../evil");
        Assert.DoesNotContain("/", traversalResult, StringComparison.Ordinal);
        Assert.DoesNotContain("\\", traversalResult, StringComparison.Ordinal);
        Assert.DoesNotContain("..", traversalResult, StringComparison.Ordinal);
        Assert.Equal("replayevil", traversalResult);

        string reservedApp = FilenameTemplateService.FormatFileName("{app}", timestamp, "screen", "CON");
        Assert.Equal("_CON", reservedApp);

        string reservedLiteral = FilenameTemplateService.FormatFileName("NUL", timestamp, "screen");
        Assert.Equal("_NUL", reservedLiteral);
    }

    [Fact]
    public void FilenameTemplateService_BuildUniquePath_AppendsNumericSuffixOnCollision()
    {
        DateTime timestamp = new DateTime(2026, 12, 17, 19, 42, 10, DateTimeKind.Local);

        string first = FilenameTemplateService.BuildUniquePath(
            _tempDir,
            FilenameTemplateService.DefaultTemplate,
            "mp4",
            timestamp,
            "replay");
        Assert.Equal(Path.Combine(_tempDir, "QuickCap_2026-12-17_19-42-10_replay.mp4"), first);

        File.WriteAllBytes(first, Array.Empty<byte>());

        string second = FilenameTemplateService.BuildUniquePath(
            _tempDir,
            FilenameTemplateService.DefaultTemplate,
            ".mp4",
            timestamp,
            "replay");
        Assert.Equal(Path.Combine(_tempDir, "QuickCap_2026-12-17_19-42-10_replay_2.mp4"), second);

        File.WriteAllBytes(second, Array.Empty<byte>());

        string third = FilenameTemplateService.BuildUniquePath(
            _tempDir,
            FilenameTemplateService.DefaultTemplate,
            ".mp4",
            timestamp,
            "replay");
        Assert.Equal(Path.Combine(_tempDir, "QuickCap_2026-12-17_19-42-10_replay_3.mp4"), third);
    }

    [Fact]
    public void StorageMaintenanceService_ComputeStats_HandlesMissingAndRecursiveMediaDirectories()
    {
        string missingDir = Path.Combine(_tempDir, "does-not-exist");
        StorageStats emptyStats = StorageMaintenanceService.ComputeStats(missingDir);
        Assert.Equal(0, emptyStats.TotalFiles);
        Assert.Equal(0, emptyStats.VideoCount);
        Assert.Equal(0, emptyStats.GifCount);
        Assert.Equal(0, emptyStats.ImageCount);
        Assert.Equal(0L, emptyStats.TotalBytes);
        Assert.Equal(0.0, emptyStats.TotalMegabytes);
        Assert.Null(emptyStats.OldestFileUtc);
        Assert.Null(emptyStats.NewestFileUtc);

        string subDir = Path.Combine(_tempDir, "Valorant");
        Directory.CreateDirectory(subDir);

        DateTime t1 = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);
        DateTime t2 = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);
        DateTime t3 = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);
        DateTime t4 = new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

        string mp4 = Path.Combine(_tempDir, "clip1.mp4");
        string mkv = Path.Combine(subDir, "clip2.mkv");
        string webm = Path.Combine(subDir, "clip3.webm");
        string gif = Path.Combine(_tempDir, "anim.gif");
        string png = Path.Combine(subDir, "shot.png");
        string ignoredTxt = Path.Combine(_tempDir, "notes.txt");

        File.WriteAllBytes(mp4, new byte[1024]);
        File.WriteAllBytes(mkv, new byte[2048]);
        File.WriteAllBytes(webm, new byte[512]);
        File.WriteAllBytes(gif, new byte[256]);
        File.WriteAllBytes(png, new byte[128]);
        File.WriteAllBytes(ignoredTxt, new byte[9999]);

        File.SetLastWriteTimeUtc(mp4, t1);
        File.SetLastWriteTimeUtc(mkv, t2);
        File.SetLastWriteTimeUtc(webm, t3);
        File.SetLastWriteTimeUtc(gif, t3);
        File.SetLastWriteTimeUtc(png, t4);

        StorageStats stats = StorageMaintenanceService.ComputeStats(_tempDir);
        Assert.Equal(5, stats.TotalFiles);
        Assert.Equal(3, stats.VideoCount);
        Assert.Equal(1, stats.GifCount);
        Assert.Equal(1, stats.ImageCount);
        Assert.Equal(1024L + 2048L + 512L + 256L + 128L, stats.TotalBytes);
        Assert.Equal(stats.TotalBytes / (1024.0 * 1024.0), stats.TotalMegabytes, precision: 6);
        Assert.Equal(t1, stats.OldestFileUtc);
        Assert.Equal(t4, stats.NewestFileUtc);
    }

    [Fact]
    public void StorageMaintenanceService_PruneOldRecordings_RespectsDisabledQuotaAndExclusions()
    {
        const int chunkBytes = 400 * 1024; // 400 KiB each; 4 files = 1600 KiB (~1.56 MiB)
        string f1 = Path.Combine(_tempDir, "oldest_excluded.mp4");
        string f2 = Path.Combine(_tempDir, "second_oldest.mp4");
        string f3 = Path.Combine(_tempDir, "third_oldest.gif");
        string f4 = Path.Combine(_tempDir, "newest.png");
        string keepTxt = Path.Combine(_tempDir, "readme.txt");

        DateTime baseUtc = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        File.WriteAllBytes(f1, new byte[chunkBytes]);
        File.WriteAllBytes(f2, new byte[chunkBytes]);
        File.WriteAllBytes(f3, new byte[chunkBytes]);
        File.WriteAllBytes(f4, new byte[chunkBytes]);
        File.WriteAllBytes(keepTxt, new byte[chunkBytes]);

        File.SetLastWriteTimeUtc(f1, baseUtc.AddMinutes(1));
        File.SetLastWriteTimeUtc(f2, baseUtc.AddMinutes(2));
        File.SetLastWriteTimeUtc(f3, baseUtc.AddMinutes(3));
        File.SetLastWriteTimeUtc(f4, baseUtc.AddMinutes(4));

        long initialBytes = 4L * chunkBytes;

        // Quota <= 0 disables pruning
        StorageCleanupResult zeroResult = StorageMaintenanceService.PruneOldRecordings(_tempDir, 0);
        Assert.Equal(0, zeroResult.DeletedFiles);
        Assert.Equal(0L, zeroResult.FreedBytes);
        Assert.Equal(initialBytes, zeroResult.RemainingBytes);

        StorageCleanupResult negativeResult = StorageMaintenanceService.PruneOldRecordings(_tempDir, -50);
        Assert.Equal(0, negativeResult.DeletedFiles);

        // Under quota -> no deletions
        StorageCleanupResult underQuota = StorageMaintenanceService.PruneOldRecordings(_tempDir, 2);
        Assert.Equal(0, underQuota.DeletedFiles);
        Assert.Equal(initialBytes, underQuota.RemainingBytes);

        // Quota 1 MB (1024 KiB): must delete oldest non-excluded files until <= 1024 KiB.
        // f1 is excluded, so f2 and f3 (oldest remaining) are deleted -> 800 KiB remains.
        StorageCleanupResult pruned = StorageMaintenanceService.PruneOldRecordings(
            _tempDir,
            maxStorageMb: 1,
            excludePaths: new[] { f1 });

        Assert.Equal(2, pruned.DeletedFiles);
        Assert.Equal(2L * chunkBytes, pruned.FreedBytes);
        Assert.Equal(2L * chunkBytes, pruned.RemainingBytes);
        Assert.Equal((2L * chunkBytes) / (1024.0 * 1024.0), pruned.FreedMegabytes, precision: 6);

        Assert.True(File.Exists(f1));
        Assert.False(File.Exists(f2));
        Assert.False(File.Exists(f3));
        Assert.True(File.Exists(f4));
        Assert.True(File.Exists(keepTxt));
    }

    [Theory]
    [InlineData("2.2.0", true, 2, 2, 0)]
    [InlineData("v2.2.0", true, 2, 2, 0)]
    [InlineData("V2.3.1-beta.1", true, 2, 3, 1)]
    [InlineData("2.2.0+build42", true, 2, 2, 0)]
    [InlineData("2.2", true, 2, 2, -1)]
    [InlineData(null, false, 0, 0, 0)]
    [InlineData("", false, 0, 0, 0)]
    [InlineData("invalid", false, 0, 0, 0)]
    [InlineData("2", false, 0, 0, 0)]
    public void UpdateCheckService_TryParseVersion_HandlesPrefixesAndPrereleases(
        string? raw,
        bool expectedSuccess,
        int major,
        int minor,
        int build)
    {
        bool ok = UpdateCheckService.TryParseVersion(raw, out Version? version);
        Assert.Equal(expectedSuccess, ok);
        if (expectedSuccess)
        {
            Assert.NotNull(version);
            Assert.Equal(major, version!.Major);
            Assert.Equal(minor, version.Minor);
            Assert.Equal(build, version.Build);
        }
        else
        {
            Assert.Null(version);
        }
    }

    [Theory]
    [InlineData("2.2.0", "v2.3.0", true)]
    [InlineData("2.2.0", "v2.2.1", true)]
    [InlineData("2.2.0-rc1", "v2.2.0", true)]
    [InlineData("2.2.0", "v2.3.0-beta.1", true)]
    [InlineData("2.2.0", "v2.2.0", false)]
    [InlineData("2.2.0.0", "v2.2.0", false)]
    [InlineData("2.2.0", "2.2.0.0", false)]
    [InlineData("2.2.0", "v2.1.9", false)]
    [InlineData("2.2.0", "v2.2.0-rc1", false)]
    [InlineData("invalid", "v2.3.0", false)]
    [InlineData("2.2.0", "invalid", false)]
    public void UpdateCheckService_IsNewerVersion_ComparesNormalizedVersions(
        string current,
        string candidate,
        bool expectedNewer)
    {
        Assert.Equal(expectedNewer, UpdateCheckService.IsNewerVersion(current, candidate));
    }

    [Fact]
    public void UpdateCheckService_ParseReleaseJson_HandlesNewerUpToDateMalformedAndUnsafeUrls()
    {
        const string newerJson = """
            {
              "tag_name": "v2.3.0",
              "name": "QuickCap v2.3.0",
              "html_url": "https://github.com/Tarik-ys/QuickCap/releases/tag/v2.3.0"
            }
            """;

        UpdateCheckResult newer = UpdateCheckService.ParseReleaseJson(newerJson, "2.2.0");
        Assert.True(newer.Success);
        Assert.True(newer.UpdateAvailable);
        Assert.Equal("2.2.0", newer.CurrentVersion);
        Assert.Equal("2.3.0", newer.LatestVersion);
        Assert.Equal("QuickCap v2.3.0", newer.ReleaseName);
        Assert.Equal("https://github.com/Tarik-ys/QuickCap/releases/tag/v2.3.0", newer.ReleaseUrl);
        Assert.Null(newer.ErrorMessage);

        UpdateCheckResult upToDate = UpdateCheckService.ParseReleaseJson(newerJson, "2.3.0");
        Assert.True(upToDate.Success);
        Assert.False(upToDate.UpdateAvailable);

        const string unsafeUrlJson = """
            {
              "tag_name": "v2.4.0",
              "html_url": "http://insecure.example.com/release"
            }
            """;
        UpdateCheckResult sanitizedUrl = UpdateCheckService.ParseReleaseJson(unsafeUrlJson, "2.2.0");
        Assert.True(sanitizedUrl.Success);
        Assert.True(sanitizedUrl.UpdateAvailable);
        Assert.Equal(UpdateCheckService.ReleasesPageUrl, sanitizedUrl.ReleaseUrl);

        UpdateCheckResult malformed = UpdateCheckService.ParseReleaseJson("{not valid json", "2.2.0");
        Assert.False(malformed.Success);
        Assert.False(malformed.UpdateAvailable);
        Assert.False(string.IsNullOrWhiteSpace(malformed.ErrorMessage));

        UpdateCheckResult missingTag = UpdateCheckService.ParseReleaseJson("{\"name\":\"empty\"}", "2.2.0");
        Assert.False(missingTag.Success);
        Assert.False(missingTag.UpdateAvailable);
    }

    [Fact]
    public async Task UpdateCheckService_CheckLatestReleaseAsync_SendsMinimalZeroTelemetryHeaders()
    {
        const string payload = """
            {
              "tag_name": "v2.3.0",
              "name": "QuickCap v2.3.0",
              "html_url": "https://github.com/Tarik-ys/QuickCap/releases/tag/v2.3.0"
            }
            """;

        using StubHttpMessageHandler handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            });
        using HttpClient client = new HttpClient(handler);

        UpdateCheckResult result = await UpdateCheckService.CheckLatestReleaseAsync("2.2.0", client);
        Assert.True(result.Success);
        Assert.True(result.UpdateAvailable);
        Assert.Equal("2.3.0", result.LatestVersion);

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Get, handler.LastRequest!.Method);
        Assert.Equal(UpdateCheckService.LatestReleaseApiUrl, handler.LastRequest.RequestUri?.ToString());
        Assert.Equal("QuickCap/2.2.0", handler.LastRequest.Headers.UserAgent.ToString());
        Assert.Contains(
            handler.LastRequest.Headers.Accept,
            h => string.Equals(h.MediaType, "application/vnd.github+json", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, handler.LastRequest.Headers.Count());

        using StubHttpMessageHandler errorHandler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using HttpClient errorClient = new HttpClient(errorHandler);

        UpdateCheckResult failed = await UpdateCheckService.CheckLatestReleaseAsync("2.2.0", errorClient);
        Assert.False(failed.Success);
        Assert.False(failed.UpdateAvailable);
        Assert.Contains("503", failed.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void MediaToolsService_BuildExtractAudioArgs_SelectsCodecClampsBitrateAndUsesInvariantFormat()
    {
        CultureInfo prevCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

            string mp3Args = MediaToolsService.BuildExtractAudioArgs("in.mp4", "out.mp3", 192);
            Assert.Contains("-vn", mp3Args, StringComparison.Ordinal);
            Assert.Contains("-c:a libmp3lame", mp3Args, StringComparison.Ordinal);
            Assert.Contains("-b:a 192k", mp3Args, StringComparison.Ordinal);

            string m4aArgs = MediaToolsService.BuildExtractAudioArgs("in.mp4", "out.m4a", 999);
            Assert.Contains("-vn", m4aArgs, StringComparison.Ordinal);
            Assert.Contains("-c:a aac", m4aArgs, StringComparison.Ordinal);
            Assert.Contains("-b:a 320k", m4aArgs, StringComparison.Ordinal);

            string lowArgs = MediaToolsService.BuildExtractAudioArgs("in.mp4", "out.aac", 16);
            Assert.Contains("-c:a aac", lowArgs, StringComparison.Ordinal);
            Assert.Contains("-b:a 64k", lowArgs, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = prevCulture;
        }
    }

    [Fact]
    public void CompressionPreset_Discord10MB_BuildsTargetBitrateBetween8And25MB()
    {
        Assert.True(Enum.IsDefined(CompressionPreset.Discord10MB));

        MediaInfo media = new MediaInfo("clip.mp4", DurationSeconds: 60.0, Width: 1920, Height: 1080, VideoCodec: "h264", HasAudio: true, FileSizeBytes: 50_000_000);

        CultureInfo prevCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

            string args8 = MediaToolsService.BuildCompressArgs("in.mp4", "out8.mp4", CompressionPreset.Discord8MB, "libx264", media);
            string args10 = MediaToolsService.BuildCompressArgs("in.mp4", "out10.mp4", CompressionPreset.Discord10MB, "libx264", media);
            string args25 = MediaToolsService.BuildCompressArgs("in.mp4", "out25.mp4", CompressionPreset.Discord25MB, "libx264", media);

            // For 60s with 96k audio:
            // Discord8MB  -> floor(7.5 * 8192 / 60 - 96)  = 928k
            // Discord10MB -> floor(9.5 * 8192 / 60 - 96)  = 1201k
            // Discord25MB -> floor(23.8 * 8192 / 60 - 96) = 3153k
            Assert.Contains("-b:v 928k", args8, StringComparison.Ordinal);
            Assert.Contains("-b:v 1201k", args10, StringComparison.Ordinal);
            Assert.Contains("-b:v 3153k", args25, StringComparison.Ordinal);
            Assert.Contains("-c:a aac -b:a 96k", args10, StringComparison.Ordinal);

            MediaInfo silent = media with { HasAudio = false };
            string silentArgs = MediaToolsService.BuildCompressArgs("in.mp4", "out10_silent.mp4", CompressionPreset.Discord10MB, "libx264", silent);
            Assert.Contains("-an", silentArgs, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = prevCulture;
        }
    }

    [Fact]
    public void AppSettings_PowerToolFields_ClampAndRoundTrip()
    {
        AppSettings blank = new AppSettings
        {
            FilenameTemplate = "   ",
            MaxStorageMb = -25
        };
        blank.EnsureDefaults();
        Assert.Equal(FilenameTemplateService.DefaultTemplate, blank.FilenameTemplate);
        Assert.Equal(0, blank.MaxStorageMb);
        Assert.False(blank.AutoCleanupOldRecordings);

        AppSettings tooSmall = new AppSettings { MaxStorageMb = 10 };
        tooSmall.EnsureDefaults();
        Assert.Equal(100, tooSmall.MaxStorageMb);

        AppSettings tooLarge = new AppSettings { MaxStorageMb = 5_000_000 };
        tooLarge.EnsureDefaults();
        Assert.Equal(1_048_576, tooLarge.MaxStorageMb);

        AppSettings valid = new AppSettings
        {
            FilenameTemplate = "Clip_{date}_{app}",
            MaxStorageMb = 4096,
            AutoCleanupOldRecordings = true
        };
        valid.EnsureDefaults();
        AppSettings cloned = valid.Clone();
        Assert.Equal("Clip_{date}_{app}", cloned.FilenameTemplate);
        Assert.Equal(4096, cloned.MaxStorageMb);
        Assert.True(cloned.AutoCleanupOldRecordings);
    }
}
