using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QuickCap.Native;
using QuickCap.Services;

namespace QuickCap.UI;

public sealed class WindowPickerForm : Form
{
	private const int WM_DPICHANGED = 736;

	private const int WM_LBUTTONUP = 514;

	private const int WM_RBUTTONUP = 517;

	private readonly Rectangle _virtualBounds;

	private readonly uint _currentPid;

	private readonly Timer _pollTimer;

	private nint _mouseHook;

	private nint _keyHook;

	private Win32.LowLevelHookProc? _mouseProc;

	private Win32.LowLevelHookProc? _keyProc;

	private nint _hoveredHwnd;

	private Rectangle _hoveredScreenRect = Rectangle.Empty;

	private string _hoveredTitle = string.Empty;

	private bool _finished;

	private bool _sawLeftDown;

	private bool _sawRightDown;

	public nint SelectedWindowHandle { get; private set; } = IntPtr.Zero;

	public Rectangle SelectedWindowBounds { get; private set; } = Rectangle.Empty;

	public string SelectedWindowTitle { get; private set; } = string.Empty;

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 134217896;
			return createParams;
		}
	}

	protected override bool ShowWithoutActivation => true;

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == WM_DPICHANGED)
		{
			m.Result = IntPtr.Zero;
			return;
		}
		base.WndProc(ref m);
	}

	public WindowPickerForm()
	{
		_virtualBounds = SystemInformation.VirtualScreen;
		if (_virtualBounds.Width <= 0 || _virtualBounds.Height <= 0)
		{
			_virtualBounds = new Rectangle(0, 0, 1920, 1080);
		}
		_currentPid = (uint)Environment.ProcessId;
		FormBorderStyle = FormBorderStyle.None;
		StartPosition = FormStartPosition.Manual;
		Bounds = _virtualBounds;
		TopMost = true;
		ShowInTaskbar = false;
		DoubleBuffered = true;
		BackColor = Color.Magenta;
		TransparencyKey = Color.Magenta;
		_pollTimer = new Timer
		{
			Interval = 35
		};
		_pollTimer.Tick += (object? _, EventArgs _) =>
		{
			UpdateHoveredWindow();
		};
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		Bounds = _virtualBounds;
		InstallHooks();
		UpdateHoveredWindow();
		_pollTimer.Start();
	}

	private void InstallHooks()
	{
		using Process process = Process.GetCurrentProcess();
		using ProcessModule? processModule = process.MainModule;
		nint moduleHandle = Win32.GetModuleHandle(processModule?.ModuleName);
		_mouseProc = MouseHookCallback;
		_keyProc = KeyboardHookCallback;
		_mouseHook = Win32.SetWindowsHookEx(14, _mouseProc, moduleHandle, 0u);
		_keyHook = Win32.SetWindowsHookEx(13, _keyProc, moduleHandle, 0u);
		if (_mouseHook == IntPtr.Zero || _keyHook == IntPtr.Zero)
		{
			QuickCap.Services.AppLogger.Error($"WindowPickerForm hook install partial failure (mouse={_mouseHook != IntPtr.Zero}, key={_keyHook != IntPtr.Zero}).");
		}
	}

	private void RemoveHooks()
	{
		if (_mouseHook != IntPtr.Zero)
		{
			Win32.UnhookWindowsHookEx(_mouseHook);
			_mouseHook = IntPtr.Zero;
		}
		if (_keyHook != IntPtr.Zero)
		{
			Win32.UnhookWindowsHookEx(_keyHook);
			_keyHook = IntPtr.Zero;
		}
	}

	private void SafeBeginClose(DialogResult result)
	{
		if (IsDisposed || !IsHandleCreated)
		{
			return;
		}
		try
		{
			BeginInvoke(delegate
			{
				if (!IsDisposed)
				{
					DialogResult = result;
					Close();
				}
			});
		}
		catch
		{
		}
	}

	private nint MouseHookCallback(int nCode, nint wParam, nint lParam)
	{
		if (nCode >= 0 && !_finished)
		{
			switch (((IntPtr)wParam).ToInt32())
			{
			case 513:
				if (_hoveredHwnd != IntPtr.Zero && _hoveredScreenRect.Width >= 16 && _hoveredScreenRect.Height >= 16)
				{
					_sawLeftDown = true;
					return 1;
				}
				break;
			case WM_LBUTTONUP:
				if (_sawLeftDown)
				{
					_sawLeftDown = false;
					if (_hoveredHwnd != IntPtr.Zero && _hoveredScreenRect.Width >= 16 && _hoveredScreenRect.Height >= 16)
					{
						_finished = true;
						SelectedWindowHandle = _hoveredHwnd;
						SelectedWindowBounds = Win32.NormalizeEvenRectangle(_hoveredScreenRect);
						SelectedWindowTitle = _hoveredTitle;
						SafeBeginClose(DialogResult.OK);
					}
					return 1;
				}
				break;
			case 516:
				_sawRightDown = true;
				return 1;
			case WM_RBUTTONUP:
				if (_sawRightDown)
				{
					_sawRightDown = false;
					_finished = true;
					SafeBeginClose(DialogResult.Cancel);
					return 1;
				}
				break;
			}
		}
		return Win32.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
	}

	private nint KeyboardHookCallback(int nCode, nint wParam, nint lParam)
	{
		if (nCode >= 0 && !_finished && ((IntPtr)wParam).ToInt32() == 256 && Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam).vkCode == 27)
		{
			_finished = true;
			SafeBeginClose(DialogResult.Cancel);
			return 1;
		}
		return Win32.CallNextHookEx(_keyHook, nCode, wParam, lParam);
	}

	private void UpdateHoveredWindow()
	{
		Point position = System.Windows.Forms.Cursor.Position;
		nint num = Win32.WindowFromPoint(new Win32.POINT(position.X, position.Y));
		if (num == IntPtr.Zero)
		{
			return;
		}
		nint num2 = Win32.GetAncestor(num, 2u);
		if (num2 == IntPtr.Zero)
		{
			num2 = num;
		}
		Win32.GetWindowThreadProcessId(num2, out var lpdwProcessId);
		if (lpdwProcessId == _currentPid || !Win32.IsWindowVisible(num2))
		{
			return;
		}
		Rectangle extendedWindowBounds = Win32.GetExtendedWindowBounds(num2);
		if (extendedWindowBounds.Width < 16 || extendedWindowBounds.Height < 16)
		{
			return;
		}
		Rectangle rectangle = Rectangle.Intersect(extendedWindowBounds, _virtualBounds);
		if (rectangle.Width >= 16 && rectangle.Height >= 16 && (num2 != _hoveredHwnd || rectangle != _hoveredScreenRect))
		{
			_hoveredHwnd = num2;
			_hoveredScreenRect = rectangle;
			_hoveredTitle = Win32.GetWindowTitle(num2);
			if (string.IsNullOrWhiteSpace(_hoveredTitle))
			{
				_hoveredTitle = LocalizationService.T("window_picker.fallback_title");
			}
			Invalidate();
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		Rectangle activeMonLocal = GetLocalMonitorBounds(System.Windows.Forms.Cursor.Position);
		int xAnchor = activeMonLocal.X + activeMonLocal.Width / 2;
		int y = activeMonLocal.Y + 26;
		DrawPill(graphics, $"{LocalizationService.T("window_picker.instruction")}  •  {LocalizationService.T("window_picker.cancel_hint")}", xAnchor, y, centerX: true, activeMonLocal);
		if (_hoveredScreenRect.IsEmpty)
		{
			return;
		}
		RectangleF rectangleF = new RectangleF(_hoveredScreenRect.X - _virtualBounds.X + 2, _hoveredScreenRect.Y - _virtualBounds.Y + 2, Math.Max(4, _hoveredScreenRect.Width - 4), Math.Max(4, _hoveredScreenRect.Height - 4));
		using GraphicsPath path = DarkTheme.CreateRoundedRect(rectangleF, 10f);
		using Pen pen = new Pen(DarkTheme.AccentBlue, 4f);
		graphics.DrawPath(pen, path);
		using GraphicsPath path2 = DarkTheme.CreateRoundedRect(RectangleF.Inflate(rectangleF, -3f, -3f), 8f);
		using Pen pen2 = new Pen(Color.White, 1.2f);
		graphics.DrawPath(pen2, path2);
		Rectangle rectangle2 = Win32.NormalizeEvenRectangle(_hoveredScreenRect);
		string value = ((_hoveredTitle.Length > 46) ? (_hoveredTitle.Substring(0, 46) + "…") : _hoveredTitle);
		string text = $"{value}  •  {rectangle2.Width} × {rectangle2.Height}";
		Rectangle winMonLocal = GetLocalMonitorBounds(new Point(_hoveredScreenRect.X + _hoveredScreenRect.Width / 2, _hoveredScreenRect.Y + _hoveredScreenRect.Height / 2));
		int xAnchor2 = (int)rectangleF.X + 12;
		int y2 = ((rectangleF.Y > winMonLocal.Top + 44f) ? ((int)rectangleF.Y - 38) : ((int)rectangleF.Y + 12));
		DrawPill(graphics, text, xAnchor2, y2, centerX: false, winMonLocal);
	}

	private Rectangle GetLocalMonitorBounds(Point screenPoint)
	{
		Rectangle bounds;
		try
		{
			bounds = Screen.FromPoint(screenPoint).Bounds;
		}
		catch
		{
			bounds = _virtualBounds;
		}
		return new Rectangle(bounds.X - _virtualBounds.X, bounds.Y - _virtualBounds.Y, bounds.Width, bounds.Height);
	}

	private static void DrawPill(Graphics g, string text, int xAnchor, int y, bool centerX, Rectangle clampBounds)
	{
		SizeF sizeF = g.MeasureString(text, DarkTheme.FontBodyBold);
		int num = (int)Math.Ceiling(sizeF.Width) + 28;
		int num2 = (int)Math.Ceiling(sizeF.Height) + 12;
		int num3 = (centerX ? (xAnchor - num / 2) : xAnchor);
		int minX = clampBounds.Left + 8;
		int maxX = Math.Max(minX, clampBounds.Right - num - 8);
		int minY = clampBounds.Top + 8;
		int maxY = Math.Max(minY, clampBounds.Bottom - num2 - 8);
		num3 = Math.Clamp(num3, minX, maxX);
		y = Math.Clamp(y, minY, maxY);
		using GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(num3, y, num, num2), (float)num2 / 2f);
		using SolidBrush brush = new SolidBrush(Color.FromArgb(22, 26, 36));
		using Pen pen = new Pen(DarkTheme.AccentBlue, 1.6f);
		g.FillPath(brush, path);
		g.DrawPath(pen, path);
		g.DrawString(text, DarkTheme.FontBodyBold, Brushes.White, num3 + 14, y + 6);
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		_pollTimer.Stop();
		RemoveHooks();
		base.OnFormClosing(e);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_pollTimer.Dispose();
			RemoveHooks();
		}
		base.Dispose(disposing);
	}
}
