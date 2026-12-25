using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace YunCal;

public class CalEvent
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Title { get; set; } = "";

	public DateTime Date { get; set; }

	public string Time { get; set; } = "";

	public Repeat Repeat { get; set; }

	// —— 融合字段（与「多功能日历」日程一致的最小扩展，旧数据缺省不影响） ——
	/// <summary>日程颜色名：blue/red/orange/green/purple/gray</summary>
	public string Color { get; set; } = "blue";

	/// <summary>状态：pending=待提醒 doing=进行中 done=已完成</summary>
	public string State { get; set; } = "pending";

	/// <summary>是否已发送到桌面事项清单（记录关联事项 Id）</summary>
	public string TodoId { get; set; } = "";

	public int LunarMonth { get; set; }

	public int LunarDay { get; set; }

	public string LastFired { get; set; } = "";

	public string LastAhead { get; set; } = "";

	public List<int> Reminders { get; set; }

	public bool Private { get; set; }

	public bool Persist { get; set; }

	/// <summary>是否开启提醒（默认开；旧数据缺省也视为开）</summary>
	public bool Remind { get; set; } = true;

	public List<string> Fired { get; set; } = new List<string>();

	[JsonIgnore]
	public string Source { get; set; }


	[JsonIgnore]
	public string RepeatText => Repeat switch
	{
		Repeat.Daily => "每天", 
		Repeat.Weekly => "每周", 
		Repeat.Monthly => "每月", 
		Repeat.Yearly => "每年", 
		Repeat.LunarYearly => "每年(农历)", 
		Repeat.Workday => "法定工作日", 
		_ => "", 
	};

	public bool OccursOn(DateTime d)
	{
		return Calc.Occurs((int)Repeat, Date, d, LunarMonth, LunarDay, WorkdayOf, LunarYearlyOn);
	}

	private static bool WorkdayOf(DateTime d)
	{
		Holidays.Info info = Holidays.Get(d);
		if (!(info != null))
		{
			return Calc.Weekday(d);
		}
		return !info.OffDay;
	}

	private static bool LunarYearlyOn(DateTime d, int lm, int ld0)
	{
		if (!Lunar.InRange(d))
		{
			return false;
		}
		AppSettings cfg = Weather.Cfg;
		if (cfg != null && cfg.LunarRuleOn)
		{
			return Life.IsLunarYearly(d, lm, ld0);
		}
		Lunar.LunarDate lunarDate = Lunar.Get(d);
		if (lunarDate.Leap || lunarDate.Month != lm)
		{
			return false;
		}
		if (lunarDate.Day != ld0)
		{
			if (ld0 > lunarDate.MonthDays)
			{
				return lunarDate.Day == lunarDate.MonthDays;
			}
			return false;
		}
		return true;
	}
}
