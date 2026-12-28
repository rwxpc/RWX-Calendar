using System;
using System.Collections.Generic;

namespace YunCal;

public class AlarmItem
{
	public static readonly string[] WeekNames = new string[7] { "一", "二", "三", "四", "五", "六", "日" };

	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public bool Enabled { get; set; } = true;

	public int Hour { get; set; } = 7;

	public int Minute { get; set; }

	public int Days { get; set; }

	public bool Workday { get; set; }

	public bool Holiday { get; set; }

	public string Label { get; set; } = "闹钟";

	public string Detail { get; set; } = "";

	public bool Voice { get; set; } = true;

	public bool Weather { get; set; }

	public int Sound { get; set; }

	public string SoundFile { get; set; } = "";

	public DateTime? SnoozeUntil { get; set; }

	public string LastFired { get; set; } = "";

	public DateTime Created { get; set; } = DateTime.Now;

	public string RepeatText
	{
		get
		{
			if (Workday)
			{
				return "法定工作日";
			}
			if (Holiday)
			{
				return "法定节假日";
			}
			if (Days == 0)
			{
				return "仅一次";
			}
			if (Days == 127)
			{
				return "每天";
			}
			if (Days == 31)
			{
				return "周一至周五";
			}
			if (Days == 96)
			{
				return "周末";
			}
			List<string> list = new List<string>();
			for (int i = 0; i < 7; i++)
			{
				if ((Days & (1 << i)) != 0)
				{
					list.Add("周" + WeekNames[i]);
				}
			}
			return string.Join(" ", list);
		}
	}

	public string TimeText => $"{Hour:00}:{Minute:00}";

	private static int Bit(DateTime d)
	{
		return 1 << (int)(d.DayOfWeek + 6) % 7;
	}

	private bool DayOk(DateTime d)
	{
		if (Workday || Holiday)
		{
			Holidays.Info info = Holidays.Get(d);
			bool flag = ((info != null) ? info.OffDay : (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday));
			if (!Workday)
			{
				return flag;
			}
			return !flag;
		}
		if (Days != 0)
		{
			return (Days & Bit(d)) != 0;
		}
		return true;
	}

	public DateTime? Next(DateTime from)
	{
		if (!Enabled)
		{
			return null;
		}
		for (int i = 0; i <= 400; i++)
		{
			DateTime d = from.Date.AddDays(i);
			DateTime dateTime = d.AddHours(Hour).AddMinutes(Minute);
			if (!(dateTime < from.AddSeconds(-59.0)) && DayOk(d) && (Days != 0 || Workday || Holiday || !(dateTime <= Created.AddSeconds(-1.0))))
			{
				return dateTime;
			}
		}
		return null;
	}

	public string NextText(DateTime now)
	{
		if (SnoozeUntil.HasValue && SnoozeUntil > now)
		{
			return "稍后 " + SnoozeUntil.Value.ToString("HH:mm") + " 再响";
		}
		DateTime? dateTime = Next(now);
		if (!dateTime.HasValue)
		{
			if (!Enabled)
			{
				return "已关闭";
			}
			return "—";
		}
		TimeSpan timeSpan = dateTime.Value - now;
		string value;
		if (dateTime.Value.Date == now.Date)
		{
			value = "今天";
		}
		else
		{
			value = ((dateTime.Value.Date == now.Date.AddDays(1.0)) ? "明天" : dateTime.Value.ToString("M月d日"));
		}
		string value2;
		if (timeSpan.TotalHours >= 1.0)
		{
			value2 = $"{(int)timeSpan.TotalHours}小时{timeSpan.Minutes}分后";
		}
		else
		{
			value2 = ((timeSpan.TotalMinutes >= 1.0) ? $"{(int)timeSpan.TotalMinutes}分钟后" : "马上");
		}
		return $"{value} {TimeText}（{value2}）";
	}

	public string Speech(bool withWeather)
	{
		string text = "闹钟提醒，现在是" + AppCore.SpokenTime(new TimeSpan(Hour, Minute, 0));
		if (!string.IsNullOrWhiteSpace(Label) && Label.Trim() != "闹钟")
		{
			text = text + "，" + Label.Trim();
		}
		text += "。";
		if (!string.IsNullOrWhiteSpace(Detail))
		{
			text = text + Detail.Trim().TrimEnd('。', '.') + "。";
		}
		if (withWeather)
		{
			text += WeatherVoice.Brief();
		}
		return text;
	}
}
