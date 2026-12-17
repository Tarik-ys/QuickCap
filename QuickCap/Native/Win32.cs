using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QuickCap.Services;

namespace QuickCap.Native;

internal static class Win32
{
	public delegate nint LowLevelHookProc(int nCode, nint wParam, nint lParam);

	public struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;

		public Rectangle ToRectangle()
		{
			return Rectangle.FromLTRB(Left, Top, Right, Bottom);
		}
	}

	public struct POINT(int x, int y)
	{
		public int X = x;

		public int Y = y;
	}

	public struct SIZE(int cx, int cy)
	{
		public int cx = cx;

		public int cy = cy;
	}

	public struct BLENDFUNCTION
	{
		public byte BlendOp;

		public byte BlendFlags;

		public byte SourceConstantAlpha;

		public byte AlphaFormat;
	}

	public struct KBDLLHOOKSTRUCT
	{
		public uint vkCode;

		public uint scanCode;

		public uint flags;

		public uint time;

		public nint dwExtraInfo;
	}

	public struct MSLLHOOKSTRUCT
	{
		public POINT pt;

		public uint mouseData;

		public uint flags;

		public uint time;

		public nint dwExtraInfo;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct DEVMODE
	{
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string dmDeviceName;

		public ushort dmSpecVersion;

		public ushort dmDriverVersion;

		public ushort dmSize;

		public ushort dmDriverExtra;

		public uint dmFields;

		public int dmPositionX;

		public int dmPositionY;

		public uint dmDisplayOrientation;

		public uint dmDisplayFixedOutput;

		public short dmColor;

		public short dmDuplex;

		public short dmYResolution;

		public short dmTTOption;

		public short dmCollate;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string dmFormName;

		public ushort dmLogPixels;

		public uint dmBitsPerPel;

		public uint dmPelsWidth;

		public uint dmPelsHeight;

		public uint dmDisplayFlags;

		public uint dmDisplayFrequency;

		public uint dmICMMethod;

		public uint dmICMIntent;

		public uint dmMediaType;

		public uint dmDitherType;

		public uint dmReserved1;

		public uint dmReserved2;

		public uint dmPanningWidth;

		public uint dmPanningHeight;
	}

	public const uint WDA_NONE = 0u;

	public const uint WDA_EXCLUDEFROMCAPTURE = 17u;

	public const uint MOD_ALT = 1u;

	public const uint MOD_CONTROL = 2u;

	public const uint MOD_SHIFT = 4u;

	public const uint MOD_WIN = 8u;

	public const uint MOD_NOREPEAT = 16384u;

	public const int WM_HOTKEY = 786;

	public const int WM_KEYDOWN = 256;

	public const int WM_KEYUP = 257;

	public const int WM_SYSKEYDOWN = 260;

	public const int WM_SYSKEYUP = 261;

	public const int WM_LBUTTONDOWN = 513;

	public const int WM_RBUTTONDOWN = 516;

	public const int WM_MBUTTONDOWN = 519;

	public const int WM_NCLBUTTONDOWN = 161;

	public const int HTCAPTION = 2;

	public const int WS_EX_LAYERED = 524288;

	public const int WS_EX_TRANSPARENT = 32;

	public const int WS_EX_NOACTIVATE = 134217728;

	public const int WS_EX_TOOLWINDOW = 128;

	public const int WS_EX_TOPMOST = 8;

	public const int WH_KEYBOARD_LL = 13;

	public const int WH_MOUSE_LL = 14;

	public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

	public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

	public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

	public const int DWMWA_BORDER_COLOR = 34;

	public const int DWMWA_CAPTION_COLOR = 35;

	public const int DWMWCP_DEFAULT = 0;

	public const int DWMWCP_DONOTROUND = 1;

	public const int DWMWCP_ROUND = 2;

	public const int DWMWCP_ROUNDSMALL = 3;

	public const uint GA_ROOT = 2u;

	public const byte AC_SRC_OVER = 0;

	public const byte AC_SRC_ALPHA = 1;

	public const int ULW_ALPHA = 2;

	public const int SW_HIDE = 0;

	public const int SW_SHOWNOACTIVATE = 4;

	public const int SW_RESTORE = 9;

	public const int ENUM_CURRENT_SETTINGS = -1;

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct DISPLAY_DEVICE
	{
		public int cb;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string DeviceName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string DeviceString;

		public uint StateFlags;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string DeviceID;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string DeviceKey;
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool EnumDisplayDevices(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

	public static string GetDisplayAdapterSignature()
	{
		try
		{
			System.Collections.Generic.HashSet<string> adapters = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
			DISPLAY_DEVICE dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
			for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0u); i++)
			{
				if (!string.IsNullOrWhiteSpace(dd.DeviceString))
				{
					adapters.Add(dd.DeviceString.Trim());
				}
				dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
			}
			return string.Join("|", adapters.OrderBy(a => a, StringComparer.OrdinalIgnoreCase));
		}
		catch
		{
			return string.Empty;
		}
	}

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetWindowDisplayAffinity(nint hWnd, uint dwAffinity);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool UnregisterHotKey(nint hWnd, int id);

	[DllImport("user32.dll")]
	public static extern nint WindowFromPoint(POINT point);

	[DllImport("user32.dll")]
	public static extern nint GetAncestor(nint hWnd, uint gaFlags);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetWindowRect(nint hWnd, out RECT lpRect);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int GetWindowText(nint hWnd, char[] lpString, int nMaxCount);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int GetWindowTextLength(nint hWnd);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool IsWindowVisible(nint hWnd);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool IsIconic(nint hWnd);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool ShowWindow(nint hWnd, int nCmdShow);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetForegroundWindow(nint hWnd);

	[DllImport("user32.dll")]
	public static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	public static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool EnumDisplaySettings(string? lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

	public static int GetPrimaryMonitorRefreshRate() => GetMonitorRefreshRate(Screen.PrimaryScreen);

	public static int GetMonitorRefreshRate(Point point) => GetMonitorRefreshRate(Screen.FromPoint(point));

	public static int GetMonitorRefreshRate(Screen? screen)
	{
		try
		{
			DEVMODE lpDevMode = new DEVMODE
			{
				dmSize = (ushort)Marshal.SizeOf<DEVMODE>()
			};
			if (EnumDisplaySettings(screen?.DeviceName, ENUM_CURRENT_SETTINGS, ref lpDevMode) && lpDevMode.dmDisplayFrequency >= 30)
			{
				return (int)lpDevMode.dmDisplayFrequency;
			}
		}
		catch
		{
		}
		return 60;
	}

	public static string? GetActiveApplicationName() => GetProcessNameForWindow(GetForegroundWindow());

	public static string? GetProcessNameForWindow(nint hWnd)
	{
		try
		{
			if (hWnd == IntPtr.Zero)
			{
				return null;
			}
			GetWindowThreadProcessId(hWnd, out var lpdwProcessId);
			if (lpdwProcessId == 0 || lpdwProcessId == (uint)Environment.ProcessId)
			{
				return null;
			}
			using Process process = Process.GetProcessById((int)lpdwProcessId);
			string processName = process.ProcessName;
			if (string.IsNullOrWhiteSpace(processName))
			{
				return null;
			}
			if (processName.Equals("explorer", StringComparison.OrdinalIgnoreCase) || processName.Equals("SearchHost", StringComparison.OrdinalIgnoreCase) || processName.Equals("ShellExperienceHost", StringComparison.OrdinalIgnoreCase) || processName.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			char[] invalid = Path.GetInvalidFileNameChars();
			string text = new string(processName.Where((char c) => !Enumerable.Contains(invalid, c)).ToArray()).Trim();
			return string.IsNullOrWhiteSpace(text) ? null : text;
		}
		catch
		{
			return null;
		}
	}

	[DllImport("dwmapi.dll")]
	public static extern int DwmGetWindowAttribute(nint hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

	[DllImport("dwmapi.dll")]
	public static extern int DwmSetWindowAttribute(nint hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern nint SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, nint hMod, uint dwThreadId);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool UnhookWindowsHookEx(nint hhk);

	[DllImport("user32.dll")]
	public static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern nint GetModuleHandle(string? lpModuleName);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	public static extern nint SendMessage(nint hWnd, int msg, nint wParam, nint lParam);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DestroyIcon(nint hIcon);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern nint GetDC(nint hWnd);

	[DllImport("user32.dll")]
	public static extern int ReleaseDC(nint hWnd, nint hDC);

	[DllImport("gdi32.dll", SetLastError = true)]
	public static extern nint CreateCompatibleDC(nint hDC);

	[DllImport("gdi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DeleteDC(nint hDC);

	[DllImport("gdi32.dll")]
	public static extern nint SelectObject(nint hDC, nint hObject);

	[DllImport("gdi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DeleteObject(nint hObject);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool UpdateLayeredWindow(nint hwnd, nint hdcDst, ref POINT pptDst, ref SIZE psize, nint hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetProcessWorkingSetSize(nint proc, nint min, nint max);

	[DllImport("kernel32.dll")]
	public static extern nint GetCurrentProcess();

	[DllImport("winmm.dll")]
	public static extern uint timeBeginPeriod(uint uPeriod);

	[DllImport("winmm.dll")]
	public static extern uint timeEndPeriod(uint uPeriod);

	public static void EnableDarkTitleBar(nint handle)
	{
		if (handle != IntPtr.Zero)
		{
			int pvAttribute = 1;
			DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref pvAttribute, 4);
			int pvAttribute2 = 1577745;
			DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref pvAttribute2, 4);
			int pvAttribute3 = 4010795;
			DwmSetWindowAttribute(handle, DWMWA_BORDER_COLOR, ref pvAttribute3, 4);
			ApplyRoundedCorners(handle);
		}
	}

	public static void ApplyRoundedCorners(nint handle, int preference = 2)
	{
		if (handle != IntPtr.Zero)
		{
			DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, 4);
		}
	}

	public static void ExcludeFromCapture(nint handle)
	{
		if (handle == IntPtr.Zero)
		{
			return;
		}
		if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
		{
			return;
		}
		if (!SetWindowDisplayAffinity(handle, WDA_EXCLUDEFROMCAPTURE))
		{
			int err = Marshal.GetLastWin32Error();
			AppLogger.Warn($"SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE) failed: Win32Error={err}");
		}
	}

	public static Rectangle GetExtendedWindowBounds(nint hWnd)
	{
		Rectangle raw = Rectangle.Empty;
		if (DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out var pvAttribute, Marshal.SizeOf<RECT>()) == 0)
		{
			Rectangle candidate = pvAttribute.ToRectangle();
			if (candidate.Width > 0 && candidate.Height > 0)
			{
				raw = candidate;
			}
		}
		if (raw.IsEmpty && GetWindowRect(hWnd, out var lpRect))
		{
			raw = lpRect.ToRectangle();
		}
		if (raw.IsEmpty)
		{
			return Rectangle.Empty;
		}
		Rectangle virtualBounds = SystemInformation.VirtualScreen;
		if (virtualBounds.Width > 0 && virtualBounds.Height > 0)
		{
			Rectangle clamped = Rectangle.Intersect(raw, virtualBounds);
			return clamped.IsEmpty ? Rectangle.Empty : clamped;
		}
		return raw;
	}

	public static string GetWindowTitle(nint hWnd)
	{
		int windowTextLength = GetWindowTextLength(hWnd);
		if (windowTextLength <= 0)
		{
			return string.Empty;
		}
		char[] array = new char[windowTextLength + 1];
		int windowText = GetWindowText(hWnd, array, array.Length);
		if (windowText <= 0)
		{
			return string.Empty;
		}
		return new string(array, 0, windowText);
	}

	public static Rectangle NormalizeEvenRectangle(Rectangle rect)
	{
		return NormalizeEvenRectangle(rect, SystemInformation.VirtualScreen);
	}

	public static Rectangle NormalizeEvenRectangle(Rectangle rect, Rectangle bounds)
	{
		if (bounds.Width >= 2 && bounds.Height >= 2)
		{
			Rectangle clamped = Rectangle.Intersect(rect, bounds);
			if (clamped.IsEmpty)
			{
				int cx = Math.Clamp(rect.X, bounds.Left, bounds.Right - 2);
				int cy = Math.Clamp(rect.Y, bounds.Top, bounds.Bottom - 2);
				return new Rectangle(cx, cy, 2, 2);
			}
			int x = clamped.X;
			int y = clamped.Y;
			int width = clamped.Width & -2;
			int height = clamped.Height & -2;
			if (width < 2)
			{
				width = 2;
				if (x + width > bounds.Right)
				{
					x = Math.Max(bounds.Left, bounds.Right - width);
				}
			}
			if (height < 2)
			{
				height = 2;
				if (y + height > bounds.Bottom)
				{
					y = Math.Max(bounds.Top, bounds.Bottom - height);
				}
			}
			return new Rectangle(x, y, width, height);
		}
		int fallbackWidth = Math.Max(2, rect.Width & -2);
		int fallbackHeight = Math.Max(2, rect.Height & -2);
		return new Rectangle(rect.X, rect.Y, fallbackWidth, fallbackHeight);
	}

	public static void TrimWorkingSet()
	{
		try
		{
			GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: false, compacting: true);
			SetProcessWorkingSetSize(GetCurrentProcess(), (nint)(-1), (nint)(-1));
		}
		catch
		{
		}
	}
}
