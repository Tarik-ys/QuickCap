using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernCard : Panel
{
	public string Title { get; set; } = string.Empty;

	public VectorIcon TitleIcon { get; set; }

	public Color TitleAccent { get; set; } = DarkTheme.AccentBlue;

	public float CornerRadius { get; set; } = 12f;

	public ModernCard()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = DarkTheme.BgSurface;
		ForeColor = DarkTheme.TextPrimary;
		Padding = new Padding(16);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		using (SolidBrush brush = new SolidBrush(Parent?.BackColor ?? DarkTheme.BgDark))
		{
			graphics.FillRectangle(brush, ClientRectangle);
		}
		float scale = DarkTheme.DpiScale(this);
		using GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)Width - 1.5f, (float)Height - 1.5f), CornerRadius * scale);
		using (SolidBrush brush2 = new SolidBrush(DarkTheme.BgSurface))
		{
			graphics.FillPath(brush2, path);
		}
		using (Pen pen = new Pen(DarkTheme.BorderSubtle, 1f))
		{
			graphics.DrawPath(pen, path);
		}
		if (!string.IsNullOrEmpty(Title))
		{
			int num = DarkTheme.ScaleInt(this, 16);
			if (TitleIcon != VectorIcon.None)
			{
				float iconSz = 16f * scale;
				VectorIconPainter.Draw(graphics, TitleIcon, new RectangleF(16f * scale, 13f * scale, iconSz, iconSz), TitleAccent);
				num = DarkTheme.ScaleInt(this, 38);
			}
			TextRenderer.DrawText(graphics, Title, DarkTheme.FontSection, new Rectangle(num, DarkTheme.ScaleInt(this, 10), Math.Max(1, Width - num - DarkTheme.ScaleInt(this, 12)), DarkTheme.ScaleInt(this, 24)), DarkTheme.TextPrimary, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}
	}
}
