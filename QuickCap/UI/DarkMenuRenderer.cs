using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
	private sealed class DarkColorTable : ProfessionalColorTable
	{
		public override Color ToolStripDropDownBackground => DarkTheme.BgSurface;

		public override Color MenuBorder => DarkTheme.Border;

		public override Color MenuItemBorder => Color.Transparent;

		public override Color MenuItemSelected => DarkTheme.BgHover;

		public override Color MenuItemSelectedGradientBegin => DarkTheme.BgHover;

		public override Color MenuItemSelectedGradientEnd => DarkTheme.BgHover;
	}

	public DarkMenuRenderer()
		: base(new DarkColorTable())
	{
		RoundedEdges = false;
	}

	protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
	{
		e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
		using SolidBrush brush = new SolidBrush(DarkTheme.BgSurface);
		e.Graphics.FillRectangle(brush, e.AffectedBounds);
	}

	protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
	{
		using Pen pen = new Pen(DarkTheme.Border, 1f);
		Rectangle rect = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
		e.Graphics.DrawRectangle(pen, rect);
	}

	protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		RectangleF bounds = new RectangleF(4f, 1f, e.Item.Width - 8, e.Item.Height - 2);
		if (!e.Item.Selected || !e.Item.Enabled)
		{
			return;
		}
		using GraphicsPath path = DarkTheme.CreateRoundedRect(bounds, 6f);
		using SolidBrush brush = new SolidBrush(DarkTheme.BgHover);
		graphics.FillPath(brush, path);
	}

	protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
	{
		e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		string text = e.Text ?? string.Empty;
		int num = text.IndexOf('\t');
		if (num >= 0)
		{
			string text2 = text.Substring(0, num);
			string text3 = text;
			int num2 = num + 1;
			string text4 = text3.Substring(num2, text3.Length - num2);
			Rectangle bounds = new Rectangle(12, 0, e.Item.Width - 24, e.Item.Height);
			Font itemFont = e.TextFont ?? DarkTheme.FontBody;
			TextRenderer.DrawText(e.Graphics, text2, itemFont, bounds, e.Item.Enabled ? DarkTheme.TextPrimary : DarkTheme.TextMuted, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			if (!string.IsNullOrEmpty(text4))
			{
				TextRenderer.DrawText(e.Graphics, text4, DarkTheme.FontMenuShortcut, bounds, DarkTheme.TextMuted, TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
			}
		}
		else
		{
			Font itemFont = e.TextFont ?? DarkTheme.FontBody;
			e.TextColor = (e.Item.Enabled ? DarkTheme.TextPrimary : DarkTheme.AccentBlue);
			TextRenderer.DrawText(bounds: new Rectangle(12, 0, e.Item.Width - 24, e.Item.Height), dc: e.Graphics, text: text, font: e.Item.Enabled ? itemFont : DarkTheme.FontBodyBold, foreColor: e.TextColor, flags: TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}
	}

	protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
	{
		int num = e.Item.Height / 2;
		using Pen pen = new Pen(DarkTheme.BorderSubtle);
		e.Graphics.DrawLine(pen, 10, num, e.Item.Width - 10, num);
	}
}
