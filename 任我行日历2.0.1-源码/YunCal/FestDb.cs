using System;
using System.Collections.Generic;
using System.Linq;

namespace YunCal;

public static class FestDb
{
	public static List<CustomFest> Custom = new List<CustomFest>();

	private static readonly (int m, int d, string n)[] CnSolar = new (int, int, string)[34]
	{
		(1, 1, "元旦"),
		(1, 10, "中国人民警察节"),
		(2, 14, "情人节"),
		(3, 3, "全国爱耳日"),
		(3, 5, "学雷锋纪念日"),
		(3, 8, "妇女节"),
		(3, 12, "植树节"),
		(3, 15, "消费者权益日"),
		(4, 15, "全民国家安全教育日"),
		(4, 24, "中国航天日"),
		(5, 1, "劳动节"),
		(5, 4, "青年节"),
		(5, 12, "护士节"),
		(5, 12, "防灾减灾日"),
		(6, 1, "儿童节"),
		(7, 1, "建党节"),
		(7, 1, "香港回归纪念日"),
		(7, 7, "七七事变纪念日"),
		(7, 11, "中国航海日"),
		(8, 1, "建军节"),
		(8, 8, "全民健身日"),
		(8, 19, "中国医师节"),
		(9, 3, "抗战胜利纪念日"),
		(9, 10, "教师节"),
		(9, 18, "九一八纪念日"),
		(9, 30, "烈士纪念日"),
		(10, 1, "国庆节"),
		(11, 8, "记者节"),
		(11, 9, "消防宣传日"),
		(12, 4, "国家宪法日"),
		(12, 13, "国家公祭日"),
		(12, 20, "澳门回归纪念日"),
		(12, 24, "平安夜"),
		(12, 25, "圣诞节")
	};

	private static readonly (int m, int d, string n)[] WorldSolar = new (int, int, string)[48]
	{
		(1, 27, "国际大屠杀纪念日"),
		(2, 2, "世界湿地日"),
		(2, 4, "世界癌症日"),
		(2, 21, "国际母语日"),
		(3, 3, "世界野生动植物日"),
		(3, 14, "圆周率日"),
		(3, 21, "世界睡眠日"),
		(3, 22, "世界水日"),
		(3, 23, "世界气象日"),
		(3, 24, "世界防治结核病日"),
		(4, 1, "愚人节"),
		(4, 2, "世界自闭症日"),
		(4, 7, "世界卫生日"),
		(4, 22, "世界地球日"),
		(4, 23, "世界读书日"),
		(4, 26, "世界知识产权日"),
		(5, 8, "世界红十字日"),
		(5, 17, "世界电信日"),
		(5, 18, "国际博物馆日"),
		(5, 20, "世界计量日"),
		(5, 31, "世界无烟日"),
		(6, 5, "世界环境日"),
		(6, 8, "世界海洋日"),
		(6, 14, "世界献血日"),
		(6, 23, "国际奥林匹克日"),
		(6, 26, "国际禁毒日"),
		(7, 11, "世界人口日"),
		(8, 12, "国际青年日"),
		(9, 8, "国际扫盲日"),
		(9, 16, "国际臭氧层保护日"),
		(9, 21, "国际和平日"),
		(9, 27, "世界旅游日"),
		(10, 1, "国际老年人日"),
		(10, 4, "世界动物日"),
		(10, 5, "世界教师日"),
		(10, 9, "世界邮政日"),
		(10, 10, "世界精神卫生日"),
		(10, 16, "世界粮食日"),
		(10, 24, "联合国日"),
		(10, 31, "万圣夜"),
		(11, 1, "万圣节"),
		(11, 14, "世界糖尿病日"),
		(11, 19, "国际男性节"),
		(11, 21, "世界问候日"),
		(12, 1, "世界艾滋病日"),
		(12, 3, "国际残疾人日"),
		(12, 5, "世界土壤日"),
		(12, 10, "世界人权日")
	};

	private static readonly (int m, int d, string n)[] CnLunar = new (int, int, string)[14]
	{
		(1, 1, "春节"),
		(1, 15, "元宵节"),
		(2, 2, "龙抬头"),
		(3, 3, "上巳节"),
		(5, 5, "端午节"),
		(7, 7, "七夕"),
		(7, 15, "中元节"),
		(8, 15, "中秋节"),
		(9, 9, "重阳节"),
		(10, 1, "寒衣节"),
		(10, 15, "下元节"),
		(12, 8, "腊八节"),
		(12, 23, "小年(北)"),
		(12, 24, "小年(南)")
	};

	private static readonly (int m, int n, DayOfWeek w, string name, bool world)[] WeekRule = new (int, int, DayOfWeek, string, bool)[7]
	{
		(5, 2, DayOfWeek.Sunday, "母亲节", true),
		(5, 3, DayOfWeek.Sunday, "全国助残日", false),
		(6, 3, DayOfWeek.Sunday, "父亲节", true),
		(9, 3, DayOfWeek.Saturday, "全民国防教育日", false),
		(11, 4, DayOfWeek.Thursday, "感恩节", true),
		(1, -1, DayOfWeek.Sunday, "世界防治麻风病日", true),
		(9, -1, DayOfWeek.Sunday, "国际聋人节", true)
	};

