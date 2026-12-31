using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Native;

namespace QuickCap.Services;

public sealed class RecordingEngine : IDisposable
{
	private readonly EncoderDetector _encoderDetector;

	private readonly List<string> _segments = new List<string>();

	private readonly Stopwatch _elapsedStopwatch = new Stopwatch();

	private readonly SemaphoreSlim _opLock = new SemaphoreSlim(1, 1);

	private readonly object _stopTaskSync = new object();

	private Task<string?>? _inFlightStopTask;

	private Process? _ffmpegProcess;

	private AudioCaptureService? _audioService;

	private StringBuilder _lastStderr = new StringBuilder();

	private string _sessionTempDir = string.Empty;

	private CaptureMode _activeMode;

	private Rectangle _activeRect;

	private AppSettings? _activeSettings;

	private string _activeEncoder = "libx264";

	private string? _activeAppName;

	private CaptureBackend? _preferredPrimaryBackend;

	private bool _micMuted;

	private volatile bool _stoppingSegment;

	private volatile bool _disposed;

	public RecordingState State { get; private set; }

	public CaptureMode ActiveMode => _activeMode;

	public TimeSpan Elapsed => _elapsedStopwatch.Elapsed;

	/// <summary>Configured auto-stop limit in seconds for the active session (0 = unlimited).</summary>
	public int AutoStopSeconds => _activeSettings?.AutoStopSeconds ?? 0;

	/// <summary>Time left before auto-stop, or null when the session is unlimited.</summary>
	public TimeSpan? Remaining => RecordingTimerService.GetRemaining(Elapsed, AutoStopSeconds);

	/// <summary>True while recording and the configured auto-stop duration has been reached.</summary>
	public bool IsAutoStopDue => State == RecordingState.Recording && RecordingTimerService.IsExpired(Elapsed, AutoStopSeconds);

	public string? LastOutputPath { get; private set; }

	public string LastErrorDetail => _lastStderr.ToString().Trim();

	public bool IsMicMuted
	{
		get
		{
			return _micMuted;
		}
		set
		{
			_micMuted = value;
			if (_audioService != null)
			{
				_audioService.IsMicMuted = value;
			}
			MicMuteChanged?.Invoke(value);
		}
	}

	public event Action<RecordingState>? StateChanged;

	public event Action<bool>? MicMuteChanged;

	public event Action<string>? RecordingCompleted;

	public event Action<string>? ErrorOccurred;

	public RecordingEngine(EncoderDetector encoderDetector)
	{
		_encoderDetector = encoderDetector;
	}

	public static string CaptureRegionScreenshot(Rectangle region, AppSettings settings, string? activeAppName = null)
	{
		return CaptureRegionScreenshot(region, settings, activeAppName, out _);
	}

