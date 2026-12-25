using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace YunCal;

public static class Lunar
{
	public struct LunarDate
	{
		public int Year;

		public int Month;

		public int Day;

		public bool Leap;

		public int MonthDays;

		public string MonthText => (Leap ? "闰" : "") + MonthNames[Month - 1] + "月";

		public string DayText => DayNames[Day - 1];

		public override string ToString()
		{
			return MonthText + DayText;
		}
	}

	private static readonly ChineseLunisolarCalendar Cal = new ChineseLunisolarCalendar();

	public static readonly string[] MonthNames = new string[12]
	{
		"正", "二", "三", "四", "五", "六", "七", "八", "九", "十",
		"冬", "腊"
	};

	private static readonly string[] DayNames = new string[30]
	{
		"初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
		"十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
		"廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
	};

	private static readonly string[] Stems = new string[10] { "甲", "乙", "丙", "丁", "戊", "己", "庚", "辛", "壬", "癸" };

	private static readonly string[] Branches = new string[12]
	{
		"子", "丑", "寅", "卯", "辰", "巳", "午", "未", "申", "酉",
		"戌", "亥"
	};

	private static readonly string[] Zodiac = new string[12]
	{
		"鼠", "牛", "虎", "兔", "龙", "蛇", "马", "羊", "猴", "鸡",
		"狗", "猪"
	};

	public static readonly string[] TermNames = new string[24]
	{
		"小寒", "大寒", "立春", "雨水", "惊蛰", "春分", "清明", "谷雨", "立夏", "小满",
		"芒种", "夏至", "小暑", "大暑", "立秋", "处暑", "白露", "秋分", "寒露", "霜降",
		"立冬", "小雪", "大雪", "冬至"
	};

