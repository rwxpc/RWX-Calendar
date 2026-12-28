using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class Amap
{
	public static string Key = "";

	public static string LastError = "";

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static async Task<JsonElement?> Get(string path, string query, string key = null)
	{
		if (key == null)
		{
			key = Key;
		}
		if (string.IsNullOrWhiteSpace(key))
		{
			return null;
		}
		using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(6.0));
		JsonElement jsonElement = Json.Root(await Paths.Http.GetStringAsync($"https://restapi.amap.com/v3/{path}?key={Uri.EscapeDataString(key.Trim())}&{query}", cts.Token));
		if (S(jsonElement, "status") != "1")
		{
			LastError = S(jsonElement, "info") + "（" + S(jsonElement, "infocode") + "）";
			return null;
		}
		LastError = "";
		return jsonElement;
	}

	private static string S(JsonElement e, string k)
	{
		if (!e.TryGetProperty(k, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return value.GetString() ?? "";
	}

	public static async Task<string> TestAsync(string key)
	{
		try
		{
			return (await Get("geocode/regeo", "location=116.397428,39.90923", key)).HasValue ? null : LastError;
		}
		catch (Exception ex)
		{
			return "连接失败：" + ex.Message;
		}
	}

	private static bool OutCn(double lat, double lon)
	{
		if (!(lon < 72.004) && !(lon > 137.8347) && !(lat < 0.8293))
		{
			return lat > 55.8271;
		}
		return true;
	}

	private static double TLat(double x, double y)
	{
		return -100.0 + 2.0 * x + 3.0 * y + 0.2 * y * y + 0.1 * x * y + 0.2 * Math.Sqrt(Math.Abs(x)) + (20.0 * Math.Sin(6.0 * x * Math.PI) + 20.0 * Math.Sin(2.0 * x * Math.PI)) * 2.0 / 3.0 + (20.0 * Math.Sin(y * Math.PI) + 40.0 * Math.Sin(y / 3.0 * Math.PI)) * 2.0 / 3.0 + (160.0 * Math.Sin(y / 12.0 * Math.PI) + 320.0 * Math.Sin(y * Math.PI / 30.0)) * 2.0 / 3.0;
	}

	private static double TLon(double x, double y)
	{
		return 300.0 + x + 2.0 * y + 0.1 * x * x + 0.1 * x * y + 0.1 * Math.Sqrt(Math.Abs(x)) + (20.0 * Math.Sin(6.0 * x * Math.PI) + 20.0 * Math.Sin(2.0 * x * Math.PI)) * 2.0 / 3.0 + (20.0 * Math.Sin(x * Math.PI) + 40.0 * Math.Sin(x / 3.0 * Math.PI)) * 2.0 / 3.0 + (150.0 * Math.Sin(x / 12.0 * Math.PI) + 300.0 * Math.Sin(x / 30.0 * Math.PI)) * 2.0 / 3.0;
	}

	public static (double lat, double lon) Wgs2Gcj(double lat, double lon)
	{
		if (OutCn(lat, lon))
		{
			return (lat: lat, lon: lon);
		}
		double num = TLat(lon - 105.0, lat - 35.0);
		double num2 = TLon(lon - 105.0, lat - 35.0);
		double num3 = lat / 180.0 * Math.PI;
		double num4 = Math.Sin(num3);
		num4 = 1.0 - 0.006693421622965943 * num4 * num4;
		double num5 = Math.Sqrt(num4);
		num = num * 180.0 / (6335552.717000426 / (num4 * num5) * Math.PI);
		num2 = num2 * 180.0 / (6378245.0 / num5 * Math.Cos(num3) * Math.PI);
		return (lat: lat + num, lon: lon + num2);
	}

	public static (double lat, double lon) Gcj2Wgs(double lat, double lon)
	{
		(double, double) tuple = Wgs2Gcj(lat, lon);
		return (lat: lat * 2.0 - tuple.Item1, lon: lon * 2.0 - tuple.Item2);
	}

	private static (double lat, double lon) Loc(string s)
	{
		string[] array = s.Split(',');
		return Gcj2Wgs(double.Parse(array[1], Inv), double.Parse(array[0], Inv));
	}

	public static async Task<(string prov, string city, string dist, string town)?> RegeoAsync(double lat, double lon)
	{
		try
		{
			(double, double) tuple = Wgs2Gcj(lat, lon);
			JsonElement? jsonElement = await Get("geocode/regeo", "extensions=base&location=" + tuple.Item2.ToString("F6", Inv) + "," + tuple.Item1.ToString("F6", Inv));
			if (!jsonElement.HasValue)
			{
				return null;
			}
			JsonElement property = jsonElement.Value.GetProperty("regeocode").GetProperty("addressComponent");
			string item = S(property, "province");
			string item2 = S(property, "city");
			string text = S(property, "district");
			string text2 = S(property, "township");
			if (text.Length == 0 && text2.Length == 0)
			{
				return null;
			}
			return (item, item2, text, text2);
		}
		catch (Exception ex)
		{
			LastError = ex.Message;
			return null;
		}
	}

	public static async Task<List<Weather.Place>> SearchAsync(string q)
	{
		List<Weather.Place> list = new List<Weather.Place>();
		if (string.IsNullOrWhiteSpace(Key) || string.IsNullOrWhiteSpace(q))
		{
			return list;
		}
		HashSet<string> seen = new HashSet<string>();
		try
		{
			JsonElement? jsonElement = await Get("config/district", "subdistrict=1&extensions=base&offset=20&keywords=" + Uri.EscapeDataString(q.Trim()));
			if (jsonElement.HasValue && jsonElement.Value.TryGetProperty("districts", out var value))
			{
				foreach (JsonElement item in value.EnumerateArray())
				{
					string text = S(item, "name");
					string text2 = S(item, "center");
					string text3 = S(item, "level");
					if (text.Length == 0 || text2.Length == 0 || text3 == "street")
					{
						continue;
					}
					if (seen.Add(text + "|"))
					{
						(double, double) tuple = Loc(text2);
						list.Add(new Weather.Place(text, text3 switch
						{
							"district" => "区县", 
							"city" => "地级市", 
							"province" => "省级", 
							_ => "", 
						}, tuple.Item1, tuple.Item2));
					}
					if (text3 == "district" || !item.TryGetProperty("districts", out var value2))
					{
						continue;
					}
					foreach (JsonElement item2 in value2.EnumerateArray())
					{
						string text4 = S(item2, "name");
						string text5 = S(item2, "center");
						if (text4.Length != 0 && text5.Length != 0 && seen.Add(text4 + "|" + text))
						{
							(double, double) tuple2 = Loc(text5);
							list.Add(new Weather.Place(text4, text, tuple2.Item1, tuple2.Item2));
						}
					}
				}
			}
		}
		catch
		{
		}
		try
		{
			JsonElement? jsonElement2 = await Get("geocode/geo", "address=" + Uri.EscapeDataString(q.Trim()));
			if (jsonElement2.HasValue && jsonElement2.Value.TryGetProperty("geocodes", out var value3))
			{
				string name = default;
				foreach (JsonElement item3 in value3.EnumerateArray())
				{
					string text6 = S(item3, "province");
					string text7 = S(item3, "city");
					string text8 = S(item3, "district");
					string text9 = S(item3, "township");
					string text10 = S(item3, "formatted_address");
					string text11 = S(item3, "level");
					ref string reference = ref name;
					string text12;
					if (text11.Contains("乡镇") && text9.Length > 0)
					{
						text12 = text9;
					}
					else if (text11.Contains("区县") && text8.Length > 0)
					{
						text12 = text8;
					}
					else if (text11.Contains("市") && text7.Length > 0)
					{
						text12 = text7;
					}
					else
					{
						text12 = (text11.Contains("省") ? text6 : text10.Replace(text6, "").Replace(text7, "").Replace(text8, ""));
					}
					reference = text12;
					if (name.Length == 0)
					{
						name = text10;
					}
					string text13 = string.Join(" ", new string[3] { text6, text7, text8 }.Where((string x) => x.Length > 0 && x != name).Distinct());
					if (!seen.Contains(name + "|") && seen.Add(name + "|" + text13) && S(item3, "location").Length != 0)
					{
						(double, double) tuple3 = Loc(S(item3, "location"));
						list.Add(new Weather.Place(name, text13, tuple3.Item1, tuple3.Item2));
					}
				}
			}
		}
		catch
		{
		}
		try
		{
			JsonElement? jsonElement3 = await Get("place/text", "offset=20&page=1&extensions=base&keywords=" + Uri.EscapeDataString(q.Trim()));
			if (jsonElement3.HasValue && jsonElement3.Value.TryGetProperty("pois", out var value4))
			{
				foreach (JsonElement item4 in value4.EnumerateArray())
				{
					string text14 = S(item4, "name");
					string text15 = S(item4, "location");
					string text16 = S(item4, "adname");
					if (text14.Length != 0 && text15.Length != 0 && list.Count < 80)
					{
						string detail = string.Join(" ", new string[4]
						{
							S(item4, "pname"),
							S(item4, "cityname"),
							text16,
							S(item4, "address")
						}.Where((string x) => x.Length > 0).Distinct());
						if (seen.Add(text14 + "|" + text16))
						{
							(double, double) tuple4 = Loc(text15);
							list.Add(new Weather.Place(text14, detail, tuple4.Item1, tuple4.Item2));
						}
					}
				}
			}
		}
		catch
		{
		}
		return list;
	}
}
