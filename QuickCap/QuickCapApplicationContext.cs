using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using QuickCap.Models;
using QuickCap.Native;
using QuickCap.Services;
using QuickCap.UI;

namespace QuickCap;

public sealed class QuickCapApplicationContext : ApplicationContext
{
	private readonly SynchronizationContext _uiContext;

	private readonly int _uiThreadId;

	private readonly AppSettings _settings;

	private readonly EncoderDetector _encoderDetector = new EncoderDetector();

	private readonly RecordingEngine _recordingEngine;

	private readonly InstantReplayService _instantReplayService;

	private readonly GlobalHotkeyManager _hotkeyManager = new GlobalHotkeyManager();

	private readonly SemaphoreSlim _transitionLock = new SemaphoreSlim(1, 1);

	private readonly NotifyIcon _trayIcon;

	private readonly ContextMenuStrip _trayMenu;

	private readonly ToolStripMenuItem _profilesItem;

	private readonly System.Windows.Forms.Timer _autoStopTimer;

	private int? _sessionAutoStopSeconds;

	private bool _autoStopNotified;

	private readonly Dictionary<TrayIconStatus, Icon> _statusIcons = new Dictionary<TrayIconStatus, Icon>();

	private readonly ToolStripMenuItem _statusHeaderItem;

	private readonly ToolStripMenuItem _fullScreenItem;

	private readonly ToolStripMenuItem _regionItem;

	private readonly ToolStripMenuItem _windowItem;

	private readonly ToolStripMenuItem _quickGifItem;

	private readonly ToolStripMenuItem _screenshotItem;

	private readonly ToolStripMenuItem _pauseResumeItem;

	private readonly ToolStripMenuItem _stopItem;

	private readonly ToolStripMenuItem _micMuteItem;

	private readonly ToolStripMenuItem _replayToggleItem;

	private readonly ToolStripMenuItem _replaySaveItem;

	private readonly ToolStripMenuItem _annotationItem;

	private readonly ToolStripMenuItem _keystrokeItem;

	private readonly ToolStripMenuItem _galleryItem;

	private readonly ToolStripMenuItem _postCaptureItem;

	private readonly ToolStripMenuItem _openFolderItem;

	private readonly ToolStripMenuItem _settingsItem;

	private readonly ToolStripMenuItem _checkUpdatesItem;

	private readonly ToolStripMenuItem _exitItem;

	private RecordingHudForm? _hudForm;

	private AnnotationOverlayForm? _annotationForm;

	private KeystrokeOverlayForm? _keystrokeForm;

	private SettingsForm? _settingsForm;

	private PostCaptureForm? _postCaptureForm;

	private RecordingsGalleryForm? _galleryForm;

	private string? _lastRecordingAppName;

	private string? _lastCompletedOutputPath;

	private bool _isCheckingUpdates;

	private bool _resumeReplayAfterRecording;

	private bool _resumeReplayAfterSuspend;

	private bool _isExiting;

	private bool _disposed;

	private CancellationTokenSource? _idleTrimCts;

	public QuickCapApplicationContext(string? languageOverride = null, string? profileName = null, int? durationSeconds = null)
	{
		AppLogger.InitSession();
		AppLogger.Info($"FFmpeg resolved: {FfmpegLocator.FindFfmpeg()} (available={FfmpegLocator.IsAvailable()}), PortableMode={AppSettings.IsPortableMode}");
		_uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
		_uiThreadId = Environment.CurrentManagedThreadId;
		_settings = AppSettings.Load();
		string configuredLanguage = string.IsNullOrEmpty(languageOverride)
			? _settings.Language
			: LocalizationService.NormalizeLanguage(languageOverride);
		LocalizationService.SetLanguage(configuredLanguage);
		EnsureOutputDirectorySafe();
		_sessionAutoStopSeconds = durationSeconds;
		string? missingProfile = null;
		if (!string.IsNullOrWhiteSpace(profileName))
		{
			RecordingProfile? cliProfile = RecordingProfileService.Find(_settings, profileName);
			if (cliProfile != null)
			{
				RecordingProfileService.Apply(cliProfile, _settings);
				_settings.EnsureDefaults();
			}
			else
			{
				missingProfile = profileName;
				AppLogger.Warn($"Unknown recording profile '{profileName}' requested via --profile");
			}
		}
		_autoStopTimer = new System.Windows.Forms.Timer { Interval = 500 };
		_autoStopTimer.Tick += (_, _) => OnAutoStopTick();
		_autoStopTimer.Start();		_recordingEngine = new RecordingEngine(_encoderDetector);
		_instantReplayService = new InstantReplayService(_encoderDetector);
		_trayMenu = new ContextMenuStrip();
		DarkTheme.StyleModernMenu(_trayMenu);
		_statusHeaderItem = CreateMenuItem(LocalizationService.T("tray.status.ready_initial"), null, enabled: false);
		_fullScreenItem = CreateMenuItem(LocalizationService.T("tray.full_screen"), (_, _) => RunSafeAsync(() => ToggleOrStartModeAsync(CaptureMode.FullScreen), "FullScreenRecord"));
		_regionItem = CreateMenuItem(LocalizationService.T("tray.region"), (_, _) => RunSafeAsync(() => ToggleOrStartModeAsync(CaptureMode.Region), "RegionRecord"));
		_windowItem = CreateMenuItem(LocalizationService.T("tray.window"), (_, _) => RunSafeAsync(() => ToggleOrStartModeAsync(CaptureMode.Window), "WindowRecord"));
		_quickGifItem = CreateMenuItem(LocalizationService.T("tray.quick_gif"), (_, _) => RunSafeAsync(() => ToggleOrStartModeAsync(CaptureMode.QuickGif), "QuickGifRecord"));
		_screenshotItem = CreateMenuItem(LocalizationService.T("tray.screenshot"), (_, _) => RunSafeAsync(TakeRegionScreenshotAsync, "RegionScreenshot"));
		_pauseResumeItem = CreateMenuItem(LocalizationService.T("tray.pause"), (_, _) => RunSafeAsync(TogglePauseResumeAsync, "PauseResume"));
		_pauseResumeItem.Visible = false;
		_stopItem = CreateMenuItem(LocalizationService.T("tray.stop"), (_, _) => RunSafeAsync(StopRecordingAsync, "StopRecording"));
		_profilesItem = CreateMenuItem(LocalizationService.T("tray.profiles"), null);
		_stopItem.Visible = false;
		_micMuteItem = CreateMenuItem(LocalizationService.T("tray.mic_on"), (_, _) => ToggleMicMute());
		_replayToggleItem = CreateMenuItem(LocalizationService.T("tray.replay_start"), (_, _) => RunSafeAsync(ToggleInstantReplayAsync, "ToggleInstantReplay"));
		_replaySaveItem = CreateMenuItem(LocalizationService.T("tray.replay_save"), (_, _) => RunSafeAsync(SaveInstantReplayAsync, "SaveInstantReplay"), enabled: false);
		_annotationItem = CreateMenuItem(LocalizationService.T("tray.annotation_open"), (_, _) => ToggleAnnotationOverlay());
		_keystrokeItem = CreateMenuItem(LocalizationService.T("tray.keystroke_open"), (_, _) => ToggleKeystrokeOverlay());
		_galleryItem = CreateMenuItem(LocalizationService.T("tray.gallery"), (_, _) => OpenGalleryForm());
		_postCaptureItem = CreateMenuItem(LocalizationService.T("tray.post_capture"), (_, _) => OpenPostCaptureForm(_lastCompletedOutputPath ?? _recordingEngine.LastOutputPath));
		_openFolderItem = CreateMenuItem(LocalizationService.T("tray.open_folder"), (_, _) => OpenOutputDirectory());
		_settingsItem = CreateMenuItem(LocalizationService.T("tray.settings"), (_, _) => OpenSettingsForm());
		_checkUpdatesItem = CreateMenuItem(LocalizationService.T("tray.check_updates"), (_, _) => RunSafeAsync(CheckForUpdatesAsync, "CheckForUpdates"));
		_exitItem = CreateMenuItem(LocalizationService.T("tray.exit"), (_, _) => RunSafeAsync(ExitApplicationAsync, "ExitApplication"));
		_trayMenu.Items.AddRange(new ToolStripItem[]
		{
			_statusHeaderItem,
			new ToolStripSeparator(),
			_fullScreenItem,
			_regionItem,
			_windowItem,
			_quickGifItem,
			_screenshotItem,
			_profilesItem,
			_pauseResumeItem,
			_stopItem,
			new ToolStripSeparator(),
			_replayToggleItem,
			_replaySaveItem,
			new ToolStripSeparator(),
			_micMuteItem,
			_annotationItem,
			_keystrokeItem,
			new ToolStripSeparator(),
			_galleryItem,
			_postCaptureItem,
			_openFolderItem,
			_settingsItem,
			_checkUpdatesItem,
			new ToolStripSeparator(),
			_exitItem
		});
		_trayIcon = new NotifyIcon
		{
			Icon = GetOrCreateStatusIcon(TrayIconStatus.Ready),
			Text = LocalizationService.T("tray.status.ready_initial"),
			ContextMenuStrip = _trayMenu,
			Visible = true
		};
		_trayIcon.DoubleClick += (_, _) => OpenSettingsForm();
		_recordingEngine.StateChanged += state => PostToUi(() => OnRecordingStateChanged(state));
		_recordingEngine.MicMuteChanged += muted => PostToUi(() => OnMicMuteChanged(muted));
		_recordingEngine.RecordingCompleted += path => PostToUi(() => OnRecordingCompleted(path));
		_recordingEngine.ErrorOccurred += err => PostToUi(() => NotifyUser(LocalizationService.T("notify.error_title"), err, ToastKind.Error, ToolTipIcon.Error));
		_instantReplayService.RunningStateChanged += running => PostToUi(() => OnInstantReplayStateChanged(running));
		_instantReplayService.ErrorOccurred += err => PostToUi(() => NotifyUser(LocalizationService.T("notify.replay_error_title"), err, ToastKind.Warning, ToolTipIcon.Warning));
		_hotkeyManager.HotkeyPressed += action => PostToUi(() => HandleHotkey(action));

		SystemEvents.SessionEnding += OnSessionEnding;
		SystemEvents.PowerModeChanged += OnPowerModeChanged;
		Application.ApplicationExit += OnApplicationExit;

		RefreshTrayLocalization();
		RegisterHotkeys(notifyOnFailure: true);
		RunSafeAsync(InitializeBackgroundAsync, "InitializeBackground");
		if (missingProfile != null)
		{
			NotifyUser(LocalizationService.T("notify.profile_missing_title"), LocalizationService.T("notify.profile_missing_body", missingProfile), ToastKind.Warning, ToolTipIcon.Warning, 4500);
		}
	}

