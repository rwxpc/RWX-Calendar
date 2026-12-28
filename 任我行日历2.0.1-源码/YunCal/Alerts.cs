using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace YunCal;

public static class Alerts
{
	public static List<AlertItem> Active = new List<AlertItem>();

	public static List<AlertItem> All = new List<AlertItem>();

	public static DateTime Updated;

	public static string Region = "";

	private static DateTime _usgsSkipUntil = DateTime.MinValue;

	private static readonly string[] CeicUrls = new string[3] { "https://news.ceic.ac.cn/ajax/google?rand=", "https://www.ceic.ac.cn/ajax/speedsearch?num=1&&page=1&rand=", "https://news.ceic.ac.cn/ajax/speedsearch?num=1&&page=1&rand=" };

	public static event Action Changed;

	public static string Kind(AlertItem a)
	{
		if (!a.Quake)
		{
			return a.Short.Replace("红色", "").Replace("橙色", "").Replace("黄色", "")
				.Replace("蓝色", "")
				.Replace("白色", "")
				.Trim();
		}
		return "地震";
	}

	public static int Rank(string level)
	{
		return level switch
		{
			"红" => 3, 
			"橙" => 2, 
			"黄" => 1, 
			_ => 0, 
		};
	}

	public static string HiddenReason(AppSettings s, AlertItem a)
	{
		if (s.AlertIgnored.Contains(a.Id))
		{
			return "已忽略";
		}
		if (s.AlertMuted.Contains(Kind(a)))
		{
			return "已屏蔽此类";
		}
		if (!a.Quake && Rank(a.Level) < s.AlertMinLevel)
		{
			return "低于最低等级";
		}
		return "";
	}

	public static void Apply(AppSettings s)
	{
		Active = All.Where((AlertItem a) => HiddenReason(s, a) == "").ToList();
		try
		{
			Changed?.Invoke();
		}
		catch
		{
		}
	}

	public static void Ignore(AppSettings s, AlertItem a, bool on)
	{
		s.AlertIgnored.Remove(a.Id);
		if (on)
		{
			s.AlertIgnored.Add(a.Id);
		}
		if (s.AlertIgnored.Count > 300)
		{
			s.AlertIgnored.RemoveRange(0, s.AlertIgnored.Count - 300);
		}
		s.Save();
		Apply(s);
	}

	public static void Mute(AppSettings s, string kind, bool on)
	{
		s.AlertMuted.Remove(kind);
		if (on && kind != "")
		{
			s.AlertMuted.Add(kind);
		}
		s.Save();
		Apply(s);
	}

