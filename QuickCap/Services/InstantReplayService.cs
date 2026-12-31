using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Native;

namespace QuickCap.Services;

public sealed partial class InstantReplayService : IDisposable
{
	private const int SegmentSeconds = 2;

	[GeneratedRegex(@"replay_(\d+)\.", RegexOptions.CultureInvariant)]
	private static partial Regex SegmentIndexRegex();

	private readonly EncoderDetector _encoderDetector;

	private readonly SemaphoreSlim _opLock = new SemaphoreSlim(1, 1);

	private Process? _ffmpegProcess;

	private AudioCaptureService? _audioService;

	private string _bufferDir = string.Empty;

	private bool _hasAudio;

	private bool _useMkvSegments;

	private int _durationSeconds = 30;

	private CaptureBackend? _preferredPrimaryBackend;

	private Rectangle _lastCaptureRect;

	private AppSettings? _lastSettings;

	private volatile bool _stoppingIntentionally;

	private int _consecutiveRestarts;

	private DateTime _sessionStartedAtUtc;

	private volatile bool _disposed;

	public bool IsRunning
	{
		get
		{
			Process? proc = _ffmpegProcess;
			if (proc != null)
			{
				try
				{
					return !proc.HasExited;
				}
				catch
				{
					return false;
				}
			}
			return false;
		}
	}

	public CaptureBackend? ActiveBackend => _preferredPrimaryBackend;

	public int ConfiguredDurationSeconds => _durationSeconds;

	public event Action<bool>? RunningStateChanged;

	public event Action<string>? ErrorOccurred;

	public InstantReplayService(EncoderDetector encoderDetector)
	{
		_encoderDetector = encoderDetector;
	}

	public Task<bool> StartAsync(Rectangle captureRect, AppSettings settings)
	{
		return StartInternalAsync(captureRect, settings, isCrashRestart: false);
	}