	private void EnsureOutputDirectorySafe()
	{
		try
		{
			Directory.CreateDirectory(_settings.OutputDirectory);
		}
		catch (Exception ex)
		{
			AppLogger.Error($"Cannot create configured OutputDirectory '{_settings.OutputDirectory}', falling back to default", ex);
			_settings.OutputDirectory = AppSettings.GetDefaultOutputDirectory();
			try
			{
				Directory.CreateDirectory(_settings.OutputDirectory);
			}
			catch (Exception fallbackEx)
			{
				AppLogger.Error($"Cannot create fallback OutputDirectory '{_settings.OutputDirectory}'", fallbackEx);
			}
		}
	}

	private static ToolStripMenuItem CreateMenuItem(string text, EventHandler? onClick, bool enabled = true)
	{
		return new ToolStripMenuItem(text, null, onClick)
		{
			Enabled = enabled,
			AutoSize = false,
			Size = new Size(320, 30)
		};
	}

	private async void RunSafeAsync(Func<Task> action, string context)
	{
		try
		{
			if (!_disposed)
			{
				await action();
			}
		}
		catch (Exception ex)
		{
			AppLogger.Error($"Unhandled error in {context}", ex);
			if (!_disposed)
			{
				NotifyUser(LocalizationService.T("notify.error_title"), ex.Message, ToastKind.Error, ToolTipIcon.Error);
			}
		}
	}

	private async Task InitializeBackgroundAsync()
	{
		await _encoderDetector.DetectAsync();
		if (_disposed || _isExiting)
		{
			return;
		}
		UpdateTrayVisuals();
		if (_settings.EnableInstantReplayOnStartup)
		{
			if (await _transitionLock.WaitAsync(0))
			{
				try
				{
					if (!_disposed && !_isExiting)
					{
						await StartInstantReplayCoreAsync();
					}
				}
				finally
				{
					_transitionLock.Release();
				}
			}
		}
		ScheduleIdleMemoryTrim();
	}

	private void RegisterHotkeys(bool notifyOnFailure = true)
	{
		List<HotkeyAction> failed = _hotkeyManager.RegisterAll(_settings.Hotkeys);
		if (failed.Count == 0 || !notifyOnFailure || _disposed)
		{
			return;
		}
		string preview = string.Join(", ", failed.Take(3).Select(AppSettings.GetHotkeyLabel));
		if (failed.Count > 3)
		{
			preview += $" (+{failed.Count - 3})";
		}
		NotifyUser(LocalizationService.T("notify.hotkey_conflict_title"), LocalizationService.T("notify.hotkey_conflict_body", preview), ToastKind.Warning, ToolTipIcon.Warning, 5000);
	}

	public void RefreshTrayLocalization()
	{
		RefreshMenuShortcuts();
		UpdateTrayVisuals();
	}

	private void RefreshMenuShortcuts()
	{
		_fullScreenItem.Text = LocalizationService.T("tray.full_screen") + S(HotkeyAction.FullScreenRecord);
		_regionItem.Text = LocalizationService.T("tray.region") + S(HotkeyAction.RegionRecord);
		_windowItem.Text = LocalizationService.T("tray.window") + S(HotkeyAction.WindowRecord);
		_quickGifItem.Text = LocalizationService.T("tray.quick_gif") + S(HotkeyAction.QuickGifRecord);
		_screenshotItem.Text = LocalizationService.T("tray.screenshot") + S(HotkeyAction.RegionScreenshot);
		_replayToggleItem.Text = LocalizationService.T(_instantReplayService.IsRunning ? "tray.replay_stop" : "tray.replay_start");
		_replaySaveItem.Text = LocalizationService.T("tray.replay_save_duration", FormatDurationShort(_settings.InstantReplayDurationSeconds)) + S(HotkeyAction.SaveInstantReplay);
		_pauseResumeItem.Text = LocalizationService.T(_recordingEngine.State == RecordingState.Paused ? "tray.resume" : "tray.pause") + S(HotkeyAction.PauseResume);
		_stopItem.Text = LocalizationService.T("tray.stop");
		_micMuteItem.Text = LocalizationService.T(_recordingEngine.IsMicMuted ? "tray.mic_muted" : "tray.mic_on") + S(HotkeyAction.ToggleMicMute);
		_annotationItem.Text = LocalizationService.T(IsOverlayActive(_annotationForm) ? "tray.annotation_close" : "tray.annotation_open") + S(HotkeyAction.ToggleAnnotation);
		_keystrokeItem.Text = LocalizationService.T(IsOverlayActive(_keystrokeForm) ? "tray.keystroke_close" : "tray.keystroke_open") + S(HotkeyAction.ToggleKeystrokeOverlay);
		_galleryItem.Text = LocalizationService.T("tray.gallery");
		_postCaptureItem.Text = LocalizationService.T("tray.post_capture");
		_openFolderItem.Text = LocalizationService.T("tray.open_folder");
		_settingsItem.Text = LocalizationService.T("tray.settings");
		_checkUpdatesItem.Text = LocalizationService.T("tray.check_updates");
		_exitItem.Text = LocalizationService.T("tray.exit");
		_profilesItem.Text = LocalizationService.T("tray.profiles");
		RebuildProfileMenu();

		string S(HotkeyAction a)
		{
			if (!_settings.Hotkeys.TryGetValue(a, out HotkeyBinding? value) || value == null || value.IsUnbound)
			{
				return string.Empty;
			}
			return "\t" + value.ToDisplayString();
		}
	}

