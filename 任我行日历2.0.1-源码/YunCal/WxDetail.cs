using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace YunCal;

public static class WxDetail
{
	public sealed class Hour
	{
		public DateTime Time;

		public double Temp;

		public double Prec;

		public double Pop;

		public int Code;
	}

	public sealed class Idx
	{
		public string Name;

		public string Level;

		public string Tip;

		public Idx(string n, string l, string t)
		{
			Name = n;
			Level = l;
			Tip = t;
		}
	}

	public static bool Ok;

	public static DateTime Updated;

	public static double Pressure = -1.0;

	public static double Visibility = -1.0;

	public static DateTime Sunrise;

	public static DateTime Sunset;

	public static double[] Rain15;

	public static DateTime Rain15Start;

	public static List<Hour> Hours = new List<Hour>();

	private static bool _busy;

	public static double Lat;

	public static double Lon;

	public static bool Stale
	{
		get
		{
			if (Ok && !((DateTime.Now - Updated).TotalMinutes > 30.0) && !(Math.Abs(Lat - (Weather.Cfg?.Lat ?? Lat)) > 0.01))
			{
				return Math.Abs(Lon - (Weather.Cfg?.Lon ?? Lon)) > 0.01;
			}
			return true;
		}
	}

	public static bool WetNow
	{
		get
		{
			if (Weather.Ok)
			{
				return Wet(Weather.Kind(Weather.Code));
			}
			return false;
		}
	}

	public static bool Snowy
	{
		get
		{
			if (Weather.Kind(Weather.Code) == WxKind.Snow)
			{
				return true;
			}
			foreach (Hour item in Hours.Take(3))
			{
				if (Weather.Kind(item.Code) == WxKind.Snow)
				{
					return true;
				}
			}
			if (Weather.Temp > -90.0)
			{
				return Weather.Temp <= 0.0;
			}
			return false;
		}
	}

