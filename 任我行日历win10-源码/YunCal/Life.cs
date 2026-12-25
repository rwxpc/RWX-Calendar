using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YunCal;

public static class Life
{
	public static readonly (int months, string name)[] Vaccines = new (int, string)[13]
	{
		(0, "乙肝疫苗第1剂、卡介苗"),
		(1, "乙肝疫苗第2剂"),
		(2, "脊灰灭活疫苗第1剂、百白破疫苗第1剂"),
		(3, "脊灰灭活疫苗第2剂"),
		(4, "脊灰减毒活疫苗第3剂、百白破疫苗第2剂"),
		(6, "乙肝疫苗第3剂、百白破疫苗第3剂、A群流脑多糖疫苗第1剂"),
		(8, "麻腮风疫苗第1剂、乙脑减毒活疫苗第1剂"),
		(9, "A群流脑多糖疫苗第2剂"),
		(18, "百白破疫苗第4剂、麻腮风疫苗第2剂、甲肝疫苗"),
		(24, "乙脑减毒活疫苗第2剂"),
		(36, "A群C群流脑多糖疫苗第1剂"),
		(48, "脊灰减毒活疫苗第4剂"),
		(72, "百白破疫苗第5剂、A群C群流脑多糖疫苗第2剂")
	};

	public const string VaccineSource = "国家免疫规划疫苗儿童免疫程序（2026 年版）。各地可能另有安排（如乙脑、甲肝选灭活疫苗时剂次不同），仅供参考，以接种门诊安排为准。";

	public static readonly (int from, int to, string name)[] Checkups = new (int, int, string)[9]
	{
		(6, 13, "首次产检、建档"),
		(11, 13, "NT 检查（11～13⁺⁶ 周）"),
		(14, 19, "唐氏筛查 / 无创 DNA"),
		(20, 24, "系统超声（大排畸）"),
		(24, 28, "糖耐量试验（OGTT）"),
		(28, 31, "产检（每 2～4 周一次）"),
		(32, 36, "产检（每 2 周一次）、胎心监护"),
		(35, 37, "B 族链球菌筛查"),
		(37, 41, "产检（每周一次）")
	};

	public const string CheckupSource = "常规时间表参考中华医学会《孕前和孕期保健指南》，仅供参考，以医生安排为准。";

	public const string DefaultFormats = "yyyy-MM-dd\nyyyy/M/d\nyyyy年M月d日\nyyyy年M月d日 {星期}\n农历{农历}\n{农历年}{农历}\n{干支}\nyyyyMMdd";

	private static readonly Regex Tok = new Regex("\\{([^{}]+)\\}");

	private static AppSettings S => Weather.Cfg;

	public static bool IsWorkday(DateTime d)
	{
		Holidays.Info info = Holidays.Get(d);
		if (!(info != null))
		{
			if (d.DayOfWeek != DayOfWeek.Saturday)
			{
				return d.DayOfWeek != DayOfWeek.Sunday;
			}
			return false;
		}
		return !info.OffDay;
	}

	public static List<int> Aheads(string s)
	{
		return (from x in (s ?? "").Replace("，", ",").Split(',', ' ', '、')
			select (!int.TryParse(x.Trim(), out var result)) ? (-1) : result into n
			where n >= 0 && n <= 3650
			select n).Distinct().ToList();
	}

	public static string AgeText(DateTime birth, DateTime on)
	{
		if (on < birth)
		{
			return $"还有 {(birth - on).Days} 天出生";
		}
		int num = (on.Year - birth.Year) * 12 + on.Month - birth.Month;
		if (on.Day < birth.Day)
		{
			num--;
		}
		if (num < 0)
		{
			num = 0;
		}
		int days = (on - birth.AddMonths(num)).Days;
		int num2 = (on - birth).Days + 1;
		string text;
		if (num >= 12)
		{
			text = $"{num / 12} 岁" + ((num % 12 > 0) ? $" {num % 12} 个月" : "");
		}
		else
		{
			text = ((num == 0) ? $"{days} 天" : ($"{num} 个月" + ((days > 0) ? $" {days} 天" : "")));
		}
		return text + ((num2 <= 100) ? $"（第 {num2} 天）" : "");
	}

