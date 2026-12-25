using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace YunCal;

public static class MonthPainter
{
	public static Func<DateTime, string> Extra;

	public static void Draw(Graphics g, RectangleF r, int year, int month, Theme T, bool small, bool mondayFirst, bool showLunar = true)
	{
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		float num = (small ? (r.Height * 0.12f) : 34f);
		float num2 = (small ? (r.Height * 0.1f) : 24f);
		using Font font = new Font(UiFont.Name, small ? Math.Max(8f, r.Height * 0.065f) : 15f, FontStyle.Bold, GraphicsUnit.Point);
		using Font font2 = new Font(UiFont.Name, small ? Math.Max(6.5f, r.Height * 0.045f) : 13f, (!small) ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
		using Font font3 = new Font(UiFont.Name, small ? 6f : 8.5f, GraphicsUnit.Point);
		using SolidBrush solidBrush = new SolidBrush(T.Text);
		using SolidBrush solidBrush2 = new SolidBrush(T.Sub);
		using SolidBrush solidBrush3 = new SolidBrush(T.Weekend);
		using SolidBrush solidBrush4 = new SolidBrush(T.Off);
		using SolidBrush solidBrush5 = new SolidBrush(Color.FromArgb(230, 120, 60));
		using SolidBrush brush = new SolidBrush(T.Accent);
		using (new SolidBrush(T.Festival))
		{
			using Font font4 = new Font(UiFont.Name, small ? 5.5f : 7.5f, GraphicsUnit.Point);
			StringFormat format = new StringFormat
			{
				Alignment = StringAlignment.Center,
				LineAlignment = StringAlignment.Center
			};
			g.DrawString($"{year}年{month}月", font, solidBrush, new RectangleF(r.X, r.Y, r.Width, num), format);
			float num3 = r.Width / 7f;
			float num4 = r.Y + num;
			string[] array = ((!mondayFirst) ? new string[7] { "日", "一", "二", "三", "四", "五", "六" } : new string[7] { "一", "二", "三", "四", "五", "六", "日" });
			string s;
			SolidBrush brush2;
			for (int i = 0; i < 7; g.DrawString(s, font3, brush2, new RectangleF(r.X + (float)i * num3, num4, num3, num2), format), i++)
			{
				s = array[i];
				bool num5;
				if (!mondayFirst)
				{
					if (i == 0)
					{
						goto IL_0286;
					}
					num5 = i == 6;
				}
				else
				{
					num5 = i >= 5;
				}
				if (!num5)
				{
					brush2 = solidBrush2;
					continue;
				}
				goto IL_0286;
				IL_0286:
				brush2 = solidBrush3;
			}
			num4 += num2;
			DateTime dateTime = new DateTime(year, month, 1);
			int num6 = (mondayFirst ? ((int)(dateTime.DayOfWeek + 6) % 7) : ((int)dateTime.DayOfWeek));
			int num7 = DateTime.DaysInMonth(year, month);
			int val = (num6 + num7 + 6) / 7;
			float num8 = (r.Bottom - num4) / (float)Math.Max(5, val);
			for (int j = 1; j <= num7; j++)
			{
				DateTime dateTime2 = new DateTime(year, month, j);
				int num9 = num6 + j - 1;
				RectangleF rectangleF = new RectangleF(r.X + (float)(num9 % 7) * num3, num4 + (float)(num9 / 7) * num8, num3, num8);
				Holidays.Info info = Holidays.Get(dateTime2);
				bool flag = dateTime2.DayOfWeek == DayOfWeek.Saturday || dateTime2.DayOfWeek == DayOfWeek.Sunday;
				if (dateTime2 == DateTime.Today)
				{
					using SolidBrush brush3 = new SolidBrush(Color.FromArgb(50, T.Accent));
					g.FillRectangle(brush3, rectangleF);
				}
				RectangleF layoutRectangle = (small ? rectangleF : new RectangleF(rectangleF.X, rectangleF.Y + 2f, rectangleF.Width, num8 * 0.5f));
				string s2 = j.ToString();
				SolidBrush brush4;
				if (info != null)
				{
					brush4 = (info.OffDay ? solidBrush4 : solidBrush5);
				}
				else
				{
					brush4 = (flag ? solidBrush3 : solidBrush);
				}
				g.DrawString(s2, font2, brush4, layoutRectangle, format);
				if (info != null)
				{
					RectangleF layoutRectangle2 = new RectangleF(rectangleF.Right - (small ? (num3 * 0.42f) : 18f), rectangleF.Y + 1f, small ? (num3 * 0.42f) : 17f, small ? (num8 * 0.45f) : 15f);
					g.DrawString(info.OffDay ? "休" : "班", font4, info.OffDay ? solidBrush4 : solidBrush5, layoutRectangle2, format);
				}
				if (!small)
				{
					string text = "";
					if (showLunar && Lunar.InRange(dateTime2))
					{
						text = Lunar.CellText(dateTime2, out var _);
					}
					string text2 = Extra?.Invoke(dateTime2);
					if (!string.IsNullOrEmpty(text2))
					{
						text = text2 + " " + text;
					}
					g.DrawString(text, font3, solidBrush2, new RectangleF(rectangleF.X, rectangleF.Y + num8 * 0.52f, rectangleF.Width, num8 * 0.3f), format);
					if (EventStore.Any(dateTime2))
					{
						g.FillEllipse(brush, rectangleF.X + rectangleF.Width / 2f - 2.5f, rectangleF.Bottom - 8f, 5f, 5f);
					}
				}
				else if (EventStore.Any(dateTime2))
				{
					g.FillEllipse(brush, rectangleF.X + rectangleF.Width / 2f - 1.5f, rectangleF.Bottom - 3.5f, 3f, 3f);
				}
			}
		}
	}
}
