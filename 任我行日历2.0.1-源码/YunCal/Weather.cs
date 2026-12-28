using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class Weather
{
	public record Place(string Name, string Detail, double Lat, double Lon);

	public static bool Ok;

	public static bool Hidden;

	public static double Temp;

	public static double Feels;

	public static double Humidity;

	public static double Wind;

	public static double WindDir = -1.0;

	public static readonly Dictionary<string, CityWx> Others = new Dictionary<string, CityWx>();

	public static string Source = "";

	public static string Station = "";

	public static string PageUrl = "";

	public static bool FromCache;

	public static AppSettings Cfg;

	private static readonly string[] Dirs = new string[8] { "北", "东北", "东", "东南", "南", "西南", "西", "西北" };

	public static int Code;

	public static string City = "";

	public static DateTime Updated;

	public static List<WeatherDay> Days = new List<WeatherDay>();

	public static List<WeatherDay> Past = new List<WeatherDay>();

	public static string LastError = "";

	public static string LocateSource = "";

	private static readonly string[] NonAdmin = new string[22]
	{
		"高新区", "开发区", "工业区", "示范区", "保税区", "园区", "经济区", "试验区", "度假区", "景区",
		"旅游区", "小区", "社区", "校区", "厂区", "生活区", "住宅区", "商务区", "保护区", "服务区",
		"自治区", "地区"
	};

	private static DateTime _lastNom = DateTime.MinValue;

	public static bool Refreshing;

	public static int Fails;

	public static DateTime LastTry;

	private static HttpClient Http => Paths.Http;

	public static bool Shown
	{
		get
		{
			if (Ok)
			{
				return !Hidden;
			}
			return false;
		}
	}

	public static CityWx Main => new CityWx
	{
		Name = City,
		Ok = Ok,
		IsMain = true,
		Temp = Temp,
		Feels = Feels,
		Humidity = Humidity,
		Wind = Wind,
		WindDir = WindDir,
		Code = Code,
		Days = Days,
		Past = Past,
		Updated = Updated,
		UvMax = Air.UvMax,
		Source = Source,
		Station = Station,
		PageUrl = PageUrl
	};

	public static void Apply(CityWx c, string city)
	{
		Temp = c.Temp;
		Feels = c.Feels;
		Humidity = c.Humidity;
		Wind = c.Wind;
		WindDir = c.WindDir;
		Code = c.Code;
		Days = c.Days;
		Past = c.Past;
		Air.UvMax = c.UvMax;
		if (c.Uv >= 0.0)
		{
			Air.Uv = c.Uv;
		}
		Source = c.Source;
		Station = c.Station;
		PageUrl = c.PageUrl;
		City = city;
		Updated = c.Updated;
		Ok = true;
	}

	public static string DirText(double deg)
	{
		if (!(deg < 0.0))
		{
			return Dirs[(int)Math.Round((deg % 360.0 + 360.0) % 360.0 / 45.0) % 8] + "风";
		}
		return "";
	}

	public static int WindLevel(double kmh)
	{
		double[] array = new double[12]
		{
			1.0, 6.0, 12.0, 20.0, 29.0, 39.0, 50.0, 62.0, 75.0, 89.0,
			103.0, 118.0
		};
		int i;
		for (i = 0; i < array.Length && kmh >= array[i]; i++)
		{
		}
		return i;
	}

	public static string Text(int code)
	{
		switch (code)
		{
		case 0:
			return "晴";
		case 1:
			return "晴间多云";
		case 2:
			return "多云";
		case 3:
			return "阴";
		case 45:
		case 48:
			return "雾";
		case 51:
		case 53:
		case 55:
			return "毛毛雨";
		case 56:
		case 57:
			return "冻毛毛雨";
		case 61:
			return "小雨";
		case 63:
			return "中雨";
		case 65:
			return "大雨";
		case 66:
		case 67:
			return "冻雨";
		case 71:
			return "小雪";
		case 73:
			return "中雪";
		case 75:
			return "大雪";
		case 77:
			return "米雪";
		case 80:
			return "阵雨";
		case 81:
			return "强阵雨";
		case 82:
			return "暴雨";
		case 85:
		case 86:
			return "阵雪";
		case 95:
			return "雷阵雨";
		case 96:
		case 99:
			return "雷阵雨伴冰雹";
		case 1006:
			return "雨夹雪";
		case 1011:
			return "大暴雨";
		case 1012:
			return "特大暴雨";
		case 1017:
			return "暴雪";
		case 1020:
			return "沙尘暴";
		case 1029:
			return "浮尘";
		case 1030:
			return "扬沙";
		case 1031:
			return "强沙尘暴";
		case 1032:
			return "浓雾";
		case 1053:
			return "霾";
		default:
			return "—";
		}
	}

	public static WxKind Kind(int code)
	{
		switch (code)
		{
		case 0:
			return WxKind.Sunny;
		case 1:
		case 2:
			return WxKind.PartlyCloudy;
		case 3:
			return WxKind.Cloudy;
		case 45:
		case 48:
			return WxKind.Fog;
		case 51:
		case 53:
		case 55:
		case 56:
		case 57:
			return WxKind.Drizzle;
		case 61:
		case 63:
		case 65:
		case 66:
		case 67:
		case 80:
		case 81:
		case 82:
			return WxKind.Rain;
		case 71:
		case 73:
		case 75:
		case 77:
		case 85:
		case 86:
			return WxKind.Snow;
		case 95:
		case 96:
		case 99:
			return WxKind.Thunder;
		case 1011:
		case 1012:
			return WxKind.Rain;
		case 1006:
		case 1017:
			return WxKind.Snow;
		case 1020:
		case 1029:
		case 1030:
		case 1031:
		case 1032:
		case 1053:
			return WxKind.Fog;
		default:
			return WxKind.Cloudy;
		}
	}

	public static bool IsWet(int code)
	{
		WxKind wxKind = Kind(code);
		if (wxKind != WxKind.Drizzle && wxKind != WxKind.Rain && wxKind != WxKind.Snow)
		{
			return wxKind == WxKind.Thunder;
		}
		return true;
	}

	public static WeatherDay DayOfMain(DateTime d)
	{
		d = d.Date;
		return ((d < DateTime.Today) ? Past : Days).FirstOrDefault((WeatherDay x) => x.Date.Date == d);
	}

	public static async Task<bool> LocateByIpAsync(AppSettings s)
	{
		Place place = await LocateAsync();
		if (place == null)
		{
			return false;
		}
		s.Lat = place.Lat;
		s.Lon = place.Lon;
		s.CityName = place.Name;
		return true;
	}

	public static async Task<Place> LocateAsync()
	{
		try
		{
			(double lat, double lon, double acc)? g = await WindowsLocationAsync();
			if (g.HasValue)
			{
				string name = (await ReverseNameAsync(g.Value.lat, g.Value.lon)) ?? "当前位置";
				LocateSource = $"系统定位（精度约 {Math.Round(g.Value.acc)} 米）";
				return new Place(name, LocateSource, g.Value.lat, g.Value.lon);
			}
		}
		catch (Exception ex)
		{
			Paths.Log("系统定位：" + ex.Message);
		}
		try
		{
			JsonElement e = Json.Root(await Paths.Http.GetStringAsync("https://r.inews.qq.com/api/ip2city"));
			string prov = J(e, "province");
			string city = J(e, "city");
			string dist = J(e, "district");
			if (J(e, "country") == "中国" && city.Length > 0)
			{
				LocateSource = "网络 IP（腾讯）";
				Nmc.Station station = Nmc.FindByName(prov, city, dist);
				if (station != null)
				{
					return new Place((dist.Length > 0) ? dist : city, LocateSource, station.Lat, station.Lon);
				}
				Place place = (await SearchAsync(prov + city + dist)).FirstOrDefault();
				if ((object)place == null)
				{
					place = (await SearchAsync(prov + city)).FirstOrDefault();
				}
				Place place2 = place;
				if (place2 != null)
				{
					return new Place((dist.Length > 0) ? dist : city, LocateSource, place2.Lat, place2.Lon);
				}
			}
		}
		catch
		{
		}
		try
		{
			string[] loc = (from x in Json.Root(await Paths.Http.GetStringAsync("https://myip.ipip.net/json")).GetProperty("data").GetProperty("location")
					.EnumerateArray()
				select x.GetString() ?? "").ToArray();
			if (loc.Length >= 3 && loc[0] == "中国" && loc[2].Length > 0)
			{
				LocateSource = "网络 IP（ipip.net）";
				Nmc.Station station2 = Nmc.FindByName(loc[1], loc[2], (loc.Length > 3) ? loc[3] : "");
				if (station2 != null)
				{
					return new Place(loc[2], LocateSource, station2.Lat, station2.Lon);
				}
				Place place3 = (await SearchAsync(loc[1] + loc[2])).FirstOrDefault();
				if (place3 != null)
				{
					return new Place(loc[2], LocateSource, place3.Lat, place3.Lon);
				}
			}
		}
		catch
		{
		}
		try
		{
			JsonElement j = Json.Root(await Paths.Http.GetStringAsync("http://ip-api.com/json/?lang=zh-CN"));
			if (j.GetProperty("status").GetString() == "success")
			{
				double la = j.GetProperty("lat").GetDouble();
				double lo = j.GetProperty("lon").GetDouble();
				LocateSource = "网络 IP（ip-api，开代理时可能不准）";
				return new Place((await ReverseNameAsync(la, lo)) ?? j.GetProperty("city").GetString(), LocateSource, la, lo);
			}
		}
		catch
		{
		}
		return null;
	}

	private static string J(JsonElement e, string p)
	{
		if (!e.TryGetProperty(p, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return value.GetString() ?? "";
	}

	private static async Task<(double lat, double lon, double acc)?> WindowsLocationAsync()
	{
		ProcessStartInfo startInfo = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"Add-Type -AssemblyName System.Device;$w=New-Object System.Device.Location.GeoCoordinateWatcher([System.Device.Location.GeoPositionAccuracy]::High);$null=$w.TryStart($true,[TimeSpan]::FromSeconds(12));$t=0;while($w.Position.Location.IsUnknown -and $t -lt 60 -and $w.Permission -ne 'Denied'){Start-Sleep -Milliseconds 200;$t++};$c=$w.Position.Location;$i=[Globalization.CultureInfo]::InvariantCulture;if($c.IsUnknown){'ERR '+$w.Permission+' '+$w.Status}else{$c.Latitude.ToString($i)+','+$c.Longitude.ToString($i)+','+$c.HorizontalAccuracy.ToString($i)}\"")
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		};
		using Process pr = Process.Start(startInfo);
		if (pr == null)
		{
			return null;
		}
		Task<string> outTask = pr.StandardOutput.ReadToEndAsync();
		using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(25.0));
		try
		{
			await pr.WaitForExitAsync(cts.Token);
		}
		catch
		{
			try
			{
				pr.Kill();
			}
			catch
			{
			}
			return null;
		}
		string text = (await outTask).Trim();
		string[] array = text.Split(',');
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		if (array.Length == 3 && double.TryParse(array[0], NumberStyles.Float, invariantCulture, out var result) && double.TryParse(array[1], NumberStyles.Float, invariantCulture, out var result2) && (result != 0.0 || result2 != 0.0))
		{
			double.TryParse(array[2], NumberStyles.Float, invariantCulture, out var result3);
			if (result3 > 0.0 && result3 > 50000.0)
			{
				return null;
			}
			return (result, result2, result3);
		}
		if (text.Length > 0)
		{
			Paths.Log("系统定位不可用：" + text);
		}
		return null;
	}

	public static async Task<string> ReverseNameAsync(double lat, double lon)
	{
		(string, string, string, string)? tuple = await Amap.RegeoAsync(lat, lon);
		if (tuple.HasValue)
		{
			(string, string, string, string) value = tuple.Value;
			string item = value.Item3;
			string item2 = value.Item4;
			return (item2.Length > 0 && item2 != item) ? (item + item2) : item;
		}
		try
		{
			CultureInfo invariantCulture = CultureInfo.InvariantCulture;
			JsonElement e = await Osm.GetAsync("https://nominatim.openstreetmap.org/reverse?format=jsonv2&zoom=14&addressdetails=1&accept-language=zh-CN&lat=" + lat.ToString(invariantCulture) + "&lon=" + lon.ToString(invariantCulture), "LongCal/2.6 (desktop calendar)");
			JsonElement property = e.GetProperty("address");
			string text = DistOf(CleanParts(J(e, "display_name")));
			string text2 = ((J(property, "suburb").Length > 0) ? J(property, "suburb") : J(property, "town"));
			string text3 = J(property, "city");
			if (text.Length == 0 && text3.EndsWith("区"))
			{
				text = text3;
			}
			if (text.Length == 0)
			{
				text = ((text3.Length > 0) ? text3 : J(property, "state"));
			}
			return (text2.Length > 0 && text2 != text) ? (text + text2) : text;
		}
		catch
		{
			var (station, num) = Nmc.Nearest(lat, lon);
			return (station != null && num <= 30.0) ? station.City.Split('（')[0] : null;
		}
	}

	private static bool IsDist(string x)
	{
		if (x.Length >= 2 && (x.EndsWith("区") || x.EndsWith("县") || x.EndsWith("旗")))
		{
			return !NonAdmin.Any(x.EndsWith);
		}
		return false;
	}

	private static bool IsCity(string x)
	{
		if (!x.EndsWith("市") && !x.EndsWith("地区") && !x.EndsWith("自治州"))
		{
			return x.EndsWith("盟");
		}
		return true;
	}

	private static List<string> CleanParts(string displayName)
	{
		List<string> list = new List<string>();
		bool flag = false;
		bool flag2 = false;
		string[] array = displayName.Split(',');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.Length == 0 || text.All(char.IsDigit) || text == "中国" || list.Contains(text))
			{
				continue;
			}
			if (list.Count == 0)
			{
				list.Add(text);
				if (IsDist(text))
				{
					flag = true;
				}
				else if (IsCity(text))
				{
					flag2 = true;
				}
				continue;
			}
			if (IsDist(text))
			{
				if (flag | flag2)
				{
					continue;
				}
				flag = true;
			}
			else if (IsCity(text))
			{
				if (flag2)
				{
					continue;
				}
				flag2 = true;
			}
			list.Add(text);
		}
		return list;
	}

	private static string DistOf(List<string> p)
	{
		return p.FirstOrDefault(IsDist) ?? "";
	}

	private static string DetailOf(List<string> p, bool road)
	{
		string text = "";
		string text2 = "";
		string text3 = "";
		string text4 = "";
		for (int i = 1; i < p.Count; i++)
		{
			string text5 = p[i];
			if (text2.Length == 0 && IsDist(text5))
			{
				text2 = text5;
			}
			else if (text.Length == 0 && IsCity(text5))
			{
				text = text5;
			}
			else if (text3.Length == 0 && text2.Length == 0 && (text5.EndsWith("街道") || text5.EndsWith("镇") || text5.EndsWith("乡")))
			{
				text3 = text5;
			}
			else if (text5.EndsWith("省") || text5.EndsWith("自治区"))
			{
				text4 = text5;
			}
		}
		if (text.Length == 0 && text2.Length == 0)
		{
			return string.Join(" ", p.Skip(1).Take(4).Reverse());
		}
		return string.Join(" ", new string[3]
		{
			(text.Length > 0) ? text : text4,
			text2,
			road ? "" : text3
		}.Where((string x) => x.Length > 0 && x != p[0]));
	}

	private static (string pv, string ct, string ds, string kw) SplitQuery(string q)
	{
		Match match = Regex.Match(q.Trim(), "^([^\\s路街巷号]{2,7}?省)?([^\\s路街巷号]{2,8}?市)?([^\\s路街巷号]{1,6}?(?:区|县|旗))?\\s*(.*)$");
		if (!match.Success)
		{
			return (pv: "", ct: "", ds: "", kw: q.Trim());
		}
		string value = match.Groups[1].Value;
		string value2 = match.Groups[2].Value;
		string text = match.Groups[3].Value;
		string text2 = match.Groups[4].Value.Trim();
		if (text.Length > 0 && (!IsDist(text) || Regex.IsMatch(text2, "^[路街巷号道]")))
		{
			text2 = text + text2;
			text = "";
		}
		return (pv: value, ct: value2, ds: text, kw: text2);
	}

	private static async Task<JsonElement> NominatimAsync(string url)
	{
		TimeSpan timeSpan = _lastNom.AddMilliseconds(1100.0) - DateTime.Now;
		if (timeSpan > TimeSpan.Zero)
		{
			await Task.Delay(timeSpan);
		}
		_lastNom = DateTime.Now;
		if (Osm.Down)
		{
			throw new Exception("OpenStreetMap 暂不可用");
		}
		using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(6.0));
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url);
		req.Headers.UserAgent.ParseAdd("LongCal/2.8 (desktop calendar)");
		HttpResponseMessage httpResponseMessage;
		try
		{
			httpResponseMessage = await Http.SendAsync(req, cts.Token);
		}
		catch
		{
			Osm.MarkDown();
			throw;
		}
		using (httpResponseMessage)
		{
			httpResponseMessage.EnsureSuccessStatusCode();
			return Json.Root(await httpResponseMessage.Content.ReadAsStringAsync());
		}
	}

	public static async Task<List<Place>> SearchAsync(string name)
	{
		List<Place> list = new List<Place>();
		if (string.IsNullOrWhiteSpace(name))
		{
			return list;
		}
		List<Place> list2 = await Amap.SearchAsync(name);
		if (list2.Count > 0)
		{
			return MergeLocal(list2, name);
		}
		(string, string, string, string) tuple = SplitQuery(name);
		string pv = tuple.Item1;
		string wantCity = tuple.Item2;
		string wantDist = tuple.Item3;
		string kw = tuple.Item4;
		List<string> dists = new List<string>();
		CultureInfo inv = CultureInfo.InvariantCulture;
		try
		{
			if (wantDist.Length > 0 && wantCity.Length == 0 && kw.Length > 0)
			{
				foreach (JsonElement item in (await NominatimAsync("https://nominatim.openstreetmap.org/search?format=jsonv2&limit=5&accept-language=zh-CN&q=" + Uri.EscapeDataString(wantDist))).EnumerateArray())
				{
					List<string> list3 = CleanParts(J(item, "display_name"));
					if (list3.Count > 0 && list3[0] == wantDist)
					{
						wantCity = list3.FirstOrDefault(IsCity) ?? "";
						if (wantCity.Length > 0)
						{
							break;
						}
					}
				}
			}
		}
		catch
		{
		}
		List<string> list4 = new List<string>();
		if (kw.Length > 0 && (wantDist.Length > 0 || wantCity.Length > 0))
		{
			list4.Add(Regex.Replace($"{kw} {wantDist} {wantCity} {pv}".Trim(), "\\s+", " "));
		}
		list4.Add(name.Trim());
		HashSet<string> seen = new HashSet<string>();
		foreach (string item2 in list4)
		{
			if (list.Count >= 6)
			{
				break;
			}
			try
			{
				foreach (JsonElement item3 in (await NominatimAsync("https://nominatim.openstreetmap.org/search?format=jsonv2&addressdetails=1&limit=10&accept-language=zh-CN&q=" + Uri.EscapeDataString(item2))).EnumerateArray())
				{
					List<string> list5 = CleanParts(J(item3, "display_name"));
					if (list5.Count != 0)
					{
						string text = list5[0];
						bool flag = text.EndsWith("路") || text.EndsWith("街") || text.EndsWith("大道") || text.EndsWith("巷");
						string text2 = DetailOf(list5, flag);
						string text3 = DistOf(list5);
						if (seen.Add(flag ? (text + "|" + text3) : (text + "|" + text2)))
						{
							list.Add(new Place(text, text2, double.Parse(J(item3, "lat"), inv), double.Parse(J(item3, "lon"), inv)));
							dists.Add(text3);
						}
					}
				}
			}
			catch
			{
			}
		}
		if (wantCity.Length > 0 || wantDist.Length > 0)
		{
			List<Place> list6 = new List<Place>();
			for (int i = 0; i < list.Count; i++)
			{
				Place place = list[i];
				string text4 = place.Name + " " + place.Detail;
				bool num = wantDist.Length == 0 || dists[i] == wantDist || place.Name == wantDist || (dists[i].Length == 0 && text4.Contains(wantDist));
				bool flag2 = wantCity.Length == 0 || text4.Contains(wantCity) || text4.Contains(wantCity.TrimEnd('市'));
				if (num & flag2)
				{
					list6.Add(place);
				}
			}
			if (list6.Count > 0)
			{
				list = list6;
			}
		}
		if (list.Count > 0)
		{
			return MergeLocal(list, name);
		}
		string requestUri = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(name) + "&count=20&language=zh&format=json";
		if (Json.Root(await Http.GetStringAsync(requestUri)).TryGetProperty("results", out var value))
		{
			foreach (JsonElement item4 in value.EnumerateArray())
			{
				JsonElement r = item4;
				list.Add(new Place(g("name"), string.Join(" ", new string[3]
				{
					g("country"),
					g("admin1"),
					g("admin2")
				}.Where((string x) => !string.IsNullOrEmpty(x))), r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble()));
				string g(string p)
				{
					if (!r.TryGetProperty(p, out var value2))
					{
						return "";
					}
					return value2.GetString();
				}
			}
		}
		return MergeLocal(list, name);
	}

	private static List<Place> MergeLocal(List<Place> list, string q)
	{
		try
		{
			q = q.Trim();
			if (q.Length == 0)
			{
				return list;
			}
			string k = q.TrimEnd('省', '市', '县', '区');
			if (k.EndsWith("自治"))
			{
				string text = k;
				k = text.Substring(0, text.Length - 2);
			}
			if (k.Length == 0)
			{
				return list;
			}
			HashSet<string> hashSet = new HashSet<string>(list.Select((Place p) => p.Name.TrimEnd('市', '县', '区')));
			foreach (Nmc.Station item in Nmc.All.Where((Nmc.Station s) => s.City.StartsWith(k) || s.Prov.StartsWith(k)).ToList().Distinct()
				.Take(150))
			{
				if (hashSet.Add(item.City.TrimEnd('市', '县', '区')))
				{
					list.Add(new Place(item.City, item.Prov, item.Lat, item.Lon));
				}
			}
		}
		catch (Exception ex)
		{
			Paths.Log("内置城市搜索：" + ex.Message);
		}
		return list;
	}

	public static Task<CityWx> FetchAsync(string name, double lat, double lon, bool main = false)
	{
		return WxSources.FetchAsync(Cfg, name, lat, lon, main);
	}

	public static async Task RefreshOthersAsync(AppSettings s, bool force = false)
	{
		foreach (string item in Others.Keys.Where((string k) => !s.Cities.Any((SavedCity savedCity) => savedCity.Name == k)).ToList())
		{
			Others.Remove(item);
		}
		foreach (SavedCity c in s.Cities.ToList())
		{
			Others.TryGetValue(c.Name, out CityWx old);
			if (old == null || (!old.Loading && (force || !old.Ok || !((DateTime.Now - old.Updated).TotalMinutes < 30.0))))
			{
				if (old == null)
				{
					Dictionary<string, CityWx> others = Others;
					string name = c.Name;
					CityWx cityWx = new CityWx
					{
						Name = c.Name,
						Lat = c.Lat,
						Lon = c.Lon
					};
					CityWx value = cityWx;
					old = cityWx;
					others[name] = value;
				}
				old.Loading = true;
				try
				{
					CityWx value2 = await FetchAsync(c.Name, c.Lat, c.Lon);
					Others[c.Name] = value2;
				}
				catch (Exception e)
				{
					old.Error = Paths.NetError(e);
					old.Loading = false;
				}
				old = null;
			}
		}
	}

	public static async Task RefreshAsync(AppSettings s)
	{
		if (Refreshing)
		{
			return;
		}
		Refreshing = true;
		try
		{
			if (s.AutoLocate && ((s.Lat == 0.0 && s.Lon == 0.0) || (DateTime.Now - Updated).TotalHours > 6.0))
			{
				await LocateByIpAsync(s);
			}
			if (s.Lat == 0.0 && s.Lon == 0.0)
			{
				LastError = "未设置城市";
				return;
			}
			if (Cfg == null)
			{
				Cfg = s;
			}
			CityWx c = await FetchAsync(s.CityName, s.Lat, s.Lon, main: true);
			Air.Uv = -1.0;
			Apply(c, s.CityName);
			FromCache = false;
			LastError = "";
			Fails = 0;
			await Air.RefreshAsync(s.Lat, s.Lon);
			if (c.Aqi >= 0)
			{
				Air.Aqi = c.Aqi;
				Air.Ok = true;
			}
			WxSources.SaveCache(c, s.CityName, s.Lat, s.Lon);
			s.Save();
		}
		catch (Exception ex)
		{
			LastError = Paths.NetError(ex);
			Fails++;
			Paths.Log("天气：" + ex);
		}
		finally
		{
			Refreshing = false;
			LastTry = DateTime.Now;
		}
	}
}
