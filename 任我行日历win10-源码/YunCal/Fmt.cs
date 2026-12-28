using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace YunCal;

public static class Fmt
{
	private static readonly Regex Token = new Regex("\\{([^{}]+)\\}");

	private static readonly Dictionary<string, List<(bool field, string text)>> _parsed = new Dictionary<string, List<(bool, string)>>();

	private static readonly Dictionary<string, string> _fieldCache = new Dictionary<string, string>();

	private static string _fieldStamp = "";

	public static bool Use12;

	private static readonly CultureInfo Zh = new CultureInfo("zh-CN");

	public static void InvalidateCache()
	{
		_fieldStamp = "";
	}

	public static string Line(string fmt, DateTime now)
	{
		if (string.IsNullOrEmpty(fmt))
		{
			return "";
		}
		if (!_parsed.TryGetValue(fmt, out List<(bool, string)> value))
		{
			value = new List<(bool, string)>();
			int num = 0;
			foreach (Match item in Token.Matches(fmt))
			{
				if (item.Index > num)
				{
					value.Add((false, fmt.Substring(num, item.Index - num)));
				}
				value.Add((true, item.Groups[1].Value));
				num = item.Index + item.Length;
			}
			if (num < fmt.Length)
			{
				value.Add((false, fmt.Substring(num)));
			}
			if (_parsed.Count > 20)
			{
				_parsed.Clear();
			}
			_parsed[fmt] = value;
		}
		string text = now.Date.Ticks + "|" + Weather.Updated.Ticks + "|" + Alerts.Updated.Ticks + "|" + Use12;
		if (text != _fieldStamp)
		{
			_fieldCache.Clear();
			_fieldStamp = text;
		}
		StringBuilder stringBuilder = new StringBuilder(48);
		foreach (var (flag, text2) in value)
		{
			if (!flag)
			{
				stringBuilder.Append(DatePart(text2, now));
				continue;
			}
			if (text2 == "倒计时" || text2 == "周数")
			{
				// 随设置实时变化，不走缓存（任务栏时钟「显示周数」勾选后立刻同步）
				stringBuilder.Append(Field(text2, now));
				continue;
			}
			if (!_fieldCache.TryGetValue(text2, out string value2))
			{
				value2 = (_fieldCache[text2] = Field(text2, now));
			}
			stringBuilder.Append(value2);
		}
		return stringBuilder.ToString().Trim();
	}

	/// <summary>第一行已含“星期”字段时，去掉第二行重复的星期字段，避免任务栏时钟显示两遍星期。</summary>
	public static string DedupeWeekday(string line1, string line2)
	{
		if (string.IsNullOrEmpty(line1) || string.IsNullOrEmpty(line2))
		{
			return line2;
		}
		if (!HasWeekday(line1))
		{
			return line2;
		}
		string s = Regex.Replace(line2, "\\{(?:星期|星期全)\\}", "");
		// 花括号之外的 dddd 也是星期字段（zh-CN 下输出“星期一”）
		StringBuilder sb = new StringBuilder();
		int pos = 0;
		foreach (Match item in Token.Matches(s))
		{
			if (item.Index > pos)
			{
				sb.Append(Regex.Replace(s.Substring(pos, item.Index - pos), "dddd", ""));
			}
			sb.Append(item.Value);
			pos = item.Index + item.Length;
		}
		if (pos < s.Length)
		{
			sb.Append(Regex.Replace(s.Substring(pos), "dddd", ""));
		}
		s = sb.ToString();
		while (s.Contains("  "))
		{
			s = s.Replace("  ", " ");
		}
		s = Regex.Replace(s, " ([，,、·\\-])", "$1");
		return s.Trim();
	}

	private static bool HasWeekday(string line)
	{
		if (Regex.IsMatch(line, "\\{(?:星期|星期全)\\}"))
		{
			return true;
		}
		return Regex.Replace(line, "\\{[^{}]*\\}", "").Contains("dddd");
	}

	public static string To12(string part)
	{
		if (!Use12 || !part.Contains('H') || part.Contains('t'))
		{
			return part;
		}
		int startIndex = part.IndexOf('H');
		part = part.Replace("HH", "h").Replace("H", "h");
		return part.Insert(startIndex, "tt ");
	}

	private static string DatePart(string part, DateTime now)
	{
		if (string.IsNullOrWhiteSpace(part))
		{
			return part;
		}
		part = To12(part);
		try
		{
			return now.ToString((part.Length == 1) ? ("%" + part) : part, Zh);
		}
		catch
		{
			return part;
		}
	}

	public static string Field(string name, DateTime now)
	{
		bool flag = Lunar.InRange(now);
		switch (name)
		{
		case "农历":
		case "农历日":
			// 时钟样式已统一移除农历日字段；旧配置里残留的占位符也不再输出
			return "";
		case "星期":
		case "星期全":
			// 时钟样式统一用「星期」全称（星期一～星期日），不再显示「周一」等缩写
			return Lunar.WeekNamesLong[(int)now.DayOfWeek];
		case "温度":
			if (!Weather.Shown)
			{
				return "";
			}
			return $"{Math.Round(Weather.Temp)}℃";
		case "天气":
			if (!Weather.Shown)
			{
				return "";
			}
			return Weather.Text(Weather.Code);
		case "城市":
			if (!Weather.Hidden)
			{
				return Weather.City;
			}
			return "";
		case "更新":
			if (!Weather.Shown)
			{
				return "";
			}
			return Weather.Updated.ToString("HH:mm") + "更新";
		case "空气":
			if (!Air.Ok || Weather.Hidden)
			{
				return "";
			}
			return "空气" + Air.Level(Air.Aqi);
		case "AQI":
			if (!Air.Ok || Weather.Hidden)
			{
				return "";
			}
			return Air.Aqi.ToString();
		case "紫外线":
			if (!(Air.Uv >= 0.0) || Weather.Hidden)
			{
				return "";
			}
			return "紫外线" + Air.UvLevel(Air.Uv);
		case "预警":
			if (Alerts.Active.Count <= 0 || Weather.Hidden)
			{
				return "";
			}
			return "⚠" + Alerts.Active[0].Short;
		case "干支":
			if (!flag)
			{
				return "";
			}
			return Lunar.YearGanZhi(now);
		case "生肖":
			if (!flag)
			{
				return "";
			}
			return Lunar.ZodiacOf(now);
		case "节日":
		{
			List<string> list = Lunar.Festivals(now);
			string text = Lunar.SolarTerm(now);
			if (text != null)
			{
				list.Add(text);
			}
			return string.Join(" ", list);
		}
		case "图标":
			if (Weather.Shown)
			{
				if (!SysClock.IconSlot)
				{
					return SysClock.Emoji(Weather.Code);
				}
				return "\u3000\u3000";
			}
			return "";
		case "周数":
			// 与任务栏时钟「显示周数」同步：未开启或关闭时不显示，开启时按同一算法显示「第N周」
			if (Weather.Cfg == null || !Weather.Cfg.WeekInfoOn || !Weather.Cfg.WeekShowNum)
			{
				return "";
			}
			return "第" + Life.WeekNo(Weather.Cfg, now) + "周";
		case "年第几天":
			return "第" + now.DayOfYear + "天";
		case "年进度":
			return Life.YearPct(now).ToString("0.0") + "%";
		case "倒计时":
			if (Weather.Cfg != null)
			{
				return TimerService.TaskbarText(Weather.Cfg, now);
			}
			return "";
		default:
			return "{" + name + "}";
		}
	}
}
