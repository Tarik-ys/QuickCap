using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Native;
using QuickCap.Services;

namespace QuickCap.UI;

public sealed class RecordingHudForm : Form
{
	private readonly Timer _uiTimer;

	private readonly Func<TimeSpan> _elapsedProvider;

	private readonly Panel _statusStrip;

	private readonly Label _timerLabel;

	private readonly Label _remainingLabel;

	private readonly Func<TimeSpan?>? _remainingProvider;

	private readonly ModernButton _pauseBtn;

	private readonly ModernButton _micBtn;

	private readonly ModernButton _drawBtn;

	private readonly ModernButton _keysBtn;

	private readonly ModernButton _stopBtn;

	private readonly ToolTip _toolTip;

	private RecordingState _state = RecordingState.Recording;

	private bool _micMuted;

	private bool _annotationActive;

	private bool _keystrokeActive;

	private bool _pulseOn = true;

	private int _lastDisplayedSeconds = -1;

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 134217864;
			return createParams;
		}
	}

	protected override bool ShowWithoutActivation => true;

	public event Action? PauseResumeClicked;

	public event Action? MicMuteClicked;

	public event Action? AnnotationClicked;

	public event Action? KeystrokeClicked;

	public event Action? StopClicked;

	public RecordingHudForm(Func<TimeSpan> elapsedProvider, bool initialMicMuted, bool annotationActive, bool keystrokeActive, Func<TimeSpan?>? remainingProvider = null)
	{
		_elapsedProvider = elapsedProvider;
		_remainingProvider = remainingProvider;
		_micMuted = initialMicMuted;
		_annotationActive = annotationActive;
		_keystrokeActive = keystrokeActive;
		SuspendLayout();
		AutoScaleDimensions = new SizeF(96f, 96f);
		AutoScaleMode = AutoScaleMode.Dpi;
		FormBorderStyle = FormBorderStyle.None;
		StartPosition = FormStartPosition.Manual;
		TopMost = true;
		ShowInTaskbar = false;
		DoubleBuffered = true;
		BackColor = Color.FromArgb(20, 23, 30);
		Size = new Size(376, 48);
		Rectangle rectangle = DarkTheme.GetActiveWorkingArea();
		Location = new Point(rectangle.Left + (rectangle.Width - Width) / 2, rectangle.Top + 16);
		_toolTip = new ToolTip
		{
			InitialDelay = 200
		};
		_statusStrip = new Panel
		{
			Size = new Size(34, 48),
			Location = new Point(8, 0),
			BackColor = Color.Transparent,
			Cursor = Cursors.SizeAll
		};
		_statusStrip.Paint += OnStatusStripPaint;
		_statusStrip.MouseDown += OnDragMouseDown;
		_timerLabel = new Label
		{
			Text = "00:00:00",
			ForeColor = DarkTheme.TextPrimary,
			Font = DarkTheme.FontMonoTimer,
			AutoSize = false,
			Size = new Size(78, 48),
			Location = new Point(42, 0),
			TextAlign = ContentAlignment.MiddleLeft,
			Cursor = Cursors.SizeAll
		};
		_timerLabel.MouseDown += OnDragMouseDown;
		_remainingLabel = new Label
		{
			Text = string.Empty,
			ForeColor = DarkTheme.TextMuted,
			Font = DarkTheme.FontSmall,
			AutoSize = false,
			Size = new Size(78, 14),
			Location = new Point(42, 33),
			TextAlign = ContentAlignment.TopLeft,
			Visible = false,
			Cursor = Cursors.SizeAll
		};
		_remainingLabel.MouseDown += OnDragMouseDown;
		int num = 128;
		_pauseBtn = CreateHudIconButton(VectorIcon.Pause, LocalizationService.T("hud.pause_resume"), num);
		_pauseBtn.Click += (object? _, EventArgs _) =>
		{
			PauseResumeClicked?.Invoke();
		};
		num += 46;
		_micBtn = CreateHudIconButton(VectorIcon.Mic, LocalizationService.T("hud.toggle_mic"), num);
		_micBtn.Click += (object? _, EventArgs _) =>
		{
			MicMuteClicked?.Invoke();
		};
		num += 46;
		_drawBtn = CreateHudIconButton(VectorIcon.Pen, LocalizationService.T("hud.annotation"), num);
		_drawBtn.Click += (object? _, EventArgs _) =>
		{
			AnnotationClicked?.Invoke();
		};
		num += 46;
		_keysBtn = CreateHudIconButton(VectorIcon.Keyboard, LocalizationService.T("hud.keystroke"), num);
		_keysBtn.Click += (object? _, EventArgs _) =>
		{
			KeystrokeClicked?.Invoke();
		};
		num += 50;
		_stopBtn = new ModernButton
		{
			Icon = VectorIcon.Stop,
			IconSize = 15,
			Location = new Point(num, 7),
			Size = new Size(46, 34),
			CornerRadius = 10f,
			FillColor = DarkTheme.AccentRed,
			HoverColor = DarkTheme.AccentRedHover,
			BorderColor = DarkTheme.Blend(DarkTheme.AccentRed, Color.White, 0.2f),
			ForeColor = Color.White,
			TabStop = false
		};
		_toolTip.SetToolTip(_stopBtn, LocalizationService.T("hud.stop"));
		_stopBtn.Click += (object? _, EventArgs _) =>
		{
			StopClicked?.Invoke();
		};
		Controls.AddRange(new Control[8] { _remainingLabel, _statusStrip, _timerLabel, _pauseBtn, _micBtn, _drawBtn, _keysBtn, _stopBtn });
		ResumeLayout(performLayout: true);
		MouseDown += OnDragMouseDown;
		ApplyButtonVisuals();
		_uiTimer = new Timer
		{
			Interval = 500
		};
		_uiTimer.Tick += OnTimerTick;
		_uiTimer.Start();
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

	private ModernButton CreateHudIconButton(VectorIcon icon, string tooltip, int x)
	{
		ModernButton modernButton = new ModernButton
		{
			Icon = icon,
			IconSize = 17,
			Location = new Point(x, 7),
			Size = new Size(40, 34),
			CornerRadius = 10f,
			FillColor = DarkTheme.BgElevated,
			HoverColor = DarkTheme.BgHover,
			BorderColor = DarkTheme.BorderSubtle,
			ForeColor = DarkTheme.TextPrimary,
			TabStop = false
		};
		_toolTip.SetToolTip(modernButton, tooltip);
		return modernButton;
	}

	private void OnDragMouseDown(object? sender, MouseEventArgs e)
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

	private void OnStatusStripPaint(object? sender, PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		float scale = DarkTheme.DpiScale(this);
		using (SolidBrush brush = new SolidBrush(DarkTheme.TextMuted))
		{
			for (int i = 0; i < 3; i++)
			{
				graphics.FillEllipse(brush, 2f * scale, (16f + i * 6f) * scale, 3f * scale, 3f * scale);
				graphics.FillEllipse(brush, 7f * scale, (16f + i * 6f) * scale, 3f * scale, 3f * scale);
			}
		}
		Color color = _state switch
		{
			RecordingState.Paused => DarkTheme.AccentAmber, 
			RecordingState.Recording => _pulseOn ? DarkTheme.AccentRed : Color.FromArgb(145, 45, 52), 
			_ => DarkTheme.TextSecondary, 
		};
		if (_state == RecordingState.Recording && _pulseOn)
		{
			using SolidBrush brush2 = new SolidBrush(Color.FromArgb(65, DarkTheme.AccentRed));
			graphics.FillEllipse(brush2, 16f * scale, 16f * scale, 16f * scale, 16f * scale);
		}
		using SolidBrush brush3 = new SolidBrush(color);
		graphics.FillEllipse(brush3, 19f * scale, 19f * scale, 10f * scale, 10f * scale);
	}

	private void OnTimerTick(object? sender, EventArgs e)
	{
		TimeSpan timeSpan = _elapsedProvider();
		int totalSeconds = (int)timeSpan.TotalSeconds;
		if (totalSeconds != _lastDisplayedSeconds)
		{
			_lastDisplayedSeconds = totalSeconds;
			_timerLabel.Text = $"{(int)timeSpan.TotalHours:D2}:{timeSpan.Minutes:D2}:{timeSpan.Seconds:D2}";
		}
		UpdateRemainingReadout();
		if (_state == RecordingState.Recording)
		{
			_pulseOn = !_pulseOn;
			_statusStrip.Invalidate();
		}
	}

	private void UpdateRemainingReadout()
	{
		TimeSpan? remaining = _remainingProvider?.Invoke();
		if (!remaining.HasValue)
		{
			if (_remainingLabel.Visible)
			{
				_remainingLabel.Visible = false;
				_timerLabel.Height = 48;
			}
			return;
		}
		if (!_remainingLabel.Visible)
		{
			_timerLabel.Height = 34;
			_remainingLabel.Visible = true;
		}
		_remainingLabel.Text = LocalizationService.T("hud.remaining", RecordingTimerService.FormatRemaining(remaining.Value));
	}

	public void UpdateState(RecordingState state)
	{
		if (IsDisposed)
		{
			return;
		}
		if (InvokeRequired)
		{
			if (IsHandleCreated)
			{
				try
				{
					BeginInvoke(() => UpdateState(state));
				}
				catch
				{
				}
			}
		}
		else
		{
			_state = state;
			ApplyButtonVisuals();
			_statusStrip.Invalidate();
		}
	}

	public void UpdateMicMuted(bool muted)
	{
		if (IsDisposed)
		{
			return;
		}
		if (InvokeRequired)
		{
			if (IsHandleCreated)
			{
				try
				{
					BeginInvoke(() => UpdateMicMuted(muted));
				}
				catch
				{
				}
			}
		}
		else
		{
			_micMuted = muted;
			ApplyButtonVisuals();
		}
	}

	public void UpdateToolToggles(bool annotationActive, bool keystrokeActive)
	{
		if (IsDisposed)
		{
			return;
		}
		if (InvokeRequired)
		{
			if (IsHandleCreated)
			{
				try
				{
					BeginInvoke(() => UpdateToolToggles(annotationActive, keystrokeActive));
				}
				catch
				{
				}
			}
		}
		else
		{
			_annotationActive = annotationActive;
			_keystrokeActive = keystrokeActive;
			ApplyButtonVisuals();
		}
	}

	private void ApplyButtonVisuals()
	{
		bool flag = _state == RecordingState.Paused;
		_pauseBtn.Icon = (flag ? VectorIcon.Play : VectorIcon.Pause);
		_pauseBtn.FillColor = (flag ? DarkTheme.AccentAmber : DarkTheme.BgElevated);
		_pauseBtn.HoverColor = (flag ? DarkTheme.Blend(DarkTheme.AccentAmber, Color.White, 0.15f) : DarkTheme.BgHover);
		_pauseBtn.ForeColor = (flag ? Color.FromArgb(20, 22, 28) : DarkTheme.TextPrimary);
		_pauseBtn.Invalidate();
		_micBtn.Icon = (_micMuted ? VectorIcon.MicMuted : VectorIcon.Mic);
		_micBtn.FillColor = (_micMuted ? Color.FromArgb(80, 32, 38) : DarkTheme.BgElevated);
		_micBtn.HoverColor = (_micMuted ? Color.FromArgb(100, 38, 46) : DarkTheme.BgHover);
		_micBtn.BorderColor = (_micMuted ? DarkTheme.AccentRed : DarkTheme.BorderSubtle);
		_micBtn.Invalidate();
		_drawBtn.FillColor = (_annotationActive ? DarkTheme.AccentBlue : DarkTheme.BgElevated);
		_drawBtn.HoverColor = (_annotationActive ? DarkTheme.AccentBlueHover : DarkTheme.BgHover);
		_drawBtn.Invalidate();
		_keysBtn.FillColor = (_keystrokeActive ? DarkTheme.AccentBlue : DarkTheme.BgElevated);
		_keysBtn.HoverColor = (_keystrokeActive ? DarkTheme.AccentBlueHover : DarkTheme.BgHover);
		_keysBtn.Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		using Pen pen = new Pen(DarkTheme.Border, 1.2f);
		graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
		int sepX = DarkTheme.ScaleInt(this, 120);
		int sepY = DarkTheme.ScaleInt(this, 11);
		using Pen pen2 = new Pen(DarkTheme.BorderSubtle, 1f);
		graphics.DrawLine(pen2, sepX, sepY, sepX, Height - sepY);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_uiTimer.Stop();
			_uiTimer.Dispose();
			_toolTip.Dispose();
		}
		base.Dispose(disposing);
	}
}