	public static async Task RefreshAsync(double lat, double lon)
	{
		if (_busy || (lat == 0.0 && lon == 0.0))
		{
			return;
		}
		_busy = true;
		try
		{
			CultureInfo invariantCulture = CultureInfo.InvariantCulture;
			string requestUri = "https://api.open-meteo.com/v1/forecast?latitude=" + lat.ToString("0.####", invariantCulture) + "&longitude=" + lon.ToString("0.####", invariantCulture) + "&current=temperature_2m,weather_code,pressure_msl,visibility&minutely_15=precipitation&forecast_minutely_15=16&hourly=temperature_2m,weather_code,precipitation,precipitation_probability&forecast_hours=25&daily=sunrise,sunset&forecast_days=2&timezone=auto";
			JsonElement jsonElement = Json.Root(await Paths.Http.GetStringAsync(requestUri));
			if (jsonElement.TryGetProperty("current", out var value))
			{
				Pressure = N(value, "pressure_msl");
				Visibility = N(value, "visibility");
			}
			if (jsonElement.TryGetProperty("minutely_15", out var value2))
			{
				JsonElement[] array = A(value2, "time");
				JsonElement[] a = A(value2, "precipitation");
				DateTime now = DateTime.Now;
				int num = 0;
				for (int i = 0; i < array.Length; i++)
				{
					if (T(array[i]) <= now)
					{
						num = i;
					}
				}
				List<double> list = new List<double>();
				for (int j = num; j < array.Length; j++)
				{
					list.Add(Math.Max(0.0, AN(a, j)));
				}
				Rain15 = ((list.Count >= 4) ? list.ToArray() : null);
				Rain15Start = ((num < array.Length) ? T(array[num]) : DateTime.MinValue);
			}
			if (jsonElement.TryGetProperty("hourly", out var value3))
			{
				JsonElement[] array2 = A(value3, "time");
				JsonElement[] a2 = A(value3, "temperature_2m");
				JsonElement[] a3 = A(value3, "weather_code");
				JsonElement[] a4 = A(value3, "precipitation");
				JsonElement[] a5 = A(value3, "precipitation_probability");
				List<Hour> list2 = new List<Hour>();
				DateTime dateTime = DateTime.Now.Date.AddHours(DateTime.Now.Hour);
				for (int k = 0; k < array2.Length; k++)
				{
					DateTime dateTime2 = T(array2[k]);
					if (!(dateTime2 < dateTime))
					{
						list2.Add(new Hour
						{
							Time = dateTime2,
							Temp = AN(a2, k),
							Code = (int)Math.Max(0.0, AN(a3, k)),
							Prec = Math.Max(0.0, AN(a4, k)),
							Pop = Math.Max(0.0, AN(a5, k))
						});
						if (list2.Count >= 24)
						{
							break;
						}
					}
				}
				Hours = list2;
			}
			if (jsonElement.TryGetProperty("daily", out var value4))
			{
				JsonElement[] array3 = A(value4, "sunrise");
				JsonElement[] array4 = A(value4, "sunset");
				if (array3.Length != 0)
				{
					Sunrise = T(array3[0]);
				}
				if (array4.Length != 0)
				{
					Sunset = T(array4[0]);
				}
			}
			Lat = lat;
			Lon = lon;
			Updated = DateTime.Now;
			Ok = Hours.Count > 0;
		}
		catch (Exception ex)
		{
			Paths.Log("天气详情：" + ex.Message);
		}
		finally
		{
			_busy = false;
		}
		static JsonElement[] A(JsonElement o, string p)
		{
			if (!o.TryGetProperty(p, out var value5) || value5.ValueKind != JsonValueKind.Array)
			{
				return new JsonElement[0];
			}
			return value5.EnumerateArray().ToArray();
		}
		static double AN(JsonElement[] array5, int num2)
		{
			if (num2 >= array5.Length || array5[num2].ValueKind != JsonValueKind.Number)
			{
				return -1.0;
			}
			return array5[num2].GetDouble();
		}
		static double N(JsonElement o, string p)
		{
			if (!o.TryGetProperty(p, out var value5) || value5.ValueKind != JsonValueKind.Number)
			{
				return -1.0;
			}
			return value5.GetDouble();
		}
		static DateTime T(JsonElement e)
		{
			if (e.ValueKind != JsonValueKind.String || !DateTime.TryParse(e.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
			{
				return DateTime.MinValue;
			}
			return result;
		}
	}

	private static bool Wet(WxKind k)
	{
		if (k != WxKind.Drizzle && k != WxKind.Rain && k != WxKind.Snow)
		{
			return k == WxKind.Thunder;
		}
		return true;
	}

	private static bool WetHour(Hour h)
	{
		if (!(h.Prec >= 0.1) && !(h.Pop >= 60.0))
		{
			return Wet(Weather.Kind(h.Code));
		}
		return true;
	}

	public static string RainNow()
	{
		bool snowy = Snowy;
		string text = (snowy ? "下雪" : "下雨");
		if (WetNow)
		{
			bool flag = Weather.Kind(Weather.Code) == WxKind.Thunder;
			int num = -1;
			if (Rain15 != null)
			{
				for (int i = 0; i < Rain15.Length; i++)
				{
					if (Rain15[i] < 0.05)
					{
						num = i;
						break;
					}
				}
			}
			string text2 = ((num > 0) ? $"，约 {Rain15Start.AddMinutes(num * 15):HH:mm} 停" : "");
			if (text2.Length == 0)
			{
				for (int j = 0; j < Math.Min(6, Hours.Count); j++)
				{
					if (!WetHour(Hours[j]))
					{
						if (j > 0)
						{
							text2 = $"，约 {Hours[j].Time.Hour} 点停";
						}
						break;
					}
				}
			}
			return "正在" + (flag ? "下雷雨" : text) + text2 + (snowy ? "，注意路滑" : "，出门带伞");
		}
		if (Rain15 != null && Rain15.Length >= 4)
		{
			double[] rain = Rain15;
			int num2 = rain.Length;
			int num3 = -1;
			for (int k = 0; k < num2; k++)
			{
				if (rain[k] >= 0.05)
				{
					num3 = k;
					break;
				}
			}
			if (num3 < 0)
			{
				return $"未来 {num2 * 15 / 60} 小时不会{text}";
			}
			int num4 = -1;
			for (int l = num3; l < num2; l++)
			{
				if (rain[l] < 0.05)
				{
					num4 = l;
					break;
				}
			}
			double num5 = rain.Max();
			string value;
			if (num5 * 4.0 >= 8.0)
			{
				value = "大";
			}
			else
			{
				value = ((num5 * 4.0 >= 2.5) ? "中" : "小");
			}
			return $"约 {Rain15Start.AddMinutes(num3 * 15):HH:mm} 开始{text}（{value}{(snowy ? "雪" : "雨")}）" + ((num4 > 0) ? $"，{Rain15Start.AddMinutes(num4 * 15):HH:mm} 前后停" : "");
		}
		for (int m = 0; m < Math.Min(3, Hours.Count); m++)
		{
			if (WetHour(Hours[m]))
			{
				if (m != 0)
				{
					return $"约 {Hours[m].Time.Hour} 点开始{text}";
				}
				return "正在" + text;
			}
		}
		if (Hours.Count <= 0)
		{
			return "";
		}
		return "未来两个小时不会" + text;
	}

	public static List<Idx> Indices()
	{
		List<Idx> list = new List<Idx>();
		if (!Weather.Ok)
		{
			return list;
		}
		WeatherDay weatherDay = Weather.Days.FirstOrDefault((WeatherDay x) => x.Date.Date == DateTime.Today);
		double temp = Weather.Temp;
		double val = ((Weather.Feels > -90.0) ? Weather.Feels : temp);
		double humidity = Weather.Humidity;
		double num = ((weatherDay != null && weatherDay.Max > -90.0) ? weatherDay.Max : temp);
		double num2 = ((weatherDay != null && weatherDay.Min > -90.0) ? weatherDay.Min : temp);
		double num3 = ((Air.Uv >= 0.0) ? Air.Uv : Air.UvMax);
		WxKind wxKind = Weather.Kind(Weather.Code);
		int num4 = ((Weather.Wind >= 0.0) ? Weather.WindLevel(Weather.Wind) : 0);
		bool flag = (weatherDay != null && weatherDay.Rain >= 60.0) || Wet(wxKind);
		int num5 = Enumerable.Count(Weather.Days, (WeatherDay x) => x.Date.Date > DateTime.Today && x.Date.Date <= DateTime.Today.AddDays(3.0) && (x.Rain >= 60.0 || Wet(Weather.Kind(x.Code))));
		int num6 = (Air.Ok ? Air.Aqi : (-1));
		double val2 = (num + num2) / 2.0;
		double num7 = Math.Min(val, val2);
		string text;
		if (num7 >= 28.0)
		{
			text = "炎热";
		}
		else if (num7 >= 23.0)
		{
			text = "短袖";
		}
		else if (num7 >= 18.0)
		{
			text = "薄外套";
		}
		else if (num7 >= 12.0)
		{
			text = "夹克";
		}
		else if (num7 >= 5.0)
		{
			text = "毛衣";
		}
		else
		{
			text = ((num7 >= -5.0) ? "棉衣" : "羽绒服");
		}
		string l = text;
		string t;
		if (num7 >= 28.0)
		{
			t = "短衣短裤，注意防暑";
		}
		else if (num7 >= 23.0)
		{
			t = "短袖或薄长袖";
		}
		else if (num7 >= 18.0)
		{
			t = "长袖加一件薄外套";
		}
		else if (num7 >= 12.0)
		{
			t = "夹克、风衣或卫衣";
		}
		else if (num7 >= 5.0)
		{
			t = "毛衣加外套";
		}
		else
		{
			t = ((num7 >= -5.0) ? "棉服、厚外套" : "羽绒服、帽子手套");
		}
		list.Add(new Idx("穿衣", l, t));
		double num8 = num - num2;
		int num9 = ((num8 >= 12.0) ? 2 : ((num8 >= 8.0) ? 1 : 0)) + ((num2 <= 0.0) ? 1 : 0) + ((num4 >= 5) ? 1 : 0);
		string l2;
		if (num9 >= 3)
		{
			l2 = "易发";
		}
		else if (num9 >= 2)
		{
			l2 = "较易发";
		}
		else
		{
			l2 = ((num9 >= 1) ? "少发" : "不易发");
		}
		list.Add(new Idx("感冒", l2, (num8 >= 8.0) ? $"昼夜温差 {Math.Round(num8)}°，注意增减衣物" : "天气平稳"));
		if (num3 >= 0.0)
		{
			string text2;
			if (num3 >= 8.0)
			{
				text2 = "很强";
			}
			else if (num3 >= 6.0)
			{
				text2 = "强";
			}
			else if (num3 >= 3.0)
			{
				text2 = "中等";
			}
			else
			{
				text2 = ((num3 >= 1.0) ? "弱" : "最弱");
			}
			string l3 = text2;
			string t2;
			if (num3 >= 6.0)
			{
				t2 = "外出涂防晒、戴帽子";
			}
			else
			{
				t2 = ((num3 >= 3.0) ? "中午前后注意防晒" : "无需特别防护");
			}
			list.Add(new Idx("紫外线", l3, t2));
		}
		string text3;
		if (flag || num5 >= 2)
		{
			text3 = "不宜";
		}
		else
		{
			text3 = ((num5 == 1 || num4 >= 5) ? "较不宜" : "适宜");
		}
		string l4 = text3;
		string t3;
		if (flag)
		{
			t3 = "今天有雨";
		}
		else if (num5 > 0)
		{
			t3 = "未来三天有雨";
		}
		else
		{
			t3 = ((num4 >= 5) ? "风大易沾灰" : "近几天无雨");
		}
		list.Add(new Idx("洗车", l4, t3));
		bool flag2 = num6 > 150;
		string text4;
		if ((flag | flag2) || temp >= 35.0 || temp <= -10.0 || num4 >= 6)
		{
			text4 = "不宜户外";
		}
		else
		{
			text4 = ((temp >= 30.0 || num6 > 100) ? "较适宜" : "适宜");
		}
		string l5 = text4;
		string t4;
		if (flag2)
		{
			t4 = "空气污染较重，改在室内";
		}
		else if (flag)
		{
			t4 = "有降水，改在室内";
		}
		else
		{
			t4 = ((temp >= 30.0) ? "避开中午高温" : "适合户外活动");
		}
		list.Add(new Idx("运动", l5, t4));
		string l6;
		if (flag || num2 <= -10.0 || num6 > 150)
		{
			l6 = "不宜";
		}
		else
		{
			l6 = ((num2 <= 0.0 || num6 > 100) ? "较不宜" : "适宜");
		}
		list.Add(new Idx("晨练", l6, (num2 <= 0.0) ? "清晨气温低，注意保暖" : "清晨空气清新"));
		bool flag3 = (wxKind == WxKind.Sunny || wxKind == WxKind.PartlyCloudy) && !flag;
		string text5;
		if (flag3 && humidity < 70.0)
		{
			text5 = "适宜";
		}
		else
		{
			text5 = ((wxKind <= WxKind.Cloudy && wxKind != WxKind.Fog && !flag) ? "基本适宜" : "不宜");
		}
		string l7 = text5;
		string t5;
		if (flag3)
		{
			t5 = "阳光充足";
		}
		else
		{
			t5 = (flag ? "有降水，室内晾干" : "云多湿度大");
		}
		list.Add(new Idx("晾晒", l7, t5));
		string text6;
		if (wxKind == WxKind.Thunder || num4 >= 7)
		{
			text6 = "不宜";
		}
		else
		{
			text6 = ((flag || wxKind == WxKind.Fog) ? "较适宜" : "适宜");
		}
		string l8 = text6;
		string t6;
		if (wxKind == WxKind.Fog)
		{
			t6 = "有雾，注意能见度";
		}
		else if (flag)
		{
			t6 = "带好雨具，注意路滑";
		}
		else
		{
			t6 = ((num4 >= 5) ? "风大，注意高空坠物" : "天气不错");
		}
		list.Add(new Idx("出行", l8, t6));
		string l9;
		if (flag || num4 >= 5 || temp <= 0.0 || temp >= 34.0)
		{
			l9 = "不宜";
		}
		else
		{
			l9 = ((num4 >= 3 || wxKind >= WxKind.Cloudy) ? "较适宜" : "适宜");
		}
		list.Add(new Idx("钓鱼", l9, (num4 >= 3) ? "风稍大" : "风小气温适中"));
		string text7;
		if (num >= 30.0)
		{
			text7 = "制冷";
		}
		else
		{
			text7 = ((num2 <= 5.0) ? "制热" : "不需要");
		}
		string l10 = text7;
		string t7;
		if (num >= 30.0)
		{
			t7 = "建议 26°C 左右";
		}
		else
		{
			t7 = ((num2 <= 5.0) ? "注意室内通风" : "开窗通风即可");
		}
		list.Add(new Idx("空调", l10, t7));
		int num10 = ((flag3 && num4 >= 3) ? 1 : 0) + ((Air.Pm10 >= 150.0 || num6 > 100) ? 1 : 0) + ((humidity >= 0.0 && humidity < 30.0) ? 1 : 0);
		string l11;
		if (num10 >= 2)
		{
			l11 = "易发";
		}
		else
		{
			l11 = ((num10 == 1) ? "较易发" : "不易发");
		}
		list.Add(new Idx("过敏", l11, (num10 > 0) ? "过敏体质减少外出、戴口罩" : "过敏几率较低"));
		string text8;
		if (humidity >= 0.0 && humidity < 35.0)
		{
			text8 = "保湿";
		}
		else if (num3 >= 5.0)
		{
			text8 = "防晒";
		}
		else
		{
			text8 = ((humidity >= 80.0) ? "控油" : "清爽");
		}
		string l12 = text8;
		string t8;
		if (humidity >= 0.0 && humidity < 35.0)
		{
			t8 = "空气干燥，注意补水";
		}
		else
		{
			t8 = ((num3 >= 5.0) ? "紫外线强，用防晒" : "日常护肤即可");
		}
		list.Add(new Idx("化妆", l12, t8));
		return list;
	}

	public static bool IdxGood(string level)
	{
		switch (level)
		{
		case "清爽":
		case "适宜":
		case "少发":
		case "最弱":
		case "不易发":
		case "较适宜":
		case "不需要":
		case "弱":
		case "基本适宜":
			return true;
		default:
			return false;
		}
	}
}
