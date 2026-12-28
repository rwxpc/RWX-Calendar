using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace YunCal;

public static class Power
{
	public static readonly string[] Names = new string[3] { "关机", "重启", "睡眠" };

	private static string _fired = "";

	public static DateTime? Next(AppSettings s, DateTime now)
	{
		if (!s.PowerOn || !TimeSpan.TryParse(s.PowerTime, out var result))
		{
			return null;
		}
		if (s.PowerDaily)
		{
			DateTime dateTime = now.Date + result;
			if (dateTime < now.AddSeconds(-90.0))
			{
				dateTime = dateTime.AddDays(1.0);
			}
			return dateTime;
		}
		if (!DateTime.TryParse(s.PowerDate, out var result2))
		{
			return null;
		}
		DateTime dateTime2 = result2.Date + result;
		if (!(dateTime2 < now.AddSeconds(-90.0)))
		{
			return dateTime2;
		}
		return null;
	}

	public static void Tick(AppSettings s, DateTime now)
	{
		DateTime? dateTime = Next(s, now);
		if (!dateTime.HasValue)
		{
			return;
		}
		DateTime valueOrDefault = dateTime.GetValueOrDefault();
		string text = valueOrDefault.ToString("yyyyMMddHHmm");
		if (_fired == text || now < valueOrDefault.AddSeconds(-65.0))
		{
			return;
		}
		_fired = text;
		string act = Names[Math.Clamp(s.PowerAction, 0, 2)];
		if (s.PowerWarn)
		{
			SoundQueue.Add((CancellationToken c) =>
			{
				byte[] array = WeatherVoice.RenderSpeech(s, $"电脑将在一分钟后{act}，不想{act}请点取消。");
				if (array != null)
				{
					SoundQueue.PlayBlocking(array, c);
				}
				else
				{
					Chime.SpeakSync("电脑将在一分钟后" + act + "。", c);
				}
			});
		}
		new PowerWarnForm(s, valueOrDefault, act).Show();
	}

	public static void Do(int action)
	{
		try
		{
			if (action == 2)
			{
				Application.SetSuspendState(PowerState.Suspend, force: false, disableWakeEvent: false);
				return;
			}
			Process.Start(new ProcessStartInfo("shutdown.exe", (action == 1) ? "/r /t 0" : "/s /t 0")
			{
				CreateNoWindow = true,
				UseShellExecute = false
			})?.Dispose();
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
	}
}