	private void RebuildProfileMenu()
	{
		_profilesItem.DropDownItems.Clear();
		foreach (RecordingProfile profile in RecordingProfileService.GetAll(_settings))
		{
			string name = profile.Name;
			ToolStripMenuItem item = CreateMenuItem(RecordingProfileService.GetDisplayName(profile), (_, _) => RunSafeAsync(() => SwitchProfileAsync(name), "SwitchProfile"));
			item.Checked = string.Equals(_settings.ActiveProfileName, name, StringComparison.OrdinalIgnoreCase);
			_profilesItem.DropDownItems.Add(item);
		}
	}

	private async Task SwitchProfileAsync(string name)
	{
		if (_disposed || _isExiting)
		{
			return;
		}
		RecordingProfile? profile = RecordingProfileService.Find(_settings, name);
		if (profile == null)
		{
			return;
		}
		AppSettings updated = _settings.Clone();
		RecordingProfileService.Apply(profile, updated);
		await ApplyUpdatedSettingsAsync(updated);
		NotifyUser(LocalizationService.T("notify.profile_applied_title"), LocalizationService.T("notify.profile_applied_body", RecordingProfileService.GetDisplayName(profile)), ToastKind.Info, ToolTipIcon.Info, 2500);
	}

	private AppSettings GetStartSettings()
	{
		if (_sessionAutoStopSeconds is int seconds)
		{
			AppSettings session = _settings.Clone();
			session.AutoStopSeconds = RecordingTimerService.NormalizeSeconds(seconds);
			return session;
		}
		return _settings;
	}

	private void OnAutoStopTick()
	{
		if (_disposed || _isExiting)
		{
			return;
		}
		if (_recordingEngine.State == RecordingState.Idle)
		{
			_autoStopNotified = false;
			return;
		}
		if (!_recordingEngine.IsAutoStopDue)
		{
			return;
		}
		if (!_autoStopNotified)
		{
			_autoStopNotified = true;
			NotifyUser(LocalizationService.T("notify.autostop_title"), LocalizationService.T("notify.autostop_body", RecordingTimerService.FormatRemaining(TimeSpan.FromSeconds(_recordingEngine.AutoStopSeconds))), ToastKind.Info, ToolTipIcon.Info, 3000);
		}
		RunSafeAsync(StopRecordingAsync, "AutoStop");
	}

	private void HandleHotkey(HotkeyAction action)
	{
		if (_disposed || _isExiting)
		{
			return;
		}
		switch (action)
		{
		case HotkeyAction.FullScreenRecord:
			RunSafeAsync(() => ToggleOrStartModeAsync(CaptureMode.FullScreen), "Hotkey.FullScreenRecord");
			break;
		case HotkeyAction.RegionRecord:
			RunSafeAsync(() => ToggleOrStartModeAsync(CaptureMode.Region), "Hotkey.RegionRecord");
			break;
		case HotkeyAction.WindowRecord:
			RunSafeAsync(() => ToggleOrStartModeAsync(CaptureMode.Window), "Hotkey.WindowRecord");
			break;
		case HotkeyAction.QuickGifRecord:
			RunSafeAsync(() => ToggleOrStartModeAsync(CaptureMode.QuickGif), "Hotkey.QuickGifRecord");
			break;
		case HotkeyAction.RegionScreenshot:
			RunSafeAsync(TakeRegionScreenshotAsync, "Hotkey.RegionScreenshot");
			break;
		case HotkeyAction.SaveInstantReplay:
			RunSafeAsync(SaveInstantReplayAsync, "Hotkey.SaveInstantReplay");
			break;
		case HotkeyAction.PauseResume:
			RunSafeAsync(TogglePauseResumeAsync, "Hotkey.PauseResume");
			break;
		case HotkeyAction.ToggleMicMute:
			ToggleMicMute();
			break;
		case HotkeyAction.ToggleAnnotation:
			ToggleAnnotationOverlay();
			break;
		case HotkeyAction.ToggleKeystrokeOverlay:
			ToggleKeystrokeOverlay();
			break;
		}
	}

	private async Task ToggleOrStartModeAsync(CaptureMode mode)
	{
		if (_disposed || _isExiting)
		{
			return;
		}
		if (!await _transitionLock.WaitAsync(0))
		{
			return;
		}
		try
		{
			if (_disposed || _isExiting)
			{
				return;
			}
			RecordingState state = _recordingEngine.State;
			if ((uint)(state - 1) <= 1u)
			{
				await StopRecordingCoreAsync();
				return;
			}
			if (state != RecordingState.Idle)
			{
				return;
			}
			string? detectedApp = Win32.GetActiveApplicationName();
			string? activeApp = (_settings.OrganizeByActiveApp ? detectedApp : null);
			Rectangle targetRect;
			switch (mode)
			{
			default:
				return;
			case CaptureMode.FullScreen:
				targetRect = GetMonitorCaptureRect();
				break;
			case CaptureMode.Region:
			{
				using RegionSelectorForm regionSelectorForm = new RegionSelectorForm(LocalizationService.T("prompt.select_region"));
				if (regionSelectorForm.ShowDialog() != DialogResult.OK || regionSelectorForm.SelectedRegion.IsEmpty)
				{
					return;
				}
				targetRect = regionSelectorForm.SelectedRegion;
				break;
			}
			case CaptureMode.QuickGif:
			{
				using RegionSelectorForm gifSelectorForm = new RegionSelectorForm(LocalizationService.T("prompt.select_gif_region"));
				if (gifSelectorForm.ShowDialog() != DialogResult.OK || gifSelectorForm.SelectedRegion.IsEmpty)
				{
					return;
				}
				targetRect = gifSelectorForm.SelectedRegion;
				break;
			}
			case CaptureMode.Window:
			{
				using WindowPickerForm windowPickerForm = new WindowPickerForm();
				if (windowPickerForm.ShowDialog() != DialogResult.OK || windowPickerForm.SelectedWindowBounds.IsEmpty)
				{
					return;
				}
				targetRect = windowPickerForm.SelectedWindowBounds;
				nint hwnd = windowPickerForm.SelectedWindowHandle;
				if (hwnd != IntPtr.Zero)
				{
					if (Win32.IsIconic(hwnd))
					{
						Win32.ShowWindow(hwnd, Win32.SW_RESTORE);
						await Task.Delay(180);
						Rectangle restored = Win32.GetExtendedWindowBounds(hwnd);
						if (!restored.IsEmpty)
						{
							targetRect = Win32.NormalizeEvenRectangle(restored);
						}
					}
					Win32.SetForegroundWindow(hwnd);
					string? windowApp = Win32.GetProcessNameForWindow(hwnd);
					detectedApp = windowApp ?? detectedApp;
					if (_settings.OrganizeByActiveApp)
					{
						activeApp = windowApp ?? activeApp;
					}
				}
				break;
			}
			}
			if (_settings.EnableCountdown)
			{
				using CountdownOverlayForm countdownOverlayForm = new CountdownOverlayForm(targetRect);
				if (countdownOverlayForm.ShowDialog() != DialogResult.OK || countdownOverlayForm.WasCancelled)
				{
					return;
				}
			}
			if (_disposed || _isExiting)
			{
				return;
			}
			_resumeReplayAfterRecording = _instantReplayService.IsRunning;
			if (_resumeReplayAfterRecording)
			{
				await _instantReplayService.StopAsync();
			}
			_lastRecordingAppName = detectedApp;
			if (await _recordingEngine.StartAsync(mode, targetRect, GetStartSettings(), activeApp))
			{
				if (_settings.EnableSoundFeedback)
				{
					SoundFeedbackService.PlayRecordStart();
				}
				NotifyUser(LocalizationService.T("notify.recording_started"), $"{_settings.FrameRate} FPS • {_settings.VideoCodec}", ToastKind.Info, ToolTipIcon.Info, 2200);
			}
			else if (_resumeReplayAfterRecording)
			{
				_resumeReplayAfterRecording = false;
				await StartInstantReplayCoreAsync();
			}
		}
		finally
		{
			_transitionLock.Release();
		}
	}