	public static string PregText(DateTime lmp, DateTime on)
	{
		int days = (on - lmp).Days;
		if (days < 0)
		{
			return "";
		}
		int days2 = (lmp.AddDays(280.0) - on).Days;
		string text = $"孕 {days / 7} 周";
		string obj = ((days % 7 > 0) ? $" {days % 7} 天" : "");
		string? text2;
		if (days2 > 0)
		{
			text2 = $"，距预产期 {days2} 天";
		}
		else
		{
			text2 = ((days2 == 0) ? "，今天是预产期" : $"，已过预产期 {-days2} 天");
		}
		return text + obj + text2;
	}

	public static string BabyLine(BabyItem b, DateTime on)
	{
		DateTime? day = b.Day0;
		if (day.HasValue)
		{
			DateTime valueOrDefault = day.GetValueOrDefault();
			if (b.Kind != 0)
			{
				return b.Name + " " + PregText(valueOrDefault, on);
			}
			return b.Name + " " + AgeText(valueOrDefault, on);
		}
		return "";
	}

	public static List<(string key, string title, string text, string say)> DueOn(AppSettings s, DateTime today)
	{
		List<(string, string, string, string)> list = new List<(string, string, string, string)>();
		string value = today.ToString("yyyy-MM-dd");
		if (s.DocOn)
		{
			foreach (DocItem doc in Plus.D.Docs)
			{
				DateTime? expireDate = doc.ExpireDate;
				if (expireDate.HasValue)
				{
					DateTime valueOrDefault = expireDate.GetValueOrDefault();
					int days = (valueOrDefault - today).Days;
					List<int> list2 = Aheads(string.IsNullOrWhiteSpace(doc.Aheads) ? s.DocAheads : doc.Aheads);
					if (days == 0 || (days > 0 && list2.Contains(days)))
					{
						string text = ((doc.Name.Length > 0) ? doc.Name : doc.Kind);
						list.Add(($"{value}doc{doc.Id}{days}", "\ud83d\udcc4 到期提醒", (days == 0) ? (text + " 今天到期") : $"{text} 还有 {days} 天到期（{valueOrDefault:yyyy年M月d日}）", (days == 0) ? ("到期提醒，" + text + "今天到期。") : $"到期提醒，{text}还有{days}天到期。"));
					}
				}
			}
		}
		if (s.PayOn)
		{
			foreach (PayItem pay in Plus.D.Pays)
			{
				DateTime dateTime = pay.Next(today);
				int days2 = (dateTime - today).Days;
				int num = ((pay.Ahead >= 0) ? pay.Ahead : s.PayAhead);
				if (days2 == 0 || days2 == num)
				{
					string text2 = ((pay.Name.Length > 0) ? pay.Name : (PayItem.KindNames[Math.Clamp(pay.Kind, 0, 2)] + "日"));
					string text3;
					if (pay.Kind != 0)
					{
						text3 = ((pay.Kind == 1) ? "还款" : "");
					}
					else
					{
						text3 = "发薪";
					}
					list.Add(($"{value}pay{pay.Id}{days2}", (pay.Kind == 1) ? "\ud83d\udcb3 还款提醒" : ("\ud83d\udcb0 " + ((text3.Length > 0) ? (text3 + "日") : "提醒")), (days2 == 0) ? ("今天是 " + text2 + ((pay.Note.Length > 0) ? ("：" + pay.Note) : "")) : ($"{text2}：{dateTime:M月d日} {Lunar.WeekNames[(int)dateTime.DayOfWeek]}，还有 {days2} 天" + ((pay.Note.Length > 0) ? ("（" + pay.Note + "）") : "")), (days2 == 0) ? ("今天是" + text2 + "。") : $"{text2}还有{days2}天，是{dateTime.Month}月{dateTime.Day}日。"));
				}
			}
		}
		if (s.BabyOn)
		{
			foreach (BabyItem baby in Plus.D.Babies)
			{
				DateTime? expireDate = baby.Day0;
				if (!expireDate.HasValue)
				{
					continue;
				}
				DateTime valueOrDefault2 = expireDate.GetValueOrDefault();
				if (baby.Kind == 0 && s.BabyVaccine && baby.Vaccine)
				{
					(int, string)[] vaccines = Vaccines;
					for (int i = 0; i < vaccines.Length; i++)
					{
						(int, string) tuple = vaccines[i];
						int item = tuple.Item1;
						string item2 = tuple.Item2;
						DateTime dateTime2 = valueOrDefault2.AddMonths(item);
						int days3 = (dateTime2 - today).Days;
						if (days3 == 0 || days3 == s.BabyAhead)
						{
							string value2;
							if (item != 0)
							{
								value2 = ((item < 24) ? $"{item} 月龄" : $"{item / 12} 周岁");
							}
							else
							{
								value2 = "出生时";
							}
							list.Add(($"{value}vac{baby.Id}{item}{days3}", "\ud83d\udc89 疫苗提醒", $"{baby.Name}{value2}（{dateTime2:M月d日}{((days3 > 0) ? $"，还有 {days3} 天" : "，就是今天")}）：{item2}。仅供参考，以接种门诊安排为准。", $"疫苗提醒，{baby.Name}{value2}{((days3 > 0) ? $"，还有{days3}天" : "")}，按常规时间表该接种{item2.Replace("、", "，")}。具体以接种门诊安排为准。"));
						}
					}
				}
				if (baby.Kind != 1 || !s.BabyCheckup || !baby.Checkup)
				{
					continue;
				}
				(int, int, string)[] checkups = Checkups;
				for (int i = 0; i < checkups.Length; i++)
				{
					(int, int, string) tuple2 = checkups[i];
					int item3 = tuple2.Item1;
					int item4 = tuple2.Item2;
					string item5 = tuple2.Item3;
					int days4 = (valueOrDefault2.AddDays(item3 * 7) - today).Days;
					if (days4 == 0 || days4 == s.BabyAhead)
					{
						list.Add(($"{value}chk{baby.Id}{item3}{item4}{days4}", "\ud83e\udd30 产检提醒", $"{baby.Name}{((days4 > 0) ? $" {days4} 天后" : "今天")}进入孕 {item3}～{item4} 周：{item5}。仅供参考，以医生安排为准。", $"产检提醒，{baby.Name}{((days4 > 0) ? $"{days4}天后" : "今天")}进入孕{item3}到{item4}周，常规安排是{item5}。具体以医生安排为准。"));
					}
				}
			}
		}
		return list;
	}

