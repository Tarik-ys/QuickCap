using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using QuickCap.Models;

namespace QuickCap.Services;

public sealed partial class MediaToolsService
{
	[GeneratedRegex("out_time_us=(\\d+)", RegexOptions.CultureInvariant)]
	private static partial Regex OutTimeRegex();

	[GeneratedRegex(@"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)", RegexOptions.CultureInvariant)]
	private static partial Regex DurationRegex();

	[GeneratedRegex(@"Stream\s+#\d+:\d+[^:]*:\s*Video:\s*([^\s,]+).*?,\s*\b(\d{2,5})x(\d{2,5})\b(?:[^\n]*?,\s*(\d+(?:\.\d+)?)\s*(?:fps|tbr))?", RegexOptions.CultureInvariant)]
	private static partial Regex VideoStreamRegex();

	[GeneratedRegex(@"Stream\s+#\d+:\d+[^:]*:\s*Audio:", RegexOptions.CultureInvariant)]
	private static partial Regex AudioStreamRegex();

	public async Task<MediaInfo?> ProbeAsync(string filePath, CancellationToken ct = default(CancellationToken))
	{
		var (info, _) = await ProbeWithFpsAsync(filePath, ct).ConfigureAwait(continueOnCapturedContext: false);
		return info;
	}

	private async Task<(MediaInfo? Info, int Fps)> ProbeWithFpsAsync(string filePath, CancellationToken ct)
	{
		if (!File.Exists(filePath))
		{
			return (null, 30);
		}
		string ffmpegPath = FfmpegLocator.FindFfmpeg();
		if (!File.Exists(ffmpegPath))
		{
			return (null, 30);
		}
		try
		{
			using Process proc = new Process
			{
				StartInfo = new ProcessStartInfo
				{
					FileName = ffmpegPath,
					Arguments = "-hide_banner -i \"" + filePath + "\"",
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardOutput = true,
					RedirectStandardError = true
				}
			};
			if (!proc.Start())
			{
				return (null, 30);
			}
			using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
			timeoutCts.CancelAfter(TimeSpan.FromSeconds(10.0));
			using (timeoutCts.Token.Register(() =>
			{
				try
				{
					if (!proc.HasExited)
					{
						proc.Kill(entireProcessTree: true);
					}
				}
				catch
				{
				}
			}))
			{
				Task<string> stdoutTask = proc.StandardOutput.ReadToEndAsync(timeoutCts.Token);
				Task<string> stderrTask = proc.StandardError.ReadToEndAsync(timeoutCts.Token);
				await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
				string stderr = await stderrTask.ConfigureAwait(continueOnCapturedContext: false);
				await stdoutTask.ConfigureAwait(continueOnCapturedContext: false);
				if (string.IsNullOrWhiteSpace(stderr))
				{
					return (null, 30);
				}
				long length = new FileInfo(filePath).Length;
				MediaInfo? info = ParseFfmpegProbeOutput(stderr, filePath, length, out double fps);
				int roundedFps = (fps > 0.5) ? Math.Clamp((int)Math.Round(fps), 1, 240) : 30;
				return (info, roundedFps);
			}
		}
		catch
		{
			return (null, 30);
		}
	}

	public static MediaInfo? ParseFfmpegProbeOutput(string stderr, string filePath, long fileSizeBytes, out double fps)
	{
		fps = 0.0;
		if (string.IsNullOrWhiteSpace(stderr))
		{
			return null;
		}
		double durationSeconds = 0.0;
		Match durMatch = DurationRegex().Match(stderr);
		if (durMatch.Success
			&& int.TryParse(durMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int hours)
			&& int.TryParse(durMatch.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes)
			&& double.TryParse(durMatch.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds))
		{
			durationSeconds = hours * 3600 + minutes * 60 + seconds;
		}
		int width = 0;
		int height = 0;
		string videoCodec = "unknown";
		Match vidMatch = VideoStreamRegex().Match(stderr);
		if (vidMatch.Success)
		{
			videoCodec = vidMatch.Groups[1].Value;
			int.TryParse(vidMatch.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out width);
			int.TryParse(vidMatch.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out height);
			if (vidMatch.Groups[4].Success && double.TryParse(vidMatch.Groups[4].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedFps))
			{
				fps = parsedFps;
			}
		}
		bool hasAudio = AudioStreamRegex().IsMatch(stderr);
		if (width == 0 && height == 0 && durationSeconds <= 0.0 && !hasAudio)
		{
			return null;
		}
		return new MediaInfo(filePath, durationSeconds, width, height, videoCodec, hasAudio, fileSizeBytes);
	}

