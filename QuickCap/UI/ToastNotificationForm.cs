using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Native;

namespace QuickCap.UI;

public sealed class ToastNotificationForm : Form
{
	private static readonly List<ToastNotificationForm> ActiveToasts = new List<ToastNotificationForm>();

	private static SynchronizationContext? _uiContext;

	private readonly string _title;

	private readonly string _message;

	private readonly Color _accent;

	private readonly string? _actionPath;

	private readonly System.Windows.Forms.Timer _animTimer;

	private readonly int _holdMs;

	private int _phase;

	private int _fadeStep;

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 134217864;
			return createParams;
		}
	}

	protected override bool ShowWithoutActivation => true;

	private ToastNotificationForm(string title, string message, ToastKind kind, int durationMs, string? actionPath)
	{
		_title = title;
		_message = message;
		_actionPath = actionPath;
		_accent = kind switch
		{
			ToastKind.Success => DarkTheme.AccentGreen, 
			ToastKind.Warning => DarkTheme.AccentAmber, 
			ToastKind.Error => DarkTheme.AccentRed, 
			_ => DarkTheme.AccentBlue, 
		};
		FormBorderStyle = FormBorderStyle.None;
		StartPosition = FormStartPosition.Manual;
		AutoScaleDimensions = new SizeF(96f, 96f);
		AutoScaleMode = AutoScaleMode.Dpi;
		Size = new Size(348, 72);
		TopMost = true;
		ShowInTaskbar = false;
		DoubleBuffered = true;
		Cursor = Cursors.Hand;
		BackColor = Color.FromArgb(20, 24, 33);
		Opacity = 0.0;
		_holdMs = Math.Max(400, durationMs);
		_animTimer = new System.Windows.Forms.Timer
		{
			Interval = 33
		};
		_animTimer.Tick += OnAnimTick;
	}

	public static void ShowToast(string title, string message, ToastKind kind = ToastKind.Info, int durationMs = 3600, string? actionPath = null)
	{
		if (SynchronizationContext.Current is WindowsFormsSynchronizationContext currentCtx)
		{
			_uiContext ??= currentCtx;
		}
		if (_uiContext != null && SynchronizationContext.Current != _uiContext)
		{
			_uiContext.Post(delegate
			{
				ShowToastCore(title, message, kind, durationMs, actionPath);
			}, null);
			return;
		}
		if (SynchronizationContext.Current is not WindowsFormsSynchronizationContext && Application.OpenForms.Count > 0 && Application.OpenForms[0] is Form openForm && openForm.IsHandleCreated && !openForm.IsDisposed)
		{
			try
			{
				openForm.BeginInvoke(delegate
				{
					ShowToastCore(title, message, kind, durationMs, actionPath);
				});
			}
			catch
			{
			}
			return;
		}
		ShowToastCore(title, message, kind, durationMs, actionPath);
	}

	private static void ShowToastCore(string title, string message, ToastKind kind, int durationMs, string? actionPath)
	{
		try
		{
			if (SynchronizationContext.Current is WindowsFormsSynchronizationContext currentCtx)
			{
				_uiContext ??= currentCtx;
			}
			while (ActiveToasts.Count >= 3)
			{
				ToastNotificationForm toastNotificationForm = ActiveToasts[0];
				ActiveToasts.RemoveAt(0);
				if (!toastNotificationForm.IsDisposed)
				{
					toastNotificationForm.Close();
				}
			}
			ToastNotificationForm toastNotificationForm2 = new ToastNotificationForm(title, message, kind, durationMs, actionPath);
			ActiveToasts.Add(toastNotificationForm2);
			RepositionAll();
			toastNotificationForm2.Show();
		}
		catch
		{
		}
	}

	private static void RepositionAll()
	{
		Rectangle rectangle = DarkTheme.GetActiveWorkingArea();
		int margin = 18;
		int gap = 10;
		int num = rectangle.Top + margin;
		foreach (ToastNotificationForm activeToast in ActiveToasts)
		{
			if (!activeToast.IsDisposed)
			{
				activeToast.Location = new Point(rectangle.Right - activeToast.Width - margin, num);
				num += activeToast.Height + gap;
			}
		}
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button == MouseButtons.Left && !string.IsNullOrWhiteSpace(_actionPath))
		{
			try
			{
				if (File.Exists(_actionPath))
				{
					using Process? p = Process.Start("explorer.exe", "/select,\"" + _actionPath + "\"");
				}
				else if (Directory.Exists(_actionPath))
				{
					using Process? p = Process.Start(new ProcessStartInfo(_actionPath)
					{
						UseShellExecute = true
					});
				}
			}
			catch
			{
			}
		}
		_animTimer.Stop();
		Close();
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		Win32.ApplyRoundedCorners(Handle);
		Win32.ExcludeFromCapture(Handle);
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		Win32.ApplyRoundedCorners(Handle);
		Win32.ExcludeFromCapture(Handle);
		RepositionAll();
		_animTimer.Start();
	}

	private void OnAnimTick(object? sender, EventArgs e)
	{
		if (_phase == 0)
		{
			_fadeStep++;
			if (_fadeStep >= 6)
			{
				Opacity = 0.96;
				_phase = 1;
				_animTimer.Interval = _holdMs;
			}
			else
			{
				Opacity = (double)_fadeStep / 6.0 * 0.96;
			}
			return;
		}
		if (_phase == 1)
		{
			_phase = 2;
			_fadeStep = 0;
			_animTimer.Interval = 33;
			return;
		}
		_fadeStep++;
		double num = 1.0 - (double)_fadeStep / 10.0;
		if (num <= 0.02)
		{
			_animTimer.Stop();
			Close();
		}
		else
		{
			Opacity = num * 0.96;
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		using (SolidBrush brush = new SolidBrush(BackColor))
		{
			graphics.FillRectangle(brush, ClientRectangle);
		}
		float scale = DarkTheme.DpiScale(this);
		using (GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(10f * scale, 14f * scale, 4.5f * scale, Height - 28f * scale), 2.5f * scale))
		{
			using SolidBrush brush2 = new SolidBrush(_accent);
			graphics.FillPath(brush2, path);
		}
		using (Pen pen = new Pen(DarkTheme.Border, 1.2f))
		{
			graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
		}
		int xPad = DarkTheme.ScaleInt(this, 24);
		int rightPad = DarkTheme.ScaleInt(this, 12);
		Rectangle bounds = new Rectangle(xPad, DarkTheme.ScaleInt(this, 12), Math.Max(1, Width - xPad - rightPad), DarkTheme.ScaleInt(this, 22));
		Rectangle bounds2 = new Rectangle(xPad, DarkTheme.ScaleInt(this, 34), Math.Max(1, Width - xPad - rightPad), DarkTheme.ScaleInt(this, 26));
		TextRenderer.DrawText(graphics, _title, DarkTheme.FontBodyBold, bounds, DarkTheme.TextPrimary, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		TextRenderer.DrawText(graphics, _message, DarkTheme.FontSmall, bounds2, DarkTheme.TextSecondary, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
	}

	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		ActiveToasts.Remove(this);
		RepositionAll();
		base.OnFormClosed(e);
		Dispose();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_animTimer.Stop();
			_animTimer.Dispose();
		}
		base.Dispose(disposing);
	}
}
