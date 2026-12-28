using System;
using System.Collections.Generic;
using System.Linq;

namespace YunCal;

public static class WorldTime
{
	public static readonly (string name, string tz)[] Cities = new (string, string)[56]
	{
		("北京", "Asia/Shanghai"),
		("香港", "Asia/Hong_Kong"),
		("台北", "Asia/Taipei"),
		("东京", "Asia/Tokyo"),
		("首尔", "Asia/Seoul"),
		("新加坡", "Asia/Singapore"),
		("吉隆坡", "Asia/Kuala_Lumpur"),
		("曼谷", "Asia/Bangkok"),
		("河内", "Asia/Ho_Chi_Minh"),
		("雅加达", "Asia/Jakarta"),
		("马尼拉", "Asia/Manila"),
		("新德里", "Asia/Kolkata"),
		("加德满都", "Asia/Kathmandu"),
		("迪拜", "Asia/Dubai"),
		("德黑兰", "Asia/Tehran"),
		("利雅得", "Asia/Riyadh"),
		("伊斯坦布尔", "Europe/Istanbul"),
		("莫斯科", "Europe/Moscow"),
		("开罗", "Africa/Cairo"),
		("内罗毕", "Africa/Nairobi"),
		("约翰内斯堡", "Africa/Johannesburg"),
		("拉各斯", "Africa/Lagos"),
		("伦敦", "Europe/London"),
		("都柏林", "Europe/Dublin"),
		("巴黎", "Europe/Paris"),
		("柏林", "Europe/Berlin"),
		("罗马", "Europe/Rome"),
		("马德里", "Europe/Madrid"),
		("阿姆斯特丹", "Europe/Amsterdam"),
		("苏黎世", "Europe/Zurich"),
		("维也纳", "Europe/Vienna"),
		("斯德哥尔摩", "Europe/Stockholm"),
		("雅典", "Europe/Athens"),
		("基辅", "Europe/Kyiv"),
		("纽约", "America/New_York"),
		("华盛顿", "America/New_York"),
		("多伦多", "America/Toronto"),
		("芝加哥", "America/Chicago"),
		("丹佛", "America/Denver"),
		("凤凰城", "America/Phoenix"),
		("洛杉矶", "America/Los_Angeles"),
		("旧金山", "America/Los_Angeles"),
		("西雅图", "America/Los_Angeles"),
		("温哥华", "America/Vancouver"),
		("墨西哥城", "America/Mexico_City"),
		("圣保罗", "America/Sao_Paulo"),
		("布宜诺斯艾利斯", "America/Argentina/Buenos_Aires"),
		("利马", "America/Lima"),
		("檀香山", "Pacific/Honolulu"),
		("安克雷奇", "America/Anchorage"),
		("悉尼", "Australia/Sydney"),
		("墨尔本", "Australia/Melbourne"),
		("布里斯班", "Australia/Brisbane"),
		("珀斯", "Australia/Perth"),
		("奥克兰", "Pacific/Auckland"),
		("协调世界时 UTC", "Etc/UTC")
	};

	private static readonly Dictionary<string, TimeZoneInfo> _cache = new Dictionary<string, TimeZoneInfo>();

	public static TimeZoneInfo Zone(string city)
	{
		if (_cache.TryGetValue(city, out TimeZoneInfo value))
		{
			return value;
		}
		string item = Cities.FirstOrDefault(((string name, string tz) c) => c.name == city).tz;
		if (item == null)
		{
			return null;
		}
		try
		{
			value = TimeZoneInfo.FindSystemTimeZoneById(item);
		}
		catch
		{
			try
			{
#if !NET48
				if (TimeZoneInfo.TryConvertIanaIdToWindowsId(item, out string windowsId))
				{
					value = TimeZoneInfo.FindSystemTimeZoneById(windowsId);
				}
#endif
			}
			catch
			{
			}
			if (value == null && item == "Europe/Kyiv")
			{
				try
				{
					value = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kiev");
				}
				catch
				{
				}
			}
		}
		if (value != null)
		{
			_cache[city] = value;
		}
		return value;
	}

	public static string Diff(TimeSpan d)
	{
		if (Math.Abs(d.TotalMinutes) < 1.0)
		{
			return "相同";
		}
		TimeSpan timeSpan = d.Duration();
		string text = ((timeSpan.Minutes == 0) ? $"{(int)timeSpan.TotalHours}小时" : $"{(int)timeSpan.TotalHours}小时{timeSpan.Minutes}分");
		return ((d > TimeSpan.Zero) ? "早 " : "晚 ") + text;
	}
}
