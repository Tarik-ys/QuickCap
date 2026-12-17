using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernComboBox : ComboBox
{
	private const int WM_PAINT = 15;

	public ModernComboBox()
	{
		DrawMode = DrawMode.OwnerDrawFixed;
		DropDownStyle = ComboBoxStyle.DropDownList;
		FlatStyle = FlatStyle.Flat;
		BackColor = DarkTheme.BgElevated;
		ForeColor = DarkTheme.TextPrimary;
		ItemHeight = 26;
		Font = DarkTheme.FontBody;
	}

	protected override void OnDpiChangedAfterParent(EventArgs e)
	{
		base.OnDpiChangedAfterParent(e);
		ItemHeight = Math.Max(22, DarkTheme.ScaleInt(this, 26));
	}

	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		if (m.Msg == WM_PAINT)
		{
			using Graphics g = Graphics.FromHwnd(Handle);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			Color border = Focused ? DarkTheme.AccentBlue : DarkTheme.Border;
			using (Pen p = new Pen(border, 1.2f))
			{
				g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
			}
			int btnW = DarkTheme.ScaleInt(this, 24);
			Rectangle arrowRect = new Rectangle(Math.Max(0, Width - btnW), 1, Math.Max(1, btnW - 1), Math.Max(1, Height - 2));
			using (SolidBrush bg = new SolidBrush(DarkTheme.BgElevated))
			{
				g.FillRectangle(bg, arrowRect);
			}
			float cx = arrowRect.X + arrowRect.Width / 2f;
			float cy = Height / 2f;
			float s = 4f * DarkTheme.DpiScale(this);
			using Pen arrowPen = new Pen(Enabled ? DarkTheme.TextSecondary : DarkTheme.TextMuted, 1.6f)
			{
				StartCap = LineCap.Round,
				EndCap = LineCap.Round,
				LineJoin = LineJoin.Round
			};
			g.DrawLine(arrowPen, cx - s, cy - s * 0.45f, cx, cy + s * 0.55f);
			g.DrawLine(arrowPen, cx, cy + s * 0.55f, cx + s, cy - s * 0.45f);
		}
	}

	protected override void OnDrawItem(DrawItemEventArgs e)
	{
		if (e.Index >= 0 && e.Index < Items.Count)
		{
			bool selected = (e.State & DrawItemState.Selected) != 0;
			using (SolidBrush brush = new SolidBrush(selected ? DarkTheme.BgHover : DarkTheme.BgElevated))
			{
				e.Graphics.FillRectangle(brush, e.Bounds);
			}
			string text = GetItemText(Items[e.Index]) ?? string.Empty;
			int pad = DarkTheme.ScaleInt(this, 8);
			Rectangle bounds = new Rectangle(e.Bounds.X + pad, e.Bounds.Y, Math.Max(1, e.Bounds.Width - pad - DarkTheme.ScaleInt(this, 4)), e.Bounds.Height);
			Color fore = Enabled ? DarkTheme.TextPrimary : DarkTheme.TextMuted;
			TextRenderer.DrawText(e.Graphics, text, Font, bounds, fore, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}
	}
}
