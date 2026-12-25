using System;
using System.Globalization;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class Cma
{
	public static string LastError = "";

	private const string Elements = "TEM,RHU,WINS,WIND,WEA,PRE_1H";

	private static string Md5Upper(string s)
	{
		return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(s)));
	}

	public static async Task<JsonElement> QueryAsync(string key, string pwd, double lat, double lon)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		string text = $"elements={"TEM,RHU,WINS,WIND,WEA,PRE_1H"}&interfaceId=getWeatherLBS&lat={lat.ToString("0.####", invariantCulture)}&lon={lon.ToString("0.####", invariantCulture)}&timestamp={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}&apikey={key.Trim()}&";
		string text2 = Md5Upper(text + "pwd=" + pwd);
		using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(30.0));
		JsonElement e = Json.Root(await Paths.Http.GetStringAsync("https://music.data.cma.cn/lbs/api?" + text + "sign=" + text2, cts.Token));
		int num;
		if (e.TryGetProperty("returnCode", out var value))
		{
			if (value.ValueKind == JsonValueKind.Number)
			{
				num = value.GetInt32();
			}
			else
			{
				num = (int.TryParse(value.GetString(), out var result) ? result : (-10001));
			}
		}
		else
		{
			num = -10001;
		}
		if (num != 0)
		{
			throw new HttpRequestException(num switch
			{
				-1 => "没有获取到数据", 
				-1001 => "无效的 API 账号", 
				-1002 => "账号或密码验证失败", 
				-3004 => "经纬度超出服务范围", 
				_ => $"返回码 {num} {WxSources.Str(e, "returnMessage")}", 
			});
		}
		if (!e.TryGetProperty("DS", out var value2) || value2.ValueKind != JsonValueKind.Array || value2.GetArrayLength() == 0)
		{
			throw new HttpRequestException("没有获取到数据");
		}
		return value2[0];
	}

	public static async Task<bool> ApplyAsync(CityWx c, string key, string pwd, double lat, double lon)
	{
		JsonElement e = await QueryAsync(key, pwd, lat, lon);
		double num = WxSources.Num(e, "TEM");
		double num2 = WxSources.Num(e, "RHU");
		double num3 = WxSources.Num(e, "WINS");
		double num4 = WxSources.Num(e, "WIND");
		if (num == -999.0)
		{
			return false;
		}
		c.Temp = num;
		if (num2 >= 0.0)
		{
			c.Humidity = num2;
		}
		if (num3 >= 0.0)
		{
			c.Wind = num3 * 3.6;
		}
		if (num4 >= 0.0)
		{
			c.WindDir = num4;
		}
		string text = WxSources.Str(e, "WEA");
		int num5 = (int.TryParse(text, out var result) ? WxSources.FromCma(result) : WxSources.FromText(text));
		if (num5 >= 0)
		{
			c.Code = num5;
		}
		c.Feels = num;
		if (num2 >= 0.0)
		{
			c.Feels = Math.Round(num + 0.33 * (num2 / 100.0 * 6.105 * Math.Exp(17.27 * num / (237.7 + num))) - 0.7 * Math.Max(0.0, num3) - 4.0, 1);
		}
		LastError = "";
		return true;
	}

	public static async Task<string> TestAsync(string key, string pwd, double lat, double lon)
	{
		try
		{
			await QueryAsync(key, pwd, lat, lon);
			return null;
		}
		catch (Exception e)
		{
			return Paths.NetError(e);
		}
	}
}