	private static DateTime NthWeekday(int y, int m, int n, DayOfWeek w)
	{
		if (n > 0)
		{
			DateTime dateTime = new DateTime(y, m, 1);
			while (dateTime.DayOfWeek != w)
			{
				dateTime = dateTime.AddDays(1.0);
			}
			return dateTime.AddDays(7 * (n - 1));
		}
		DateTime result = new DateTime(y, m, DateTime.DaysInMonth(y, m));
		while (result.DayOfWeek != w)
		{
			result = result.AddDays(-1.0);
		}
		return result;
	}

	public static DateTime Easter(int y)
	{
		int num = y % 19;
		int num2 = y / 100;
		int num3 = y % 100;
		int num4 = num2 / 4;
		int num5 = num2 % 4;
		int num6 = (num2 + 8) / 25;
		int num7 = (num2 - num6 + 1) / 3;
		int num8 = (19 * num + num2 - num4 - num7 + 15) % 30;
		int num9 = num3 / 4;
		int num10 = num3 % 4;
		int num11 = (32 + 2 * num5 + 2 * num9 - num8 - num10) % 7;
		int num12 = (num + 11 * num8 + 22 * num11) / 451;
		int month = (num8 + num11 - 7 * num12 + 114) / 31;
		int day = (num8 + num11 - 7 * num12 + 114) % 31 + 1;
		return new DateTime(y, month, day);
	}

	private static DateTime? LunarToSolar(int solarYear, int lm, int ld)
	{
		int[] array = new int[2]
		{
			solarYear - 1,
			solarYear
		};
		for (int i = 0; i < array.Length; i++)
		{
			DateTime? result = Lunar.SolarOfLunar(array[i], lm, ld);
			if (result.HasValue && result.Value.Year == solarYear)
			{
				return result;
			}
		}
		return null;
	}

	public static List<FestHit> InYear(int y)
	{
		List<FestHit> list = new List<FestHit>();
		if (y < 1902 || y > 2099)
		{
			return list;
		}
		(int, int, string)[] cnSolar = CnSolar;
		for (int i = 0; i < cnSolar.Length; i++)
		{
			var (month, day, name) = cnSolar[i];
			list.Add(new FestHit
			{
				Date = new DateTime(y, month, day),
				Name = name,
				Cat = "中国",
				Type = "公历"
			});
		}
		cnSolar = WorldSolar;
		for (int i = 0; i < cnSolar.Length; i++)
		{
			var (month2, day2, name2) = cnSolar[i];
			list.Add(new FestHit
			{
				Date = new DateTime(y, month2, day2),
				Name = name2,
				Cat = "世界",
				Type = "公历"
			});
		}
		cnSolar = CnLunar;
		DateTime? dateTime;
		for (int i = 0; i < cnSolar.Length; i++)
		{
			(int, int, string) tuple3 = cnSolar[i];
			int item = tuple3.Item1;
			int item2 = tuple3.Item2;
			string item3 = tuple3.Item3;
			dateTime = LunarToSolar(y, item, item2);
			if (dateTime.HasValue)
			{
				DateTime valueOrDefault = dateTime.GetValueOrDefault();
				list.Add(new FestHit
				{
					Date = valueOrDefault,
					Name = item3,
					Cat = "中国",
					Type = "农历"
				});
			}
		}
		dateTime = LunarToSolar(y + 1, 1, 1);
		if (dateTime.HasValue)
		{
			DateTime valueOrDefault2 = dateTime.GetValueOrDefault();
			if (valueOrDefault2.AddDays(-1.0).Year == y)
			{
				list.Add(new FestHit
				{
					Date = valueOrDefault2.AddDays(-1.0),
					Name = "除夕",
					Cat = "中国",
					Type = "农历"
				});
			}
		}
		dateTime = LunarToSolar(y, 1, 1);
		if (dateTime.HasValue)
		{
			DateTime valueOrDefault3 = dateTime.GetValueOrDefault();
			if (valueOrDefault3.AddDays(-1.0).Year == y)
			{
				list.Add(new FestHit
				{
					Date = valueOrDefault3.AddDays(-1.0),
					Name = "除夕",
					Cat = "中国",
					Type = "农历"
				});
			}
		}
		(int, int, DayOfWeek, string, bool)[] weekRule = WeekRule;
		for (int i = 0; i < weekRule.Length; i++)
		{
			var (m, n, w, name3, flag) = weekRule[i];
			list.Add(new FestHit
			{
				Date = NthWeekday(y, m, n, w),
				Name = name3,
				Cat = (flag ? "世界" : "中国"),
				Type = "公历"
			});
		}
		DateTime date = Easter(y);
		list.Add(new FestHit
		{
			Date = date,
			Name = "复活节",
			Cat = "世界",
			Type = "公历"
		});
		DateTime dateTime2 = new DateTime(y, 1, 1);
		while (dateTime2.Year == y)
		{
			string text = Lunar.SolarTerm(dateTime2);
			if (text != null)
			{
				list.Add(new FestHit
				{
					Date = dateTime2,
					Name = text,
					Cat = "中国",
					Type = "节气"
				});
				if (text == "清明")
				{
					list.Add(new FestHit
					{
						Date = dateTime2.AddDays(-1.0),
						Name = "寒食节",
						Cat = "中国",
						Type = "节气"
					});
				}
			}
			dateTime2 = dateTime2.AddDays(1.0);
		}
		foreach (CustomFest item4 in Custom)
		{
			foreach (DateTime item5 in CustomDates(item4, y))
			{
				list.Add(new FestHit
				{
					Date = item5,
					Name = item4.Name,
					Cat = "自定义",
					Type = (item4.Lunar ? "农历" : "公历")
				});
			}
		}
		return (from x in list
			orderby x.Date, (!(x.Cat == "自定义")) ? ((x.Cat == "中国") ? 1 : 2) : 0
			select x).ToList();
	}

