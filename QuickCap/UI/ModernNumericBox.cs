using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernNumericBox : Panel
{
	public NumericUpDown InnerNumeric { get; }

	public decimal Value
	{
		get
		{
			return InnerNumeric.Value;
		}
		set
		{
			InnerNumeric.Value = Math.Clamp(value, InnerNumeric.Minimum, InnerNumeric.Maximum);
		}
	}

	public decimal Minimum
	{
		get
		{
			return InnerNumeric.Minimum;
		}
		set
		{
			InnerNumeric.Minimum = value;
		}
	}

	public decimal Maximum
	{
		get
		{
			return InnerNumeric.Maximum;
		}
		set
		{
			InnerNumeric.Maximum = value;
		}
	}

	public decimal Increment
	{
		get
		{
			return InnerNumeric.Increment;
		}
		set
		{
			InnerNumeric.Increment = value;
		}
	}

	public int DecimalPlaces
	{
		get
		{
			return InnerNumeric.DecimalPlaces;
		}
		set
		{
			InnerNumeric.DecimalPlaces = value;
		}
	}

	public ModernNumericBox()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Size = new Size(86, 32);
		Padding = new Padding(8, 5, 6, 4);
		BackColor = DarkTheme.BgElevated;
		InnerNumeric = new NumericUpDown
		{
			BorderStyle = BorderStyle.None,
			BackColor = DarkTheme.BgElevated,
			ForeColor = DarkTheme.TextPrimary,
			Font = DarkTheme.FontBody,
			Dock = DockStyle.Fill
		};
		InnerNumeric.GotFocus += (object? _, EventArgs _) =>
		{
			Invalidate();
		};
		InnerNumeric.LostFocus += (object? _, EventArgs _) =>
		{
			Invalidate();
		};
		Controls.Add(InnerNumeric);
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
		using Pen pen = new Pen(InnerNumeric.Focused ? DarkTheme.AccentBlue : DarkTheme.Border, InnerNumeric.Focused ? 1.5f : 1f);
		graphics.DrawPath(pen, path);
	}
}