	public static int WeekNo(AppSettings s, DateTime d)
	{
		return Calc.WeekNo(d, s?.WeekNumMode ?? 0, ParseWeekStart(s?.WeekNumStart));
	}

	/// <summary>解析「自定义周起始日」配置（yyyy-MM-dd）；非法/空返回 null。</summary>
	public static DateTime? ParseWeekStart(string? s)
	{
		if (string.IsNullOrWhiteSpace(s)) return null;
		if (DateTime.TryParseExact(s.Trim(), "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out DateTime dt))
		{
			return dt.Date;
		}
		return null;
	}

	public static double YearPct(DateTime t)
	{
		return Calc.YearPct(t);
	}

	public static string WeekInfo(AppSettings s, DateTime t, bool forDay)
	{
		if (!s.WeekInfoOn)
		{
			return "";
		}
		List<string> list = new List<string>();
		if (s.WeekShowNum)
		{
			list.Add($"第{WeekNo(s, t)}周");
		}
		if (s.ShowDayOfYear)
		{
			list.Add($"第{t.DayOfYear}天");
		}
		if (s.ShowYearPct)
		{
			list.Add($"已过{YearPct(forDay ? t.Date.AddDays(1.0) : t):0.0}%");
		}
		return string.Join(" · ", list);
	}

	public static string Token(string k, DateTime d)
	{
		bool flag = Lunar.InRange(d);
		switch (k)
		{
		case "星期":
			return Lunar.WeekNamesLong[(int)d.DayOfWeek];
		case "周":
			return Lunar.WeekNames[(int)d.DayOfWeek];
		case "农历":
			if (!flag)
			{
				return "";
			}
			return Lunar.Get(d).ToString();
		case "农历年":
			if (!flag)
			{
				return "";
			}
			return Lunar.YearGanZhi(d);
		case "干支":
			if (!flag)
			{
				return "";
			}
			return $"{HuangLi.Get(d).YearGZ} {HuangLi.Get(d).MonthGZ} {HuangLi.Get(d).DayGZ}";
		case "生肖":
			if (!flag)
			{
				return "";
			}
			return Lunar.ZodiacOf(d);
		case "节气":
			return Lunar.SolarTerm(d) ?? "";
		case "周数":
			return WeekNo(S, d).ToString();
		case "第几天":
			return d.DayOfYear.ToString();
		default:
			return "{" + k + "}";
		}
	}

	public static string Format(string fmt, DateTime d)
	{
		StringBuilder stringBuilder = new StringBuilder();
		int num = 0;
		foreach (Match item in Tok.Matches(fmt))
		{
			stringBuilder.Append(Plain(fmt.Substring(num, item.Index - num))).Append(Token(item.Groups[1].Value, d));
			num = item.Index + item.Length;
		}
		stringBuilder.Append(Plain(fmt.Substring(num)));
		return stringBuilder.ToString().Trim();
		string Plain(string p)
		{
			if (p.Length == 0)
			{
				return "";
			}
			try
			{
				return d.ToString((p.Length == 1) ? ("%" + p) : p, CultureInfo.InvariantCulture);
			}
			catch
			{
				return p;
			}
		}
	}

	public static List<string> Formats(AppSettings s)
	{
		return (from x in (string.IsNullOrWhiteSpace(s.CopyFormats) ? "yyyy-MM-dd\nyyyy/M/d\nyyyy年M月d日\nyyyy年M月d日 {星期}\n农历{农历}\n{农历年}{农历}\n{干支}\nyyyyMMdd" : s.CopyFormats).Replace("\r", "").Split('\n')
			select x.Trim() into x
			where x.Length > 0
			select x).Distinct().ToList();
	}

	public static string Preview(AppSettings s, DateTime d)
	{
		List<string> list = new List<string> { $"{d:yyyy年M月d日} {Lunar.WeekNamesLong[(int)d.DayOfWeek]}" + ((s.WeekInfoOn && s.WeekShowNum) ? $"  第{WeekNo(s, d)}周" : "") };
		if (Lunar.InRange(d))
		{
			list.Add($"农历{Lunar.Get(d)}  {Lunar.YearGanZhi(d)}【{Lunar.ZodiacOf(d)}】{Lunar.DayGanZhi(d)}");
		}
		List<string> list2 = Lunar.Festivals(d);
		string text = Lunar.SolarTerm(d);
		if (text != null)
		{
			list2.Add(text);
		}
		Holidays.Info info = Holidays.Get(d);
		if (info != null)
		{
			list2.Add(info.OffDay ? (info.Name + "放假") : (info.Name + "调休上班"));
		}
		if (list2.Count > 0)
		{
			list.Add(string.Join("  ", list2));
		}
		if (s.HoverWeather && Weather.Ok)
		{
			WeatherDay weatherDay = Weather.DayOfMain(d);
			if (weatherDay != null)
			{
				list.Add($"天气：{Weather.Text(weatherDay.Code)} {Math.Round(weatherDay.Min)}～{Math.Round(weatherDay.Max)}℃" + ((weatherDay.Rain > 0.0) ? $"，降水概率 {weatherDay.Rain:0}%" : ""));
			}
		}
		if (s.HoverAlmanac && Lunar.InRange(d))
		{
			HuangLi.Info info2 = HuangLi.Get(d);
			list.Add("宜：" + info2.Yi);
			list.Add("忌：" + info2.Ji);
		}
		if (s.HoverEvents)
		{
			List<CalEvent> list3 = EventStore.On(d);
			foreach (CalEvent item in list3.Take(6))
			{
				list.Add((string.IsNullOrEmpty(item.Time) ? "全天" : item.Time) + "  " + ((item.Private && s.LockOn && s.LockPrivate) ? "私密日程" : item.Title));
			}
			if (list3.Count > 6)
			{
				list.Add($"…共 {list3.Count} 条日程");
			}
			if (list3.Count == 0)
			{
				list.Add("没有日程");
			}
		}
		if (s.BabyOn)
		{
			foreach (BabyItem item2 in Plus.D.Babies.Where((BabyItem x) => x.Show))
			{
				string text2 = BabyLine(item2, d);
				if (text2.Length > 0)
				{
					list.Add(text2);
				}
			}
		}
		return string.Join("\n", list);
	}

	public static DateTime? LunarYearly(int ly, int month, int day, bool leapBorn = false)
	{
		AppSettings s = S;
		if (s == null || !s.LunarRuleOn)
		{
			return Lunar.SolarOfLunar(ly, month, day);
		}
		return Lunar.YearlyOf(ly, month, day, leapBorn, s.LunarLeapRule, s.Lunar30Rule);
	}

	public static bool IsLunarYearly(DateTime d, int month, int day, bool leapBorn = false)
	{
		if (!Lunar.InRange(d))
		{
			return false;
		}
		int year = Lunar.Get(d).Year;
		for (int i = year - 1; i <= year; i++)
		{
			DateTime? dateTime = LunarYearly(i, month, day, leapBorn);
			if (dateTime.HasValue && dateTime.GetValueOrDefault().Date == d.Date)
			{
				return true;
			}
		}
		return false;
	}
}
