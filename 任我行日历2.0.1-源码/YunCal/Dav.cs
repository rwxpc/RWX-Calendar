using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace YunCal;

public static class Dav
{
	public class MapItem
	{
		public string Href { get; set; } = "";

		public string Etag { get; set; } = "";

		public string Hash { get; set; } = "";
	}

	private static HttpClient _http;

	public static string LastWebDav = "";

	public static string LastCalDav = "";

	private static int _busy;

	public static SynchronizationContext Ui;

	public static HttpClient Http => _http ?? (_http = Net.CreateClient());

	private static string MapFile => Paths.File("caldav.json");

	public static event Action Changed;

	public static string Unprotect(string v)
	{
		try
		{
			return (v != null && v.StartsWith("enc:")) ? Encoding.UTF8.GetString(Convert.FromBase64String(v.Substring(4)).Select((byte b, int i) => (byte)(b ^ (90 + i % 13))).ToArray()) : (v ?? "");
		}
		catch
		{
			return "";
		}
	}

	public static string Protect(string v)
	{
		if (!string.IsNullOrEmpty(v))
		{
			return "enc:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(v).Select((byte b, int i) => (byte)(b ^ (90 + i % 13))).ToArray());
		}
		return "";
	}

	private static HttpRequestMessage Req(string method, string url, string user, string pass, string body = null, string ctype = null)
	{
		HttpRequestMessage httpRequestMessage = new HttpRequestMessage(new HttpMethod(method), url);
		if (!string.IsNullOrEmpty(user))
		{
			httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(user + ":" + pass)));
		}
		if (body != null)
		{
			httpRequestMessage.Content = new StringContent(body, Encoding.UTF8, ctype ?? "application/octet-stream");
		}
		return httpRequestMessage;
	}

	private static async Task<(int code, string body, string etag)> Send(string method, string url, string user, string pass, string body = null, string ctype = null, Action<HttpRequestMessage> extra = null)
	{
		using HttpRequestMessage req = Req(method, url, user, pass, body, ctype);
		extra?.Invoke(req);
		using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(25.0));
		using HttpResponseMessage resp = await Http.SendAsync(req, cts.Token);
		string item = await resp.Content.ReadAsStringAsync();
		return (code: (int)resp.StatusCode, body: item, etag: resp.Headers.ETag?.Tag ?? "");
	}

	public static void Tick(AppSettings s, DateTime now)
	{
		if (s.WebDavOn && !string.IsNullOrWhiteSpace(s.WebDavUrl) && (now - s.WebDavLast).TotalMinutes >= (double)Math.Max(5, s.WebDavMinutes))
		{
			WebDavSync(s);
		}
		if (s.CalDavOn && !string.IsNullOrWhiteSpace(s.CalDavUrl) && (now - s.CalDavLast).TotalMinutes >= (double)Math.Max(5, s.CalDavMinutes))
		{
			CalDavSync(s);
		}
	}

	private static string FileUrl(AppSettings s)
	{
		string text = s.WebDavUrl.Trim();
		if (!text.EndsWith("/"))
		{
			text += "/";
		}
		return text + "longrili-sync.json";
	}

	public static async Task<string> WebDavSync(AppSettings s)
	{
		if (Interlocked.Exchange(ref _busy, 1) == 1)
		{
			return "正在同步…";
		}
		string text3;
		try
		{
			s.WebDavLast = DateTime.Now;
			string user = s.WebDavUser;
			string pass = Unprotect(s.WebDavPass);
			string url = FileUrl(s);
			try
			{
				string text = s.WebDavUrl.Trim();
				if (!text.EndsWith("/"))
				{
					text += "/";
				}
				await Send("MKCOL", text, user, pass);
			}
			catch
			{
			}
			var (num, text2, _) = await Send("GET", url, user, pass);
			if (num == 401)
			{
				throw new Exception("账号或应用密码不对（坚果云要用“第三方应用密码”）");
			}
			string merged = "";
			if (num == 200 && text2.Length > 0)
			{
				JsonNode o = JsonNode.Parse(text2.TrimStart('\ufeff'));
				if (o?["format"]?.ToString() == "longrili-sync")
				{
					await UiInvoke(() =>
					{
						SyncData.Apply(s, o, replace: false);
						merged = "已合并远端数据，";
					});
				}
			}
			else if (num != 404)
			{
				throw new Exception("下载失败（HTTP " + num + "）");
			}
			string mine = null;
			await UiInvoke(() =>
			{
				mine = SyncData.Build(s);
			});
			int item = (await Send("PUT", url, user, pass, mine, "application/json")).Item1;
			if (item >= 300)
			{
				throw new Exception("上传失败（HTTP " + item + "）");
			}
			text3 = $"{DateTime.Now:M月d日 HH:mm} 同步成功：{merged}已上传本机数据";
		}
		catch (Exception ex)
		{
			text3 = $"{DateTime.Now:M月d日 HH:mm} 同步失败：{ex.Message}";
			Paths.Log("WebDAV " + ex.Message);
		}
		finally
		{
			Interlocked.Exchange(ref _busy, 0);
		}
		LastWebDav = text3;
		s.WebDavStatus = text3;
		try
		{
			s.Save();
		}
		catch
		{
		}
		try
		{
			Changed?.Invoke();
		}
		catch
		{
		}
		return text3;
	}

	private static Task UiInvoke(Action a)
	{
		TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
		if (Ui == null)
		{
			try
			{
				a();
				tcs.SetResult(result: true);
			}
			catch (Exception exception)
			{
				tcs.SetException(exception);
			}
			return tcs.Task;
		}
		Ui.Post((object? _) =>
		{
			try
			{
				a();
				tcs.SetResult(result: true);
			}
			catch (Exception exception2)
			{
				tcs.SetException(exception2);
			}
		}, null);
		return tcs.Task;
	}

	private static Dictionary<string, MapItem> LoadMap()
	{
		try
		{
			return JsonSerializer.Deserialize<Dictionary<string, MapItem>>(File.ReadAllText(MapFile)) ?? new Dictionary<string, MapItem>();
		}
		catch
		{
			return new Dictionary<string, MapItem>();
		}
	}

	private static void SaveMap(Dictionary<string, MapItem> m)
	{
		try
		{
			Paths.WriteAtomic(MapFile, JsonSerializer.Serialize(m));
		}
		catch
		{
		}
	}

	private static string Hash(CalEvent e)
	{
		return $"{e.Title}|{e.Date:yyyyMMdd}|{e.Time}|{(int)e.Repeat}|{e.LunarMonth}|{e.LunarDay}|{string.Join(",", ((e.Reminders == null || e.Reminders.Count == 0) ? new List<int> { 0 } : e.Reminders).OrderBy((int x) => x))}";
	}

	private static string Esc(string s)
	{
		return (s ?? "").Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,")
			.Replace("\n", "\\n");
	}

	public static string VEvent(CalEvent e, bool wrap = true)
	{
		StringBuilder stringBuilder = new StringBuilder();
		if (wrap)
		{
			stringBuilder.Append("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Longrili//CN\r\nCALSCALE:GREGORIAN\r\n");
		}
		stringBuilder.Append("BEGIN:VEVENT\r\n");
		stringBuilder.Append("UID:").Append(e.Id).Append("\r\n");
		stringBuilder.Append("DTSTAMP:").Append(DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'")).Append("\r\n");
		stringBuilder.Append("SUMMARY:").Append(Esc(e.Title)).Append("\r\n");
		if (e.Private)
		{
			stringBuilder.Append("CLASS:PRIVATE\r\n");
		}
		if (string.IsNullOrEmpty(e.Time))
		{
			stringBuilder.Append("DTSTART;VALUE=DATE:").Append(e.Date.ToString("yyyyMMdd")).Append("\r\n");
			stringBuilder.Append("DTEND;VALUE=DATE:").Append(e.Date.AddDays(1.0).ToString("yyyyMMdd")).Append("\r\n");
		}
		else
		{
			DateTime dateTime = e.Date.Date + (TimeSpan.TryParse(e.Time, out var result) ? result : TimeSpan.Zero);
			stringBuilder.Append("DTSTART:").Append(dateTime.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'")).Append("\r\n");
			stringBuilder.Append("DTEND:").Append(dateTime.AddHours(1.0).ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'")).Append("\r\n");
		}
		string text = e.Repeat switch
		{
			Repeat.Daily => "FREQ=DAILY", 
			Repeat.Weekly => "FREQ=WEEKLY", 
			Repeat.Monthly => "FREQ=MONTHLY", 
			Repeat.Yearly => "FREQ=YEARLY", 
			Repeat.Workday => "FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR", 
			_ => null, 
		};
		if (text != null)
		{
			stringBuilder.Append("RRULE:").Append(text).Append("\r\n");
		}
		if (e.Repeat == Repeat.LunarYearly || e.Repeat == Repeat.Workday)
		{
			stringBuilder.Append("X-LONGRILI-REPEAT:").Append((int)e.Repeat).Append(';')
				.Append(e.LunarMonth)
				.Append(';')
				.Append(e.LunarDay)
				.Append("\r\n");
		}
		foreach (int item in e.Reminders ?? new List<int> { 0 })
		{
			if (item >= 0)
			{
				stringBuilder.Append("BEGIN:VALARM\r\nACTION:DISPLAY\r\nDESCRIPTION:").Append(Esc(e.Title)).Append("\r\nTRIGGER:-PT")
					.Append(item)
					.Append("M\r\nEND:VALARM\r\n");
			}
		}
		stringBuilder.Append("END:VEVENT\r\n");
		if (wrap)
		{
			stringBuilder.Append("END:VCALENDAR\r\n");
		}
		return stringBuilder.ToString();
	}

	private static CalEvent FromIcs(string ics, out string uid)
	{
		uid = null;
		ics = ics.Replace("\r\n", "\n").Replace("\n ", "").Replace("\n\t", "");
		Dictionary<string, (string, string)> dictionary = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
		List<int> list = new List<int>();
		bool flag = false;
		bool flag2 = false;
		bool flag3 = false;
		string[] array = ics.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].TrimEnd('\r');
			if ((text.Length == 0) | flag3)
			{
				continue;
			}
			if (text.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
			{
				flag = true;
				dictionary.Clear();
				list.Clear();
			}
			else if (text.Equals("BEGIN:VALARM", StringComparison.OrdinalIgnoreCase))
			{
				flag2 = true;
			}
			else if (text.Equals("END:VALARM", StringComparison.OrdinalIgnoreCase))
			{
				flag2 = false;
			}
			else if (text.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
			{
				if (!dictionary.ContainsKey("RECURRENCE-ID"))
				{
					flag3 = true;
				}
				flag = false;
			}
			else
			{
				if (!flag)
				{
					continue;
				}
				int num = text.IndexOf(':');
				if (num <= 0)
				{
					continue;
				}
				string text2 = text.Substring(0, num);
				string text3 = text.Substring(num + 1);
				int num2 = text2.IndexOf(';');
				string text4 = ((num2 < 0) ? text2 : text2.Substring(0, num2)).ToUpperInvariant();
				string item = ((num2 < 0) ? "" : text2.Substring(num2 + 1));
				if (flag2)
				{
					if (text4 == "TRIGGER")
					{
						Match match = Regex.Match(text3, "^-?P(?:(\\d+)W)?(?:(\\d+)D)?(?:T(?:(\\d+)H)?(?:(\\d+)M)?(?:\\d+S)?)?$");
						if (match.Success)
						{
							list.Add((match.Groups[1].Success ? (int.Parse(match.Groups[1].Value) * 10080) : 0) + (match.Groups[2].Success ? (int.Parse(match.Groups[2].Value) * 1440) : 0) + (match.Groups[3].Success ? (int.Parse(match.Groups[3].Value) * 60) : 0) + (match.Groups[4].Success ? int.Parse(match.Groups[4].Value) : 0));
						}
					}
				}
				else if (!dictionary.ContainsKey(text4))
				{
					dictionary[text4] = (item, text3);
				}
			}
		}
		if (!flag3 || !dictionary.TryGetValue("UID", out var value) || !dictionary.TryGetValue("DTSTART", out var value2))
		{
			return null;
		}
		uid = value.Item2.Trim();
		var (dateTime, flag4) = Ics.ParseDt(value2.Item2, value2.Item1);
		if (!dateTime.HasValue)
		{
			return null;
		}
		CalEvent calEvent = new CalEvent
		{
			Id = uid,
			Title = (dictionary.TryGetValue("SUMMARY", out var value3) ? Ics.Unescape(value3.Item2) : "（无标题）"),
			Date = dateTime.Value.Date,
			Time = (flag4 ? "" : dateTime.Value.ToString("HH:mm"))
		};
		if (dictionary.TryGetValue("RRULE", out var value4))
		{
			string text5 = value4.Item2.ToUpperInvariant();
			calEvent.Repeat = (text5.Contains("FREQ=DAILY") ? Repeat.Daily : ((!text5.Contains("FREQ=WEEKLY")) ? (text5.Contains("FREQ=MONTHLY") ? Repeat.Monthly : (text5.Contains("FREQ=YEARLY") ? Repeat.Yearly : Repeat.None)) : (text5.Contains("BYDAY=MO,TU,WE,TH,FR") ? Repeat.Workday : Repeat.Weekly)));
		}
		if (dictionary.TryGetValue("X-LONGRILI-REPEAT", out var value5))
		{
			string[] array2 = value5.Item2.Split(';');
			if (array2.Length >= 3 && int.TryParse(array2[0], out var result))
			{
				calEvent.Repeat = (Repeat)Math.Clamp(result, 0, 6);
				int.TryParse(array2[1], out var result2);
				int.TryParse(array2[2], out var result3);
				calEvent.LunarMonth = result2;
				calEvent.LunarDay = result3;
			}
		}
		if (list.Count > 0)
		{
			calEvent.Reminders = (from x in list.Distinct()
				orderby x
				select x).ToList();
		}
		return calEvent;
	}

	public static async Task<string> CalDavSync(AppSettings s)
	{
		if (Interlocked.Exchange(ref _busy, 1) == 1)
		{
			return "正在同步…";
		}
		string text7;
		try
		{
			s.CalDavLast = DateTime.Now;
			string user = s.CalDavUser;
			string pass = Unprotect(s.CalDavPass);
			string baseUrl = s.CalDavUrl.Trim();
			if (!baseUrl.EndsWith("/"))
			{
				baseUrl += "/";
			}
			Uri baseUri = new Uri(baseUrl);
			var (num, text, _) = await Send("REPORT", baseUrl, user, pass, "<?xml version=\"1.0\" encoding=\"utf-8\"?><c:calendar-query xmlns:d=\"DAV:\" xmlns:c=\"urn:ietf:params:xml:ns:caldav\"><d:prop><d:getetag/><c:calendar-data/></d:prop><c:filter><c:comp-filter name=\"VCALENDAR\"><c:comp-filter name=\"VEVENT\"/></c:comp-filter></c:filter></c:calendar-query>", "application/xml; charset=utf-8", (HttpRequestMessage r) =>
			{
				r.Headers.TryAddWithoutValidation("Depth", "1");
			});
			switch (num)
			{
			case 401:
				throw new Exception("账号或密码不对（多数服务要用“应用专用密码 / 客户端专用密码”）");
			default:
				throw new Exception("读取日历失败（HTTP " + num + "），请确认填的是日历地址");
			case 207:
			{
				XNamespace xNamespace = "DAV:";
				XNamespace xNamespace2 = "urn:ietf:params:xml:ns:caldav";
				Dictionary<string, (string href, string etag, CalEvent ev)> remote = new Dictionary<string, (string, string, CalEvent)>();
				foreach (XElement item2 in XDocument.Parse(text).Descendants(xNamespace + "response"))
				{
					string relativeUri = item2.Element(xNamespace + "href")?.Value ?? "";
					string item = item2.Descendants(xNamespace + "getetag").FirstOrDefault()?.Value ?? "";
					string text2 = item2.Descendants(xNamespace2 + "calendar-data").FirstOrDefault()?.Value ?? "";
					if (text2.Length != 0)
					{
						CalEvent calEvent = FromIcs(text2, out string uid);
						if (calEvent != null && uid != null)
						{
							remote[uid] = (new Uri(baseUri, relativeUri).ToString(), item, calEvent);
						}
					}
				}
				Dictionary<string, MapItem> map = LoadMap();
				int up = 0;
				int down = 0;
				int del = 0;
				List<CalEvent> pull = new List<CalEvent>();
				List<string> removeLocal = new List<string>();
				List<CalEvent> local = null;
				await UiInvoke(() =>
				{
					local = EventStore.All.ToList();
				});
				Dictionary<string, CalEvent> localById = (from e in local
					group e by e.Id).ToDictionary((IGrouping<string, CalEvent> g) => g.Key, (IGrouping<string, CalEvent> g) => g.First());
				foreach (KeyValuePair<string, (string, string, CalEvent)> item3 in remote)
				{
					item3.Deconstruct(out var key, out var value);
					(string, string, CalEvent) tuple2 = value;
					string uid2 = key;
					var (text3, text4, calEvent2) = tuple2;
					localById.TryGetValue(uid2, out var le);
					if (map.TryGetValue(uid2, out MapItem mi))
					{
						if (le == null)
						{
							await Send("DELETE", text3, user, pass);
							map.Remove(uid2);
							del++;
							continue;
						}
						if (mi.Etag == "?")
						{
							mi.Etag = text4;
							if (Hash(le) == mi.Hash)
							{
								continue;
							}
						}
						bool flag = text4 != mi.Etag;
						bool flag2 = Hash(le) != mi.Hash;
						if (flag)
						{
							pull.Add(calEvent2);
							mi.Etag = text4;
							mi.Hash = Hash(calEvent2);
							down++;
						}
						else if (flag2)
						{
							var (num2, _, text5) = await Send("PUT", text3, user, pass, VEvent(le), "text/calendar; charset=utf-8");
							if (num2 < 300)
							{
								mi.Etag = ((text5.Length > 0) ? text5 : "?");
								mi.Hash = Hash(le);
								up++;
							}
						}
					}
					else
					{
						pull.Add(calEvent2);
						map[uid2] = new MapItem
						{
							Href = text3,
							Etag = text4,
							Hash = Hash(calEvent2)
						};
						down++;
					}
					le = null;
					mi = null;
				}
				foreach (CalEvent le in local)
				{
					if (remote.ContainsKey(le.Id))
					{
						continue;
					}
					if (map.ContainsKey(le.Id))
					{
						removeLocal.Add(le.Id);
						map.Remove(le.Id);
						del++;
						continue;
					}
					string uid2 = baseUrl + Uri.EscapeDataString(le.Id) + ".ics";
					var (num3, _, text6) = await Send("PUT", uid2, user, pass, VEvent(le), "text/calendar; charset=utf-8", (HttpRequestMessage r) =>
					{
						r.Headers.TryAddWithoutValidation("If-None-Match", "*");
					});
					if (num3 < 300)
					{
						map[le.Id] = new MapItem
						{
							Href = uid2,
							Etag = ((text6.Length > 0) ? text6 : "?"),
							Hash = Hash(le)
						};
						up++;
					}
				}
				await UiInvoke(() =>
				{
					foreach (CalEvent ev in pull)
					{
						CalEvent calEvent3 = EventStore.All.FirstOrDefault((CalEvent x) => x.Id == ev.Id);
						if (calEvent3 == null)
						{
							EventStore.All.Add(ev);
						}
						else
						{
							calEvent3.Title = ev.Title;
							calEvent3.Date = ev.Date;
							calEvent3.Time = ev.Time;
							calEvent3.Repeat = ev.Repeat;
							calEvent3.LunarMonth = ev.LunarMonth;
							calEvent3.LunarDay = ev.LunarDay;
							if (ev.Reminders != null)
							{
								calEvent3.Reminders = ev.Reminders;
							}
						}
					}
					EventStore.All.RemoveAll((CalEvent x) => removeLocal.Contains(x.Id));
					if (pull.Count > 0 || removeLocal.Count > 0)
					{
						EventStore.Save();
					}
				});
				SaveMap(map);
				text7 = $"{DateTime.Now:M月d日 HH:mm} 同步成功：上传 {up}、下载 {down}、删除 {del}";
				break;
			}
			}
		}
		catch (Exception ex)
		{
			text7 = $"{DateTime.Now:M月d日 HH:mm} 同步失败：{ex.Message}";
			Paths.Log("CalDAV " + ex.Message);
		}
		finally
		{
			Interlocked.Exchange(ref _busy, 0);
		}
		LastCalDav = text7;
		s.CalDavStatus = text7;
		try
		{
			s.Save();
		}
		catch
		{
		}
		try
		{
			Changed?.Invoke();
		}
		catch
		{
		}
		return text7;
	}
}
