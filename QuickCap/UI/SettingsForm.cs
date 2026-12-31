using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Native;
using QuickCap.Services;

namespace QuickCap.UI;

public sealed class SettingsForm : Form
{
	private sealed record ComboItem(string Value, string Label)
	{
		public override string ToString()
		{
			return Label;
		}
	}

	private sealed class HotkeyCaptureBox : Control
	{
		private bool _focused;

		private bool _hovered;

		public HotkeyBinding Binding { get; private set; }

		public HotkeyCaptureBox(HotkeyBinding initial)
		{
			Binding = initial.Clone();
			SetStyle(ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
			Cursor = Cursors.Hand;
			Font = DarkTheme.FontHotkeyBox;
		}

		public void SetBinding(HotkeyBinding binding)
		{
			Binding = binding.Clone();
			Invalidate();
		}

		protected override bool IsInputKey(Keys keyData)
		{
			return true;
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			_hovered = true;
			Invalidate();
			base.OnMouseEnter(e);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			_hovered = false;
			Invalidate();
			base.OnMouseLeave(e);
		}

		protected override void OnClick(EventArgs e)
		{
			Focus();
			base.OnClick(e);
		}

		protected override void OnGotFocus(EventArgs e)
		{
			_focused = true;
			Invalidate();
			base.OnGotFocus(e);
		}

		protected override void OnLostFocus(EventArgs e)
		{
			_focused = false;
			Invalidate();
			base.OnLostFocus(e);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			e.SuppressKeyPress = true;
			e.Handled = true;
			if (e.KeyCode == Keys.Escape && !e.Control && !e.Shift && !e.Alt)
			{
				Parent?.Focus();
				return;
			}
			if (e.KeyCode == Keys.Back || e.KeyCode == Keys.Delete)
			{
				Binding = new HotkeyBinding(0u, Keys.None);
				Invalidate();
				return;
			}
			Keys keyCode = e.KeyCode;
			bool isModOnly = (keyCode >= Keys.ShiftKey && keyCode <= Keys.Menu) || keyCode == Keys.LWin || keyCode == Keys.RWin || (keyCode >= Keys.LShiftKey && keyCode <= Keys.RMenu);
			if (!isModOnly)
			{
				uint num = 0u;
				if (e.Control)
				{
					num |= 2;
				}
				if (e.Shift)
				{
					num |= 4;
				}
				if (e.Alt)
				{
					num |= 1;
				}
				bool isSingleSafeKey = (keyCode >= Keys.F1 && keyCode <= Keys.F24) || keyCode == Keys.PrintScreen || keyCode == Keys.Pause || keyCode == Keys.Scroll;
				if (num != 0 || isSingleSafeKey)
				{
					Binding = new HotkeyBinding(num, e.KeyCode);
					Invalidate();
				}
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			using (SolidBrush brush = new SolidBrush(Parent?.BackColor ?? DarkTheme.BgSurface))
			{
				graphics.FillRectangle(brush, ClientRectangle);
			}
			using GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)Width - 1.5f, (float)Height - 1.5f), 7f);
			Color color;
			if (_focused)
			{
				color = Color.FromArgb(30, 52, 92);
			}
			else
			{
				color = (_hovered ? DarkTheme.BgHover : DarkTheme.BgElevated);
			}
			Color color2 = (_focused ? DarkTheme.AccentBlue : DarkTheme.Border);
			using (SolidBrush brush2 = new SolidBrush(color))
			{
				graphics.FillPath(brush2, path);
			}
			using (Pen pen = new Pen(color2, _focused ? 1.5f : 1f))
			{
				graphics.DrawPath(pen, path);
			}
			string text = (_focused ? LocalizationService.T("settings.hotkeys.press_keys") : Binding.ToDisplayString());
			Color foreColor;
			if (_focused)
			{
				foreColor = DarkTheme.AccentBlueHover;
			}
			else
			{
				foreColor = ((Binding.Key == 0) ? DarkTheme.TextMuted : DarkTheme.TextPrimary);
			}
			TextRenderer.DrawText(graphics, text, Font, ClientRectangle, foreColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}
	}

	private readonly AppSettings _draft;

	private readonly EncoderDetector _encoderDetector;

	private List<AudioDeviceOption> _playbackDevices = new List<AudioDeviceOption>();

	private List<AudioDeviceOption> _captureDevices = new List<AudioDeviceOption>();

	private readonly Dictionary<HotkeyAction, HotkeyCaptureBox> _hotkeyBoxes = new Dictionary<HotkeyAction, HotkeyCaptureBox>();

	private readonly List<(ModernNavButton Nav, Panel Page)> _pages = new List<(ModernNavButton, Panel)>();

	private readonly ModernTextBoxHost _outputDirBox;

	private readonly ModernToggleSwitch _startWithWindowsToggle;

	private readonly ModernToggleSwitch _countdownToggle;

	private readonly ModernToggleSwitch _organizeByAppToggle;

	private readonly ModernToggleSwitch _showHudToggle;

	private readonly ModernToggleSwitch _showPostCaptureToggle;

	private readonly ModernToggleSwitch _captureCursorToggle;

	private readonly ModernToggleSwitch _toastNotifToggle;

	private readonly ModernToggleSwitch _soundFeedbackToggle;

	private readonly ModernComboBox _languageCombo;

	private readonly ModernComboBox _profileCombo;

	private readonly ModernNumericBox _autoStopNum;

	private readonly string _initialProfileName;

	private readonly ModernTextBoxHost _filenameTemplateBox;

	private readonly ModernNumericBox _maxStorageNum;

	private readonly ModernToggleSwitch _autoCleanupToggle;

	private readonly ModernComboBox _codecCombo;

	private readonly ModernComboBox _encoderCombo;

	private readonly Label _detectedEncodersLabel;

	private readonly ModernComboBox _qualityCombo;

	private readonly ModernComboBox _speedPresetCombo;

