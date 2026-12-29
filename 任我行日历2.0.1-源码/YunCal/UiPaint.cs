using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace YunCal;

public enum UiButtonStyle
{
	Default,
	Primary,
	Tinted,
	Ghost,
	Danger
}

public enum UiButtonState
{
	Normal,
	Hover,
	Pressed,
	Focus,
	Disabled
}

/// <summary>Apple HIG 风格 WinForms 绘制原语：圆角、渐变、阴影、按钮状态、线性图标。</summary>
public static class UiPaint
{
	public const float RadiusControl = 8f;
	public const float RadiusCard = 11f;
	public const float RadiusPanel = 16f;
	public const float RadiusPill = 99f;
	public const float IconStroke = 1.7f;

	public static Color Alpha(Color c, int a) => Color.FromArgb(a, c);

	public static Color Blend(Color a, Color b, double t)
	{
		t = Math.Max(0.0, Math.Min(1.0, t));
		return Color.FromArgb(
			(int)Math.Round(a.R + (b.R - a.R) * t),
			(int)Math.Round(a.G + (b.G - a.G) * t),
			(int)Math.Round(a.B + (b.B - a.B) * t));
	}

	public static GraphicsPath Rounded(RectangleF r, float rad)
	{
		GraphicsPath path = new GraphicsPath();
		if (r.Width <= 0 || r.Height <= 0)
		{
			return path;
		}
		rad = Math.Max(0f, Math.Min(rad, Math.Min(r.Width, r.Height) / 2f));
		if (rad < 0.5f)
		{
			path.AddRectangle(r);
			return path;
		}
		float d = rad * 2f;
		path.AddArc(r.X, r.Y, d, d, 180f, 90f);
		path.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
		path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
		path.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
		path.CloseFigure();
		return path;
	}

	public static void FillRound(Graphics g, RectangleF r, float rad, Color c)
	{
		if (c.A == 0 || r.Width <= 0 || r.Height <= 0)
		{
			return;
		}
		using (GraphicsPath p = Rounded(r, rad))
		using (SolidBrush b = new SolidBrush(c))
		{
			g.FillPath(b, p);
		}
	}

	public static void StrokeRound(Graphics g, RectangleF r, float rad, Color c, float width = 1f)
	{
		if (c.A == 0 || r.Width <= 0 || r.Height <= 0)
		{
			return;
		}
		using (GraphicsPath p = Rounded(r, rad))
		using (Pen pen = new Pen(c, width))
		{
			g.DrawPath(pen, p);
		}
	}

	public static void FillGradientRound(Graphics g, RectangleF r, float rad, Color top, Color bottom, float angle = 160f)
	{
		if (r.Width <= 0 || r.Height <= 0)
		{
			return;
		}
		using (GraphicsPath p = Rounded(r, rad))
		using (LinearGradientBrush brush = new LinearGradientBrush(r, top, bottom, angle))
		using (SmoothingModeGuard _ = new SmoothingModeGuard(g))
		{
			g.FillPath(brush, p);
		}
	}

	/// <summary>多层柔和投影，用于浮层卡片；开启「减少透明度」时自动省略。</summary>
	public static void DrawShadow(Graphics g, RectangleF r, float rad, float spread = 12f)
	{
		if (UiTheme.ReduceTransparency)
		{
			return;
		}
		UiPalette p = UiTheme.P;
		int baseAlpha = p.Dark ? 16 : 8;
		for (int i = 5; i >= 1; i--)
		{
			float d = spread * i / 5f;
			RectangleF sr = new RectangleF(r.X - d * 0.25f, r.Y + d * 0.08f, r.Width + d * 0.5f, r.Height + d * 0.55f);
			FillRound(g, sr, rad + d * 0.3f, Alpha(Rgb(0, 0, 0), baseAlpha * (6 - i) / 5));
		}
	}

	private static Color Rgb(int r, int g, int b) => Color.FromArgb(r, g, b);

