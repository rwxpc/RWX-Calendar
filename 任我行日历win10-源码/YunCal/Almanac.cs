using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace YunCal;

public static class Almanac
{
	private static Dictionary<int, DateTime[]> _terms;

	private static List<(DateTime t, int k)> _moon;

	private static readonly object _lock = new object();

	public static readonly string[] Hou = new string[72]
	{
		"雁北乡", "鹊始巢", "雉始雊", "鸡始乳", "征鸟厉疾", "水泽腹坚", "东风解冻", "蛰虫始振", "鱼陟负冰", "獭祭鱼",
		"候雁北", "草木萌动", "桃始华", "仓庚鸣", "鹰化为鸠", "玄鸟至", "雷乃发声", "始电", "桐始华", "田鼠化为鴽",
		"虹始见", "萍始生", "鸣鸠拂其羽", "戴胜降于桑", "蝼蝈鸣", "蚯蚓出", "王瓜生", "苦菜秀", "靡草死", "麦秋至",
		"螳螂生", "鵙始鸣", "反舌无声", "鹿角解", "蜩始鸣", "半夏生", "温风至", "蟋蟀居宇", "鹰始挚", "腐草为萤",
		"土润溽暑", "大雨时行", "凉风至", "白露降", "寒蝉鸣", "鹰乃祭鸟", "天地始肃", "禾乃登", "鸿雁来", "玄鸟归",
		"群鸟养羞", "雷始收声", "蛰虫坯户", "水始涸", "鸿雁来宾", "雀入大水为蛤", "菊有黄华", "豺乃祭兽", "草木黄落", "蛰虫咸俯",
		"水始冰", "地始冻", "雉入大水为蜃", "虹藏不见", "天气上升地气下降", "闭塞而成冬", "鹖鴠不鸣", "虎始交", "荔挺出", "蚯蚓结",
		"麋角解", "水泉动"
	};

	private static readonly string[] Phase = new string[4] { "新月（朔）", "上弦月", "满月（望）", "下弦月" };

	private static string Res(string name)
	{
		using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
		if (stream == null)
		{
			return "";
		}
		using StreamReader streamReader = new StreamReader(stream);
		return streamReader.ReadToEnd();
	}

