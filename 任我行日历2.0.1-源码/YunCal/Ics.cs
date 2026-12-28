using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace YunCal;

public static class Ics
{
	private class VEvent
	{
		public Dictionary<string, (string prm, string val)> P = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);

		public List<(string prm, string val)> ExDates = new List<(string, string)>();
	}

	private static Dictionary<DateTime, List<CalEvent>> _byDay = new Dictionary<DateTime, List<CalEvent>>();

	private static readonly HashSet<string> _fired = new HashSet<string>();

	private static volatile bool _busy;

	private static DateTime _lastCheck;

	private static readonly Dictionary<string, string> IanaToWin = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["Asia/Shanghai"] = "China Standard Time",
		["Asia/Chongqing"] = "China Standard Time",
		["Asia/Harbin"] = "China Standard Time",
		["Asia/Urumqi"] = "Central Asia Standard Time",
		["Asia/Hong_Kong"] = "China Standard Time",
		["Asia/Macau"] = "China Standard Time",
		["Asia/Taipei"] = "Taipei Standard Time",
		["Asia/Tokyo"] = "Tokyo Standard Time",
		["Asia/Seoul"] = "Korea Standard Time",
		["Asia/Singapore"] = "Singapore Standard Time",
		["Asia/Kolkata"] = "India Standard Time",
		["Asia/Dubai"] = "Arabian Standard Time",
		["Asia/Bangkok"] = "SE Asia Standard Time",
		["Australia/Sydney"] = "AUS Eastern Standard Time",
		["Europe/London"] = "GMT Standard Time",
		["Europe/Paris"] = "Romance Standard Time",
		["Europe/Berlin"] = "W. Europe Standard Time",
		["Europe/Moscow"] = "Russian Standard Time",
		["America/New_York"] = "Eastern Standard Time",
		["America/Chicago"] = "Central Standard Time",
		["America/Denver"] = "Mountain Standard Time",
		["America/Los_Angeles"] = "Pacific Standard Time",
		["America/Toronto"] = "Eastern Standard Time",
		["UTC"] = "UTC",
		["Etc/UTC"] = "UTC",
		["GMT"] = "UTC",
		["Etc/GMT"] = "UTC"
	};

	private static readonly Dictionary<string, TimeZoneInfo> _tzCache = new Dictionary<string, TimeZoneInfo>(StringComparer.OrdinalIgnoreCase);

	private static readonly string[] Wd = new string[7] { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };

	public static bool Busy => _busy;

	public static event Action Changed;

	public static List<CalEvent> On(DateTime d)
	{
		if (!_byDay.TryGetValue(d.Date, out List<CalEvent> value))
		{
			return new List<CalEvent>();
		}
		return value;
	}

	public static bool Any(DateTime d)
	{
		return _byDay.ContainsKey(d.Date);
	}

	private static string CacheFile(string url)
	{
		using SHA1 sHA = SHA1.Create();
		byte[] array = sHA.ComputeHash(Encoding.UTF8.GetBytes(url.Trim()));
		string text = Paths.File("ics");
		try
		{
			Directory.CreateDirectory(text);
		}
		catch
		{
		}
		return Path.Combine(text, BitConverter.ToString(array, 0, 8).Replace("-", "").ToLowerInvariant() + ".ics");
	}

	public static string NormalizeUrl(string u)
	{
		u = (u ?? "").Trim();
		if (u.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
		{
			u = "https://" + u.Substring(9);
		}
		if (u.StartsWith("webcals://", StringComparison.OrdinalIgnoreCase))
		{
			u = "https://" + u.Substring(10);
		}
		return u;
	}

	public static void Init(AppSettings s)
	{
		Task.Run(() =>
		{
			try
			{
				Rebuild(s);
			}
			catch (Exception ex)
			{
				Paths.Log("订阅日历：" + ex.Message);
			}
		});
	}

	public static bool Due(AppSettings s)
	{
		if (_busy || s.IcsSubs.Count == 0 || (DateTime.Now - _lastCheck).TotalMinutes < 10.0)
		{
			return false;
		}
		int hours = Math.Max(1, s.IcsHours);
		return s.IcsSubs.Any((IcsSub x) => x.Enabled && (DateTime.Now - x.LastOk).TotalHours >= (double)hours);
	}

	public static async Task RefreshAsync(AppSettings s, bool force = false)
	{
		if (_busy)
		{
			return;
		}
		_busy = true;
		_lastCheck = DateTime.Now;
		try
		{
			List<IcsSub> subs = s.IcsSubs.ToList();
			int hours = Math.Max(1, s.IcsHours);
			await Task.Run(async () =>
			{
				using HttpClient http = Net.CreateClient();
				http.Timeout = TimeSpan.FromSeconds(40.0);
				foreach (IcsSub sub in subs)
				{
					if (sub.Enabled)
					{
						string file = CacheFile(NormalizeUrl(sub.Url));
						if (force || !File.Exists(file) || !((DateTime.Now - sub.LastOk).TotalHours < (double)hours))
						{
							try
							{
								byte[] bytes = await http.GetByteArrayAsync(NormalizeUrl(sub.Url)).ConfigureAwait(continueOnCapturedContext: false);
								string text = Encoding.UTF8.GetString(bytes).TrimStart('\ufeff');
								if (text.IndexOf("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase) < 0)
								{
									throw new Exception("返回的内容不是 ICS 日历（请确认是订阅地址，而不是网页地址）");
								}
								File.WriteAllText(file, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
								sub.LastOk = DateTime.Now;
								sub.LastError = "";
							}
							catch (Exception ex)
							{
								sub.LastError = ((ex is TaskCanceledException) ? "连接超时" : ex.Message);
								Paths.Log("订阅日历「" + sub.Name + "」：" + sub.LastError);
							}
						}
					}
				}
				Rebuild(s);
			}).ConfigureAwait(continueOnCapturedContext: true);
			try
			{
				s.Save();
			}
			catch
			{
			}
		}
		finally
		{
			_busy = false;
		}
	}

	private static void Rebuild(AppSettings s)
	{
		Dictionary<DateTime, List<CalEvent>> dictionary = new Dictionary<DateTime, List<CalEvent>>();
		DateTime dateTime = DateTime.Today.AddDays(-400.0);
		DateTime to = DateTime.Today.AddDays(800.0);
		foreach (IcsSub item2 in s.IcsSubs.ToList())
		{
			if (!item2.Enabled)
			{
				continue;
			}
			string path = CacheFile(NormalizeUrl(item2.Url));
			if (!File.Exists(path))
			{
				continue;
			}
			int num = 0;
			try
			{
				foreach (var (key, item) in Parse(File.ReadAllText(path), item2, dateTime, to))
				{
					if (!dictionary.TryGetValue(key, out var value))
					{
						value = (dictionary[key] = new List<CalEvent>());
					}
					value.Add(item);
					num++;
				}
				item2.Count = num;
			}
			catch (Exception ex)
			{
				item2.LastError = "解析失败：" + ex.Message;
				Paths.Log("订阅日历「" + item2.Name + "」解析：" + ex.Message);
			}
		}
		foreach (List<CalEvent> value2 in dictionary.Values)
		{
			value2.Sort((CalEvent a, CalEvent b) => string.CompareOrdinal(a.Time, b.Time));
		}
		_byDay = dictionary;
		try
		{
			Changed?.Invoke();
		}
		catch
		{
		}
	}

	private static string Key(CalEvent e)
	{
		return e.Source + "|" + e.Title + "|" + e.Date.ToString("yyyyMMdd") + e.Time;
	}

	public static bool Fired(CalEvent e)
	{
		lock (_fired)
		{
			return _fired.Contains(Key(e));
		}
	}

	public static void SetFired(CalEvent e)
	{
		lock (_fired)
		{
			_fired.Add(Key(e));
		}
	}

	public static List<(DateTime day, CalEvent ev)> Parse(string text, IcsSub sub, DateTime from, DateTime to)
	{
		text = text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n ", "")
			.Replace("\n\t", "");
		List<VEvent> list = new List<VEvent>();
		VEvent vEvent = null;
		int num = 0;
		string[] array = text.Split('\n');
		foreach (string text2 in array)
		{
			if (text2.Length == 0)
			{
				continue;
			}
			if (text2.StartsWith("BEGIN:", StringComparison.OrdinalIgnoreCase))
			{
				if (vEvent != null)
				{
					num++;
				}
				else if (text2.Substring(6).Trim().Equals("VEVENT", StringComparison.OrdinalIgnoreCase))
				{
					vEvent = new VEvent();
					num = 0;
				}
			}
			else if (text2.StartsWith("END:", StringComparison.OrdinalIgnoreCase))
			{
				if (vEvent != null)
				{
					if (num > 0)
					{
						num--;
						continue;
					}
					list.Add(vEvent);
					vEvent = null;
				}
			}
			else
			{
				if (vEvent == null || num > 0)
				{
					continue;
				}
				int num2 = -1;
				bool flag = false;
				for (int j = 0; j < text2.Length; j++)
				{
					if (text2[j] == '"')
					{
						flag = !flag;
					}
					else if (text2[j] == ':' && !flag)
					{
						num2 = j;
						break;
					}
				}
				if (num2 > 0)
				{
					string text3 = text2.Substring(0, num2);
					string item = text2.Substring(num2 + 1);
					int num3 = text3.IndexOf(';');
					string text4 = ((num3 < 0) ? text3 : text3.Substring(0, num3)).Trim().ToUpperInvariant();
					string item2 = ((num3 < 0) ? "" : text3.Substring(num3 + 1));
					if (text4 == "EXDATE")
					{
						vEvent.ExDates.Add((item2, item));
					}
					else if (!vEvent.P.ContainsKey(text4))
					{
						vEvent.P[text4] = (item2, item);
					}
				}
			}
		}
		Dictionary<string, HashSet<DateTime>> dictionary = new Dictionary<string, HashSet<DateTime>>();
		foreach (VEvent item7 in list)
		{
			if (!item7.P.TryGetValue("RECURRENCE-ID", out (string, string) value) || !item7.P.TryGetValue("UID", out (string, string) value2))
			{
				continue;
			}
			DateTime? item3 = ParseDt(value.Item2, value.Item1).Item1;
			if (item3.HasValue)
			{
				if (!dictionary.TryGetValue(value2.Item2, out var value3))
				{
					value3 = (dictionary[value2.Item2] = new HashSet<DateTime>());
				}
				value3.Add(item3.Value.Date);
			}
		}
		List<(DateTime, CalEvent)> list2 = new List<(DateTime, CalEvent)>();
		foreach (VEvent item8 in list)
		{
			if ((item8.P.TryGetValue("STATUS", out (string, string) value4) && value4.Item2.Trim().Equals("CANCELLED", StringComparison.OrdinalIgnoreCase)) || !item8.P.TryGetValue("DTSTART", out (string, string) value5))
			{
				continue;
			}
			var (dateTime, flag2) = ParseDt(value5.Item2, value5.Item1);
			if (!dateTime.HasValue)
			{
				continue;
			}
			string text5 = (item8.P.TryGetValue("SUMMARY", out (string, string) value6) ? Unescape(value6.Item2) : "（无标题）");
			if (text5.Length == 0)
			{
				text5 = "（无标题）";
			}
			int num4 = 1;
			if (flag2 && item8.P.TryGetValue("DTEND", out (string, string) value7))
			{
				DateTime? item4 = ParseDt(value7.Item2, value7.Item1).Item1;
				if (item4.HasValue)
				{
					num4 = Math.Max(1, Math.Min(60, (int)(item4.Value.Date - dateTime.Value.Date).TotalDays));
				}
			}
			HashSet<DateTime> hashSet2 = new HashSet<DateTime>();
			foreach (var exDate in item8.ExDates)
			{
				string item5 = exDate.prm;
				array = exDate.val.Split(',');
				for (int i = 0; i < array.Length; i++)
				{
					DateTime? item6 = ParseDt(array[i].Trim(), item5).Item1;
					if (item6.HasValue)
					{
						hashSet2.Add(item6.Value.Date);
					}
				}
			}
			bool flag3 = item8.P.ContainsKey("RECURRENCE-ID");
			if (!flag3 && item8.P.TryGetValue("UID", out (string, string) value8) && dictionary.TryGetValue(value8.Item2, out var value9))
			{
				hashSet2.UnionWith(value9);
			}
			IEnumerable<DateTime> enumerable2;
			if (!item8.P.TryGetValue("RRULE", out (string, string) value10) || flag3)
			{
				IEnumerable<DateTime> enumerable = new DateTime[1] { dateTime.Value.Date };
				enumerable2 = enumerable;
			}
			else
			{
				enumerable2 = Expand(dateTime.Value, value10.Item2, from, to);
			}
			string text6 = (flag2 ? "" : dateTime.Value.ToString("HH:mm"));
			foreach (DateTime item9 in enumerable2)
			{
				if (hashSet2.Contains(item9))
				{
					continue;
				}
				for (int k = 0; k < num4; k++)
				{
					DateTime dateTime2 = item9.AddDays(k);
					if (!(dateTime2 < from) && !(dateTime2 > to))
					{
						list2.Add((dateTime2, new CalEvent
						{
							Id = "ics",
							Title = ((num4 > 1) ? $"{text5}（{k + 1}/{num4}）" : text5),
							Date = dateTime2,
							Time = ((k == 0) ? text6 : ""),
							Source = sub.Name,
							Remind = sub.Remind
						}));
					}
				}
			}
		}
		return list2;
	}

	internal static string Unescape(string s)
	{
		return s.Replace("\\n", " ").Replace("\\N", " ").Replace("\\,", ",")
			.Replace("\\;", ";")
			.Replace("\\\\", "\\")
			.Trim();
	}

	internal static (DateTime?, bool) ParseDt(string v, string prm)
	{
		v = v.Trim();
		if (v.Length == 8 || (prm.IndexOf("VALUE=DATE", StringComparison.OrdinalIgnoreCase) >= 0 && v.Length == 8))
		{
			if (!DateTime.TryParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
			{
				return (null, false);
			}
			return (result, true);
		}
		bool flag = v.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
		if (!DateTime.TryParseExact(flag ? v.Substring(0, v.Length - 1) : v, new string[2] { "yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var result2))
		{
			return (null, false);
		}
		if (flag)
		{
			return (DateTime.SpecifyKind(result2, DateTimeKind.Utc).ToLocalTime(), false);
		}
		string text = Param(prm, "TZID");
		if (text != null)
		{
			TimeZoneInfo timeZoneInfo = FindTz(text);
			if (timeZoneInfo != null)
			{
				try
				{
					return (TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(result2, DateTimeKind.Unspecified), timeZoneInfo, TimeZoneInfo.Local), false);
				}
				catch
				{
				}
			}
		}
		return (result2, false);
	}

	private static string Param(string prm, string name)
	{
		string[] array = prm.Split(';');
		foreach (string text in array)
		{
			int num = text.IndexOf('=');
			if (num > 0 && text.Substring(0, num).Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				return text.Substring(num + 1).Trim().Trim('"');
			}
		}
		return null;
	}

	private static TimeZoneInfo FindTz(string id)
	{
		lock (_tzCache)
		{
			if (_tzCache.TryGetValue(id, out TimeZoneInfo value))
			{
				return value;
			}
			TimeZoneInfo timeZoneInfo = null;
			string[] array = new string[2]
			{
				IanaToWin.TryGetValue(id, out string value2) ? value2 : null,
				id
			};
			foreach (string text in array)
			{
				if (text != null)
				{
					try
					{
						timeZoneInfo = TimeZoneInfo.FindSystemTimeZoneById(text);
					}
					catch
					{
						continue;
					}
					break;
				}
			}
			if (timeZoneInfo == null && (id.IndexOf("China", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("Beijing", StringComparison.OrdinalIgnoreCase) >= 0))
			{
				try
				{
					timeZoneInfo = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
				}
				catch
				{
				}
			}
			return _tzCache[id] = timeZoneInfo;
		}
	}

	private static IEnumerable<DateTime> Expand(DateTime start, string rule, DateTime from, DateTime to)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string[] array = rule.Split(';');
		foreach (string text in array)
		{
			int num = text.IndexOf('=');
			if (num > 0)
			{
				dictionary[text.Substring(0, num).Trim()] = text.Substring(num + 1).Trim();
			}
		}
		string freq = (dictionary.TryGetValue("FREQ", out var value) ? value.ToUpperInvariant() : "");
		int interval = ((!dictionary.TryGetValue("INTERVAL", out var value2) || !int.TryParse(value2, out var result) || result <= 0) ? 1 : result);
		int count = ((dictionary.TryGetValue("COUNT", out var value3) && int.TryParse(value3, out var result2)) ? result2 : 0);
		DateTime dateTime = DateTime.MaxValue;
		if (dictionary.TryGetValue("UNTIL", out var value4))
		{
			DateTime? item = ParseDt(value4, "").Item1;
			if (item.HasValue)
			{
				dateTime = item.Value.Date;
			}
		}
		List<(int n, DayOfWeek wd)> byDay = new List<(int, DayOfWeek)>();
		if (dictionary.TryGetValue("BYDAY", out var value5))
		{
			array = value5.Split(',');
			for (int i = 0; i < array.Length; i++)
			{
				string text2 = array[i].Trim().ToUpperInvariant();
				if (text2.Length >= 2)
				{
					int num2 = Array.IndexOf(Wd, text2.Substring(text2.Length - 2));
					if (num2 >= 0)
					{
						int.TryParse(text2.Substring(0, text2.Length - 2), out var result3);
						byDay.Add((result3, (DayOfWeek)num2));
					}
				}
			}
		}
		List<int> byMonthDay = new List<int>();
		if (dictionary.TryGetValue("BYMONTHDAY", out var value6))
		{
			array = value6.Split(',');
			for (int i = 0; i < array.Length; i++)
			{
				if (int.TryParse(array[i].Trim(), out var result4))
				{
					byMonthDay.Add(result4);
				}
			}
		}
		List<int> byMonth = new List<int>();
		if (dictionary.TryGetValue("BYMONTH", out var value7))
		{
			array = value7.Split(',');
			for (int i = 0; i < array.Length; i++)
			{
				if (int.TryParse(array[i].Trim(), out var result5))
				{
					byMonth.Add(result5);
				}
			}
		}
		DateTime s0 = start.Date;
		DateTime end = ((to < dateTime) ? to : dateTime);
		DateTime d = ((count > 0 || s0 >= from) ? s0 : from);
		int emitted = 0;
		int guard = 0;
		while (d <= end && guard++ < 40000)
		{
			bool flag = false;
			switch (freq)
			{
			case "DAILY":
				flag = (d - s0).Days % interval == 0 && (byDay.Count == 0 || byDay.Any(((int n, DayOfWeek wd) b) => b.wd == d.DayOfWeek)) && (byMonth.Count == 0 || byMonth.Contains(d.Month));
				break;
			case "WEEKLY":
				flag = (WeekStart(d) - WeekStart(s0)).Days / 7 % interval == 0 && ((byDay.Count > 0) ? byDay.Any(((int n, DayOfWeek wd) b) => b.wd == d.DayOfWeek) : (d.DayOfWeek == s0.DayOfWeek));
				break;
			case "MONTHLY":
				flag = ((d.Year - s0.Year) * 12 + d.Month - s0.Month) % interval == 0 && MonthDayRule(d) && (byMonth.Count == 0 || byMonth.Contains(d.Month));
				break;
			case "YEARLY":
				flag = (d.Year - s0.Year) % interval == 0 && ((byMonth.Count > 0) ? byMonth.Contains(d.Month) : (d.Month == s0.Month)) && ((byDay.Count > 0 || byMonthDay.Count > 0) ? MonthDayRule(d) : (d.Day == s0.Day));
				break;
			default:
				if (d == s0)
				{
					flag = true;
				}
				break;
			}
			if (d < s0)
			{
				flag = false;
			}
			if (flag)
			{
				emitted++;
				if (d >= from)
				{
					yield return d;
				}
				if (count > 0 && emitted >= count)
				{
					break;
				}
			}
			if (freq == "" && d >= s0)
			{
				break;
			}
			d = d.AddDays(1.0);
		}
		bool MonthDayRule(DateTime x)
		{
			int dim = DateTime.DaysInMonth(x.Year, x.Month);
			if (byDay.Count > 0)
			{
				return byDay.Any(((int n, DayOfWeek wd) b) =>
				{
					if (x.DayOfWeek != b.wd)
					{
						return false;
					}
					if (b.n == 0)
					{
						return true;
					}
					int num3 = (x.Day - 1) / 7 + 1;
					int num4 = (dim - x.Day) / 7 + 1;
					return (b.n <= 0) ? (num4 == -b.n) : (num3 == b.n);
				});
			}
			if (byMonthDay.Count > 0)
			{
				return byMonthDay.Any((int m) => (m <= 0) ? (x.Day == dim + m + 1) : (x.Day == m));
			}
			return x.Day == s0.Day;
		}
		static DateTime WeekStart(DateTime x)
		{
			return x.AddDays(-((int)(x.DayOfWeek + 6) % 7));
		}
	}
}
