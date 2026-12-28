using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class Nmc
{
	public record Station(string Code, string Prov, string City, double Lon, double Lat)
	{
		public string Display
		{
			get
			{
				if (!(Prov == City) && !City.StartsWith(Prov.TrimEnd('省', '市')))
				{
					return Prov.Replace("自治区", "").Replace("壮族", "").Replace("回族", "")
						.Replace("维吾尔", "")
						.TrimEnd('省', '市') + " " + City;
				}
				return City;
			}
		}
	}

	private static List<Station> _all;

	private static readonly Dictionary<string, string> Prov = new Dictionary<string, string>
	{
		["北京市"] = "ABJ",
		["天津市"] = "ATJ",
		["河北省"] = "AHE",
		["山西省"] = "ASX",
		["内蒙古自治区"] = "ANM",
		["辽宁省"] = "ALN",
		["吉林省"] = "AJL",
		["黑龙江省"] = "AHL",
		["上海市"] = "ASH",
		["江苏省"] = "AJS",
		["浙江省"] = "AZJ",
		["安徽省"] = "AAH",
		["福建省"] = "AFJ",
		["江西省"] = "AJX",
		["山东省"] = "ASD",
		["河南省"] = "AHA",
		["湖北省"] = "AHB",
		["湖南省"] = "AHN",
		["广东省"] = "AGD",
		["广西壮族自治区"] = "AGX",
		["海南省"] = "AHI",
		["重庆市"] = "ACQ",
		["四川省"] = "ASC",
		["贵州省"] = "AGZ",
		["云南省"] = "AYN",
		["西藏自治区"] = "AXZ",
		["陕西省"] = "ASN",
		["甘肃省"] = "AGS",
		["青海省"] = "AQH",
		["宁夏回族自治区"] = "ANX",
		["新疆维吾尔自治区"] = "AXJ",
		["香港特别行政区"] = "AXG",
		["澳门特别行政区"] = "AAM",
		["台湾省"] = "ATW"
	};

	public static string LastStation = "";

	public static string LastUrl = "";

	public static List<Station> All
	{
		get
		{
			if (_all != null)
			{
				return _all;
			}
			List<Station> list = new List<Station>();
			try
			{
				using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("nmc_stations.txt");
				using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
				string text;
				while ((text = streamReader.ReadLine()) != null)
				{
					string[] array = text.Split('|');
					if (array.Length >= 5 && double.TryParse(array[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && double.TryParse(array[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var result2))
					{
						list.Add(new Station(array[0], array[1], array[2], result, result2));
					}
				}
			}
			catch (Exception ex)
			{
				Paths.Log("站点表：" + ex.Message);
			}
			return _all = list;
		}
	}

	public static double KmTo(Station s, double lat, double lon)
	{
		return Km(lat, lon, s.Lat, s.Lon);
	}

	private static double Km(double la1, double lo1, double la2, double lo2)
	{
		double num = Math.PI / 180.0;
		double num2 = (la2 - la1) * num;
		double num3 = (lo2 - lo1) * num;
		double d = Math.Sin(num2 / 2.0) * Math.Sin(num2 / 2.0) + Math.Cos(la1 * num) * Math.Cos(la2 * num) * Math.Sin(num3 / 2.0) * Math.Sin(num3 / 2.0);
		return 12742.0 * Math.Asin(Math.Sqrt(d));
	}

	public static (Station st, double km) Nearest(double lat, double lon)
	{
		Station item = null;
		double num = double.MaxValue;
		foreach (Station item2 in All)
		{
			double num2 = Km(lat, lon, item2.Lat, item2.Lon);
			if (num2 < num)
			{
				num = num2;
				item = item2;
			}
		}
		return (st: item, km: num);
	}

	public static List<(Station st, double km)> NearestN(double lat, double lon, int n)
	{
		return (from s in All
			select (s: s, Km(lat, lon, s.Lat, s.Lon)) into x
			orderby x.Item2
			select x).Take(n).ToList();
	}

	public static bool Covers(double lat, double lon)
	{
		if (lat < 3.0 || lat > 54.0 || lon < 73.0 || lon > 136.0)
		{
			return false;
		}
		return Nearest(lat, lon).km <= 80.0;
	}

	public static string ProvinceCode(string prov)
	{
		if (prov == null || !Prov.TryGetValue(prov, out string value))
		{
			return null;
		}
		return value;
	}

	public static Station ByCode(string code)
	{
		if (!string.IsNullOrEmpty(code))
		{
			return All.FirstOrDefault((Station s) => s.Code == code);
		}
		return null;
	}

	public static Station FindByName(string prov, string city, string dist)
	{
		string p = Core(prov).Replace("自治", "").Replace("壮族", "").Replace("回族", "")
			.Replace("维吾尔", "");
		List<Station> source = All.Where((Station s) => p.Length == 0 || s.Prov.StartsWith(p)).ToList();
		string[] array = new string[2]
		{
			Core(dist),
			Core(city)
		};
		foreach (string name in array)
		{
			if (name.Length != 0)
			{
				Station station = source.FirstOrDefault((Station s) => s.City == name) ?? source.FirstOrDefault((Station s) => s.City.Split('（')[0] == name) ?? source.FirstOrDefault((Station s) => s.City.Contains("（" + name + "）"));
				if (station != null)
				{
					return station;
				}
			}
		}
		return null;
		static string Core(string n)
		{
			if (!string.IsNullOrEmpty(n))
			{
				if (n.Length <= 2)
				{
					return n;
				}
				return n.TrimEnd('省', '市', '区', '县', '旗');
			}
			return "";
		}
	}

	public static List<Station> Search(string q)
	{
		q = (q ?? "").Trim();
		if (q.Length == 0)
		{
			return new List<Station>();
		}
		return All.Where((Station s) => s.City.Contains(q) || (s.Prov + s.City).Contains(q) || q.Contains(s.City.Split('（')[0])).Take(30).ToList();
	}

	public static async Task<CityWx> FetchAsync(string name, double lat, double lon, string stationOverride)
	{
		Station st = ByCode(stationOverride);
		double km = 0.0;
		if (st == null)
		{
			(st, km) = Nearest(lat, lon);
		}
		if (st == null)
		{
			throw new HttpRequestException("站点表缺失");
		}
		using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(45.0));
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, $"https://www.nmc.cn/rest/weather?stationid={st.Code}&_={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");
		req.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36");
		req.Headers.TryAddWithoutValidation("Referer", "https://www.nmc.cn/");
		using HttpResponseMessage resp = await Paths.Http.SendAsync(req, cts.Token);
		resp.EnsureSuccessStatusCode();
		if (!Json.Root(await resp.Content.ReadAsStringAsync(cts.Token)).TryGetProperty("data", out var value) || value.ValueKind != JsonValueKind.Object)
		{
			throw new HttpRequestException("中央气象台没有返回这个站点的数据");
		}
		CityWx cityWx = new CityWx
		{
			Name = name,
			Lat = lat,
			Lon = lon,
			Source = "中央气象台",
			Station = st.Display + ((km > 0.0) ? $"（约 {km:0} 公里）" : "")
		};
		if (value.TryGetProperty("real", out var value2) && value2.ValueKind == JsonValueKind.Object)
		{
			JsonElement e = (value2.TryGetProperty("weather", out var value3) ? value3 : default(JsonElement));
			if (e.ValueKind == JsonValueKind.Object)
			{
				cityWx.Temp = WxSources.Num(e, "temperature");
				cityWx.Feels = WxSources.Num(e, "feelst");
				double num = WxSources.Num(e, "humidity");
				cityWx.Humidity = ((num == -999.0) ? (-1.0) : num);
				int num2 = WxSources.FromText(WxSources.Str(e, "info"));
				if (num2 < 0 && int.TryParse(WxSources.Str(e, "img"), out var result))
				{
					num2 = WxSources.FromCma(result);
				}
				cityWx.Code = num2;
			}
			if (value2.TryGetProperty("wind", out var value4) && value4.ValueKind == JsonValueKind.Object)
			{
				double num3 = WxSources.Num(value4, "speed");
				cityWx.Wind = ((num3 == -999.0) ? WxSources.PowerKmh(WxSources.Str(value4, "power")) : (num3 * 3.6));
				double num4 = WxSources.Num(value4, "degree");
				cityWx.WindDir = ((num4 == -999.0) ? WxSources.DirDeg(WxSources.Str(value4, "direct")) : num4);
			}
			if (DateTime.TryParse(WxSources.Str(value2, "publish_time"), out var result2))
			{
				cityWx.ObsTime = result2;
			}
		}
		if (value.TryGetProperty("air", out var value5) && value5.ValueKind == JsonValueKind.Object)
		{
			double num5 = WxSources.Num(value5, "aqi");
			if (num5 >= 0.0)
			{
				cityWx.Aqi = (int)num5;
			}
		}
		if (value.TryGetProperty("tempchart", out var value6) && value6.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item2 in value6.EnumerateArray())
			{
				if (DateTime.TryParseExact(WxSources.Str(item2, "time"), "yyyy/MM/dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result3))
				{
					int num6 = WxSources.FromText(WxSources.Str(item2, "day_text"));
					if (num6 < 0 && int.TryParse(WxSources.Str(item2, "day_img"), out var result4))
					{
						num6 = WxSources.FromCma(result4);
					}
					if (num6 < 0)
					{
						num6 = WxSources.FromText(WxSources.Str(item2, "night_text"));
					}
					WeatherDay item = new WeatherDay
					{
						Date = result3.Date,
						Code = num6,
						Max = WxSources.Num(item2, "max_temp"),
						Min = WxSources.Num(item2, "min_temp"),
						Rain = -1.0,
						Wind = -1.0
					};
					((result3.Date < DateTime.Today) ? cityWx.Past : cityWx.Days).Add(item);
				}
			}
		}
		if (value.TryGetProperty("predict", out var value7) && value7.TryGetProperty("detail", out var value8) && value8.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item3 in value8.EnumerateArray())
			{
				JsonElement x = item3;
				if (DateTime.TryParse(WxSources.Str(x, "date"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) && !(dt.Date < DateTime.Today))
				{
					JsonElement e2 = Part("day", "weather");
					JsonElement e3 = Part("night", "weather");
					JsonElement e4 = Part("day", "wind");
					JsonElement e5 = Part("night", "wind");
					int num7 = WxSources.FromText(WxSources.Str(e2, "info"));
					if (num7 < 0)
					{
						num7 = WxSources.FromText(WxSources.Str(e3, "info"));
					}
					double max = ((e2.ValueKind == JsonValueKind.Object) ? WxSources.Num(e2, "temperature") : (-999.0));
					double min = ((e3.ValueKind == JsonValueKind.Object) ? WxSources.Num(e3, "temperature") : (-999.0));
					string text = WxSources.Str(e4, "power");
					string t = WxSources.Str(e4, "direct");
					if (((text != null && text.Length == 0) || text == "9999") ? true : false)
					{
						text = WxSources.Str(e5, "power");
						t = WxSources.Str(e5, "direct");
					}
					WeatherDay weatherDay = cityWx.Days.FirstOrDefault((WeatherDay y) => y.Date == dt.Date);
					if (weatherDay == null)
					{
						weatherDay = new WeatherDay
						{
							Date = dt.Date,
							Max = max,
							Min = min,
							Rain = -1.0
						};
						cityWx.Days.Add(weatherDay);
					}
					if (num7 >= 0)
					{
						weatherDay.Code = num7;
					}
					if (weatherDay.Max == -999.0)
					{
						weatherDay.Max = max;
					}
					if (weatherDay.Min == -999.0)
					{
						weatherDay.Min = min;
					}
					weatherDay.Wind = WxSources.PowerKmh(text);
					weatherDay.WindDir = WxSources.DirDeg(t);
					double num8 = WxSources.Num(x, "precipitation");
					if (num8 >= 0.0)
					{
						weatherDay.RainMm = num8;
					}
				}
				JsonElement Part(string p, string q)
				{
					if (!x.TryGetProperty(p, out var value10) || !value10.TryGetProperty(q, out var value11))
					{
						return default;
					}
					return value11;
				}
			}
		}
		cityWx.Days.Sort((WeatherDay p, WeatherDay q) => p.Date.CompareTo(q.Date));
		cityWx.Past.Sort((WeatherDay p, WeatherDay q) => p.Date.CompareTo(q.Date));
		WeatherDay weatherDay2 = cityWx.Days.FirstOrDefault((WeatherDay d) => d.Date == DateTime.Today);
		if (cityWx.Code < 0)
		{
			cityWx.CodeGuess = true;
			int num9 = weatherDay2?.Code ?? (-1);
			cityWx.Code = ((num9 >= 0 && !Weather.IsWet(num9)) ? num9 : 2);
		}
		cityWx.Updated = DateTime.Now;
		cityWx.Ok = cityWx.Days.Count > 0 && cityWx.Temp != -999.0;
		cityWx.StationCode = st.Code;
		if (value2.ValueKind == JsonValueKind.Object && value2.TryGetProperty("station", out var value9))
		{
			cityWx.PageUrl = "https://www.nmc.cn/publish/forecast" + WxSources.Str(value9, "url").Replace("/publish/forecast", "");
		}
		return cityWx;
	}
}