	private readonly ModernComboBox _fpsCombo;

	private readonly ModernNumericBox _gifFpsNum;

	private readonly ModernNumericBox _gifWidthNum;

	private readonly ModernComboBox _monitorModeCombo;

	private readonly ModernToggleSwitch _recordSysAudioToggle;

	private readonly ModernComboBox _sysAudioDeviceCombo;

	private readonly ModernSlider _sysGainSlider;

	private readonly ModernToggleSwitch _recordMicToggle;

	private readonly ModernComboBox _micDeviceCombo;

	private readonly ModernSlider _micGainSlider;

	private readonly ModernToggleSwitch _noiseGateToggle;

	private readonly ModernSlider _noiseGateSlider;

	private readonly ModernToggleSwitch _multiTrackToggle;

	private readonly ModernComboBox _audioBitrateCombo;

	private readonly ModernToggleSwitch _replayAutoStartToggle;

	private readonly ModernComboBox _replayDurationCombo;

	public AppSettings ResultSettings => _draft;

	public SettingsForm(AppSettings currentSettings, EncoderDetector encoderDetector)
	{
		_draft = currentSettings.Clone();
		_encoderDetector = encoderDetector;
		SuspendLayout();
		Text = LocalizationService.T("settings.window_title");
		ClientSize = new Size(808, 600);
		FormBorderStyle = FormBorderStyle.FixedSingle;
		MaximizeBox = false;
		MinimizeBox = false;
		KeyPreview = true;
		StartPosition = FormStartPosition.CenterScreen;
		DarkTheme.ApplyToForm(this);
		Panel sidebar = new Panel
		{
			Location = new Point(0, 0),
			Size = new Size(192, ClientSize.Height),
			BackColor = DarkTheme.BgSidebar
		};
		sidebar.Paint += (object? _, PaintEventArgs e) =>
		{
			using Pen pen = new Pen(DarkTheme.BorderSubtle);
			e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
		};
		Label label = new Label
		{
			Text = "QuickCap",
			Location = new Point(20, 20),
			AutoSize = true,
			ForeColor = DarkTheme.TextPrimary,
			Font = DarkTheme.FontBrandTitle
		};
		Label label2 = new Label
		{
			Text = LocalizationService.T("settings.sidebar_subtitle"),
			Location = new Point(21, 46),
			AutoSize = true,
			ForeColor = DarkTheme.TextMuted,
			Font = DarkTheme.FontSmall
		};
		sidebar.Controls.AddRange(new Control[2] { label, label2 });
		Panel panel = new Panel
		{
			Location = new Point(192, 0),
			Size = new Size(ClientSize.Width - 192, ClientSize.Height - 64),
			BackColor = DarkTheme.BgDark
		};
		Panel footer = new Panel
		{
			Location = new Point(192, ClientSize.Height - 64),
			Size = new Size(ClientSize.Width - 192, 64),
			BackColor = DarkTheme.BgDark
		};
		footer.Paint += (object? _, PaintEventArgs e) =>
		{
			using Pen pen = new Pen(DarkTheme.BorderSubtle);
			e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
		};
		ModernButton modernButton = ModernButton.CreateAccent(LocalizationService.T("settings.save"), DarkTheme.AccentBlue, VectorIcon.None, 180);
		modernButton.Location = new Point(footer.Width - 306, 14);
		modernButton.Click += (object? _, EventArgs _) =>
		{
			SaveAndClose();
		};
		ModernButton modernButton2 = ModernButton.CreateSecondary(LocalizationService.T("settings.cancel"), VectorIcon.None, 100);
		modernButton2.Location = new Point(footer.Width - 114, 14);
		modernButton2.Click += (object? _, EventArgs _) =>
		{
			DialogResult = DialogResult.Cancel;
			Close();
		};
		footer.Controls.AddRange(new Control[2] { modernButton, modernButton2 });
		Controls.AddRange(new Control[3] { sidebar, panel, footer });
		int num = panel.Width - 54;
		Panel panel2 = CreateScrollPage(panel);
		panel2.AutoScrollMargin = new Size(0, 18);
		ModernCard modernCard = new ModernCard
		{
			Location = new Point(22, 18),
			Size = new Size(num, 98),
			Title = LocalizationService.T("settings.general.output_card"),
			TitleIcon = VectorIcon.Folder
		};
		_outputDirBox = new ModernTextBoxHost
		{
			Location = new Point(16, 46),
			Size = new Size(num - 160, 34),
			Text = _draft.OutputDirectory
		};
		ModernButton modernButton3 = ModernButton.CreateSecondary(LocalizationService.T("settings.general.browse"), VectorIcon.Folder, 122, 34);
		modernButton3.Location = new Point(num - 136, 46);
		modernButton3.Click += (object? _, EventArgs _) =>
		{
			using FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
			{
				SelectedPath = _outputDirBox.Text
			};
			if (folderBrowserDialog.ShowDialog(this) == DialogResult.OK)
			{
				_outputDirBox.Text = folderBrowserDialog.SelectedPath;
			}
		};
		modernCard.Controls.AddRange(new Control[2] { _outputDirBox, modernButton3 });
		ModernCard modernCard2 = new ModernCard
		{
			Location = new Point(22, 128),
			Size = new Size(num, 390),
			Title = LocalizationService.T("settings.general.behavior_card"),
			TitleIcon = VectorIcon.Sliders
		};
		int num2 = 44;
		_startWithWindowsToggle = AddToggle(modernCard2, LocalizationService.T("settings.general.start_with_windows"), 16, num2, num - 32, _draft.StartWithWindows);
		num2 += 36;
		_countdownToggle = AddToggle(modernCard2, LocalizationService.T("settings.general.countdown"), 16, num2, num - 32, _draft.EnableCountdown);
		num2 += 36;
		_organizeByAppToggle = AddToggle(modernCard2, LocalizationService.T("settings.general.organize_by_app"), 16, num2, num - 32, _draft.OrganizeByActiveApp);
		num2 += 36;
		_showHudToggle = AddToggle(modernCard2, LocalizationService.T("settings.general.show_hud"), 16, num2, num - 32, _draft.ShowHudDuringRecording);
		num2 += 36;
		_showPostCaptureToggle = AddToggle(modernCard2, LocalizationService.T("settings.general.show_post_capture"), 16, num2, num - 32, _draft.ShowPostCaptureOnFinish);
		num2 += 36;
		_captureCursorToggle = AddToggle(modernCard2, LocalizationService.T("settings.general.capture_cursor"), 16, num2, num - 32, _draft.CaptureCursor);
		num2 += 36;
		_toastNotifToggle = AddToggle(modernCard2, LocalizationService.T("settings.general.toast_notifications"), 16, num2, num - 32, _draft.EnableToastNotifications);
		num2 += 36;
		_soundFeedbackToggle = AddToggle(modernCard2, LocalizationService.T("settings.general.sound_feedback"), 16, num2, num - 32, _draft.EnableSoundFeedback);
		num2 += 42;
		Label languageLabel = new Label
		{
			Text = LocalizationService.T("settings.general.language"),
			Location = new Point(16, num2 + 4),
			Size = new Size(num - 254, 24),
			AutoEllipsis = true,
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = DarkTheme.TextPrimary,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontBody
		};
		_languageCombo = new ModernComboBox
		{
			Location = new Point(num - 226, num2),
			Width = 210
		};
		_languageCombo.Items.AddRange(new object[4]
		{
			new ComboItem(LocalizationService.AutoLanguage, LocalizationService.T("settings.language.auto")),
			new ComboItem(LocalizationService.EnglishLanguage, LocalizationService.T("settings.language.en")),
			new ComboItem(LocalizationService.TurkishLanguage, LocalizationService.T("settings.language.tr")),
			new ComboItem(LocalizationService.GermanLanguage, LocalizationService.T("settings.language.de"))
		});
		SelectComboByValue(_languageCombo, LocalizationService.NormalizeLanguage(_draft.Language));
		modernCard2.Controls.AddRange(new Control[2] { languageLabel, _languageCombo });
		ModernCard modernCardStorage = new ModernCard
		{
			Location = new Point(22, 530),
			Size = new Size(num, 208),
			Title = LocalizationService.T("settings.general.storage_card"),
			TitleIcon = VectorIcon.Folder,
			TitleAccent = DarkTheme.AccentPurple
		};
		AddFieldLabel(modernCardStorage, LocalizationService.T("settings.general.filename_template"), 16, 44);
		_filenameTemplateBox = new ModernTextBoxHost
		{
			Location = new Point(16, 65),
			Size = new Size(num - 32, 32),
			Text = _draft.FilenameTemplate
		};
		Label tokensHintLabel = new Label
		{
			Text = LocalizationService.T("settings.general.filename_tokens_hint", string.Join(" ", FilenameTemplateService.SupportedTokens)),
			Location = new Point(16, 101),
			Size = new Size(num - 32, 18),
			AutoEllipsis = true,
			ForeColor = DarkTheme.TextMuted,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontSmall
		};
		Label maxStorageLabel = new Label
		{
			Text = LocalizationService.T("settings.general.max_storage_mb"),
			Location = new Point(16, 130),
			Size = new Size(num - 186, 24),
			AutoEllipsis = true,
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = DarkTheme.TextPrimary,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontBody
		};
		_maxStorageNum = new ModernNumericBox
		{
			Location = new Point(num - 156, 126),
			Size = new Size(140, 32),
			Minimum = 0m,
			Maximum = 1048576m,
			Increment = 512m,
			Value = _draft.MaxStorageMb
		};
		_autoCleanupToggle = AddToggle(modernCardStorage, LocalizationService.T("settings.general.auto_cleanup"), 16, 168, num - 32, _draft.AutoCleanupOldRecordings);
		modernCardStorage.Controls.AddRange(new Control[4] { _filenameTemplateBox, tokensHintLabel, maxStorageLabel, _maxStorageNum });
		_initialProfileName = _draft.ActiveProfileName ?? string.Empty;
		ModernCard modernCardProfile = new ModernCard
		{
			Location = new Point(22, 752),
			Size = new Size(num, 164),
			Title = LocalizationService.T("settings.profile.card_title"),
			TitleIcon = VectorIcon.Video,
			TitleAccent = DarkTheme.AccentGreen
		};
		AddFieldLabel(modernCardProfile, LocalizationService.T("settings.profile.selector_label"), 16, 44);
		_profileCombo = new ModernComboBox
		{
			Location = new Point(16, 65),
			Width = num - 32
		};
		_profileCombo.Items.Add(new ComboItem(string.Empty, LocalizationService.T("profile.none")));
		foreach (RecordingProfile profileOption in RecordingProfileService.GetAll(_draft))
		{
			_profileCombo.Items.Add(new ComboItem(profileOption.Name, RecordingProfileService.GetDisplayName(profileOption)));
		}
		SelectComboByValue(_profileCombo, _initialProfileName);
		Label autoStopLabel = new Label
		{
			Text = LocalizationService.T("settings.autostop.label"),
			Location = new Point(16, 112),
			Size = new Size(num - 186, 24),
			AutoEllipsis = true,
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = DarkTheme.TextPrimary,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontBody
		};
		_autoStopNum = new ModernNumericBox
		{
			Location = new Point(num - 156, 108),
			Size = new Size(140, 32),
			Minimum = 0m,
			Maximum = RecordingTimerService.MaxSeconds,
			Increment = 30m,
			Value = RecordingTimerService.NormalizeSeconds(_draft.AutoStopSeconds)
		};
		modernCardProfile.Controls.AddRange(new Control[3] { _profileCombo, autoStopLabel, _autoStopNum });
		panel2.Controls.AddRange(new Control[4] { modernCard, modernCard2, modernCardStorage, modernCardProfile });
		Panel panel3 = CreateScrollPage(panel);
		ModernCard modernCard3 = new ModernCard
		{
			Location = new Point(22, 18),
			Size = new Size(num, 182),
			Title = LocalizationService.T("settings.video.card_title"),
			TitleIcon = VectorIcon.Video,
			TitleAccent = DarkTheme.AccentGreen
		};
		AddFieldLabel(modernCard3, LocalizationService.T("settings.video.codec_label"), 16, 44);
		_codecCombo = new ModernComboBox
		{
			Location = new Point(16, 65),
			Width = 258
		};
		_codecCombo.Items.AddRange(new object[3]
		{
			new ComboItem("H264", LocalizationService.T("settings.video.codec_h264")),
			new ComboItem("Hevc", LocalizationService.T("settings.video.codec_hevc")),
			new ComboItem("Av1", LocalizationService.T("settings.video.codec_av1"))
		});
		SelectComboByValue(_codecCombo, _draft.VideoCodec.ToString());
		AddFieldLabel(modernCard3, LocalizationService.T("settings.video.vendor_label"), 288, 44);
		_encoderCombo = new ModernComboBox
		{
			Location = new Point(288, 65),
			Width = 148
		};
		_encoderCombo.Items.AddRange(new object[5]
		{
			new ComboItem("auto", LocalizationService.T("settings.video.vendor_auto")),
			new ComboItem("nvenc", LocalizationService.T("settings.video.vendor_nvenc")),
			new ComboItem("amf", LocalizationService.T("settings.video.vendor_amf")),
			new ComboItem("qsv", LocalizationService.T("settings.video.vendor_qsv")),
			new ComboItem("cpu", LocalizationService.T("settings.video.vendor_cpu"))
		});
		SelectComboByValue(_encoderCombo, NormalizeVendorPreference(_draft.PreferredEncoder));
		_detectedEncodersLabel = new Label
		{
			Location = new Point(16, 108),
			Size = new Size(num - 32, 62),
			ForeColor = DarkTheme.AccentGreen,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontSmall
		};
		UpdateDetectedLabel();
		ModernButton redetectBtn = ModernButton.CreateSecondary(LocalizationService.T("settings.video.scan_btn"), VectorIcon.Refresh, 96, 32);
		redetectBtn.Location = new Point(num - 112, 65);
		redetectBtn.Click += async (object? _, EventArgs _) =>
		{
			redetectBtn.Enabled = false;
			_detectedEncodersLabel.Text = LocalizationService.T("settings.video.scanning");
			try
			{
				await _encoderDetector.DetectAsync(forceRefresh: true);
				if (!IsDisposed)
				{
					UpdateDetectedLabel();
				}
			}
			catch (Exception ex)
			{
				if (!IsDisposed)
				{
					_detectedEncodersLabel.Text = LocalizationService.T("settings.video.scan_failed", ex.Message);
				}
			}
			finally
			{
				if (!IsDisposed)
				{
					redetectBtn.Enabled = true;
				}
			}
		};
		modernCard3.Controls.AddRange(new Control[4] { _codecCombo, _encoderCombo, redetectBtn, _detectedEncodersLabel });
		ModernCard modernCard4 = new ModernCard
		{
			Location = new Point(22, 212),
			Size = new Size(num, 286),
			Title = LocalizationService.T("settings.video.quality_card"),
			TitleIcon = VectorIcon.Sliders
		};
		AddFieldLabel(modernCard4, LocalizationService.T("settings.video.quality_label"), 16, 44);
		_qualityCombo = new ModernComboBox
		{
			Location = new Point(16, 65),
			Width = 264
		};
		_qualityCombo.Items.AddRange(new object[4]
		{
			new ComboItem("Ultra", LocalizationService.T("settings.video.quality_ultra")),
			new ComboItem("High", LocalizationService.T("settings.video.quality_high")),
			new ComboItem("Balanced", LocalizationService.T("settings.video.quality_balanced")),
			new ComboItem("Compact", LocalizationService.T("settings.video.quality_compact"))
		});
		SelectComboByValue(_qualityCombo, _draft.Quality.ToString());
		AddFieldLabel(modernCard4, LocalizationService.T("settings.video.speed_label"), 296, 44);
		_speedPresetCombo = new ModernComboBox
		{
			Location = new Point(296, 65),
			Width = 248
		};
		_speedPresetCombo.Items.AddRange(new object[3]
		{
			new ComboItem("Fast", LocalizationService.T("settings.video.speed_fast")),
			new ComboItem("Balanced", LocalizationService.T("settings.video.speed_balanced")),
			new ComboItem("Quality", LocalizationService.T("settings.video.speed_quality"))
		});
		SelectComboByValue(_speedPresetCombo, _draft.EncoderPreset.ToString());
		int primaryMonitorRefreshRate = Win32.GetPrimaryMonitorRefreshRate();
		AddFieldLabel(modernCard4, LocalizationService.T("settings.video.fps_label", primaryMonitorRefreshRate), 16, 114);
		_fpsCombo = new ModernComboBox
		{
			Location = new Point(16, 135),
			Width = 200
		};
		_fpsCombo.Items.AddRange(new object[9] { "15", "24", "30", "60", "90", "120", "144", "180", "240" });
		_fpsCombo.SelectedItem = _draft.FrameRate.ToString();
		if (_fpsCombo.SelectedIndex < 0)
		{
			_fpsCombo.SelectedItem = "60";
		}
		AddFieldLabel(modernCard4, LocalizationService.T("settings.video.monitor_label"), 232, 114);
		_monitorModeCombo = new ModernComboBox
		{
			Location = new Point(232, 135),
			Width = 312
		};
		_monitorModeCombo.Items.AddRange(new object[3]
		{
			new ComboItem("Primary", LocalizationService.T("settings.video.monitor_primary")),
			new ComboItem("CursorMonitor", LocalizationService.T("settings.video.monitor_cursor")),
			new ComboItem("AllMonitors", LocalizationService.T("settings.video.monitor_all"))
		});
		SelectComboByValue(_monitorModeCombo, _draft.MonitorMode.ToString());
		AddFieldLabel(modernCard4, LocalizationService.T("settings.video.gif_fps_label"), 16, 190);
		_gifFpsNum = new ModernNumericBox
		{
			Location = new Point(16, 212),
			Size = new Size(100, 32),
			Minimum = 5m,
			Maximum = 30m,
			Value = _draft.GifFrameRate
		};
		AddFieldLabel(modernCard4, LocalizationService.T("settings.video.gif_width_label"), 140, 190);
		_gifWidthNum = new ModernNumericBox
		{
			Location = new Point(140, 212),
			Size = new Size(116, 32),
			Minimum = 240m,
			Maximum = 1920m,
			Increment = 40m,
			Value = _draft.GifMaxWidth
		};
		modernCard4.Controls.AddRange(new Control[6] { _qualityCombo, _speedPresetCombo, _fpsCombo, _monitorModeCombo, _gifFpsNum, _gifWidthNum });
		panel3.Controls.AddRange(new Control[2] { modernCard3, modernCard4 });
		Panel panel4 = CreateScrollPage(panel);
		ModernCard modernCard5 = new ModernCard
		{
			Location = new Point(22, 18),
			Size = new Size(num, 154),
			Title = LocalizationService.T("settings.audio.sys_card"),
			TitleIcon = VectorIcon.Audio,
			TitleAccent = DarkTheme.AccentBlue
		};
		_recordSysAudioToggle = AddToggle(modernCard5, LocalizationService.T("settings.audio.sys_toggle"), 16, 44, num - 32, _draft.RecordSystemAudio);
		_sysAudioDeviceCombo = new ModernComboBox
		{
			Location = new Point(16, 78),
			Width = num - 32
		};
		_sysAudioDeviceCombo.Items.Add(new ComboItem(_draft.SystemAudioDeviceId, LocalizationService.T("settings.audio.loading_devices")));
		_sysAudioDeviceCombo.SelectedIndex = 0;
		Label sysGainLbl = CreateValueLabel(LocalizationService.T("settings.audio.sys_gain", _draft.SystemAudioGainPercent), 16, 118);
		_sysGainSlider = new ModernSlider
		{
			Location = new Point(172, 114),
			Width = num - 190,
			Minimum = 0,
			Maximum = 200,
			Value = _draft.SystemAudioGainPercent
		};
		_sysGainSlider.ValueChanged += (object? _, EventArgs _) =>
		{
			sysGainLbl.Text = LocalizationService.T("settings.audio.sys_gain", _sysGainSlider.Value);
		};
		modernCard5.Controls.AddRange(new Control[3] { _sysAudioDeviceCombo, sysGainLbl, _sysGainSlider });
		ModernCard modernCard6 = new ModernCard
		{
			Location = new Point(22, 184),
			Size = new Size(num, 210),
			Title = LocalizationService.T("settings.audio.mic_card"),
			TitleIcon = VectorIcon.Mic,
			TitleAccent = DarkTheme.AccentGreen
		};
		_recordMicToggle = AddToggle(modernCard6, LocalizationService.T("settings.audio.mic_toggle"), 16, 44, num - 32, _draft.RecordMicrophone);
		_micDeviceCombo = new ModernComboBox
		{
			Location = new Point(16, 78),
			Width = num - 32
		};
		_micDeviceCombo.Items.Add(new ComboItem(_draft.MicrophoneDeviceId, LocalizationService.T("settings.audio.loading_mics")));
		_micDeviceCombo.SelectedIndex = 0;
		Label micGainLbl = CreateValueLabel(LocalizationService.T("settings.audio.mic_gain", _draft.MicrophoneGainPercent), 16, 118);
		_micGainSlider = new ModernSlider
		{
			Location = new Point(172, 114),
			Width = num - 190,
			Minimum = 0,
			Maximum = 200,
			Value = _draft.MicrophoneGainPercent,
			AccentColor = DarkTheme.AccentGreen
		};
		_micGainSlider.ValueChanged += (object? _, EventArgs _) =>
		{
			micGainLbl.Text = LocalizationService.T("settings.audio.mic_gain", _micGainSlider.Value);
		};
		_noiseGateToggle = AddToggle(modernCard6, LocalizationService.T("settings.audio.noise_gate"), 16, 148, 290, _draft.EnableMicNoiseGate);
		Label gateLbl = CreateValueLabel($"{_draft.MicNoiseGateThresholdDb} dB", 312, 152);
		_noiseGateSlider = new ModernSlider
		{
			Location = new Point(366, 149),
			Width = num - 384,
			Minimum = -60,
			Maximum = -15,
			Value = _draft.MicNoiseGateThresholdDb,
			AccentColor = DarkTheme.AccentAmber
		};
		_noiseGateSlider.ValueChanged += (object? _, EventArgs _) =>
		{
			gateLbl.Text = $"{_noiseGateSlider.Value} dB";
		};
		modernCard6.Controls.AddRange(new Control[5] { _micDeviceCombo, micGainLbl, _micGainSlider, gateLbl, _noiseGateSlider });
		ModernCard modernCard7 = new ModernCard
		{
			Location = new Point(22, 406),
			Size = new Size(num, 118),
			Title = LocalizationService.T("settings.audio.multitrack_card"),
			TitleIcon = VectorIcon.Sliders
		};
		_multiTrackToggle = AddToggle(modernCard7, LocalizationService.T("settings.audio.multitrack_toggle"), 16, 44, num - 32, _draft.EnableMultiTrackAudio);
		_audioBitrateCombo = new ModernComboBox
		{
			Location = new Point(16, 78),
			Width = 148
		};
		_audioBitrateCombo.Items.AddRange(new object[5] { "128", "160", "192", "256", "320" });
		_audioBitrateCombo.SelectedItem = _draft.AudioBitrateKbps.ToString();
		if (_audioBitrateCombo.SelectedIndex < 0)
		{
			_audioBitrateCombo.SelectedItem = "192";
		}
		Label label3 = new Label
		{
			Text = LocalizationService.T("settings.audio.bitrate_suffix"),
			Location = new Point(176, 84),
			AutoSize = true,
			ForeColor = DarkTheme.TextSecondary,
			BackColor = DarkTheme.BgSurface
		};
		modernCard7.Controls.AddRange(new Control[2] { _audioBitrateCombo, label3 });
		panel4.Controls.AddRange(new Control[3] { modernCard5, modernCard6, modernCard7 });
		Panel panel5 = CreateScrollPage(panel);
		ModernCard modernCard8 = new ModernCard
		{
			Location = new Point(22, 18),
			Size = new Size(num, 256),
			Title = LocalizationService.T("settings.replay.card_title"),
			TitleIcon = VectorIcon.Replay,
			TitleAccent = DarkTheme.AccentPurple
		};
		Label label4 = new Label
		{
			Text = LocalizationService.T("settings.replay.description"),
			Location = new Point(16, 46),
			Size = new Size(num - 32, 54),
			ForeColor = DarkTheme.TextSecondary,
			BackColor = DarkTheme.BgSurface
		};
		_replayAutoStartToggle = AddToggle(modernCard8, LocalizationService.T("settings.replay.autostart_toggle"), 16, 112, num - 32, _draft.EnableInstantReplayOnStartup);
		AddFieldLabel(modernCard8, LocalizationService.T("settings.replay.duration_label"), 16, 158);
		_replayDurationCombo = new ModernComboBox
		{
			Location = new Point(16, 180),
			Width = 280
		};
		_replayDurationCombo.Items.AddRange(new object[7]
		{
			new ComboItem("15", LocalizationService.T("settings.replay.dur_15")),
			new ComboItem("30", LocalizationService.T("settings.replay.dur_30")),
			new ComboItem("60", LocalizationService.T("settings.replay.dur_60")),
			new ComboItem("90", LocalizationService.T("settings.replay.dur_90")),
			new ComboItem("120", LocalizationService.T("settings.replay.dur_120")),
			new ComboItem("180", LocalizationService.T("settings.replay.dur_180")),
			new ComboItem("300", LocalizationService.T("settings.replay.dur_300"))
		});
		SelectComboByValue(_replayDurationCombo, _draft.InstantReplayDurationSeconds.ToString());
		modernCard8.Controls.AddRange(new Control[2] { label4, _replayDurationCombo });
		panel5.Controls.Add(modernCard8);
		Panel panel6 = CreateScrollPage(panel);
		ModernCard modernCard9 = new ModernCard
		{
			Location = new Point(22, 18),
			Size = new Size(num, 476),
			Title = LocalizationService.T("settings.hotkeys.card_title"),
			TitleIcon = VectorIcon.Shortcut,
			TitleAccent = DarkTheme.AccentBlue
		};
		Panel panel7 = new Panel
		{
			Location = new Point(12, 44),
			Size = new Size(num - 24, 370),
			AutoScroll = true,
			BackColor = DarkTheme.BgSurface
		};
		int num3 = 4;
		HotkeyAction[] values = Enum.GetValues<HotkeyAction>();
		foreach (HotkeyAction hotkeyAction in values)
		{
			Label label5 = new Label
			{
				Text = AppSettings.GetHotkeyLabel(hotkeyAction),
				Location = new Point(6, num3 + 7),
				Size = new Size(310, 22),
				ForeColor = DarkTheme.TextPrimary,
				BackColor = DarkTheme.BgSurface
			};
			HotkeyCaptureBox hotkeyCaptureBox = new HotkeyCaptureBox(_draft.Hotkeys.TryGetValue(hotkeyAction, out HotkeyBinding? value) && value != null ? value.Clone() : new HotkeyBinding())
			{
				Location = new Point(326, num3 + 2),
				Size = new Size(182, 28)
			};
			_hotkeyBoxes[hotkeyAction] = hotkeyCaptureBox;
			panel7.Controls.AddRange(new Control[2] { label5, hotkeyCaptureBox });
			num3 += 34;
		}
		ModernButton modernButton4 = ModernButton.CreateSecondary(LocalizationService.T("settings.hotkeys.reset_btn"), VectorIcon.Refresh, 198, 32);
		modernButton4.Location = new Point(16, 426);
		modernButton4.Click += (object? _, EventArgs _) =>
		{
			foreach (var (key, binding) in AppSettings.CreateDefaultHotkeys())
			{
				_hotkeyBoxes[key].SetBinding(binding);
			}
		};
		Label label6 = new Label
		{
			Text = LocalizationService.T("settings.hotkeys.hint"),
			Location = new Point(222, 434),
			Size = new Size(num - 234, 20),
			AutoEllipsis = true,
			ForeColor = DarkTheme.TextMuted,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontSmall
		};
		modernCard9.Controls.AddRange(new Control[3] { panel7, modernButton4, label6 });
		panel6.Controls.Add(modernCard9);
		AddNavPage(sidebar, LocalizationService.T("settings.nav.general"), VectorIcon.Sliders, panel2, 84);
		AddNavPage(sidebar, LocalizationService.T("settings.nav.video"), VectorIcon.Video, panel3, 128);
		AddNavPage(sidebar, LocalizationService.T("settings.nav.audio"), VectorIcon.Audio, panel4, 172);
		AddNavPage(sidebar, LocalizationService.T("settings.nav.replay"), VectorIcon.Replay, panel5, 216);
		AddNavPage(sidebar, LocalizationService.T("settings.nav.hotkeys"), VectorIcon.Shortcut, panel6, 260);
		SelectPage(0);
		ResumeLayout(performLayout: true);
		Shown += async (object? _, EventArgs _) =>
		{
			await LoadAudioDevicesAsync();
		};
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Escape && ActiveControl is not HotkeyCaptureBox)
		{
			DialogResult = DialogResult.Cancel;
			Close();
			e.Handled = true;
			return;
		}
		base.OnKeyDown(e);
	}

	private async System.Threading.Tasks.Task LoadAudioDevicesAsync()
	{
		try
		{
			var (playback, capture) = await System.Threading.Tasks.Task.Run(() =>
			{
				return (AudioCaptureService.GetPlaybackDevices(), AudioCaptureService.GetCaptureDevices());
			});
			if (IsDisposed)
			{
				return;
			}
			_playbackDevices = playback;
			_captureDevices = capture;
			_sysAudioDeviceCombo.BeginUpdate();
			_sysAudioDeviceCombo.Items.Clear();
			foreach (AudioDeviceOption dev in _playbackDevices)
			{
				_sysAudioDeviceCombo.Items.Add(new ComboItem(dev.Id, dev.FriendlyName));
			}
			SelectComboByValue(_sysAudioDeviceCombo, _draft.SystemAudioDeviceId);
			_sysAudioDeviceCombo.EndUpdate();
			_micDeviceCombo.BeginUpdate();
			_micDeviceCombo.Items.Clear();
			foreach (AudioDeviceOption dev in _captureDevices)
			{
				_micDeviceCombo.Items.Add(new ComboItem(dev.Id, dev.FriendlyName));
			}
			SelectComboByValue(_micDeviceCombo, _draft.MicrophoneDeviceId);
			_micDeviceCombo.EndUpdate();
		}
		catch (Exception ex)
		{
			AppLogger.Error("Failed to load audio devices: " + ex.Message);
		}
	}

	private static string NormalizeVendorPreference(string pref)
	{
		if (string.IsNullOrWhiteSpace(pref) || pref.Equals("auto", StringComparison.OrdinalIgnoreCase))
		{
			return "auto";
		}
		if (pref.Contains("nvenc", StringComparison.OrdinalIgnoreCase))
		{
			return "nvenc";
		}
		if (pref.Contains("amf", StringComparison.OrdinalIgnoreCase))
		{
			return "amf";
		}
		if (pref.Contains("qsv", StringComparison.OrdinalIgnoreCase))
		{
			return "qsv";
		}
		if (pref.Contains("x26", StringComparison.OrdinalIgnoreCase) || pref.Equals("cpu", StringComparison.OrdinalIgnoreCase))
		{
			return "cpu";
		}
		return "auto";
	}

	private static Panel CreateScrollPage(Control host)
	{
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = DarkTheme.BgDark,
			AutoScroll = true,
			Visible = false
		};
		host.Controls.Add(panel);
		return panel;
	}

	private void AddNavPage(Panel sidebar, string label, VectorIcon icon, Panel page, int y)
	{
		int index = _pages.Count;
		ModernNavButton modernNavButton = new ModernNavButton
		{
			Text = label,
			Icon = icon,
			Location = new Point(12, y),
			Size = new Size(168, 38)
		};
		modernNavButton.Click += (object? _, EventArgs _) =>
		{
			SelectPage(index);
		};
		sidebar.Controls.Add(modernNavButton);
		_pages.Add((modernNavButton, page));
	}

	private void SelectPage(int index)
	{
		for (int i = 0; i < _pages.Count; i++)
		{
			bool flag = i == index;
			_pages[i].Nav.Active = flag;
			_pages[i].Page.Visible = flag;
		}
	}

	private static void AddFieldLabel(Control parent, string text, int x, int y)
	{
		parent.Controls.Add(new Label
		{
			Text = text,
			Location = new Point(x, y),
			AutoSize = true,
			ForeColor = DarkTheme.TextSecondary,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontSmall
		});
	}

	private static Label CreateValueLabel(string text, int x, int y)
	{
		return new Label
		{
			Text = text,
			Location = new Point(x, y),
			AutoSize = true,
			ForeColor = DarkTheme.TextSecondary,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontSmall
		};
	}

	private static ModernToggleSwitch AddToggle(Control parent, string text, int x, int y, int width, bool isChecked)
	{
		ModernToggleSwitch modernToggleSwitch = new ModernToggleSwitch
		{
			Text = text,
			Location = new Point(x, y),
			Size = new Size(width, 28),
			Checked = isChecked
		};
		parent.Controls.Add(modernToggleSwitch);
		return modernToggleSwitch;
	}

	private void UpdateDetectedLabel()
	{
		List<string> list = (from e in _encoderDetector.AvailableEncoders
			where e.IsHardware
			select e.CodecName).ToList();
		List<string> list2 = (from e in _encoderDetector.AvailableEncoders
			where !e.IsHardware
			select e.CodecName).ToList();
		string text = ((list.Count > 0) ? ("GPU: " + string.Join(", ", list)) : LocalizationService.T("settings.video.detected_none"));
		string text2 = ((list2.Count > 0) ? ("  •  CPU: " + string.Join(", ", list2)) : string.Empty);
		_detectedEncodersLabel.Text = text + text2 + "\n" + LocalizationService.T("settings.video.detected_note");
	}

	private void SaveAndClose()
	{
		_draft.OutputDirectory = (string.IsNullOrWhiteSpace(_outputDirBox.Text) ? AppSettings.GetDefaultOutputDirectory() : _outputDirBox.Text.Trim());
		_draft.StartWithWindows = _startWithWindowsToggle.Checked;
		_draft.EnableCountdown = _countdownToggle.Checked;
		_draft.OrganizeByActiveApp = _organizeByAppToggle.Checked;
		_draft.ShowHudDuringRecording = _showHudToggle.Checked;
		_draft.ShowPostCaptureOnFinish = _showPostCaptureToggle.Checked;
		_draft.CaptureCursor = _captureCursorToggle.Checked;
		_draft.EnableToastNotifications = _toastNotifToggle.Checked;
		_draft.EnableSoundFeedback = _soundFeedbackToggle.Checked;
		_draft.Language = LocalizationService.NormalizeLanguage(GetSelectedComboValue(_languageCombo, LocalizationService.AutoLanguage));
		_draft.FilenameTemplate = (string.IsNullOrWhiteSpace(_filenameTemplateBox.Text) ? FilenameTemplateService.DefaultTemplate : _filenameTemplateBox.Text.Trim());
		int maxStorageMb = (int)_maxStorageNum.Value;
		_draft.MaxStorageMb = ((maxStorageMb <= 0) ? 0 : Math.Clamp(maxStorageMb, 100, 1048576));
		_draft.AutoCleanupOldRecordings = _autoCleanupToggle.Checked;
		if (Enum.TryParse<VideoCodecFamily>(GetSelectedComboValue(_codecCombo, "H264"), out var result))
		{
			_draft.VideoCodec = result;
		}
		_draft.PreferredEncoder = GetSelectedComboValue(_encoderCombo, "auto");
		if (Enum.TryParse<QualityProfile>(GetSelectedComboValue(_qualityCombo, "Balanced"), out var result2))
		{
			_draft.Quality = result2;
		}
		if (Enum.TryParse<EncoderSpeedPreset>(GetSelectedComboValue(_speedPresetCombo, "Balanced"), out var result3))
		{
			_draft.EncoderPreset = result3;
		}
		if (int.TryParse(_fpsCombo.SelectedItem?.ToString(), out var result4))
		{
			_draft.FrameRate = result4;
		}
		if (Enum.TryParse<MonitorSelectionMode>(GetSelectedComboValue(_monitorModeCombo, "Primary"), out var result5))
		{
			_draft.MonitorMode = result5;
		}
		_draft.GifFrameRate = (int)_gifFpsNum.Value;
		_draft.GifMaxWidth = (int)_gifWidthNum.Value;
		_draft.RecordSystemAudio = _recordSysAudioToggle.Checked;
		_draft.SystemAudioDeviceId = GetSelectedComboValue(_sysAudioDeviceCombo, string.Empty);
		_draft.SystemAudioGainPercent = _sysGainSlider.Value;
		_draft.RecordMicrophone = _recordMicToggle.Checked;
		_draft.MicrophoneDeviceId = GetSelectedComboValue(_micDeviceCombo, string.Empty);
		_draft.MicrophoneGainPercent = _micGainSlider.Value;
		_draft.EnableMicNoiseGate = _noiseGateToggle.Checked;
		_draft.MicNoiseGateThresholdDb = _noiseGateSlider.Value;
		_draft.EnableMultiTrackAudio = _multiTrackToggle.Checked;
		if (int.TryParse(_audioBitrateCombo.SelectedItem?.ToString(), out var result6))
		{
			_draft.AudioBitrateKbps = result6;
		}
		_draft.AutoStopSeconds = RecordingTimerService.NormalizeSeconds((int)_autoStopNum.Value);
		string selectedProfileName = GetSelectedComboValue(_profileCombo, string.Empty);
		if (selectedProfileName.Length == 0)
		{
			_draft.ActiveProfileName = string.Empty;
		}
		else if (!string.Equals(selectedProfileName, _initialProfileName, StringComparison.OrdinalIgnoreCase))
		{
			RecordingProfile? chosenProfile = RecordingProfileService.Find(_draft, selectedProfileName);
			if (chosenProfile != null)
			{
				RecordingProfileService.Apply(chosenProfile, _draft);
			}
		}
		_draft.EnableInstantReplayOnStartup = _replayAutoStartToggle.Checked;
		if (int.TryParse(GetSelectedComboValue(_replayDurationCombo, "30"), out var result7))
		{
			_draft.InstantReplayDurationSeconds = result7;
		}
		Dictionary<(uint Modifiers, uint Key), HotkeyAction> seenHotkeys = new Dictionary<(uint, uint), HotkeyAction>();
		foreach (var (action, box) in _hotkeyBoxes)
		{
			if (box.Binding.Key == 0)
			{
				continue;
			}
			var tuple = (box.Binding.Modifiers & 0x0Fu, box.Binding.Key & 0xFFFFu);
			if (seenHotkeys.TryGetValue(tuple, out HotkeyAction existingAction))
			{
				SelectPage(4);
				box.Focus();
				MessageBox.Show(
					this,
					LocalizationService.T("settings.hotkeys.conflict_body", box.Binding.ToDisplayString(), AppSettings.GetHotkeyLabel(existingAction), AppSettings.GetHotkeyLabel(action)),
					LocalizationService.T("settings.hotkeys.conflict_title"),
					MessageBoxButtons.OK,
					MessageBoxIcon.Warning);
				return;
			}
			seenHotkeys[tuple] = action;
		}
		foreach (var (key, hotkeyCaptureBox2) in _hotkeyBoxes)
		{
			_draft.Hotkeys[key] = hotkeyCaptureBox2.Binding.Clone();
		}
		DialogResult = DialogResult.OK;
		Close();
	}

	private static void SelectComboByValue(ComboBox combo, string value)
	{
		for (int i = 0; i < combo.Items.Count; i++)
		{
			if (combo.Items[i] is ComboItem comboItem && comboItem.Value.Equals(value, StringComparison.OrdinalIgnoreCase))
			{
				combo.SelectedIndex = i;
				return;
			}
		}
		if (combo.Items.Count > 0)
		{
			combo.SelectedIndex = 0;
		}
	}

	private static string GetSelectedComboValue(ComboBox combo, string fallback)
	{
		if (!(combo.SelectedItem is ComboItem comboItem))
		{
			return fallback;
		}
		return comboItem.Value;
	}
}
