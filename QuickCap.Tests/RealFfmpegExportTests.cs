using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using QuickCap.Models;
using QuickCap.Services;
using Xunit;

namespace QuickCap.Tests;

/// <summary>
/// Runs the real FFmpeg binary through MediaToolsService (WebM VP9 + Opus and MP3 export).
/// Set QUICKCAP_BENCH_INPUT to use your own clip and QUICKCAP_BENCH_OUT to write a metrics JSON file.
/// </summary>
[Collection("Sequential")]
public sealed class RealFfmpegExportTests
{
    [Fact]
    public async Task WebmVp9AndMp3Export_ProduceValidFilesWithRealFfmpeg()
    {
        string? ffmpeg = FindFfmpeg();
        if (ffmpeg == null)
        {
            if (string.Equals(Environment.GetEnvironmentVariable("QUICKCAP_REQUIRE_FFMPEG"), "1", StringComparison.Ordinal))
            {
                Assert.Fail("FFmpeg executable was not found while QUICKCAP_REQUIRE_FFMPEG=1.");
            }
            return;
        }

        string workDir = Path.Combine(Path.GetTempPath(), "quickcap-webm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDir);
        string prevCwd = Environment.CurrentDirectory;
        CultureInfo prevCulture = CultureInfo.CurrentCulture;
        try
        {
            Environment.CurrentDirectory = Path.GetDirectoryName(Path.GetDirectoryName(ffmpeg))!;
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

            string input = Environment.GetEnvironmentVariable("QUICKCAP_BENCH_INPUT") ?? string.Empty;
            if (!File.Exists(input))
            {
                input = Path.Combine(workDir, "input.mp4");
                // Odd dimensions on purpose: the WebM preset must round them to even values.
                await RunAsync(ffmpeg, $"-y -hide_banner -loglevel error -f lavfi -i testsrc2=size=854x481:rate=30:duration=3 -f lavfi -i sine=frequency=440:duration=3 -c:v libx264 -pix_fmt yuv444p -c:a aac -shortest \"{input}\"");
            }
            long inputBytes = new FileInfo(input).Length;

            MediaToolsService tools = new MediaToolsService();
            string webm = Path.Combine(workDir, "out.webm");
            Stopwatch sw = Stopwatch.StartNew();
            bool webmOk = await tools.CompressAsync(input, webm, CompressionPreset.WebmVp9, "libx264");
            long webmMs = sw.ElapsedMilliseconds;
            Assert.True(webmOk);
            Assert.True(File.Exists(webm) && new FileInfo(webm).Length > 0);

            MediaInfo? webmInfo = await tools.ProbeAsync(webm);
            Assert.NotNull(webmInfo);
            Assert.True(webmInfo!.HasAudio);
            Assert.Equal(0, webmInfo.Width % 2);
            Assert.Equal(0, webmInfo.Height % 2);
            Assert.Contains("vp9", webmInfo.VideoCodec, StringComparison.OrdinalIgnoreCase);

            string mp3 = Path.Combine(workDir, "out.mp3");
            sw.Restart();
            bool mp3Ok = await tools.ExtractAudioAsync(input, mp3, 192);
            long mp3Ms = sw.ElapsedMilliseconds;
            Assert.True(mp3Ok);
            Assert.True(File.Exists(mp3) && new FileInfo(mp3).Length > 0);

            string? metricsPath = Environment.GetEnvironmentVariable("QUICKCAP_BENCH_OUT");
            if (!string.IsNullOrWhiteSpace(metricsPath))
            {
                string json = FormattableString.Invariant($"{{\"inputBytes\":{inputBytes},\"webmBytes\":{new FileInfo(webm).Length},\"webmMs\":{webmMs},\"webmWidth\":{webmInfo.Width},\"webmHeight\":{webmInfo.Height},\"webmCodec\":\"{webmInfo.VideoCodec}\",\"mp3Bytes\":{new FileInfo(mp3).Length},\"mp3Ms\":{mp3Ms},\"durationSeconds\":{webmInfo.DurationSeconds:F2}}}");
                File.WriteAllText(metricsPath, json);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = prevCulture;
            Environment.CurrentDirectory = prevCwd;
            try { Directory.Delete(workDir, recursive: true); } catch { }
        }
    }

    private static async Task RunAsync(string exe, string args)
    {
        using Process p = new Process
        {
            StartInfo = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true }
        };
        p.Start();
        string err = await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        Assert.True(p.ExitCode == 0, err);
    }

    private static string? FindFfmpeg()
    {
        string located = FfmpegLocator.FindFfmpeg();
        if (File.Exists(located))
        {
            return located;
        }
        foreach (string? start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            string? dir = start;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                string repo = Path.Combine(dir, "ffmpeg", "ffmpeg.exe");
                if (File.Exists(repo))
                {
                    return repo;
                }
                string portable = Path.Combine(dir, "QuickCap_Portable", "ffmpeg", "ffmpeg.exe");
                if (File.Exists(portable))
                {
                    return portable;
                }
                dir = Path.GetDirectoryName(dir);
            }
        }
        return null;
    }
}
