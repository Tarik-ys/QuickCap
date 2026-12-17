using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QuickCap.Native;

namespace QuickCap.UI;

public sealed class CountdownOverlayForm : Form
{
	private readonly Timer _timer;

	private int _remaining = 3;

	private float _progress = 1f;

	private int _ticksInSecond;

	private nint _keyHook;

	private Win32.LowLevelHookProc? _keyProc;

	public bool WasCancelled { get; private set; }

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

	public CountdownOverlayForm(Rectangle targetArea)
	{
		FormBorderStyle = FormBorderStyle.None;
		StartPosition = FormStartPosition.Manual;
		AutoScaleDimensions = new SizeF(96f, 96f);
		AutoScaleMode = AutoScaleMode.Dpi;
		Size = new Size(164, 164);
		TopMost = true;
		ShowInTaskbar = false;
		DoubleBuffered = true;
		KeyPreview = true;
		BackColor = Color.Magenta;
		TransparencyKey = Color.Magenta;
		Rectangle rectangle = ((!targetArea.IsEmpty) ? targetArea : DarkTheme.GetActiveWorkingArea());
		Location = new Point(rectangle.X + (rectangle.Width - Width) / 2, rectangle.Y + (rectangle.Height - Height) / 2);
		_timer = new Timer
		{
			Interval = 25
		};
		_timer.Tick += OnTick;
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		Win32.ExcludeFromCapture(Handle);
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		Win32.ExcludeFromCapture(Handle);
		InstallEscHook();
		_timer.Start();
	}

	private void InstallEscHook()
	{
		if (_keyHook != IntPtr.Zero)
		{
			return;
		}
		try
		{
			using Process process = Process.GetCurrentProcess();
			using ProcessModule? processModule = process.MainModule;
			nint moduleHandle = Win32.GetModuleHandle(processModule?.ModuleName);
			_keyProc = KeyboardHookCallback;
			_keyHook = Win32.SetWindowsHookEx(13, _keyProc, moduleHandle, 0u);
		}
		catch
		{
			_keyHook = IntPtr.Zero;
		}
	}

	private void RemoveEscHook()
	{
		if (_keyHook != IntPtr.Zero)
		{
			Win32.UnhookWindowsHookEx(_keyHook);
			_keyHook = IntPtr.Zero;
		}
	}

	private nint KeyboardHookCallback(int nCode, nint wParam, nint lParam)
	{
		if (nCode >= 0 && ((IntPtr)wParam).ToInt32() == 256 && Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam).vkCode == 27)
		{
			if (IsHandleCreated && !IsDisposed)
			{
				try
				{
					BeginInvoke(CancelCountdown);
				}
				catch
				{
				}
			}
			return 1;
		}
		return Win32.CallNextHookEx(_keyHook, nCode, wParam, lParam);
	}

	private void CancelCountdown()
	{
		if (IsDisposed || WasCancelled)
		{
			return;
		}
		WasCancelled = true;
		_timer.Stop();
		RemoveEscHook();
		DialogResult = DialogResult.Cancel;
		Close();
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Escape)
		{
			CancelCountdown();
		}
		else
		{
			base.OnKeyDown(e);
		}
	}

	private void OnTick(object? sender, EventArgs e)
	{
		_ticksInSecond++;
		_progress = Math.Max(0f, 1f - (float)_ticksInSecond / 40f);
		if (_ticksInSecond >= 40)
		{
			_ticksInSecond = 0;
			_remaining--;
			if (_remaining <= 0)
			{
				_timer.Stop();
				RemoveEscHook();
				DialogResult = DialogResult.OK;
				Close();
				return;
			}
			_progress = 1f;
		}
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		float scale = DarkTheme.DpiScale(this);
		float pad = 10f * scale;
		RectangleF rect = new RectangleF(pad, pad, Width - pad * 2f, Height - pad * 2f);
		using (SolidBrush brush = new SolidBrush(Color.FromArgb(22, 26, 36)))
		{
			graphics.FillEllipse(brush, rect);
		}
		using (Pen pen = new Pen(DarkTheme.BgElevated, 8f * scale))
		{
			graphics.DrawEllipse(pen, rect);
		}
		using (Pen pen2 = new Pen(DarkTheme.AccentBlue, 8f * scale)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		})
		{
			graphics.DrawArc(pen2, rect, -90f, 360f * _progress);
		}
		using Font font = new Font("Segoe UI", 46f, FontStyle.Bold);
		using StringFormat format = new StringFormat
		{
			Alignment = StringAlignment.Center,
			LineAlignment = StringAlignment.Center
		};
		graphics.DrawString(_remaining.ToString(), font, Brushes.White, new RectangleF(0f, -4f * scale, Width, Height - 14f * scale), format);
		using SolidBrush brush2 = new SolidBrush(DarkTheme.TextSecondary);
		graphics.DrawString("Esc: İptal", DarkTheme.FontSmall, brush2, new RectangleF(0f, Height - 38f * scale, Width, 18f * scale), format);
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		_timer.Stop();
		RemoveEscHook();
		base.OnFormClosing(e);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_timer.Stop();
			_timer.Dispose();
			RemoveEscHook();
		}
		base.Dispose(disposing);
	}
}
