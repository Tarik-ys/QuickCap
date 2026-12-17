using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickCap.UI;

internal sealed class ModernSlider : Control
{
	private int _minimum;

	private int _maximum = 100;

	private int _value = 50;

	private bool _dragging;

	public int Minimum
	{
		get
		{
			return _minimum;
		}
		set
		{
			_minimum = value;
			if (_maximum <= _minimum)
			{
				_maximum = _minimum + 1;
			}
			int clamped = Math.Clamp(_value, _minimum, _maximum);
			if (_value != clamped)
			{
				_value = clamped;
				ValueChanged?.Invoke(this, EventArgs.Empty);
			}
			Invalidate();
		}
	}

	public int Maximum
	{
		get
		{
			return _maximum;
		}
		set
		{
			_maximum = Math.Max(_minimum + 1, value);
			int clamped = Math.Clamp(_value, _minimum, _maximum);
			if (_value != clamped)
			{
				_value = clamped;
				ValueChanged?.Invoke(this, EventArgs.Empty);
			}
			Invalidate();
		}
	}

	public Color AccentColor { get; set; } = DarkTheme.AccentBlue;

	public int Value
	{
		get
		{
			return _value;
		}
		set
		{
			int num = Math.Clamp(value, _minimum, _maximum);
			if (_value != num)
			{
				_value = num;
				Invalidate();
				ValueChanged?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	public event EventHandler? ValueChanged;

	public ModernSlider()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Cursor = Cursors.Hand;
		Size = new Size(220, 26);
	}

	protected override bool IsInputKey(Keys keyData)
	{
		return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		int step = Math.Max(1, (_maximum - _minimum) / 20);
		if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down)
		{
			Value -= step;
			e.Handled = true;
			return;
		}
		if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up)
		{
			Value += step;
			e.Handled = true;
			return;
		}
		base.OnKeyDown(e);
	}

	protected override void OnGotFocus(EventArgs e)
	{
		Invalidate();
		base.OnGotFocus(e);
	}

	protected override void OnLostFocus(EventArgs e)
	{
		_dragging = false;
		Invalidate();
		base.OnLostFocus(e);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left)
		{
			Focus();
			_dragging = true;
			UpdateValueFromX(e.X);
		}
		base.OnMouseDown(e);
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		if (_dragging)
		{
			UpdateValueFromX(e.X);
		}
		base.OnMouseMove(e);
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		_dragging = false;
		base.OnMouseUp(e);
	}

	protected override void OnMouseCaptureChanged(EventArgs e)
	{
		_dragging = false;
		base.OnMouseCaptureChanged(e);
	}

	private void UpdateValueFromX(int x)
	{
		float num = DarkTheme.Scale(this, 9f);
		float num2 = Math.Max(1f, (float)Width - num * 2f);
		float num3 = Math.Clamp(((float)x - num) / num2, 0f, 1f);
		Value = _minimum + (int)Math.Round(num3 * (float)(_maximum - _minimum));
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
		float num = 9f * scale;
		float num2 = 5f * scale;
		float y = ((float)Height - num2) / 2f;
		float num3 = Math.Max(1f, (float)Width - num * 2f);
		float num4 = Math.Clamp((float)(_value - _minimum) / (float)Math.Max(1, _maximum - _minimum), 0f, 1f);
		float num5 = num + num4 * num3;
		using (GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(num, y, num3, num2), num2 / 2f))
		{
			using SolidBrush brush2 = new SolidBrush(DarkTheme.BgElevated);
			graphics.FillPath(brush2, path);
		}
		if (num4 > 0.001f)
		{
			using GraphicsPath path2 = DarkTheme.CreateRoundedRect(new RectangleF(num, y, Math.Max(num2, num4 * num3), num2), num2 / 2f);
			using SolidBrush brush3 = new SolidBrush(Enabled ? AccentColor : DarkTheme.TextMuted);
			graphics.FillPath(brush3, path2);
		}
		float num6 = 7.5f * scale;
		using SolidBrush brush4 = new SolidBrush(Enabled ? Color.White : DarkTheme.BgElevated);
		using Pen pen = new Pen(Enabled ? AccentColor : DarkTheme.TextMuted, (Focused && ShowFocusCues ? 2.6f : 2f) * scale);
		graphics.FillEllipse(brush4, num5 - num6, (float)Height / 2f - num6, num6 * 2f, num6 * 2f);
		graphics.DrawEllipse(pen, num5 - num6, (float)Height / 2f - num6, num6 * 2f, num6 * 2f);
	}
}
