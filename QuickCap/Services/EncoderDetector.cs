using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Native;

namespace QuickCap.Services;

public sealed class EncoderDetector
{
	public static readonly EncoderInfo[] AllCandidates = new EncoderInfo[11]
	{
		new EncoderInfo("h264_nvenc", "NVIDIA NVENC H.264 (GPU)", "nvenc", VideoCodecFamily.H264, IsHardware: true),
		new EncoderInfo("h264_amf", "AMD AMF H.264 (GPU)", "amf", VideoCodecFamily.H264, IsHardware: true),
		new EncoderInfo("h264_qsv", "Intel QuickSync H.264 (GPU)", "qsv", VideoCodecFamily.H264, IsHardware: true),
		new EncoderInfo("libx264", "x264 H.264 (CPU)", "cpu", VideoCodecFamily.H264, IsHardware: false),
		new EncoderInfo("hevc_nvenc", "NVIDIA NVENC HEVC (GPU)", "nvenc", VideoCodecFamily.Hevc, IsHardware: true),
		new EncoderInfo("hevc_amf", "AMD AMF HEVC (GPU)", "amf", VideoCodecFamily.Hevc, IsHardware: true),
		new EncoderInfo("hevc_qsv", "Intel QuickSync HEVC (GPU)", "qsv", VideoCodecFamily.Hevc, IsHardware: true),
		new EncoderInfo("libx265", "x265 HEVC (CPU)", "cpu", VideoCodecFamily.Hevc, IsHardware: false),
		new EncoderInfo("av1_nvenc", "NVIDIA NVENC AV1 (GPU)", "nvenc", VideoCodecFamily.Av1, IsHardware: true),
		new EncoderInfo("av1_amf", "AMD AMF AV1 (GPU)", "amf", VideoCodecFamily.Av1, IsHardware: true),
		new EncoderInfo("av1_qsv", "Intel QuickSync AV1 (GPU)", "qsv", VideoCodecFamily.Av1, IsHardware: true)
	};

	private sealed class EncoderCachePayload
	{
		public long FfmpegLength { get; set; }

		public long FfmpegLastWriteUtcTicks { get; set; }

		public string GpuSignature { get; set; } = string.Empty;

		public List<string> CodecNames { get; set; } = new List<string>();

		public List<string> ZeroCopyVendors { get; set; } = new List<string>();
	}

	private readonly object _lock = new object();

	private List<EncoderInfo> _available = new List<EncoderInfo> { AllCandidates[3] };

	private bool _detected;

	private HashSet<string> _zeroCopyVendors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	public bool SupportsDdaZeroCopy
	{
		get
		{
			lock (_lock)
			{
				return _zeroCopyVendors.Count > 0;
			}
		}
	}

	public bool SupportsDdaZeroCopyFor(string codecName)
	{
		if (!IsHardwareEncoder(codecName))
		{
			return false;
		}
		lock (_lock)
		{
			return _zeroCopyVendors.Contains(GetVendorKey(codecName));
		}
	}

	internal void SetDetectedForTesting(IEnumerable<EncoderInfo> encoders, IEnumerable<string>? zeroCopyVendors = null)
	{
		List<EncoderInfo> list = encoders.ToList();
		if (list.Count == 0)
		{
			list.Add(AllCandidates[3]);
		}
		lock (_lock)
		{
			_available = list;
			_zeroCopyVendors = zeroCopyVendors != null
				? new HashSet<string>(zeroCopyVendors, StringComparer.OrdinalIgnoreCase)
				: new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			_detected = true;
		}
	}

	public IReadOnlyList<EncoderInfo> AvailableEncoders
	{
		get
		{
			lock (_lock)
			{
				return _available.ToList();
			}
		}
	}

	public EncoderInfo BestEncoder
	{
		get
		{
			lock (_lock)
			{
				return _available[0];
			}
		}
	}

	public bool IsDetected
	{
		get
		{
			lock (_lock)
			{
				return _detected;
			}
		}
	}

