using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class EdgeTts
{
	private const string Token = "6A5AA1D4EAFF4E9FB37E23D68491D6F4";

	private const string ChromiumFull = "143.0.3650.75";

	private static readonly string[] Hosts = new string[2] { "wss://speech.platform.bing.com/consumer/speech/synthesize/readaloud/edge/v1?TrustedClientToken=", "wss://api.msedgeservices.com/tts/cognitiveservices/websocket/v1?Ocp-Apim-Subscription-Key=" };

	private static int _host;

	private static double _skew;

	public static string LastError = "";

	private static string Gec()
	{
		return EdgeGec.Generate((double)DateTimeOffset.UtcNow.ToUnixTimeSeconds() + _skew, "6A5AA1D4EAFF4E9FB37E23D68491D6F4");
	}

	private static string Stamp()
	{
		return DateTime.UtcNow.ToString("ddd MMM dd yyyy HH:mm:ss", CultureInfo.InvariantCulture) + " GMT+0000 (Coordinated Universal Time)";
	}

	public static byte[] Synthesize(string text, string voice = "zh-CN-XiaoxiaoNeural", string rate = "+0%", int timeoutSec = 25)
	{
		bool flag = false;
		timeoutSec = Math.Max(timeoutSec, 15 + text.Length / 6);
		int num = 0;
		for (int i = 0; i < 5; i++)
		{
			try
			{
				byte[] result = SynthesizeAsync(text, voice, rate, timeoutSec).GetAwaiter().GetResult();
				if (result != null)
				{
					return result;
				}
			}
			catch (Exception ex)
			{
				LastError = ex.Message;
			}
			if (LastError.Contains("403"))
			{
				if (!flag && FixSkew())
				{
					flag = true;
					continue;
				}
				_host = (_host + 1) % Hosts.Length;
				flag = false;
			}
			else if (LastError.Contains("status code") && !LastError.Contains("403") && i < Hosts.Length)
			{
				_host = (_host + 1) % Hosts.Length;
			}
			else if (!LastError.StartsWith("音频不完整") || ++num > 2)
			{
				break;
			}
		}
		return null;
	}

	private static bool FixSkew()
	{
		try
		{
			using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Head, "https://api.msedgeservices.com/");
			using HttpResponseMessage httpResponseMessage = Paths.Http.Send(request);
			DateTimeOffset? date = httpResponseMessage.Headers.Date;
			if (date.HasValue)
			{
				DateTimeOffset valueOrDefault = date.GetValueOrDefault();
				_skew = (valueOrDefault - DateTimeOffset.UtcNow).TotalSeconds;
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private static async Task<byte[]> SynthesizeAsync(string text, string voice, string rate, int timeoutSec)
	{
		CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSec));
		ClientWebSocket ws;
		try
		{
			ws = new ClientWebSocket();
			try
			{
				string value = "143.0.3650.75".Split('.')[0];
				ws.Options.SetRequestHeader("Pragma", "no-cache");
				ws.Options.SetRequestHeader("Cache-Control", "no-cache");
				ws.Options.SetRequestHeader("Origin", "chrome-extension://jdiccldimpdaibmpdkjnbmckianbfold");
				ws.Options.SetRequestHeader("User-Agent", $"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/{value}.0.0.0 Safari/537.36 Edg/{value}.0.0.0");
				ws.Options.SetRequestHeader("Accept-Language", "en-US,en;q=0.9");
				ws.Options.SetRequestHeader("Accept-Encoding", "gzip, deflate, br, zstd");
				ws.Options.SetRequestHeader("Cookie", "muid=" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)) + ";");
				string value2 = Guid.NewGuid().ToString("N");
				string uriString = Hosts[_host] + $"{"6A5AA1D4EAFF4E9FB37E23D68491D6F4"}&ConnectionId={value2}&Sec-MS-GEC={Gec()}&Sec-MS-GEC-Version=2-{"143.0.3650.75"}";
				await ws.ConnectAsync(new Uri(uriString), cts.Token);
				await Send("X-Timestamp:" + Stamp() + "\r\nContent-Type:application/json; charset=utf-8\r\nPath:speech.config\r\n\r\n{\"context\":{\"synthesis\":{\"audio\":{\"metadataoptions\":{\"sentenceBoundaryEnabled\":\"false\",\"wordBoundaryEnabled\":\"false\"},\"outputFormat\":\"audio-24khz-48kbitrate-mono-mp3\"}}}}\r\n");
				string value3 = SecurityElement.Escape(text);
				string value4 = $"<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='zh-CN'><voice name='{voice}'><prosody pitch='+0Hz' rate='{rate}' volume='+0%'>{value3}</prosody></voice></speak>";
				await Send($"X-RequestId:{Guid.NewGuid():N}\r\nContent-Type:application/ssml+xml\r\nX-Timestamp:{Stamp()}Z\r\nPath:ssml\r\n\r\n{value4}");
				MemoryStream audio = new MemoryStream();
				byte[] buf = new byte[65536];
				MemoryStream msg = new MemoryStream();
				bool ended = false;
				while (true)
				{
					msg.SetLength(0L);
					while (true)
					{
						WebSocketReceiveResult webSocketReceiveResult = await ws.ReceiveAsync(new ArraySegment<byte>(buf), cts.Token);
						if (webSocketReceiveResult.MessageType != WebSocketMessageType.Close)
						{
							msg.Write(buf, 0, webSocketReceiveResult.Count);
							if (!webSocketReceiveResult.EndOfMessage)
							{
								continue;
							}
							byte[] array = msg.ToArray();
							if (webSocketReceiveResult.MessageType != WebSocketMessageType.Text)
							{
								if (array.Length > 2)
								{
									int num = (array[0] << 8) | array[1];
									if (2 + num <= array.Length && Encoding.ASCII.GetString(array, 2, num).Contains("Path:audio"))
									{
										audio.Write(array, 2 + num, array.Length - 2 - num);
									}
								}
								break;
							}
							if (!Encoding.UTF8.GetString(array).Contains("Path:turn.end"))
							{
								break;
							}
							ended = true;
						}
						try
						{
							await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
						}
						catch
						{
						}
						byte[] array2 = audio.ToArray();
						if (array2.Length < 1000)
						{
							LastError = "未收到音频";
							return null;
						}
						if (!ended)
						{
							LastError = "音频不完整（服务器提前断开）";
							return null;
						}
						return array2;
					}
				}
			}
			finally
			{
				if (ws != null)
				{
					((IDisposable)ws).Dispose();
				}
			}
		}
		finally
		{
			if (cts != null)
			{
				((IDisposable)cts).Dispose();
			}
		}
		async Task Send(string s)
		{
			await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(s)), WebSocketMessageType.Text, endOfMessage: true, cts.Token);
		}
	}
}
