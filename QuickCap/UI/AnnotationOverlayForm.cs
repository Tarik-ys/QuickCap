using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Native;
using QuickCap.Services;

namespace QuickCap.UI;

public sealed class AnnotationOverlayForm : Form
{
	private sealed class StrokeItem
	{
		public AnnotationTool Tool { get; init; }

		public Color Color { get; init; }

		public float Width { get; init; }

		public List<Point> Points { get; } = new List<Point>();
	}

	private sealed class ColorSwatchControl : Control
	{
		private bool _hovered;

		public Color SwatchColor { get; }

		public bool Selected { get; set; }

		public ColorSwatchControl(Color color, bool selected)
		{
			SwatchColor = color;
			Selected = selected;
			Size = new Size(28, 28);
			Cursor = Cursors.Hand;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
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

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
			using (SolidBrush brush = new SolidBrush(Parent?.BackColor ?? DarkTheme.BgSidebar))
			{
				graphics.FillRectangle(brush, ClientRectangle);
			}
			if (Selected || _hovered)
			{
				using Pen pen = new Pen(Selected ? Color.White : DarkTheme.TextSecondary, Selected ? 2f : 1.2f);
				graphics.DrawEllipse(pen, 2, 2, Width - 5, Height - 5);
			}
			using SolidBrush brush2 = new SolidBrush(SwatchColor);
			graphics.FillEllipse(brush2, 6, 6, Width - 12, Height - 12);
		}
	}

	private sealed class AnnotationToolbarForm : Form
	{
		private readonly Dictionary<AnnotationTool, ModernButton> _toolButtons = new Dictionary<AnnotationTool, ModernButton>();

		private readonly List<ColorSwatchControl> _swatches = new List<ColorSwatchControl>();

