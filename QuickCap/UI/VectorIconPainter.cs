using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace QuickCap.UI;

internal static class VectorIconPainter
{
	public static void Draw(Graphics g, VectorIcon icon, RectangleF r, Color color)
	{
		if (icon == VectorIcon.None || r.Width <= 0.5f || r.Height <= 0.5f)
		{
			return;
		}
		SmoothingMode smoothingMode = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.PixelOffsetMode = PixelOffsetMode.HighQuality;
		float num = r.X + r.Width / 2f;
		float num2 = r.Y + r.Height / 2f;
		float num3 = Math.Min(r.Width, r.Height);
		using Pen pen = new Pen(color, Math.Max(1.6f, num3 * 0.115f))
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round,
			LineJoin = LineJoin.Round
		};
		using SolidBrush brush = new SolidBrush(color);
		switch (icon)
		{
		case VectorIcon.Play:
		{
			float num4 = num3 * 0.34f;
			PointF[] points3 = new PointF[3]
			{
				new PointF(num - num4 * 0.72f, num2 - num4),
				new PointF(num + num4 * 1.02f, num2),
				new PointF(num - num4 * 0.72f, num2 + num4)
			};
			g.FillPolygon(brush, points3);
			break;
		}
		case VectorIcon.Pause:
		{
			float num10 = num3 * 0.19f;
			float num11 = num3 * 0.64f;
			float num12 = num3 * 0.14f;
			using (GraphicsPath path11 = DarkTheme.CreateRoundedRect(new RectangleF(num - num12 / 2f - num10, num2 - num11 / 2f, num10, num11), 2f))
			{
				using GraphicsPath path12 = DarkTheme.CreateRoundedRect(new RectangleF(num + num12 / 2f, num2 - num11 / 2f, num10, num11), 2f);
				g.FillPath(brush, path11);
				g.FillPath(brush, path12);
			}
			break;
		}
		case VectorIcon.Stop:
		{
			float num9 = num3 * 0.56f;
			using (GraphicsPath path10 = DarkTheme.CreateRoundedRect(new RectangleF(num - num9 / 2f, num2 - num9 / 2f, num9, num9), 3f))
			{
				g.FillPath(brush, path10);
			}
			break;
		}
		case VectorIcon.Mic:
		case VectorIcon.MicMuted:
		{
			float num8 = num3 * 0.3f;
			float height = num3 * 0.48f;
			using (GraphicsPath path9 = DarkTheme.CreateRoundedRect(new RectangleF(num - num8 / 2f, num2 - num3 * 0.38f, num8, height), num8 / 2f))
			{
				g.FillPath(brush, path9);
				g.DrawArc(pen, num - num3 * 0.28f, num2 - num3 * 0.2f, num3 * 0.56f, num3 * 0.44f, 10f, 160f);
				g.DrawLine(pen, num, num2 + num3 * 0.24f, num, num2 + num3 * 0.4f);
				g.DrawLine(pen, num - num3 * 0.18f, num2 + num3 * 0.4f, num + num3 * 0.18f, num2 + num3 * 0.4f);
				if (icon == VectorIcon.MicMuted)
				{
					using Pen pen3 = new Pen(DarkTheme.AccentRed, pen.Width + 0.5f)
					{
						StartCap = LineCap.Round,
						EndCap = LineCap.Round
					};
					g.DrawLine(pen3, num - num3 * 0.38f, num2 - num3 * 0.36f, num + num3 * 0.38f, num2 + num3 * 0.38f);
				}
			}
			break;
		}
		case VectorIcon.Pen:
			g.DrawLine(pen, num - num3 * 0.3f, num2 + num3 * 0.32f, num + num3 * 0.28f, num2 - num3 * 0.26f);
			g.DrawLine(pen, num + num3 * 0.14f, num2 - num3 * 0.36f, num + num3 * 0.36f, num2 - num3 * 0.14f);
			g.DrawLine(pen, num - num3 * 0.36f, num2 + num3 * 0.38f, num - num3 * 0.18f, num2 + num3 * 0.34f);
			break;
		case VectorIcon.Highlighter:
		{
			using (Pen pen2 = new Pen(color, Math.Max(3.2f, num3 * 0.22f))
			{
				StartCap = LineCap.Flat,
				EndCap = LineCap.Flat
			})
			{
				g.DrawLine(pen2, num - num3 * 0.22f, num2 + num3 * 0.2f, num + num3 * 0.26f, num2 - num3 * 0.26f);
				g.DrawLine(pen, num - num3 * 0.36f, num2 + num3 * 0.36f, num + num3 * 0.36f, num2 + num3 * 0.36f);
			}
			break;
		}
		case VectorIcon.Arrow:
			g.DrawLine(pen, num - num3 * 0.32f, num2 + num3 * 0.32f, num + num3 * 0.3f, num2 - num3 * 0.3f);
			g.DrawLine(pen, num + num3 * 0.3f, num2 - num3 * 0.3f, num + num3 * 0.04f, num2 - num3 * 0.3f);
			g.DrawLine(pen, num + num3 * 0.3f, num2 - num3 * 0.3f, num + num3 * 0.3f, num2 - num3 * 0.04f);
			break;
		case VectorIcon.Rectangle:
		{
			using (GraphicsPath path8 = DarkTheme.CreateRoundedRect(new RectangleF(num - num3 * 0.34f, num2 - num3 * 0.26f, num3 * 0.68f, num3 * 0.52f), 2.5f))
			{
				g.DrawPath(pen, path8);
			}
			break;
		}
		case VectorIcon.Keyboard:
		{
			using (GraphicsPath path7 = DarkTheme.CreateRoundedRect(new RectangleF(num - num3 * 0.4f, num2 - num3 * 0.26f, num3 * 0.8f, num3 * 0.52f), 3f))
			{
				g.DrawPath(pen, path7);
				float num6 = num2 - num3 * 0.08f;
				float num7 = num2 + num3 * 0.1f;
				for (int j = -1; j <= 1; j++)
				{
					g.FillEllipse(brush, num + (float)j * num3 * 0.2f - 1.4f, num6 - 1.4f, 2.8f, 2.8f);
				}
				g.DrawLine(pen, num - num3 * 0.2f, num7, num + num3 * 0.2f, num7);
			}
			break;
		}
		case VectorIcon.Undo:
			g.DrawArc(pen, num - num3 * 0.3f, num2 - num3 * 0.18f, num3 * 0.6f, num3 * 0.5f, 200f, 195f);
			g.DrawLine(pen, num - num3 * 0.32f, num2 - num3 * 0.06f, num - num3 * 0.34f, num2 - num3 * 0.28f);
			g.DrawLine(pen, num - num3 * 0.32f, num2 - num3 * 0.06f, num - num3 * 0.1f, num2 - num3 * 0.08f);
			break;
		case VectorIcon.Trash:
			g.DrawLine(pen, num - num3 * 0.34f, num2 - num3 * 0.24f, num + num3 * 0.34f, num2 - num3 * 0.24f);
			g.DrawLine(pen, num - num3 * 0.12f, num2 - num3 * 0.36f, num + num3 * 0.12f, num2 - num3 * 0.36f);
			g.DrawRectangle(pen, num - num3 * 0.24f, num2 - num3 * 0.24f, num3 * 0.48f, num3 * 0.58f);
			g.DrawLine(pen, num - num3 * 0.08f, num2 - num3 * 0.1f, num - num3 * 0.08f, num2 + num3 * 0.2f);
			g.DrawLine(pen, num + num3 * 0.08f, num2 - num3 * 0.1f, num + num3 * 0.08f, num2 + num3 * 0.2f);
			break;
		case VectorIcon.Close:
		{
			float num5 = num3 * 0.28f;
			g.DrawLine(pen, num - num5, num2 - num5, num + num5, num2 + num5);
			g.DrawLine(pen, num + num5, num2 - num5, num - num5, num2 + num5);
			break;
		}
		case VectorIcon.Sliders:
		{
			float[] array = new float[3]
			{
				num2 - num3 * 0.24f,
				num2,
				num2 + num3 * 0.24f
			};
			float[] array2 = new float[3]
			{
				num - num3 * 0.12f,
				num + num3 * 0.14f,
				num - num3 * 0.04f
			};
			for (int i = 0; i < 3; i++)
			{
				g.DrawLine(pen, num - num3 * 0.36f, array[i], num + num3 * 0.36f, array[i]);
				g.FillEllipse(brush, array2[i] - 3f, array[i] - 3f, 6f, 6f);
			}
			break;
		}
		case VectorIcon.Video:
		{
			using (GraphicsPath path6 = DarkTheme.CreateRoundedRect(new RectangleF(num - num3 * 0.38f, num2 - num3 * 0.24f, num3 * 0.52f, num3 * 0.48f), 3f))
			{
				g.DrawPath(pen, path6);
				PointF[] points2 = new PointF[4]
				{
					new PointF(num + num3 * 0.16f, num2 - num3 * 0.08f),
					new PointF(num + num3 * 0.38f, num2 - num3 * 0.22f),
					new PointF(num + num3 * 0.38f, num2 + num3 * 0.22f),
					new PointF(num + num3 * 0.16f, num2 + num3 * 0.08f)
				};
				g.DrawPolygon(pen, points2);
			}
			break;
		}
		case VectorIcon.Audio:
		{
			PointF[] points = new PointF[6]
			{
				new PointF(num - num3 * 0.34f, num2 - num3 * 0.12f),
				new PointF(num - num3 * 0.16f, num2 - num3 * 0.12f),
				new PointF(num + num3 * 0.04f, num2 - num3 * 0.3f),
				new PointF(num + num3 * 0.04f, num2 + num3 * 0.3f),
				new PointF(num - num3 * 0.16f, num2 + num3 * 0.12f),
				new PointF(num - num3 * 0.34f, num2 + num3 * 0.12f)
			};
			g.DrawPolygon(pen, points);
			g.DrawArc(pen, num + num3 * 0.04f, num2 - num3 * 0.18f, num3 * 0.22f, num3 * 0.36f, -55f, 110f);
			g.DrawArc(pen, num + num3 * 0.08f, num2 - num3 * 0.28f, num3 * 0.32f, num3 * 0.56f, -55f, 110f);
			break;
		}
		case VectorIcon.Replay:
		case VectorIcon.Refresh:
			g.DrawArc(pen, num - num3 * 0.32f, num2 - num3 * 0.32f, num3 * 0.64f, num3 * 0.64f, 35f, 285f);
			g.DrawLine(pen, num + num3 * 0.24f, num2 - num3 * 0.3f, num + num3 * 0.3f, num2 - num3 * 0.08f);
			g.DrawLine(pen, num + num3 * 0.06f, num2 - num3 * 0.14f, num + num3 * 0.3f, num2 - num3 * 0.08f);
			break;
		case VectorIcon.Shortcut:
		{
			using (GraphicsPath path5 = DarkTheme.CreateRoundedRect(new RectangleF(num - num3 * 0.34f, num2 - num3 * 0.3f, num3 * 0.68f, num3 * 0.6f), 4f))
			{
				g.DrawPath(pen, path5);
				g.DrawLine(pen, num - num3 * 0.14f, num2, num + num3 * 0.14f, num2);
				g.DrawLine(pen, num, num2 - num3 * 0.14f, num, num2 + num3 * 0.14f);
			}
			break;
		}
		case VectorIcon.Folder:
		{
			g.DrawLine(pen, num - num3 * 0.36f, num2 - num3 * 0.28f, num - num3 * 0.06f, num2 - num3 * 0.28f);
			g.DrawLine(pen, num - num3 * 0.06f, num2 - num3 * 0.28f, num + num3 * 0.04f, num2 - num3 * 0.18f);
			using (GraphicsPath path4 = DarkTheme.CreateRoundedRect(new RectangleF(num - num3 * 0.36f, num2 - num3 * 0.18f, num3 * 0.72f, num3 * 0.48f), 3f))
			{
				g.DrawPath(pen, path4);
			}
			break;
		}
		case VectorIcon.Copy:
		case VectorIcon.FileCopy:
		{
			using (GraphicsPath path2 = DarkTheme.CreateRoundedRect(new RectangleF(num - num3 * 0.32f, num2 - num3 * 0.32f, num3 * 0.46f, num3 * 0.52f), 2.5f))
			{
				using GraphicsPath path3 = DarkTheme.CreateRoundedRect(new RectangleF(num - num3 * 0.12f, num2 - num3 * 0.16f, num3 * 0.46f, num3 * 0.52f), 2.5f);
				g.DrawPath(pen, path2);
				using SolidBrush brush2 = new SolidBrush(DarkTheme.BgElevated);
				g.FillPath(brush2, path3);
				g.DrawPath(pen, path3);
			}
			break;
		}
		case VectorIcon.Scissors:
			g.DrawEllipse(pen, num - num3 * 0.34f, num2 - num3 * 0.32f, num3 * 0.24f, num3 * 0.24f);
			g.DrawEllipse(pen, num - num3 * 0.34f, num2 + num3 * 0.08f, num3 * 0.24f, num3 * 0.24f);
			g.DrawLine(pen, num - num3 * 0.12f, num2 - num3 * 0.16f, num + num3 * 0.34f, num2 + num3 * 0.24f);
			g.DrawLine(pen, num - num3 * 0.12f, num2 + num3 * 0.16f, num + num3 * 0.34f, num2 - num3 * 0.24f);
			break;
		case VectorIcon.Compress:
			g.DrawLine(pen, num - num3 * 0.36f, num2, num - num3 * 0.1f, num2);
			g.DrawLine(pen, num - num3 * 0.18f, num2 - num3 * 0.12f, num - num3 * 0.1f, num2);
			g.DrawLine(pen, num - num3 * 0.18f, num2 + num3 * 0.12f, num - num3 * 0.1f, num2);
			g.DrawLine(pen, num + num3 * 0.36f, num2, num + num3 * 0.1f, num2);
			g.DrawLine(pen, num + num3 * 0.18f, num2 - num3 * 0.12f, num + num3 * 0.1f, num2);
			g.DrawLine(pen, num + num3 * 0.18f, num2 + num3 * 0.12f, num + num3 * 0.1f, num2);
			g.DrawLine(pen, num, num2 - num3 * 0.32f, num, num2 + num3 * 0.32f);
			break;
		case VectorIcon.Gif:
		{
			using (GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(num - num3 * 0.4f, num2 - num3 * 0.28f, num3 * 0.8f, num3 * 0.56f), 3f))
			{
				g.DrawPath(pen, path);
				using Font font = new Font("Segoe UI", Math.Max(6.2f, num3 * 0.36f), FontStyle.Bold);
				using StringFormat format = new StringFormat
				{
					Alignment = StringAlignment.Center,
					LineAlignment = StringAlignment.Center
				};
				g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
				g.DrawString("GIF", font, brush, new RectangleF(num - num3 * 0.4f, num2 - num3 * 0.26f, num3 * 0.8f, num3 * 0.56f), format);
			}
			break;
		}
		}
		g.SmoothingMode = smoothingMode;
	}
}