	private async Task TakeRegionScreenshotAsync()
	{
		if (_disposed || _isExiting)
		{
			return;
		}
		if (!await _transitionLock.WaitAsync(0))
		{
			return;
		}
		try
		{
			string? detectedApp = Win32.GetActiveApplicationName();
			string? activeAppName = (_settings.OrganizeByActiveApp ? detectedApp : null);
			Rectangle region;
			using (RegionSelectorForm regionSelectorForm = new RegionSelectorForm(LocalizationService.T("prompt.select_screenshot_region"), normalizeEven: false))
			{
				if (regionSelectorForm.ShowDialog() != DialogResult.OK || regionSelectorForm.SelectedRegion.IsEmpty)
				{
					return;
				}
				region = regionSelectorForm.SelectedRegion;
			}
			await Task.Delay(45);
			string path = RecordingEngine.CaptureRegionScreenshot(region, _settings, activeAppName, out bool copiedToClipboard);
			string finalPath = ApplyFilenameTemplateSafe(path, "Shot", detectedApp, _settings.FrameRate, null);
			if (_settings.EnableSoundFeedback)
			{
				SoundFeedbackService.PlayScreenshot();
			}
			string statusSuffix = copiedToClipboard ? LocalizationService.T("notify.screenshot_clipboard") : LocalizationService.T("notify.screenshot_saved");
			NotifyUser(LocalizationService.T("notify.screenshot_taken"), Path.GetFileName(finalPath) + statusSuffix, ToastKind.Success, ToolTipIcon.Info);
			ScheduleStorageCleanup(finalPath);
		}
		catch (Exception ex)
		{
			AppLogger.Error("TakeRegionScreenshotAsync failed", ex);
			NotifyUser(LocalizationService.T("notify.screenshot_error"), ex.Message, ToastKind.Error, ToolTipIcon.Error);
		}
		finally
		{
			_transitionLock.Release();
		}
	}

	private async Task TogglePauseResumeAsync()
	{
		if (_disposed || _isExiting || !await _transitionLock.WaitAsync(0))
		{
			return;
		}
		try
		{
			if (_recordingEngine.State == RecordingState.Recording)
			{
				await _recordingEngine.PauseAsync();
			}
			else if (_recordingEngine.State == RecordingState.Paused)
			{
				await _recordingEngine.ResumeAsync();
			}
		}
		finally
		{
			_transitionLock.Release();
		}
	}

	private async Task StopRecordingAsync()
	{
		if (_disposed || !await _transitionLock.WaitAsync(0))
		{
			return;
		}
		try
		{
			await StopRecordingCoreAsync();
		}
		finally
		{
			_transitionLock.Release();
		}
	}

	private async Task StopRecordingCoreAsync()
	{
		RecordingState state = _recordingEngine.State;
		if ((uint)(state - 1) <= 1u)
		{
			if (_settings.EnableSoundFeedback)
			{
				SoundFeedbackService.PlayRecordStop();
			}
			await _recordingEngine.StopAsync();
		}
	}

	private void ToggleMicMute()
	{
		_recordingEngine.IsMicMuted = !_recordingEngine.IsMicMuted;
	}

	private async Task ToggleInstantReplayAsync()
	{
		if (_disposed || _isExiting || !await _transitionLock.WaitAsync(0))
		{
			return;
		}
		try
		{
			if (_instantReplayService.IsRunning)
			{
				await _instantReplayService.StopAsync();
				NotifyUser(LocalizationService.T("notify.replay_stopped_title"), LocalizationService.T("notify.replay_stopped_body"), ToastKind.Info, ToolTipIcon.Info, 2200);
			}
			else
			{
				await StartInstantReplayCoreAsync();
			}
		}
		finally
		{
			_transitionLock.Release();
		}
	}

	private async Task<bool> StartInstantReplayCoreAsync()
	{
		if (_disposed || _isExiting || _recordingEngine.State != RecordingState.Idle)
		{
			return false;
		}
		Rectangle monitorCaptureRect = GetMonitorCaptureRect();
		bool started = await _instantReplayService.StartAsync(monitorCaptureRect, _settings);
		if (started)
		{
			string value = FormatDurationLong(_settings.InstantReplayDurationSeconds);
			NotifyUser(LocalizationService.T("notify.replay_active_title"), LocalizationService.T("notify.replay_active_body", value, _settings.FrameRate), ToastKind.Info, ToolTipIcon.Info, 3000);
		}
		return started;
	}

	private async Task SaveInstantReplayAsync()
	{
		if (_disposed || _isExiting || !await _transitionLock.WaitAsync(0))
		{
			return;
		}
		try
		{
			if (!_instantReplayService.IsRunning)
			{
				if (_recordingEngine.State != RecordingState.Idle)
				{
					NotifyUser(LocalizationService.T("notify.replay_title"), LocalizationService.T("notify.replay_busy"), ToastKind.Info, ToolTipIcon.Info);
				}
				else if (await StartInstantReplayCoreAsync())
				{
					NotifyUser(LocalizationService.T("notify.replay_started_title"), LocalizationService.T("notify.replay_started_body", FormatDurationLong(_settings.InstantReplayDurationSeconds)), ToastKind.Info, ToolTipIcon.Info, 4000);
				}
				return;
			}
			string? detectedApp = Win32.GetActiveApplicationName();
			string? activeAppName = (_settings.OrganizeByActiveApp ? detectedApp : null);
			ReplaySaveResult? replaySaveResult = await _instantReplayService.SaveReplayAsync(_settings, activeAppName);
			if (replaySaveResult != null)
			{
				string resolvedEncoder = _encoderDetector.ResolveEncoder(_settings.PreferredEncoder, _settings.VideoCodec);
				string finalPath = ApplyFilenameTemplateSafe(replaySaveResult.FilePath, "Replay", detectedApp, _settings.FrameRate, resolvedEncoder);
				_lastCompletedOutputPath = finalPath;
				if (_settings.EnableSoundFeedback)
				{
					SoundFeedbackService.PlayReplaySaved();
				}
				string text = FormatDurationLong(replaySaveResult.SavedSeconds);
				string fileName = Path.GetFileName(finalPath);
				NotifyUser(LocalizationService.T("notify.replay_saved_title", text), $"{fileName}  •  {replaySaveResult.ElapsedMs} ms", ToastKind.Success, ToolTipIcon.Info, 4200);
				ScheduleStorageCleanup(finalPath);
				if (_settings.ShowPostCaptureOnFinish)
				{
					OpenPostCaptureForm(finalPath);
				}
			}
			else
			{
				NotifyUser(LocalizationService.T("notify.replay_title"), LocalizationService.T("notify.replay_insufficient_buffer"), ToastKind.Warning, ToolTipIcon.Warning);
			}
		}
		finally
		{
			_transitionLock.Release();
		}
	}

