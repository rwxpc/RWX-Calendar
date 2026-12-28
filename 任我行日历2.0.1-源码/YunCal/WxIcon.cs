using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace YunCal;

public static class WxIcon
{
	public static bool Animate = true;

	public static float T
	{
		get
		{
			if (!Animate)
			{
				return float.NaN;
			}
			return Now;
		}
	}

	public static float Now => (float)((double)(Environment.TickCount64 % 3600000) / 1000.0);

	public static void Draw(Graphics g, RectangleF r, WxKind kind, bool night, float t = float.NaN)
	{
		bool flag = !float.IsNaN(t);
		if (!flag)
		{
			t = 0f;
		}
		SmoothingMode smoothingMode = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		float num = Math.Min(r.Width, r.Height);
		PointF c = new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f);
		float num2 = (flag ? ((float)Math.Sin((double)t * 1.3) * num * 0.035f) : 0f);
		int num4;
		int num5;
		switch (kind)
		{
		case WxKind.Sunny:
			if (night)
			{
				Moon(g, c, num * 0.34f, t, flag);
				Star(g, c.X + num * 0.3f, c.Y - num * 0.3f, num * 0.07f, t, 0f);
				Star(g, c.X - num * 0.32f, c.Y + num * 0.22f, num * 0.05f, t, 1.7f);
			}
			else
			{
				Sun(g, c, num * 0.25f, t, flag);
			}
			break;
		case WxKind.PartlyCloudy:
			if (night)
			{
				Moon(g, new PointF(c.X + num * 0.14f, c.Y - num * 0.14f), num * 0.24f, t, flag);
			}
			else
			{
				Sun(g, new PointF(c.X + num * 0.14f, c.Y - num * 0.14f), num * 0.18f, t, flag);
			}
			Cloud(g, c.X - num * 0.04f + num2, c.Y + num * 0.1f, num * 0.8f, Color.FromArgb(255, 255, 255), Color.FromArgb(205, 218, 235));
			break;
		case WxKind.Cloudy:
			Cloud(g, c.X + num * 0.12f - num2, c.Y - num * 0.12f, num * 0.6f, Color.FromArgb(200, 210, 222), Color.FromArgb(150, 163, 180));
			Cloud(g, c.X - num * 0.02f + num2, c.Y + num * 0.05f, num * 0.85f, Color.FromArgb(255, 255, 255), Color.FromArgb(200, 212, 228));
			break;
		case WxKind.Fog:
		{
			Cloud(g, c.X + num2, c.Y - num * 0.12f, num * 0.8f, Color.FromArgb(240, 243, 247), Color.FromArgb(196, 205, 216));
			for (int k = 0; k < 2; k++)
			{
				float num10 = (flag ? ((float)Math.Sin((double)t * 1.6 + (double)k * 2.2) * num * 0.08f) : 0f);
				float num11 = c.Y + num * (0.22f + (float)k * 0.14f);
				using Pen pen2 = new Pen(Color.FromArgb(200, 150, 165, 185), num * 0.065f)
				{
					StartCap = LineCap.Round,
					EndCap = LineCap.Round
				};
				g.DrawLine(pen2, c.X - num * (0.32f - (float)k * 0.1f) + num10, num11, c.X + num * (0.3f + (float)k * 0.06f) + num10, num11);
			}
			break;
		}
		case WxKind.Rain:
			num4 = 3;
			goto IL_040c;
		case WxKind.Drizzle:
			num4 = 2;
			goto IL_040c;
		case WxKind.Snow:
		{
			for (int j = 0; j < 3; j++)
			{
				float num9;
				if (flag)
				{
					num9 = (t * 0.7f + (float)j * 0.33f) % 1f;
				}
				else
				{
					num9 = ((j == 1) ? 0.6f : 0.35f);
				}
				float x = c.X - num * 0.2f + (float)j * num * 0.2f + (flag ? ((float)Math.Sin((double)t * 2.5 + (double)j) * num * 0.04f) : 0f);
				float y = c.Y + num * (0.12f + num9 * 0.32f);
				int alpha2 = (flag ? Math.Clamp((int)(255.0 * Math.Min(1.0, (double)(1f - num9) * 2.5)), 0, 255) : 255);
				Flake(g, x, y, num * 0.075f, Color.FromArgb(alpha2, 90, 170, 245), flag ? (t * 60f + (float)(j * 30)) : 0f);
			}
			Cloud(g, c.X + num2, c.Y - num * 0.12f, num * 0.85f, Color.FromArgb(250, 252, 255), Color.FromArgb(185, 200, 220));
			break;
		}
		case WxKind.Thunder:
			{
				Cloud(g, c.X + num2, c.Y - num * 0.12f, num * 0.85f, Color.FromArgb(150, 160, 180), Color.FromArgb(95, 105, 125));
				float num3 = (flag ? (t % 2.4f) : 0f);
				bool flag2 = !flag || num3 < 0.12f || (num3 > 0.22f && num3 < 0.34f) || num3 > 0.9f;
				int alpha = (flag2 ? 255 : 110);
				PointF[] points = new PointF[6]
				{
					new PointF(c.X + num * 0.02f, c.Y + num * 0.05f),
					new PointF(c.X - num * 0.12f, c.Y + num * 0.27f),
					new PointF(c.X - num * 0.01f, c.Y + num * 0.27f),
					new PointF(c.X - num * 0.08f, c.Y + num * 0.46f),
					new PointF(c.X + num * 0.13f, c.Y + num * 0.2f),
					new PointF(c.X + num * 0.02f, c.Y + num * 0.2f)
				};
				if (flag2 & flag)
				{
					using SolidBrush brush = new SolidBrush(Color.FromArgb(70, 255, 230, 120));
					g.FillEllipse(brush, c.X - num * 0.25f, c.Y + num * 0.02f, num * 0.5f, num * 0.46f);
				}
				using (LinearGradientBrush brush2 = new LinearGradientBrush(new PointF(c.X, c.Y + num * 0.05f), new PointF(c.X, c.Y + num * 0.47f), Color.FromArgb(alpha, 255, 235, 90), Color.FromArgb(alpha, 255, 150, 20)))
				{
					g.FillPolygon(brush2, points);
				}
				break;
			}
			IL_040c:
			num5 = num4;
			using (Pen pen = new Pen(Color.FromArgb(40, 140, 255), num * 0.07f)
			{
				StartCap = LineCap.Round,
				EndCap = LineCap.Round
			})
			{
				for (int i = 0; i < num5; i++)
				{
					float num6 = c.X - num * 0.18f + (float)i * num * ((num5 == 2) ? 0.3f : 0.18f);
					float num7 = (flag ? ((t * ((kind == WxKind.Rain) ? 1.8f : 1.2f) + (float)i * 0.37f) % 1f) : 0.35f);
					float num8 = c.Y + num * (0.12f + num7 * 0.3f);
					int value = (flag ? ((int)(255.0 * Math.Min(1.0, (double)(1f - num7) * 2.2))) : 255);
					pen.Color = Color.FromArgb(Math.Clamp(value, 0, 255), 40, 140, 255);
					g.DrawLine(pen, num6, num8, num6 - num * 0.05f, num8 + num * 0.13f);
				}
			}
			Cloud(g, c.X + num2, c.Y - num * 0.12f, num * 0.85f, Color.FromArgb(235, 240, 247), Color.FromArgb(160, 175, 195));
			break;
		}
		g.SmoothingMode = smoothingMode;
	}

	private static void Sun(Graphics g, PointF c, float r, float t, bool anim)
	{
		float num = (anim ? (t * 25f) : 0f);
		float num2 = (anim ? (1f + (float)Math.Sin((double)t * 2.2) * 0.07f) : 1f);
		using (GraphicsPath graphicsPath = new GraphicsPath())
		{
			float num3 = r * 1.95f * num2;
			graphicsPath.AddEllipse(c.X - num3, c.Y - num3, num3 * 2f, num3 * 2f);
			PathGradientBrush pgb = new PathGradientBrush(graphicsPath);
			pgb.CenterColor = Color.FromArgb(90, 255, 200, 60);
			pgb.SurroundColors = new Color[1] { Color.FromArgb(0, 255, 200, 60) };
			using PathGradientBrush brush = pgb;
			g.FillPath(brush, graphicsPath);
		}
		using (Pen pen = new Pen(Color.FromArgb(255, 170, 20), r * 0.26f)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		})
		{
			for (int i = 0; i < 8; i++)
			{
				double num4 = Math.PI / 4.0 * (double)i + (double)num * Math.PI / 180.0;
				float num5 = r * 1.38f;
				float num6 = r * ((i % 2 == 0) ? 1.85f : 1.7f) * num2;
				g.DrawLine(pen, c.X + (float)Math.Cos(num4) * num5, c.Y + (float)Math.Sin(num4) * num5, c.X + (float)Math.Cos(num4) * num6, c.Y + (float)Math.Sin(num4) * num6);
			}
		}
		using GraphicsPath graphicsPath2 = new GraphicsPath();
		graphicsPath2.AddEllipse(c.X - r, c.Y - r, r * 2f, r * 2f);
		PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath2);
		pathGradientBrush.CenterPoint = new PointF(c.X - r * 0.3f, c.Y - r * 0.3f);
		pathGradientBrush.CenterColor = Color.FromArgb(255, 245, 140);
		pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(255, 160, 20) };
		using PathGradientBrush brush2 = pathGradientBrush;
		g.FillPath(brush2, graphicsPath2);
	}

	private static void Moon(Graphics g, PointF c, float r, float t, bool anim)
	{
		float num = (anim ? (50f + (float)Math.Sin((double)t * 1.5) * 25f) : 50f);
		using (GraphicsPath graphicsPath = new GraphicsPath())
		{
			float num2 = r * 1.6f;
			graphicsPath.AddEllipse(c.X - num2, c.Y - num2, num2 * 2f, num2 * 2f);
			PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
			pathGradientBrush.CenterColor = Color.FromArgb((int)num, 255, 230, 140);
			pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, 255, 230, 140) };
			using PathGradientBrush brush = pathGradientBrush;
			g.FillPath(brush, graphicsPath);
		}
		using GraphicsPath graphicsPath2 = new GraphicsPath();
		graphicsPath2.AddEllipse(c.X - r, c.Y - r, r * 2f, r * 2f);
		using Region region = new Region(graphicsPath2);
		using GraphicsPath graphicsPath3 = new GraphicsPath();
		graphicsPath3.AddEllipse(c.X - r * 0.35f, c.Y - r * 1.25f, r * 2f, r * 2f);
		region.Exclude(graphicsPath3);
		using LinearGradientBrush brush2 = new LinearGradientBrush(new PointF(c.X - r, c.Y - r), new PointF(c.X + r, c.Y + r), Color.FromArgb(255, 240, 150), Color.FromArgb(245, 185, 50));
		g.FillRegion(brush2, region);
	}

	private static void Star(Graphics g, float x, float y, float r, float t, float ph)
	{
		float num = 0.55f + 0.45f * (float)Math.Abs(Math.Sin((double)t * 1.8 + (double)ph));
		r *= num;
		PointF[] array = new PointF[8];
		for (int i = 0; i < 8; i++)
		{
			double num2 = Math.PI / 4.0 * (double)i - Math.PI / 2.0;
			float num3 = ((i % 2 == 0) ? r : (r * 0.32f));
			array[i] = new PointF(x + (float)Math.Cos(num2) * num3, y + (float)Math.Sin(num2) * num3);
		}
		using SolidBrush brush = new SolidBrush(Color.FromArgb((int)(255f * num), 255, 235, 150));
		g.FillPolygon(brush, array);
	}

	private static void Flake(Graphics g, float x, float y, float r, Color col, float rotDeg)
	{
		using Pen pen = new Pen(col, r * 0.35f)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		};
		for (int i = 0; i < 3; i++)
		{
			double num = (double)(rotDeg + (float)(i * 60)) * Math.PI / 180.0;
			float num2 = (float)Math.Cos(num) * r;
			float num3 = (float)Math.Sin(num) * r;
			g.DrawLine(pen, x - num2, y - num3, x + num2, y + num3);
		}
	}

	private static void Cloud(Graphics g, float cx, float cy, float w, Color top, Color bottom)
	{
		float num = w * 0.55f;
		using GraphicsPath graphicsPath = new GraphicsPath();
		graphicsPath.AddEllipse(cx - w * 0.5f, cy - num * 0.1f, w * 0.42f, num * 0.6f);
		graphicsPath.AddEllipse(cx - w * 0.28f, cy - num * 0.55f, w * 0.52f, num * 0.9f);
		graphicsPath.AddEllipse(cx + w * 0.02f, cy - num * 0.3f, w * 0.46f, num * 0.8f);
		graphicsPath.AddRectangle(new RectangleF(cx - w * 0.3f, cy + num * 0.05f, w * 0.6f, num * 0.45f));
		graphicsPath.FillMode = FillMode.Winding;
		using SolidBrush brush = new SolidBrush(Color.FromArgb(45, 0, 0, 0));
		g.TranslateTransform(0f, w * 0.035f);
		g.FillPath(brush, graphicsPath);
		g.TranslateTransform(0f, (0f - w) * 0.035f);
		using LinearGradientBrush brush2 = new LinearGradientBrush(new PointF(cx, cy - num * 0.6f), new PointF(cx, cy + num * 0.55f), top, bottom);
		using (Pen pen = new Pen(Color.FromArgb(120, 120, 135, 155), Math.Max(1.2f, w * 0.06f))
		{
			LineJoin = LineJoin.Round
		})
		{
			g.DrawPath(pen, graphicsPath);
		}
		g.FillPath(brush2, graphicsPath);
	}
}
