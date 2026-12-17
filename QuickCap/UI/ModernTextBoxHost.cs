using System;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernTextBoxHost : Panel
{
	public TextBox InnerBox { get; }

	[AllowNull]
	public override string Text
	{
		get
		{
			return InnerBox.Text;
		}
		set
		{
			InnerBox.Text = value ?? string.Empty;
		}
	}

	public bool ReadOnly
	{
		get
		{
			return InnerBox.ReadOnly;
		}
		set
		{
			InnerBox.ReadOnly = value;
		}
	}

	public ModernTextBoxHost()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Size = new Size(280, 32);
		Padding = new Padding(10, 6, 10, 5);
		BackColor = DarkTheme.BgElevated;
		InnerBox = new TextBox
		{
			BorderStyle = BorderStyle.None,
			BackColor = DarkTheme.BgElevated,
			ForeColor = DarkTheme.TextPrimary,
			Font = DarkTheme.FontBody,
			Dock = DockStyle.Fill
		};
		InnerBox.GotFocus += (object? _, EventArgs _) =>
		{
			Invalidate();
		};
		InnerBox.LostFocus += (object? _, EventArgs _) =>
		{
			Invalidate();
		};
		Controls.Add(InnerBox);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		using (SolidBrush brush = new SolidBrush(Parent?.BackColor ?? DarkTheme.BgSurface))
		{
			graphics.FillRectangle(brush, ClientRectangle);
		}
		using GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)Width - 1.5f, (float)Height - 1.5f), DarkTheme.Scale(this, 8f));
		using (SolidBrush brush2 = new SolidBrush(DarkTheme.BgElevated))
		{
			graphics.FillPath(brush2, path);
		}
		using Pen pen = new Pen(InnerBox.Focused ? DarkTheme.AccentBlue : DarkTheme.Border, InnerBox.Focused ? 1.5f : 1f);
		graphics.DrawPath(pen, path);
	}
}
