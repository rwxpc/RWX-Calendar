using System;
using System.Text.Json.Serialization;

namespace YunCal;

public class CountdownItem
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Name { get; set; } = "";

	public DateTime Target { get; set; } = DateTime.Today.AddDays(30.0);

	public bool HasTime { get; set; }

	public bool Lunar { get; set; }

	public bool LunarLeap { get; set; }

	public int LunarMonth { get; set; }

	public int LunarDay { get; set; }

	public bool Yearly { get; set; }

	public bool OnTaskbar { get; set; }

	public bool Remind { get; set; } = true;

	public string Note { get; set; } = "";

	public string LastFired { get; set; } = "";

	public int State { get; set; }

	public DateTime PausedAt { get; set; }

	public DateTime OrigTarget { get; set; }

	[JsonIgnore]
	public bool Paused => State == 1;

	[JsonIgnore]
	public bool Stopped => State == 2;

	[JsonIgnore]
	public string StateText
	{
		get
		{
			if (State != 1)
			{
				if (State != 2)
				{
					return "计时中";
				}
				return "已停止";
			}
			return "已暂停";
		}
	}

	public string DateText
	{
		get
		{
			string text = (HasTime ? Target.ToString(" HH:mm") : "");
			if (Lunar && LunarMonth > 0)
			{
				return "农历" + YunCal.Lunar.MonthNames[LunarMonth - 1] + "月" + CustomFest.DayName(LunarDay) + text + (Yearly ? "（每年）" : "");
			}
			return (Yearly ? Target.ToString("M月d日") : Target.ToString("yyyy-MM-dd")) + text + (Yearly ? "（每年）" : "");
		}
	}

	public void Pause(DateTime now)
	{
		if (State == 0)
		{
			PausedAt = now;
			State = 1;
		}
	}

	public void Resume(DateTime now)
	{
		if (State == 2)
		{
			State = 0;
		}
		else
		{
			if (State != 1)
			{
				return;
			}
			if (!Yearly && now > PausedAt)
			{
				if (OrigTarget == DateTime.MinValue)
				{
					OrigTarget = Target;
				}
				TimeSpan timeSpan = (HasTime ? (now - PausedAt) : TimeSpan.FromDays((now.Date - PausedAt.Date).Days));
				Target += timeSpan;
				if (timeSpan > TimeSpan.Zero)
				{
					LastFired = "";
				}
			}
			State = 0;
		}
	}

	public void StopReset()
	{
		if (OrigTarget != DateTime.MinValue)
		{
			Target = OrigTarget;
			OrigTarget = DateTime.MinValue;
		}
		State = 2;
		LastFired = "";
	}

	private DateTime View(DateTime now)
	{
		if (State != 1 || !(PausedAt != default(DateTime)))
		{
			return now;
		}
		return PausedAt;
	}

	public DateTime Next(DateTime now)
	{
		if (!Yearly)
		{
			if (!HasTime)
			{
				return Target.Date;
			}
			return Target;
		}
		TimeSpan timeSpan = (HasTime ? Target.TimeOfDay : TimeSpan.Zero);
		for (int i = now.Year - 1; i <= now.Year + 2; i++)
		{
			DateTime? dateTime = null;
			if (Lunar && LunarMonth > 0)
			{
				dateTime = Life.LunarYearly(i, LunarMonth, LunarDay, LunarLeap);
			}
			else
			{
				int day = Math.Min(Target.Day, DateTime.DaysInMonth(i, Target.Month));
				dateTime = new DateTime(i, Target.Month, day);
			}
			if (dateTime.HasValue)
			{
				DateTime dateTime2 = dateTime.Value.Date + timeSpan;
				if (HasTime ? (dateTime2 > now) : (dateTime2.Date >= now.Date))
				{
					return dateTime2;
				}
			}
		}
		return Target;
	}

	public string Remaining(DateTime now, bool seconds = true)
	{
		if (State == 2)
		{
			return "已停止";
		}
		if (State == 1)
		{
			return "‖ " + RemainingCore(View(now), seconds);
		}
		return RemainingCore(now, seconds);
	}

	private string RemainingCore(DateTime now, bool seconds)
	{
		DateTime dateTime = Next(now);
		if (!HasTime)
		{
			int days = (dateTime.Date - now.Date).Days;
			if (days != 0)
			{
				if (days > 0)
				{
					return $"还有 {days} 天";
				}
				return $"已过 {-days} 天";
			}
			return "就是今天";
		}
		TimeSpan timeSpan = dateTime - now;
		bool flag = timeSpan < TimeSpan.Zero;
		timeSpan = timeSpan.Duration();
		string text;
		if (timeSpan.Days > 0)
		{
			text = $"{timeSpan.Days} 天 {timeSpan.Hours} 小时 {timeSpan.Minutes} 分";
		}
		else
		{
			text = ((timeSpan.Hours > 0) ? $"{timeSpan.Hours} 小时 {timeSpan.Minutes} 分" : $"{timeSpan.Minutes} 分");
		}
		if (seconds && timeSpan.Days == 0)
		{
			text += $" {timeSpan.Seconds} 秒";
		}
		if (!flag)
		{
			return "还有 " + text;
		}
		return "已过 " + text;
	}

	public string Short(DateTime now, bool coarse = false)
	{
		if (State == 2)
		{
			return "";
		}
		if (State == 1)
		{
			return ShortCore(View(now), coarse) + "‖";
		}
		return ShortCore(now, coarse);
	}

	private string ShortCore(DateTime now, bool coarse)
	{
		DateTime dateTime = Next(now);
		int days = (dateTime.Date - now.Date).Days;
		if (days > 0)
		{
			return $"距{Name}{days}天";
		}
		if (days == 0)
		{
			if (!HasTime || dateTime <= now)
			{
				return "今天" + Name;
			}
			TimeSpan timeSpan = dateTime - now;
			if (!(timeSpan.TotalHours >= 1.0))
			{
				if (coarse)
				{
					return $"距{Name}{(int)Math.Ceiling(timeSpan.TotalMinutes)}分";
				}
				return $"距{Name}{timeSpan.Minutes}分{timeSpan.Seconds}秒";
			}
			return $"距{Name}{(int)timeSpan.TotalHours}时{timeSpan.Minutes}分";
		}
		return $"{Name}已{-days}天";
	}
}
