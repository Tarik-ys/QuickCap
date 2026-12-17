using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Services;

namespace QuickCap.UI;

public sealed class RecordingsGalleryForm : Form
{
	private readonly string _rootDirectory;

	private readonly Action<string> _openInEditor;

	private readonly MediaToolsService _mediaTools = new MediaToolsService();

	private readonly FlowLayoutPanel _listPanel;

	private readonly Label _headerSummary;

	private readonly ModernComboBox _filterCombo;

	private readonly List<Image> _loadedThumbnails = new List<Image>();

	private CancellationTokenSource? _loadCts;

	public RecordingsGalleryForm(string rootDirectory, Action<string> openInEditor)
	{
		_rootDirectory = rootDirectory;
		_openInEditor = openInEditor;
		SuspendLayout();
		Text = LocalizationService.T("gallery.window_title");
		ClientSize = new Size(800, 560);
		MinimumSize = new Size(660, 420);
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = true;
		KeyPreview = true;
		StartPosition = FormStartPosition.CenterScreen;
		DarkTheme.ApplyToForm(this);
		Panel topBar = new Panel
		{
			Dock = DockStyle.Top,
			Height = 56,
			BackColor = DarkTheme.BgSidebar,
			Padding = new Padding(18, 10, 18, 10)
		};
		topBar.Paint += (object? _, PaintEventArgs e) =>
		{
			using Pen pen = new Pen(DarkTheme.BorderSubtle);
			e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
		};
		Label label = new Label
		{
			Text = LocalizationService.T("gallery.heading"),
			Location = new Point(18, 10),
			AutoSize = true,
			Font = DarkTheme.FontTitle,
			ForeColor = DarkTheme.TextPrimary
		};
		_headerSummary = new Label
		{
			Text = LocalizationService.T("gallery.scanning"),
			Location = new Point(18, 34),
			Size = new Size(ClientSize.Width - 426, 18),
			Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
			AutoEllipsis = true,
			Font = DarkTheme.FontSmall,
			ForeColor = DarkTheme.TextSecondary
		};
		_filterCombo = new ModernComboBox
		{
			Location = new Point(ClientSize.Width - 398, 13),
			Width = 128,
			Anchor = AnchorStyles.Top | AnchorStyles.Right
		};
		_filterCombo.Items.AddRange(new object[4]
		{
			LocalizationService.T("gallery.filter.all"),
			LocalizationService.T("gallery.filter.videos"),
			LocalizationService.T("gallery.filter.gif"),
			LocalizationService.T("gallery.filter.images")
		});
		_filterCombo.SelectedIndex = 0;
		_filterCombo.SelectedIndexChanged += async (object? _, EventArgs _) =>
		{
			await SafeLoadGalleryAsync();
		};
		ModernButton modernButton = ModernButton.CreateSecondary(LocalizationService.T("gallery.refresh"), VectorIcon.Refresh, 116, 32);
		modernButton.Location = new Point(ClientSize.Width - 262, 12);
		modernButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		modernButton.Click += async (object? _, EventArgs _) =>
		{
			await SafeLoadGalleryAsync();
		};
		ModernButton modernButton2 = ModernButton.CreateAccent(LocalizationService.T("gallery.open_folder"), DarkTheme.AccentBlue, VectorIcon.Folder, 124, 32);
		modernButton2.Location = new Point(ClientSize.Width - 138, 12);
		modernButton2.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		modernButton2.Click += (object? _, EventArgs _) =>
		{
			try
			{
				Directory.CreateDirectory(_rootDirectory);
				using Process? p = Process.Start(new ProcessStartInfo("explorer.exe", "\"" + _rootDirectory + "\"")
				{
					UseShellExecute = false
				});
			}
			catch (Exception ex)
			{
				ToastNotificationForm.ShowToast(LocalizationService.T("notify.open_folder_error"), ex.Message, ToastKind.Error);
			}
		};
		topBar.Controls.AddRange(new Control[5] { label, _headerSummary, _filterCombo, modernButton, modernButton2 });
		_listPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			AutoScroll = true,
			FlowDirection = FlowDirection.TopDown,
			WrapContents = false,
			Padding = new Padding(16, 12, 16, 12),
			BackColor = DarkTheme.BgDark
		};
		_listPanel.SizeChanged += (object? _, EventArgs _) =>
		{
			ResizeCards();
		};
		Controls.Add(_listPanel);
		Controls.Add(topBar);
		ResumeLayout(performLayout: true);
		Shown += async (object? _, EventArgs _) =>
		{
			await SafeLoadGalleryAsync();
		};
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Escape)
		{
			Close();
			e.Handled = true;
			return;
		}
		base.OnKeyDown(e);
	}

	private void ResizeCards()
	{
		int cardWidth = Math.Max(420, _listPanel.ClientSize.Width - _listPanel.Padding.Horizontal - 22);
		foreach (Control ctrl in _listPanel.Controls)
		{
			ctrl.Width = cardWidth;
		}
	}

	private async Task SafeLoadGalleryAsync()
	{
		try
		{
			await LoadGalleryAsync();
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex)
		{
			AppLogger.Error("Gallery load failed: " + ex.Message);
			if (!IsDisposed)
			{
				_headerSummary.Text = LocalizationService.T("gallery.scan_error");
			}
		}
	}

	private HashSet<string> GetActiveExtensions()
	{
		return _filterCombo.SelectedIndex switch
		{
			1 => new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mkv", ".webm" },
			2 => new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".gif" },
			3 => new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png" },
			_ => new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mkv", ".webm", ".gif", ".png" }
		};
	}

	private async Task LoadGalleryAsync()
	{
		_loadCts?.Cancel();
		_loadCts?.Dispose();
		_loadCts = new CancellationTokenSource();
		CancellationToken ct = _loadCts.Token;
		ClearItems();
		if (!Directory.Exists(_rootDirectory))
		{
			_headerSummary.Text = $"{LocalizationService.T("gallery.no_folder")}  •  {LocalizationService.T("gallery.storage_badge", 0, 0.0)}";
			return;
		}
		_headerSummary.Text = LocalizationService.T("gallery.scanning");
		HashSet<string> exts = GetActiveExtensions();
		string rootDir = _rootDirectory;
		var (list, stats) = await Task.Run(() =>
		{
			ct.ThrowIfCancellationRequested();
			EnumerationOptions opts = new EnumerationOptions
			{
				IgnoreInaccessible = true,
				RecurseSubdirectories = true
			};
			List<FileInfo> files = (from f in Directory.EnumerateFiles(rootDir, "*.*", opts)
				where exts.Contains(Path.GetExtension(f))
				select new FileInfo(f) into f
				orderby f.LastWriteTime descending
				select f).Take(25).ToList();
			StorageStats computedStats = StorageMaintenanceService.ComputeStats(rootDir);
			return (files, computedStats);
		}, ct);
		if (ct.IsCancellationRequested || IsDisposed)
		{
			return;
		}
		string storageBadge = LocalizationService.T("gallery.storage_badge", stats.TotalFiles, stats.TotalMegabytes);
		if (list.Count == 0)
		{
			_headerSummary.Text = $"{LocalizationService.T("gallery.empty")}  •  {storageBadge}";
		}
		else
		{
			double shownMb = (double)list.Sum((FileInfo f) => f.Length) / 1048576.0;
			_headerSummary.Text = $"{LocalizationService.T("gallery.showing_count", list.Count, shownMb)}  •  {storageBadge}";
		}
		List<(string, PictureBox)> list2 = new List<(string, PictureBox)>();
		int num = Math.Max(420, _listPanel.ClientSize.Width - _listPanel.Padding.Horizontal - 22);
		foreach (FileInfo fi in list)
		{
			ModernCard modernCard = new ModernCard
			{
				Size = new Size(num, 86),
				Margin = new Padding(0, 0, 0, 10),
				CornerRadius = 10f
			};
			PictureBox pictureBox = new PictureBox
			{
				Location = new Point(10, 11),
				Size = new Size(114, 64),
				BackColor = DarkTheme.BgDark,
				SizeMode = PictureBoxSizeMode.Zoom
			};
			list2.Add((fi.FullName, pictureBox));
			string relativePath = Path.GetRelativePath(_rootDirectory, fi.DirectoryName ?? _rootDirectory);
			string text = ((relativePath == ".") ? string.Empty : ("[" + relativePath + "]  "));
			Label label = new Label
			{
				Text = text + fi.Name,
				Location = new Point(136, 14),
				Size = new Size(Math.Max(120, num - 412), 22),
				Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
				ForeColor = DarkTheme.TextPrimary,
				Font = DarkTheme.FontBodyBold,
				BackColor = DarkTheme.BgSurface,
				AutoEllipsis = true
			};
			double value2 = (double)fi.Length / 1048576.0;
			Label label2 = new Label
			{
				Text = $"{fi.LastWriteTime:dd.MM.yyyy HH:mm:ss}  •  {value2:F2} MB  •  {fi.Extension.TrimStart('.').ToUpperInvariant()}",
				Location = new Point(136, 40),
				Size = new Size(Math.Max(120, num - 412), 20),
				Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
				ForeColor = DarkTheme.TextSecondary,
				Font = DarkTheme.FontSmall,
				BackColor = DarkTheme.BgSurface,
				AutoEllipsis = true
			};
			string filePath = fi.FullName;
			int num2 = num - 264;
			ModernButton modernButton = ModernButton.CreateAccent("", DarkTheme.AccentBlue, VectorIcon.Play, 38, 32);
			modernButton.Location = new Point(num2, 27);
			modernButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			modernButton.Click += (object? _, EventArgs _) =>
			{
				try
				{
					using Process? p = Process.Start(new ProcessStartInfo(filePath)
					{
						UseShellExecute = true
					});
				}
				catch (Exception ex)
				{
					ToastNotificationForm.ShowToast(LocalizationService.T("gallery.open_failed"), ex.Message, ToastKind.Error);
				}
			};
			ModernButton modernButton2 = ModernButton.CreateSecondary(LocalizationService.T("gallery.edit"), VectorIcon.Scissors, 104, 32);
			modernButton2.Location = new Point(num2 + 44, 27);
			modernButton2.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			modernButton2.Click += (object? _, EventArgs _) =>
			{
				_openInEditor(filePath);
			};
			ModernButton modernButton3 = ModernButton.CreateSecondary("", VectorIcon.FileCopy, 38, 32);
			modernButton3.Location = new Point(num2 + 154, 27);
			modernButton3.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			modernButton3.Click += (object? _, EventArgs _) =>
			{
				try
				{
					Clipboard.SetFileDropList(new StringCollection { filePath });
					ToastNotificationForm.ShowToast(LocalizationService.T("gallery.copied_title"), fi.Name, ToastKind.Success, 2200, filePath);
				}
				catch (Exception ex)
				{
					ToastNotificationForm.ShowToast(LocalizationService.T("gallery.copy_failed"), ex.Message, ToastKind.Error);
				}
			};
			ModernButton modernButton4 = ModernButton.CreateSecondary("", VectorIcon.Trash, 38, 32);
			modernButton4.Location = new Point(num2 + 198, 27);
			modernButton4.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			modernButton4.HoverColor = Color.FromArgb(120, 38, 44);
			modernButton4.Click += async (object? _, EventArgs _) =>
			{
				if (MessageBox.Show(this, LocalizationService.T("gallery.delete_confirm", fi.Name), "QuickCap", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes)
				{
					try
					{
						File.Delete(filePath);
						await SafeLoadGalleryAsync();
					}
					catch (Exception ex)
					{
						MessageBox.Show(this, LocalizationService.T("gallery.delete_failed", ex.Message), "QuickCap", MessageBoxButtons.OK, MessageBoxIcon.Error);
					}
				}
			};
			modernCard.Controls.AddRange(new Control[7] { pictureBox, label, label2, modernButton, modernButton2, modernButton3, modernButton4 });
			_listPanel.Controls.Add(modernCard);
		}
		foreach (var (filePath2, box) in list2)
		{
			if (ct.IsCancellationRequested || IsDisposed)
			{
				break;
			}
			try
			{
				Bitmap? bitmap = await _mediaTools.ExtractThumbnailAsync(filePath2, 0.3, 220, ct);
				if (bitmap != null && !ct.IsCancellationRequested && !box.IsDisposed && !IsDisposed)
				{
					_loadedThumbnails.Add(bitmap);
					box.Image = bitmap;
				}
				else
				{
					bitmap?.Dispose();
				}
			}
			catch (OperationCanceledException)
			{
				break;
			}
			catch
			{
			}
		}
	}

	private void ClearItems()
	{
		Control[] oldControls = new Control[_listPanel.Controls.Count];
		_listPanel.Controls.CopyTo(oldControls, 0);
		_listPanel.Controls.Clear();
		foreach (Control c in oldControls)
		{
			c.Dispose();
		}
		foreach (Image loadedThumbnail in _loadedThumbnails)
		{
			loadedThumbnail.Dispose();
		}
		_loadedThumbnails.Clear();
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		_loadCts?.Cancel();
		base.OnFormClosing(e);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_loadCts?.Dispose();
			ClearItems();
		}
		base.Dispose(disposing);
	}
}
