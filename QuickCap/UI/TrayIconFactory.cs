using System.Drawing;
using System.Drawing.Drawing2D;
using QuickCap.Models;
using QuickCap.Native;

namespace QuickCap.UI;

internal static class TrayIconFactory
{
	public static Icon CreateStatusIcon(TrayIconStatus status)
	{
		using Bitmap bitmap = new Bitmap(64, 64);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
			graphics.Clear(Color.Transparent);
			Color color = status switch
			{
				TrayIconStatus.Recording => DarkTheme.AccentRed, 
				TrayIconStatus.Paused => DarkTheme.AccentAmber, 
				TrayIconStatus.InstantReplayActive => DarkTheme.AccentPurple, 
				_ => DarkTheme.AccentBlue, 
			};
			using SolidBrush brush = new SolidBrush(Color.FromArgb(20, 24, 32));
			graphics.FillEllipse(brush, 3, 3, 58, 58);
			using Pen pen = new Pen(color, 6.5f);
			graphics.DrawEllipse(pen, 6, 6, 52, 52);
			using SolidBrush brush2 = new SolidBrush(color);
			switch (status)
			{
			case TrayIconStatus.Recording:
				graphics.FillEllipse(brush2, 19, 19, 26, 26);
				break;
			case TrayIconStatus.Paused:
			{
				using (GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(20f, 18f, 9f, 28f), 3.5f))
				{
					using GraphicsPath path2 = DarkTheme.CreateRoundedRect(new RectangleF(35f, 18f, 9f, 28f), 3.5f);
					graphics.FillPath(brush2, path);
					graphics.FillPath(brush2, path2);
				}
				break;
			}
			case TrayIconStatus.InstantReplayActive:
			{
				using (Pen pen2 = new Pen(Color.White, 5.2f)
				{
					StartCap = LineCap.Round,
					EndCap = LineCap.Round
				})
				{
					graphics.DrawArc(pen2, 18, 18, 28, 28, 35, 275);
				}
				PointF[] points = new PointF[3]
				{
					new PointF(43f, 15f),
					new PointF(51f, 25f),
					new PointF(37f, 25f)
				};
				graphics.FillPolygon(Brushes.White, points);
				break;
			}
			default:
				graphics.FillEllipse(Brushes.White, 22, 22, 20, 20);
				break;
			}
		}
		nint hicon = bitmap.GetHicon();
		try
		{
			using Icon icon = Icon.FromHandle(hicon);
			return (Icon)icon.Clone();
		}
		finally
		{
			Win32.DestroyIcon(hicon);
		}
	}
}