	public async Task<bool> TrimAsync(string inputPath, string outputPath, double startSeconds, double endSeconds, bool lossless, string encoder, IProgress<double>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		double totalDurationSeconds = Math.Max(0.1, endSeconds - startSeconds);
		string value = startSeconds.ToString("F3", CultureInfo.InvariantCulture);
		string value2 = totalDurationSeconds.ToString("F3", CultureInfo.InvariantCulture);
		if (lossless)
		{
			return await RunWithProgressAsync(FormattableString.Invariant($"-y -hide_banner -loglevel error -ss {value} -i \"{inputPath}\" -t {value2} -c copy -avoid_negative_ts make_zero -movflags +faststart \"{outputPath}\""), totalDurationSeconds, progress, ct).ConfigureAwait(continueOnCapturedContext: false);
		}
		var (_, fps) = await ProbeWithFpsAsync(inputPath, ct).ConfigureAwait(continueOnCapturedContext: false);
		return await RunWithProgressAsync(FormattableString.Invariant($"-y -hide_banner -loglevel error -ss {value} -i \"{inputPath}\" -t {value2} {EncoderDetector.BuildVideoEncoderArgs(encoder, QualityProfile.Balanced, fps)} -c:a aac -b:a 192k -movflags +faststart \"{outputPath}\""), totalDurationSeconds, progress, ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public static string BuildCompressArgs(string inputPath, string outputPath, CompressionPreset preset, string encoder, MediaInfo? mediaInfo = null, int sourceFps = 60)
	{
		double durationSeconds = Math.Max(1.0, mediaInfo?.DurationSeconds ?? 10.0);
		switch (preset)
		{
		case CompressionPreset.Discord8MB:
		case CompressionPreset.Discord10MB:
		case CompressionPreset.Discord25MB:
		{
			double targetMb = preset switch
			{
				CompressionPreset.Discord8MB => 7.5,
				CompressionPreset.Discord10MB => 9.5,
				_ => 23.8,
			};
			double targetTotalKbps = targetMb * 8192.0 / durationSeconds;
			int audioKbps = ((mediaInfo is not null && mediaInfo.HasAudio) ? ((targetTotalKbps < 500.0) ? 64 : 96) : 0);
			int videoKbps = Math.Max(150, (int)Math.Floor(targetTotalKbps - (double)audioKbps));
			int maxrateKbps = (int)((double)videoKbps * 1.15);
			int bufsizeKbps = videoKbps * 2;
			string scaleFilter = ((videoKbps < 900) ? "-vf \"scale=-2:'trunc(min(720,ih)/2)*2'\" " : string.Empty);
			string audioArgs = ((audioKbps > 0) ? FormattableString.Invariant($"-c:a aac -b:a {audioKbps}k") : "-an");
			return FormattableString.Invariant($"-y -hide_banner -loglevel error -i \"{inputPath}\" {scaleFilter}-c:v libx264 -preset medium -b:v {videoKbps}k -maxrate {maxrateKbps}k -bufsize {bufsizeKbps}k -pix_fmt yuv420p {audioArgs} -movflags +faststart \"{outputPath}\"");
		}
		case CompressionPreset.WebmVp9:
		{
			string audioArgs = ((mediaInfo is not null && mediaInfo.HasAudio) ? "-c:a libopus -b:a 128k" : "-an");
			return FormattableString.Invariant($"-y -hide_banner -loglevel error -i \"{inputPath}\" -vf \"scale=trunc(iw/2)*2:trunc(ih/2)*2\" -c:v libvpx-vp9 -crf 33 -b:v 0 -row-mt 1 -deadline good -cpu-used 4 -pix_fmt yuv420p {audioArgs} \"{outputPath}\"");
		}
		case CompressionPreset.WebWhatsApp720p:
		{
			string audioArgs = ((mediaInfo is not null && mediaInfo.HasAudio) ? "-c:a aac -b:a 128k" : "-an");
			return $"-y -hide_banner -loglevel error -i \"{inputPath}\" -vf \"scale=-2:'trunc(min(720,ih)/2)*2'\" -c:v libx264 -preset fast -crf 26 -pix_fmt yuv420p {audioArgs} -movflags +faststart \"{outputPath}\"";
		}
		default:
		{
			string audioArgs = ((mediaInfo is not null && mediaInfo.HasAudio) ? "-c:a aac -b:a 128k" : "-an");
			return FormattableString.Invariant($"-y -hide_banner -loglevel error -i \"{inputPath}\" {EncoderDetector.BuildVideoEncoderArgs(encoder, QualityProfile.Compact, sourceFps)} {audioArgs} -movflags +faststart \"{outputPath}\"");
		}
		}
	}

	public async Task<bool> CompressAsync(string inputPath, string outputPath, CompressionPreset preset, string encoder, IProgress<double>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		var (mediaInfo, sourceFps) = await ProbeWithFpsAsync(inputPath, ct).ConfigureAwait(continueOnCapturedContext: false);
		double durationSeconds = Math.Max(1.0, mediaInfo?.DurationSeconds ?? 10.0);
		string arguments = BuildCompressArgs(inputPath, outputPath, preset, encoder, mediaInfo, sourceFps);
		return await RunWithProgressAsync(arguments, durationSeconds, progress, ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public static string BuildExtractAudioArgs(string inputPath, string outputPath, int bitrateKbps = 192)
	{
		int clampedBitrate = Math.Clamp(bitrateKbps, 64, 320);
		string ext = Path.GetExtension(outputPath).ToLowerInvariant();
		string audioCodec = ext is ".aac" or ".m4a" or ".mp4" ? "aac" : "libmp3lame";
		return FormattableString.Invariant($"-y -hide_banner -loglevel error -i \"{inputPath}\" -vn -c:a {audioCodec} -b:a {clampedBitrate}k \"{outputPath}\"");
	}

	public async Task<bool> ExtractAudioAsync(string inputPath, string outputPath, int bitrateKbps = 192, IProgress<double>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		if (string.IsNullOrWhiteSpace(inputPath) || !File.Exists(inputPath) || string.IsNullOrWhiteSpace(outputPath))
		{
			return false;
		}
		MediaInfo? mediaInfo = await ProbeAsync(inputPath, ct).ConfigureAwait(continueOnCapturedContext: false);
		if (mediaInfo != null && !mediaInfo.HasAudio)
		{
			return false;
		}
		double totalDurationSeconds = Math.Max(0.5, mediaInfo?.DurationSeconds ?? 5.0);
		string arguments = BuildExtractAudioArgs(inputPath, outputPath, bitrateKbps);
		return await RunWithProgressAsync(arguments, totalDurationSeconds, progress, ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public async Task<bool> ConvertToGifAsync(string inputPath, string outputPath, int fps = 15, int maxWidth = 800, double? startSeconds = null, double? endSeconds = null, IProgress<double>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		double totalDurationSeconds = Math.Max(0.5, (await ProbeAsync(inputPath, ct).ConfigureAwait(continueOnCapturedContext: false))?.DurationSeconds ?? 5.0);
		string value = string.Empty;
		if (startSeconds.HasValue && endSeconds.HasValue && endSeconds.Value > startSeconds.Value)
		{
			double num = endSeconds.Value - startSeconds.Value;
			totalDurationSeconds = num;
			value = $"-ss {startSeconds.Value.ToString("F3", CultureInfo.InvariantCulture)} -t {num.ToString("F3", CultureInfo.InvariantCulture)} ";
		}
		string value2 = FormattableString.Invariant($"fps={fps},scale='min({maxWidth},iw)':-1:flags=lanczos,split[s0][s1];[s0]palettegen=stats_mode=diff[p];[s1][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle");
		return await RunWithProgressAsync($"-y -hide_banner -loglevel error {value}-i \"{inputPath}\" -vf \"{value2}\" -loop 0 \"{outputPath}\"", totalDurationSeconds, progress, ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public async Task<Bitmap?> ExtractThumbnailAsync(string filePath, double atSeconds = 0.2, int maxWidth = 320, CancellationToken ct = default(CancellationToken))
	{
		if (!File.Exists(filePath))
		{
			return null;
		}
		bool flag;
		switch (Path.GetExtension(filePath).ToLowerInvariant())
		{
		case ".png":
		case ".jpg":
		case ".jpeg":
		case ".bmp":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			try
			{
				using FileStream stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
				using Image image = Image.FromStream(stream);
				int num = Math.Min(maxWidth, image.Width);
				int height = Math.Max(1, (int)Math.Round((double)image.Height * ((double)num / (double)image.Width)));
				Bitmap bitmap = new Bitmap(num, height);
				using Graphics graphics = Graphics.FromImage(bitmap);
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.DrawImage(image, 0, 0, num, height);
				return bitmap;
			}
			catch
			{
				return null;
			}
		}
		string text = FfmpegLocator.FindFfmpeg();
		if (!File.Exists(text))
		{
			return null;
		}
		try
		{
			string value = Math.Max(0.0, atSeconds).ToString("F2", CultureInfo.InvariantCulture);
			using Process proc = new Process
			{
				StartInfo = new ProcessStartInfo
				{
					FileName = text,
					Arguments = FormattableString.Invariant($"-hide_banner -loglevel error -ss {value} -i \"{filePath}\" -frames:v 1 -vf \"scale='min({maxWidth},iw)':-1\" -f image2pipe -vcodec mjpeg -q:v 4 -"),
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardOutput = true,
					RedirectStandardError = true
				}
			};
			if (!proc.Start())
			{
				return null;
			}
			try
			{
				proc.PriorityClass = ProcessPriorityClass.BelowNormal;
			}
			catch
			{
			}
			using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
			timeoutCts.CancelAfter(TimeSpan.FromSeconds(15.0));
			using (timeoutCts.Token.Register(() =>
			{
				try
				{
					if (!proc.HasExited)
					{
						proc.Kill(entireProcessTree: true);
					}
				}
				catch
				{
				}
			}))
			{
				using MemoryStream ms = new MemoryStream();
				Task copyTask = proc.StandardOutput.BaseStream.CopyToAsync(ms, timeoutCts.Token);
				Task<string> stderrTask = proc.StandardError.ReadToEndAsync(timeoutCts.Token);
				await Task.WhenAll(copyTask, stderrTask).ConfigureAwait(continueOnCapturedContext: false);
				await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
				if (proc.ExitCode == 0 && ms.Length > 64)
				{
					ms.Position = 0L;
					using Image original = Image.FromStream(ms);
					return new Bitmap(original);
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static async Task<bool> RunWithProgressAsync(string arguments, double totalDurationSeconds, IProgress<double>? progress, CancellationToken ct)
	{
		string text = FfmpegLocator.FindFfmpeg();
		if (!File.Exists(text))
		{
			return false;
		}
		Process proc = new Process
		{
			StartInfo = new ProcessStartInfo
			{
				FileName = text,
				Arguments = "-progress pipe:1 " + arguments,
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true
			}
		};
		try
		{
			if (!proc.Start())
			{
				return false;
			}
			try
			{
				proc.PriorityClass = ProcessPriorityClass.BelowNormal;
			}
			catch
			{
			}
			using (ct.Register(() =>
			{
				try
				{
					if (!proc.HasExited)
					{
						proc.Kill(entireProcessTree: true);
					}
				}
				catch
				{
				}
			}))
			{
				Task<string> stderrTask = proc.StandardError.ReadToEndAsync(CancellationToken.None);
				while (true)
				{
					string? text2 = await proc.StandardOutput.ReadLineAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
					if (text2 == null)
					{
						break;
					}
					Match match = OutTimeRegex().Match(text2);
					if (match.Success && long.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && totalDurationSeconds > 0.0)
					{
						double value = Math.Clamp((double)result / 1000000.0 / totalDurationSeconds, 0.0, 0.99);
						progress?.Report(value);
					}
					else if (text2 == "progress=end")
					{
						progress?.Report(1.0);
					}
				}
				await proc.WaitForExitAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
				await stderrTask.ConfigureAwait(continueOnCapturedContext: false);
				if (proc.ExitCode == 0)
				{
					progress?.Report(1.0);
				}
				return proc.ExitCode == 0;
			}
		}
		finally
		{
			if (proc != null)
			{
				((IDisposable)proc).Dispose();
			}
		}
	}
}