	public static void DrawButton(Graphics g, RectangleF r, string text, UiButtonStyle style, UiButtonState state, Font font)
	{
		UiPalette p = UiTheme.P;
		Color fill = p.Elev;
		Color textColor = p.Label;
		Color border = p.Line;
		bool focus = false;

		switch (style)
		{
			case UiButtonStyle.Primary:
				fill = p.PrimaryFill;
				textColor = p.PrimaryText;
				border = Color.Transparent;
				break;
			case UiButtonStyle.Tinted:
				fill = p.AccentSoft;
				textColor = p.Accent;
				border = Color.Transparent;
				break;
			case UiButtonStyle.Ghost:
				fill = Color.Transparent;
				textColor = p.Label2;
				border = Color.Transparent;
				break;
			case UiButtonStyle.Danger:
				fill = Color.Transparent;
				textColor = p.Red;
				border = Color.Transparent;
				break;
		}

		switch (state)
		{
			case UiButtonState.Hover:
				if (style == UiButtonStyle.Default)
				{
					fill = p.Dark ? Blend(p.Elev, p.Fill2, 0.35) : Blend(p.Elev, p.Group, 0.55);
				}
				else if (style == UiButtonStyle.Primary)
				{
					fill = Blend(p.PrimaryFill, p.Label, p.Dark ? 0.08 : 0.12);
				}
				else
				{
					fill = Blend(fill == Color.Transparent ? (p.Dark ? p.Cell : p.Elev) : fill, p.Fill2, 0.35);
				}
				break;
			case UiButtonState.Pressed:
				if (style == UiButtonStyle.Primary)
				{
					fill = Blend(p.PrimaryFill, Rgb(0, 0, 0), 0.18);
				}
				else
				{
					fill = Blend(p.Dark ? p.Cell : p.Group, p.Fill2, 0.55);
				}
				break;
			case UiButtonState.Focus:
				focus = true;
				break;
			case UiButtonState.Disabled:
				fill = style == UiButtonStyle.Primary ? p.Fill2 : (p.Dark ? p.Elev : p.Group);
				textColor = p.Label3;
				border = Color.Transparent;
				break;
		}

		FillRound(g, r, RadiusControl, fill);
		if (border.A > 0)
		{
			StrokeRound(g, r, RadiusControl, border, 1f);
		}
		if (focus)
		{
			RectangleF fr = r;
			fr.Inflate(-1f, -1f);
			StrokeRound(g, fr, RadiusControl - 1f, p.FocusRing, 2f);
		}
		using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
		using (SolidBrush tb = new SolidBrush(textColor))
		{
			g.DrawString(text ?? "", font ?? new Font(UiFont.Name, 9.5f), tb, r, sf);
		}
	}

	public static void DrawPill(Graphics g, RectangleF r, Color fill, Color? stroke = null)
	{
		FillRound(g, r, RadiusPill, fill);
		if (stroke.HasValue && stroke.Value.A > 0)
		{
			StrokeRound(g, r, RadiusPill, stroke.Value, 1f);
		}
	}