	private static void Load()
	{
		lock (_lock)
		{
			if (_terms != null)
			{
				return;
			}
			Dictionary<int, DateTime[]> dictionary = new Dictionary<int, DateTime[]>();
			string[] array = Res("termtimes.txt").Split('\n');
			for (int i = 0; i < array.Length; i++)
			{
				string[] array2 = array[i].Trim().Split(' ');
				if (array2.Length == 25 && int.TryParse(array2[0], out var result))
				{
					DateTime[] array3 = new DateTime[24];
					for (int j = 0; j < 24; j++)
					{
						array3[j] = new DateTime(result, int.Parse(array2[j + 1].Substring(0, 2)), int.Parse(array2[j + 1].Substring(2, 2)), int.Parse(array2[j + 1].Substring(4, 2)), int.Parse(array2[j + 1].Substring(6, 2)), 0);
					}
					dictionary[result] = array3;
				}
			}
			List<(DateTime, int)> list = new List<(DateTime, int)>();
			array = Res("moonphases.txt").Split('\n');
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (text.Length == 13)
				{
					list.Add((new DateTime(int.Parse(text.Substring(0, 4)), int.Parse(text.Substring(4, 2)), int.Parse(text.Substring(6, 2)), int.Parse(text.Substring(8, 2)), int.Parse(text.Substring(10, 2)), 0), text[12] - 48));
				}
			}
			_moon = list;
			_terms = dictionary;
		}
	}

	public static DateTime? TermTime(int year, int k)
	{
		Load();
		if (!_terms.TryGetValue(year, out DateTime[] value))
		{
			return null;
		}
		return value[k];
	}

	public static (string name, DateTime time)? TermOn(DateTime d)
	{
		Load();
		if (!_terms.TryGetValue(d.Year, out DateTime[] value))
		{
			return null;
		}
		for (int i = 0; i < 24; i++)
		{
			if (value[i].Date == d.Date)
			{
				return (Lunar.TermNames[i], value[i]);
			}
		}
		return null;
	}

	private static (int k, DateTime start)? CurrentTerm(DateTime d)
	{
		Load();
		for (int num = d.Year; num >= d.Year - 1; num--)
		{
			if (_terms.TryGetValue(num, out DateTime[] value))
			{
				for (int num2 = 23; num2 >= 0; num2--)
				{
					if (value[num2].Date <= d.Date)
					{
						return (num2, value[num2].Date);
					}
				}
			}
		}
		return null;
	}

	public static string HouOf(DateTime d)
	{
		(int, DateTime)? tuple = CurrentTerm(d);
		if (!tuple.HasValue)
		{
			return "";
		}
		int days = (d.Date - tuple.Value.Item2).Days;
		int num = Math.Min(2, days / 5);
		return Lunar.TermNames[tuple.Value.Item1] + (new string[3] { "初候", "二候", "三候" })[num] + "·" + Hou[tuple.Value.Item1 * 3 + num];
	}

	public static string ShuJiu(DateTime d)
	{
		int[] array = new int[2]
		{
			d.Year,
			d.Year - 1
		};
		for (int i = 0; i < array.Length; i++)
		{
			DateTime? dateTime = TermTime(array[i], 23);
			if (dateTime.HasValue)
			{
				int days = (d.Date - dateTime.Value.Date).Days;
				if (days >= 0 && days < 81)
				{
					string[] array2 = new string[9] { "一", "二", "三", "四", "五", "六", "七", "八", "九" };
					return $"{array2[days / 9]}九第{days % 9 + 1}天";
				}
			}
		}
		return "";
	}

	private static bool IsGeng(DateTime d)
	{
		return Lunar.DayGanZhi(d).StartsWith("庚");
	}

	public static string SanFu(DateTime d)
	{
		DateTime? dateTime = TermTime(d.Year, 11);
		DateTime? dateTime2 = TermTime(d.Year, 14);
		if (!dateTime.HasValue || !dateTime2.HasValue)
		{
			return "";
		}
		List<DateTime> list = new List<DateTime>();
		DateTime dateTime3 = dateTime.Value.Date;
		while (list.Count < 4)
		{
			if (IsGeng(dateTime3))
			{
				list.Add(dateTime3);
			}
			dateTime3 = dateTime3.AddDays(1.0);
		}
		DateTime dateTime4 = dateTime2.Value.Date;
		while (!IsGeng(dateTime4))
		{
			dateTime4 = dateTime4.AddDays(1.0);
		}
		DateTime dateTime5 = list[2];
		DateTime dateTime6 = list[3];
		DateTime dateTime7 = dateTime4.AddDays(10.0);
		if (d.Date < dateTime5 || d.Date >= dateTime7)
		{
			return "";
		}
		if (!(d.Date < dateTime6))
		{
			if (!(d.Date < dateTime4))
			{
				return $"末伏第{(d.Date - dateTime4).Days + 1}天";
			}
			return $"中伏第{(d.Date - dateTime6).Days + 1}天（中伏{(dateTime4 - dateTime6).Days}天）";
		}
		return $"初伏第{(d.Date - dateTime5).Days + 1}天";
	}

	public static string Moon(DateTime d)
	{
		Load();
		int num = 0;
		int num2 = _moon.Count - 1;
		while (num < num2)
		{
			int num3 = (num + num2) / 2;
			if (_moon[num3].t.Date < d.Date)
			{
				num = num3 + 1;
			}
			else
			{
				num2 = num3;
			}
		}
		for (int i = Math.Max(0, num - 1); i < Math.Min(_moon.Count, num + 2); i++)
		{
			if (_moon[i].t.Date == d.Date)
			{
				return $"{Phase[_moon[i].k]} {_moon[i].t:HH:mm}";
			}
		}
		DateTime? dateTime = null;
		for (int num4 = Math.Min(num, _moon.Count - 1); num4 >= 0; num4--)
		{
			if (_moon[num4].k == 0 && _moon[num4].t <= d.Date.AddHours(12.0))
			{
				dateTime = _moon[num4].t;
				break;
			}
		}
		if (!dateTime.HasValue)
		{
			return "";
		}
		double totalDays = (d.Date.AddHours(12.0) - dateTime.Value).TotalDays;
		string value;
		if (totalDays < 1.5)
		{
			value = "新月";
		}
		else if (totalDays < 6.5)
		{
			value = "蛾眉月";
		}
		else if (totalDays < 8.5)
		{
			value = "上弦月";
		}
		else if (totalDays < 13.8)
		{
			value = "盈凸月";
		}
		else if (totalDays < 15.8)
		{
			value = "满月";
		}
		else if (totalDays < 21.5)
		{
			value = "亏凸月";
		}
		else if (totalDays < 23.5)
		{
			value = "下弦月";
		}
		else
		{
			value = ((totalDays < 28.0) ? "残月" : "新月");
		}
		return $"{value}（月龄{totalDays:0}天）";
	}

	public static string Line(AppSettings S, DateTime d)
	{
		if (!S.AlmanacOn)
		{
			return "";
		}
		List<string> list = new List<string>();
		try
		{
			if (S.Alm72)
			{
				string text = HouOf(d);
				if (text.Length > 0)
				{
					list.Add(text);
				}
			}
			if (S.AlmShuJiu)
			{
				string text2 = ShuJiu(d);
				if (text2.Length > 0)
				{
					list.Add(text2);
				}
			}
			if (S.AlmSanFu)
			{
				string text3 = SanFu(d);
				if (text3.Length > 0)
				{
					list.Add(text3);
				}
			}
			if (S.AlmMoon)
			{
				string text4 = Moon(d);
				if (text4.Length > 0)
				{
					list.Add(text4);
				}
			}
		}
		catch (Exception ex)
		{
			Paths.Log("Almanac " + ex.Message);
		}
		return string.Join("  ", list);
	}

	public static string TermText(AppSettings S, DateTime d)
	{
		if (!S.AlmanacOn || !S.AlmTermTime)
		{
			return "";
		}
		(string, DateTime)? tuple = TermOn(d);
		if (tuple.HasValue)
		{
			return $"{tuple.Value.Item1}交节 {tuple.Value.Item2:HH:mm}";
		}
		return "";
	}
}