	public static readonly string[] WeekNames = new string[7] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };

	public static readonly string[] WeekNamesLong = new string[7] { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };

	private static string[] _terms;

	private static readonly ConcurrentDictionary<DateTime, LunarDate> GetCache = new ConcurrentDictionary<DateTime, LunarDate>();

	private static readonly Dictionary<(int, int), string> SolarFest = new Dictionary<(int, int), string>
	{
		[(1, 1)] = "元旦",
		[(2, 14)] = "情人节",
		[(3, 8)] = "妇女节",
		[(3, 12)] = "植树节",
		[(4, 1)] = "愚人节",
		[(5, 1)] = "劳动节",
		[(5, 4)] = "青年节",
		[(6, 1)] = "儿童节",
		[(7, 1)] = "建党节",
		[(8, 1)] = "建军节",
		[(9, 10)] = "教师节",
		[(10, 1)] = "国庆节",
		[(12, 24)] = "平安夜",
		[(12, 25)] = "圣诞节"
	};

	private static readonly Dictionary<(int, int), string> LunarFest = new Dictionary<(int, int), string>
	{
		[(1, 1)] = "春节",
		[(1, 15)] = "元宵节",
		[(2, 2)] = "龙抬头",
		[(5, 5)] = "端午节",
		[(7, 7)] = "七夕",
		[(7, 15)] = "中元节",
		[(8, 15)] = "中秋节",
		[(9, 9)] = "重阳节",
		[(12, 8)] = "腊八节",
		[(12, 23)] = "小年"
	};

	private static readonly ConcurrentDictionary<(int, int, int, bool, int), DateTime?> YearlyCache = new ConcurrentDictionary<(int, int, int, bool, int), DateTime?>();

	private static string[] Terms
	{
		get
		{
			if (_terms != null)
			{
				return _terms;
			}
			using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("solarterms.txt");
			using StreamReader streamReader = new StreamReader(stream);
			_terms = (from x in streamReader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries)
				select x.Trim()).ToArray();
			return _terms;
		}
	}

	public static bool InRange(DateTime d)
	{
		if (d >= Cal.MinSupportedDateTime && d <= Cal.MaxSupportedDateTime && d.Year >= 1901)
		{
			return d.Year <= 2100;
		}
		return false;
	}

	public static LunarDate Get(DateTime d)
	{
		d = d.Date;
		if (GetCache.TryGetValue(d, out var value))
		{
			return value;
		}
		if (GetCache.Count > 4000)
		{
			GetCache.Clear();
		}
		return GetCache[d] = GetRaw(d);
	}

	private static LunarDate GetRaw(DateTime d)
	{
		int year = Cal.GetYear(d);
		int month = Cal.GetMonth(d);
		int dayOfMonth = Cal.GetDayOfMonth(d);
		int leapMonth = Cal.GetLeapMonth(year);
		LunarDate result = new LunarDate
		{
			Year = year,
			Day = dayOfMonth,
			MonthDays = Cal.GetDaysInMonth(year, month)
		};
		if (leapMonth > 0 && month == leapMonth)
		{
			result.Month = month - 1;
			result.Leap = true;
		}
		else if (leapMonth > 0 && month > leapMonth)
		{
			result.Month = month - 1;
		}
		else
		{
			result.Month = month;
		}
		return result;
	}

	public static string YearGanZhi(DateTime d)
	{
		int sexagenaryYear = Cal.GetSexagenaryYear(d.Date);
		int num = Cal.GetCelestialStem(sexagenaryYear) - 1;
		int num2 = Cal.GetTerrestrialBranch(sexagenaryYear) - 1;
		return Stems[num] + Branches[num2] + "年";
	}

	public static string ZodiacOf(DateTime d)
	{
		int sexagenaryYear = Cal.GetSexagenaryYear(d.Date);
		return Zodiac[Cal.GetTerrestrialBranch(sexagenaryYear) - 1];
	}

	public static string DayGanZhi(DateTime d)
	{
		int num = (int)(((d.Date - new DateTime(1900, 1, 1)).TotalDays + 10.0) % 60.0);
		if (num < 0)
		{
			num += 60;
		}
		return Stems[num % 10] + Branches[num % 12] + "日";
	}

	public static string SolarTerm(DateTime d)
	{
		if (d.Year < 1901 || d.Year > 2100)
		{
			return null;
		}
		string text = Terms[d.Year - 1901];
		int num = (d.Month - 1) * 2;
		if (text[num] - 65 + 1 == d.Day)
		{
			return TermNames[num];
		}
		if (text[num + 1] - 65 + 1 == d.Day)
		{
			return TermNames[num + 1];
		}
		return null;
	}

	public static List<string> Festivals(DateTime d)
	{
		List<string> list = new List<string>(FestDb.CustomOn(d));
		if (!InRange(d))
		{
			return list;
		}
		LunarDate lunarDate = Get(d);
		if (!lunarDate.Leap && LunarFest.TryGetValue((lunarDate.Month, lunarDate.Day), out string value))
		{
			list.Add(value);
		}
		if (InRange(d.AddDays(1.0)))
		{
			LunarDate lunarDate2 = Get(d.AddDays(1.0));
			if (lunarDate2.Month == 1 && lunarDate2.Day == 1 && !lunarDate2.Leap)
			{
				list.Add("除夕");
			}
		}
		if (SolarFest.TryGetValue((d.Month, d.Day), out string value2))
		{
			list.Add(value2);
		}
		if (d.DayOfWeek == DayOfWeek.Sunday && d.Month == 5 && (d.Day - 1) / 7 == 1)
		{
			list.Add("母亲节");
		}
		if (d.DayOfWeek == DayOfWeek.Sunday && d.Month == 6 && (d.Day - 1) / 7 == 2)
		{
			list.Add("父亲节");
		}
		if (d.DayOfWeek == DayOfWeek.Thursday && d.Month == 11 && (d.Day - 1) / 7 == 3)
		{
			list.Add("感恩节");
		}
		return list;
	}

	public static string CellText(DateTime d, out bool isSpecial)
	{
		isSpecial = false;
		if (!InRange(d))
		{
			return "";
		}
		List<string> list = Festivals(d);
		if (list.Count > 0)
		{
			isSpecial = true;
			return list[0];
		}
		string text = SolarTerm(d);
		if (text != null)
		{
			isSpecial = true;
			return text;
		}
		LunarDate lunarDate = Get(d);
		if (lunarDate.Day != 1)
		{
			return lunarDate.DayText;
		}
		return lunarDate.MonthText;
	}

	public static DateTime? YearlyOf(int ly, int month, int day, bool leapBorn, int leapRule, int rule30)
	{
		(int, int, int, bool, int) key = (ly, month, day, leapBorn && leapRule == 1, rule30);
		if (YearlyCache.TryGetValue(key, out var value))
		{
			return value;
		}
		DateTime? dateTime = null;
		try
		{
			if (month >= 1 && month <= 12 && day >= 1 && day <= 30)
			{
				int leapMonth = Cal.GetLeapMonth(ly);
				int month2 = ((leapMonth > 0 && month >= leapMonth) ? (month + 1) : month);
				if (leapBorn && leapRule == 1 && leapMonth == month + 1)
				{
					month2 = leapMonth;
				}
				int daysInMonth = Cal.GetDaysInMonth(ly, month2);
				if (day <= daysInMonth)
				{
					dateTime = Cal.ToDateTime(ly, month2, day, 0, 0, 0, 0);
				}
				else
				{
					DateTime dateTime2 = Cal.ToDateTime(ly, month2, daysInMonth, 0, 0, 0, 0);
					dateTime = ((rule30 == 1) ? dateTime2.AddDays(1.0) : dateTime2);
				}
			}
		}
		catch
		{
			dateTime = null;
		}
		if (YearlyCache.Count > 20000)
		{
			YearlyCache.Clear();
		}
		YearlyCache[key] = dateTime;
		return dateTime;
	}

	public static DateTime? SolarOfLunar(int lunarYear, int month, int day)
	{
		try
		{
			int leapMonth = Cal.GetLeapMonth(lunarYear);
			int month2 = ((leapMonth > 0 && month >= leapMonth) ? (month + 1) : month);
			int daysInMonth = Cal.GetDaysInMonth(lunarYear, month2);
			return Cal.ToDateTime(lunarYear, month2, Math.Min(day, daysInMonth), 0, 0, 0, 0);
		}
		catch
		{
			return null;
		}
	}
}
