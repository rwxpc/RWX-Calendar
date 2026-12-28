using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class History
{
	private static readonly Dictionary<string, List<HistItem>> _mem = new Dictionary<string, List<HistItem>>();

	private static string Clean(string s)
	{
		return WebUtility.HtmlDecode(Regex.Replace(s ?? "", "<[^>]+>", "")).Trim();
	}

	public static string TypeName(string t)
	{
		return t switch
		{
			"birth" => "出生", 
			"death" => "逝世", 
			"festival" => "节日", 
			_ => "大事", 
		};
	}

	public static async Task<List<HistItem>> GetAsync(int month, int day)
	{
		string key = $"{month:00}{day:00}";
		lock (_mem)
		{
			if (_mem.TryGetValue(key, out List<HistItem> value))
			{
				return value;
			}
		}
		List<HistItem> list = await FromBaidu(month, day);
		if (list == null || list.Count == 0)
		{
			list = await FromWiki(month, day);
		}
		if (list == null)
		{
			list = new List<HistItem>();
		}
		list = list.OrderBy((HistItem x) => x.Year).ToList();
		if (list.Count > 0)
		{
			lock (_mem)
			{
				if (_mem.Count >= 30)
				{
					_mem.Clear();
				}
				_mem[key] = list;
			}
		}
		return list;
	}

	private static async Task<List<HistItem>> FromBaidu(int month, int day)
	{
		string dir = Path.Combine(Paths.Dir, "history");
		string file = Path.Combine(dir, $"bd{month:00}.json");
		string json = null;
		try
		{
			if (File.Exists(file) && (DateTime.Now - File.GetLastWriteTime(file)).TotalDays < 60.0)
			{
				json = File.ReadAllText(file);
			}
		}
		catch
		{
		}
		if (json == null)
		{
			try
			{
				using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, $"https://baike.baidu.com/cms/home/eventsOnHistory/{month:00}.json?_={DateTime.Now.Ticks}");
				req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
				using CancellationTokenSource cts = new CancellationTokenSource(12000);
				using HttpResponseMessage resp = await Paths.Http.SendAsync(req, cts.Token);
				json = await resp.Content.ReadAsStringAsync();
				Directory.CreateDirectory(dir);
				File.WriteAllText(file, json);
			}
			catch (Exception e)
			{
				Program.Log(e);
				try
				{
					if (File.Exists(file))
					{
						json = File.ReadAllText(file);
					}
				}
				catch
				{
				}
			}
		}
		if (json == null)
		{
			return null;
		}
		try
		{
			if (!Json.Root(json).GetProperty($"{month:00}").TryGetProperty($"{month:00}{day:00}", out var value))
			{
				return null;
			}
			List<HistItem> list = new List<HistItem>();
			foreach (JsonElement item in value.EnumerateArray())
			{
				int.TryParse(Regex.Match(item.GetProperty("year").ToString(), "-?\\d+").Value, out var result);
				if (item.GetProperty("year").ToString().Contains("前"))
				{
					result = -Math.Abs(result);
				}
				list.Add(new HistItem
				{
					Year = result,
					Type = (item.TryGetProperty("type", out var value2) ? (value2.GetString() ?? "event") : "event"),
					Title = Clean(item.GetProperty("title").GetString()),
					Desc = (item.TryGetProperty("desc", out var value3) ? Clean(value3.GetString()) : ""),
					Link = (item.TryGetProperty("link", out var value4) ? (value4.GetString() ?? "") : "")
				});
			}
			return list;
		}
		catch (Exception e2)
		{
			Program.Log(e2);
			return null;
		}
	}

	private static async Task<List<HistItem>> FromWiki(int month, int day)
	{
		_ = 1;
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, $"https://api.wikimedia.org/feed/v1/wikipedia/zh/onthisday/all/{month:00}/{day:00}");
			req.Headers.UserAgent.ParseAdd("LongCal/3.8 (desktop calendar)");
			using CancellationTokenSource cts = new CancellationTokenSource(12000);
			using HttpResponseMessage resp = await Paths.Http.SendAsync(req, cts.Token);
			JsonElement root = Json.Root(await resp.Content.ReadAsStringAsync());
			List<HistItem> r = new List<HistItem>();
			Add("events", "event", "");
			Add("births", "birth", "出生");
			Add("deaths", "death", "逝世");
			return r;
			void Add(string prop, string type, string suffix)
			{
				if (!root.TryGetProperty(prop, out var value))
				{
					return;
				}
				foreach (JsonElement item in value.EnumerateArray())
				{
					int year = ((item.TryGetProperty("year", out var value2) && value2.ValueKind == JsonValueKind.Number) ? value2.GetInt32() : 0);
					string link = "";
					if (item.TryGetProperty("pages", out var value3) && value3.GetArrayLength() > 0 && value3[(value3.GetArrayLength() > 1) ? 1 : 0].TryGetProperty("content_urls", out var value4))
					{
						link = value4.GetProperty("desktop").GetProperty("page").GetString();
					}
					r.Add(new HistItem
					{
						Year = year,
						Type = type,
						Title = Clean(item.GetProperty("text").GetString()) + suffix,
						Link = link
					});
				}
			}
		}
		catch (Exception e)
		{
			Program.Log(e);
			return null;
		}
	}
}
