using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Services;

namespace QuickCap.UI;

public sealed class PostCaptureForm : Form
{
	private sealed record PresetItem(CompressionPreset Preset, string Suffix, string Label)
	{
		public override string ToString()
		{
			return Label;
		}
	}

	private readonly MediaToolsService _mediaTools = new MediaToolsService();

	private readonly string _resolvedEncoder;

	private string _currentFilePath;

	private MediaInfo? _mediaInfo;

	private CancellationTokenSource? _workCts;

	private CancellationTokenSource? _thumbCts;

	private CancellationTokenSource? _probeCts;

	private readonly System.Windows.Forms.Timer _previewDebounceTimer;

	private double _pendingPreviewSec;

	private bool _syncingRange;

	private bool _isBusy;

	private readonly ModernTextBoxHost _filePathBox;

	private readonly Label _metaLabel;

	private readonly PictureBox _previewBox;

	private readonly ModernRangeSlider _rangeSlider;

	private readonly ModernNumericBox _trimStartNum;

	private readonly ModernNumericBox _trimEndNum;

	private readonly Label _selectedDurationLabel;

	private readonly ModernToggleSwitch _losslessTrimToggle;

	private readonly ModernComboBox _compressPresetCombo;

	private readonly ModernNumericBox _gifFpsNum;

	private readonly ModernNumericBox _gifWidthNum;

	private readonly ModernProgressBar _progressBar;

	private readonly Label _statusLabel;

	private readonly ModernButton _cancelWorkBtn;

	private readonly List<ModernButton> _actionButtons = new List<ModernButton>();

	private readonly List<ModernButton> _videoOnlyButtons = new List<ModernButton>();

	private readonly List<Control> _videoOnlyInputs = new List<Control>();

