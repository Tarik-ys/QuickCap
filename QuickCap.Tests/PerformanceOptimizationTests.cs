using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using QuickCap.Models;
using QuickCap.Services;
using QuickCap.UI;
using Xunit;
using Xunit.Abstractions;

namespace QuickCap.Tests;

public sealed class PerformanceOptimizationTests
{
    private readonly ITestOutputHelper _output;

    public PerformanceOptimizationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void LocalizationDictionaries_UseFrozenDictionary_AndHitHighThroughput()
    {
        var en = LocalizationService.GetDictionaryForLanguage("en");
        var tr = LocalizationService.GetDictionaryForLanguage("tr");
        var de = LocalizationService.GetDictionaryForLanguage("de");

        Assert.IsAssignableFrom<FrozenDictionary<string, string>>(en);
        Assert.IsAssignableFrom<FrozenDictionary<string, string>>(tr);
        Assert.IsAssignableFrom<FrozenDictionary<string, string>>(de);
        Assert.Equal(en.Count, tr.Count);
        Assert.Equal(en.Count, de.Count);

        string[] keys =
        [
            "tray.full_screen",
            "tray.region",
            "tray.replay_save",
            "settings.window_title",
            "settings.save",
            "hotkey.full_screen",
            "notify.recording_started",
            "notify.recording_completed",
            "encoder.auto",
            "update.title"
        ];

        string? prevLang = LocalizationService.ConfiguredLanguage;
        try
        {
            LocalizationService.SetLanguage("en");
            // Warmup
            _ = en.TryGetValue(keys[0], out _);
            _ = tr.TryGetValue(keys[0], out _);
            _ = de.TryGetValue(keys[0], out _);

            const int iterations = 50_000;
            int hits = 0;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                string key = keys[i % keys.Length];
                var dict = (i % 3) switch
                {
                    0 => en,
                    1 => tr,
                    _ => de
                };
                if (dict.TryGetValue(key, out string? val) && !string.IsNullOrEmpty(val))
                {
                    hits++;
                }
            }
            sw.Stop();

            Assert.Equal(iterations, hits);
            _output.WriteLine($"FrozenDictionary lookup: {iterations:N0} ops in {sw.Elapsed.TotalMilliseconds:F3} ms ({iterations / Math.Max(0.001, sw.Elapsed.TotalMilliseconds):F0} ops/ms)");
            Assert.True(sw.Elapsed.TotalSeconds < 2.0, $"Expected fast FrozenDictionary lookups, took {sw.Elapsed.TotalMilliseconds:F2} ms");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang);
        }
    }

    [Fact]
    public void GeneratedRegex_MediaProbeAndFilenameTemplate_HitHighThroughput()
    {
        const string sampleProbeStderr = """
            Input #0, matroska,webm, from 'sample.mp4':
              Duration: 00:02:15.48, start: 0.000000, bitrate: 8420 kb/s
              Stream #0:0(eng): Video: h264 (High), yuv420p(tv, bt709), 1920x1080 [SAR 1:1 DAR 16:9], 60 fps, 60 tbr, 1k tbn
              Stream #0:1(eng): Audio: aac (LC), 48000 Hz, stereo, fltp, 192 kb/s
            """;

        var ts = new DateTime(2026, 12, 31, 14, 25, 36);

        // Warmup
        _ = MediaToolsService.ParseFfmpegProbeOutput(sampleProbeStderr, "sample.mp4", 1024, out _);
        _ = FilenameTemplateService.FormatFileName("QuickCap_{date}_{time}_{mode}_{app}_{fps}fps_{encoder}", ts, "full", "Code", 60, "h264_nvenc");

        const int iterations = 10_000;
        var swProbe = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            MediaInfo? info = MediaToolsService.ParseFfmpegProbeOutput(sampleProbeStderr, "sample.mp4", 1024, out double fps);
            Assert.NotNull(info);
            Assert.Equal(1920, info.Width);
            Assert.Equal(1080, info.Height);
            Assert.True(info.HasAudio);
            Assert.Equal(60.0, fps);
        }
        swProbe.Stop();

        var swTemplate = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            string name = FilenameTemplateService.FormatFileName(
                "QuickCap_{date}_{time}_{mode}_{app}_{fps}fps_{encoder}",
                ts,
                "full",
                "VisualStudio",
                60,
                "h264_nvenc");
            Assert.Contains("2026-12-31", name);
            Assert.Contains("60fps", name);
        }
        swTemplate.Stop();

        _output.WriteLine($"[GeneratedRegex] ParseFfmpegProbeOutput: {iterations:N0} ops in {swProbe.Elapsed.TotalMilliseconds:F3} ms ({iterations / Math.Max(0.001, swProbe.Elapsed.TotalMilliseconds):F1} ops/ms)");
        _output.WriteLine($"[GeneratedRegex+SearchValues] FormatFileName: {iterations:N0} ops in {swTemplate.Elapsed.TotalMilliseconds:F3} ms ({iterations / Math.Max(0.001, swTemplate.Elapsed.TotalMilliseconds):F1} ops/ms)");
        Assert.True(swProbe.Elapsed.TotalSeconds < 5.0);
        Assert.True(swTemplate.Elapsed.TotalSeconds < 5.0);
    }

    [Fact]
    public void StereoFloatRingBuffer_Throughput_RemainsHigh()
    {
        const int chunkSamples = 1920; // 20ms @ 48kHz stereo
        const int iterations = 25_000; // ~48M float samples (~192 MB each direction)
        var ring = new AudioCaptureService.StereoFloatRingBuffer(chunkSamples * 8);
        var src = new float[chunkSamples];
        var dst = new float[chunkSamples];
        for (int i = 0; i < src.Length; i++)
        {
            src[i] = (i % 100) / 100f;
        }

        // Warmup
        ring.Write(src, src.Length);
        ring.Read(dst, dst.Length);

        var sw = Stopwatch.StartNew();
        long totalSamplesRead = 0;
        for (int i = 0; i < iterations; i++)
        {
            ring.Write(src, src.Length);
            totalSamplesRead += ring.Read(dst, dst.Length);
        }
        sw.Stop();

        Assert.Equal((long)iterations * chunkSamples, totalSamplesRead);
        double totalMb = (totalSamplesRead * sizeof(float) * 2.0) / (1024.0 * 1024.0); // write + read
        double mbPerSec = totalMb / Math.Max(0.0001, sw.Elapsed.TotalSeconds);
        _output.WriteLine($"StereoFloatRingBuffer: {totalMb:F1} MB R/W in {sw.Elapsed.TotalMilliseconds:F3} ms ({mbPerSec:F1} MB/s)");
        Assert.True(mbPerSec > 50.0, $"Expected >50 MB/s ring buffer throughput, got {mbPerSec:F1} MB/s");
    }

    [Fact]
    public void LazyTrayIconCache_CreatesOnDemandAndReusesInstances()
    {
        var cache = new Dictionary<TrayIconStatus, Icon>();
        int created = 0;

        Icon GetOrCreate(TrayIconStatus status)
        {
            if (!cache.TryGetValue(status, out Icon? icon))
            {
                icon = TrayIconFactory.CreateStatusIcon(status);
                cache[status] = icon;
                created++;
            }
            return icon;
        }

        try
        {
            Icon ready1 = GetOrCreate(TrayIconStatus.Ready);
            Assert.Equal(1, created);
            Assert.Single(cache);

            Icon ready2 = GetOrCreate(TrayIconStatus.Ready);
            Assert.Same(ready1, ready2);
            Assert.Equal(1, created);

            Icon rec = GetOrCreate(TrayIconStatus.Recording);
            Assert.NotSame(ready1, rec);
            Assert.Equal(2, created);
            Assert.Equal(2, cache.Count);
        }
        finally
        {
            foreach (Icon icon in cache.Values)
            {
                icon.Dispose();
            }
            cache.Clear();
        }
    }

    [Fact]
    public void RecordingProfileService_SearchValuesAndSpanKey_PreserveBehavior()
    {
        Assert.Equal("BugReport", RecordingProfileService.FindIn(RecordingProfileService.BuiltInProfiles, "bug-report")?.Name);
        Assert.Equal("CleanScreen", RecordingProfileService.FindIn(RecordingProfileService.BuiltInProfiles, "CLEAN_SCREEN")?.Name);
        Assert.Equal("MyProfileName", RecordingProfileService.SanitizeName("My:Profile*Name?"));
        Assert.Equal("Clip_{date}_{time}", RecordingProfileService.SanitizeTemplate("Clip_{date}_{time}"));
    }
}