	private static bool IsOverlayActive(Form? form) => form != null && !form.IsDisposed;

	private void CloseAnnotationOverlay()
	{
		AnnotationOverlayForm? form = _annotationForm;
		_annotationForm = null;
		if (form != null && !form.IsDisposed)
		{
			form.Close();
			if (!form.IsDisposed)
			{
				form.Dispose();
			}
		}
		ScheduleIdleMemoryTrim();
	}

	private void CloseKeystrokeOverlay()
	{
		KeystrokeOverlayForm? form = _keystrokeForm;
		_keystrokeForm = null;
		if (form != null && !form.IsDisposed)
		{
			form.Close();
			if (!form.IsDisposed)
			{
				form.Dispose();
			}
		}
		ScheduleIdleMemoryTrim();
	}

	private void ToggleAnnotationOverlay()
	{
		if (IsOverlayActive(_annotationForm))
		{
			CloseAnnotationOverlay();
		}
		else
		{
			AnnotationOverlayForm form = new AnnotationOverlayForm();
			form.ClosedByUser += () =>
			{
				if (ReferenceEquals(_annotationForm, form))
				{
					_annotationForm = null;
				}
				if (!form.IsDisposed)
				{
					form.Dispose();
				}
				RefreshMenuShortcuts();
				_hudForm?.UpdateToolToggles(IsOverlayActive(_annotationForm), IsOverlayActive(_keystrokeForm));
				ScheduleIdleMemoryTrim();
			};
			_annotationForm = form;
			form.Show();
		}
		RefreshMenuShortcuts();
		_hudForm?.UpdateToolToggles(IsOverlayActive(_annotationForm), IsOverlayActive(_keystrokeForm));
	}

	private void ToggleKeystrokeOverlay()
	{
		if (IsOverlayActive(_keystrokeForm))
		{
			CloseKeystrokeOverlay();
		}
		else
		{
			KeystrokeOverlayForm form = new KeystrokeOverlayForm();
			form.FormClosed += (_, _) =>
			{
				if (ReferenceEquals(_keystrokeForm, form))
				{
					_keystrokeForm = null;
				}
				if (!form.IsDisposed)
				{
					form.Dispose();
				}
				RefreshMenuShortcuts();
				_hudForm?.UpdateToolToggles(IsOverlayActive(_annotationForm), IsOverlayActive(_keystrokeForm));
				ScheduleIdleMemoryTrim();
			};
			_keystrokeForm = form;
			form.Show();
		}
		RefreshMenuShortcuts();
		_hudForm?.UpdateToolToggles(IsOverlayActive(_annotationForm), IsOverlayActive(_keystrokeForm));
	}

	private void OnRecordingStateChanged(RecordingState state)
	{
		if (_disposed)
		{
			return;
		}
		bool isRecordingOrPaused = (uint)(state - 1) <= 1u;
		_pauseResumeItem.Visible = isRecordingOrPaused;
		_stopItem.Visible = isRecordingOrPaused;
		_fullScreenItem.Enabled = !isRecordingOrPaused;
		_regionItem.Enabled = !isRecordingOrPaused;
		_windowItem.Enabled = !isRecordingOrPaused;
		_quickGifItem.Enabled = !isRecordingOrPaused;
		if (isRecordingOrPaused && _settings.ShowHudDuringRecording)
		{
			if (_hudForm == null || _hudForm.IsDisposed)
			{
				_hudForm = new RecordingHudForm(() => _recordingEngine.Elapsed, _recordingEngine.IsMicMuted, IsOverlayActive(_annotationForm), IsOverlayActive(_keystrokeForm), () => _recordingEngine.Remaining);
				_hudForm.PauseResumeClicked += () => RunSafeAsync(TogglePauseResumeAsync, "Hud.PauseResume");
				_hudForm.MicMuteClicked += ToggleMicMute;
				_hudForm.AnnotationClicked += ToggleAnnotationOverlay;
				_hudForm.KeystrokeClicked += ToggleKeystrokeOverlay;
				_hudForm.StopClicked += () => RunSafeAsync(StopRecordingAsync, "Hud.Stop");
				_hudForm.Show();
			}
			_hudForm.UpdateState(state);
		}
		else if (!isRecordingOrPaused && _hudForm != null)
		{
			RecordingHudForm hud = _hudForm;
			_hudForm = null;
			if (!hud.IsDisposed)
			{
				hud.Close();
				if (!hud.IsDisposed)
				{
					hud.Dispose();
				}
			}
		}
		if (state == RecordingState.Idle)
		{
			CloseAnnotationOverlay();
			ScheduleIdleMemoryTrim();
			if (_resumeReplayAfterRecording && !_isExiting)
			{
				_resumeReplayAfterRecording = false;
				RunSafeAsync(async () =>
				{
					await _transitionLock.WaitAsync();
					try
					{
						await StartInstantReplayCoreAsync();
					}
					finally
					{
						_transitionLock.Release();
					}
				}, "ResumeInstantReplay");
			}
		}
		RefreshMenuShortcuts();
		UpdateTrayVisuals();
	}

	private void OnMicMuteChanged(bool muted)
	{
		if (!_disposed)
		{
			_hudForm?.UpdateMicMuted(muted);
			RefreshMenuShortcuts();
		}
	}

	private void OnRecordingCompleted(string outputPath)
	{
		if (_disposed)
		{
			return;
		}
		string modeLabel = _recordingEngine.ActiveMode switch
		{
			CaptureMode.QuickGif => "GIF",
			CaptureMode.Region => "Region",
			CaptureMode.Window => "Window",
			_ => "Screen",
		};
		int fps = (_recordingEngine.ActiveMode == CaptureMode.QuickGif ? _settings.GifFrameRate : _settings.FrameRate);
		string resolvedEncoder = _encoderDetector.ResolveEncoder(_settings.PreferredEncoder, _settings.VideoCodec);
		string finalPath = ApplyFilenameTemplateSafe(outputPath, modeLabel, _lastRecordingAppName, fps, resolvedEncoder);
		_lastCompletedOutputPath = finalPath;
		NotifyUser(LocalizationService.T("notify.recording_completed"), Path.GetFileName(finalPath), ToastKind.Success, ToolTipIcon.Info, 3600);
		ScheduleStorageCleanup(finalPath);
		if (_settings.ShowPostCaptureOnFinish)
		{
			OpenPostCaptureForm(finalPath);
		}
		else
		{
			ScheduleIdleMemoryTrim();
		}
	}

	private void OnInstantReplayStateChanged(bool running)
	{
		if (!_disposed)
		{
			_replayToggleItem.Text = LocalizationService.T(running ? "tray.replay_stop" : "tray.replay_start");
			_replaySaveItem.Enabled = running;
			UpdateTrayVisuals();
		}
	}

