using System;

namespace YunCal;

internal static class ISOWeek
{
	public static int GetWeekOfYear(DateTime d)
	{
		int num = (int)d.DayOfWeek;
		if (num == 0)
		{
			num = 7;
		}
		return (d.Date.AddDays(4 - num).DayOfYear - 1) / 7 + 1;
	}
}
