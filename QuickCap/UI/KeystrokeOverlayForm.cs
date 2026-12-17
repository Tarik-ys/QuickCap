using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QuickCap.Native;

namespace QuickCap.UI;

public sealed class KeystrokeOverlayForm : Form
{
	private sealed class KeyBadge
	{
		public required string Text { get; init; }

		public long CreatedMs { get; init; }
	}

	private sealed class ClickRipple
	{
		public Point ScreenPoint { get; init; }

		public Color Color { get; init; }

		public long CreatedMs { get; init; }
	}

	private const int WM_DPICHANGED = 736;

	private const int BadgeLifetimeMs = 1700;

	private const int RippleLifetimeMs = 450;

	private readonly Rectangle _virtualBounds;

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private readonly List<KeyBadge> _badges = new List<KeyBadge>();

	private readonly List<ClickRipple> _ripples = new List<ClickRipple>();

	private readonly HashSet<Keys> _pressedModifiers = new HashSet<Keys>();

	private readonly Timer _animTimer;

	private readonly Font _badgeFont = new Font("Segoe UI", 12f, FontStyle.Bold);

	private Bitmap? _surface;

	private bool _isWindowVisible = true;

	private bool _hasDrawnContent;

	private Rectangle _lastDirtyRect = Rectangle.Empty;

	private nint _dibHbitmap;

	private nint _dibBits;

	private nint _memDc;

	private nint _oldBitmap;

	private nint _screenDc;

	private nint _keyboardHook;

	private nint _mouseHook;

	private Win32.LowLevelHookProc? _keyboardProc;

	private Win32.LowLevelHookProc? _mouseProc;

	private bool _disposed;

	[StructLayout(LayoutKind.Sequential)]
	private struct BITMAPINFOHEADER
	{
		public uint biSize;
		public int biWidth;
		public int biHeight;
		public ushort biPlanes;
		public ushort biBitCount;
		public uint biCompression;
		public uint biSizeImage;
		public int biXPelsPerMeter;
		public int biYPelsPerMeter;
		public uint biClrUsed;
		public uint biClrImportant;
	}

	[DllImport("gdi32.dll", SetLastError = true)]
	private static extern nint CreateDIBSection(nint hdc, ref BITMAPINFOHEADER pbmi, uint usage, out nint ppvBits, nint hSection, uint offset);

	[DllImport("user32.dll")]
	private static extern short GetAsyncKeyState(int vKey);

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 134742184;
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

	public KeystrokeOverlayForm()
	{
		_virtualBounds = SystemInformation.VirtualScreen;
		if (_virtualBounds.Width <= 0 || _virtualBounds.Height <= 0)
		{
			_virtualBounds = new Rectangle(0, 0, 1920, 1080);
		}
		FormBorderStyle = FormBorderStyle.None;
		StartPosition = FormStartPosition.Manual;
		Bounds = _virtualBounds;
		TopMost = true;
		ShowInTaskbar = false;
		InitSurface(_virtualBounds.Width, _virtualBounds.Height);
		_animTimer = new Timer
		{
			Interval = 33
		};
		_animTimer.Tick += (object? _, EventArgs _) =>
		{
			RenderFrame();
		};
	}

