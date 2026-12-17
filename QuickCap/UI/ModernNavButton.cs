using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernNavButton : Control
{
	private bool _hovered;

	private bool _active;

	public VectorIcon Icon { get; set; }

	public bool Active
	{
		get
		{
			return _active;
		}
		set
		{
			_active = value;
			Invalidate();
		}
	}

	public ModernNavButton()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Cursor = Cursors.Hand;
		Size = new Size(164, 38);
		Font = DarkTheme.FontBody;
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
		Invalidate();
		base.OnMouseLeave(e);
	}

	protected override void OnGotFocus(EventArgs e)
	{
		Invalidate();
		base.OnGotFocus(e);
	}

	protected override void OnLostFocus(EventArgs e)
	{
		Invalidate();
		base.OnLostFocus(e);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Return)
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
		using (SolidBrush brush = new SolidBrush(Parent?.BackColor ?? DarkTheme.BgSidebar))
		{
			graphics.FillRectangle(brush, ClientRectangle);
		}
		float scale = DarkTheme.DpiScale(this);
		RectangleF bounds = new RectangleF(4f * scale, 2f * scale, Width - 8f * scale, Height - 4f * scale);
		if (_active || _hovered)
		{
			using GraphicsPath path = DarkTheme.CreateRoundedRect(bounds, 8f * scale);
			using SolidBrush brush2 = new SolidBrush(_active ? DarkTheme.BgElevated : Color.FromArgb(29, 34, 44));
			graphics.FillPath(brush2, path);
		}
		if (Focused && ShowFocusCues)
		{
			using GraphicsPath focusPath = DarkTheme.CreateRoundedRect(bounds, 8f * scale);
			using Pen focusPen = new Pen(DarkTheme.AccentBlue, 1f);
			graphics.DrawPath(focusPen, focusPath);
		}
		if (_active)
		{
			using GraphicsPath path2 = DarkTheme.CreateRoundedRect(new RectangleF(5f * scale, 9f * scale, 3.5f * scale, Height - 18f * scale), 2f * scale);
			using SolidBrush brush3 = new SolidBrush(DarkTheme.AccentBlue);
			graphics.FillPath(brush3, path2);
		}
		Color foreColor = (_active ? DarkTheme.TextPrimary : DarkTheme.TextSecondary);
		Color color = (_active ? DarkTheme.AccentBlue : DarkTheme.TextSecondary);
		float iconSz = 16f * scale;
		VectorIconPainter.Draw(graphics, Icon, new RectangleF(18f * scale, (Height - iconSz) / 2f, iconSz, iconSz), color);
		int textX = DarkTheme.ScaleInt(this, 42);
		TextRenderer.DrawText(graphics, Text, _active ? DarkTheme.FontBodyBold : DarkTheme.FontBody, new Rectangle(textX, 0, Math.Max(1, Width - textX - DarkTheme.ScaleInt(this, 6)), Height), foreColor, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
	}
}
