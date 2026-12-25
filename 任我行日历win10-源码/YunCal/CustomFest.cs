using System;

namespace YunCal;

public class CustomFest
{
	public static readonly int[] RemindValues = new int[8] { -1, 0, 1, 2, 3, 7, 15, 30 };

	public string Name { get; set; } = "";

	public bool Lunar { get; set; }

	public int Month { get; set; } = 1;

	public int Day { get; set; } = 1;

	public int Year { get; set; }

	public string Note { get; set; } = "";

	public int Remind { get; set; }

	public string LastFired { get; set; } = "";

	public string DateText
	{
		get
		{
			if (!Lunar)
			{
				return $"{Month}月{Day}日";
			}
			return "农历" + YunCal.Lunar.MonthNames[Math.Clamp(Month, 1, 12) - 1] + "月" + DayName(Day);
		}
	}

	public static string RemindText(int r)
	{
		if (r >= 0)
		{
			if (r != 0)
			{
				return $"提前 {r} 天";
			}
			return "当天提醒";
		}
		return "不提醒";
	}

	public static string DayName(int d)
	{
		return (new string[30]
		{
			"初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
			"十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
			"廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
		})[Math.Clamp(d, 1, 30) - 1];
	}
}