	private static async Task<JsonElement> Reverse(AppSettings s, int zoom)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return await Osm.GetAsync($"https://nominatim.openstreetmap.org/reverse?format=jsonv2&zoom={zoom}&addressdetails=1&accept-language=zh-CN&lat=" + s.Lat.ToString(invariantCulture) + "&lon=" + s.Lon.ToString(invariantCulture), "YunCal/1.5 (local desktop calendar)");
	}

	private static async Task EnsureRegion(AppSettings s)
	{
		if (!string.IsNullOrEmpty(s.RegionCity + s.RegionProv) && Math.Abs(s.RegionLat - s.Lat) < 0.01 && Math.Abs(s.RegionLon - s.Lon) < 0.01)
		{
			return;
		}
		(string, string, string, string)? tuple = await Amap.RegeoAsync(s.Lat, s.Lon);
		if (tuple.HasValue)
		{
			(string, string, string, string) value = tuple.Value;
			string item = value.Item1;
			string item2 = value.Item2;
			string item3 = value.Item3;
			s.RegionProv = item;
			s.RegionCity = ((item2 == item) ? "" : item2);
			s.RegionDist = ((item3 == item2) ? "" : item3);
			s.RegionLat = s.Lat;
			s.RegionLon = s.Lon;
			s.Save();
			return;
		}
		var (station, num) = Nmc.Nearest(s.Lat, s.Lon);
		if (station != null && num <= 30.0)
		{
			s.RegionProv = station.Prov;
			s.RegionCity = "";
			s.RegionDist = station.City.Split('（')[0];
			s.RegionLat = s.Lat;
			s.RegionLon = s.Lon;
			s.Save();
			return;
		}
		try
		{
			await RegionByNominatim(s);
		}
		catch (Exception ex)
		{
			var (station2, num2) = Nmc.Nearest(s.Lat, s.Lon);
			if (station2 == null || num2 > 80.0)
			{
				throw;
			}
			Paths.Log("预警地区改用气象台站点：" + station2.Prov + station2.City + "（" + ex.Message + "）");
			s.RegionProv = station2.Prov;
			s.RegionCity = "";
			s.RegionDist = station2.City.Split('（')[0];
			s.RegionLat = s.Lat;
			s.RegionLon = s.Lon;
			s.Save();
		}
	}

	private static async Task RegionByNominatim(AppSettings s)
	{
		JsonElement property = (await Reverse(s, 7)).GetProperty("address");
		s.RegionProv = G(property, "state");
		s.RegionCity = G(property, "city");
		if (s.RegionCity == "")
		{
			s.RegionCity = G(property, "state_district");
		}
		await Task.Delay(1100);
		JsonElement e = await Reverse(s, 8);
		JsonElement property2 = e.GetProperty("address");
		string text = G(property2, "district");
		if (text == "")
		{
			text = G(property2, "county");
		}
		if (text == "")
		{
			text = G(property2, "city_district");
		}
		if (text == "")
		{
			text = G(e, "name");
		}
		if (text == s.RegionCity || text == s.RegionProv)
		{
			text = "";
		}
		if (s.RegionCity == s.RegionProv)
		{
			s.RegionCity = "";
		}
		s.RegionDist = text;
		s.RegionLat = s.Lat;
		s.RegionLon = s.Lon;
		s.Save();
		static string G(JsonElement jsonElement, string k)
		{
			if (!jsonElement.TryGetProperty(k, out var value) || value.ValueKind != JsonValueKind.String)
			{
				return "";
			}
			return value.GetString();
		}
	}

	private static bool Match(string title, AppSettings s)
	{
		int num = title.IndexOf("气象台", StringComparison.Ordinal);
		if (num <= 0)
		{
			return false;
		}
		string text = title.Substring(0, num);
		if (!string.IsNullOrEmpty(s.RegionProv) && !text.StartsWith(Core(s.RegionProv)))
		{
			return false;
		}
		if (!string.IsNullOrEmpty(s.RegionDist) && text.Contains(Core(s.RegionDist)))
		{
			return true;
		}
		if (!string.IsNullOrEmpty(s.RegionCity) && text.Contains(Core(s.RegionCity)))
		{
			if (!text.EndsWith(s.RegionCity))
			{
				return text.EndsWith(Core(s.RegionCity));
			}
			return true;
		}
		if (!string.IsNullOrEmpty(s.RegionProv))
		{
			string text2 = Core(s.RegionProv);
			if (text == s.RegionProv || text == text2)
			{
				return true;
			}
			if (string.IsNullOrEmpty(s.RegionCity) && text.StartsWith(text2) && string.IsNullOrEmpty(s.RegionDist))
			{
				return true;
			}
		}
		return false;
		static string Core(string n)
		{
			if (n.Length <= 2)
			{
				return n;
			}
			return n.TrimEnd('省', '市', '区', '县');
		}
	}

	private static string LevelOf(string t)
	{
		if (!t.Contains("红色"))
		{
			if (!t.Contains("橙色"))
			{
				if (!t.Contains("黄色"))
				{
					if (!t.Contains("蓝色"))
					{
						return "";
					}
					return "蓝";
				}
				return "黄";
			}
			return "橙";
		}
		return "红";
	}

	public static async Task<List<AlertItem>> RefreshAsync(AppSettings s)
	{
		List<AlertItem> list = new List<AlertItem>();
		if (s.Lat == 0.0 && s.Lon == 0.0)
		{
			return list;
		}
		bool any = false;
		try
		{
			await EnsureRegion(s);
			Region = string.Join("", new string[3] { s.RegionProv, s.RegionCity, s.RegionDist }.Where((string x) => !string.IsNullOrEmpty(x)).Distinct());
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, "http://www.nmc.cn/rest/findAlarm?pageNo=1&pageSize=1000&signaltype=&signallevel=&province=");
			req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
			using HttpResponseMessage resp = await Paths.Http.SendAsync(req);
			foreach (JsonElement item in Json.Root(await resp.Content.ReadAsStringAsync()).GetProperty("data").GetProperty("page")
				.GetProperty("list")
				.EnumerateArray())
			{
				string text = item.GetProperty("title").GetString() ?? "";
				if (!text.Contains("解除") && Match(text, s))
				{
					list.Add(new AlertItem
					{
						Id = item.GetProperty("alertid").GetString(),
						Title = text,
						Time = item.GetProperty("issuetime").GetString(),
						Url = "http://www.nmc.cn" + item.GetProperty("url").GetString(),
						Level = LevelOf(text)
					});
				}
			}
			any = true;
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		if (s.AlertQuake)
		{
			try
			{
				List<AlertItem> list2 = list;
				list2.AddRange(await QuakesAsync(s));
				any = true;
			}
			catch
			{
			}
		}
		if (!any)
		{
			return new List<AlertItem>();
		}
		List<AlertItem> list3 = list.Where((AlertItem x) => !s.SeenAlerts.Contains(x.Id)).ToList();
		foreach (AlertItem f in list3)
		{
			s.SeenAlerts.Add(f.Id);
			if (!s.AlertHistory.Any((AlertRecord h) => h.Id == f.Id))
			{
				s.AlertHistory.Insert(0, new AlertRecord
				{
					Id = f.Id,
					Title = f.Title,
					Time = (f.Time ?? ""),
					Url = (f.Url ?? ""),
					Level = (f.Level ?? ""),
					Quake = f.Quake
				});
			}
		}
		if (s.SeenAlerts.Count > 300)
		{
			s.SeenAlerts.RemoveRange(0, s.SeenAlerts.Count - 300);
		}
		if (s.AlertHistory.Count > 200)
		{
			s.AlertHistory.RemoveRange(200, s.AlertHistory.Count - 200);
		}
		HashSet<string> ids = new HashSet<string>(list.Select((AlertItem x) => x.Id));
		int count = s.AlertIgnored.Count;
		s.AlertIgnored.RemoveAll((string id) => !ids.Contains(id));
		if (list3.Count > 0 || count != s.AlertIgnored.Count)
		{
			s.Save();
		}
		All = list.OrderBy((AlertItem x) => "红橙黄蓝".IndexOf((x.Level == "") ? "蓝" : x.Level)).ToList();
		Apply(s);
		Updated = DateTime.Now;
		return list3.Where((AlertItem a) => HiddenReason(s, a) == "").ToList();
	}

	private static double Km(double la1, double lo1, double la2, double lo2)
	{
		double num = Math.PI / 180.0;
		double num2 = (la2 - la1) * num;
		double num3 = (lo2 - lo1) * num;
		double d = Math.Sin(num2 / 2.0) * Math.Sin(num2 / 2.0) + Math.Cos(la1 * num) * Math.Cos(la2 * num) * Math.Sin(num3 / 2.0) * Math.Sin(num3 / 2.0);
		return 12742.0 * Math.Asin(Math.Sqrt(d));
	}

	private static async Task<List<AlertItem>> QuakesAsync(AppSettings s)
	{
		List<AlertItem> res = new List<AlertItem>();
		string[] ceicUrls = CeicUrls;
		foreach (string text in ceicUrls)
		{
			try
			{
				string text2 = (await Paths.Http.GetStringAsync(text + DateTime.Now.Ticks)).Trim();
				if (text2.StartsWith("(") && text2.EndsWith(")"))
				{
					string text3 = text2;
					text2 = text3.Substring(1, text3.Length - 1 - 1);
				}
				if (text2.Length == 0 || (text2[0] != '[' && text2[0] != '{'))
				{
					continue;
				}
				JsonElement jsonElement = Json.Root(text2);
				foreach (JsonElement item in ((jsonElement.ValueKind == JsonValueKind.Array) ? jsonElement : jsonElement.GetProperty("shuju")).EnumerateArray())
				{
					JsonElement q = item;
					DateTime dateTime = DateTime.Parse(q.GetProperty("O_TIME").GetString());
					if (!((DateTime.Now - dateTime).TotalHours > 24.0))
					{
						double num = D("M");
						double num2 = Km(s.Lat, s.Lon, D("EPI_LAT"), D("EPI_LON"));
						if (Near(num, num2))
						{
							res.Add(new AlertItem
							{
								Id = "ceic" + q.GetProperty("O_TIME").GetString() + num,
								Quake = true,
								Time = dateTime.ToString("yyyy/MM/dd HH:mm"),
								Title = $"{q.GetProperty("LOCATION_C").GetString()}发生{num:0.0}级地震（距你约{num2:0}公里）",
								Url = "https://news.ceic.ac.cn/"
							});
						}
					}
					double D(string p)
					{
						return double.Parse(q.GetProperty(p).ToString(), CultureInfo.InvariantCulture);
					}
				}
				return res;
			}
			catch
			{
			}
		}
		if (DateTime.Now < _usgsSkipUntil)
		{
			return res;
		}
		try
		{
			return await UsgsAsync(s, Near);
		}
		catch (Exception ex)
		{
			_usgsSkipUntil = DateTime.Now.AddHours(6.0);
			Paths.Log("地震数据暂不可用（中国地震台网、USGS 都连不上），6 小时后再试：" + ex.Message);
			return res;
		}
		static bool Near(double m, double km)
		{
			if (!(km <= 300.0) || !(m >= 4.5))
			{
				if (km <= 100.0)
				{
					return m >= 3.0;
				}
				return false;
			}
			return true;
		}
	}

	private static async Task<List<AlertItem>> UsgsAsync(AppSettings s, Func<double, double, bool> Near)
	{
		List<AlertItem> res = new List<AlertItem>();
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		string requestUri = "https://earthquake.usgs.gov/fdsnws/event/1/query?format=geojson&minmagnitude=3&maxradiuskm=300&latitude=" + s.Lat.ToString(invariantCulture) + "&longitude=" + s.Lon.ToString(invariantCulture) + "&starttime=" + DateTime.UtcNow.AddHours(-24.0).ToString("yyyy-MM-ddTHH:mm:ss");
		foreach (JsonElement item in Json.Root(await Paths.Http.GetStringAsync(requestUri)).GetProperty("features").EnumerateArray())
		{
			JsonElement property = item.GetProperty("properties");
			JsonElement property2 = item.GetProperty("geometry").GetProperty("coordinates");
			double num = property.GetProperty("mag").GetDouble();
			double num2 = Km(s.Lat, s.Lon, property2[1].GetDouble(), property2[0].GetDouble());
			if (Near(num, num2))
			{
				DateTime localDateTime = DateTimeOffset.FromUnixTimeMilliseconds(property.GetProperty("time").GetInt64()).LocalDateTime;
				res.Add(new AlertItem
				{
					Id = "usgs" + item.GetProperty("id").GetString(),
					Quake = true,
					Time = localDateTime.ToString("yyyy/MM/dd HH:mm"),
					Title = $"距你约{num2:0}公里处发生{num:0.0}级地震",
					Url = property.GetProperty("url").GetString()
				});
			}
		}
		return res;
	}
}
