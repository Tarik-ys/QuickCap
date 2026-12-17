using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using QuickCap.Models;
using QuickCap.Services;
using Xunit;

namespace QuickCap.Tests;

[Collection("Sequential")]
public sealed class EncoderAndMediaTests : IDisposable
{
    private readonly string _tempDir;

    public EncoderAndMediaTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "QuickCapMediaTests_" + Guid.NewGuid().ToString("N"));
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

    [Theory]
    [InlineData("h264_nvenc")]
    [InlineData("h264_amf")]
    [InlineData("h264_qsv")]
    [InlineData("libx264")]
    [InlineData("libx265")]
    public void BuildVideoEncoderArgs_UsesInvariantFormattingUnderTurkishCulture(string codec)
    {
        var prevCulture = CultureInfo.CurrentCulture;
        var prevUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            CultureInfo.CurrentCulture = tr;
            CultureInfo.CurrentUICulture = tr;

            string argsTr = EncoderDetector.BuildVideoEncoderArgs(codec, QualityProfile.Balanced, 60, forReplaySegment: true);

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

            string argsInv = EncoderDetector.BuildVideoEncoderArgs(codec, QualityProfile.Balanced, 60, forReplaySegment: true);

            Assert.Equal(argsInv, argsTr);
            Assert.Contains("-r 60", argsTr, StringComparison.Ordinal);
            Assert.DoesNotContain(",", argsTr.Replace("gte(t,n_forced*2)", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = prevCulture;
            CultureInfo.CurrentUICulture = prevUiCulture;
        }
    }

    [Fact]
    public void ParseFfmpegProbeOutput_ParsesDurationDimensionsFpsUnderTurkishCulture()
    {
        const string sampleStderr = """
            Input #0, mov,mp4,m4a,3gp,3g2,mj2, from 'sample.mp4':
              Metadata:
                major_brand     : isom
              Duration: 00:01:23.45, start: 0.000000, bitrate: 2450 kb/s
              Stream #0:0[0x1](und): Video: h264 (High) (avc1 / 0x31637661), yuv420p(tv, bt709, progressive), 1920x1080 [SAR 1:1 DAR 16:9], 2345 kb/s, 59.94 fps, 59.94 tbr, 16k tbn (default)
              Stream #0:1[0x2](und): Audio: aac (LC) (mp4a / 0x6134706D), 48000 Hz, stereo, fltp, 192 kb/s (default)
            """;

        var prevCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var infoTr = MediaToolsService.ParseFfmpegProbeOutput(sampleStderr, "sample.mp4", 12345, out double fpsTr);

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var infoInv = MediaToolsService.ParseFfmpegProbeOutput(sampleStderr, "sample.mp4", 12345, out double fpsInv);

            Assert.NotNull(infoTr);
            Assert.NotNull(infoInv);
            Assert.Equal(83.45, infoTr!.DurationSeconds, precision: 2);
            Assert.Equal(infoInv!.DurationSeconds, infoTr.DurationSeconds, precision: 4);
            Assert.Equal(1920, infoTr.Width);
            Assert.Equal(1080, infoTr.Height);
            Assert.Equal("h264", infoTr.VideoCodec);
            Assert.True(infoTr.HasAudio);
            Assert.Equal(59.94, fpsTr, precision: 2);
            Assert.Equal(fpsInv, fpsTr, precision: 4);
        }
        finally
        {
            CultureInfo.CurrentCulture = prevCulture;
        }
    }

    [Fact]
    public void GetCaptureFallbackOrder_RespectsHybridGpuZeroCopyCapabilityAndMonitor()
    {
        var offscreenRect = new Rectangle(-5000, -5000, 800, 600);
        var offscreenOrder = EncoderDetector.GetCaptureFallbackOrder(offscreenRect, "h264_nvenc", allowZeroCopy: true);
        Assert.Equal(new[] { CaptureBackend.GdiGrab }, offscreenOrder);

        var primaryBounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        var primaryRect = new Rectangle(primaryBounds.X, primaryBounds.Y, 640, 480);

        // Hybrid-GPU laptop: allowZeroCopy=false must choose DdaSoftware first, not DdaZeroCopy
        var hybridOrder = EncoderDetector.GetCaptureFallbackOrder(primaryRect, "h264_nvenc", allowZeroCopy: false);
        Assert.Equal(new[] { CaptureBackend.DdaSoftware, CaptureBackend.GdiGrab }, hybridOrder);

        // When zero-copy is verified compatible with NVENC on primary monitor, DdaZeroCopy is first
        var zeroCopyOrder = EncoderDetector.GetCaptureFallbackOrder(primaryRect, "h264_nvenc", allowZeroCopy: true);
        Assert.Equal(new[] { CaptureBackend.DdaZeroCopy, CaptureBackend.DdaSoftware, CaptureBackend.GdiGrab }, zeroCopyOrder);

        // CPU encoders never use DdaZeroCopy even if allowZeroCopy=true
        var cpuOrder = EncoderDetector.GetCaptureFallbackOrder(primaryRect, "libx264", allowZeroCopy: true);
        Assert.Equal(new[] { CaptureBackend.DdaSoftware, CaptureBackend.GdiGrab }, cpuOrder);

        var cpuHevcOrder = EncoderDetector.GetCaptureFallbackOrder(primaryRect, "libx265", allowZeroCopy: true);
        Assert.Equal(new[] { CaptureBackend.DdaSoftware, CaptureBackend.GdiGrab }, cpuHevcOrder);

        // AMF/QSV/NVENC hardware encoders use DdaZeroCopy when verified compatible (allowZeroCopy=true)
        var amfOrder = EncoderDetector.GetCaptureFallbackOrder(primaryRect, "h264_amf", allowZeroCopy: true);
        Assert.Equal(new[] { CaptureBackend.DdaZeroCopy, CaptureBackend.DdaSoftware, CaptureBackend.GdiGrab }, amfOrder);

        var amfFallbackOrder = EncoderDetector.GetCaptureFallbackOrder(primaryRect, "h264_amf", allowZeroCopy: false);
        Assert.Equal(new[] { CaptureBackend.DdaSoftware, CaptureBackend.GdiGrab }, amfFallbackOrder);
    }

    [Fact]
    public void BuildVideoEncoderArgs_ZeroCopyOmitsPixFmtAndSkipsAqUnlessQuality()
    {
        string nvencBalancedZero = EncoderDetector.BuildVideoEncoderArgs("h264_nvenc", QualityProfile.Balanced, 60, forReplaySegment: false, zeroCopyD3d11: true, EncoderSpeedPreset.Balanced);
        Assert.DoesNotContain("-pix_fmt", nvencBalancedZero, StringComparison.Ordinal);
        Assert.DoesNotContain("-spatial-aq", nvencBalancedZero, StringComparison.Ordinal);
        Assert.DoesNotContain("-temporal-aq", nvencBalancedZero, StringComparison.Ordinal);
        Assert.Contains("-preset p3", nvencBalancedZero, StringComparison.Ordinal);

        string nvencQualityZero = EncoderDetector.BuildVideoEncoderArgs("h264_nvenc", QualityProfile.Balanced, 60, forReplaySegment: false, zeroCopyD3d11: true, EncoderSpeedPreset.Quality);
        Assert.Contains("-spatial-aq 1 -temporal-aq 1", nvencQualityZero, StringComparison.Ordinal);
        Assert.Contains("-preset p5", nvencQualityZero, StringComparison.Ordinal);

        string amfZero = EncoderDetector.BuildVideoEncoderArgs("h264_amf", QualityProfile.Balanced, 60, forReplaySegment: true, zeroCopyD3d11: true, EncoderSpeedPreset.Balanced);
        Assert.DoesNotContain("-pix_fmt", amfZero, StringComparison.Ordinal);
        Assert.Contains("-quality speed", amfZero, StringComparison.Ordinal);
        Assert.Contains("-preanalysis 0", amfZero, StringComparison.Ordinal);

        string qsvZero = EncoderDetector.BuildVideoEncoderArgs("h264_qsv", QualityProfile.Balanced, 60, forReplaySegment: false, zeroCopyD3d11: true, EncoderSpeedPreset.Balanced);
        Assert.DoesNotContain("-pix_fmt", qsvZero, StringComparison.Ordinal);
    }

    [Fact]
    public void ResolveEncoder_AutoPrefersZeroCopyVerifiedVendor()
    {
        var detector = new EncoderDetector();
        detector.SetDetectedForTesting(
            new[]
            {
                new EncoderInfo("h264_nvenc", "NVIDIA NVENC", "nvenc", VideoCodecFamily.H264, IsHardware: true),
                new EncoderInfo("h264_amf", "AMD AMF", "amf", VideoCodecFamily.H264, IsHardware: true),
                new EncoderInfo("libx264", "x264", "cpu", VideoCodecFamily.H264, IsHardware: false)
            },
            zeroCopyVendors: new[] { "amf" });

        Assert.Equal("h264_amf", detector.ResolveEncoder("auto", VideoCodecFamily.H264));
        Assert.Equal("h264_nvenc", detector.ResolveEncoder("nvenc", VideoCodecFamily.H264));
        Assert.True(detector.SupportsDdaZeroCopyFor("h264_amf"));
        Assert.False(detector.SupportsDdaZeroCopyFor("h264_nvenc"));
        Assert.False(detector.SupportsDdaZeroCopyFor("libx264"));
    }

    [Fact]
    public void StereoFloatRingBuffer_WrapAroundCopyPreservesOrderAndOverflow()
    {
        var ring = new AudioCaptureService.StereoFloatRingBuffer(8);
        ring.Write(new float[] { 1, 2, 3, 4, 5, 6 }, 6);
        var out1 = new float[4];
        Assert.Equal(4, ring.Read(out1, 4));
        Assert.Equal(new float[] { 1, 2, 3, 4 }, out1);

        // Wrap write around end of capacity 8
        ring.Write(new float[] { 7, 8, 9, 10, 11 }, 5);
        var out2 = new float[7];
        Assert.Equal(7, ring.Read(out2, 7));
        Assert.Equal(new float[] { 5, 6, 7, 8, 9, 10, 11 }, out2);

        // Overflow write (> capacity)
        ring.Write(new float[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 }, 10);
        var out3 = new float[8];
        Assert.Equal(8, ring.Read(out3, 8));
        Assert.Equal(new float[] { 30, 40, 50, 60, 70, 80, 90, 100 }, out3);
    }

    [Fact]
    public async Task ProbeAsync_TrimAsync_And_CompressAsync_WorkUnderTurkishCultureWithoutFfprobe()
    {
        string? ffmpegExePath = FindFfmpegExecutable();
        if (string.IsNullOrWhiteSpace(ffmpegExePath))
        {
            if (string.Equals(Environment.GetEnvironmentVariable("QUICKCAP_REQUIRE_FFMPEG"), "1", StringComparison.Ordinal))
            {
                Assert.Fail("FFmpeg executable was not found while QUICKCAP_REQUIRE_FFMPEG=1.");
            }
            return;
        }

        string prevCwd = Environment.CurrentDirectory;
        var prevCulture = CultureInfo.CurrentCulture;
        try
        {
            string? ffmpegParentDir = Path.GetDirectoryName(ffmpegExePath);
            if (!string.IsNullOrEmpty(ffmpegParentDir)
                && string.Equals(Path.GetFileName(ffmpegParentDir), "ffmpeg", StringComparison.OrdinalIgnoreCase))
            {
                string? repoOrPortableRoot = Path.GetDirectoryName(ffmpegParentDir);
                if (!string.IsNullOrEmpty(repoOrPortableRoot))
                {
                    Environment.CurrentDirectory = repoOrPortableRoot;
                }
            }
            Assert.True(FfmpegLocator.IsAvailable());

            string oddInput = Path.Combine(_tempDir, "odd_input.mp4");
            var genPsi = new ProcessStartInfo
            {
                FileName = ffmpegExePath,
                Arguments = $"-y -hide_banner -loglevel error -f lavfi -i testsrc=size=320x721:rate=30:duration=1.5 -c:v libx264 -pix_fmt yuv444p \"{oddInput}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            using (var p = Process.Start(genPsi)!)
            {
                await p.WaitForExitAsync();
                Assert.Equal(0, p.ExitCode);
            }

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var mediaTools = new MediaToolsService();

            var probedInput = await mediaTools.ProbeAsync(oddInput);
            Assert.NotNull(probedInput);
            Assert.Equal(320, probedInput!.Width);
            Assert.Equal(721, probedInput.Height);
            Assert.True(probedInput.DurationSeconds >= 1.2);

            string trimmed = Path.Combine(_tempDir, "trimmed.mp4");
            bool trimOk = await mediaTools.TrimAsync(oddInput, trimmed, 0.25, 1.05, lossless: true, encoder: "libx264");
            Assert.True(trimOk);
            Assert.True(File.Exists(trimmed));

            string compressed = Path.Combine(_tempDir, "compressed.mp4");
            bool ok = await mediaTools.CompressAsync(oddInput, compressed, CompressionPreset.WebWhatsApp720p, "libx264");
            Assert.True(ok);
            Assert.True(File.Exists(compressed));

            var probedOut = await mediaTools.ProbeAsync(compressed);
            Assert.NotNull(probedOut);
            Assert.Equal(0, probedOut!.Width % 2);
            Assert.Equal(0, probedOut.Height % 2);
            Assert.True(probedOut.Height <= 720);
        }
        finally
        {
            CultureInfo.CurrentCulture = prevCulture;
            Environment.CurrentDirectory = prevCwd;
        }
    }

    private static string? FindFfmpegExecutable()
    {
        string located = FfmpegLocator.FindFfmpeg();
        if (File.Exists(located))
        {
            return located;
        }

        string?[] startDirs = { AppContext.BaseDirectory, Environment.CurrentDirectory };
        foreach (string? start in startDirs)
        {
            string? dir = start;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                string repoFfmpeg = Path.Combine(dir, "ffmpeg", "ffmpeg.exe");
                if (File.Exists(repoFfmpeg))
                {
                    return repoFfmpeg;
                }

                string portableFfmpeg = Path.Combine(dir, "QuickCap_Portable", "ffmpeg", "ffmpeg.exe");
                if (File.Exists(portableFfmpeg))
                {
                    return portableFfmpeg;
                }

                dir = Path.GetDirectoryName(dir);
            }
        }

        return null;
    }
}
