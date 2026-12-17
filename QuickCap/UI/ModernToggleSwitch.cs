using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernToggleSwitch : Control
{
	private bool _checked;

	private bool _hovered;

	public bool Checked
	{
		get
		{
			return _checked;
		}
		set
		{
			if (_checked != value)
			{
				_checked = value;
				Invalidate();
				CheckedChanged?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	public event EventHandler? CheckedChanged;

	public ModernToggleSwitch()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Cursor = Cursors.Hand;
		ForeColor = DarkTheme.TextPrimary;
		Font = DarkTheme.FontBody;
		Size = new Size(440, 28);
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
		if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Return))
		{
			e.Handled = true;
			Checked = !Checked;
			return;
		}
		base.OnKeyDown(e);
	}

	protected override void OnClick(EventArgs e)
	{
		Focus();
		Checked = !Checked;
		base.OnClick(e);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		using (SolidBrush brush = new SolidBrush(Parent?.BackColor ?? DarkTheme.BgSurface))
		{
			graphics.FillRectangle(brush, ClientRectangle);
		}
		float scale = DarkTheme.DpiScale(this);
		float width = 40f * scale;
		float num = 22f * scale;
		float num2 = ((float)Height - num) / 2f;
		RectangleF bounds = new RectangleF(1f * scale, num2, width, num);
		Color color;
		if (!Enabled)
		{
			color = Color.FromArgb(28, 32, 40);
		}
		else if (_checked)
		{
			color = (_hovered ? DarkTheme.AccentBlueHover : DarkTheme.AccentBlue);
		}
		else
		{
			color = (_hovered ? DarkTheme.BgHover : DarkTheme.BgElevated);
		}
		using (GraphicsPath path = DarkTheme.CreateRoundedRect(bounds, num / 2f))
		{
			using SolidBrush brush2 = new SolidBrush(color);
			Color border = (Focused && ShowFocusCues) ? DarkTheme.AccentBlueHover : (_checked && Enabled ? DarkTheme.AccentBlue : DarkTheme.Border);
			using Pen pen = new Pen(border, (Focused && ShowFocusCues) ? 1.5f : 1f);
			graphics.FillPath(brush2, path);
			graphics.DrawPath(pen, path);
		}
		float num3 = 16f * scale;
		float padKnob = 3f * scale;
		float x = (_checked ? (bounds.Right - num3 - padKnob) : (bounds.Left + padKnob));
		float y = num2 + (num - num3) / 2f;
		using (SolidBrush brush3 = new SolidBrush(Enabled ? Color.White : DarkTheme.TextMuted))
		{
			graphics.FillEllipse(brush3, x, y, num3, num3);
		}
		int textX = DarkTheme.ScaleInt(this, 52);
		TextRenderer.DrawText(bounds: new Rectangle(textX, 0, Math.Max(1, Width - textX - 2), Height), dc: graphics, text: Text, font: Font, foreColor: Enabled ? ForeColor : DarkTheme.TextMuted, flags: TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
	}
}