	private void UpdateTrayVisuals()
	{
		if (_disposed)
		{
			return;
		}
		string resolvedEncoder = _encoderDetector.ResolveEncoder(_settings.PreferredEncoder, _settings.VideoCodec);
		string displayName = resolvedEncoder.Equals("auto", StringComparison.OrdinalIgnoreCase)
			? LocalizationService.T("encoder.auto")
			: EncoderDetector.GetDisplayName(resolvedEncoder);
		TrayIconStatus key;
		string text;
		if (_recordingEngine.State == RecordingState.Recording)
		{
			key = TrayIconStatus.Recording;
			text = LocalizationService.T("tray.status.recording", _settings.FrameRate);
		}
		else if (_recordingEngine.State == RecordingState.Paused)
		{
			key = TrayIconStatus.Paused;
			text = LocalizationService.T("tray.status.paused");
		}
		else if (_recordingEngine.State == RecordingState.Finalizing)
		{
			key = TrayIconStatus.Paused;
			text = LocalizationService.T("tray.status.finalizing");
		}
		else if (_instantReplayService.IsRunning)
		{
			key = TrayIconStatus.InstantReplayActive;
			text = LocalizationService.T("tray.status.replay", FormatDurationShort(_settings.InstantReplayDurationSeconds), _settings.FrameRate);
		}
		else
		{
			key = TrayIconStatus.Ready;
			text = LocalizationService.T("tray.status.ready", displayName);
		}
		_trayIcon.Icon = GetOrCreateStatusIcon(key);
		_trayIcon.Text = ((text.Length > 63) ? text.Substring(0, 63) : text);
		_statusHeaderItem.Text = text;
	}

	internal Icon GetOrCreateStatusIcon(TrayIconStatus status)
	{
		if (!_statusIcons.TryGetValue(status, out Icon? icon))
		{
			icon = TrayIconFactory.CreateStatusIcon(status);
			_statusIcons[status] = icon;
		}
		return icon;
	}

	private void OpenGalleryForm()
	{
		if (_disposed || _isExiting)
		{
			return;
		}
		if (_galleryForm != null && !_galleryForm.IsDisposed)
		{
			_galleryForm.Activate();
			return;
		}
		RecordingsGalleryForm form = new RecordingsGalleryForm(_settings.OutputDirectory, path => OpenPostCaptureForm(path));
		form.FormClosed += (_, _) =>
		{
			if (ReferenceEquals(_galleryForm, form))
			{
				_galleryForm = null;
			}
			if (!form.IsDisposed)
			{
				form.Dispose();
			}
			ScheduleIdleMemoryTrim();
		};
		_galleryForm = form;
		form.Show();
		form.Activate();
	}

	private void OpenPostCaptureForm(string? filePath)
	{
		if (_disposed || _isExiting)
		{
			return;
		}
		if (_postCaptureForm != null && !_postCaptureForm.IsDisposed)
		{
			PostCaptureForm prev = _postCaptureForm;
			_postCaptureForm = null;
			prev.Close();
			if (!prev.IsDisposed)
			{
				prev.Dispose();
			}
		}
		string resolvedEncoder = _encoderDetector.ResolveEncoder(_settings.PreferredEncoder, _settings.VideoCodec);
		PostCaptureForm form = new PostCaptureForm(filePath, resolvedEncoder);
		form.FormClosed += (_, _) =>
		{
			if (ReferenceEquals(_postCaptureForm, form))
			{
				_postCaptureForm = null;
			}
			if (!form.IsDisposed)
			{
				form.Dispose();
			}
			ScheduleIdleMemoryTrim();
		};
		_postCaptureForm = form;
		form.Show();
		form.Activate();
	}

	private void OpenSettingsForm()
	{
		if (_disposed || _isExiting)
		{
			return;
		}
		if (_settingsForm != null && !_settingsForm.IsDisposed)
		{
			_settingsForm.Activate();
			return;
		}
		_hotkeyManager.UnregisterAll();
		SettingsForm form = new SettingsForm(_settings, _encoderDetector);
		form.FormClosed += (_, _) =>
		{
			AppSettings? updatedToApply = null;
			try
			{
				if (form.DialogResult == DialogResult.OK)
				{
					updatedToApply = form.ResultSettings;
				}
			}
			finally
			{
				if (ReferenceEquals(_settingsForm, form))
				{
					_settingsForm = null;
				}
				if (!form.IsDisposed)
				{
					form.Dispose();
				}
				RegisterHotkeys(notifyOnFailure: true);
				RefreshTrayLocalization();
				ScheduleIdleMemoryTrim();
			}
			if (updatedToApply != null)
			{
				RunSafeAsync(() => ApplyUpdatedSettingsAsync(updatedToApply), "ApplyUpdatedSettings");
			}
		};
		_settingsForm = form;
		form.Show();
		form.Activate();
	}

	private async Task ApplyUpdatedSettingsAsync(AppSettings updated)
	{
		bool replayConfigChanged =
			_settings.PreferredEncoder != updated.PreferredEncoder ||
			_settings.VideoCodec != updated.VideoCodec ||
			_settings.EncoderPreset != updated.EncoderPreset ||
			_settings.Quality != updated.Quality ||
			_settings.FrameRate != updated.FrameRate ||
			_settings.MonitorMode != updated.MonitorMode ||
			_settings.CaptureCursor != updated.CaptureCursor ||
			_settings.RecordSystemAudio != updated.RecordSystemAudio ||
			_settings.RecordMicrophone != updated.RecordMicrophone ||
			_settings.SystemAudioDeviceId != updated.SystemAudioDeviceId ||
			_settings.MicrophoneDeviceId != updated.MicrophoneDeviceId ||
			_settings.AudioBitrateKbps != updated.AudioBitrateKbps ||
			_settings.SystemAudioGainPercent != updated.SystemAudioGainPercent ||
			_settings.MicrophoneGainPercent != updated.MicrophoneGainPercent ||
			_settings.EnableMicNoiseGate != updated.EnableMicNoiseGate ||
			_settings.MicNoiseGateThresholdDb != updated.MicNoiseGateThresholdDb ||
			_settings.EnableMultiTrackAudio != updated.EnableMultiTrackAudio ||
			_settings.InstantReplayDurationSeconds != updated.InstantReplayDurationSeconds;

		_settings.OutputDirectory = updated.OutputDirectory;
		_settings.PreferredEncoder = updated.PreferredEncoder;
		_settings.VideoCodec = updated.VideoCodec;
		_settings.EncoderPreset = updated.EncoderPreset;
		_settings.Quality = updated.Quality;
		_settings.FrameRate = updated.FrameRate;
		_settings.GifFrameRate = updated.GifFrameRate;
		_settings.GifMaxWidth = updated.GifMaxWidth;
		_settings.MonitorMode = updated.MonitorMode;
		_settings.CaptureCursor = updated.CaptureCursor;
		_settings.RecordSystemAudio = updated.RecordSystemAudio;
		_settings.RecordMicrophone = updated.RecordMicrophone;
		_settings.SystemAudioDeviceId = updated.SystemAudioDeviceId;
		_settings.MicrophoneDeviceId = updated.MicrophoneDeviceId;
		_settings.AudioBitrateKbps = updated.AudioBitrateKbps;
		_settings.SystemAudioGainPercent = updated.SystemAudioGainPercent;
		_settings.MicrophoneGainPercent = updated.MicrophoneGainPercent;
		_settings.EnableMicNoiseGate = updated.EnableMicNoiseGate;
		_settings.MicNoiseGateThresholdDb = updated.MicNoiseGateThresholdDb;
		_settings.EnableMultiTrackAudio = updated.EnableMultiTrackAudio;
		_settings.EnableInstantReplayOnStartup = updated.EnableInstantReplayOnStartup;
		_settings.InstantReplayDurationSeconds = updated.InstantReplayDurationSeconds;
		_settings.ShowHudDuringRecording = updated.ShowHudDuringRecording;
		_settings.ShowPostCaptureOnFinish = updated.ShowPostCaptureOnFinish;
		_settings.ShowTrayNotifications = updated.ShowTrayNotifications;
		_settings.EnableToastNotifications = updated.EnableToastNotifications;
		_settings.EnableSoundFeedback = updated.EnableSoundFeedback;
		_settings.EnableCountdown = updated.EnableCountdown;
		_settings.OrganizeByActiveApp = updated.OrganizeByActiveApp;
		_settings.FilenameTemplate = updated.FilenameTemplate;
		_settings.MaxStorageMb = updated.MaxStorageMb;
		_settings.AutoCleanupOldRecordings = updated.AutoCleanupOldRecordings;
		_settings.StartWithWindows = updated.StartWithWindows;
		_settings.Language = updated.Language;
		_settings.Hotkeys = updated.Hotkeys;
		_settings.AutoStopSeconds = updated.AutoStopSeconds;
		_settings.ActiveProfileName = updated.ActiveProfileName;
		_settings.CustomProfiles = updated.CustomProfiles;
		_settings.EnsureDefaults();
		LocalizationService.SetLanguage(_settings.Language);
		_settings.Save();
		RegisterHotkeys(notifyOnFailure: true);
		RefreshTrayLocalization();

		if (_disposed || _isExiting || _recordingEngine.State != RecordingState.Idle)
		{
			return;
		}
		await _transitionLock.WaitAsync();
		try
		{
			if (_disposed || _isExiting || _recordingEngine.State != RecordingState.Idle)
			{
				return;
			}
			if (_instantReplayService.IsRunning && replayConfigChanged)
			{
				await _instantReplayService.StopAsync();
				await StartInstantReplayCoreAsync();
			}
			else if (!_instantReplayService.IsRunning && _settings.EnableInstantReplayOnStartup)
			{
				await StartInstantReplayCoreAsync();
			}
		}
		finally
		{
			_transitionLock.Release();
		}
	}

