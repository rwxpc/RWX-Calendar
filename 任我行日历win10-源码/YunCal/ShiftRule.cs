using System;
using System.Collections.Generic;

namespace YunCal;

public class ShiftRule
{
	public static readonly (string name, string[] pat)[] Presets = new (string, string[])[7]
	{
		("做一休一", new string[2] { "班", "休" }),
		("做二休一", new string[3] { "班", "班", "休" }),
		("做二休二", new string[4] { "班", "班", "休", "休" }),
		("大小周（从大周的周一开始）", new string[14]
		{
			"班", "班", "班", "班", "班", "班", "休", "班", "班", "班",
			"班", "班", "休", "休"
		}),
		("四班三倒（早早中中夜夜休休）", new string[8] { "早", "早", "中", "中", "夜", "夜", "休", "休" }),
		("三班倒（早中夜休）", new string[4] { "早", "中", "夜", "休" }),
		("两班倒（白白夜夜休休）", new string[6] { "白", "白", "夜", "夜", "休", "休" })
	};

	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Name { get; set; } = "我的排班";

	public string Start { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");

	public List<string> Pattern { get; set; } = new List<string> { "班", "休" };

	public bool Show { get; set; } = true;

	public bool SkipHoliday { get; set; }

	public string LabelOn(DateTime d)
	{
		if (!DateTime.TryParse(Start, out var result) || Pattern == null || Pattern.Count == 0)
		{
			return null;
		}
		if (SkipHoliday)
		{
			Holidays.Info info = Holidays.Get(d);
			if ((object)info != null && info.OffDay)
			{
				return "休";
			}
		}
		int num = (int)((d.Date - result.Date).TotalDays % (double)Pattern.Count);
		if (num < 0)
		{
			num += Pattern.Count;
		}
		return Pattern[num];
	}
}
