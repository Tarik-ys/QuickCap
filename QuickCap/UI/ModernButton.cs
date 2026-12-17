using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernButton : Control
{
	private bool _hovered;

	private bool _pressed;

	public Color FillColor { get; set; } = DarkTheme.BgElevated;

	public Color HoverColor { get; set; } = DarkTheme.BgHover;

	public Color BorderColor { get; set; } = DarkTheme.Border;

	public float CornerRadius { get; set; } = 8f;

	public VectorIcon Icon { get; set; }

	public int IconSize { get; set; } = 16;

	public bool ShowBorder { get; set; } = true;

	public ModernButton()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Cursor = Cursors.Hand;
		ForeColor = DarkTheme.TextPrimary;
		Font = DarkTheme.FontBody;
		Size = new Size(120, 36);
	}

	public static ModernButton CreateAccent(string text, Color accent, VectorIcon icon = VectorIcon.None, int width = 120, int height = 36)
	{
		return new ModernButton
		{
			Text = text,
			Icon = icon,
			Width = width,
			Height = height,
			FillColor = accent,
			HoverColor = DarkTheme.Blend(accent, Color.White, 0.14f),
			BorderColor = DarkTheme.Blend(accent, Color.White, 0.22f),
			Font = DarkTheme.FontBodyBold
		};
	}

	public static ModernButton CreateSecondary(string text, VectorIcon icon = VectorIcon.None, int width = 120, int height = 36)
	{
		return new ModernButton
		{
			Text = text,
			Icon = icon,
			Width = width,
			Height = height,
			FillColor = DarkTheme.BgElevated,
			HoverColor = DarkTheme.BgHover,
			BorderColor = DarkTheme.Border
		};
	}

	protected override void OnMouseEnter(EventArgs e)
	{
		_hovered = true;
		Invalidate();
		base.OnMouseEnter(e);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		_hovered = false;
		_pressed = false;
		Invalidate();
		base.OnMouseLeave(e);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left)
		{
			_pressed = true;
			Invalidate();
		}
		base.OnMouseDown(e);
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		_pressed = false;
		Invalidate();
		base.OnMouseUp(e);
	}

	protected override void OnGotFocus(EventArgs e)
	{
		Invalidate();
		base.OnGotFocus(e);
	}

	protected override void OnLostFocus(EventArgs e)
	{
		_pressed = false;
		Invalidate();
		base.OnLostFocus(e);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Return))
		{
			e.Handled = true;
			OnClick(EventArgs.Empty);
			return;
		}
		base.OnKeyDown(e);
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
		float cornerRadius = CornerRadius * scale;
		int iconSize = (int)Math.Round(IconSize * scale);
		RectangleF bounds = new RectangleF(0.5f, 0.5f, (float)Width - 1.5f, (float)Height - 1.5f);
		Color color;
		if (Enabled)
		{
			if (_pressed)
			{
				color = DarkTheme.Blend(FillColor, Color.Black, 0.16f);
			}
			else
			{
				color = (_hovered ? HoverColor : FillColor);
			}
		}
		else
		{
			color = Color.FromArgb(28, 32, 40);
		}
		Color color2 = (Enabled ? ForeColor : DarkTheme.TextMuted);
		using GraphicsPath path = DarkTheme.CreateRoundedRect(bounds, cornerRadius);
		using (SolidBrush brush2 = new SolidBrush(color))
		{
			graphics.FillPath(brush2, path);
		}
		if (ShowBorder || (Focused && ShowFocusCues))
		{
			Color borderCol = (Focused && ShowFocusCues) ? DarkTheme.AccentBlueHover : (Enabled ? BorderColor : DarkTheme.BorderSubtle);
			using Pen pen = new Pen(borderCol, (Focused && ShowFocusCues) ? 1.5f : 1f);
			graphics.DrawPath(pen, path);
		}
		bool flag = !string.IsNullOrEmpty(Text);
		bool flag2 = Icon != VectorIcon.None;
		if (flag2 && !flag)
		{
			VectorIconPainter.Draw(r: new RectangleF((float)(Width - iconSize) / 2f, (float)(Height - iconSize) / 2f, iconSize, iconSize), g: graphics, icon: Icon, color: color2);
		}
		else if (flag2 & flag)
		{
			Size size = TextRenderer.MeasureText(Text, Font, Size, TextFormatFlags.NoPadding);
			int num = (int)Math.Round(7f * scale);
			int num2 = iconSize + num + size.Width;
			float num3 = Math.Max(4f * scale, (float)(Width - num2) / 2f);
			VectorIconPainter.Draw(graphics, Icon, new RectangleF(num3, (float)(Height - iconSize) / 2f, iconSize, iconSize), color2);
			int textX = (int)(num3 + (float)iconSize + (float)num);
			int textW = Math.Max(1, Width - textX - 4);
			TextRenderer.DrawText(bounds: new Rectangle(textX, 0, textW, Height), dc: graphics, text: Text, font: Font, foreColor: color2, flags: TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}
		else if (flag)
		{
			TextRenderer.DrawText(graphics, Text, Font, ClientRectangle, color2, TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}
	}
}
