using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernProgressBar : Control
{
	private int _value;

	public int Value
	{
		get
		{
			return _value;
		}
		set
		{
			int num = Math.Clamp(value, 0, 100);
			if (_value != num)
			{
				_value = num;
				Invalidate();
			}
		}
	}

	public Color FillColor { get; set; } = DarkTheme.AccentBlue;

	public ModernProgressBar()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Size = new Size(400, 10);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		using (SolidBrush brush = new SolidBrush(Parent?.BackColor ?? DarkTheme.BgDark))
		{
			graphics.FillRectangle(brush, ClientRectangle);
		}
		float w = Math.Max(2f, (float)Width - 1f);
		float h = Math.Max(2f, (float)Height - 1f);
		float radius = h / 2f;
		using (GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(0.5f, 0.5f, w, h), radius))
		{
			using SolidBrush brush2 = new SolidBrush(DarkTheme.BgElevated);
			graphics.FillPath(brush2, path);
		}
		if (_value <= 0)
		{
			return;
		}
		float val = Math.Max(h, w * ((float)_value / 100f));
		using GraphicsPath path2 = DarkTheme.CreateRoundedRect(new RectangleF(0.5f, 0.5f, Math.Min(w, val), h), radius);
		using SolidBrush brush3 = new SolidBrush(FillColor);
		graphics.FillPath(brush3, path2);
	}
}
