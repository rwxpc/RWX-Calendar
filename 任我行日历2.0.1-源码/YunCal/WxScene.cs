using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace YunCal;

public static class WxScene
{
	private static readonly Dictionary<int, Bitmap> _cloudCache = new Dictionary<int, Bitmap>();

	private static float H(int i, int salt)
	{
		int num = i * 374761393 + salt * 668265263;
		int num2 = (num ^ (num >>> 13)) * 1274126177;
		return (float)(uint)((num2 ^ (num2 >>> 16)) & 0xFFFF) / 65535f;
	}

	private static (Color top, Color bottom) Sky(WxKind k, bool night)
	{
		switch (k)
		{
		case WxKind.Sunny:
			if (!night)
			{
				return (top: Color.FromArgb(30, 112, 214), bottom: Color.FromArgb(96, 172, 238));
			}
			return (top: Color.FromArgb(10, 18, 48), bottom: Color.FromArgb(34, 52, 102));
		case WxKind.PartlyCloudy:
			if (!night)
			{
				return (top: Color.FromArgb(48, 118, 200), bottom: Color.FromArgb(122, 170, 220));
			}
			return (top: Color.FromArgb(18, 26, 56), bottom: Color.FromArgb(48, 62, 102));
		case WxKind.Cloudy:
			if (!night)
			{
				return (top: Color.FromArgb(88, 106, 132), bottom: Color.FromArgb(136, 152, 172));
			}
			return (top: Color.FromArgb(32, 38, 54), bottom: Color.FromArgb(62, 70, 90));
		case WxKind.Fog:
			if (!night)
			{
				return (top: Color.FromArgb(108, 118, 132), bottom: Color.FromArgb(150, 158, 168));
			}
			return (top: Color.FromArgb(44, 48, 58), bottom: Color.FromArgb(80, 84, 94));
		case WxKind.Drizzle:
		case WxKind.Rain:
			if (!night)
			{
				return (top: Color.FromArgb(52, 70, 96), bottom: Color.FromArgb(98, 118, 142));
			}
			return (top: Color.FromArgb(20, 28, 44), bottom: Color.FromArgb(46, 58, 80));
		case WxKind.Snow:
			if (!night)
			{
				return (top: Color.FromArgb(84, 112, 156), bottom: Color.FromArgb(146, 168, 200));
			}
			return (top: Color.FromArgb(30, 40, 66), bottom: Color.FromArgb(70, 84, 116));
		case WxKind.Thunder:
			return (top: Color.FromArgb(26, 28, 50), bottom: Color.FromArgb(64, 66, 96));
		default:
			return (top: Color.FromArgb(70, 110, 170), bottom: Color.FromArgb(130, 160, 200));
		}
	}

	public static void Draw(Graphics g, RectangleF r, WxKind k, bool night, double t, Color fadeTo, float scale)
	{
		GraphicsState gstate = g.Save();
		g.SetClip(r);
		var (color, color2) = Sky(k, night);
		using (LinearGradientBrush brush = new LinearGradientBrush(r, color, color2, 90f))
		{
			g.FillRectangle(brush, r);
		}
		switch (k)
		{
		case WxKind.Sunny:
			if (night)
			{
				Stars(g, r, t, 34, scale);
				Moon(g, r, scale);
			}
			else
			{
				Sun(g, r, t, scale, 1f);
			}
			break;
		case WxKind.PartlyCloudy:
			if (night)
			{
				Stars(g, r, t, 18, scale);
				Moon(g, r, scale);
			}
			else
			{
				Sun(g, r, t, scale, 0.8f);
			}
			Clouds(g, r, t, 3, night ? 70 : 150, scale, 0.55f);
			break;
		case WxKind.Cloudy:
			Clouds(g, r, t, 5, night ? 60 : 120, scale, 0.9f);
			break;
		case WxKind.Fog:
			Fog(g, r, t, scale, night);
			break;
		case WxKind.Drizzle:
			Clouds(g, r, t, 4, night ? 50 : 90, scale, 0.7f);
			Rain(g, r, t, 34, scale, 0.7f);
			break;
		case WxKind.Rain:
			Clouds(g, r, t, 5, night ? 45 : 80, scale, 0.8f);
			Rain(g, r, t, 70, scale, 1f);
			break;
		case WxKind.Snow:
			Clouds(g, r, t, 3, night ? 50 : 110, scale, 0.6f);
			Snow(g, r, t, 46, scale);
			break;
		case WxKind.Thunder:
			Clouds(g, r, t, 5, 55, scale, 0.9f);
			Rain(g, r, t, 60, scale, 1.1f);
			Lightning(g, r, t, scale);
			break;
		}
		float num = Math.Min(10f * scale, r.Height / 6f);
		RectangleF rect = new RectangleF(r.X, r.Bottom - num, r.Width, num + 1f);
		using (LinearGradientBrush brush2 = new LinearGradientBrush(new RectangleF(rect.X, rect.Y - 1f, rect.Width, rect.Height + 2f), Color.FromArgb(0, fadeTo), fadeTo, 90f))
		{
			g.FillRectangle(brush2, rect);
		}
		g.Restore(gstate);
	}

