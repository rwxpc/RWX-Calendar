using System;
using System.Globalization;

namespace YunCal;

public static class Calc
{
	public static bool Occurs(int repeat, DateTime start, DateTime d, int lunarMonth, int lunarDay, Func<DateTime, bool> isWorkday, Func<DateTime, int, int, bool> lunarYearly)
	{
		d = d.Date;
		start = start.Date;
		if (d < start)
		{
			return false;
		}
		switch (repeat)
		{
		case 0:
			return d == start;
		case 1:
			return true;
		case 2:
			return d.DayOfWeek == start.DayOfWeek;
		case 3:
		{
			int num = DateTime.DaysInMonth(d.Year, d.Month);
			if (d.Day != start.Day)
			{
				if (start.Day > num)
				{
					return d.Day == num;
				}
				return false;
			}
			return true;
		}
		case 4:
			if (d.Month == start.Month)
			{
				if (d.Day != start.Day)
				{
					if (start.Month == 2 && start.Day == 29 && !DateTime.IsLeapYear(d.Year))
					{
						return d.Day == 28;
					}
					return false;
				}
				return true;
			}
			return false;
		case 5:
			return lunarYearly(d, lunarMonth, lunarDay);
		case 6:
			return isWorkday(d);
		default:
			return false;
		}
	}

	public static DateTime PayDate(int y, int m, int rule, int day, int adjust, Func<DateTime, bool> isWorkday)
	{
		int num = DateTime.DaysInMonth(y, m);
		if (rule == 1)
		{
			DateTime dateTime = new DateTime(y, m, num);
			for (int i = 0; i < 31; i++)
			{
				if (isWorkday(dateTime))
				{
					break;
				}
				dateTime = dateTime.AddDays(-1.0);
			}
			return dateTime;
		}
		DateTime dateTime2 = new DateTime(y, m, (rule == 2) ? num : Math.Clamp(day, 1, num));
		switch (adjust)
		{
		case 1:
		{
			for (int k = 0; k < 31; k++)
			{
				if (isWorkday(dateTime2))
				{
					break;
				}
				dateTime2 = dateTime2.AddDays(-1.0);
			}
			break;
		}
		case 2:
		{
			for (int j = 0; j < 31; j++)
			{
				if (isWorkday(dateTime2))
				{
					break;
				}
				dateTime2 = dateTime2.AddDays(1.0);
			}
			break;
		}
		}
		return dateTime2;
	}

	public static DateTime PayNext(DateTime from, int rule, int day, int adjust, Func<DateTime, bool> isWorkday)
	{
		from = from.Date;
		DateTime dateTime = new DateTime(from.Year, from.Month, 1).AddMonths(-1);
		int num = 0;
		while (num < 4)
		{
			DateTime dateTime2 = PayDate(dateTime.Year, dateTime.Month, rule, day, adjust, isWorkday);
			if (dateTime2 >= from)
			{
				return dateTime2;
			}
			num++;
			dateTime = dateTime.AddMonths(1);
		}
		return PayDate(from.Year, from.Month, rule, day, adjust, isWorkday);
	}

	/// <summary>
	/// 周数算法：
	///  mode=0 ISO 周数（周一为一周起点，跨年周算到多数天所在年）；
	///  mode=1 周日起始（1 月 1 日所在周为第 1 周）；
	///  mode=2 自定义开始日期：以 customStart 作为「第 1 周的第 1 天」，每 7 天一周（跨年连续编号）。
	/// </summary>
	public static int WeekNo(DateTime d, int mode, DateTime? customStart = null)
	{
		if (mode == 2)
		{
			DateTime start = (customStart ?? new DateTime(d.Year, 1, 1)).Date;
			int days = (d.Date - start).Days;
			if (days >= 0)
			{
				return days / 7 + 1;
			}
			// 开始日期之前：按 7 天一周向前回推，编号 ≤ 0（界面显示时按「第 N 周」仍可读）
			return -((-days - 1) / 7);
		}
		if (mode == 0)
		{
			return ISOWeek.GetWeekOfYear(d);
		}
		int dayOfWeek = (int)new DateTime(d.Year, 1, 1).DayOfWeek;
		return (d.DayOfYear - 1 + dayOfWeek) / 7 + 1;
	}

	public static double YearPct(DateTime t)
	{
		DateTime dateTime = new DateTime(t.Year, 1, 1);
		return (t - dateTime).TotalDays / (dateTime.AddYears(1) - dateTime).TotalDays * 100.0;
	}

	public static bool Weekday(DateTime d)
	{
		if (d.DayOfWeek != DayOfWeek.Saturday)
		{
			return d.DayOfWeek != DayOfWeek.Sunday;
		}
		return false;
	}
}
