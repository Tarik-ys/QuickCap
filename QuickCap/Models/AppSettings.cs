using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using QuickCap.Services;

namespace QuickCap.Models;

public sealed class AppSettings
{
	private const string RunRegistryKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string AppRegistryName = "QuickCap";

	private static readonly HashSet<string> ReservedWindowsNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"CON", "PRN", "AUX", "NUL",
		"COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
		"LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
	};

	private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
	{
		WriteIndented = true,
		Converters = { new JsonStringEnumConverter() }
	};

	public string OutputDirectory { get; set; } = GetDefaultOutputDirectory();

	public string PreferredEncoder { get; set; } = "auto";

	public VideoCodecFamily VideoCodec { get; set; }

	public QualityProfile Quality { get; set; } = QualityProfile.Balanced;

	public EncoderSpeedPreset EncoderPreset { get; set; } = EncoderSpeedPreset.Balanced;

	public int FrameRate { get; set; } = 60;

	public int GifFrameRate { get; set; } = 15;

	public int GifMaxWidth { get; set; } = 960;

	public MonitorSelectionMode MonitorMode { get; set; }

	public bool CaptureCursor { get; set; } = true;

	public bool RecordSystemAudio { get; set; } = true;

	public bool RecordMicrophone { get; set; }

	public string SystemAudioDeviceId { get; set; } = string.Empty;

	public string MicrophoneDeviceId { get; set; } = string.Empty;

	public int AudioBitrateKbps { get; set; } = 192;

	public int SystemAudioGainPercent { get; set; } = 100;

	public int MicrophoneGainPercent { get; set; } = 100;

	public bool EnableMicNoiseGate { get; set; }

	public int MicNoiseGateThresholdDb { get; set; } = -42;

	public bool EnableMultiTrackAudio { get; set; }

	public bool EnableInstantReplayOnStartup { get; set; }

	public int InstantReplayDurationSeconds { get; set; } = 30;

	public bool ShowHudDuringRecording { get; set; } = true;

	public bool ShowPostCaptureOnFinish { get; set; } = true;

	public bool ShowTrayNotifications { get; set; } = true;

	public bool EnableToastNotifications { get; set; } = true;

	public bool EnableSoundFeedback { get; set; } = false;

	public bool EnableCountdown { get; set; }

	public bool OrganizeByActiveApp { get; set; }

	public string FilenameTemplate { get; set; } = FilenameTemplateService.DefaultTemplate;

	public int AutoStopSeconds { get; set; }

	public string ActiveProfileName { get; set; } = string.Empty;

	public List<RecordingProfile> CustomProfiles { get; set; } = new List<RecordingProfile>();

	public int MaxStorageMb { get; set; } = 0;

	public bool AutoCleanupOldRecordings { get; set; } = false;

	public bool StartWithWindows { get; set; }

	public string Language { get; set; } = LocalizationService.AutoLanguage;

	public Dictionary<HotkeyAction, HotkeyBinding> Hotkeys { get; set; } = CreateDefaultHotkeys();

	internal static bool ForcePortableMode { get; set; }

	public static bool IsPortableMode => ResolvePortableDirectory() != null;

	public static string SettingsDirectory => ResolvePortableDirectory() ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickCap");

	public static string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");

	private static string? ResolvePortableDirectory()
	{
		string baseDir = AppContext.BaseDirectory;
		if (string.IsNullOrWhiteSpace(baseDir))
		{
			return null;
		}
		try
		{
			string dataDir = Path.Combine(baseDir, "data");
			if (ForcePortableMode)
			{
				return dataDir;
			}
			if (File.Exists(Path.Combine(baseDir, "settings.json")))
			{
				return baseDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			}
			if (File.Exists(Path.Combine(baseDir, "portable.flag")) || File.Exists(Path.Combine(dataDir, "settings.json")))
			{
				return dataDir;
			}
		}
		catch
		{
		}
		return null;
	}

	public static string GetDefaultOutputDirectory()
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
		if (string.IsNullOrWhiteSpace(folderPath))
		{
			folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
		}
		if (string.IsNullOrWhiteSpace(folderPath))
		{
			folderPath = AppContext.BaseDirectory;
		}
		return Path.Combine(folderPath, "QuickCap");
	}

	public static Dictionary<HotkeyAction, HotkeyBinding> CreateDefaultHotkeys()
	{
		uint modifiers = 6u;
		return new Dictionary<HotkeyAction, HotkeyBinding>
		{
			[HotkeyAction.FullScreenRecord] = new HotkeyBinding(modifiers, Keys.R),
			[HotkeyAction.RegionRecord] = new HotkeyBinding(modifiers, Keys.A),
			[HotkeyAction.WindowRecord] = new HotkeyBinding(modifiers, Keys.W),
			[HotkeyAction.QuickGifRecord] = new HotkeyBinding(modifiers, Keys.G),
			[HotkeyAction.RegionScreenshot] = new HotkeyBinding(modifiers, Keys.S),
			[HotkeyAction.SaveInstantReplay] = new HotkeyBinding(modifiers, Keys.B),
			[HotkeyAction.PauseResume] = new HotkeyBinding(modifiers, Keys.P),
			[HotkeyAction.ToggleMicMute] = new HotkeyBinding(modifiers, Keys.M),
			[HotkeyAction.ToggleAnnotation] = new HotkeyBinding(modifiers, Keys.D),
			[HotkeyAction.ToggleKeystrokeOverlay] = new HotkeyBinding(modifiers, Keys.K)
		};
	}

	public static string GetHotkeyLabel(HotkeyAction action)
	{
		return action switch
		{
			HotkeyAction.FullScreenRecord => LocalizationService.T("hotkey.full_screen"),
			HotkeyAction.RegionRecord => LocalizationService.T("hotkey.region"),
			HotkeyAction.WindowRecord => LocalizationService.T("hotkey.window"),
			HotkeyAction.QuickGifRecord => LocalizationService.T("hotkey.quick_gif"),
			HotkeyAction.RegionScreenshot => LocalizationService.T("hotkey.screenshot"),
			HotkeyAction.SaveInstantReplay => LocalizationService.T("hotkey.save_replay"),
			HotkeyAction.PauseResume => LocalizationService.T("hotkey.pause_resume"),
			HotkeyAction.ToggleMicMute => LocalizationService.T("hotkey.toggle_mic"),
			HotkeyAction.ToggleAnnotation => LocalizationService.T("hotkey.toggle_annotation"),
			HotkeyAction.ToggleKeystrokeOverlay => LocalizationService.T("hotkey.toggle_keystroke"),
			_ => action.ToString(),
		};
	}

	public static AppSettings Load()
	{
		bool shouldOverwrite = false;
		try
		{
			if (File.Exists(SettingsFilePath))
			{
				string raw = File.ReadAllText(SettingsFilePath);
				AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(raw, JsonOptions);
				if (loaded != null)
				{
					loaded.EnsureDefaults();
					if (loaded.StartWithWindows)
					{
						loaded.ApplyStartupRegistry();
					}
					return loaded;
				}
				BackupCorruptSettingsFile("null-deserialization");
				shouldOverwrite = true;
			}
			else
			{
				shouldOverwrite = true;
			}
		}
		catch (JsonException ex)
		{
			AppLogger.Error("settings.json parse error; backing up corrupt file", ex);
			BackupCorruptSettingsFile("json-error");
			shouldOverwrite = true;
		}
		catch (Exception ex)
		{
			AppLogger.Error("Failed to load settings.json; using defaults in memory without overwriting", ex);
			shouldOverwrite = false;
		}
		AppSettings fallback = new AppSettings();
		fallback.EnsureDefaults();
		if (shouldOverwrite)
		{
			try
			{
				fallback.Save();
			}
			catch (Exception ex)
			{
				AppLogger.Error("Failed to save default settings.json", ex);
			}
		}
		return fallback;
	}

	private static void BackupCorruptSettingsFile(string reason)
	{
		try
		{
			if (File.Exists(SettingsFilePath))
			{
				string backupPath = $"{SettingsFilePath}.corrupt.{DateTime.Now:yyyyMMdd_HHmmss}";
				File.Copy(SettingsFilePath, backupPath, overwrite: true);
				AppLogger.Warn($"Backed up corrupt settings ({reason}) to {backupPath}");
			}
		}
		catch (Exception ex)
		{
			AppLogger.Error("Failed to back up corrupt settings.json", ex);
		}
	}

	public void EnsureDefaults()
	{
		if (!IsValidRootedPath(OutputDirectory))
		{
			OutputDirectory = GetDefaultOutputDirectory();
		}
		if (!Enum.IsDefined(typeof(VideoCodecFamily), VideoCodec))
		{
			VideoCodec = VideoCodecFamily.H264;
		}
		if (!Enum.IsDefined(typeof(QualityProfile), Quality))
		{
			Quality = QualityProfile.Balanced;
		}
		if (!Enum.IsDefined(typeof(EncoderSpeedPreset), EncoderPreset))
		{
			EncoderPreset = EncoderSpeedPreset.Balanced;
		}
		if (!Enum.IsDefined(typeof(MonitorSelectionMode), MonitorMode))
		{
			MonitorMode = MonitorSelectionMode.Primary;
		}
		FrameRate = Math.Clamp(FrameRate, 15, 240);
		GifFrameRate = Math.Clamp(GifFrameRate, 5, 30);
		GifMaxWidth = Math.Clamp(GifMaxWidth, 240, 1920);
		AudioBitrateKbps = Math.Clamp(AudioBitrateKbps, 64, 320);
		SystemAudioGainPercent = Math.Clamp(SystemAudioGainPercent, 0, 200);
		MicrophoneGainPercent = Math.Clamp(MicrophoneGainPercent, 0, 200);
		MicNoiseGateThresholdDb = Math.Clamp(MicNoiseGateThresholdDb, -60, -15);
		InstantReplayDurationSeconds = Math.Clamp(InstantReplayDurationSeconds, 10, 300);
		MaxStorageMb = MaxStorageMb <= 0 ? 0 : Math.Clamp(MaxStorageMb, 100, 1_048_576);
		AutoStopSeconds = RecordingTimerService.NormalizeSeconds(AutoStopSeconds);
		ActiveProfileName = (ActiveProfileName ?? string.Empty).Trim();
		CustomProfiles = RecordingProfileService.SanitizeCustomProfiles(CustomProfiles);
		if (string.IsNullOrWhiteSpace(FilenameTemplate))
		{
			FilenameTemplate = FilenameTemplateService.DefaultTemplate;
		}
		if (string.IsNullOrWhiteSpace(PreferredEncoder))
		{
			PreferredEncoder = "auto";
		}
		SystemAudioDeviceId ??= string.Empty;
		MicrophoneDeviceId ??= string.Empty;
		Language = LocalizationService.NormalizeLanguage(Language);
		Dictionary<HotkeyAction, HotkeyBinding> defaults = CreateDefaultHotkeys();
		Hotkeys ??= new Dictionary<HotkeyAction, HotkeyBinding>();
		foreach (KeyValuePair<HotkeyAction, HotkeyBinding> item in defaults)
		{
			if (!Hotkeys.TryGetValue(item.Key, out HotkeyBinding? existing) || existing == null)
			{
				Hotkeys[item.Key] = item.Value;
			}
			else
			{
				Hotkeys[item.Key] = existing.Clone();
			}
		}
	}

	public string ResolveOutputSubfolder(string? activeAppName)
	{
		if (!OrganizeByActiveApp || string.IsNullOrWhiteSpace(activeAppName))
		{
			return OutputDirectory;
		}
		string? safeSegment = SanitizeSubfolderName(activeAppName);
		if (safeSegment == null)
		{
			return OutputDirectory;
		}
		try
		{
			string rootFull = Path.GetFullPath(OutputDirectory);
			string rootWithSep = rootFull.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string combined = Path.GetFullPath(Path.Combine(rootFull, safeSegment));
			if (!combined.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
			{
				return OutputDirectory;
			}
			Directory.CreateDirectory(combined);
			return combined;
		}
		catch (Exception ex)
		{
			AppLogger.Error($"ResolveOutputSubfolder failed for '{activeAppName}'", ex);
			return OutputDirectory;
		}
	}

	public static string? SanitizeSubfolderName(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return null;
		}
		if (name.IndexOfAny(new[] { '/', '\\' }) >= 0)
		{
			return null;
		}
		char[] invalid = Path.GetInvalidFileNameChars();
		string cleaned = new string(name.Where(c => !invalid.Contains(c)).ToArray()).Trim().TrimEnd('.', ' ');
		if (string.IsNullOrWhiteSpace(cleaned) || cleaned == "." || cleaned == "..")
		{
			return null;
		}
		string basePart = cleaned.Split('.')[0];
		if (ReservedWindowsNames.Contains(cleaned) || ReservedWindowsNames.Contains(basePart))
		{
			return "_" + cleaned;
		}
		return cleaned;
	}

	private static bool IsValidRootedPath(string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return false;
		}
		try
		{
			if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
			{
				return false;
			}
			return Path.IsPathRooted(path);
		}
		catch
		{
			return false;
		}
	}

	public void Save()
	{
		Directory.CreateDirectory(SettingsDirectory);
		try
		{
			Directory.CreateDirectory(OutputDirectory);
		}
		catch (Exception ex)
		{
			AppLogger.Error($"Failed to create OutputDirectory '{OutputDirectory}'", ex);
		}
		string contents = JsonSerializer.Serialize(this, JsonOptions);
		string tempPath = $"{SettingsFilePath}.tmp.{Guid.NewGuid():N}";
		try
		{
			using (FileStream fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
			using (StreamWriter writer = new StreamWriter(fs))
			{
				writer.Write(contents);
				writer.Flush();
				fs.Flush(flushToDisk: true);
			}
			File.Move(tempPath, SettingsFilePath, overwrite: true);
		}
		finally
		{
			try
			{
				if (File.Exists(tempPath))
				{
					File.Delete(tempPath);
				}
			}
			catch
			{
			}
		}
		ApplyStartupRegistry();
	}

	public void ApplyStartupRegistry()
	{
		try
		{
			using RegistryKey? registryKey = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: true);
			if (registryKey == null)
			{
				return;
			}
			if (StartWithWindows)
			{
				string? exePath = Environment.ProcessPath ?? Application.ExecutablePath;
				if (!string.IsNullOrWhiteSpace(exePath))
				{
					registryKey.SetValue(AppRegistryName, "\"" + exePath + "\"");
				}
			}
			else
			{
				registryKey.DeleteValue(AppRegistryName, throwOnMissingValue: false);
			}
		}
		catch (Exception ex)
		{
			AppLogger.Error("ApplyStartupRegistry failed", ex);
		}
	}

	public AppSettings Clone()
	{
		AppSettings cloned = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, JsonOptions), JsonOptions) ?? new AppSettings();
		cloned.EnsureDefaults();
		return cloned;
	}
}
