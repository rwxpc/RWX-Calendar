using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace YunCal;

public static class Air
{
	public static bool Ok;

	public static int Aqi;

	public static double Pm25;

	public static double Pm10;

	public static double Uv = -1.0;

	public static double UvMax = -1.0;

	public static double O3 = -1.0;

	public static double No2 = -1.0;

	public static double So2 = -1.0;

	public static double Co = -1.0;

	private static readonly double[] I = new double[8] { 0.0, 50.0, 100.0, 150.0, 200.0, 300.0, 400.0, 500.0 };

	private static readonly double[] BpPm25 = new double[8] { 0.0, 35.0, 75.0, 115.0, 150.0, 250.0, 350.0, 500.0 };

	private static readonly double[] BpPm10 = new double[8] { 0.0, 50.0, 150.0, 250.0, 350.0, 420.0, 500.0, 600.0 };

	private static readonly double[] BpO3 = new double[8] { 0.0, 160.0, 200.0, 300.0, 400.0, 800.0, 1000.0, 1200.0 };

	private static readonly double[] BpNo2 = new double[8] { 0.0, 100.0, 200.0, 700.0, 1200.0, 2340.0, 3090.0, 3840.0 };

	private static readonly double[] BpSo2 = new double[8] { 0.0, 150.0, 500.0, 650.0, 800.0, 1600.0, 2100.0, 2620.0 };

	private static readonly double[] BpCo = new double[8] { 0.0, 5.0, 10.0, 35.0, 60.0, 90.0, 120.0, 150.0 };

	private static double Iaqi(double c, double[] bp)
	{
		if (c < 0.0 || double.IsNaN(c))
		{
			return 0.0;
		}
		for (int i = 1; i < bp.Length; i++)
		{
			if (c <= bp[i])
			{
				return (I[i] - I[i - 1]) / (bp[i] - bp[i - 1]) * (c - bp[i - 1]) + I[i - 1];
			}
		}
		return 500.0;
	}

	public static string Level(int aqi)
	{
		if (aqi > 50)
		{
			if (aqi > 100)
			{
				if (aqi > 150)
				{
					if (aqi > 200)
					{
						if (aqi > 300)
						{
							return "严重污染";
						}
						return "重度污染";
					}
					return "中度污染";
				}
				return "轻度污染";
			}
			return "良";
		}
		return "优";
	}

	public static Color LevelColor(int aqi)
	{
		if (aqi > 50)
		{
			if (aqi > 100)
			{
				if (aqi > 150)
				{
					if (aqi > 200)
					{
						if (aqi > 300)
						{
							return Color.FromArgb(126, 0, 35);
						}
						return Color.FromArgb(150, 50, 150);
					}
					return Color.FromArgb(230, 40, 40);
				}
				return Color.FromArgb(240, 120, 0);
			}
			return Color.FromArgb(200, 160, 0);
		}
		return Color.FromArgb(0, 170, 80);
	}

	public static string UvLevel(double uv)
	{
		if (!(uv < 0.0))
		{
			if (!(uv < 3.0))
			{
				if (!(uv < 5.0))
				{
					if (!(uv < 7.0))
					{
						if (!(uv < 10.0))
						{
							return "很强";
						}
						return "强";
					}
					return "中等";
				}
				return "弱";
			}
			return "最弱";
		}
		return "";
	}

	public static async Task RefreshAsync(double lat, double lon)
	{
		try
		{
			CultureInfo invariantCulture = CultureInfo.InvariantCulture;
			string requestUri = "https://air-quality-api.open-meteo.com/v1/air-quality?latitude=" + lat.ToString(invariantCulture) + "&longitude=" + lon.ToString(invariantCulture) + "&current=pm2_5,pm10,ozone,nitrogen_dioxide,sulphur_dioxide,carbon_monoxide,uv_index&hourly=pm2_5,pm10&past_days=1&forecast_days=1&timezone=auto";
			JsonElement jsonElement = Json.Root(await Paths.Http.GetStringAsync(requestUri));
			JsonElement property = jsonElement.GetProperty("current");
			Pm25 = N(property, "pm2_5");
			Pm10 = N(property, "pm10");
			O3 = N(property, "ozone");
			No2 = N(property, "nitrogen_dioxide");
			So2 = N(property, "sulphur_dioxide");
			double num = N(property, "carbon_monoxide");
			Co = ((num < 0.0) ? (-1.0) : (num / 1000.0));
			double c = Pm25;
			double c2 = Pm10;
			try
			{
				JsonElement property2 = jsonElement.GetProperty("hourly");
				DateTime[] t = (from x in property2.GetProperty("time").EnumerateArray()
					select DateTime.Parse(x.GetString())).ToArray();
				JsonElement[] a = property2.GetProperty("pm2_5").EnumerateArray().ToArray();
				JsonElement[] b = property2.GetProperty("pm10").EnumerateArray().ToArray();
				DateTime now = DateTime.Parse(property.GetProperty("time").GetString());
				List<int> source = (from i in Enumerable.Range(0, t.Length)
					where t[i] <= now && t[i] > now.AddHours(-24.0)
					select i).ToList();
				List<double> list = (from i in source
					where a[i].ValueKind == JsonValueKind.Number
					select a[i].GetDouble()).ToList();
				List<double> list2 = (from i in source
					where b[i].ValueKind == JsonValueKind.Number
					select b[i].GetDouble()).ToList();
				if (list.Count >= 12)
				{
					c = list.Average();
				}
				if (list2.Count >= 12)
				{
					c2 = list2.Average();
				}
			}
			catch
			{
			}
			Aqi = (int)Math.Ceiling(new double[6]
			{
				Iaqi(c, BpPm25),
				Iaqi(c2, BpPm10),
				Iaqi(N(property, "ozone"), BpO3),
				Iaqi(N(property, "nitrogen_dioxide"), BpNo2),
				Iaqi(N(property, "sulphur_dioxide"), BpSo2),
				Iaqi(N(property, "carbon_monoxide") / 1000.0, BpCo)
			}.Max());
			if (Uv < 0.0)
			{
				Uv = N(property, "uv_index");
			}
			Ok = true;
		}
		catch
		{
			Ok = false;
		}
		static double N(JsonElement e, string p)
		{
			if (!e.TryGetProperty(p, out var value) || value.ValueKind != JsonValueKind.Number)
			{
				return -1.0;
			}
			return value.GetDouble();
		}
	}
}
