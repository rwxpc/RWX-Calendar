using System;
using System.Linq;

namespace YunCal;

public static class TimerService
{
	public static TimeSpan Total;

	public static DateTime EndAt;

	public static TimeSpan Left;

	public static bool Running;

	public static bool Paused;

	public static bool Stopped;

	public static string Label = "";

	public static string TodoId = "";

	public static TimeSpan Remaining
	{
		get
		{
			if (!Running)
			{
				if (!Stopped)
				{
					return Total;
				}
				return Left;
			}
			if (!Paused)
			{
				return EndAt - DateTime.Now;
			}
			return Left;
		}
	}

	public static event Action Finished;

	public static void Start(TimeSpan total, string label)
	{
		if (!(total <= TimeSpan.Zero))
		{
			Total = total;
			Label = label ?? "";
			EndAt = DateTime.Now + total;
			Running = true;
			Paused = false;
			Stopped = false;
			TodoId = "";
			Persist();
		}
	}

	public static void Pause()
	{
		if (Running && !Paused)
		{
			Left = EndAt - DateTime.Now;
			Paused = true;
			Persist();
		}
	}

	public static void Resume()
	{
		if (Running && Paused)
		{
			EndAt = DateTime.Now + Left;
			Paused = false;
			Persist();
		}
	}

	public static void Stop()
	{
		if (Running)
		{
			Left = Remaining;
			if (Left < TimeSpan.Zero)
			{
				Left = TimeSpan.Zero;
			}
			Running = false;
			Paused = false;
			Stopped = true;
			Persist();
		}
	}

	public static void Reset()
	{
		Running = false;
		Paused = false;
		Stopped = false;
		Left = TimeSpan.Zero;
		Persist();
	}

	public static void Adjust(TimeSpan d)
	{
		if (Running)
		{
			if (Paused)
			{
				Left += d;
				if (Left < TimeSpan.FromSeconds(1.0))
				{
					Left = TimeSpan.FromSeconds(1.0);
				}
			}
			else
			{
				EndAt += d;
				if (EndAt < DateTime.Now)
				{
					EndAt = DateTime.Now;
				}
			}
		}
		else
		{
			if (!Stopped)
			{
				return;
			}
			Left += d;
			if (Left < TimeSpan.Zero)
			{
				Left = TimeSpan.Zero;
			}
		}
		Total += d;
		if (Total < TimeSpan.Zero)
		{
			Total = TimeSpan.Zero;
		}
		Persist();
	}

	public static void AddMinutes(int m)
	{
		if (Running)
		{
			if (Paused)
			{
				Left += TimeSpan.FromMinutes(m);
			}
			else
			{
				EndAt = EndAt.AddMinutes(m);
			}
			Total += TimeSpan.FromMinutes(m);
			Persist();
		}
	}

	public static void Tick()
	{
		if (Running && !Paused && DateTime.Now >= EndAt)
		{
			Running = false;
			Stopped = false;
			Persist();
			Finished?.Invoke();
		}
	}

	private static void Persist()
	{
		AppSettings cfg = Weather.Cfg;
		if (cfg == null)
		{
			return;
		}
		cfg.TimerState = new TimerSave
		{
			Total = Total,
			EndAt = EndAt,
			Left = Left,
			Running = Running,
			Paused = Paused,
			Stopped = Stopped,
			Label = (Label ?? "")
		};
		try
		{
			cfg.Save();
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
	}

	public static void Restore(AppSettings s)
	{
		TimerSave timerSave = s?.TimerState;
		if (timerSave == null || !timerSave.Running)
		{
			if (timerSave != null)
			{
				Total = timerSave.Total;
				Label = timerSave.Label ?? "";
				Stopped = timerSave.Stopped;
				Left = timerSave.Left;
			}
			return;
		}
		Total = timerSave.Total;
		Label = timerSave.Label ?? "";
		EndAt = timerSave.EndAt;
		Left = timerSave.Left;
		Paused = timerSave.Paused;
		Running = true;
		if (!Paused && DateTime.Now >= EndAt && DateTime.Now - EndAt > TimeSpan.FromHours(1.0))
		{
			Running = false;
			Persist();
		}
	}

	public static string Format(TimeSpan t)
	{
		if (t < TimeSpan.Zero)
		{
			t = TimeSpan.Zero;
		}
		if (t.TotalHours >= 1.0)
		{
			return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
		}
		return $"{t.Minutes:00}:{t.Seconds:00}";
	}

	public static string TaskbarText(AppSettings s, DateTime now, bool coarse = false)
	{
		if (Running)
		{
			string text = ((Label.Length > 0) ? (Label + " ") : "");
			if (!coarse)
			{
				return "⏳" + text + Format(Remaining) + (Paused ? "‖" : "");
			}
			TimeSpan remaining = Remaining;
			return "⏳" + text + ((remaining.TotalHours >= 1.0) ? $"{(int)remaining.TotalHours}时{remaining.Minutes}分" : $"{Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes))}分") + (Paused ? "‖" : "");
		}
		if (!s.PinOn)
		{
			return "";
		}
		CountdownItem countdownItem = (from x in s.Countdowns
			where x.OnTaskbar && !x.Stopped
			orderby (x.Next(now).Date < now.Date) ? 1 : 0, Math.Abs((x.Next(now) - now).TotalSeconds)
			select x).FirstOrDefault();
		if (countdownItem != null)
		{
			return countdownItem.Short(now, coarse);
		}
		return "";
	}
}
