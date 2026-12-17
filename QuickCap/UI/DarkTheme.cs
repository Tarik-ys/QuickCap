using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using QuickCap.Native;

namespace QuickCap.UI;

internal static class DarkTheme
{
	public static readonly Color BgDark = Color.FromArgb(17, 19, 24);

	public static readonly Color BgSidebar = Color.FromArgb(20, 23, 30);

	public static readonly Color BgSurface = Color.FromArgb(25, 29, 38);

	public static readonly Color BgElevated = Color.FromArgb(34, 39, 51);

	public static readonly Color BgHover = Color.FromArgb(45, 52, 68);

	public static readonly Color BgPressed = Color.FromArgb(30, 35, 46);

	public static readonly Color Border = Color.FromArgb(46, 53, 68);

	public static readonly Color BorderSubtle = Color.FromArgb(36, 42, 54);

	public static readonly Color TextPrimary = Color.FromArgb(243, 246, 252);

	public static readonly Color TextSecondary = Color.FromArgb(152, 162, 182);

	public static readonly Color TextMuted = Color.FromArgb(105, 115, 134);

	public static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);

	public static readonly Color AccentBlueHover = Color.FromArgb(79, 146, 255);

	public static readonly Color AccentRed = Color.FromArgb(239, 68, 68);

	public static readonly Color AccentRedHover = Color.FromArgb(248, 92, 92);

	public static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);

	public static readonly Color AccentGreen = Color.FromArgb(16, 185, 129);

	public static readonly Color AccentPurple = Color.FromArgb(139, 92, 246);

	public static readonly Font FontBody = new Font("Segoe UI", 9.5f, FontStyle.Regular);

	public static readonly Font FontBodyBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);

	public static readonly Font FontSmall = new Font("Segoe UI", 8.5f, FontStyle.Regular);

	public static readonly Font FontTitle = new Font("Segoe UI", 12f, FontStyle.Bold);

	public static readonly Font FontSection = new Font("Segoe UI", 10f, FontStyle.Bold);

	public static readonly Font FontMenuShortcut = new Font("Segoe UI", 8.2f, FontStyle.Regular);

	public static readonly Font FontMonoTimer = new Font("Consolas", 11f, FontStyle.Bold);

	public static readonly Font FontBrandTitle = new Font("Segoe UI", 13.5f, FontStyle.Bold);

	public static readonly Font FontHotkeyBox = new Font("Segoe UI", 8.8f, FontStyle.Bold);

	public static readonly Font FontMetaBold = new Font("Segoe UI", 8.8f, FontStyle.Bold);

	private static readonly Lazy<Icon?> CachedAppIcon = new Lazy<Icon?>(() =>
	{
		try
		{
			string exePath = Application.ExecutablePath;
			if (!string.IsNullOrEmpty(exePath))
			{
				return Icon.ExtractAssociatedIcon(exePath);
			}
		}
		catch
		{
		}
		return null;
	});

	public static Icon? GetAppIcon() => CachedAppIcon.Value;

	public static float DpiScale(Control control)
	{
		int dpi = control.DeviceDpi;
		return dpi > 0 ? dpi / 96f : 1f;
	}

	public static float Scale(Control control, float px) => px * DpiScale(control);

	public static int ScaleInt(Control control, int px) => (int)Math.Round(px * DpiScale(control));

	public static Rectangle GetActiveWorkingArea()
	{
		try
		{
			return Screen.FromPoint(Cursor.Position).WorkingArea;
		}
		catch
		{
			return Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
		}
	}

	public static Rectangle ClampRectToMonitor(Rectangle rect, Point anchorScreenPoint, int margin = 8)
	{
		Rectangle area;
		try
		{
			area = Screen.FromPoint(anchorScreenPoint).WorkingArea;
		}
		catch
		{
			area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
		}
		int maxX = Math.Max(area.Left + margin, area.Right - rect.Width - margin);
		int maxY = Math.Max(area.Top + margin, area.Bottom - rect.Height - margin);
		int x = Math.Clamp(rect.X, area.Left + margin, maxX);
		int y = Math.Clamp(rect.Y, area.Top + margin, maxY);
		return new Rectangle(x, y, rect.Width, rect.Height);
	}

	public static void ApplyToForm(Form form)
	{
		form.BackColor = BgDark;
		form.ForeColor = TextPrimary;
		form.Font = FontBody;
		form.AutoScaleDimensions = new SizeF(96f, 96f);
		form.AutoScaleMode = AutoScaleMode.Dpi;
		Icon? appIcon = GetAppIcon();
		if (appIcon != null)
		{
			form.Icon = appIcon;
		}
		form.HandleCreated += (object? _, EventArgs _) =>
		{
			Win32.EnableDarkTitleBar(form.Handle);
		};
	}

	public static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		float num = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f);
		if (num <= 0.5f)
		{
			graphicsPath.AddRectangle(bounds);
			return graphicsPath;
		}
		float num2 = num * 2f;
		graphicsPath.AddArc(bounds.X, bounds.Y, num2, num2, 180f, 90f);
		graphicsPath.AddArc(bounds.Right - num2, bounds.Y, num2, num2, 270f, 90f);
		graphicsPath.AddArc(bounds.Right - num2, bounds.Bottom - num2, num2, num2, 0f, 90f);
		graphicsPath.AddArc(bounds.X, bounds.Bottom - num2, num2, num2, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	public static Color Blend(Color c1, Color c2, float amount)
	{
		amount = Math.Clamp(amount, 0f, 1f);
		int red = (int)((float)(int)c1.R + (float)(c2.R - c1.R) * amount);
		int green = (int)((float)(int)c1.G + (float)(c2.G - c1.G) * amount);
		int blue = (int)((float)(int)c1.B + (float)(c2.B - c1.B) * amount);
		return Color.FromArgb(red, green, blue);
	}

	public static void StyleModernMenu(ContextMenuStrip menu)
	{
		menu.Renderer = new DarkMenuRenderer();
		menu.ShowImageMargin = false;
		menu.BackColor = BgSurface;
		menu.ForeColor = TextPrimary;
		menu.Font = FontBody;
		menu.Padding = new Padding(6, 6, 6, 6);
		menu.Opening += (object? _, CancelEventArgs _) =>
		{
			if (menu.IsHandleCreated)
			{
				Win32.ApplyRoundedCorners(menu.Handle);
			}
		};
		menu.HandleCreated += (object? _, EventArgs _) =>
		{
			Win32.ApplyRoundedCorners(menu.Handle);
		};
	}
}
