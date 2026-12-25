using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace YunCal;

public static class WxSources
{
	private sealed class CacheFile
	{
		public CityWx Main;

		public int Aqi = -1;

		public double Pm25 = -1.0;

		public double Uv = -1.0;

		public string City = "";

		public double Lat;

		public double Lon;
	}

	public static readonly string[] SourceNames = new string[4] { "自动（推荐）", "中央气象台", "Open-Meteo", "自定义接口" };

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static readonly (string t, int c)[] TextCodes = new (string, int)[38]
	{
		("雷阵雨伴有冰雹", 96),
		("雷阵雨", 95),
		("大暴雨到特大暴雨", 1012),
		("特大暴雨", 1012),
		("暴雨到大暴雨", 1011),
		("大暴雨", 1011),
		("大到暴雨", 82),
		("暴雨", 82),
		("中到大雨", 65),
		("大雨", 65),
		("小到中雨", 63),
		("中雨", 63),
		("阵雨", 80),
		("冻雨", 66),
		("雨夹雪", 1006),
		("小雨", 61),
		("毛毛雨", 51),
		("大到暴雪", 1017),
		("暴雪", 1017),
		("中到大雪", 75),
		("大雪", 75),
		("小到中雪", 73),
		("中雪", 73),
		("阵雪", 85),
		("小雪", 71),
		("强沙尘暴", 1031),
		("沙尘暴", 1020),
		("扬沙", 1030),
		("浮尘", 1029),
		("霾", 1053),
		("浓雾", 1032),
		("大雾", 1032),
		("雾", 45),
		("多云", 2),
		("阴", 3),
		("晴", 0),
		("雪", 71),
		("雨", 61)
	};

	private static readonly string[] Dirs = new string[8] { "北", "东北", "东", "东南", "南", "西南", "西", "西北" };

	private static readonly JsonSerializerOptions CacheJson = new JsonSerializerOptions
	{
		IncludeFields = true,
		WriteIndented = false,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};

	public static async Task<CityWx> FetchAsync(AppSettings s, string name, double lat, double lon, bool main)
	{
		if (s == null)
		{
			s = new AppSettings();
		}
		bool cn = Nmc.Covers(lat, lon);
		List<string> order = new List<string>();
		switch (s.WeatherSource)
		{
		case 1:
			order.AddRange(new string[2] { "nmc", "om" });
			break;
		case 2:
			order.AddRange(new string[2] { "om", "nmc" });
			break;
		case 3:
			order.AddRange(new string[3] { "custom", "om", "nmc" });
			break;
		default:
			order.AddRange((!cn) ? new string[2] { "om", "nmc" } : new string[2] { "nmc", "om" });
			break;
		}
		if (s.WeatherSource == 3 && string.IsNullOrWhiteSpace(s.CustomWxUrl))
		{
			order.Remove("custom");
		}
		if (!cn)
		{
			order.Remove("nmc");
		}
		if (s.WeatherStrict && order.Count > 1)
		{
			order.RemoveRange(1, order.Count - 1);
		}
		if (order.Count == 0)
		{
			order.Add("om");
		}
		Dictionary<string, Task<CityWx>> tasks = order.ToDictionary((string k) => k, (string k) => Run(k, s, name, lat, lon, main));
		try
		{
			await Task.WhenAll(tasks.Values);
		}
		catch
		{
		}
		CityWx primary = null;
		List<string> list = new List<string>();
		List<CityWx> list2 = new List<CityWx>();
		foreach (string item in order)
		{
			Task<CityWx> task = tasks[item];
			if (task.Status == TaskStatus.RanToCompletion && task.Result != null && task.Result.Ok)
			{
				if (primary == null)
				{
					primary = task.Result;
				}
				else
				{
					list2.Add(task.Result);
				}
			}
			else
			{
				list.Add(Label(item) + "：" + ((task.Exception != null) ? Paths.NetError(task.Exception.GetBaseException()) : "无数据"));
			}
		}
		if (primary == null)
		{
			throw new HttpRequestException(string.Join("；", list));
		}
		if (list.Count > 0)
		{
			Paths.Log("天气源部分失败（" + name + "）：" + string.Join("；", list));
		}
		foreach (CityWx item2 in list2)
		{
			Merge(primary, item2);
		}
		primary.Name = name;
		primary.Lat = lat;
		primary.Lon = lon;
		if ((main && s.CmaEnabled && !string.IsNullOrWhiteSpace(s.CmaKey)) & cn)
		{
			try
			{
				if (await Cma.ApplyAsync(primary, s.CmaKey, s.CmaPwdPlain, lat, lon))
				{
					primary.Source += " · 实况：中国气象数据网";
				}
			}
			catch (Exception ex)
			{
				Cma.LastError = Paths.NetError(ex);
				Paths.Log("中国气象数据网：" + ex.Message);
			}
		}
		Normalize(primary);
		return primary;
	}