	public PostCaptureForm(string? initialFilePath, string resolvedEncoder)
	{
		_currentFilePath = initialFilePath ?? string.Empty;
		_resolvedEncoder = resolvedEncoder;
		SuspendLayout();
		Text = LocalizationService.T("post.window_title");
		ClientSize = new Size(736, 668);
		FormBorderStyle = FormBorderStyle.FixedSingle;
		MaximizeBox = false;
		KeyPreview = true;
		StartPosition = FormStartPosition.CenterScreen;
		DarkTheme.ApplyToForm(this);
		_previewDebounceTimer = new System.Windows.Forms.Timer
		{
			Interval = 250
		};
		_previewDebounceTimer.Tick += async (object? _, EventArgs _) =>
		{
			_previewDebounceTimer.Stop();
			await UpdatePreviewFrameAsync(_pendingPreviewSec);
		};
		int num = 20;
		int num2 = ClientSize.Width - num * 2;
		int num3 = 14;
		ModernCard modernCard = new ModernCard
		{
			Location = new Point(num, num3),
			Size = new Size(num2, 148),
			Title = LocalizationService.T("post.media_card"),
			TitleIcon = VectorIcon.Video,
			TitleAccent = DarkTheme.AccentBlue
		};
		_previewBox = new PictureBox
		{
			Location = new Point(16, 40),
			Size = new Size(168, 94),
			BackColor = DarkTheme.BgDark,
			SizeMode = PictureBoxSizeMode.Zoom
		};
		int num4 = 198;
		int num5 = num2 - num4 - 16;
		_filePathBox = new ModernTextBoxHost
		{
			Location = new Point(num4, 40),
			Size = new Size(num5 - 116, 34),
			ReadOnly = true,
			Text = _currentFilePath
		};
		ModernButton modernButton = ModernButton.CreateSecondary(LocalizationService.T("post.browse"), VectorIcon.Folder, 108, 34);
		modernButton.Location = new Point(num4 + num5 - 108, 40);
		modernButton.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(BrowseFileAsync);
		};
		_actionButtons.Add(modernButton);
		_metaLabel = new Label
		{
			Text = LocalizationService.T("post.loading_info"),
			Location = new Point(num4, 78),
			Size = new Size(num5, 20),
			ForeColor = DarkTheme.AccentBlue,
			Font = DarkTheme.FontMetaBold,
			BackColor = DarkTheme.BgSurface,
			AutoEllipsis = true
		};
		int y = 102;
		ModernButton modernButton2 = ModernButton.CreateAccent(LocalizationService.T("post.play"), DarkTheme.AccentBlue, VectorIcon.Play, 92, 32);
		modernButton2.Location = new Point(num4, y);
		modernButton2.Click += (object? _, EventArgs _) =>
		{
			OpenWithDefaultApp();
		};
		ModernButton modernButton3 = ModernButton.CreateSecondary(LocalizationService.T("post.folder"), VectorIcon.Folder, 86, 32);
		modernButton3.Location = new Point(num4 + 98, y);
		modernButton3.Click += (object? _, EventArgs _) =>
		{
			OpenContainingFolder();
		};
		ModernButton modernButton4 = ModernButton.CreateSecondary(LocalizationService.T("post.copy_path"), VectorIcon.Copy, 72, 32);
		modernButton4.Location = new Point(num4 + 190, y);
		modernButton4.Click += (object? _, EventArgs _) =>
		{
			CopyPathToClipboard();
		};
		ModernButton modernButton5 = ModernButton.CreateAccent(LocalizationService.T("post.copy_file"), DarkTheme.AccentGreen, VectorIcon.FileCopy, 136, 32);
		modernButton5.Location = new Point(num4 + 268, y);
		modernButton5.Click += (object? _, EventArgs _) =>
		{
			CopyFileToClipboard();
		};
		ModernButton deleteBtn = ModernButton.CreateSecondary(LocalizationService.T("post.delete"), VectorIcon.Trash, 72, 32);
		deleteBtn.Location = new Point(num4 + 410, y);
		deleteBtn.HoverColor = Color.FromArgb(120, 38, 44);
		deleteBtn.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(DeleteCurrentFileAsync);
		};
		_actionButtons.Add(deleteBtn);
		modernCard.Controls.AddRange(new Control[9] { _previewBox, _filePathBox, modernButton, _metaLabel, modernButton2, modernButton3, modernButton4, modernButton5, deleteBtn });
		Controls.Add(modernCard);
		num3 += modernCard.Height + 10;
		ModernCard modernCard2 = new ModernCard
		{
			Location = new Point(num, num3),
			Size = new Size(num2, 148),
			Title = LocalizationService.T("post.trim_card"),
			TitleIcon = VectorIcon.Scissors,
			TitleAccent = DarkTheme.AccentBlue
		};
		_rangeSlider = new ModernRangeSlider
		{
			Location = new Point(16, 42),
			Size = new Size(num2 - 32, 32)
		};
		Label label = CreateCaption(LocalizationService.T("post.trim_start"), 16, 80);
		_trimStartNum = new ModernNumericBox
		{
			Location = new Point(16, 102),
			Size = new Size(92, 32),
			DecimalPlaces = 1,
			Increment = 0.5m,
			Maximum = 86400m
		};
		Label label2 = CreateCaption(LocalizationService.T("post.trim_end"), 122, 80);
		_trimEndNum = new ModernNumericBox
		{
			Location = new Point(122, 102),
			Size = new Size(92, 32),
			DecimalPlaces = 1,
			Increment = 0.5m,
			Maximum = 86400m
		};
		_selectedDurationLabel = new Label
		{
			Text = LocalizationService.T("post.selected_duration", 0.0),
			Location = new Point(234, 80),
			Size = new Size(num2 - 390, 20),
			AutoEllipsis = true,
			ForeColor = DarkTheme.AccentBlue,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontSmall
		};
		_rangeSlider.RangeChanged += (object? _, EventArgs _) =>
		{
			if (!_syncingRange)
			{
				_syncingRange = true;
				_trimStartNum.Value = (decimal)_rangeSlider.RangeStart;
				_trimEndNum.Value = (decimal)_rangeSlider.RangeEnd;
				_syncingRange = false;
				UpdateSelectedDurationLabel();
			}
		};
		_rangeSlider.HandleScrubbed += (double sec) =>
		{
			if (!_isBusy && IsVideoFile(_currentFilePath))
			{
				_ = SafeRunUiAsync(() => UpdatePreviewFrameAsync(sec));
			}
		};
		_trimStartNum.InnerNumeric.ValueChanged += (object? _, EventArgs _) =>
		{
			if (!_syncingRange)
			{
				_syncingRange = true;
				_rangeSlider.RangeStart = (double)_trimStartNum.Value;
				_syncingRange = false;
				UpdateSelectedDurationLabel();
				SchedulePreviewDebounced((double)_trimStartNum.Value);
			}
		};
		_trimEndNum.InnerNumeric.ValueChanged += (object? _, EventArgs _) =>
		{
			if (!_syncingRange)
			{
				_syncingRange = true;
				_rangeSlider.RangeEnd = (double)_trimEndNum.Value;
				_syncingRange = false;
				UpdateSelectedDurationLabel();
				SchedulePreviewDebounced((double)_trimEndNum.Value);
			}
		};
		_losslessTrimToggle = new ModernToggleSwitch
		{
			Text = LocalizationService.T("post.trim_lossless"),
			Location = new Point(234, 104),
			Size = new Size(num2 - 390, 28),
			Checked = true
		};
		ModernButton modernButton6 = ModernButton.CreateAccent(LocalizationService.T("post.trim_btn"), DarkTheme.AccentBlue, VectorIcon.Scissors, 124, 34);
		modernButton6.Location = new Point(num2 - 140, 100);
		modernButton6.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(RunTrimAsync);
		};
		_actionButtons.Add(modernButton6);
		_videoOnlyButtons.Add(modernButton6);
		_videoOnlyInputs.AddRange(new Control[] { _rangeSlider, _trimStartNum, _trimEndNum, _losslessTrimToggle });
		modernCard2.Controls.AddRange(new Control[8] { _rangeSlider, label, _trimStartNum, label2, _trimEndNum, _selectedDurationLabel, _losslessTrimToggle, modernButton6 });
		Controls.Add(modernCard2);
		num3 += modernCard2.Height + 10;
		ModernCard modernCard3 = new ModernCard
		{
			Location = new Point(num, num3),
			Size = new Size(num2, 138),
			Title = LocalizationService.T("post.compress_card"),
			TitleIcon = VectorIcon.Compress,
			TitleAccent = DarkTheme.AccentPurple
		};
		_compressPresetCombo = new ModernComboBox
		{
			Location = new Point(16, 44),
			Width = num2 - 178
		};
		_compressPresetCombo.Items.AddRange(new object[]
		{
			new PresetItem(CompressionPreset.Discord8MB, "discord8mb", LocalizationService.T("post.compress.discord8")),
			new PresetItem(CompressionPreset.Discord10MB, "discord10mb", LocalizationService.T("post.compress.discord10")),
			new PresetItem(CompressionPreset.Discord25MB, "discord25mb", LocalizationService.T("post.compress.discord25")),
			new PresetItem(CompressionPreset.WebWhatsApp720p, "720p", LocalizationService.T("post.compress.whatsapp")),
			new PresetItem(CompressionPreset.HighEfficiency, "compact", LocalizationService.T("post.compress.compact")),
			new PresetItem(CompressionPreset.WebmVp9, "webm", LocalizationService.T("post.compress.webm"))
		});
		_compressPresetCombo.SelectedIndex = 0;
		ModernButton modernButton7 = ModernButton.CreateAccent(LocalizationService.T("post.compress_btn"), DarkTheme.AccentPurple, VectorIcon.Compress, 136, 34);
		modernButton7.Location = new Point(num2 - 152, 43);
		modernButton7.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(RunCompressAsync);
		};
		Label extractAudioHintLabel = new Label
		{
			Text = LocalizationService.T("post.extract_audio_hint"),
			Location = new Point(16, 94),
			Size = new Size(num2 - 246, 20),
			AutoEllipsis = true,
			ForeColor = DarkTheme.TextSecondary,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontSmall
		};
		ModernButton extractAudioBtn = ModernButton.CreateSecondary(LocalizationService.T("post.extract_audio_btn"), VectorIcon.Audio, 204, 34);
		extractAudioBtn.Location = new Point(num2 - 220, 86);
		extractAudioBtn.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(RunExtractAudioAsync);
		};
		_actionButtons.Add(modernButton7);
		_actionButtons.Add(extractAudioBtn);
		_videoOnlyButtons.Add(modernButton7);
		_videoOnlyButtons.Add(extractAudioBtn);
		_videoOnlyInputs.Add(_compressPresetCombo);
		modernCard3.Controls.AddRange(new Control[4] { _compressPresetCombo, modernButton7, extractAudioHintLabel, extractAudioBtn });
		Controls.Add(modernCard3);
		num3 += modernCard3.Height + 10;
		ModernCard modernCard4 = new ModernCard
		{
			Location = new Point(num, num3),
			Size = new Size(num2, 104),
			Title = LocalizationService.T("post.gif_card"),
			TitleIcon = VectorIcon.Gif,
			TitleAccent = DarkTheme.AccentAmber
		};
		Label label3 = CreateCaption(LocalizationService.T("post.gif_fps"), 16, 38);
		_gifFpsNum = new ModernNumericBox
		{
			Location = new Point(16, 60),
			Size = new Size(92, 32),
			Minimum = 5m,
			Maximum = 30m,
			Value = 15m
		};
		Label label4 = CreateCaption(LocalizationService.T("post.gif_width"), 132, 38);
		_gifWidthNum = new ModernNumericBox
		{
			Location = new Point(132, 60),
			Size = new Size(106, 32),
			Minimum = 240m,
			Maximum = 1920m,
			Increment = 40m,
			Value = 800m
		};
		Label label5 = new Label
		{
			Text = LocalizationService.T("post.gif_quality_hint"),
			Location = new Point(256, 66),
			Size = new Size(num2 - 422, 20),
			AutoEllipsis = true,
			ForeColor = DarkTheme.TextMuted,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontSmall
		};
		ModernButton modernButton8 = ModernButton.CreateAccent(LocalizationService.T("post.gif_btn"), DarkTheme.AccentAmber, VectorIcon.Gif, 140, 34);
		modernButton8.ForeColor = Color.FromArgb(18, 20, 26);
		modernButton8.Location = new Point(num2 - 156, 58);
		modernButton8.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(RunGifAsync);
		};
		_actionButtons.Add(modernButton8);
		_videoOnlyButtons.Add(modernButton8);
		_videoOnlyInputs.AddRange(new Control[] { _gifFpsNum, _gifWidthNum });
		modernCard4.Controls.AddRange(new Control[6] { label3, _gifFpsNum, label4, _gifWidthNum, label5, modernButton8 });
		Controls.Add(modernCard4);
		num3 += modernCard4.Height + 12;
		_progressBar = new ModernProgressBar
		{
			Location = new Point(num, num3 + 8),
			Size = new Size(num2 - 114, 10)
		};
		_cancelWorkBtn = ModernButton.CreateAccent(LocalizationService.T("post.cancel"), DarkTheme.AccentRed, VectorIcon.Close, 100, 28);
		_cancelWorkBtn.Location = new Point(num + num2 - 100, num3);
		_cancelWorkBtn.Enabled = false;
		_cancelWorkBtn.Click += (object? _, EventArgs _) =>
		{
			_workCts?.Cancel();
		};
		_statusLabel = new Label
		{
			Text = LocalizationService.T("post.ready"),
			Location = new Point(num, num3 + 34),
			Size = new Size(num2, 22),
			ForeColor = DarkTheme.TextSecondary,
			Font = DarkTheme.FontSmall,
			AutoEllipsis = true
		};
		Controls.AddRange(new Control[3] { _progressBar, _cancelWorkBtn, _statusLabel });
		ResumeLayout(performLayout: true);
		Shown += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(LoadMediaInfoAsync);
		};
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Escape)
		{
			if (_workCts != null)
			{
				_workCts.Cancel();
			}
			else
			{
				Close();
			}
			e.Handled = true;
			return;
		}
		base.OnKeyDown(e);
	}

	private async Task SafeRunUiAsync(Func<Task> action)
	{
		try
		{
			await action();
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex)
		{
			AppLogger.Error("PostCaptureForm error: " + ex.Message);
			if (!IsDisposed)
			{
				_statusLabel.Text = LocalizationService.T("post.error", ex.Message);
			}
		}
	}

	private void SchedulePreviewDebounced(double seconds)
	{
		if (_isBusy || !IsVideoFile(_currentFilePath))
		{
			return;
		}
		_pendingPreviewSec = seconds;
		_previewDebounceTimer.Stop();
		_previewDebounceTimer.Start();
	}

	private void UpdateSelectedDurationLabel()
	{
		double sel = Math.Max(0.0, (double)_trimEndNum.Value - (double)_trimStartNum.Value);
		_selectedDurationLabel.Text = LocalizationService.T("post.selected_duration", sel);
	}

	private static bool IsVideoFile(string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return false;
		}
		return Path.GetExtension(path).ToLowerInvariant() switch
		{
			".mp4" => true,
			".mkv" => true,
			".mov" => true,
			".webm" => true,
			".avi" => true,
			_ => false
		};
	}

	private void UpdateToolAvailability()
	{
		bool hasFile = !string.IsNullOrWhiteSpace(_currentFilePath) && File.Exists(_currentFilePath);
		bool isVideo = hasFile && IsVideoFile(_currentFilePath);
		foreach (Control ctrl in _videoOnlyInputs)
		{
			ctrl.Enabled = !_isBusy && isVideo;
		}
		foreach (ModernButton btn in _videoOnlyButtons)
		{
			btn.Enabled = !_isBusy && isVideo;
		}
	}

	private static Label CreateCaption(string text, int x, int y)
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

	private async Task BrowseFileAsync()
	{
		using OpenFileDialog ofd = new OpenFileDialog
		{
			Title = LocalizationService.T("post.browse_title"),
			Filter = LocalizationService.T("post.browse_filter")
		};
		if (!string.IsNullOrEmpty(_currentFilePath) && File.Exists(_currentFilePath))
		{
			ofd.InitialDirectory = Path.GetDirectoryName(_currentFilePath);
		}
		if (ofd.ShowDialog(this) == DialogResult.OK)
		{
			_currentFilePath = ofd.FileName;
			_filePathBox.Text = _currentFilePath;
			await LoadMediaInfoAsync();
		}
	}

	private async Task LoadMediaInfoAsync()
	{
		_probeCts?.Cancel();
		_probeCts?.Dispose();
		_probeCts = new CancellationTokenSource();
		CancellationToken ct = _probeCts.Token;
		UpdateToolAvailability();
		if (string.IsNullOrWhiteSpace(_currentFilePath) || !File.Exists(_currentFilePath))
		{
			_metaLabel.Text = LocalizationService.T("post.no_file");
			Image? oldImg = _previewBox.Image;
			_previewBox.Image = null;
			oldImg?.Dispose();
			return;
		}
		_mediaInfo = await _mediaTools.ProbeAsync(_currentFilePath, ct);
		if (ct.IsCancellationRequested || IsDisposed)
		{
			return;
		}
		if (_mediaInfo == null)
		{
			double value = (double)new FileInfo(_currentFilePath).Length / 1048576.0;
			_metaLabel.Text = $"{Path.GetFileName(_currentFilePath)}  •  {value:F2} MB";
			_selectedDurationLabel.Text = IsVideoFile(_currentFilePath)
				? LocalizationService.T("post.selected_none")
				: LocalizationService.T("post.image_file_note");
			UpdateToolAvailability();
			await UpdatePreviewFrameAsync(0.0);
			return;
		}
		double value2 = (double)_mediaInfo.FileSizeBytes / 1048576.0;
		string audioSuffix = _mediaInfo.HasAudio
			? LocalizationService.T("post.meta_audio")
			: LocalizationService.T("post.meta_silent");
		_metaLabel.Text = LocalizationService.T(
			"post.meta_summary",
			_mediaInfo.Width,
			_mediaInfo.Height,
			_mediaInfo.DurationSeconds,
			value2,
			_mediaInfo.VideoCodec.ToUpperInvariant(),
			audioSuffix);
		_syncingRange = true;
		decimal num = Math.Max(0.2m, (decimal)Math.Round(_mediaInfo.DurationSeconds, 1));
		_trimStartNum.Maximum = num;
		_trimEndNum.Maximum = num;
		_trimStartNum.Value = 0m;
		_trimEndNum.Value = num;
		_rangeSlider.Maximum = (double)num;
		_rangeSlider.RangeStart = 0.0;
		_rangeSlider.RangeEnd = (double)num;
		_syncingRange = false;
		UpdateSelectedDurationLabel();
		UpdateToolAvailability();
		await UpdatePreviewFrameAsync(Math.Min(0.5, _mediaInfo.DurationSeconds * 0.1));
	}

	private async Task UpdatePreviewFrameAsync(double atSeconds)
	{
		if (string.IsNullOrWhiteSpace(_currentFilePath) || !File.Exists(_currentFilePath) || IsDisposed)
		{
			return;
		}
		_thumbCts?.Cancel();
		_thumbCts?.Dispose();
		_thumbCts = new CancellationTokenSource();
		CancellationToken ct = _thumbCts.Token;
		try
		{
			Bitmap? bitmap = await _mediaTools.ExtractThumbnailAsync(_currentFilePath, atSeconds, 320, ct);
			if (bitmap != null && !IsDisposed && !ct.IsCancellationRequested)
			{
				Image? image = _previewBox.Image;
				_previewBox.Image = bitmap;
				image?.Dispose();
			}
			else
			{
				bitmap?.Dispose();
			}
		}
		catch
		{
		}
	}

	private void SetBusy(bool busy, string status)
	{
		_isBusy = busy;
		foreach (ModernButton actionButton in _actionButtons)
		{
			actionButton.Enabled = !busy;
		}
		UpdateToolAvailability();
		_cancelWorkBtn.Enabled = busy;
		_statusLabel.Text = status;
		if (!busy)
		{
			_progressBar.Value = 0;
		}
	}

	private static string BuildUniqueOutputPath(string directory, string stem, string suffix, string extension)
	{
		string stamp = DateTime.Now.ToString("HHmmss");
		string candidate = Path.Combine(directory, $"{stem}_{suffix}_{stamp}{extension}");
		int counter = 1;
		while (File.Exists(candidate))
		{
			candidate = Path.Combine(directory, $"{stem}_{suffix}_{stamp}_{counter}{extension}");
			counter++;
		}
		return candidate;
	}

	private async Task DeleteCurrentFileAsync()
	{
		if (string.IsNullOrWhiteSpace(_currentFilePath) || !File.Exists(_currentFilePath))
		{
			_statusLabel.Text = LocalizationService.T("post.no_file_to_delete");
			return;
		}
		string fileName = Path.GetFileName(_currentFilePath);
		if (MessageBox.Show(this, LocalizationService.T("post.delete_confirm", fileName), "QuickCap", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
		{
			return;
		}
		try
		{
			_thumbCts?.Cancel();
			_probeCts?.Cancel();
			File.Delete(_currentFilePath);
			_currentFilePath = string.Empty;
			_mediaInfo = null;
			_filePathBox.Text = string.Empty;
			_statusLabel.Text = LocalizationService.T("post.deleted", fileName);
			await LoadMediaInfoAsync();
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, LocalizationService.T("post.delete_failed", ex.Message), "QuickCap", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}

	private async Task RunTrimAsync()
	{
		if (!EnsureVideoSelected())
		{
			return;
		}
		double start = (double)_trimStartNum.Value;
		double end = (double)_trimEndNum.Value;
		if (end <= start + 0.1)
		{
			_statusLabel.Text = LocalizationService.T("post.trim_invalid_range");
			return;
		}
		string directoryName = Path.GetDirectoryName(_currentFilePath) ?? Environment.CurrentDirectory;
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(_currentFilePath);
		string outPath = BuildUniqueOutputPath(directoryName, fileNameWithoutExtension, "trim", ".mp4");
		await ExecuteMediaJobAsync(
			LocalizationService.T("post.status.trimming"),
			(IProgress<double> progress, CancellationToken ct) => _mediaTools.TrimAsync(_currentFilePath, outPath, start, end, _losslessTrimToggle.Checked, _resolvedEncoder, progress, ct),
			outPath);
	}

	private async Task RunCompressAsync()
	{
		if (!EnsureVideoSelected())
		{
			return;
		}
		PresetItem selected = _compressPresetCombo.SelectedItem as PresetItem
			?? new PresetItem(CompressionPreset.Discord8MB, "discord8mb", string.Empty);
		string directoryName = Path.GetDirectoryName(_currentFilePath) ?? Environment.CurrentDirectory;
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(_currentFilePath);
		string outPath = BuildUniqueOutputPath(directoryName, fileNameWithoutExtension, selected.Suffix, selected.Preset == CompressionPreset.WebmVp9 ? ".webm" : ".mp4");
		await ExecuteMediaJobAsync(
			LocalizationService.T("post.status.compressing"),
			(IProgress<double> progress, CancellationToken ct) => _mediaTools.CompressAsync(_currentFilePath, outPath, selected.Preset, _resolvedEncoder, progress, ct),
			outPath);
	}

	private async Task RunExtractAudioAsync()
	{
		if (!EnsureVideoSelected())
		{
			return;
		}
		if (_mediaInfo != null && !_mediaInfo.HasAudio)
		{
			_statusLabel.Text = LocalizationService.T("post.extract_audio_no_audio");
			return;
		}
		string directoryName = Path.GetDirectoryName(_currentFilePath) ?? Environment.CurrentDirectory;
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(_currentFilePath);
		string outPath = BuildUniqueOutputPath(directoryName, fileNameWithoutExtension, "audio", ".mp3");
		await ExecuteMediaJobAsync(
			LocalizationService.T("post.status.extracting_audio"),
			(IProgress<double> progress, CancellationToken ct) => _mediaTools.ExtractAudioAsync(_currentFilePath, outPath, 192, progress, ct),
			outPath,
			switchToOutput: false);
	}

	private async Task RunGifAsync()
	{
		if (!EnsureVideoSelected())
		{
			return;
		}
		string directoryName = Path.GetDirectoryName(_currentFilePath) ?? Environment.CurrentDirectory;
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(_currentFilePath);
		string outPath = BuildUniqueOutputPath(directoryName, fileNameWithoutExtension, "clip", ".gif");
		double? start = ((_trimStartNum.Value > 0m) ? new double?((double)_trimStartNum.Value) : ((double?)null));
		double? end = ((_mediaInfo != null && (double)_trimEndNum.Value < _mediaInfo.DurationSeconds - 0.1) ? new double?((double)_trimEndNum.Value) : ((double?)null));
		if (start.HasValue && !end.HasValue && _mediaInfo != null)
		{
			end = _mediaInfo.DurationSeconds;
		}
		if (!start.HasValue && end.HasValue)
		{
			start = 0.0;
		}
		await ExecuteMediaJobAsync(
			LocalizationService.T("post.status.creating_gif"),
			(IProgress<double> progress, CancellationToken ct) => _mediaTools.ConvertToGifAsync(_currentFilePath, outPath, (int)_gifFpsNum.Value, (int)_gifWidthNum.Value, start, end, progress, ct),
			outPath);
	}

	private async Task ExecuteMediaJobAsync(string busyText, Func<IProgress<double>, CancellationToken, Task<bool>> job, string outputPath, bool switchToOutput = true)
	{
		_workCts?.Dispose();
		_workCts = new CancellationTokenSource();
		SetBusy(busy: true, busyText);
		Progress<double> arg = new Progress<double>((double p) =>
		{
			if (IsDisposed || !IsHandleCreated)
			{
				return;
			}
			int value2 = Math.Clamp((int)Math.Round(p * 100.0), 0, 100);
			_progressBar.Value = value2;
			_statusLabel.Text = LocalizationService.T("post.status.progress", busyText, value2);
		});
		string finalStatus = string.Empty;
		try
		{
			if (await job(arg, _workCts.Token) && File.Exists(outputPath))
			{
				if (IsDisposed)
				{
					return;
				}
				if (switchToOutput)
				{
					_currentFilePath = outputPath;
					_filePathBox.Text = outputPath;
					await LoadMediaInfoAsync();
					if (IsDisposed)
					{
						return;
					}
				}
				double value = (double)new FileInfo(outputPath).Length / 1048576.0;
				finalStatus = LocalizationService.T("post.status.completed", Path.GetFileName(outputPath), value);
				_progressBar.Value = 100;
			}
			else
			{
				finalStatus = LocalizationService.T("post.status.failed");
			}
		}
		catch (OperationCanceledException)
		{
			finalStatus = LocalizationService.T("post.status.cancelled");
		}
		catch (Exception ex2)
		{
			finalStatus = LocalizationService.T("post.error", ex2.Message);
		}
		finally
		{
			if (!IsDisposed)
			{
				SetBusy(busy: false, finalStatus);
			}
			_workCts?.Dispose();
			_workCts = null;
		}
	}

	private bool EnsureVideoSelected()
	{
		if (string.IsNullOrWhiteSpace(_currentFilePath) || !File.Exists(_currentFilePath))
		{
			_statusLabel.Text = LocalizationService.T("post.need_media_file");
			return false;
		}
		if (!IsVideoFile(_currentFilePath))
		{
			_statusLabel.Text = LocalizationService.T("post.video_only_error");
			return false;
		}
		return true;
	}

	private bool EnsureAnyFileSelected()
	{
		if (string.IsNullOrWhiteSpace(_currentFilePath) || !File.Exists(_currentFilePath))
		{
			_statusLabel.Text = LocalizationService.T("post.need_valid_file");
			return false;
		}
		return true;
	}

	private void OpenWithDefaultApp()
	{
		if (!EnsureAnyFileSelected())
		{
			return;
		}
		try
		{
			using Process? p = Process.Start(new ProcessStartInfo(_currentFilePath)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			_statusLabel.Text = LocalizationService.T("post.open_failed", ex.Message);
		}
	}

	private void OpenContainingFolder()
	{
		if (!EnsureAnyFileSelected())
		{
			return;
		}
		try
		{
			using Process? p = Process.Start("explorer.exe", "/select,\"" + _currentFilePath + "\"");
		}
		catch (Exception ex)
		{
			_statusLabel.Text = LocalizationService.T("post.folder_open_failed", ex.Message);
		}
	}

	private void CopyPathToClipboard()
	{
		if (!EnsureAnyFileSelected())
		{
			return;
		}
		try
		{
			Clipboard.SetText(_currentFilePath);
			_statusLabel.Text = LocalizationService.T("post.path_copied");
		}
		catch (Exception ex)
		{
			_statusLabel.Text = LocalizationService.T("post.copy_failed", ex.Message);
		}
	}

	private void CopyFileToClipboard()
	{
		if (!EnsureAnyFileSelected())
		{
			return;
		}
		try
		{
			Clipboard.SetFileDropList(new StringCollection { _currentFilePath });
			_statusLabel.Text = LocalizationService.T("post.file_copied");
		}
		catch (Exception ex)
		{
			_statusLabel.Text = LocalizationService.T("post.file_copy_failed", ex.Message);
		}
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		_previewDebounceTimer.Stop();
		_workCts?.Cancel();
		_thumbCts?.Cancel();
		_probeCts?.Cancel();
		base.OnFormClosing(e);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_previewDebounceTimer.Stop();
			_previewDebounceTimer.Dispose();
			_workCts?.Dispose();
			_thumbCts?.Dispose();
			_probeCts?.Dispose();
			_previewBox.Image?.Dispose();
		}
		base.Dispose(disposing);
	}
}