	public bool SupportsCodecFamily(VideoCodecFamily family)
	{
		lock (_lock)
		{
			return _available.Any((EncoderInfo e) => e.Family == family);
		}
	}

	public async Task<IReadOnlyList<EncoderInfo>> DetectAsync(CancellationToken ct = default(CancellationToken), bool forceRefresh = false)
	{
		string ffmpegPath = FfmpegLocator.FindFfmpeg();
		if (!File.Exists(ffmpegPath))
		{
			return AvailableEncoders;
		}
		FileInfo ffmpegInfo = new FileInfo(ffmpegPath);
		string gpuSignature = Win32.GetDisplayAdapterSignature();
		string cachePath = Path.Combine(AppSettings.SettingsDirectory, "encoder_cache.json");
		if (!forceRefresh && TryLoadCache(cachePath, ffmpegInfo.Length, ffmpegInfo.LastWriteTimeUtc.Ticks, gpuSignature, out List<EncoderInfo> cachedEncoders, out HashSet<string> cachedZeroCopy))
		{
			lock (_lock)
			{
				_available = cachedEncoders;
				_zeroCopyVendors = cachedZeroCopy;
				_detected = true;
			}
			AppLogger.Info("Loaded cached encoders: " + string.Join(", ", cachedEncoders.Select((EncoderInfo e) => e.CodecName)) + $" (zeroCopy=[{string.Join(",", cachedZeroCopy)}])");
			return cachedEncoders;
		}
		EncoderInfo[] candidatesToProbe = FilterCandidatesByGpuSignature(gpuSignature);
		using SemaphoreSlim concurrency = new SemaphoreSlim(2, 2);
		List<EncoderInfo> list = (await Task.WhenAll(candidatesToProbe.Select(async (EncoderInfo candidate) =>
		{
			await concurrency.WaitAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
			try
			{
				return (candidate: candidate, ok: await TestEncoderAsync(ffmpegPath, candidate.CodecName, ct).ConfigureAwait(continueOnCapturedContext: false));
			}
			finally
			{
				concurrency.Release();
			}
		}).ToArray()).ConfigureAwait(continueOnCapturedContext: false)).Where(((EncoderInfo candidate, bool ok) r) => r.ok).Select(((EncoderInfo candidate, bool ok) r) => r.candidate).ToList();
		if (list.Count == 0)
		{
			list.Add(AllCandidates[3]);
		}
		HashSet<string> zeroCopyVendors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<EncoderInfo> hardwareReps = list
			.Where((EncoderInfo e) => e.IsHardware)
			.GroupBy((EncoderInfo e) => e.VendorKey, StringComparer.OrdinalIgnoreCase)
			.Select((IGrouping<string, EncoderInfo> g) => g.FirstOrDefault((EncoderInfo e) => e.Family == VideoCodecFamily.H264) ?? g.First())
			.ToList();
		foreach (EncoderInfo rep in hardwareReps)
		{
			if (await TestDdaZeroCopyForCodecAsync(ffmpegPath, rep.CodecName, ct).ConfigureAwait(continueOnCapturedContext: false))
			{
				zeroCopyVendors.Add(rep.VendorKey);
			}
		}
		lock (_lock)
		{
			_available = list;
			_zeroCopyVendors = zeroCopyVendors;
			_detected = true;
		}
		SaveCache(cachePath, ffmpegInfo.Length, ffmpegInfo.LastWriteTimeUtc.Ticks, gpuSignature, list, zeroCopyVendors);
		AppLogger.Info("Detected encoders: " + string.Join(", ", list.Select((EncoderInfo e) => e.CodecName)) + $" (zeroCopy=[{string.Join(",", zeroCopyVendors)}])");
		return list;
	}