	/// <summary>统一 1.7px 线性图标语言。</summary>
	public static void DrawIcon(Graphics g, string key, RectangleF r, Color c, float width = IconStroke)
	{
		if (r.Width <= 1 || r.Height <= 1 || c.A == 0)
		{
			return;
		}
		float x = r.X, y = r.Y, w = r.Width, h = r.Height;
		float cx = x + w / 2f, cy = y + h / 2f;
		using (Pen pen = new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
		using (SmoothingModeGuard _ = new SmoothingModeGuard(g))
		{
			switch (key)
			{
				case "gear":
				{
					float rad = Math.Min(w, h) * 0.19f;
					g.DrawEllipse(pen, cx - rad, cy - rad, rad * 2, rad * 2);
					for (int i = 0; i < 8; i++)
					{
						double a = i * Math.PI / 4.0;
						g.DrawLine(pen, cx + (float)Math.Cos(a) * rad * 1.55f, cy + (float)Math.Sin(a) * rad * 1.55f,
							cx + (float)Math.Cos(a) * rad * 2.15f, cy + (float)Math.Sin(a) * rad * 2.15f);
					}
					break;
				}
				case "speaker":
				{
					g.DrawLine(pen, x + w * 0.18f, cy - h * 0.12f, x + w * 0.36f, cy - h * 0.12f);
					g.DrawLine(pen, x + w * 0.36f, cy - h * 0.12f, x + w * 0.56f, cy - h * 0.34f);
					g.DrawLine(pen, x + w * 0.56f, cy - h * 0.34f, x + w * 0.56f, cy + h * 0.34f);
					g.DrawLine(pen, x + w * 0.56f, cy + h * 0.34f, x + w * 0.36f, cy + h * 0.12f);
					g.DrawLine(pen, x + w * 0.36f, cy + h * 0.12f, x + w * 0.18f, cy + h * 0.12f);
					g.DrawLine(pen, x + w * 0.18f, cy - h * 0.12f, x + w * 0.18f, cy + h * 0.12f);
					g.DrawArc(pen, x + w * 0.55f, cy - h * 0.24f, w * 0.26f, h * 0.48f, -55f, 110f);
					break;
				}
				case "left":
					g.DrawLines(pen, new PointF[] { new PointF(x + w * 0.64f, y + h * 0.22f), new PointF(x + w * 0.36f, cy), new PointF(x + w * 0.64f, y + h * 0.78f) });
					break;
				case "right":
					g.DrawLines(pen, new PointF[] { new PointF(x + w * 0.36f, y + h * 0.22f), new PointF(x + w * 0.64f, cy), new PointF(x + w * 0.36f, y + h * 0.78f) });
					break;
				case "down":
					g.DrawLines(pen, new PointF[] { new PointF(x + w * 0.25f, y + h * 0.40f), new PointF(cx, y + h * 0.66f), new PointF(x + w * 0.75f, y + h * 0.40f) });
					break;
				case "plus":
					g.DrawLine(pen, cx, y + h * 0.2f, cx, y + h * 0.8f);
					g.DrawLine(pen, x + w * 0.2f, cy, x + w * 0.8f, cy);
					break;
				case "close":
					g.DrawLine(pen, x + w * 0.26f, y + h * 0.26f, x + w * 0.74f, y + h * 0.74f);
					g.DrawLine(pen, x + w * 0.74f, y + h * 0.26f, x + w * 0.26f, y + h * 0.74f);
					break;
				case "check":
					g.DrawLines(pen, new PointF[] { new PointF(x + w * 0.20f, cy), new PointF(x + w * 0.43f, y + h * 0.72f), new PointF(x + w * 0.80f, y + h * 0.28f) });
					break;
				case "bell":
					g.DrawArc(pen, x + w * 0.25f, y + h * 0.16f, w * 0.5f, h * 0.52f, 180f, 180f);
					g.DrawLine(pen, x + w * 0.25f, y + h * 0.42f, x + w * 0.25f, y + h * 0.58f);
					g.DrawLine(pen, x + w * 0.75f, y + h * 0.42f, x + w * 0.75f, y + h * 0.58f);
					g.DrawLine(pen, x + w * 0.18f, y + h * 0.76f, x + w * 0.82f, y + h * 0.76f);
					g.DrawArc(pen, x + w * 0.40f, y + h * 0.66f, w * 0.20f, h * 0.18f, 0f, 180f);
					break;
				case "refresh":
					g.DrawArc(pen, x + w * 0.18f, y + h * 0.18f, w * 0.64f, h * 0.64f, 35f, 285f);
					g.DrawLines(pen, new PointF[] { new PointF(x + w * 0.72f, y + h * 0.12f), new PointF(x + w * 0.82f, y + h * 0.34f), new PointF(x + w * 0.58f, y + h * 0.32f) });
					break;
				case "search":
					g.DrawEllipse(pen, x + w * 0.18f, y + h * 0.16f, w * 0.46f, h * 0.46f);
					g.DrawLine(pen, x + w * 0.56f, y + h * 0.56f, x + w * 0.82f, y + h * 0.82f);
					break;
				case "calendar":
					StrokeRound(g, new RectangleF(x + w * 0.16f, y + h * 0.22f, w * 0.68f, h * 0.62f), 2.5f, c, width);
					g.DrawLine(pen, x + w * 0.16f, y + h * 0.42f, x + w * 0.84f, y + h * 0.42f);
					g.DrawLine(pen, x + w * 0.34f, y + h * 0.12f, x + w * 0.34f, y + h * 0.30f);
					g.DrawLine(pen, x + w * 0.66f, y + h * 0.12f, x + w * 0.66f, y + h * 0.30f);
					break;
				case "clock":
					g.DrawEllipse(pen, x + w * 0.14f, y + h * 0.14f, w * 0.72f, h * 0.72f);
					g.DrawLines(pen, new PointF[] { new PointF(cx, cy - h * 0.24f), new PointF(cx, cy), new PointF(cx + w * 0.20f, cy + h * 0.12f) });
					break;
				case "today":
					g.DrawEllipse(pen, x + w * 0.14f, y + h * 0.14f, w * 0.72f, h * 0.72f);
					g.DrawLine(pen, x + w * 0.14f, cy, x + w * 0.86f, cy);
					g.DrawLine(pen, cx, y + h * 0.14f, cx, y + h * 0.86f);
					break;
				case "todo":
					StrokeRound(g, new RectangleF(x + w * 0.20f, y + h * 0.14f, w * 0.60f, h * 0.72f), 2.5f, c, width);
					g.DrawLines(pen, new PointF[] { new PointF(x + w * 0.32f, y + h * 0.44f), new PointF(x + w * 0.42f, y + h * 0.54f), new PointF(x + w * 0.66f, y + h * 0.32f) });
					break;
				case "more":
					for (int i = 0; i < 3; i++)
					{
						float dx = x + w * (0.26f + i * 0.24f);
						g.DrawEllipse(pen, dx - 1.5f, cy - 1.5f, 3f, 3f);
					}
					break;
				default:
					g.DrawEllipse(pen, x + w * 0.2f, y + h * 0.2f, w * 0.6f, h * 0.6f);
					break;
			}
		}
	}

	private sealed class ButtonInfo
	{
		public UiButtonStyle Style;
		public UiButtonState State = UiButtonState.Normal;
	}

	private static readonly ConditionalWeakTable<Button, ButtonInfo> Styled = new ConditionalWeakTable<Button, ButtonInfo>();

	/// <summary>为原生 Button 附加 Apple 风格状态反馈（Hover / Pressed / Focus / Disabled）。</summary>
	public static void StyleButton(Button b, UiButtonStyle style)
	{
		if (b == null)
		{
			return;
		}
		Styled.Remove(b);
		Styled.Add(b, new ButtonInfo { Style = style });
		b.FlatStyle = FlatStyle.Flat;
		b.Cursor = Cursors.Hand;
		b.MouseEnter -= OnButtonEnter;
		b.MouseEnter += OnButtonEnter;
		b.MouseLeave -= OnButtonLeave;
		b.MouseLeave += OnButtonLeave;
		b.MouseDown -= OnButtonDown;
		b.MouseDown += OnButtonDown;
		b.MouseUp -= OnButtonUp;
		b.MouseUp += OnButtonUp;
		b.GotFocus -= OnButtonEnter;
		b.GotFocus += OnButtonEnter;
		b.LostFocus -= OnButtonLeave;
		b.LostFocus += OnButtonLeave;
		ApplyButtonState(b);
	}

	/// <summary>系统主题切换后刷新所有已样式化按钮。</summary>
	public static void RefreshStyledButtons(Control root)
	{
		if (root == null)
		{
			return;
		}
		if (root is Button b && Styled.TryGetValue(b, out ButtonInfo info))
		{
			ApplyButtonState(b, info);
		}
		foreach (Control c in root.Controls)
		{
			RefreshStyledButtons(c);
		}
	}

	private static void ApplyButtonState(Button b, ButtonInfo? info = null)
	{
		ButtonInfo i;
		if (info != null)
		{
			i = info;
		}
		else if (!Styled.TryGetValue(b, out ButtonInfo? found))
		{
			return;
		}
		else
		{
			i = found;
		}
		UiPalette p = UiTheme.P;
		Color fill = p.Elev;
		Color fg = p.Label;
		Color border = p.Line;
		switch (i.Style)
		{
			case UiButtonStyle.Primary:
				fill = p.PrimaryFill; fg = p.PrimaryText; border = Color.Transparent; break;
			case UiButtonStyle.Tinted:
				fill = p.AccentSoft; fg = p.Accent; border = Color.Transparent; break;
			case UiButtonStyle.Ghost:
				fill = Color.Transparent; fg = p.Label2; border = Color.Transparent; break;
			case UiButtonStyle.Danger:
				fill = Color.Transparent; fg = p.Red; border = Color.Transparent; break;
		}
		if (!b.Enabled)
		{
			fill = i.Style == UiButtonStyle.Primary ? p.Fill2 : (p.Dark ? p.Elev : p.Group);
			fg = p.Label3;
			border = Color.Transparent;
		}
		else if (i.State == UiButtonState.Hover)
		{
			if (i.Style == UiButtonStyle.Primary)
			{
				fill = Blend(p.PrimaryFill, p.Label, p.Dark ? 0.08 : 0.12);
			}
			else if (i.Style == UiButtonStyle.Default)
			{
				fill = Blend(p.Elev, p.Group, 0.55);
			}
			else
			{
				fill = Blend(fill == Color.Transparent ? (p.Dark ? p.Cell : p.Elev) : fill, p.Fill2, 0.35);
			}
		}
		else if (i.State == UiButtonState.Pressed)
		{
			fill = i.Style == UiButtonStyle.Primary
				? Blend(p.PrimaryFill, Color.FromArgb(0, 0, 0), 0.18)
				: Blend(p.Dark ? p.Cell : p.Group, p.Fill2, 0.55);
		}
		// ButtonBase.FlatAppearance.BorderColor 不接受 Transparent，且 Ghost/Danger 按钮需要实色底以获得正确悬停反馈
		if (fill.A == 0)
		{
			fill = b.Parent != null ? b.Parent.BackColor : p.Bg;
			if (fill.A == 0) fill = p.Bg;
		}
		Color borderColor = border.A > 0 ? border : fill;
		b.BackColor = fill;
		b.ForeColor = fg;
		b.FlatAppearance.BorderSize = border.A > 0 ? 1 : 0;
		b.FlatAppearance.BorderColor = borderColor;
		b.FlatAppearance.MouseOverBackColor = fill;
		b.FlatAppearance.MouseDownBackColor = fill;
	}

	private static void OnButtonEnter(object? sender, EventArgs e)
	{
		if (sender is Button b && Styled.TryGetValue(b, out ButtonInfo i) && b.Enabled)
		{
			i.State = UiButtonState.Hover;
			ApplyButtonState(b, i);
		}
	}

	private static void OnButtonLeave(object? sender, EventArgs e)
	{
		if (sender is Button b && Styled.TryGetValue(b, out ButtonInfo i))
		{
			i.State = UiButtonState.Normal;
			ApplyButtonState(b, i);
		}
	}

	private static void OnButtonDown(object? sender, MouseEventArgs e)
	{
		if (sender is Button b && Styled.TryGetValue(b, out ButtonInfo i) && b.Enabled)
		{
			i.State = UiButtonState.Pressed;
			ApplyButtonState(b, i);
		}
	}

	private static void OnButtonUp(object? sender, MouseEventArgs e)
	{
		if (sender is Button b && Styled.TryGetValue(b, out ButtonInfo i) && b.Enabled)
		{
			i.State = UiButtonState.Hover;
			ApplyButtonState(b, i);
		}
	}

	private sealed class SmoothingModeGuard : IDisposable
	{
		private readonly Graphics _g;
		private readonly SmoothingMode _old;

		public SmoothingModeGuard(Graphics g)
		{
			_g = g;
			_old = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
		}

		public void Dispose() => _g.SmoothingMode = _old;
	}
}
