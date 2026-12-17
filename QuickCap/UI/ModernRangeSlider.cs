using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernRangeSlider : Control
{
	private double _maximum = 10.0;

	private double _rangeStart;

	private double _rangeEnd = 10.0;

	private int _dragTarget;

	private double MinGap => Math.Min(0.2, _maximum * 0.5);

	public double Maximum
	{
		get
		{
			return _maximum;
		}
		set
		{
			_maximum = Math.Max(0.1, value);
			_rangeStart = Math.Clamp(_rangeStart, 0.0, Math.Max(0.0, _maximum - MinGap));
			_rangeEnd = Math.Clamp(_rangeEnd, Math.Min(_maximum, _rangeStart + MinGap), _maximum);
			Invalidate();
		}
	}

	public double RangeStart
	{
		get
		{
			return _rangeStart;
		}
		set
		{
			double num = Math.Clamp(value, 0.0, Math.Max(0.0, _rangeEnd - MinGap));
			if (!(Math.Abs(_rangeStart - num) < 0.001))
			{
				_rangeStart = num;
				Invalidate();
			}
		}
	}

	public double RangeEnd
	{
		get
		{
			return _rangeEnd;
		}
		set
		{
			double num = Math.Clamp(value, Math.Min(_maximum, _rangeStart + MinGap), _maximum);
			if (!(Math.Abs(_rangeEnd - num) < 0.001))
			{
				_rangeEnd = num;
				Invalidate();
			}
		}
	}

	public event EventHandler? RangeChanged;

	public event Action<double>? HandleScrubbed;

	public ModernRangeSlider()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Cursor = Cursors.Hand;
		Size = new Size(460, 32);
	}

	private float ValueToX(double v)
	{
		float num = DarkTheme.Scale(this, 11f);
		float num2 = Math.Max(1f, (float)Width - num * 2f);
		return num + (float)(v / Math.Max(0.1, _maximum)) * num2;
	}

	private double XToValue(int x)
	{
		float num = DarkTheme.Scale(this, 11f);
		float num2 = Math.Max(1f, (float)Width - num * 2f);
		return (double)Math.Clamp(((float)x - num) / num2, 0f, 1f) * _maximum;
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left)
		{
			Focus();
			float num = ValueToX(_rangeStart);
			float num2 = ValueToX(_rangeEnd);
			if (Math.Abs(num - num2) < DarkTheme.Scale(this, 2f))
			{
				_dragTarget = ((e.X >= num2) ? 2 : 1);
			}
			else
			{
				float d1 = Math.Abs((float)e.X - num);
				float d2 = Math.Abs((float)e.X - num2);
				_dragTarget = ((d1 < d2) ? 1 : 2);
			}
			ApplyDrag(e.X);
			base.OnMouseDown(e);
		}
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		if (_dragTarget != 0)
		{
			ApplyDrag(e.X);
		}
		base.OnMouseMove(e);
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		if (_dragTarget != 0)
		{
			double obj = ((_dragTarget == 1) ? _rangeStart : _rangeEnd);
			_dragTarget = 0;
			HandleScrubbed?.Invoke(obj);
		}
		base.OnMouseUp(e);
	}

	protected override void OnMouseCaptureChanged(EventArgs e)
	{
		_dragTarget = 0;
		base.OnMouseCaptureChanged(e);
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

	private void ApplyDrag(int x)
	{
		double value = Math.Round(XToValue(x), 1);
		double gap = MinGap;
		if (_dragTarget == 1)
		{
			_rangeStart = Math.Clamp(value, 0.0, Math.Max(0.0, _rangeEnd - gap));
		}
		else if (_dragTarget == 2)
		{
			_rangeEnd = Math.Clamp(value, Math.Min(_maximum, _rangeStart + gap), _maximum);
		}
		Invalidate();
		RangeChanged?.Invoke(this, EventArgs.Empty);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		using (SolidBrush brush = new SolidBrush(Parent?.BackColor ?? DarkTheme.BgSurface))
		{
			graphics.FillRectangle(brush, ClientRectangle);
		}
		float scale = DarkTheme.DpiScale(this);
		float num = 11f * scale;
		float num2 = 6f * scale;
		float y = ((float)Height - num2) / 2f;
		float width = Math.Max(1f, (float)Width - num * 2f);
		using (GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(num, y, width, num2), 3f * scale))
		{
			using SolidBrush brush2 = new SolidBrush(DarkTheme.BgElevated);
			graphics.FillPath(brush2, path);
		}
		float num3 = ValueToX(_rangeStart);
		float num4 = ValueToX(_rangeEnd);
		if (num4 > num3)
		{
			using GraphicsPath path2 = DarkTheme.CreateRoundedRect(new RectangleF(num3, y, num4 - num3, num2), 3f * scale);
			using SolidBrush brush3 = new SolidBrush(Enabled ? DarkTheme.AccentBlue : DarkTheme.TextMuted);
			graphics.FillPath(brush3, path2);
		}
		DrawThumb(graphics, num3, Enabled ? DarkTheme.AccentBlue : DarkTheme.TextMuted, scale);
		DrawThumb(graphics, num4, Enabled ? DarkTheme.AccentGreen : DarkTheme.TextMuted, scale);
	}

	private void DrawThumb(Graphics g, float cx, Color ringColor, float scale)
	{
		float num = 8.5f * scale;
		using SolidBrush brush = new SolidBrush(Enabled ? Color.White : DarkTheme.BgElevated);
		using Pen pen = new Pen(ringColor, 2.2f * scale);
		g.FillEllipse(brush, cx - num, (float)Height / 2f - num, num * 2f, num * 2f);
		g.DrawEllipse(pen, cx - num, (float)Height / 2f - num, num * 2f, num * 2f);
	}
}