	private static EncoderInfo[] FilterCandidatesByGpuSignature(string gpuSignature)
	{
		if (string.IsNullOrWhiteSpace(gpuSignature))
		{
			return AllCandidates;
		}
		bool hasNvidia = gpuSignature.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase);
		bool hasAmd = gpuSignature.Contains("AMD", StringComparison.OrdinalIgnoreCase) || gpuSignature.Contains("Radeon", StringComparison.OrdinalIgnoreCase);
		bool hasIntel = gpuSignature.Contains("Intel", StringComparison.OrdinalIgnoreCase);
		if (!hasNvidia && !hasAmd && !hasIntel)
		{
			return AllCandidates;
		}
		return AllCandidates.Where((EncoderInfo e) => e.VendorKey switch
		{
			"nvenc" => hasNvidia,
			"amf" => hasAmd,
			"qsv" => hasIntel,
			_ => true
		}).ToArray();
	}

	private static bool TryLoadCache(string cachePath, long ffmpegLength, long ffmpegTicks, string gpuSignature, out List<EncoderInfo> encoders, out HashSet<string> zeroCopyVendors)
	{
		encoders = new List<EncoderInfo>();
		zeroCopyVendors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			if (!File.Exists(cachePath))
			{
				return false;
			}
			string json = File.ReadAllText(cachePath);
			EncoderCachePayload? payload = JsonSerializer.Deserialize<EncoderCachePayload>(json);
			if (payload == null || payload.FfmpegLength != ffmpegLength || payload.FfmpegLastWriteUtcTicks != ffmpegTicks || !string.Equals(payload.GpuSignature, gpuSignature, StringComparison.Ordinal))
			{
				return false;
			}
			Dictionary<string, EncoderInfo> byCodec = AllCandidates.ToDictionary((EncoderInfo c) => c.CodecName, StringComparer.OrdinalIgnoreCase);
			foreach (string name in payload.CodecNames)
			{
				if (byCodec.TryGetValue(name, out EncoderInfo? info))
				{
					encoders.Add(info);
				}
			}
			if (encoders.Count == 0)
			{
				return false;
			}
			foreach (string vendor in payload.ZeroCopyVendors)
			{
				if (!string.IsNullOrWhiteSpace(vendor))
				{
					zeroCopyVendors.Add(vendor);
				}
			}
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static void SaveCache(string cachePath, long ffmpegLength, long ffmpegTicks, string gpuSignature, List<EncoderInfo> encoders, HashSet<string> zeroCopyVendors)
	{
		try
		{
			string? dir = Path.GetDirectoryName(cachePath);
			if (!string.IsNullOrWhiteSpace(dir))
			{
				Directory.CreateDirectory(dir);
			}
			EncoderCachePayload payload = new EncoderCachePayload
			{
				FfmpegLength = ffmpegLength,
				FfmpegLastWriteUtcTicks = ffmpegTicks,
				GpuSignature = gpuSignature,
				CodecNames = encoders.Select((EncoderInfo e) => e.CodecName).ToList(),
				ZeroCopyVendors = zeroCopyVendors.ToList()
			};
			string tmp = cachePath + ".tmp";
			File.WriteAllText(tmp, JsonSerializer.Serialize(payload));
			File.Move(tmp, cachePath, overwrite: true);
		}
		catch
		{
		}
	}

	public string ResolveEncoder(string preferred, VideoCodecFamily family = VideoCodecFamily.H264)
	{
		lock (_lock)
		{
			if (!string.IsNullOrWhiteSpace(preferred) && !preferred.Equals("auto", StringComparison.OrdinalIgnoreCase))
			{
				EncoderInfo? encoderInfo = _available.FirstOrDefault((EncoderInfo e) => e.CodecName.Equals(preferred, StringComparison.OrdinalIgnoreCase));
				if (encoderInfo != null)
				{
					return encoderInfo.CodecName;
				}
				EncoderInfo? encoderInfo2 = _available.FirstOrDefault((EncoderInfo e) => e.VendorKey.Equals(preferred, StringComparison.OrdinalIgnoreCase) && e.Family == family);
				if (encoderInfo2 != null)
				{
					return encoderInfo2.CodecName;
				}
				EncoderInfo? encoderInfo3 = _available.FirstOrDefault((EncoderInfo e) => e.VendorKey.Equals(preferred, StringComparison.OrdinalIgnoreCase));
				if (encoderInfo3 != null)
				{
					return encoderInfo3.CodecName;
				}
			}
			EncoderInfo? zeroCopyMatch = _available.FirstOrDefault((EncoderInfo e) => e.Family == family && e.IsHardware && _zeroCopyVendors.Contains(e.VendorKey));
			if (zeroCopyMatch != null)
			{
				return zeroCopyMatch.CodecName;
			}
			EncoderInfo? encoderInfo4 = _available.FirstOrDefault((EncoderInfo e) => e.Family == family && e.IsHardware) ?? _available.FirstOrDefault((EncoderInfo e) => e.Family == family);
			if (encoderInfo4 != null)
			{
				return encoderInfo4.CodecName;
			}
			return _available.FirstOrDefault((EncoderInfo e) => e.Family == VideoCodecFamily.H264 && e.IsHardware && _zeroCopyVendors.Contains(e.VendorKey))?.CodecName
				?? _available.FirstOrDefault((EncoderInfo e) => e.Family == VideoCodecFamily.H264 && e.IsHardware)?.CodecName
				?? _available[0].CodecName;
		}
	}

	public static bool IsHardwareEncoder(string codecName)
	{
		return IsNvenc(codecName)
			|| codecName.EndsWith("_amf", StringComparison.OrdinalIgnoreCase)
			|| codecName.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase);
	}

	public static string GetVendorKey(string codecName)
	{
		if (IsNvenc(codecName))
		{
			return "nvenc";
		}
		if (codecName.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
		{
			return "amf";
		}
		if (codecName.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
		{
			return "qsv";
		}
		return "cpu";
	}

	public static bool IsNvenc(string codecName)
	{
		return codecName.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsAv1(string codecName)
	{
		return codecName.StartsWith("av1_", StringComparison.OrdinalIgnoreCase);
	}

	public static string GetDisplayName(string codecName)
	{
		if (codecName.Equals("auto", StringComparison.OrdinalIgnoreCase))
		{
			return "Otomatik (En İyi GPU)";
		}
		foreach (EncoderInfo candidate in AllCandidates)
		{
			if (candidate.CodecName.Equals(codecName, StringComparison.OrdinalIgnoreCase))
			{
				return candidate.DisplayName;
			}
		}
		return codecName;
	}

	public static string BuildVideoEncoderArgs(string codecName, QualityProfile quality, int fps, bool forReplaySegment = false, bool zeroCopyD3d11 = false, EncoderSpeedPreset speedPreset = EncoderSpeedPreset.Balanced)
	{
		int value = quality switch
		{
			QualityProfile.Ultra => 14, 
			QualityProfile.High => 18, 
			QualityProfile.Compact => 28, 
			_ => 23, 
		};
		int value2 = quality switch
		{
			QualityProfile.Ultra => 16, 
			QualityProfile.High => 21, 
			QualityProfile.Compact => 31, 
			_ => 26, 
		};
		int value3 = Math.Max(15, fps * 2);
		string value4 = "-colorspace bt709 -color_primaries bt709 -color_trc bt709";
		string value5 = (forReplaySegment ? FormattableString.Invariant($"-fps_mode cfr -r {fps} -force_key_frames \"expr:gte(t,n_forced*2)\"") : FormattableString.Invariant($"-fps_mode cfr -r {fps}"));
		EncoderSpeedPreset effectivePreset = (forReplaySegment && speedPreset == EncoderSpeedPreset.Balanced) ? EncoderSpeedPreset.Fast : speedPreset;
		string value6 = effectivePreset switch
		{
			EncoderSpeedPreset.Fast => "p2", 
			EncoderSpeedPreset.Quality => "p5", 
			_ => "p3", 
		};
		string value7 = ((effectivePreset == EncoderSpeedPreset.Quality) ? "-spatial-aq 1 -temporal-aq 1 " : string.Empty);
		string value8 = (zeroCopyD3d11 ? string.Empty : "-pix_fmt yuv420p ");
		string qsvPixFmt = (zeroCopyD3d11 ? string.Empty : "-pix_fmt nv12 ");
		return codecName switch
		{
			"h264_nvenc" => FormattableString.Invariant($"-c:v h264_nvenc -preset {value6} -rc vbr -cq {value} -b:v 0 -bf 0 -g {value3} -forced-idr 1 {value7}{value8}{value4} {value5}"), 
			"hevc_nvenc" => FormattableString.Invariant($"-c:v hevc_nvenc -preset {value6} -rc vbr -cq {value2} -b:v 0 -bf 0 -g {value3} -forced-idr 1 {value7}{value8}{value4} {value5}"), 
			"av1_nvenc" => FormattableString.Invariant($"-c:v av1_nvenc -preset {value6} -rc vbr -cq {value2} -b:v 0 -bf 0 -g {value3} -forced-idr 1 {value7}{value8}{value4} {value5}"), 
			"h264_amf" => FormattableString.Invariant($"-c:v h264_amf -quality {GetAmfQuality(effectivePreset)} -rc cqp -qp_i {value} -qp_p {value} -preanalysis 0 -bf 0 -g {value3} {value8}{value4} {value5}"), 
			"hevc_amf" => FormattableString.Invariant($"-c:v hevc_amf -quality {GetAmfQuality(effectivePreset)} -rc cqp -qp_i {value2} -qp_p {value2} -preanalysis 0 -g {value3} {value8}{value4} {value5}"), 
			"av1_amf" => FormattableString.Invariant($"-c:v av1_amf -quality {GetAmfQuality(effectivePreset)} -rc cqp -qp_i {value2} -qp_p {value2} -preanalysis 0 -g {value3} {value8}{value4} {value5}"), 
			"h264_qsv" => FormattableString.Invariant($"-c:v h264_qsv -preset {GetQsvPreset(effectivePreset)} -global_quality {value} -bf 0 -g {value3} {qsvPixFmt}{value4} {value5}"), 
			"hevc_qsv" => FormattableString.Invariant($"-c:v hevc_qsv -preset {GetQsvPreset(effectivePreset)} -global_quality {value2} -bf 0 -g {value3} {qsvPixFmt}{value4} {value5}"), 
			"av1_qsv" => FormattableString.Invariant($"-c:v av1_qsv -preset {GetQsvPreset(effectivePreset)} -global_quality {value2} -bf 0 -g {value3} {qsvPixFmt}{value4} {value5}"), 
			"libx265" => FormattableString.Invariant($"-c:v libx265 -preset {((effectivePreset == EncoderSpeedPreset.Quality) ? "fast" : "ultrafast")} -crf {value2} -g {value3} -pix_fmt yuv420p {value4} {value5}"), 
			_ => FormattableString.Invariant($"-c:v libx264 -preset {((effectivePreset == EncoderSpeedPreset.Quality) ? "veryfast" : "ultrafast")} -crf {value} -bf 0 -g {value3} -pix_fmt yuv420p {value4} {value5}"), 
		};
	}

	private static string GetAmfQuality(EncoderSpeedPreset p)
	{
		return p switch
		{
			EncoderSpeedPreset.Fast => "speed", 
			EncoderSpeedPreset.Quality => "quality", 
			_ => "balanced", 
		};
	}

	private static string GetQsvPreset(EncoderSpeedPreset p)
	{
		return p switch
		{
			EncoderSpeedPreset.Fast => "veryfast", 
			EncoderSpeedPreset.Quality => "medium", 
			_ => "faster", 
		};
	}

	public static bool TryGetPrimaryMonitorLocalRect(Rectangle screenRect, out Rectangle localRect)
	{
		if (TryGetMonitorLocalRect(screenRect, out int outputIndex, out localRect) && outputIndex == 0)
		{
			return true;
		}
		localRect = Rectangle.Empty;
		return false;
	}

	public static bool TryGetMonitorLocalRect(Rectangle screenRect, out int outputIndex, out Rectangle localRect)
	{
		Screen[] allScreens = Screen.AllScreens;
		Screen? primary = Screen.PrimaryScreen;
		if (primary != null && !primary.Bounds.IsEmpty && primary.Bounds.Contains(screenRect))
		{
			outputIndex = 0;
			localRect = new Rectangle(screenRect.X - primary.Bounds.X, screenRect.Y - primary.Bounds.Y, screenRect.Width, screenRect.Height);
			return true;
		}
		int idx = (primary != null) ? 1 : 0;
		foreach (Screen screen in allScreens)
		{
			if (primary != null && ReferenceEquals(screen, primary))
			{
				continue;
			}
			if (!screen.Bounds.IsEmpty && screen.Bounds.Contains(screenRect))
			{
				outputIndex = idx;
				localRect = new Rectangle(screenRect.X - screen.Bounds.X, screenRect.Y - screen.Bounds.Y, screenRect.Width, screenRect.Height);
				return true;
			}
			idx++;
		}
		outputIndex = 0;
		localRect = Rectangle.Empty;
		return false;
	}

	public CaptureBackend[] ResolveCaptureFallbackOrder(Rectangle screenRect, string codecName)
	{
		return GetCaptureFallbackOrder(screenRect, codecName, SupportsDdaZeroCopyFor(codecName));
	}

	public static CaptureBackend[] GetCaptureFallbackOrder(Rectangle screenRect, string codecName, bool allowZeroCopy = false)
	{
		if (TryGetMonitorLocalRect(screenRect, out int outputIndex, out var _))
		{
			if (outputIndex == 0 && IsHardwareEncoder(codecName) && allowZeroCopy)
			{
				return new CaptureBackend[3]
				{
					CaptureBackend.DdaZeroCopy,
					CaptureBackend.DdaSoftware,
					CaptureBackend.GdiGrab
				};
			}
			return new CaptureBackend[2]
			{
				CaptureBackend.DdaSoftware,
				CaptureBackend.GdiGrab
			};
		}
		return new CaptureBackend[1] { CaptureBackend.GdiGrab };
	}

	private static Task<bool> TestEncoderAsync(string ffmpegPath, string codecName, CancellationToken ct)
	{
		return RunProbeCommandAsync(ffmpegPath, "-hide_banner -loglevel error -f lavfi -i color=c=black:s=256x256:r=30:d=0.1 -frames:v 1 -c:v " + codecName + " -f null -", ct);
	}

	private static Task<bool> TestDdaZeroCopyForCodecAsync(string ffmpegPath, string codecName, CancellationToken ct)
	{
		return RunProbeCommandAsync(ffmpegPath, "-hide_banner -loglevel error -filter_complex \"ddagrab=output_idx=0:framerate=30:video_size=256x256:dup_frames=1[v]\" -map \"[v]\" -frames:v 1 -c:v " + codecName + " -f null -", ct);
	}

	private static async Task<bool> RunProbeCommandAsync(string ffmpegPath, string arguments, CancellationToken ct)
	{
		try
		{
			using Process process = new Process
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
			if (!process.Start())
			{
				return false;
			}
			using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
			timeoutCts.CancelAfter(TimeSpan.FromSeconds(5.0));
			try
			{
				Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
				Task<string> stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
				await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
				await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException)
			{
				try
				{
					process.Kill(entireProcessTree: true);
				}
				catch
				{
				}
				return false;
			}
			return process.ExitCode == 0;
		}
		catch
		{
			return false;
		}
	}
}
