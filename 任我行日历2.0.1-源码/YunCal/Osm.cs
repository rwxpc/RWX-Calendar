using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class Osm
{
	private static DateTime _downUntil = DateTime.MinValue;

	public static bool Down => DateTime.Now < _downUntil;

	public static void MarkDown()
	{
		_downUntil = DateTime.Now.AddHours(6.0);
	}

	public static async Task<JsonElement> GetAsync(string url, string ua)
	{
		if (Down)
		{
			throw new Exception("OpenStreetMap 暂不可用");
		}
		try
		{
			using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(6.0));
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url);
			req.Headers.UserAgent.ParseAdd(ua);
			using HttpResponseMessage resp = await Paths.Http.SendAsync(req, cts.Token);
			return Json.Root(await resp.Content.ReadAsStringAsync());
		}
		catch
		{
			MarkDown();
			throw;
		}
	}
}