	private Rectangle GetMonitorCaptureRect()
	{
		return _settings.MonitorMode switch
		{
			MonitorSelectionMode.AllMonitors => Win32.NormalizeEvenRectangle(SystemInformation.VirtualScreen),
			MonitorSelectionMode.CursorMonitor => Win32.NormalizeEvenRectangle(Screen.FromPoint(Cursor.Position).Bounds),
			_ => Win32.NormalizeEvenRectangle(Screen.PrimaryScreen?.Bounds ?? SystemInformation.VirtualScreen),
		};
	}

	private void OpenOutputDirectory()
	{
		try
		{
			Directory.CreateDirectory(_settings.OutputDirectory);
			using Process? proc = Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_settings.OutputDirectory}\"")
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			AppLogger.Error("OpenOutputDirectory failed", ex);
			NotifyUser(LocalizationService.T("notify.open_folder_error"), ex.Message, ToastKind.Error, ToolTipIcon.Error);
		}
	}

	private async Task CheckForUpdatesAsync()
	{
		if (_disposed || _isExiting || _isCheckingUpdates)
		{
			return;
		}
		_isCheckingUpdates = true;
		_checkUpdatesItem.Enabled = false;
		try
		{
			string currentVersion = CliArguments.GetAppVersion();
			UpdateCheckResult result = await UpdateCheckService.CheckLatestReleaseAsync(currentVersion);
			if (_disposed || _isExiting)
			{
				return;
			}
			if (!result.Success)
			{
				NotifyUser(
					LocalizationService.T("update.title"),
					LocalizationService.T("update.check_failed", result.ErrorMessage ?? "Unknown error"),
					ToastKind.Warning,
					ToolTipIcon.Warning,
					4500);
				return;
			}
			if (result.UpdateAvailable)
			{
				string latestLabel = string.IsNullOrWhiteSpace(result.LatestVersion) ? "2.2+" : result.LatestVersion;
				string prompt = LocalizationService.T("update.available_prompt", latestLabel, result.CurrentVersion);
				if (MessageBox.Show(prompt, LocalizationService.T("update.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
				{
					string targetUrl = (!string.IsNullOrWhiteSpace(result.ReleaseUrl) && result.ReleaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
						? result.ReleaseUrl
						: UpdateCheckService.ReleasesPageUrl;
					try
					{
						using Process? proc = Process.Start(new ProcessStartInfo(targetUrl) { UseShellExecute = true });
					}
					catch (Exception ex)
					{
						AppLogger.Error("Opening update release URL failed", ex);
						NotifyUser(LocalizationService.T("notify.error_title"), ex.Message, ToastKind.Error, ToolTipIcon.Error);
					}
				}
			}
			else
			{
				NotifyUser(
					LocalizationService.T("update.title"),
					LocalizationService.T("update.up_to_date", result.CurrentVersion),
					ToastKind.Success,
					ToolTipIcon.Info,
					3500);
			}
		}
		finally
		{
			_isCheckingUpdates = false;
			if (!_disposed)
			{
				_checkUpdatesItem.Enabled = true;
			}
		}
	}

	private string ApplyFilenameTemplateSafe(string savedPath, string modeLabel, string? activeAppName, int fps, string? encoder)
	{
		if (string.IsNullOrWhiteSpace(savedPath) || !File.Exists(savedPath))
		{
			return savedPath;
		}
		string stem = Path.GetFileNameWithoutExtension(savedPath);
		if (stem.Contains("_part", StringComparison.OrdinalIgnoreCase))
		{
			return savedPath;
		}
		try
		{
			string dir = Path.GetDirectoryName(savedPath) ?? _settings.OutputDirectory;
			string ext = Path.GetExtension(savedPath);
			string targetPath = FilenameTemplateService.BuildUniquePath(
				dir,
				_settings.FilenameTemplate,
				ext,
				DateTime.Now,
				modeLabel,
				activeAppName,
				fps,
				encoder);
			if (string.Equals(Path.GetFullPath(savedPath), Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase))
			{
				return savedPath;
			}
			File.Move(savedPath, targetPath);
			return targetPath;
		}
		catch (Exception ex)
		{
			AppLogger.Error($"ApplyFilenameTemplateSafe failed for '{savedPath}'", ex);
			return savedPath;
		}
	}

	private void ScheduleStorageCleanup(string excludePath)
	{
		if (_disposed || _isExiting || !_settings.AutoCleanupOldRecordings || _settings.MaxStorageMb <= 0)
		{
			return;
		}
		string rootDir = _settings.OutputDirectory;
		int maxStorageMb = _settings.MaxStorageMb;
		_ = Task.Run(() =>
		{
			try
			{
				StorageCleanupResult cleanup = StorageMaintenanceService.PruneOldRecordings(rootDir, maxStorageMb, new[] { excludePath });
				if (cleanup.DeletedFiles > 0)
				{
					AppLogger.Info($"Auto-cleanup removed {cleanup.DeletedFiles} old capture(s), freed {cleanup.FreedMegabytes:F1} MB.");
				}
			}
			catch (Exception ex)
			{
				AppLogger.Error("ScheduleStorageCleanup failed", ex);
			}
		});
	}

	private void NotifyUser(string title, string text, ToastKind toastKind, ToolTipIcon trayIcon, int toastMs = 3400)
	{
		if (_disposed)
		{
			return;
		}
		if (Environment.CurrentManagedThreadId != _uiThreadId)
		{
			PostToUi(() => ShowNotificationOnUi(title, text, toastKind, trayIcon, toastMs));
			return;
		}
		ShowNotificationOnUi(title, text, toastKind, trayIcon, toastMs);
	}

	private void ShowNotificationOnUi(string title, string text, ToastKind toastKind, ToolTipIcon trayIcon, int toastMs)
	{
		if (_disposed)
		{
			return;
		}
		if (_settings.EnableToastNotifications)
		{
			ToastNotificationForm.ShowToast(title, text, toastKind, toastMs);
		}
		if (_settings.ShowTrayNotifications)
		{
			_trayIcon.BalloonTipTitle = title.Length > 63 ? title.Substring(0, 63) : title;
			_trayIcon.BalloonTipText = text.Length > 255 ? text.Substring(0, 255) : text;
			_trayIcon.BalloonTipIcon = trayIcon;
			_trayIcon.ShowBalloonTip(2500);
		}
	}

	private static string FormatDurationShort(int seconds)
	{
		if (seconds >= 60 && seconds % 60 == 0)
		{
			return LocalizationService.T("duration.short_minutes", seconds / 60);
		}
		return LocalizationService.T("duration.short_seconds", seconds);
	}

	private static string FormatDurationLong(int seconds)
	{
		if (seconds < 60 || seconds % 60 != 0)
		{
			if (seconds > 60)
			{
				return LocalizationService.T("duration.long_minutes_seconds", seconds / 60, seconds % 60);
			}
			return LocalizationService.T("duration.long_seconds", seconds);
		}
		return LocalizationService.T("duration.long_minutes", seconds / 60);
	}

	private bool IsCompletelyIdle()
	{
		return _recordingEngine.State == RecordingState.Idle
			&& !IsOverlayActive(_annotationForm)
			&& !IsOverlayActive(_keystrokeForm)
			&& !IsOverlayActive(_settingsForm)
			&& !IsOverlayActive(_postCaptureForm)
			&& !IsOverlayActive(_galleryForm);
	}

	private void ScheduleIdleMemoryTrim(int delayMs = 2500)
	{
		if (_disposed || _isExiting)
		{
			return;
		}
		CancellationTokenSource? prev = _idleTrimCts;
		if (prev != null)
		{
			try
			{
				prev.Cancel();
			}
			catch
			{
			}
			prev.Dispose();
		}
		CancellationTokenSource cts = new CancellationTokenSource();
		_idleTrimCts = cts;
		CancellationToken token = cts.Token;
		_ = Task.Run(async () =>
		{
			try
			{
				await Task.Delay(delayMs, token).ConfigureAwait(false);
				if (!token.IsCancellationRequested && !_disposed && !_isExiting)
				{
					PostToUi(() =>
					{
						if (!_disposed && !_isExiting && IsCompletelyIdle())
						{
							Win32.TrimWorkingSet();
						}
					});
				}
			}
			catch (OperationCanceledException)
			{
			}
			catch
			{
			}
		}, token);
	}

	private void PostToUi(Action action)
	{
		if (_disposed)
		{
			return;
		}
		_uiContext.Post(_ =>
		{
			if (!_disposed)
			{
				try
				{
					action();
				}
				catch (Exception ex)
				{
					AppLogger.Error("PostToUi callback failed", ex);
				}
			}
		}, null);
	}

	private void OnSessionEnding(object? sender, SessionEndingEventArgs e)
	{
		AppLogger.Info($"Windows session ending (reason={e.Reason}); flushing active capture.");
		StopAllCaptureSynchronously(TimeSpan.FromSeconds(5));
	}

	private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
	{
		if (e.Mode == PowerModes.Suspend)
		{
			AppLogger.Info("System suspending; stopping active capture and instant replay.");
			_resumeReplayAfterSuspend = _instantReplayService.IsRunning;
			StopAllCaptureSynchronously(TimeSpan.FromSeconds(5));
		}
		else if (e.Mode == PowerModes.Resume)
		{
			AppLogger.Info("System resumed from suspend.");
			if (_resumeReplayAfterSuspend && !_disposed && !_isExiting)
			{
				_resumeReplayAfterSuspend = false;
				PostToUi(() => RunSafeAsync(async () =>
				{
					await Task.Delay(1200);
					if (await _transitionLock.WaitAsync(0))
					{
						try
						{
							await StartInstantReplayCoreAsync();
						}
						finally
						{
							_transitionLock.Release();
						}
					}
				}, "ResumeReplayAfterPower"));
			}
		}
	}

	private void OnApplicationExit(object? sender, EventArgs e)
	{
		if (!_isExiting)
		{
			StopAllCaptureSynchronously(TimeSpan.FromSeconds(4));
		}
	}

	public void ForceEmergencyCleanup()
	{
		StopAllCaptureSynchronously(TimeSpan.FromSeconds(3));
	}

	private void StopAllCaptureSynchronously(TimeSpan timeout)
	{
		try
		{
			Task stopTask = Task.Run(async () =>
			{
				if (_recordingEngine.State != RecordingState.Idle)
				{
					await _recordingEngine.StopAsync().ConfigureAwait(false);
				}
				if (_instantReplayService.IsRunning)
				{
					await _instantReplayService.StopAsync().ConfigureAwait(false);
				}
			});
			stopTask.Wait(timeout);
		}
		catch (Exception ex)
		{
			AppLogger.Error("StopAllCaptureSynchronously failed", ex);
		}
	}

	private async Task ExitApplicationAsync()
	{
		if (_isExiting)
		{
			return;
		}
		_isExiting = true;
		await _transitionLock.WaitAsync();
		try
		{
			if (_recordingEngine.State != RecordingState.Idle)
			{
				await _recordingEngine.StopAsync();
			}
			if (_instantReplayService.IsRunning)
			{
				await _instantReplayService.StopAsync();
			}
		}
		catch (Exception ex)
		{
			AppLogger.Error("Error during ExitApplicationAsync", ex);
		}
		finally
		{
			_transitionLock.Release();
		}
		ExitThread();
	}

	protected override void Dispose(bool disposing)
	{
		if (!_disposed && disposing)
		{
			_disposed = true;
			_isExiting = true;
			try
			{
				_idleTrimCts?.Cancel();
			}
			catch
			{
			}
			_idleTrimCts?.Dispose();
			_idleTrimCts = null;
			SystemEvents.SessionEnding -= OnSessionEnding;
			SystemEvents.PowerModeChanged -= OnPowerModeChanged;
			Application.ApplicationExit -= OnApplicationExit;

			StopAllCaptureSynchronously(TimeSpan.FromSeconds(3));

			_autoStopTimer.Stop();
			_autoStopTimer.Dispose();
			_hotkeyManager.Dispose();
			_hudForm?.Dispose();
			_annotationForm?.Dispose();
			_keystrokeForm?.Dispose();
			_settingsForm?.Dispose();
			_postCaptureForm?.Dispose();
			_galleryForm?.Dispose();
			_recordingEngine.Dispose();
			_instantReplayService.Dispose();
			_trayIcon.Visible = false;
			_trayIcon.Dispose();
			_trayMenu.Dispose();
			foreach (Icon value in _statusIcons.Values)
			{
				value.Dispose();
			}
			_statusIcons.Clear();
			_transitionLock.Dispose();
		}
		base.Dispose(disposing);
	}
}