	private void InitSurface(int width, int height)
	{
		_screenDc = Win32.GetDC(IntPtr.Zero);
		_memDc = Win32.CreateCompatibleDC(_screenDc);
		BITMAPINFOHEADER bmi = new BITMAPINFOHEADER
		{
			biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
			biWidth = width,
			biHeight = -height,
			biPlanes = 1,
			biBitCount = 32,
			biCompression = 0u
		};
		_dibHbitmap = CreateDIBSection(_memDc, ref bmi, 0u, out _dibBits, IntPtr.Zero, 0u);
		if (_dibHbitmap != IntPtr.Zero && _dibBits != IntPtr.Zero)
		{
			_oldBitmap = Win32.SelectObject(_memDc, _dibHbitmap);
			_surface = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, _dibBits);
		}
		else
		{
			_surface = new Bitmap(width, height, PixelFormat.Format32bppArgb);
		}
	}

	private void ReleaseSurface()
	{
		_surface?.Dispose();
		_surface = null;
		if (_memDc != IntPtr.Zero)
		{
			if (_oldBitmap != IntPtr.Zero)
			{
				Win32.SelectObject(_memDc, _oldBitmap);
				_oldBitmap = IntPtr.Zero;
			}
			Win32.DeleteDC(_memDc);
			_memDc = IntPtr.Zero;
		}
		if (_dibHbitmap != IntPtr.Zero)
		{
			Win32.DeleteObject(_dibHbitmap);
			_dibHbitmap = IntPtr.Zero;
			_dibBits = IntPtr.Zero;
		}
		if (_screenDc != IntPtr.Zero)
		{
			Win32.ReleaseDC(IntPtr.Zero, _screenDc);
			_screenDc = IntPtr.Zero;
		}
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		Bounds = _virtualBounds;
		InstallHooks();
		RenderFrame();
	}

	private void InstallHooks()
	{
		using Process process = Process.GetCurrentProcess();
		using ProcessModule? processModule = process.MainModule;
		nint moduleHandle = Win32.GetModuleHandle(processModule?.ModuleName);
		_keyboardProc = KeyboardHookCallback;
		_mouseProc = MouseHookCallback;
		_keyboardHook = Win32.SetWindowsHookEx(13, _keyboardProc, moduleHandle, 0u);
		_mouseHook = Win32.SetWindowsHookEx(14, _mouseProc, moduleHandle, 0u);
		if (_keyboardHook == IntPtr.Zero || _mouseHook == IntPtr.Zero)
		{
			QuickCap.Services.AppLogger.Error($"KeystrokeOverlayForm hook install partial failure (key={_keyboardHook != IntPtr.Zero}, mouse={_mouseHook != IntPtr.Zero}).");
		}
	}

	private void RemoveHooks()
	{
		if (_keyboardHook != IntPtr.Zero)
		{
			Win32.UnhookWindowsHookEx(_keyboardHook);
			_keyboardHook = IntPtr.Zero;
		}
		if (_mouseHook != IntPtr.Zero)
		{
			Win32.UnhookWindowsHookEx(_mouseHook);
			_mouseHook = IntPtr.Zero;
		}
		_pressedModifiers.Clear();
	}

	private void SafeBeginInvoke(Action action)
	{
		if (_disposed || IsDisposed || !IsHandleCreated)
		{
			return;
		}
		try
		{
			BeginInvoke(delegate
			{
				if (!_disposed && !IsDisposed)
				{
					action();
				}
			});
		}
		catch
		{
		}
	}

	private nint KeyboardHookCallback(int nCode, nint wParam, nint lParam)
	{
		if (nCode >= 0 && !_disposed)
		{
			int num = ((IntPtr)wParam).ToInt32();
			Keys vkCode = (Keys)Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam).vkCode;
			bool flag = num == 256 || num == 260;
			bool flag2 = num == 257 || num == 261;
			if (IsModifierKey(vkCode))
			{
				if (flag)
				{
					_pressedModifiers.Add(NormalizeModifier(vkCode));
				}
				else if (flag2)
				{
					_pressedModifiers.Remove(NormalizeModifier(vkCode));
				}
			}
			else if (flag)
			{
				SyncModifierStates();
				string label = FormatKeyChord(vkCode);
				if (!string.IsNullOrEmpty(label))
				{
					long now = _clock.ElapsedMilliseconds;
					SafeBeginInvoke(delegate
					{
						_badges.Add(new KeyBadge
						{
							Text = label,
							CreatedMs = now
						});
						if (_badges.Count > 5)
						{
							_badges.RemoveAt(0);
						}
						EnsureTimerRunning();
					});
				}
			}
		}
		return Win32.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
	}

	private void SyncModifierStates()
	{
		if ((GetAsyncKeyState(17) & 0x8000) == 0) _pressedModifiers.Remove(Keys.Control);
		if ((GetAsyncKeyState(16) & 0x8000) == 0) _pressedModifiers.Remove(Keys.Shift);
		if ((GetAsyncKeyState(18) & 0x8000) == 0) _pressedModifiers.Remove(Keys.Alt);
		if (((GetAsyncKeyState(91) | GetAsyncKeyState(92)) & 0x8000) == 0) _pressedModifiers.Remove(Keys.LWin);
	}

	private nint MouseHookCallback(int nCode, nint wParam, nint lParam)
	{
		if (nCode >= 0 && !_disposed)
		{
			Color? rippleColor = ((IntPtr)wParam).ToInt32() switch
			{
				513 => (Color?)DarkTheme.AccentBlue, 
				516 => DarkTheme.AccentRed, 
				519 => DarkTheme.AccentAmber, 
				_ => null, 
			};
			if (rippleColor.HasValue)
			{
				Win32.MSLLHOOKSTRUCT mSLLHOOKSTRUCT = Marshal.PtrToStructure<Win32.MSLLHOOKSTRUCT>(lParam);
				Point pt = new Point(mSLLHOOKSTRUCT.pt.X, mSLLHOOKSTRUCT.pt.Y);
				long now = _clock.ElapsedMilliseconds;
				SafeBeginInvoke(delegate
				{
					_ripples.Add(new ClickRipple
					{
						ScreenPoint = pt,
						Color = rippleColor.Value,
						CreatedMs = now
					});
					EnsureTimerRunning();
				});
			}
		}
		return Win32.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
	}

	private void EnsureTimerRunning()
	{
		if (!_isWindowVisible && IsHandleCreated && !IsDisposed)
		{
			Win32.ShowWindow(Handle, Win32.SW_SHOWNOACTIVATE);
			_isWindowVisible = true;
		}
		if (!_animTimer.Enabled)
		{
			_animTimer.Interval = 33;
			_animTimer.Start();
		}
		RenderFrame();
	}

	private void RenderFrame()
	{
		if (_surface == null || !IsHandleCreated || IsDisposed)
		{
			return;
		}
		long now = _clock.ElapsedMilliseconds;
		_badges.RemoveAll((KeyBadge b) => now - b.CreatedMs >= BadgeLifetimeMs);
		_ripples.RemoveAll((ClickRipple r) => now - r.CreatedMs >= RippleLifetimeMs);
		if (_badges.Count == 0 && _ripples.Count == 0)
		{
			if (_hasDrawnContent)
			{
				using (Graphics graphics = Graphics.FromImage(_surface))
				{
					graphics.CompositingMode = CompositingMode.SourceCopy;
					if (!_lastDirtyRect.IsEmpty)
					{
						Rectangle clearRect = Rectangle.Intersect(_lastDirtyRect, new Rectangle(0, 0, _surface.Width, _surface.Height));
						if (!clearRect.IsEmpty)
						{
							graphics.SetClip(clearRect);
							graphics.FillRectangle(Brushes.Transparent, clearRect);
							graphics.ResetClip();
						}
					}
					else
					{
						graphics.Clear(Color.Transparent);
					}
				}
				PushBitmapToLayeredWindow(_surface);
				_hasDrawnContent = false;
				_lastDirtyRect = Rectangle.Empty;
			}
			if (_animTimer.Enabled)
			{
				_animTimer.Stop();
			}
			if (_isWindowVisible)
			{
				Win32.ShowWindow(Handle, Win32.SW_HIDE);
				_isWindowVisible = false;
			}
			return;
		}
		if (!_isWindowVisible)
		{
			Win32.ShowWindow(Handle, Win32.SW_SHOWNOACTIVATE);
			_isWindowVisible = true;
		}
		Rectangle newDirty = Rectangle.Empty;
		using (Graphics graphics = Graphics.FromImage(_surface))
		{
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
			if (!_lastDirtyRect.IsEmpty)
			{
				Rectangle clearRect = Rectangle.Intersect(_lastDirtyRect, new Rectangle(0, 0, _surface.Width, _surface.Height));
				if (!clearRect.IsEmpty)
				{
					graphics.SetClip(clearRect);
					graphics.CompositingMode = CompositingMode.SourceCopy;
					graphics.FillRectangle(Brushes.Transparent, clearRect);
					graphics.ResetClip();
					graphics.CompositingMode = CompositingMode.SourceOver;
				}
			}
			else if (_hasDrawnContent)
			{
				graphics.Clear(Color.Transparent);
			}
			foreach (ClickRipple ripple in _ripples)
			{
				float num = Math.Clamp((float)(now - ripple.CreatedMs) / 450f, 0f, 1f);
				float num2 = 10f + num * 28f;
				int num3 = (int)((1f - num) * 220f);
				if (num3 <= 0)
				{
					continue;
				}
				float num4 = ripple.ScreenPoint.X - _virtualBounds.X;
				float num5 = ripple.ScreenPoint.Y - _virtualBounds.Y;
				using Pen pen = new Pen(Color.FromArgb(num3, ripple.Color), 3f * (1f - num * 0.4f));
				graphics.DrawEllipse(pen, num4 - num2, num5 - num2, num2 * 2f, num2 * 2f);
				using SolidBrush brush = new SolidBrush(Color.FromArgb(num3 / 4, ripple.Color));
				graphics.FillEllipse(brush, num4 - num2 * 0.6f, num5 - num2 * 0.6f, num2 * 1.2f, num2 * 1.2f);
				Rectangle rBounds = Rectangle.FromLTRB(
					(int)Math.Floor(num4 - num2 - 4f),
					(int)Math.Floor(num5 - num2 - 4f),
					(int)Math.Ceiling(num4 + num2 + 4f),
					(int)Math.Ceiling(num5 + num2 + 4f));
				newDirty = newDirty.IsEmpty ? rBounds : Rectangle.Union(newDirty, rBounds);
			}
			if (_badges.Count > 0)
			{
				Rectangle rectangle = DarkTheme.GetActiveWorkingArea();
				int num6 = rectangle.Right - _virtualBounds.X - 28;
				int num7 = rectangle.Bottom - _virtualBounds.Y - 28;
				for (int num8 = _badges.Count - 1; num8 >= 0; num8--)
				{
					KeyBadge keyBadge = _badges[num8];
					long num9 = now - keyBadge.CreatedMs;
					float num10 = ((num9 < 1200) ? 1f : Math.Clamp((float)(1700 - num9) / 500f, 0f, 1f));
					int num11 = (int)(num10 * 235f);
					if (num11 > 4)
					{
						SizeF sizeF = graphics.MeasureString(keyBadge.Text, _badgeFont);
						int num12 = (int)Math.Ceiling(sizeF.Width) + 24;
						int num13 = (int)Math.Ceiling(sizeF.Height) + 12;
						int num14 = num6 - num12;
						int num15 = num7 - num13;
						Rectangle badgeRect = new Rectangle(num14, num15, num12, num13);
						using GraphicsPath path = CreateRoundedRect(badgeRect, 8);
						using SolidBrush brush2 = new SolidBrush(Color.FromArgb((int)(num10 * 220f), 22, 26, 34));
						using Pen pen2 = new Pen(Color.FromArgb(num11, DarkTheme.AccentBlue), 1.6f);
						using SolidBrush brush3 = new SolidBrush(Color.FromArgb(num11, 245, 248, 255));
						graphics.FillPath(brush2, path);
						graphics.DrawPath(pen2, path);
						graphics.DrawString(keyBadge.Text, _badgeFont, brush3, num14 + 12, num15 + 6);
						Rectangle inflated = Rectangle.Inflate(badgeRect, 4, 4);
						newDirty = newDirty.IsEmpty ? inflated : Rectangle.Union(newDirty, inflated);
						num7 = num15 - 8;
					}
				}
			}
		}
		_lastDirtyRect = newDirty;
		_hasDrawnContent = true;
		PushBitmapToLayeredWindow(_surface);
		int nextInterval = 33;
		if (_ripples.Count == 0 && _badges.Count > 0)
		{
			long minMsToFade = long.MaxValue;
			foreach (KeyBadge badge in _badges)
			{
				long toFade = 1200L - (now - badge.CreatedMs);
				if (toFade < minMsToFade)
				{
					minMsToFade = toFade;
				}
			}
			if (minMsToFade > 33)
			{
				nextInterval = (int)Math.Clamp(minMsToFade, 33L, 1200L);
			}
		}
		_animTimer.Interval = nextInterval;
		if (!_animTimer.Enabled)
		{
			_animTimer.Start();
		}
	}

	private void PushBitmapToLayeredWindow(Bitmap bmp)
	{
		if (_dibHbitmap != IntPtr.Zero && _memDc != IntPtr.Zero && _screenDc != IntPtr.Zero)
		{
			Win32.SIZE psize = new Win32.SIZE(bmp.Width, bmp.Height);
			Win32.POINT pptSrc = new Win32.POINT(0, 0);
			Win32.POINT pptDst = new Win32.POINT(Left, Top);
			Win32.BLENDFUNCTION pblend = new Win32.BLENDFUNCTION
			{
				BlendOp = 0,
				BlendFlags = 0,
				SourceConstantAlpha = byte.MaxValue,
				AlphaFormat = 1
			};
			Win32.UpdateLayeredWindow(Handle, _screenDc, ref pptDst, ref psize, _memDc, ref pptSrc, 0, ref pblend, 2);
			return;
		}
		nint dC = Win32.GetDC(IntPtr.Zero);
		nint num = Win32.CreateCompatibleDC(dC);
		nint num2 = IntPtr.Zero;
		nint num3 = IntPtr.Zero;
		try
		{
			num2 = bmp.GetHbitmap(Color.FromArgb(0));
			num3 = Win32.SelectObject(num, num2);
			Win32.SIZE psize = new Win32.SIZE(bmp.Width, bmp.Height);
			Win32.POINT pptSrc = new Win32.POINT(0, 0);
			Win32.POINT pptDst = new Win32.POINT(Left, Top);
			Win32.BLENDFUNCTION pblend = new Win32.BLENDFUNCTION
			{
				BlendOp = 0,
				BlendFlags = 0,
				SourceConstantAlpha = byte.MaxValue,
				AlphaFormat = 1
			};
			Win32.UpdateLayeredWindow(Handle, dC, ref pptDst, ref psize, num, ref pptSrc, 0, ref pblend, 2);
		}
		finally
		{
			if (num3 != IntPtr.Zero)
			{
				Win32.SelectObject(num, num3);
			}
			if (num2 != IntPtr.Zero)
			{
				Win32.DeleteObject(num2);
			}
			Win32.DeleteDC(num);
			Win32.ReleaseDC(IntPtr.Zero, dC);
		}
	}

	private static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		int num = radius * 2;
		graphicsPath.AddArc(rect.X, rect.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(rect.Right - num, rect.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(rect.Right - num, rect.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(rect.X, rect.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	private static bool IsModifierKey(Keys key)
	{
		if ((uint)(key - 16) <= 2u || (uint)(key - 91) <= 1u || (uint)(key - 160) <= 5u)
		{
			return true;
		}
		return false;
	}

	private static Keys NormalizeModifier(Keys key)
	{
		switch (key)
		{
		case Keys.ControlKey:
		case Keys.LControlKey:
		case Keys.RControlKey:
			return Keys.Control;
		case Keys.ShiftKey:
		case Keys.LShiftKey:
		case Keys.RShiftKey:
			return Keys.Shift;
		case Keys.Menu:
		case Keys.LMenu:
		case Keys.RMenu:
			return Keys.Alt;
		case Keys.LWin:
		case Keys.RWin:
			return Keys.LWin;
		default:
			return key;
		}
	}

	private string FormatKeyChord(Keys key)
	{
		List<string> list = new List<string>(5);
		if (_pressedModifiers.Contains(Keys.Control))
		{
			list.Add("Ctrl");
		}
		if (_pressedModifiers.Contains(Keys.Shift))
		{
			list.Add("Shift");
		}
		if (_pressedModifiers.Contains(Keys.Alt))
		{
			list.Add("Alt");
		}
		if (_pressedModifiers.Contains(Keys.LWin))
		{
			list.Add("Win");
		}
		string text;
		switch (key)
		{
		case Keys.Return:
			text = "Enter";
			break;
		case Keys.Back:
			text = "Backspace";
			break;
		case Keys.Escape:
			text = "Esc";
			break;
		case Keys.Space:
			text = "Space";
			break;
		case Keys.Capital:
			text = "CapsLock";
			break;
		case Keys.OemPeriod:
			text = ".";
			break;
		case Keys.Oemcomma:
			text = ",";
			break;
		case Keys.OemMinus:
			text = "-";
			break;
		case Keys.Oemplus:
			text = "+";
			break;
		case Keys.D0:
		case Keys.D1:
		case Keys.D2:
		case Keys.D3:
		case Keys.D4:
		case Keys.D5:
		case Keys.D6:
		case Keys.D7:
		case Keys.D8:
		case Keys.D9:
			text = ((char)(48 + (key - 48))).ToString();
			break;
		case Keys.NumPad0:
		case Keys.NumPad1:
		case Keys.NumPad2:
		case Keys.NumPad3:
		case Keys.NumPad4:
		case Keys.NumPad5:
		case Keys.NumPad6:
		case Keys.NumPad7:
		case Keys.NumPad8:
		case Keys.NumPad9:
			text = "Num" + (int)(key - 96);
			break;
		default:
			text = key.ToString();
			break;
		}
		string item = text;
		list.Add(item);
		return string.Join(" + ", list);
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		_animTimer.Stop();
		RemoveHooks();
		base.OnFormClosing(e);
	}

	protected override void Dispose(bool disposing)
	{
		if (!_disposed & disposing)
		{
			_disposed = true;
			_animTimer.Stop();
			_animTimer.Dispose();
			RemoveHooks();
			_badgeFont.Dispose();
			ReleaseSurface();
		}
		base.Dispose(disposing);
	}
}
