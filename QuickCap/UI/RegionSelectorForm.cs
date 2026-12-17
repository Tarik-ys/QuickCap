using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
using QuickCap.Native;

namespace QuickCap.UI;

public sealed class RegionSelectorForm : Form
{
	private const int WM_DPICHANGED = 736;

	private readonly Rectangle _virtualBounds;

	private readonly string _hintText;

	private readonly bool _normalizeEven;

	private Bitmap? _screenSnapshot;

	private Point _cursorPos;

	private Point _dragStart;

	private bool _isDragging;

	private Rectangle _selectionLocal;

	public Rectangle SelectedRegion { get; private set; } = Rectangle.Empty;

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == WM_DPICHANGED)
		{
			m.Result = IntPtr.Zero;
			return;
		}
		base.WndProc(ref m);
	}

	public RegionSelectorForm(string hintText = "Alan seçmek için sürükleyin • İptal: Esc", bool normalizeEven = true)
	{
		_hintText = hintText;
		_normalizeEven = normalizeEven;
		_virtualBounds = SystemInformation.VirtualScreen;
		if (_virtualBounds.Width <= 0 || _virtualBounds.Height <= 0)
		{
			_virtualBounds = new Rectangle(0, 0, 1920, 1080);
		}
		try
		{
			Bitmap bitmap = new Bitmap(_virtualBounds.Width, _virtualBounds.Height, PixelFormat.Format32bppRgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.CopyFromScreen(_virtualBounds.X, _virtualBounds.Y, 0, 0, _virtualBounds.Size, CopyPixelOperation.SourceCopy);
			}
			_screenSnapshot = bitmap;
		}
		catch
		{
			_screenSnapshot = null;
		}
		FormBorderStyle = FormBorderStyle.None;
		StartPosition = FormStartPosition.Manual;
		Bounds = _virtualBounds;
		TopMost = true;
		ShowInTaskbar = false;
		DoubleBuffered = true;
		Cursor = Cursors.Cross;
		BackColor = Color.FromArgb(15, 18, 24);
		Opacity = ((_screenSnapshot == null) ? 0.5 : 1.0);
		KeyPreview = true;
		_cursorPos = ClampLocal(PointToClient(System.Windows.Forms.Cursor.Position));
	}

	private Point ClampLocal(Point p)
	{
		return new Point(Math.Clamp(p.X, 0, Math.Max(0, Width - 1)), Math.Clamp(p.Y, 0, Math.Max(0, Height - 1)));
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		Bounds = _virtualBounds;
		Activate();
		Focus();
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Escape)
		{
			SelectedRegion = Rectangle.Empty;
			DialogResult = DialogResult.Cancel;
			Close();
		}
		else
		{
			base.OnKeyDown(e);
		}
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Right)
		{
			SelectedRegion = Rectangle.Empty;
			DialogResult = DialogResult.Cancel;
			Close();
			return;
		}
		if (e.Button == MouseButtons.Left)
		{
			Point pt = ClampLocal(e.Location);
			_isDragging = true;
			_dragStart = pt;
			_selectionLocal = new Rectangle(pt, Size.Empty);
			Invalidate();
		}
		base.OnMouseDown(e);
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		Point pt = ClampLocal(e.Location);
		_cursorPos = pt;
		if (_isDragging)
		{
			int x = Math.Min(_dragStart.X, pt.X);
			int y = Math.Min(_dragStart.Y, pt.Y);
			int width = Math.Abs(pt.X - _dragStart.X);
			int height = Math.Abs(pt.Y - _dragStart.Y);
			_selectionLocal = new Rectangle(x, y, width, height);
		}
		Invalidate();
		base.OnMouseMove(e);
	}

	protected override void OnMouseCaptureChanged(EventArgs e)
	{
		if (_isDragging)
		{
			_isDragging = false;
			_selectionLocal = Rectangle.Empty;
			Invalidate();
		}
		base.OnMouseCaptureChanged(e);
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		if (_isDragging && e.Button == MouseButtons.Left)
		{
			_isDragging = false;
			if (_selectionLocal.Width >= 8 && _selectionLocal.Height >= 8)
			{
				Rectangle rectangle = new Rectangle(_virtualBounds.X + _selectionLocal.X, _virtualBounds.Y + _selectionLocal.Y, _selectionLocal.Width, _selectionLocal.Height);
				rectangle = Rectangle.Intersect(rectangle, _virtualBounds);
				SelectedRegion = (_normalizeEven ? Win32.NormalizeEvenRectangle(rectangle) : rectangle);
				DialogResult = DialogResult.OK;
				Close();
				return;
			}
			_selectionLocal = Rectangle.Empty;
			Invalidate();
		}
		base.OnMouseUp(e);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		if (_screenSnapshot != null)
		{
			graphics.DrawImage(_screenSnapshot, 0, 0, Width, Height);
			using SolidBrush brush = new SolidBrush(Color.FromArgb(135, 10, 13, 20));
			graphics.FillRectangle(brush, ClientRectangle);
		}
		using (Pen pen = new Pen(Color.FromArgb(135, 147, 197, 253), 1f)
		{
			DashStyle = DashStyle.Dash
		})
		{
			graphics.DrawLine(pen, _cursorPos.X, 0, _cursorPos.X, Height);
			graphics.DrawLine(pen, 0, _cursorPos.Y, Width, _cursorPos.Y);
		}
		Point cursorScreen = new Point(_virtualBounds.X + _cursorPos.X, _virtualBounds.Y + _cursorPos.Y);
		Rectangle activeScreenLocal = GetLocalMonitorBounds(cursorScreen);
		if (_selectionLocal.Width > 1 && _selectionLocal.Height > 1)
		{
			if (_screenSnapshot != null)
			{
				graphics.DrawImage(_screenSnapshot, _selectionLocal, _selectionLocal, GraphicsUnit.Pixel);
			}
			else
			{
				using SolidBrush brush2 = new SolidBrush(Color.FromArgb(65, 255, 255, 255));
				graphics.FillRectangle(brush2, _selectionLocal);
			}
			using (Pen pen2 = new Pen(Color.FromArgb(80, DarkTheme.AccentBlue), 5f))
			{
				graphics.DrawRectangle(pen2, _selectionLocal);
			}
			using (Pen pen3 = new Pen(DarkTheme.AccentBlue, 2f))
			{
				graphics.DrawRectangle(pen3, _selectionLocal);
			}
			DrawCornerHandle(graphics, _selectionLocal.Left, _selectionLocal.Top);
			DrawCornerHandle(graphics, _selectionLocal.Right, _selectionLocal.Top);
			DrawCornerHandle(graphics, _selectionLocal.Left, _selectionLocal.Bottom);
			DrawCornerHandle(graphics, _selectionLocal.Right, _selectionLocal.Bottom);
			int value = (_normalizeEven ? Math.Max(2, _selectionLocal.Width & -2) : _selectionLocal.Width);
			int value2 = (_normalizeEven ? Math.Max(2, _selectionLocal.Height & -2) : _selectionLocal.Height);
			string text = $"{value} × {value2} px";
			int left = _selectionLocal.Left;
			int num = _selectionLocal.Top - 38;
			if (num < activeScreenLocal.Top + 10)
			{
				num = _selectionLocal.Bottom + 10;
			}
			Rectangle selBounds = GetLocalMonitorBounds(new Point(_virtualBounds.X + _selectionLocal.Left, _virtualBounds.Y + _selectionLocal.Top));
			DrawPillBadge(graphics, text, new Point(left, num), centerX: false, accent: true, selBounds);
		}
		else
		{
			string text2 = $"X: {_virtualBounds.X + _cursorPos.X}  •  Y: {_virtualBounds.Y + _cursorPos.Y}";
			DrawPillBadge(graphics, text2, new Point(_cursorPos.X + 18, _cursorPos.Y + 18), centerX: false, accent: false, activeScreenLocal);
		}
		int x = activeScreenLocal.X + activeScreenLocal.Width / 2;
		int y = activeScreenLocal.Y + 26;
		DrawPillBadge(graphics, _hintText, new Point(x, y), centerX: true, accent: false, activeScreenLocal);
	}

	private Rectangle GetLocalMonitorBounds(Point screenPoint)
	{
		Rectangle bounds;
		try
		{
			bounds = Screen.FromPoint(screenPoint).Bounds;
		}
		catch
		{
			bounds = _virtualBounds;
		}
		return new Rectangle(bounds.X - _virtualBounds.X, bounds.Y - _virtualBounds.Y, bounds.Width, bounds.Height);
	}

	private static void DrawCornerHandle(Graphics g, int x, int y)
	{
		using SolidBrush brush = new SolidBrush(Color.White);
		using Pen pen = new Pen(DarkTheme.AccentBlue, 1.5f);
		g.FillEllipse(brush, x - 4, y - 4, 8, 8);
		g.DrawEllipse(pen, x - 4, y - 4, 8, 8);
	}

	private static void DrawPillBadge(Graphics g, string text, Point anchor, bool centerX, bool accent, Rectangle clampBounds)
	{
		SizeF sizeF = g.MeasureString(text, DarkTheme.FontBodyBold);
		int num = 14;
		int num2 = 6;
		int num3 = (int)Math.Ceiling(sizeF.Width) + num * 2;
		int num4 = (int)Math.Ceiling(sizeF.Height) + num2 * 2;
		int num5 = (centerX ? (anchor.X - num3 / 2) : anchor.X);
		int y = anchor.Y;
		int minX = clampBounds.Left + 8;
		int maxX = Math.Max(minX, clampBounds.Right - num3 - 8);
		int minY = clampBounds.Top + 8;
		int maxY = Math.Max(minY, clampBounds.Bottom - num4 - 8);
		num5 = Math.Clamp(num5, minX, maxX);
		y = Math.Clamp(y, minY, maxY);
		using GraphicsPath path = DarkTheme.CreateRoundedRect(new RectangleF(num5, y, num3, num4), (float)num4 / 2f);
		using SolidBrush brush = new SolidBrush(accent ? Color.FromArgb(240, 26, 32, 46) : Color.FromArgb(232, 18, 22, 30));
		using Pen pen = new Pen(accent ? DarkTheme.AccentBlue : DarkTheme.Border, 1.4f);
		g.FillPath(brush, path);
		g.DrawPath(pen, path);
		using SolidBrush brush2 = new SolidBrush(Color.White);
		g.DrawString(text, DarkTheme.FontBodyBold, brush2, num5 + num, y + num2);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_screenSnapshot?.Dispose();
			_screenSnapshot = null;
		}
		base.Dispose(disposing);
	}
}