	public static string CaptureRegionScreenshot(Rectangle region, AppSettings settings, string? activeAppName, out bool copiedToClipboard)
	{
		string text = settings.ResolveOutputSubfolder(activeAppName);
		Directory.CreateDirectory(text);
		Rectangle virtualBounds = SystemInformation.VirtualScreen;
		Rectangle clamped = Rectangle.Intersect(region, virtualBounds);
		if (clamped.Width <= 0 || clamped.Height <= 0)
		{
			clamped = new Rectangle(region.X, region.Y, Math.Max(1, region.Width), Math.Max(1, region.Height));
		}
		int width = Math.Max(1, clamped.Width);
		int height = Math.Max(1, clamped.Height);
		using Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.CopyFromScreen(clamped.X, clamped.Y, 0, 0, new Size(width, height), CopyPixelOperation.SourceCopy);
		}
		string value = (string.IsNullOrWhiteSpace(activeAppName) ? "Shot" : ("Shot_" + activeAppName));
		string path = $"QuickCap_{value}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png";
		string text2 = Path.Combine(text, path);
		bitmap.Save(text2, ImageFormat.Png);
		copiedToClipboard = TryCopyImageToClipboardSta(bitmap);
		return text2;
	}

	private static bool TryCopyImageToClipboardSta(Bitmap bitmap)
	{
		if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
		{
			try
			{
				using Bitmap copy = new Bitmap(bitmap);
				Clipboard.SetDataObject(copy, copy: true);
				return true;
			}
			catch (Exception ex)
			{
				AppLogger.Error("Clipboard copy failed on STA thread", ex);
				return false;
			}
		}
		bool ok = false;
		try
		{
			using Bitmap threadCopy = new Bitmap(bitmap);
			Thread staThread = new Thread(() =>
			{
				try
				{
					Clipboard.SetDataObject(threadCopy, copy: true);
					ok = true;
				}
				catch (Exception ex)
				{
					AppLogger.Error("Clipboard copy failed on spawned STA thread", ex);
				}
			});
			staThread.SetApartmentState(ApartmentState.STA);
			staThread.IsBackground = true;
			staThread.Start();
			staThread.Join(TimeSpan.FromSeconds(2.0));
		}
		catch (Exception ex)
		{
			AppLogger.Error("Clipboard STA thread launch failed", ex);
		}
		return ok;
	}

	public async Task<bool> StartAsync(CaptureMode mode, Rectangle captureRect, AppSettings settings, string? activeAppName = null)
	{
		await _opLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (State != RecordingState.Idle)
			{
				return false;
			}
			string text = FfmpegLocator.FindFfmpeg();
			if (!File.Exists(text))
			{
				ErrorOccurred?.Invoke("FFmpeg bulunamadı! Lütfen ffmpeg\\ffmpeg.exe dosyasını kontrol edin.");
				return false;
			}
			_activeMode = mode;
			_activeRect = ClampAndNormalizeEvenRectangle(captureRect);
			_activeSettings = settings.Clone();
			_activeEncoder = _encoderDetector.ResolveEncoder(settings.PreferredEncoder, settings.VideoCodec);
			_activeAppName = activeAppName;
			_segments.Clear();
			_elapsedStopwatch.Reset();
			_sessionTempDir = Path.Combine(Path.GetTempPath(), "QuickCap", $"rec_{Guid.NewGuid():N}");
			Directory.CreateDirectory(_sessionTempDir);
			if (!(await StartSegmentWithFallbackLockedAsync(text).ConfigureAwait(continueOnCapturedContext: false)))
			{
				CleanupTempDir();
				return false;
			}
			_elapsedStopwatch.Start();
			SetState(RecordingState.Recording);
			return true;
		}
		finally
		{
			_opLock.Release();
		}
	}

	public async Task PauseAsync()
	{
		await _opLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (State == RecordingState.Recording)
			{
				_elapsedStopwatch.Stop();
				await StopCurrentSegmentLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
				SetState(RecordingState.Paused);
			}
		}
		finally
		{
			_opLock.Release();
		}
	}

	public async Task ResumeAsync()
	{
		await _opLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (State == RecordingState.Paused && _activeSettings != null)
			{
				string ffmpegPath = FfmpegLocator.FindFfmpeg();
				if (!(await StartSegmentWithFallbackLockedAsync(ffmpegPath).ConfigureAwait(continueOnCapturedContext: false)))
				{
					ErrorOccurred?.Invoke("Kayıt devam ettirilemedi.");
					return;
				}
				_elapsedStopwatch.Start();
				SetState(RecordingState.Recording);
			}
		}
		finally
		{
			_opLock.Release();
		}
	}

	public Task<string?> StopAsync()
	{
		lock (_stopTaskSync)
		{
			if (_inFlightStopTask != null && !_inFlightStopTask.IsCompleted)
			{
				return _inFlightStopTask;
			}
			_inFlightStopTask = StopCoreAsync();
			return _inFlightStopTask;
		}
	}

	private async Task<string?> StopCoreAsync()
	{
		await _opLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (State != RecordingState.Recording && State != RecordingState.Paused)
			{
				return null;
			}
			_elapsedStopwatch.Stop();
			SetState(RecordingState.Finalizing);
			await StopCurrentSegmentLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
			List<string> list = _segments.Where((string f) => File.Exists(f) && new FileInfo(f).Length > 256).ToList();
			string? text = null;
			if (list.Count > 0 && _activeSettings != null)
			{
				text = await FinalizeOutputAsync(list, _activeSettings).ConfigureAwait(continueOnCapturedContext: false);
			}
			CleanupTempDir();
			_segments.Clear();
			_elapsedStopwatch.Reset();
			SetState(RecordingState.Idle);
			if (!string.IsNullOrEmpty(text))
			{
				LastOutputPath = text;
				RecordingCompleted?.Invoke(text);
			}
			else
			{
				string text2 = ExtractConciseError(_lastStderr.ToString());
				ErrorOccurred?.Invoke(string.IsNullOrEmpty(text2) ? "Kayıt dosyası oluşturulamadı." : ("Kayıt dosyası oluşturulamadı: " + text2));
			}
			return text;
		}
		catch (Exception ex)
		{
			CleanupTempDir();
			SetState(RecordingState.Idle);
			ErrorOccurred?.Invoke("Kayıt sonlandırma hatası: " + ex.Message);
			return null;
		}
		finally
		{
			_opLock.Release();
		}
	}

	private async Task<bool> StartSegmentWithFallbackLockedAsync(string ffmpegPath)
	{
		bool isPrimaryMonitor = EncoderDetector.TryGetMonitorLocalRect(_activeRect, out int outputIndex, out _) && outputIndex == 0;
		List<CaptureBackend> list = _encoderDetector.ResolveCaptureFallbackOrder(_activeRect, _activeEncoder).ToList();
		if (isPrimaryMonitor && _preferredPrimaryBackend.HasValue && list.Contains(_preferredPrimaryBackend.Value))
		{
			list.Remove(_preferredPrimaryBackend.Value);
			list.Insert(0, _preferredPrimaryBackend.Value);
		}
		string stderr = string.Empty;
		foreach (CaptureBackend backend in list)
		{
			var (flag, text) = await TryStartSegmentLockedAsync(ffmpegPath, backend).ConfigureAwait(continueOnCapturedContext: false);
			if (flag)
			{
				if (isPrimaryMonitor)
				{
					_preferredPrimaryBackend = backend;
				}
				return true;
			}
			stderr = text;
		}
		string text2 = ExtractConciseError(stderr);
		ErrorOccurred?.Invoke(string.IsNullOrEmpty(text2) ? "FFmpeg kayıt başlatılamadı." : ("FFmpeg kayıt hatası: " + text2));
		return false;
	}

	private async Task<(bool Ok, string Error)> TryStartSegmentLockedAsync(string ffmpegPath, CaptureBackend backend)
	{
		if (_activeSettings == null)
		{
			return (Ok: false, Error: string.Empty);
		}
		_lastStderr = new StringBuilder();
		_stoppingSegment = false;
		bool flag = _activeMode == CaptureMode.QuickGif;
		int fps = (flag ? _activeSettings.GifFrameRate : _activeSettings.FrameRate);
		bool num = !flag && (_activeSettings.RecordSystemAudio || _activeSettings.RecordMicrophone);
		AudioCaptureService? audioSvc = null;
		if (num)
		{
			audioSvc = new AudioCaptureService(_activeSettings.RecordSystemAudio, _activeSettings.RecordMicrophone, _activeSettings.SystemAudioDeviceId, _activeSettings.MicrophoneDeviceId, _micMuted, _activeSettings.SystemAudioGainPercent, _activeSettings.MicrophoneGainPercent, _activeSettings.EnableMicNoiseGate, _activeSettings.MicNoiseGateThresholdDb, _activeSettings.EnableMultiTrackAudio);
			if (audioSvc.HasActiveSources)
			{
				audioSvc.Start();
				_audioService = audioSvc;
			}
			else
			{
				audioSvc.Dispose();
				audioSvc = null;
			}
		}
		string segmentPath = Path.Combine(_sessionTempDir, $"seg_{_segments.Count:D3}.mp4");
		string arguments = BuildSegmentArguments(backend, fps, audioSvc, segmentPath);
		Process process = new Process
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
		StringBuilder stderr = _lastStderr;
		process.ErrorDataReceived += (object _, DataReceivedEventArgs e) =>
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
		process.Exited += (object? _, EventArgs _) =>
		{
			if (startupComplete && !_stoppingSegment && !_disposed)
			{
				string stderr2;
				lock (stderr)
				{
					stderr2 = stderr.ToString();
				}
				string concise = ExtractConciseError(stderr2);
				_ = Task.Run(() => HandleUnexpectedExitAsync(process, concise));
			}
		};
		if (!process.Start())
		{
			process.Dispose();
			await DisposeAudioLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
			return (Ok: false, Error: "FFmpeg süreci başlatılamadı.");
		}
		_ffmpegProcess = process;
		process.BeginErrorReadLine();
		for (int i = 0; i < 16; i++)
		{
			await Task.Delay(100).ConfigureAwait(continueOnCapturedContext: false);
			if (process.HasExited)
			{
				if (_ffmpegProcess == process)
				{
					_ffmpegProcess = null;
				}
				await DisposeAudioLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
				string text;
				lock (stderr)
				{
					text = stderr.ToString();
				}
				process.Dispose();
				AppLogger.Error($"Recording backend {backend} failed: {ExtractConciseError(text)}");
				return (Ok: false, Error: text);
			}
			if (i >= 4 && File.Exists(segmentPath) && new FileInfo(segmentPath).Length > 1024)
			{
				break;
			}
		}
		startupComplete = true;
		if (process.HasExited)
		{
			if (_ffmpegProcess == process)
			{
				_ffmpegProcess = null;
			}
			await DisposeAudioLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
			string text;
			lock (stderr)
			{
				text = stderr.ToString();
			}
			process.Dispose();
			return (Ok: false, Error: text);
		}
		AppLogger.Info($"Recording started: backend={backend}, encoder={_activeEncoder}, rect={_activeRect}, fps={fps}, multiTrack={audioSvc?.IsMultiTrackActive ?? false}");
		_segments.Add(segmentPath);
		return (Ok: true, Error: string.Empty);
	}

	private async Task HandleUnexpectedExitAsync(Process crashedProcess, string conciseError)
	{
		await _opLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (_stoppingSegment || _disposed || _ffmpegProcess != crashedProcess)
			{
				return;
			}
			_ffmpegProcess = null;
			_elapsedStopwatch.Stop();
			_elapsedStopwatch.Reset();
			await DisposeAudioLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
			try
			{
				crashedProcess.Dispose();
			}
			catch
			{
			}
			CleanupTempDir();
			_segments.Clear();
			SetState(RecordingState.Idle);
			AppLogger.Error("Recording FFmpeg exited unexpectedly: " + conciseError);
			ErrorOccurred?.Invoke(string.IsNullOrEmpty(conciseError) ? "Kayıt beklenmedik şekilde durdu." : ("Kayıt beklenmedik şekilde durdu: " + conciseError));
		}
		finally
		{
			_opLock.Release();
		}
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

	private string BuildSegmentArguments(CaptureBackend backend, int fps, AudioCaptureService? audioSvc, string segmentPath)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("-y -stdin -hide_banner -loglevel error ");
		bool flag = (uint)backend <= 1u;
		if (flag && EncoderDetector.TryGetMonitorLocalRect(_activeRect, out int outputIndex, out Rectangle localRect))
		{
			stringBuilder.Append("-filter_threads 1 -filter_complex_threads 1 ");
			int firstAudioInputIndex = 0;
			AppendAudioInputs(stringBuilder, audioSvc);
			int captureCursor = (_activeSettings!.CaptureCursor ? 1 : 0);
			string value = FormattableString.Invariant($"ddagrab=output_idx={outputIndex}:framerate={fps}:draw_mouse={captureCursor}:offset_x={localRect.X}:offset_y={localRect.Y}:video_size={localRect.Width}x{localRect.Height}:dup_frames=1");
			if (backend == CaptureBackend.DdaZeroCopy)
			{
				stringBuilder.Append("-filter_complex \"").Append(value).Append("[v]\" ");
			}
			else
			{
				stringBuilder.Append("-filter_complex \"").Append(value).Append(",hwdownload,format=bgra[v]\" ");
			}
			stringBuilder.Append("-map \"[v]\" ");
			AppendAudioMappings(stringBuilder, audioSvc, firstAudioInputIndex);
			stringBuilder.Append(EncoderDetector.BuildVideoEncoderArgs(_activeEncoder, _activeSettings.Quality, fps, forReplaySegment: false, backend == CaptureBackend.DdaZeroCopy, _activeSettings.EncoderPreset));
			stringBuilder.Append(' ');
		}
		else
		{
			int firstAudioInputIndex = 1;
			stringBuilder.Append(FormattableString.Invariant($"-f gdigrab -probesize 32M -framerate {fps} -draw_mouse {(_activeSettings!.CaptureCursor ? 1 : 0)} -offset_x {_activeRect.X} -offset_y {_activeRect.Y} -video_size {_activeRect.Width}x{_activeRect.Height} -i desktop "));
			AppendAudioInputs(stringBuilder, audioSvc);
			stringBuilder.Append("-map 0:v:0 ");
			AppendAudioMappings(stringBuilder, audioSvc, firstAudioInputIndex);
			stringBuilder.Append(EncoderDetector.BuildVideoEncoderArgs(_activeEncoder, _activeSettings.Quality, fps, forReplaySegment: false, zeroCopyD3d11: false, _activeSettings.EncoderPreset));
			stringBuilder.Append(' ');
		}
		AppendAudioEncodingArgs(stringBuilder, audioSvc, _activeSettings.AudioBitrateKbps);
		stringBuilder.Append("-movflags +faststart \"").Append(segmentPath).Append('"');
		return stringBuilder.ToString();
	}

	internal static void AppendAudioInputs(StringBuilder args, AudioCaptureService? audioSvc)
	{
		if (audioSvc != null)
		{
			StringBuilder stringBuilder = args;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(25, 3, stringBuilder);
			handler.AppendLiteral("-f s16le -ar ");
			handler.AppendFormatted(48000);
			handler.AppendLiteral(" -ac ");
			handler.AppendFormatted(2);
			handler.AppendLiteral(" -i \"");
			handler.AppendFormatted(audioSvc.FfmpegPipePath);
			handler.AppendLiteral("\" ");
			stringBuilder2.Append(ref handler);
			if (audioSvc.IsMultiTrackActive && audioSvc.SystemTrackPipePath != null && audioSvc.MicTrackPipePath != null)
			{
				stringBuilder = args;
				StringBuilder stringBuilder3 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(25, 3, stringBuilder);
				handler.AppendLiteral("-f s16le -ar ");
				handler.AppendFormatted(48000);
				handler.AppendLiteral(" -ac ");
				handler.AppendFormatted(2);
				handler.AppendLiteral(" -i \"");
				handler.AppendFormatted(audioSvc.SystemTrackPipePath);
				handler.AppendLiteral("\" ");
				stringBuilder3.Append(ref handler);
				stringBuilder = args;
				StringBuilder stringBuilder4 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(25, 3, stringBuilder);
				handler.AppendLiteral("-f s16le -ar ");
				handler.AppendFormatted(48000);
				handler.AppendLiteral(" -ac ");
				handler.AppendFormatted(2);
				handler.AppendLiteral(" -i \"");
				handler.AppendFormatted(audioSvc.MicTrackPipePath);
				handler.AppendLiteral("\" ");
				stringBuilder4.Append(ref handler);
			}
		}
	}

	internal static void AppendAudioMappings(StringBuilder args, AudioCaptureService? audioSvc, int firstAudioInputIndex)
	{
		if (audioSvc != null)
		{
			StringBuilder stringBuilder = args;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder);
			handler.AppendLiteral("-map ");
			handler.AppendFormatted(firstAudioInputIndex);
			handler.AppendLiteral(":a:0 ");
			stringBuilder2.Append(ref handler);
			if (audioSvc.IsMultiTrackActive)
			{
				stringBuilder = args;
				StringBuilder stringBuilder3 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder);
				handler.AppendLiteral("-map ");
				handler.AppendFormatted(firstAudioInputIndex + 1);
				handler.AppendLiteral(":a:0 ");
				stringBuilder3.Append(ref handler);
				stringBuilder = args;
				StringBuilder stringBuilder4 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder);
				handler.AppendLiteral("-map ");
				handler.AppendFormatted(firstAudioInputIndex + 2);
				handler.AppendLiteral(":a:0 ");
				stringBuilder4.Append(ref handler);
			}
		}
	}

	internal static void AppendAudioEncodingArgs(StringBuilder args, AudioCaptureService? audioSvc, int bitrateKbps)
	{
		if (audioSvc != null)
		{
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(16, 1, args);
			handler.AppendLiteral("-c:a aac -b:a ");
			handler.AppendFormatted(bitrateKbps);
			handler.AppendLiteral("k ");
			args.Append(ref handler);
			if (audioSvc.IsMultiTrackActive)
			{
				args.Append("-metadata:s:a:0 title=\"Mix (Sistem + Mikrofon)\" ");
				args.Append("-metadata:s:a:1 title=\"Sistem Sesi\" ");
				args.Append("-metadata:s:a:2 title=\"Mikrofon\" ");
			}
		}
	}

	private async Task DisposeAudioLockedAsync()
	{
		AudioCaptureService? audio = _audioService;
		_audioService = null;
		if (audio != null)
		{
			await audio.StopAsync().ConfigureAwait(continueOnCapturedContext: false);
			audio.Dispose();
		}
	}

	private async Task StopCurrentSegmentLockedAsync()
	{
		_stoppingSegment = true;
		Process? proc = _ffmpegProcess;
		_ffmpegProcess = null;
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
		await DisposeAudioLockedAsync().ConfigureAwait(continueOnCapturedContext: false);
		if (proc == null)
		{
			return;
		}
		try
		{
			if (!proc.HasExited)
			{
				using CancellationTokenSource timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(8.0));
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

	private async Task<string?> FinalizeOutputAsync(List<string> segments, AppSettings settings)
	{
		string ffmpegPath = FfmpegLocator.FindFfmpeg();
		string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
		string outDir = settings.ResolveOutputSubfolder(_activeAppName);
		Directory.CreateDirectory(outDir);
		string value = ((settings.OrganizeByActiveApp && !string.IsNullOrWhiteSpace(_activeAppName)) ? ("_" + _activeAppName) : string.Empty);
		string prefix = _activeMode switch
		{
			CaptureMode.QuickGif => "QuickCap_GIF", 
			CaptureMode.Region => "QuickCap_Region", 
			CaptureMode.Window => "QuickCap_Window", 
			_ => "QuickCap_Screen", 
		};
		string mergedVideoPath;
		if (segments.Count == 1)
		{
			mergedVideoPath = segments[0];
		}
		else
		{
			mergedVideoPath = Path.Combine(_sessionTempDir, "merged.mp4");
			string concatListPath = Path.Combine(_sessionTempDir, "concat.txt");
			StringBuilder stringBuilder = new StringBuilder();
			foreach (string segment in segments)
			{
				stringBuilder.Append("file '").Append(segment.Replace("'", "'\\''")).AppendLine("'");
			}
			await File.WriteAllTextAsync(concatListPath, stringBuilder.ToString()).ConfigureAwait(continueOnCapturedContext: false);
			var (concatOk, concatErr) = await RunFfmpegSimpleAsync(ffmpegPath, $"-y -hide_banner -loglevel error -fflags +genpts -f concat -safe 0 -i \"{concatListPath}\" -map 0 -c copy -movflags +faststart \"{mergedVideoPath}\"").ConfigureAwait(continueOnCapturedContext: false);
			if (!concatOk || !File.Exists(mergedVideoPath))
			{
				AppLogger.Error($"Segment concat failed ({segments.Count} parts): {ExtractConciseError(concatErr)}");
				string? firstSaved = null;
				for (int i = 0; i < segments.Count; i++)
				{
					string partDest = Path.Combine(outDir, $"{prefix}{value}_{stamp}_part{i + 1:D2}.mp4");
					File.Move(segments[i], partDest, overwrite: true);
					firstSaved ??= partDest;
				}
				ErrorOccurred?.Invoke($"Bölümler birleştirilemedi; {segments.Count} parça ayrı kaydedildi.");
				return firstSaved;
			}
		}
		if (_activeMode == CaptureMode.QuickGif)
		{
			string gifPath = Path.Combine(outDir, $"{prefix}{value}_{stamp}.gif");
			int gifFrameRate = settings.GifFrameRate;
			int gifMaxWidth = settings.GifMaxWidth;
			string vf = FormattableString.Invariant($"fps={gifFrameRate},scale='min({gifMaxWidth},iw)':-1:flags=lanczos,split[s0][s1];[s0]palettegen=stats_mode=diff[p];[s1][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle");
			var (gifOk, gifErr) = await RunFfmpegSimpleAsync(ffmpegPath, $"-y -hide_banner -loglevel error -i \"{mergedVideoPath}\" -vf \"{vf}\" -loop 0 \"{gifPath}\"").ConfigureAwait(continueOnCapturedContext: false);
			if (!gifOk && !string.IsNullOrWhiteSpace(gifErr))
			{
				_lastStderr.AppendLine(gifErr);
			}
			return (gifOk && File.Exists(gifPath)) ? gifPath : null;
		}
		string text = Path.Combine(outDir, $"{prefix}{value}_{stamp}.mp4");
		File.Move(mergedVideoPath, text, overwrite: true);
		return text;
	}

	private static string ExtractConciseError(string stderr)
	{
		if (string.IsNullOrWhiteSpace(stderr))
		{
			return string.Empty;
		}
		string[] array = stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (array.Length == 0)
		{
			return string.Empty;
		}
		return array[^1];
	}

	private static async Task<(bool Ok, string Stderr)> RunFfmpegSimpleAsync(string ffmpegPath, string arguments)
	{
		using Process proc = new Process
		{
			StartInfo = new ProcessStartInfo
			{
				FileName = ffmpegPath,
				Arguments = arguments,
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardError = true,
				RedirectStandardOutput = true
			}
		};
		if (!proc.Start())
		{
			return (false, "FFmpeg başlatılamadı.");
		}
		using CancellationTokenSource timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(2.0));
		try
		{
			Task<string> stdoutTask = proc.StandardOutput.ReadToEndAsync(timeoutCts.Token);
			Task<string> stderrTask = proc.StandardError.ReadToEndAsync(timeoutCts.Token);
			await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
			string stderr = await stderrTask.ConfigureAwait(continueOnCapturedContext: false);
			await stdoutTask.ConfigureAwait(continueOnCapturedContext: false);
			return (proc.ExitCode == 0, stderr);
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
			return (false, "FFmpeg işlemi zaman aşımına uğradı.");
		}
	}

	private void SetState(RecordingState newState)
	{
		State = newState;
		StateChanged?.Invoke(newState);
	}

	private void CleanupTempDir()
	{
		if (string.IsNullOrEmpty(_sessionTempDir))
		{
			return;
		}
		try
		{
			if (Directory.Exists(_sessionTempDir))
			{
				Directory.Delete(_sessionTempDir, recursive: true);
			}
		}
		catch
		{
		}
		_sessionTempDir = string.Empty;
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		_stoppingSegment = true;
		bool lockTaken = false;
		try
		{
			lockTaken = _opLock.Wait(TimeSpan.FromSeconds(2.0));
			if (lockTaken)
			{
				StopCurrentSegmentLockedAsync().GetAwaiter().GetResult();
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
			CleanupTempDir();
			if (lockTaken)
			{
				_opLock.Release();
				_opLock.Dispose();
			}
		}
	}
}