	private async Task<bool> StartInternalAsync(Rectangle captureRect, AppSettings settings, bool isCrashRestart)
	{
		await _opLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (_disposed)
			{
				return false;
			}
			if (IsRunning)
			{
				return true;
			}
			string ffmpegPath = FfmpegLocator.FindFfmpeg();
			if (!File.Exists(ffmpegPath))
			{
				AppLogger.Error("InstantReplay: FFmpeg not found at " + ffmpegPath);
				ErrorOccurred?.Invoke("FFmpeg bulunamadığı için Anlık Tekrar başlatılamadı (" + ffmpegPath + ").");
				return false;
			}
			if (!isCrashRestart)
			{
				_consecutiveRestarts = 0;
			}
			_stoppingIntentionally = false;
			_lastCaptureRect = ClampAndNormalizeEvenRectangle(captureRect);
			_lastSettings = settings.Clone();
			_durationSeconds = Math.Clamp(settings.InstantReplayDurationSeconds, 10, 300);
			int wrapCount = _durationSeconds / 2 + 4;
			string encoder = _encoderDetector.ResolveEncoder(settings.PreferredEncoder, settings.VideoCodec);
			_useMkvSegments = EncoderDetector.IsAv1(encoder) || settings.EnableMultiTrackAudio;
			bool isPrimaryMonitor = EncoderDetector.TryGetMonitorLocalRect(_lastCaptureRect, out int outputIdx, out _) && outputIdx == 0;
			List<CaptureBackend> list = _encoderDetector.ResolveCaptureFallbackOrder(_lastCaptureRect, encoder).ToList();
			if (isPrimaryMonitor && _preferredPrimaryBackend.HasValue && list.Contains(_preferredPrimaryBackend.Value))
			{
				list.Remove(_preferredPrimaryBackend.Value);
				list.Insert(0, _preferredPrimaryBackend.Value);
			}
			string text = string.Empty;
			foreach (CaptureBackend backend in list)
			{
				var (flag, text2) = await TryStartWithBackendLockedAsync(ffmpegPath, backend, _lastCaptureRect, encoder, wrapCount, _lastSettings).ConfigureAwait(continueOnCapturedContext: false);
				if (flag)
				{
					if (isPrimaryMonitor)
					{
						_preferredPrimaryBackend = backend;
					}
					_sessionStartedAtUtc = DateTime.UtcNow;
					AppLogger.Info($"InstantReplay started: backend={backend}, encoder={encoder}, fmt={(_useMkvSegments ? "mkv" : "ts")}, rect={_lastCaptureRect}, fps={settings.FrameRate}, dur={_durationSeconds}s, audio={_hasAudio}");
					RunningStateChanged?.Invoke(obj: true);
					return true;
				}
				text = text2;
			}
			string text3 = ExtractConciseError(text);
			if (string.IsNullOrEmpty(text3))
			{
				text3 = "Anlık Tekrar başlatılamadı.";
			}
			AppLogger.Error("InstantReplay failed on all backends: " + text3);
			ErrorOccurred?.Invoke("Anlık Tekrar hatası: " + text3);
			RunningStateChanged?.Invoke(obj: false);
			return false;
		}
		finally
		{
			_opLock.Release();
		}
	}

	private async Task<(bool Ok, string Error)> TryStartWithBackendLockedAsync(string ffmpegPath, CaptureBackend backend, Rectangle rect, string encoder, int wrapCount, AppSettings settings)
	{
		_bufferDir = Path.Combine(Path.GetTempPath(), "QuickCap", $"replay_{Guid.NewGuid():N}");
		Directory.CreateDirectory(_bufferDir);
		_hasAudio = false;
		if (settings.RecordSystemAudio || settings.RecordMicrophone)
		{
			AudioCaptureService audioCaptureService = new AudioCaptureService(settings.RecordSystemAudio, settings.RecordMicrophone, settings.SystemAudioDeviceId, settings.MicrophoneDeviceId, initialMicMuted: false, settings.SystemAudioGainPercent, settings.MicrophoneGainPercent, settings.EnableMicNoiseGate, settings.MicNoiseGateThresholdDb, settings.EnableMultiTrackAudio);
			if (audioCaptureService.HasActiveSources)
			{
				audioCaptureService.Start();
				_audioService = audioCaptureService;
				_hasAudio = true;
			}
			else
			{
				audioCaptureService.Dispose();
			}
		}
		string ext = (_useMkvSegments ? "mkv" : "ts");
		string segmentPattern = Path.Combine(_bufferDir, "replay_%03d." + ext);
		string arguments = BuildReplayArguments(backend, rect, encoder, wrapCount, settings, segmentPattern);
		StringBuilder stderr = new StringBuilder();
		Process proc = new Process
		{
			StartInfo = new ProcessStartInfo
			{
				FileName = ffmpegPath,
				Arguments = arguments,
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardInput = true,
				RedirectStandardError = true,
				RedirectStandardOutput = false
			},
			EnableRaisingEvents = true
		};
		proc.ErrorDataReceived += (object _, DataReceivedEventArgs e) =>
		{
			if (!string.IsNullOrEmpty(e.Data))
			{
				lock (stderr)
				{
					stderr.AppendLine(e.Data);
					if (stderr.Length > 8192)
					{
						stderr.Remove(0, stderr.Length - 4096);
					}
				}
			}
		};
		bool startupComplete = false;
		proc.Exited += (object? _, EventArgs _) =>
		{
			if (!startupComplete || _stoppingIntentionally || _disposed)
			{
				return;
			}
			string text2;
			lock (stderr)
			{
				text2 = stderr.ToString().Trim();
			}
			AppLogger.Error($"InstantReplay FFmpeg exited unexpectedly (backend={backend}): {ExtractConciseError(text2)}");
			_ = Task.Run(async () =>
			{
				bool shouldRestart = false;
				await _opLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
				try
				{
					if (_stoppingIntentionally || _disposed || _ffmpegProcess != proc)
					{
						return;
					}
					double uptimeSeconds = (DateTime.UtcNow - _sessionStartedAtUtc).TotalSeconds;
					await CleanupLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
					if (_preferredPrimaryBackend == backend)
					{
						_preferredPrimaryBackend = ((backend == CaptureBackend.DdaZeroCopy) ? CaptureBackend.DdaSoftware : CaptureBackend.GdiGrab);
					}
					if (ShouldAllowRestart(_consecutiveRestarts, uptimeSeconds, out int nextRestarts))
					{
						_consecutiveRestarts = nextRestarts;
						shouldRestart = _lastSettings != null;
					}
				}
				finally
				{
					_opLock.Release();
				}
				if (shouldRestart && !_stoppingIntentionally && !_disposed && _lastSettings != null)
				{
					await Task.Delay(500).ConfigureAwait(continueOnCapturedContext: false);
					if (!(await StartInternalAsync(_lastCaptureRect, _lastSettings, isCrashRestart: true).ConfigureAwait(continueOnCapturedContext: false)))
					{
						RunningStateChanged?.Invoke(obj: false);
					}
				}
				else
				{
					RunningStateChanged?.Invoke(obj: false);
				}
			});
		};
		if (!proc.Start())
		{
			proc.Dispose();
			await CleanupLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
			return (Ok: false, Error: "FFmpeg süreci başlatılamadı.");
		}
		try
		{
			proc.PriorityClass = ProcessPriorityClass.BelowNormal;
		}
		catch
		{
		}
		_ffmpegProcess = proc;
		proc.BeginErrorReadLine();
		string firstSeg = Path.Combine(_bufferDir, "replay_000." + ext);
		for (int i = 0; i < 18; i++)
		{
			await Task.Delay(100).ConfigureAwait(continueOnCapturedContext: false);
			if (proc.HasExited)
			{
				string msg;
				lock (stderr)
				{
					msg = stderr.ToString().Trim();
				}
				await CleanupLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
				AppLogger.Error($"InstantReplay backend {backend} exited early: {ExtractConciseError(msg)}");
				return (Ok: false, Error: msg);
			}
			if (i >= 4 && File.Exists(firstSeg) && new FileInfo(firstSeg).Length > 1024)
			{
				break;
			}
		}
		startupComplete = true;
		if (proc.HasExited)
		{
			string msg;
			lock (stderr)
			{
				msg = stderr.ToString().Trim();
			}
			await CleanupLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
			return (Ok: false, Error: msg);
		}
		return (Ok: true, Error: string.Empty);
	}

	internal static bool ShouldAllowRestart(int consecutiveRestarts, double uptimeSeconds, out int nextRestartCount)
	{
		int baseCount = (uptimeSeconds >= 30.0) ? 0 : consecutiveRestarts;
		if (baseCount < 2)
		{
			nextRestartCount = baseCount + 1;
			return true;
		}
		nextRestartCount = baseCount;
		return false;
	}

	private static Rectangle ClampAndNormalizeEvenRectangle(Rectangle rect)
	{
		Rectangle virtualBounds = SystemInformation.VirtualScreen;
		Rectangle clamped = Rectangle.Intersect(rect, virtualBounds);
		if (clamped.Width < 2 || clamped.Height < 2)
		{
			return Win32.NormalizeEvenRectangle(rect);
		}
		return Win32.NormalizeEvenRectangle(clamped);
	}

	private static string ExtractConciseError(string stderr)
	{
		if (string.IsNullOrWhiteSpace(stderr))
		{
			return string.Empty;
		}
		string[] lines = stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		return (lines.Length == 0) ? string.Empty : lines[^1];
	}

	private string BuildReplayArguments(CaptureBackend backend, Rectangle rect, string encoder, int wrapCount, AppSettings settings, string segmentPattern)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("-y -stdin -hide_banner -loglevel error ");
		bool flag = (uint)backend <= 1u;
		if (flag && EncoderDetector.TryGetMonitorLocalRect(rect, out int outputIndex, out Rectangle localRect))
		{
			stringBuilder.Append("-filter_threads 1 -filter_complex_threads 1 ");
			int firstAudioInputIndex = 0;
			RecordingEngine.AppendAudioInputs(stringBuilder, _audioService);
			int captureCursor = (settings.CaptureCursor ? 1 : 0);
			string value = FormattableString.Invariant($"ddagrab=output_idx={outputIndex}:framerate={settings.FrameRate}:draw_mouse={captureCursor}:offset_x={localRect.X}:offset_y={localRect.Y}:video_size={localRect.Width}x{localRect.Height}:dup_frames=1");
			if (backend == CaptureBackend.DdaZeroCopy)
			{
				stringBuilder.Append("-filter_complex \"").Append(value).Append("[v]\" ");
			}
			else
			{
				stringBuilder.Append("-filter_complex \"").Append(value).Append(",hwdownload,format=bgra[v]\" ");
			}
			stringBuilder.Append("-map \"[v]\" ");
			RecordingEngine.AppendAudioMappings(stringBuilder, _audioService, firstAudioInputIndex);
			stringBuilder.Append(EncoderDetector.BuildVideoEncoderArgs(encoder, settings.Quality, settings.FrameRate, forReplaySegment: true, backend == CaptureBackend.DdaZeroCopy, settings.EncoderPreset));
			stringBuilder.Append(' ');
		}
		else
		{
			int firstAudioInputIndex = 1;
			stringBuilder.Append(FormattableString.Invariant($"-f gdigrab -probesize 32M -framerate {settings.FrameRate} -draw_mouse {(settings.CaptureCursor ? 1 : 0)} -offset_x {rect.X} -offset_y {rect.Y} -video_size {rect.Width}x{rect.Height} -i desktop "));
			RecordingEngine.AppendAudioInputs(stringBuilder, _audioService);
			stringBuilder.Append("-map 0:v:0 ");
			RecordingEngine.AppendAudioMappings(stringBuilder, _audioService, firstAudioInputIndex);
			stringBuilder.Append(EncoderDetector.BuildVideoEncoderArgs(encoder, settings.Quality, settings.FrameRate, forReplaySegment: true, zeroCopyD3d11: false, settings.EncoderPreset));
			stringBuilder.Append(' ');
		}
		RecordingEngine.AppendAudioEncodingArgs(stringBuilder, _audioService, settings.AudioBitrateKbps);
		string value2 = (_useMkvSegments ? "matroska" : "mpegts");
		stringBuilder.Append(FormattableString.Invariant($"-f segment -segment_time {2} -segment_wrap {wrapCount} -reset_timestamps 1 -segment_format {value2} \"{segmentPattern}\""));
		return stringBuilder.ToString();
	}

	internal static List<FileInfo> SelectOrderedReplaySegments(IEnumerable<FileInfo> files, int maxSegments)
	{
		List<FileInfo> ordered = files
			.Where((FileInfo f) => f.Exists && f.Length > 0)
			.OrderBy((FileInfo f) => f.LastWriteTimeUtc)
			.ThenBy((FileInfo f) => ParseSegmentIndex(f.Name))
			.ToList();
		if (ordered.Count == 0)
		{
			return ordered;
		}
		List<FileInfo> completed = ((ordered.Count > 1) ? ordered.Take(ordered.Count - 1).ToList() : ordered);
		return completed.TakeLast(Math.Max(1, maxSegments)).ToList();
	}

	private static int ParseSegmentIndex(string fileName)
	{
		Match match = SegmentIndexRegex().Match(fileName);
		return (match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx)) ? idx : 0;
	}

	public async Task<ReplaySaveResult?> SaveReplayAsync(AppSettings settings, string? activeAppName = null)
	{
		string ffmpegPath = FfmpegLocator.FindFfmpeg();
		if (!File.Exists(ffmpegPath))
		{
			return null;
		}
		Stopwatch sw = Stopwatch.StartNew();
		string snapshotDir = Path.Combine(Path.GetTempPath(), "QuickCap", $"snap_{Guid.NewGuid():N}");
		Directory.CreateDirectory(snapshotDir);
		try
		{
			bool useMkv;
			bool hasAudio;
			int durationSeconds;
			string ext;
			StringBuilder concatLines = new StringBuilder();
			int idx = 0;
			await _opLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
			try
			{
				if (!IsRunning || string.IsNullOrEmpty(_bufferDir) || !Directory.Exists(_bufferDir))
				{
					return null;
				}
				useMkv = _useMkvSegments;
				hasAudio = _hasAudio;
				durationSeconds = _durationSeconds;
				ext = (useMkv ? "mkv" : "ts");
				int count = Math.Max(1, durationSeconds / 2);
				List<FileInfo> list2 = SelectOrderedReplaySegments(new DirectoryInfo(_bufferDir).GetFiles("replay_*." + ext), count);
				if (list2.Count == 0)
				{
					return null;
				}
				foreach (FileInfo item in list2)
				{
					string snapFile = Path.Combine(snapshotDir, $"part_{idx:D3}.{ext}");
					try
					{
						using FileStream src = new FileStream(item.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
						using FileStream dst = new FileStream(snapFile, FileMode.Create, FileAccess.Write, FileShare.None);
						await src.CopyToAsync(dst).ConfigureAwait(continueOnCapturedContext: false);
						concatLines.Append("file '").Append(snapFile.Replace("'", "'\\''")).AppendLine("'");
						idx++;
					}
					catch
					{
					}
				}
			}
			finally
			{
				_opLock.Release();
			}
			if (idx == 0)
			{
				return null;
			}
			string listPath = Path.Combine(snapshotDir, "concat.txt");
			await File.WriteAllTextAsync(listPath, concatLines.ToString()).ConfigureAwait(continueOnCapturedContext: false);
			string text = settings.ResolveOutputSubfolder(activeAppName);
			Directory.CreateDirectory(text);
			string value = ((settings.OrganizeByActiveApp && !string.IsNullOrWhiteSpace(activeAppName)) ? ("_" + activeAppName) : string.Empty);
			string outputPath = Path.Combine(text, $"QuickCap_Replay{value}_{DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)}.mp4");
			string value2 = ((!useMkv && hasAudio) ? "-bsf:a aac_adtstoasc " : string.Empty);
			using Process proc = new Process
			{
				StartInfo = new ProcessStartInfo
				{
					FileName = ffmpegPath,
					Arguments = $"-y -hide_banner -loglevel error -fflags +genpts -f concat -safe 0 -i \"{listPath}\" -map 0 -c copy {value2}-movflags +faststart \"{outputPath}\"",
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardError = true,
					RedirectStandardOutput = true
				}
			};
			if (!proc.Start())
			{
				return null;
			}
			using CancellationTokenSource timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(60.0));
			try
			{
				Task<string> stdoutTask = proc.StandardOutput.ReadToEndAsync(timeoutCts.Token);
				Task<string> stderrTask = proc.StandardError.ReadToEndAsync(timeoutCts.Token);
				await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
				string concatErr = await stderrTask.ConfigureAwait(continueOnCapturedContext: false);
				await stdoutTask.ConfigureAwait(continueOnCapturedContext: false);
				sw.Stop();
				if (proc.ExitCode == 0 && File.Exists(outputPath))
				{
					int num = Math.Min(durationSeconds, idx * 2);
					AppLogger.Info($"InstantReplay saved: {outputPath} (~{num}s, {idx} segs in {sw.ElapsedMilliseconds}ms)");
					return new ReplaySaveResult(outputPath, num, sw.ElapsedMilliseconds);
				}
				if (!string.IsNullOrWhiteSpace(concatErr))
				{
					AppLogger.Error("InstantReplay save concat failed: " + ExtractConciseError(concatErr));
				}
				return null;
			}
			catch (OperationCanceledException)
			{
				try
				{
					proc.Kill(entireProcessTree: true);
				}
				catch
				{
				}
				AppLogger.Error("InstantReplay save timed out.");
				return null;
			}
		}
		finally
		{
			try
			{
				if (Directory.Exists(snapshotDir))
				{
					Directory.Delete(snapshotDir, recursive: true);
				}
			}
			catch
			{
			}
		}
	}

	public async Task StopAsync()
	{
		await _opLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			_stoppingIntentionally = true;
			await CleanupLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
			RunningStateChanged?.Invoke(obj: false);
		}
		finally
		{
			_opLock.Release();
		}
	}

	private async Task CleanupLockedAsync()
	{
		Process? proc = _ffmpegProcess;
		_ffmpegProcess = null;
		AudioCaptureService? audio = _audioService;
		_audioService = null;
		if (proc != null)
		{
			try
			{
				if (!proc.HasExited)
				{
					await proc.StandardInput.WriteAsync("q").ConfigureAwait(continueOnCapturedContext: false);
					await proc.StandardInput.FlushAsync().ConfigureAwait(continueOnCapturedContext: false);
					proc.StandardInput.Close();
				}
			}
			catch
			{
			}
		}
		if (audio != null)
		{
			await audio.StopAsync().ConfigureAwait(continueOnCapturedContext: false);
			audio.Dispose();
		}
		if (proc != null)
		{
			try
			{
				if (!proc.HasExited)
				{
					using CancellationTokenSource timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(5.0));
					try
					{
						await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
					}
					catch (OperationCanceledException)
					{
						try
						{
							proc.Kill(entireProcessTree: true);
						}
						catch
						{
						}
					}
				}
			}
			catch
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
			}
			finally
			{
				proc.Dispose();
			}
		}
		if (string.IsNullOrEmpty(_bufferDir))
		{
			return;
		}
		try
		{
			if (Directory.Exists(_bufferDir))
			{
				Directory.Delete(_bufferDir, recursive: true);
			}
		}
		catch
		{
		}
		_bufferDir = string.Empty;
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		_stoppingIntentionally = true;
		bool lockTaken = false;
		try
		{
			lockTaken = _opLock.Wait(TimeSpan.FromSeconds(2.0));
			if (lockTaken)
			{
				CleanupLockedAsync().GetAwaiter().GetResult();
			}
			else
			{
				Process? proc = Interlocked.Exchange(ref _ffmpegProcess, null);
				if (proc != null)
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
					finally
					{
						proc.Dispose();
					}
				}
				AudioCaptureService? audio = Interlocked.Exchange(ref _audioService, null);
				audio?.Dispose();
			}
		}
		catch
		{
		}
		finally
		{
			if (lockTaken)
			{
				_opLock.Release();
				_opLock.Dispose();
			}
		}
	}
}