	private static void Sun(Graphics g, RectangleF r, double t, float u, float strength)
	{
		float num = r.X + r.Width * 0.66f;
		float num2 = r.Y + 34f * u;
		float num3 = 20f * u;
		float num4 = 1f + 0.06f * (float)Math.Sin(t * 1.3);
		for (int num5 = 4; num5 >= 1; num5--)
		{
			float num6 = num3 * (1f + (float)num5 * 0.65f) * num4;
			using SolidBrush brush = new SolidBrush(Color.FromArgb((int)(22f * strength), 255, 236, 170));
			g.FillEllipse(brush, num - num6, num2 - num6, num6 * 2f, num6 * 2f);
		}
		using (Pen pen = new Pen(Color.FromArgb((int)(90f * strength), 255, 240, 190), 2.4f * u)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		})
		{
			for (int i = 0; i < 12; i++)
			{
				double num7 = t * 0.25 + (double)i * Math.PI / 6.0;
				float num8 = num3 * 1.35f;
				float num9 = num3 * ((i % 2 == 0) ? 2.3f : 1.9f);
				g.DrawLine(pen, num + (float)Math.Cos(num7) * num8, num2 + (float)Math.Sin(num7) * num8, num + (float)Math.Cos(num7) * num9, num2 + (float)Math.Sin(num7) * num9);
			}
		}
		using GraphicsPath graphicsPath = new GraphicsPath();
		graphicsPath.AddEllipse(num - num3, num2 - num3, num3 * 2f, num3 * 2f);
		PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
		pathGradientBrush.CenterColor = Color.FromArgb(255, 255, 250, 220);
		pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(255, 255, 206, 84) };
		using PathGradientBrush brush2 = pathGradientBrush;
		g.FillPath(brush2, graphicsPath);
	}

	private static void Moon(Graphics g, RectangleF r, float u)
	{
		float num = r.X + r.Width * 0.66f;
		float num2 = r.Y + 34f * u;
		float num3 = 15f * u;
		for (int num4 = 3; num4 >= 1; num4--)
		{
			float num5 = num3 * (1f + (float)num4 * 0.6f);
			using SolidBrush brush = new SolidBrush(Color.FromArgb(14, 220, 230, 255));
			g.FillEllipse(brush, num - num5, num2 - num5, num5 * 2f, num5 * 2f);
		}
		using GraphicsPath graphicsPath = new GraphicsPath();
		graphicsPath.AddEllipse(num - num3, num2 - num3, num3 * 2f, num3 * 2f);
		using GraphicsPath graphicsPath2 = new GraphicsPath();
		graphicsPath2.AddEllipse(num - num3 * 0.35f, num2 - num3 * 1.25f, num3 * 2f, num3 * 2f);
		using Region region = new Region(graphicsPath);
		region.Exclude(graphicsPath2);
		using SolidBrush brush2 = new SolidBrush(Color.FromArgb(245, 246, 232, 180));
		g.FillRegion(brush2, region);
	}

	private static void Stars(Graphics g, RectangleF r, double t, int n, float u)
	{
		for (int i = 0; i < n; i++)
		{
			float num = r.X + H(i, 1) * r.Width;
			float num2 = r.Y + H(i, 2) * r.Height * 0.75f;
			float num3 = 0.5f + 0.5f * (float)Math.Sin(t * (1.2 + (double)H(i, 3) * 2.5) + (double)H(i, 4) * 6.28);
			float num4 = (0.8f + H(i, 5) * 1.4f) * u;
			using SolidBrush brush = new SolidBrush(Color.FromArgb((int)(60f + 180f * num3), 255, 255, 240));
			g.FillEllipse(brush, num - num4 / 2f, num2 - num4 / 2f, num4, num4);
		}
	}

	public static void ClearCache()
	{
		foreach (Bitmap value in _cloudCache.Values)
		{
			value.Dispose();
		}
		_cloudCache.Clear();
	}

	private static Bitmap CloudBmp(int w)
	{
		if (_cloudCache.TryGetValue(w, out Bitmap value))
		{
			return value;
		}
		if (_cloudCache.Count > 24)
		{
			foreach (Bitmap value2 in _cloudCache.Values)
			{
				value2.Dispose();
			}
			_cloudCache.Clear();
		}
		int height = (int)Math.Ceiling((float)w * 0.42f) + 2;
		value = new Bitmap(w + 2, height, PixelFormat.Format32bppPArgb);
		using (Graphics graphics = Graphics.FromImage(value))
		{
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			float num = 1f;
			float num2 = 1f;
			float num3 = w;
			float num4 = (float)w * 0.42f;
			using SolidBrush brush = new SolidBrush(Color.White);
			graphics.FillEllipse(brush, num, num2 + num4 * 0.35f, num3 * 0.45f, num4 * 0.65f);
			graphics.FillEllipse(brush, num + num3 * 0.2f, num2, num3 * 0.5f, num4 * 0.9f);
			graphics.FillEllipse(brush, num + num3 * 0.5f, num2 + num4 * 0.2f, num3 * 0.45f, num4 * 0.75f);
			graphics.FillRectangle(brush, num + num3 * 0.2f, num2 + num4 * 0.55f, num3 * 0.6f, num4 * 0.45f - 1f);
		}
		_cloudCache[w] = value;
		return value;
	}

	private static void Cloud(Graphics g, float x, float y, float w, int alpha)
	{
		Bitmap bitmap = CloudBmp(Math.Max(8, (int)w));
		using ImageAttributes imageAttributes = new ImageAttributes();
		imageAttributes.SetColorMatrix(new ColorMatrix
		{
			Matrix33 = (float)alpha / 255f
		});
		g.DrawImage(bitmap, new Rectangle((int)x, (int)y, bitmap.Width, bitmap.Height), 0, 0, bitmap.Width, bitmap.Height, GraphicsUnit.Pixel, imageAttributes);
	}

	private static void Clouds(Graphics g, RectangleF r, double t, int n, int alpha, float u, float cover)
	{
		for (int i = 0; i < n; i++)
		{
			float num = (60f + H(i, 11) * 60f) * u * (0.75f + cover * 0.4f);
			float num2 = (4f + H(i, 12) * 8f) * u;
			float num3 = r.Width + num * 2f;
			float x = r.X - num + (float)(((double)(H(i, 13) * num3) + t * (double)num2) % (double)num3);
			float y = r.Y + (H(i, 14) * 0.5f - 0.1f) * r.Height * (0.4f + cover * 0.6f);
			int value = (int)((float)alpha * 0.55f * (0.6f + 0.4f * H(i, 15)));
			Cloud(g, x, y, num, Math.Clamp(value, 0, 255));
		}
	}

	private static void Fog(Graphics g, RectangleF r, double t, float u, bool night)
	{
		for (int i = 0; i < 7; i++)
		{
			float num = (22f + H(i, 21) * 18f) * u;
			float num2 = r.Y + ((float)i + 0.5f) / 7f * r.Height - num / 2f;
			float num3 = r.Width * (0.8f + H(i, 22) * 0.6f);
			float num4 = (6f + H(i, 23) * 10f) * u * (float)((i % 2 == 0) ? 1 : (-1));
			float num5 = r.Width + num3;
			float num6 = (float)((((double)(H(i, 24) * num5) + t * (double)num4) % (double)num5 + (double)num5) % (double)num5);
			float num7 = r.X - num3 + num6;
			for (int j = 0; j < 4; j++)
			{
				float num8 = num3 * 0.08f * (float)j;
				float num9 = num * 0.12f * (float)j;
				using SolidBrush brush = new SolidBrush(Color.FromArgb(night ? 16 : 22, 235, 238, 242));
				g.FillEllipse(brush, num7 + num8, num2 + num9, num3 - 2f * num8, num - 2f * num9);
			}
		}
	}

	private static void Rain(Graphics g, RectangleF r, double t, int n, float u, float heavy)
	{
		using Pen pen = new Pen(Color.FromArgb((int)(110f * Math.Min(1f, heavy)), 210, 228, 255), 1.3f * u)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		};
		float num = 0.18f;
		for (int i = 0; i < n; i++)
		{
			float num2 = (9f + H(i, 31) * 9f) * u * heavy;
			float num3 = (260f + H(i, 32) * 160f) * u;
			float num4 = r.Height + num2;
			float num5 = r.Y - num2 + (float)(((double)(H(i, 33) * num4) + t * (double)num3) % (double)num4);
			float num6 = r.X + H(i, 34) * (r.Width + 30f * u) - (num5 - r.Y) * num;
			g.DrawLine(pen, num6, num5, num6 - num2 * num, num5 + num2);
		}
	}

	private static void Snow(Graphics g, RectangleF r, double t, int n, float u)
	{
		for (int i = 0; i < n; i++)
		{
			float num = (2.4f + H(i, 41) * 3.6f) * u;
			float num2 = (16f + H(i, 42) * 22f) * u;
			float num3 = r.Height + num;
			float num4 = r.Y - num + (float)(((double)(H(i, 43) * num3) + t * (double)num2) % (double)num3);
			float num5 = r.X + H(i, 44) * r.Width + (float)Math.Sin(t * (0.8 + (double)H(i, 45)) + (double)i) * 7f * u;
			using SolidBrush brush = new SolidBrush(Color.FromArgb((int)(170f + 80f * H(i, 46)), 255, 255, 255));
			g.FillEllipse(brush, num5 - num / 2f, num4 - num / 2f, num, num);
		}
	}

	private static void Lightning(Graphics g, RectangleF r, double t, float u)
	{
		double num = t % 4.6;
		int num2 = (int)(t / 4.6);
		float num3;
		if (num < 0.08)
		{
			num3 = 1f;
		}
		else
		{
			num3 = ((num > 0.16 && num < 0.26) ? 0.7f : 0f);
		}
		if (num3 <= 0f)
		{
			return;
		}
		using (SolidBrush brush = new SolidBrush(Color.FromArgb((int)(70f * num3), 230, 235, 255)))
		{
			g.FillRectangle(brush, r);
		}
		float num4 = r.X + (0.2f + H(num2, 51) * 0.6f) * r.Width;
		float num5 = r.Y + 6f * u;
		List<PointF> list = new List<PointF>
		{
			new PointF(num4, num5)
		};
		for (int i = 0; i < 6; i++)
		{
			num4 += (H(num2 * 7 + i, 52) - 0.5f) * 24f * u;
			num5 += r.Height * 0.11f;
			list.Add(new PointF(num4, num5));
		}
		using Pen pen = new Pen(Color.FromArgb((int)(90f * num3), 190, 200, 255), 5f * u)
		{
			LineJoin = LineJoin.Round
		};
		using Pen pen2 = new Pen(Color.FromArgb((int)(255f * num3), 255, 255, 240), 1.8f * u)
		{
			LineJoin = LineJoin.Round
		};
		g.DrawLines(pen, list.ToArray());
		g.DrawLines(pen2, list.ToArray());
	}
}