	private static string Label(string k)
	{
		return k switch
		{
			"nmc" => "中央气象台", 
			"om" => "Open-Meteo", 
			"custom" => "自定义接口", 
			_ => k, 
		};
	}

	private static Task<CityWx> Run(string k, AppSettings s, string name, double lat, double lon, bool main)
	{
		if (!(k == "nmc"))
		{
			if (k == "custom")
			{
				return OpenMeteo.FetchAsync(name, lat, lon, s.CustomWxUrl, "自定义接口");
			}
			return OpenMeteo.FetchAsync(name, lat, lon, null, "Open-Meteo");
		}
		return Nmc.FetchAsync(name, lat, lon, main ? s.NmcStation : "");
	}

	public static void Merge(CityWx a, CityWx b)
	{
		Days(a.Days, b.Days);
		Days(a.Past, b.Past);
		if (a.UvMax < 0.0)
		{
			a.UvMax = b.UvMax;
		}
		if (a.Uv < 0.0)
		{
			a.Uv = b.Uv;
		}
		if (a.Temp == -999.0)
		{
			a.Temp = b.Temp;
			a.Feels = b.Feels;
			a.Code = b.Code;
		}
		else if (a.CodeGuess && b.Temp != -999.0 && b.Code >= 0 && !b.CodeGuess && !Weather.IsWet(b.Code))
		{
			a.Code = b.Code;
			a.CodeGuess = false;
		}
		if (a.Humidity < 0.0)
		{
			a.Humidity = b.Humidity;
		}
		if (a.Feels == -999.0)
		{
			a.Feels = b.Feels;
		}
		if (a.Wind < 0.0)
		{
			a.Wind = b.Wind;
			a.WindDir = b.WindDir;
		}
		if (a.Aqi < 0)
		{
			a.Aqi = b.Aqi;
		}
		if (!a.Source.Contains(b.Source))
		{
			a.Source = a.Source + " + " + b.Source + "（补充）";
		}
		static void Days(List<WeatherDay> dst, List<WeatherDay> src)
		{
			foreach (WeatherDay d in src)
			{
				WeatherDay weatherDay = dst.FirstOrDefault((WeatherDay y) => y.Date.Date == d.Date.Date);
				if (weatherDay == null)
				{
					dst.Add(d);
				}
				else
				{
					if (weatherDay.Rain < 0.0)
					{
						weatherDay.Rain = d.Rain;
					}
					if (weatherDay.Wind < 0.0)
					{
						weatherDay.Wind = d.Wind;
						weatherDay.WindDir = d.WindDir;
					}
					if (weatherDay.Code < 0)
					{
						weatherDay.Code = d.Code;
					}
					if (weatherDay.Max == -999.0)
					{
						weatherDay.Max = d.Max;
					}
					if (weatherDay.Min == -999.0)
					{
						weatherDay.Min = d.Min;
					}
				}
			}
			dst.Sort((WeatherDay p, WeatherDay q) => p.Date.CompareTo(q.Date));
		}
	}

	public static void Normalize(CityWx c)
	{
		foreach (WeatherDay d in c.Days.Where((WeatherDay weatherDay) => weatherDay.Date.Date < DateTime.Today).ToList())
		{
			c.Days.Remove(d);
			if (!c.Past.Any((WeatherDay p) => p.Date.Date == d.Date.Date))
			{
				c.Past.Add(d);
			}
		}
		c.Past.RemoveAll((WeatherDay p) => p.Date.Date >= DateTime.Today || p.Date.Date < DateTime.Today.AddDays(-31.0));
		c.Past.Sort((WeatherDay p, WeatherDay q) => p.Date.CompareTo(q.Date));
		foreach (WeatherDay item in c.Days.Concat(c.Past))
		{
			if (item.Max == -999.0 && item.Min != -999.0)
			{
				item.Max = item.Min;
			}
			if (item.Min == -999.0 && item.Max != -999.0)
			{
				item.Min = item.Max;
			}
		}
		c.Days.RemoveAll((WeatherDay weatherDay) => weatherDay.Max == -999.0);
		c.Past.RemoveAll((WeatherDay weatherDay) => weatherDay.Max == -999.0);
		if (c.Feels == -999.0)
		{
			c.Feels = c.Temp;
		}
		c.Ok = c.Days.Count > 0 && c.Temp != -999.0;
	}

