using System;
using System.Runtime.InteropServices;

namespace YunCal;

public static class Rest
{
	private struct LASTINPUTINFO
	{
		public uint cbSize;

		public uint dwTime;
	}

	private static int _sit;

	private static int _water;

	private static int _eye;

	private static DateTime _last;

	[DllImport("user32.dll")]
	private static extern bool GetLastInputInfo(ref LASTINPUTINFO p);

	public static double IdleSeconds()
	{
		LASTINPUTINFO p = new LASTINPUTINFO
		{
			cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>()
		};
		if (!GetLastInputInfo(ref p))
		{
			return 0.0;
		}
		return (double)((uint)Environment.TickCount - p.dwTime) / 1000.0;
	}

	public static void Tick(AppSettings s, DateTime now, Action<string, string, string> notify)
	{
		if (!s.RestOn)
		{
			_sit = (_water = (_eye = 0));
			return;
		}
		if (_last != default(DateTime) && (now - _last).TotalMinutes > 3.0)
		{
			_sit = (_eye = 0);
		}
		_last = now;
		if (TimeSpan.TryParse(s.RestFrom, out var result) && TimeSpan.TryParse(s.RestTo, out var result2))
		{
			bool num;
			if (!(result <= result2))
			{
				if (now.TimeOfDay >= result)
				{
					goto IL_00cc;
				}
				num = now.TimeOfDay < result2;
			}
			else
			{
				if (!(now.TimeOfDay >= result))
				{
					goto IL_00e2;
				}
				num = now.TimeOfDay < result2;
			}
			if (num)
			{
				goto IL_00cc;
			}
		}
		goto IL_00e2;
		IL_00cc:
		if (!s.RestWorkday || Life.IsWorkday(now.Date))
		{
			if (IdleSeconds() >= (double)(Math.Max(1, s.RestIdle) * 60))
			{
				_sit = 0;
				_eye = 0;
				return;
			}
			_sit++;
			_water++;
			_eye++;
			if (s.RestSit && _sit >= Math.Max(10, s.RestSitMin))
			{
				_sit = 0;
				notify("\ud83e\uddd8 久坐提醒", $"已经连续用电脑 {s.RestSitMin} 分钟了，站起来活动一下吧", "久坐提醒，起来活动一下吧。");
			}
			if (s.RestWater && _water >= Math.Max(10, s.RestWaterMin))
			{
				_water = 0;
				notify("\ud83d\udca7 喝水提醒", "该喝水了", "喝水提醒，该喝点水了。");
			}
			if (s.RestEye && _eye >= Math.Max(5, s.RestEyeMin))
			{
				_eye = 0;
				notify("\ud83d\udc40 护眼 20-20-20", "看看 6 米（20 英尺）外的地方，放松 20 秒", "护眼提醒，看看远处，放松二十秒。");
			}
			return;
		}
		goto IL_00e2;
		IL_00e2:
		_sit = (_water = (_eye = 0));
	}
}