	private static IEnumerable<DateTime> CustomDates(CustomFest c, int y)
	{
		if (string.IsNullOrWhiteSpace(c.Name))
		{
			yield break;
		}
		if (!c.Lunar)
		{
			if (c.Month == 2 && c.Day == 29 && !DateTime.IsLeapYear(y))
			{
				yield return new DateTime(y, 2, 28);
			}
			else if (c.Month >= 1 && c.Month <= 12 && c.Day >= 1 && c.Day <= DateTime.DaysInMonth(y, c.Month))
			{
				yield return new DateTime(y, c.Month, c.Day);
			}
			yield break;
		}
		int[] array = new int[2]
		{
			y - 1,
			y
		};
		for (int i = 0; i < array.Length; i++)
		{
			DateTime? dateTime = Life.LunarYearly(array[i], c.Month, c.Day);
			if (dateTime.HasValue && dateTime.Value.Year == y)
			{
				yield return dateTime.Value;
			}
		}
	}

	public static IEnumerable<string> CustomOn(DateTime d)
	{
		d = d.Date;
		CustomFest[] array = Custom.ToArray();
		foreach (CustomFest customFest in array)
		{
			if (string.IsNullOrWhiteSpace(customFest.Name))
			{
				continue;
			}
			bool flag;
			if (!customFest.Lunar)
			{
				flag = (d.Month == customFest.Month && d.Day == customFest.Day) || (customFest.Month == 2 && customFest.Day == 29 && !DateTime.IsLeapYear(d.Year) && d.Month == 2 && d.Day == 28);
			}
			else
			{
				if (!Lunar.InRange(d))
				{
					continue;
				}
				if (Weather.Cfg?.LunarRuleOn ?? false)
				{
					flag = Life.IsLunarYearly(d, customFest.Month, customFest.Day);
				}
				else
				{
					Lunar.LunarDate lunarDate = Lunar.Get(d);
					flag = !lunarDate.Leap && lunarDate.Month == customFest.Month && (lunarDate.Day == customFest.Day || (customFest.Day == 30 && lunarDate.MonthDays == 29 && lunarDate.Day == 29));
				}
			}
			if (flag)
			{
				yield return customFest.Name;
			}
		}
	}

	public static DateTime? NextOf(CustomFest c, DateTime from)
	{
		for (int i = from.Year; i <= from.Year + 1; i++)
		{
			foreach (DateTime item in from x in CustomDates(c, i)
				orderby x
				select x)
			{
				if (item >= from.Date)
				{
					return item;
				}
			}
		}
		return null;
	}

	public static List<(CustomFest f, int days, DateTime date)> DueToday(DateTime today)
	{
		List<(CustomFest, int, DateTime)> list = new List<(CustomFest, int, DateTime)>();
		string text = today.ToString("yyyy-MM-dd");
		foreach (CustomFest item in Custom)
		{
			if (item.Remind < 0 || item.LastFired == text)
			{
				continue;
			}
			DateTime? dateTime = NextOf(item, today);
			if (dateTime.HasValue)
			{
				int days = (dateTime.Value - today.Date).Days;
				if (days == 0 || days == item.Remind)
				{
					list.Add((item, days, dateTime.Value));
				}
			}
		}
		return list;
	}

	public static string RemindSentence(CustomFest c, int days, DateTime date)
	{
		string text = ((c.Year > 0 && date.Year > c.Year) ? $"（{date.Year - c.Year}周年）" : "");
		if (days != 0)
		{
			return $"{days}天后（{date:M月d日}{Lunar.WeekNames[(int)date.DayOfWeek]}）是{c.Name}{text}";
		}
		return "今天是" + c.Name + text;
	}

	public static FestHit Next(string name, DateTime from)
	{
		for (int i = from.Year; i <= from.Year + 1; i++)
		{
			FestHit festHit = InYear(i).FirstOrDefault((FestHit x) => x.Date >= from.Date && x.Name.Contains(name));
			if (festHit != null)
			{
				return festHit;
			}
		}
		return null;
	}
}