	public static int FromCma(int img)
	{
		switch (img)
		{
		case 0:
			return 0;
		case 1:
			return 2;
		case 2:
			return 3;
		case 3:
			return 80;
		case 4:
			return 95;
		case 5:
			return 96;
		case 6:
			return 1006;
		case 7:
			return 61;
		case 8:
			return 63;
		case 9:
			return 65;
		case 10:
			return 82;
		case 11:
			return 1011;
		case 12:
			return 1012;
		case 13:
			return 85;
		case 14:
			return 71;
		case 15:
			return 73;
		case 16:
			return 75;
		case 17:
			return 1017;
		case 18:
			return 45;
		case 19:
			return 66;
		case 20:
			return 1020;
		case 21:
			return 63;
		case 22:
			return 65;
		case 23:
			return 82;
		case 24:
			return 1011;
		case 25:
			return 1012;
		case 26:
			return 73;
		case 27:
			return 75;
		case 28:
			return 1017;
		case 29:
			return 1029;
		case 30:
			return 1030;
		case 31:
			return 1031;
		case 32:
		case 49:
		case 57:
		case 58:
			return 1032;
		case 53:
		case 54:
		case 55:
		case 56:
			return 1053;
		case 301:
			return 61;
		case 302:
			return 71;
		default:
			return -1;
		}
	}

	public static int FromText(string t)
	{
		if (string.IsNullOrWhiteSpace(t) || t == "9999")
		{
			return -1;
		}
		t = t.Trim();
		if (t.Contains('转'))
		{
			t = t.Substring(0, t.IndexOf('转'));
		}
		(string, int)[] textCodes = TextCodes;
		for (int i = 0; i < textCodes.Length; i++)
		{
			var (text, result) = textCodes[i];
			if (t == text)
			{
				return result;
			}
		}
		textCodes = TextCodes;
		for (int i = 0; i < textCodes.Length; i++)
		{
			var (value, result2) = textCodes[i];
			if (t.Contains(value))
			{
				return result2;
			}
		}
		return -1;
	}

	public static double Num(JsonElement e, string p)
	{
		if (!e.TryGetProperty(p, out var value))
		{
			return -999.0;
		}
		double num;
		if (value.ValueKind == JsonValueKind.Number)
		{
			num = value.GetDouble();
		}
		else
		{
			if (value.ValueKind != JsonValueKind.String || !double.TryParse(value.GetString(), NumberStyles.Float, Inv, out var result))
			{
				return -999.0;
			}
			num = result;
		}
		if (!(num >= 9999.0) && !(num <= -9999.0))
		{
			return num;
		}
		return -999.0;
	}

	public static string Str(JsonElement e, string p)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(p, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return value.GetString() ?? "";
	}

	public static double DirDeg(string t)
	{
		if (string.IsNullOrEmpty(t))
		{
			return -1.0;
		}
		t = t.Replace("风", "").Replace("偏", "").Trim();
		int num = Array.IndexOf(Dirs, t);
		return (num < 0) ? (-1) : (num * 45);
	}

	public static double PowerKmh(string p)
	{
		if (string.IsNullOrEmpty(p) || p == "9999")
		{
			return -1.0;
		}
		if (p.Contains("微风") || p.Contains("无持续"))
		{
			return 5.0;
		}
		MatchCollection matchCollection = Regex.Matches(p, "\\d+");
		if (matchCollection.Count == 0)
		{
			return -1.0;
		}
		int value = int.Parse(matchCollection[matchCollection.Count - 1].Value);
		double[] array = new double[13]
		{
			0.0, 1.0, 6.0, 12.0, 20.0, 29.0, 39.0, 50.0, 62.0, 75.0,
			89.0, 103.0, 118.0
		};
		return array[Math.Clamp(value, 0, array.Length - 1)] + 0.5;
	}

	public static void SaveCache(CityWx c, string city, double lat, double lon)
	{
		try
		{
			File.WriteAllText(Paths.File("wx_cache.json"), JsonSerializer.Serialize(new CacheFile
			{
				Main = c,
				Aqi = (Air.Ok ? Air.Aqi : (-1)),
				Pm25 = Air.Pm25,
				Uv = Air.Uv,
				City = city,
				Lat = lat,
				Lon = lon
			}, CacheJson));
		}
		catch
		{
		}
	}

	public static bool LoadCache(AppSettings s)
	{
		try
		{
			string path = Paths.File("wx_cache.json");
			if (!File.Exists(path))
			{
				return false;
			}
			CacheFile cacheFile = JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(path), CacheJson);
			if (cacheFile?.Main == null || (DateTime.Now - cacheFile.Main.Updated).TotalDays > 3.0)
			{
				return false;
			}
			if (s.Lat != 0.0 && (Math.Abs(cacheFile.Lat - s.Lat) > 0.05 || Math.Abs(cacheFile.Lon - s.Lon) > 0.05))
			{
				return false;
			}
			Normalize(cacheFile.Main);
			if (!cacheFile.Main.Ok)
			{
				return false;
			}
			Weather.Apply(cacheFile.Main, string.IsNullOrEmpty(s.CityName) ? cacheFile.City : s.CityName);
			if (cacheFile.Aqi >= 0)
			{
				Air.Aqi = cacheFile.Aqi;
				Air.Pm25 = cacheFile.Pm25;
				Air.Ok = true;
			}
			Air.Uv = cacheFile.Uv;
			Weather.FromCache = true;
			return true;
		}
		catch
		{
			return false;
		}
	}
}