		private readonly ToolTip _toolTip = new ToolTip();

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 136;
				return createParams;
			}
		}

		public event Action<AnnotationTool>? ToolSelected;

		public event Action<Color>? ColorSelected;

		public event Action? UndoRequested;

		public event Action? ClearRequested;

		public event Action? CloseRequested;

		public AnnotationToolbarForm(Color[] palette, AnnotationTool initialTool, Color initialColor)
		{
			SuspendLayout();
			AutoScaleDimensions = new SizeF(96f, 96f);
			AutoScaleMode = AutoScaleMode.Dpi;
			FormBorderStyle = FormBorderStyle.None;
			StartPosition = FormStartPosition.Manual;
			TopMost = true;
			ShowInTaskbar = false;
			DoubleBuffered = true;
			KeyPreview = true;
			BackColor = Color.FromArgb(20, 23, 30);
			Size = new Size(498, 48);
			Rectangle rectangle = DarkTheme.GetActiveWorkingArea();
			Location = new Point(rectangle.Left + (rectangle.Width - Width) / 2, rectangle.Bottom - 74);
			int x = 12;
			AddToolButton(VectorIcon.Pen, LocalizationService.T("annotation.tool.pen"), AnnotationTool.Pen, ref x);
			AddToolButton(VectorIcon.Highlighter, LocalizationService.T("annotation.tool.highlighter"), AnnotationTool.Highlighter, ref x);
			AddToolButton(VectorIcon.Arrow, LocalizationService.T("annotation.tool.arrow"), AnnotationTool.Arrow, ref x);
			AddToolButton(VectorIcon.Rectangle, LocalizationService.T("annotation.tool.rectangle"), AnnotationTool.Rectangle, ref x);
			x += 12;
			foreach (Color color in palette)
			{
				Color c = color;
				ColorSwatchControl colorSwatchControl = new ColorSwatchControl(c, c == initialColor)
				{
					Location = new Point(x, 10)
				};
				colorSwatchControl.Click += (object? _, EventArgs _) =>
				{
					SelectColor(c);
					ColorSelected?.Invoke(c);
					Owner?.Activate();
				};
				Controls.Add(colorSwatchControl);
				_swatches.Add(colorSwatchControl);
				x += 31;
			}
			x += 12;
			CreateActionBtn(VectorIcon.Undo, LocalizationService.T("annotation.action.undo"), ref x).Click += (object? _, EventArgs _) =>
			{
				UndoRequested?.Invoke();
				Owner?.Activate();
			};
			CreateActionBtn(VectorIcon.Trash, LocalizationService.T("annotation.action.clear"), ref x).Click += (object? _, EventArgs _) =>
			{
				ClearRequested?.Invoke();
				Owner?.Activate();
			};
			CreateActionBtn(VectorIcon.Close, LocalizationService.T("annotation.action.close"), ref x, DarkTheme.AccentRed).Click += (object? _, EventArgs _) =>
			{
				CloseRequested?.Invoke();
			};
			ResumeLayout(performLayout: true);
			SelectTool(initialTool);
			MouseDown += OnDragDown;
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.Control && e.KeyCode == Keys.Z)
			{
				UndoRequested?.Invoke();
				e.Handled = true;
				return;
			}
			if (e.KeyCode == Keys.Escape)
			{
				CloseRequested?.Invoke();
				e.Handled = true;
				return;
			}
			base.OnKeyDown(e);
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			Win32.ApplyRoundedCorners(Handle);
			Win32.ExcludeFromCapture(Handle);
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			Win32.ApplyRoundedCorners(Handle);
			Win32.ExcludeFromCapture(Handle);
		}

		private void AddToolButton(VectorIcon icon, string tip, AnnotationTool tool, ref int x)
		{
			ModernButton modernButton = new ModernButton
			{
				Icon = icon,
				IconSize = 17,
				Location = new Point(x, 7),
				Size = new Size(38, 34),
				CornerRadius = 9f,
				FillColor = DarkTheme.BgElevated,
				HoverColor = DarkTheme.BgHover,
				BorderColor = DarkTheme.BorderSubtle,
				TabStop = false
			};
			modernButton.Click += (object? _, EventArgs _) =>
			{
				SelectTool(tool);
				ToolSelected?.Invoke(tool);
				Owner?.Activate();
			};
			_toolTip.SetToolTip(modernButton, tip);
			Controls.Add(modernButton);
			_toolButtons[tool] = modernButton;
			x += 42;
		}

		private ModernButton CreateActionBtn(VectorIcon icon, string tip, ref int x, Color? accent = null)
		{
			ModernButton modernButton = new ModernButton
			{
				Icon = icon,
				IconSize = 16,
				Location = new Point(x, 7),
				Size = new Size(38, 34),
				CornerRadius = 9f,
				FillColor = (accent ?? DarkTheme.BgElevated),
				HoverColor = (accent.HasValue ? DarkTheme.Blend(accent.Value, Color.White, 0.14f) : DarkTheme.BgHover),
				BorderColor = (accent.HasValue ? DarkTheme.Blend(accent.Value, Color.White, 0.2f) : DarkTheme.BorderSubtle),
				TabStop = false
			};
			_toolTip.SetToolTip(modernButton, tip);
			Controls.Add(modernButton);
			x += 42;
			return modernButton;
		}

		private void SelectTool(AnnotationTool tool)
		{
			foreach (var (annotationTool2, modernButton2) in _toolButtons)
			{
				bool flag = annotationTool2 == tool;
				modernButton2.FillColor = (flag ? DarkTheme.AccentBlue : DarkTheme.BgElevated);
				modernButton2.HoverColor = (flag ? DarkTheme.AccentBlueHover : DarkTheme.BgHover);
				modernButton2.Invalidate();
			}
		}

		private void SelectColor(Color color)
		{
			foreach (ColorSwatchControl swatch in _swatches)
			{
				swatch.Selected = swatch.SwatchColor == color;
				swatch.Invalidate();
			}
		}

		private void OnDragDown(object? sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left)
			{
				Win32.ReleaseCapture();
				Win32.SendMessage(Handle, 161, 2, IntPtr.Zero);
				Point center = new Point(Left + Width / 2, Top + Height / 2);
				Rectangle clamped = DarkTheme.ClampRectToMonitor(Bounds, center, 4);
				if (clamped.Location != Location)
				{
					Location = clamped.Location;
				}
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			using Pen pen = new Pen(DarkTheme.Border, 1.2f);
			e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
			int s1 = DarkTheme.ScaleInt(this, 184);
			int s2 = DarkTheme.ScaleInt(this, 354);
			int pad = DarkTheme.ScaleInt(this, 11);
			using Pen pen2 = new Pen(DarkTheme.BorderSubtle, 1f);
			e.Graphics.DrawLine(pen2, s1, pad, s1, Height - pad);
			e.Graphics.DrawLine(pen2, s2, pad, s2, Height - pad);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_toolTip.Dispose();
			}
			base.Dispose(disposing);
		}
	}

	private const int WM_DPICHANGED = 736;

	private static readonly AdjustableArrowCap ArrowCap = new AdjustableArrowCap(6f, 7f, isFilled: true);

	private static readonly Color[] Palette = new Color[5]
	{
		Color.FromArgb(239, 68, 68),
		Color.FromArgb(250, 204, 21),
		Color.FromArgb(16, 185, 129),
		Color.FromArgb(59, 130, 246),
		Color.FromArgb(248, 250, 252)
	};

	private readonly Rectangle _virtualBounds;

	private readonly List<StrokeItem> _strokes = new List<StrokeItem>();

	private readonly AnnotationToolbarForm _toolbar;

	private readonly Stopwatch _moveClock = Stopwatch.StartNew();

	private long _lastRedrawMs;

	private Bitmap? _committedSurface;

	private Bitmap? _surface;

	private nint _dibHbitmap;

	private nint _dibBits;

	private nint _memDc;

	private nint _oldBitmap;

	private nint _screenDc;

	private StrokeItem? _currentStroke;

	private AnnotationTool _activeTool;

	private Color _activeColor = Palette[0];

	private bool _closedNotified;

	private bool _disposed;

	[StructLayout(LayoutKind.Sequential)]
	private struct BITMAPINFOHEADER
	{
		public uint biSize;
		public int biWidth;
		public int biHeight;
		public ushort biPlanes;
		public ushort biBitCount;
		public uint biCompression;
		public uint biSizeImage;
		public int biXPelsPerMeter;
		public int biYPelsPerMeter;
		public uint biClrUsed;
		public uint biClrImportant;
	}

	[DllImport("gdi32.dll", SetLastError = true)]
	private static extern nint CreateDIBSection(nint hdc, ref BITMAPINFOHEADER pbmi, uint usage, out nint ppvBits, nint hSection, uint offset);

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 524424;
			return createParams;
		}
	}

	public event Action? ClosedByUser;

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == WM_DPICHANGED)
		{
			m.Result = IntPtr.Zero;
			return;
		}
		base.WndProc(ref m);
	}

	public AnnotationOverlayForm()
	{
		_virtualBounds = SystemInformation.VirtualScreen;
		if (_virtualBounds.Width <= 0 || _virtualBounds.Height <= 0)
		{
			_virtualBounds = new Rectangle(0, 0, 1920, 1080);
		}
		FormBorderStyle = FormBorderStyle.None;
		StartPosition = FormStartPosition.Manual;
		Bounds = _virtualBounds;
		TopMost = true;
		ShowInTaskbar = false;
		KeyPreview = true;
		Cursor = Cursors.Cross;
		_committedSurface = new Bitmap(_virtualBounds.Width, _virtualBounds.Height, PixelFormat.Format32bppArgb);
		InitSurface(_virtualBounds.Width, _virtualBounds.Height);
		_toolbar = new AnnotationToolbarForm(Palette, _activeTool, _activeColor);
		_toolbar.ToolSelected += (AnnotationTool t) =>
		{
			_activeTool = t;
		};
		_toolbar.ColorSelected += (Color c) =>
		{
			_activeColor = c;
		};
		_toolbar.UndoRequested += UndoLast;
		_toolbar.ClearRequested += ClearAll;
		_toolbar.CloseRequested += CloseOverlay;
	}

	private void InitSurface(int width, int height)
	{
		_screenDc = Win32.GetDC(IntPtr.Zero);
		_memDc = Win32.CreateCompatibleDC(_screenDc);
		BITMAPINFOHEADER bmi = new BITMAPINFOHEADER
		{
			biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
			biWidth = width,
			biHeight = -height,
			biPlanes = 1,
			biBitCount = 32,
			biCompression = 0u
		};
		_dibHbitmap = CreateDIBSection(_memDc, ref bmi, 0u, out _dibBits, IntPtr.Zero, 0u);
		if (_dibHbitmap != IntPtr.Zero && _dibBits != IntPtr.Zero)
		{
			_oldBitmap = Win32.SelectObject(_memDc, _dibHbitmap);
			_surface = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, _dibBits);
		}
		else
		{
			_surface = new Bitmap(width, height, PixelFormat.Format32bppArgb);
		}
	}

	private void ReleaseSurface()
	{
		_surface?.Dispose();
		_surface = null;
		if (_memDc != IntPtr.Zero)
		{
			if (_oldBitmap != IntPtr.Zero)
			{
				Win32.SelectObject(_memDc, _oldBitmap);
				_oldBitmap = IntPtr.Zero;
			}
			Win32.DeleteDC(_memDc);
			_memDc = IntPtr.Zero;
		}
		if (_dibHbitmap != IntPtr.Zero)
		{
			Win32.DeleteObject(_dibHbitmap);
			_dibHbitmap = IntPtr.Zero;
			_dibBits = IntPtr.Zero;
		}
		if (_screenDc != IntPtr.Zero)
		{
			Win32.ReleaseDC(IntPtr.Zero, _screenDc);
			_screenDc = IntPtr.Zero;
		}
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		Bounds = _virtualBounds;
		RebuildCommittedSurface();
		RedrawLayeredSurface();
		_toolbar.Show(this);
		Activate();
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.Control && e.KeyCode == Keys.Z)
		{
			UndoLast();
			e.Handled = true;
		}
		else if (e.KeyCode == Keys.Escape)
		{
			CloseOverlay();
			e.Handled = true;
		}
		else
		{
			base.OnKeyDown(e);
		}
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left)
		{
			float width = _activeTool switch
			{
				AnnotationTool.Highlighter => 22f, 
				AnnotationTool.Pen => 4f, 
				_ => 4f, 
			};
			_currentStroke = new StrokeItem
			{
				Tool = _activeTool,
				Color = _activeColor,
				Width = width
			};
			_currentStroke.Points.Add(e.Location);
			_currentStroke.Points.Add(e.Location);
			RedrawLayeredSurface();
		}
		base.OnMouseDown(e);
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		if (_currentStroke != null && e.Button == MouseButtons.Left)
		{
			AnnotationTool tool = _currentStroke.Tool;
			List<Point> points = _currentStroke.Points;
			if ((uint)tool <= 1u)
			{
				if (points.Count > 0)
				{
					Point last = points[points.Count - 1];
					if (Math.Abs(e.X - last.X) + Math.Abs(e.Y - last.Y) < 2)
					{
						base.OnMouseMove(e);
						return;
					}
				}
				points.Add(e.Location);
			}
			else
			{
				points[points.Count - 1] = e.Location;
			}
			long now = _moveClock.ElapsedMilliseconds;
			if (now - _lastRedrawMs >= 16)
			{
				_lastRedrawMs = now;
				RedrawLayeredSurface();
			}
		}
		base.OnMouseMove(e);
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		if (_currentStroke != null && e.Button == MouseButtons.Left)
		{
			CommitCurrentStroke();
		}
		base.OnMouseUp(e);
	}

	protected override void OnMouseCaptureChanged(EventArgs e)
	{
		if (_currentStroke != null)
		{
			CommitCurrentStroke();
		}
		base.OnMouseCaptureChanged(e);
	}

	protected override void OnDeactivate(EventArgs e)
	{
		if (_currentStroke != null && (Control.MouseButtons & MouseButtons.Left) == 0)
		{
			CommitCurrentStroke();
		}
		base.OnDeactivate(e);
	}

	private void CommitCurrentStroke()
	{
		if (_currentStroke == null)
		{
			return;
		}
		StrokeItem stroke = _currentStroke;
		_strokes.Add(stroke);
		_currentStroke = null;
		if (_committedSurface != null)
		{
			using Graphics g = Graphics.FromImage(_committedSurface);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.HighQuality;
			g.CompositingMode = CompositingMode.SourceOver;
			DrawStroke(g, stroke);
		}
		RedrawLayeredSurface();
	}

	public void UndoLast()
	{
		if (_strokes.Count > 0)
		{
			_strokes.RemoveAt(_strokes.Count - 1);
			RebuildCommittedSurface();
			RedrawLayeredSurface();
		}
	}

	public void ClearAll()
	{
		_strokes.Clear();
		_currentStroke = null;
		RebuildCommittedSurface();
		RedrawLayeredSurface();
	}

	private void CloseOverlay()
	{
		Close();
	}

	private void RebuildCommittedSurface()
	{
		if (_committedSurface == null)
		{
			return;
		}
		using Graphics graphics = Graphics.FromImage(_committedSurface);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		graphics.CompositingMode = CompositingMode.SourceCopy;
		graphics.Clear(Color.FromArgb(1, 0, 0, 0));
		graphics.CompositingMode = CompositingMode.SourceOver;
		foreach (StrokeItem stroke in _strokes)
		{
			DrawStroke(graphics, stroke);
		}
	}

	private void RedrawLayeredSurface()
	{
		if (_surface == null || _committedSurface == null || !IsHandleCreated || IsDisposed)
		{
			return;
		}
		using (Graphics graphics = Graphics.FromImage(_surface))
		{
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
			graphics.CompositingMode = CompositingMode.SourceCopy;
			graphics.DrawImageUnscaled(_committedSurface, 0, 0);
			graphics.CompositingMode = CompositingMode.SourceOver;
			if (_currentStroke != null)
			{
				DrawStroke(graphics, _currentStroke);
			}
		}
		PushBitmapToLayeredWindow(_surface);
	}

	private static void DrawStroke(Graphics g, StrokeItem stroke)
	{
		if (stroke.Points.Count < 2)
		{
			return;
		}
		switch (stroke.Tool)
		{
		case AnnotationTool.Pen:
		{
			using Pen pen3 = new Pen(stroke.Color, stroke.Width)
			{
				StartCap = LineCap.Round,
				EndCap = LineCap.Round,
				LineJoin = LineJoin.Round
			};
			g.DrawLines(pen3, stroke.Points.ToArray());
			break;
		}
		case AnnotationTool.Highlighter:
		{
			using Pen pen2 = new Pen(Color.FromArgb(115, stroke.Color.R, stroke.Color.G, stroke.Color.B), stroke.Width)
			{
				StartCap = LineCap.Round,
				EndCap = LineCap.Round,
				LineJoin = LineJoin.Round
			};
			g.DrawLines(pen2, stroke.Points.ToArray());
			break;
		}
		case AnnotationTool.Arrow:
		{
			Point pt = stroke.Points[0];
			List<Point> points2 = stroke.Points;
			Point pt2 = points2[points2.Count - 1];
			using Pen pen4 = new Pen(stroke.Color, stroke.Width)
			{
				StartCap = LineCap.Round,
				CustomEndCap = ArrowCap
			};
			g.DrawLine(pen4, pt, pt2);
			break;
		}
		case AnnotationTool.Rectangle:
		{
			Point point = stroke.Points[0];
			List<Point> points = stroke.Points;
			Point point2 = points[points.Count - 1];
			int num = Math.Min(point.X, point2.X);
			int num2 = Math.Min(point.Y, point2.Y);
			int num3 = Math.Abs(point2.X - point.X);
			int num4 = Math.Abs(point2.Y - point.Y);
			if (num3 <= 1 || num4 <= 1)
			{
				break;
			}
			using Pen pen = new Pen(stroke.Color, stroke.Width);
			using GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(num, num2, num3, num4), 4f);
			g.DrawPath(pen, path);
			break;
		}
		}
	}

	private void PushBitmapToLayeredWindow(Bitmap bmp)
	{
		if (_dibHbitmap != IntPtr.Zero && _memDc != IntPtr.Zero && _screenDc != IntPtr.Zero)
		{
			Win32.SIZE psize = new Win32.SIZE(bmp.Width, bmp.Height);
			Win32.POINT pptSrc = new Win32.POINT(0, 0);
			Win32.POINT pptDst = new Win32.POINT(Left, Top);
			Win32.BLENDFUNCTION pblend = new Win32.BLENDFUNCTION
			{
				BlendOp = 0,
				BlendFlags = 0,
				SourceConstantAlpha = byte.MaxValue,
				AlphaFormat = 1
			};
			Win32.UpdateLayeredWindow(Handle, _screenDc, ref pptDst, ref psize, _memDc, ref pptSrc, 0, ref pblend, 2);
			return;
		}
		nint dC = Win32.GetDC(IntPtr.Zero);
		nint num = Win32.CreateCompatibleDC(dC);
		nint num2 = IntPtr.Zero;
		nint num3 = IntPtr.Zero;
		try
		{
			num2 = bmp.GetHbitmap(Color.FromArgb(0));
			num3 = Win32.SelectObject(num, num2);
			Win32.SIZE psize = new Win32.SIZE(bmp.Width, bmp.Height);
			Win32.POINT pptSrc = new Win32.POINT(0, 0);
			Win32.POINT pptDst = new Win32.POINT(Left, Top);
			Win32.BLENDFUNCTION pblend = new Win32.BLENDFUNCTION
			{
				BlendOp = 0,
				BlendFlags = 0,
				SourceConstantAlpha = byte.MaxValue,
				AlphaFormat = 1
			};
			Win32.UpdateLayeredWindow(Handle, dC, ref pptDst, ref psize, num, ref pptSrc, 0, ref pblend, 2);
		}
		finally
		{
			if (num3 != IntPtr.Zero)
			{
				Win32.SelectObject(num, num3);
			}
			if (num2 != IntPtr.Zero)
			{
				Win32.DeleteObject(num2);
			}
			Win32.DeleteDC(num);
			Win32.ReleaseDC(IntPtr.Zero, dC);
		}
	}

	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		if (!_toolbar.IsDisposed)
		{
			_toolbar.Close();
		}
		if (!_closedNotified)
		{
			_closedNotified = true;
			ClosedByUser?.Invoke();
		}
		base.OnFormClosed(e);
	}

	protected override void Dispose(bool disposing)
	{
		if (!_disposed & disposing)
		{
			_disposed = true;
			if (!_toolbar.IsDisposed)
			{
				_toolbar.Dispose();
			}
			_committedSurface?.Dispose();
			_committedSurface = null;
			ReleaseSurface();
		}
		base.Dispose(disposing);
	}
}
