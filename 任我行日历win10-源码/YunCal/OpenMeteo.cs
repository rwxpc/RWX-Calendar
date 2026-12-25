using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class OpenMeteo
{
	private const string Query = "current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,wind_direction_10m,uv_index&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,wind_speed_10m_max,wind_direction_10m_dominant,uv_index_max&timezone=auto&forecast_days=16&past_days=31";

	public static string BuildUrl(string baseUrl, double lat, double lon)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		string text = lat.ToString("0.####", invariantCulture);
		string text2 = lon.ToString("0.####", invariantCulture);
		if (string.IsNullOrWhiteSpace(baseUrl))
		{
			return $"https://api.open-meteo.com/v1/forecast?latitude={text}&longitude={text2}&" + "current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,wind_direction_10m,uv_index&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,wind_speed_10m_max,wind_direction_10m_dominant,uv_index_max&timezone=auto&forecast_days=16&past_days=31";
		}
		string text3 = baseUrl.Trim();
		if (!text3.Contains("://"))
		{
			text3 = "https://" + text3;
		}
		if (text3.Contains("{lat}") || text3.Contains("{lon}"))
		{
			return text3.Replace("{lat}", text).Replace("{lon}", text2).Replace("{query}", "current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,wind_direction_10m,uv_index&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,wind_speed_10m_max,wind_direction_10m_dominant,uv_index_max&timezone=auto&forecast_days=16&past_days=31");
		}
		if (!text3.Contains("/v1/"))
		{
			text3 = text3.TrimEnd('/') + "/v1/forecast";
		}
		return text3 + (text3.Contains('?') ? "&" : "?") + $"latitude={text}&longitude={text2}&" + "current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,wind_direction_10m,uv_index&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,wind_speed_10m_max,wind_direction_10m_dominant,uv_index_max&timezone=auto&forecast_days=16&past_days=31";
	}

	public static async Task<CityWx> FetchAsync(string name, double lat, double lon, string baseUrl, string label)
	{
		using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(45.0)))
		{
			using HttpResponseMessage resp = await Paths.Http.GetAsync(BuildUrl(baseUrl, lat, lon), cts.Token);
			if (resp.StatusCode == HttpStatusCode.TooManyRequests)
			{
				throw new HttpRequestException("请求过于频繁（429，同一网络使用的人太多）");
			}
			resp.EnsureSuccessStatusCode();
			JsonElement e = Json.Root(await resp.Content.ReadAsStringAsync(cts.Token));
			if (e.TryGetProperty("error", out var value) && value.ValueKind == JsonValueKind.True)
			{
				throw new HttpRequestException(WxSources.Str(e, "reason"));
			}
			JsonElement property = e.GetProperty("current");
			CityWx cityWx = new CityWx
			{
				Name = name,
				Lat = lat,
				Lon = lon,
				Source = label
			};
			cityWx.Temp = V(property, "temperature_2m");
			cityWx.Feels = V(property, "apparent_temperature");
			cityWx.Humidity = Pos(V(property, "relative_humidity_2m"));
			cityWx.Wind = Pos(V(property, "wind_speed_10m"));
			cityWx.WindDir = Pos(V(property, "wind_direction_10m"));
			cityWx.Code = (int)Pos(V(property, "weather_code"));
			cityWx.Uv = Pos(V(property, "uv_index"));
			JsonElement d = e.GetProperty("daily");
			JsonElement[] array = A("time");
			JsonElement[] a = A("weather_code");
			JsonElement[] a2 = A("temperature_2m_max");
			JsonElement[] a3 = A("temperature_2m_min");
			JsonElement[] a4 = A("precipitation_probability_max");
			JsonElement[] a5 = A("wind_speed_10m_max");
			JsonElement[] a6 = A("wind_direction_10m_dominant");
			JsonElement[] a7 = A("uv_index_max");
			int num = 0;
			while (array != null && num < array.Length)
			{
				if (DateTime.TryParse(array[num].GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
				{
					WeatherDay item = new WeatherDay
					{
						Date = result.Date,
						Code = (int)N(a, num),
						Max = N(a2, num, -999.0),
						Min = N(a3, num, -999.0),
						Rain = N(a4, num),
						Wind = N(a5, num),
						WindDir = N(a6, num)
					};
					((result.Date < DateTime.Today) ? cityWx.Past : cityWx.Days).Add(item);
					if (result.Date == DateTime.Today)
					{
						cityWx.UvMax = N(a7, num);
					}
				}
				num++;
			}
			cityWx.Updated = DateTime.Now;
			cityWx.Ok = cityWx.Days.Count > 0 && cityWx.Temp != -999.0;
			return cityWx;
			JsonElement[] A(string p)
			{
				if (!d.TryGetProperty(p, out var value2) || value2.ValueKind != JsonValueKind.Array)
				{
					return null;
				}
				return value2.EnumerateArray().ToArray();
			}
		}
		static double N(JsonElement[] array2, int i, double def = -1.0)
		{
			if (array2 == null || i >= array2.Length || array2[i].ValueKind != JsonValueKind.Number)
			{
				return def;
			}
			return array2[i].GetDouble();
		}
		static double V(JsonElement o, string p)
		{
			if (!o.TryGetProperty(p, out var value2) || value2.ValueKind != JsonValueKind.Number)
			{
				return -999.0;
			}
			return value2.GetDouble();
		}
	}

	private static double Pos(double v)
	{
		if (v != -999.0)
		{
			return v;
		}
		return -1.0;
	}
}
