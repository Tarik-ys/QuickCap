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
		Text = "QuickCap — Kayıt Sonrası Hızlı Araçlar";
		ClientSize = new Size(700, 686);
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
		int num3 = 16;
		ModernCard modernCard = new ModernCard
		{
			Location = new Point(num, num3),
			Size = new Size(num2, 152),
			Title = "Medya Dosyası & Önizleme",
			TitleIcon = VectorIcon.Video,
			TitleAccent = DarkTheme.AccentBlue
		};
		_previewBox = new PictureBox
		{
			Location = new Point(16, 42),
			Size = new Size(168, 96),
			BackColor = DarkTheme.BgDark,
			SizeMode = PictureBoxSizeMode.Zoom
		};
		int num4 = 198;
		int num5 = num2 - num4 - 16;
		_filePathBox = new ModernTextBoxHost
		{
			Location = new Point(num4, 42),
			Size = new Size(num5 - 94, 34),
			ReadOnly = true,
			Text = _currentFilePath
		};
		ModernButton modernButton = ModernButton.CreateSecondary("Seç...", VectorIcon.Folder, 86, 34);
		modernButton.Location = new Point(num4 + num5 - 86, 42);
		modernButton.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(BrowseFileAsync);
		};
		_actionButtons.Add(modernButton);
		_metaLabel = new Label
		{
			Text = "Dosya bilgisi yükleniyor...",
			Location = new Point(num4, 80),
			Size = new Size(num5, 20),
			ForeColor = DarkTheme.AccentBlue,
			Font = DarkTheme.FontMetaBold,
			BackColor = DarkTheme.BgSurface,
			AutoEllipsis = true
		};
		int y = 104;
		ModernButton modernButton2 = ModernButton.CreateAccent("Oynat", DarkTheme.AccentBlue, VectorIcon.Play, 82, 32);
		modernButton2.Location = new Point(num4, y);
		modernButton2.Click += (object? _, EventArgs _) =>
		{
			OpenWithDefaultApp();
		};
		ModernButton modernButton3 = ModernButton.CreateSecondary("Klasör", VectorIcon.Folder, 82, 32);
		modernButton3.Location = new Point(num4 + 88, y);
		modernButton3.Click += (object? _, EventArgs _) =>
		{
			OpenContainingFolder();
		};
		ModernButton modernButton4 = ModernButton.CreateSecondary("Yol", VectorIcon.Copy, 68, 32);
		modernButton4.Location = new Point(num4 + 176, y);
		modernButton4.Click += (object? _, EventArgs _) =>
		{
			CopyPathToClipboard();
		};
		ModernButton modernButton5 = ModernButton.CreateAccent("Dosya Kopyala", DarkTheme.AccentGreen, VectorIcon.FileCopy, 130, 32);
		modernButton5.Location = new Point(num4 + 250, y);
		modernButton5.Click += (object? _, EventArgs _) =>
		{
			CopyFileToClipboard();
		};
		ModernButton deleteBtn = ModernButton.CreateSecondary("Sil", VectorIcon.Trash, 60, 32);
		deleteBtn.Location = new Point(num4 + 386, y);
		deleteBtn.HoverColor = Color.FromArgb(120, 38, 44);
		deleteBtn.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(DeleteCurrentFileAsync);
		};
		_actionButtons.Add(deleteBtn);
		modernCard.Controls.AddRange(new Control[9] { _previewBox, _filePathBox, modernButton, _metaLabel, modernButton2, modernButton3, modernButton4, modernButton5, deleteBtn });
		Controls.Add(modernCard);
		num3 += modernCard.Height + 12;
		ModernCard modernCard2 = new ModernCard
		{
			Location = new Point(num, num3),
			Size = new Size(num2, 156),
			Title = "Görsel Zaman Çizelgesi & Hızlı Kırpma (Trim)",
			TitleIcon = VectorIcon.Scissors,
			TitleAccent = DarkTheme.AccentBlue
		};
		_rangeSlider = new ModernRangeSlider
		{
			Location = new Point(16, 44),
			Size = new Size(num2 - 32, 32)
		};
		Label label = CreateCaption("Başlangıç (sn)", 16, 84);
		_trimStartNum = new ModernNumericBox
		{
			Location = new Point(16, 106),
			Size = new Size(92, 32),
			DecimalPlaces = 1,
			Increment = 0.5m,
			Maximum = 86400m
		};
		Label label2 = CreateCaption("Bitiş (sn)", 122, 84);
		_trimEndNum = new ModernNumericBox
		{
			Location = new Point(122, 106),
			Size = new Size(92, 32),
			DecimalPlaces = 1,
			Increment = 0.5m,
			Maximum = 86400m
		};
		_selectedDurationLabel = new Label
		{
			Text = "Seçili: 0.0 sn",
			Location = new Point(234, 84),
			AutoSize = true,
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
			Text = "Kayıpsız (-c copy)",
			Location = new Point(234, 108),
			Size = new Size(210, 28),
			Checked = true
		};
		ModernButton modernButton6 = ModernButton.CreateAccent("Kırp", DarkTheme.AccentBlue, VectorIcon.Scissors, 124, 34);
		modernButton6.Location = new Point(num2 - 140, 104);
		modernButton6.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(RunTrimAsync);
		};
		_actionButtons.Add(modernButton6);
		_videoOnlyButtons.Add(modernButton6);
		_videoOnlyInputs.AddRange(new Control[] { _rangeSlider, _trimStartNum, _trimEndNum, _losslessTrimToggle });
		modernCard2.Controls.AddRange(new Control[8] { _rangeSlider, label, _trimStartNum, label2, _trimEndNum, _selectedDurationLabel, _losslessTrimToggle, modernButton6 });
		Controls.Add(modernCard2);
		num3 += modernCard2.Height + 12;
		ModernCard modernCard3 = new ModernCard
		{
			Location = new Point(num, num3),
			Size = new Size(num2, 96),
			Title = "Akıllı Sıkıştırma",
			TitleIcon = VectorIcon.Compress,
			TitleAccent = DarkTheme.AccentPurple
		};
		_compressPresetCombo = new ModernComboBox
		{
			Location = new Point(16, 46),
			Width = num2 - 166
		};
		_compressPresetCombo.Items.AddRange(new object[4] { "Discord 8 MB — Süreye göre otomatik bitrate", "Discord 25 MB — Yüksek kalite otomatik bitrate", "Web / WhatsApp 720p — Hızlı paylaşım", "Yüksek Verimlilik — Kompakt H.264" });
		_compressPresetCombo.SelectedIndex = 0;
		ModernButton modernButton7 = ModernButton.CreateAccent("Sıkıştır", DarkTheme.AccentPurple, VectorIcon.Compress, 124, 34);
		modernButton7.Location = new Point(num2 - 140, 45);
		modernButton7.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(RunCompressAsync);
		};
		_actionButtons.Add(modernButton7);
		_videoOnlyButtons.Add(modernButton7);
		_videoOnlyInputs.Add(_compressPresetCombo);
		modernCard3.Controls.AddRange(new Control[2] { _compressPresetCombo, modernButton7 });
		Controls.Add(modernCard3);
		num3 += modernCard3.Height + 12;
		ModernCard modernCard4 = new ModernCard
		{
			Location = new Point(num, num3),
			Size = new Size(num2, 108),
			Title = "Video → GIF Dönüştürme (Seçili Aralığı Kullanır)",
			TitleIcon = VectorIcon.Gif,
			TitleAccent = DarkTheme.AccentAmber
		};
		Label label3 = CreateCaption("Kare Hızı (FPS)", 16, 40);
		_gifFpsNum = new ModernNumericBox
		{
			Location = new Point(16, 62),
			Size = new Size(92, 32),
			Minimum = 5m,
			Maximum = 30m,
			Value = 15m
		};
		Label label4 = CreateCaption("Maks. Genişlik (px)", 128, 40);
		_gifWidthNum = new ModernNumericBox
		{
			Location = new Point(128, 62),
			Size = new Size(106, 32),
			Minimum = 240m,
			Maximum = 1920m,
			Increment = 40m,
			Value = 800m
		};
		Label label5 = new Label
		{
			Text = "palettegen + paletteuse yüksek kalite",
			Location = new Point(252, 68),
			AutoSize = true,
			ForeColor = DarkTheme.TextMuted,
			BackColor = DarkTheme.BgSurface,
			Font = DarkTheme.FontSmall
		};
		ModernButton modernButton8 = ModernButton.CreateAccent("GIF Oluştur", DarkTheme.AccentAmber, VectorIcon.Gif, 134, 34);
		modernButton8.ForeColor = Color.FromArgb(18, 20, 26);
		modernButton8.Location = new Point(num2 - 150, 60);
		modernButton8.Click += async (object? _, EventArgs _) =>
		{
			await SafeRunUiAsync(RunGifAsync);
		};
		_actionButtons.Add(modernButton8);
		_videoOnlyButtons.Add(modernButton8);
		_videoOnlyInputs.AddRange(new Control[] { _gifFpsNum, _gifWidthNum });
		modernCard4.Controls.AddRange(new Control[6] { label3, _gifFpsNum, label4, _gifWidthNum, label5, modernButton8 });
		Controls.Add(modernCard4);
		num3 += modernCard4.Height + 16;
		_progressBar = new ModernProgressBar
		{
			Location = new Point(num, num3 + 8),
			Size = new Size(num2 - 102, 10)
		};
		_cancelWorkBtn = ModernButton.CreateAccent("İptal", DarkTheme.AccentRed, VectorIcon.Close, 88, 28);
		_cancelWorkBtn.Location = new Point(num + num2 - 88, num3);
		_cancelWorkBtn.Enabled = false;
		_cancelWorkBtn.Click += (object? _, EventArgs _) =>
		{
			_workCts?.Cancel();
		};
		_statusLabel = new Label
		{
			Text = "Hazır",
			Location = new Point(num, num3 + 32),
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
			AppLogger.Error("PostCaptureForm hata: " + ex.Message);
			if (!IsDisposed)
			{
				_statusLabel.Text = "Hata: " + ex.Message;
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
		_selectedDurationLabel.Text = $"Seçili: {sel:F1} sn";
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
			Title = "Video veya Medya Dosyası Seç",
			Filter = "Medya Dosyaları|*.mp4;*.mkv;*.mov;*.webm;*.gif;*.png|Tüm Dosyalar|*.*"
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
			_metaLabel.Text = "Henüz bir dosya seçilmedi.";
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
			_selectedDurationLabel.Text = IsVideoFile(_currentFilePath) ? "Seçili: —" : "Görsel dosyası (video araçları devre dışı)";
			UpdateToolAvailability();
			await UpdatePreviewFrameAsync(0.0);
			return;
		}
		double value2 = (double)_mediaInfo.FileSizeBytes / 1048576.0;
		_metaLabel.Text = $"{_mediaInfo.Width}×{_mediaInfo.Height}  •  {_mediaInfo.DurationSeconds:F1} sn  •  {value2:F2} MB  •  {_mediaInfo.VideoCodec.ToUpperInvariant()}" + (_mediaInfo.HasAudio ? " + Ses" : " (Sessiz)");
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
			_statusLabel.Text = "Silinecek geçerli dosya yok.";
			return;
		}
		string fileName = Path.GetFileName(_currentFilePath);
		if (MessageBox.Show(this, "\"" + fileName + "\" kalıcı olarak silinsin mi?", "QuickCap", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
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
			_statusLabel.Text = "Silindi: " + fileName;
			await LoadMediaInfoAsync();
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, "Dosya silinemedi:\n" + ex.Message, "QuickCap", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
			_statusLabel.Text = "Bitiş saniyesi başlangıçtan büyük olmalıdır.";
			return;
		}
		string directoryName = Path.GetDirectoryName(_currentFilePath) ?? Environment.CurrentDirectory;
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(_currentFilePath);
		string outPath = BuildUniqueOutputPath(directoryName, fileNameWithoutExtension, "trim", ".mp4");
		await ExecuteMediaJobAsync("Kırpma işlemi sürüyor...", (IProgress<double> progress, CancellationToken ct) => _mediaTools.TrimAsync(_currentFilePath, outPath, start, end, _losslessTrimToggle.Checked, _resolvedEncoder, progress, ct), outPath);
	}

	private async Task RunCompressAsync()
	{
		if (EnsureVideoSelected())
		{
			CompressionPreset preset = _compressPresetCombo.SelectedIndex switch
			{
				0 => CompressionPreset.Discord8MB, 
				1 => CompressionPreset.Discord25MB, 
				2 => CompressionPreset.WebWhatsApp720p, 
				_ => CompressionPreset.HighEfficiency, 
			};
			string value = preset switch
			{
				CompressionPreset.Discord8MB => "discord8mb", 
				CompressionPreset.Discord25MB => "discord25mb", 
				CompressionPreset.WebWhatsApp720p => "720p", 
				_ => "compact", 
			};
			string directoryName = Path.GetDirectoryName(_currentFilePath) ?? Environment.CurrentDirectory;
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(_currentFilePath);
			string outPath = BuildUniqueOutputPath(directoryName, fileNameWithoutExtension, value, ".mp4");
			await ExecuteMediaJobAsync("Video sıkıştırılıyor...", (IProgress<double> progress, CancellationToken ct) => _mediaTools.CompressAsync(_currentFilePath, outPath, preset, _resolvedEncoder, progress, ct), outPath);
		}
	}

	private async Task RunGifAsync()
	{
		if (EnsureVideoSelected())
		{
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
			await ExecuteMediaJobAsync("GIF oluşturuluyor (palettegen + paletteuse)...", (IProgress<double> progress, CancellationToken ct) => _mediaTools.ConvertToGifAsync(_currentFilePath, outPath, (int)_gifFpsNum.Value, (int)_gifWidthNum.Value, start, end, progress, ct), outPath);
		}
	}

	private async Task ExecuteMediaJobAsync(string busyText, Func<IProgress<double>, CancellationToken, Task<bool>> job, string outputPath)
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
			_statusLabel.Text = $"{busyText} (%{value2})";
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
				_currentFilePath = outputPath;
				_filePathBox.Text = outputPath;
				await LoadMediaInfoAsync();
				if (IsDisposed)
				{
					return;
				}
				double value = (double)new FileInfo(outputPath).Length / 1048576.0;
				finalStatus = $"Tamamlandı: {Path.GetFileName(outputPath)} ({value:F2} MB)";
				_progressBar.Value = 100;
			}
			else
			{
				finalStatus = "İşlem tamamlanamadı.";
			}
		}
		catch (OperationCanceledException)
		{
			finalStatus = "İşlem iptal edildi.";
		}
		catch (Exception ex2)
		{
			finalStatus = "Hata: " + ex2.Message;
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
			_statusLabel.Text = "Lütfen önce geçerli bir medya dosyası seçin.";
			return false;
		}
		if (!IsVideoFile(_currentFilePath))
		{
			_statusLabel.Text = "Bu işlem yalnızca video dosyaları (.mp4, .mkv, .mov, .webm) için kullanılabilir.";
			return false;
		}
		return true;
	}

	private bool EnsureAnyFileSelected()
	{
		if (string.IsNullOrWhiteSpace(_currentFilePath) || !File.Exists(_currentFilePath))
		{
			_statusLabel.Text = "Lütfen önce geçerli bir dosya seçin.";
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
			_statusLabel.Text = "Açılamadı: " + ex.Message;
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
			_statusLabel.Text = "Klasör açılamadı: " + ex.Message;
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
			_statusLabel.Text = "Dosya yolu panoya kopyalandı.";
		}
		catch (Exception ex)
		{
			_statusLabel.Text = "Kopyalanamadı: " + ex.Message;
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
			_statusLabel.Text = "Dosya panoya kopyalandı (Ctrl+V ile doğrudan paylaşabilirsiniz).";
		}
		catch (Exception ex)
		{
			_statusLabel.Text = "Dosya kopyalanamadı: " + ex.Message;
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
