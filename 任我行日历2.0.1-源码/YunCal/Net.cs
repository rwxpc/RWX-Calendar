using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class Net
{
	private sealed class SmartHandler : HttpMessageHandler
	{
		private readonly HttpMessageInvoker _proxied;

		private readonly HttpMessageInvoker _direct;

		private static readonly string[] HttpOk = new string[4] { "api.open-meteo.com", "geocoding-api.open-meteo.com", "air-quality-api.open-meteo.com", "www.nmc.cn" };

		private static bool _preferDirect;

		private static readonly HashSet<string> _plainHosts = new HashSet<string>();

		public SmartHandler(HttpMessageHandler proxied, HttpMessageHandler direct)
		{
			_proxied = new HttpMessageInvoker(proxied);
			_direct = new HttpMessageInvoker(direct);
		}

#if !NET48
		protected override HttpResponseMessage Send(HttpRequestMessage req, CancellationToken ct)
		{
			if (!HasProxy(req.RequestUri) || _preferDirect)
			{
				return _direct.Send(req, ct);
			}
			try
			{
				return _proxied.Send(Clone(req, plain: false), ct);
			}
			catch (Exception) when (!ct.IsCancellationRequested)
			{
				return _direct.Send(Clone(req, plain: false), ct);
			}
		}
#endif

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
		{
			Uri u = req.RequestUri;
			bool proxy = HasProxy(u);
			List<(HttpMessageInvoker inv, string name)> routes = new List<(HttpMessageInvoker, string)>();
			if (proxy && !_preferDirect)
			{
				routes.Add((_proxied, "系统代理"));
				routes.Add((_direct, "直连"));
			}
			else if (proxy)
			{
				routes.Add((_direct, "直连"));
				routes.Add((_proxied, "系统代理"));
			}
			else
			{
				routes.Add((_direct, "直连"));
				routes.Add((_direct, "直连重试"));
			}
			bool flag = u.Scheme == "https" && Enumerable.Contains(HttpOk, u.Host);
			bool plainFirst;
			lock (_plainHosts)
			{
				plainFirst = flag && _plainHosts.Contains(u.Host);
			}
			Exception last = null;
			bool[] array;
			if (plainFirst)
			{
				array = new bool[1] { true };
			}
			else
			{
				array = ((!flag) ? new bool[1] : new bool[2] { false, true });
			}
			bool flag2 = default;
			foreach (bool plain in array)
			{
				foreach (var (httpMessageInvoker, name) in routes)
				{
					using CancellationTokenSource one = CancellationTokenSource.CreateLinkedTokenSource(ct);
					one.CancelAfter(TimeSpan.FromSeconds(15.0));
					try
					{
						HttpResponseMessage httpResponseMessage = await httpMessageInvoker.SendAsync(Clone(req, plain), one.Token).ConfigureAwait(continueOnCapturedContext: false);
						if (name == "系统代理" && httpResponseMessage.StatusCode >= HttpStatusCode.BadRequest)
						{
							last = new HttpRequestException($"代理返回 {(int)httpResponseMessage.StatusCode}");
							httpResponseMessage.Dispose();
							continue;
						}
						if ((name.StartsWith("直连") & proxy) && !_preferDirect)
						{
							_preferDirect = true;
							Paths.Log("系统代理不通，改为直连：" + u.Host);
						}
						if (name == "系统代理" && _preferDirect)
						{
							_preferDirect = false;
						}
						if (plain && !plainFirst)
						{
							lock (_plainHosts)
							{
								_plainHosts.Add(u.Host);
							}
							Paths.Log("HTTPS 不通，改用 HTTP：" + u.Host);
						}
						Route = name + (plain ? " · HTTP" : "");
						return httpResponseMessage;
					}
					catch (Exception ex) when (((Func<bool>)delegate
					{
						// Could not convert BlockContainer to single expression
						flag2 = !ct.IsCancellationRequested;
						if (flag2)
						{
							flag2 = ((ex is HttpRequestException || ex is OperationCanceledException || ex is IOException) ? true : false);
						}
						return flag2;
					}).Invoke())
					{
						last = ex;
						Paths.Log($"请求失败（{name}{(plain ? "·HTTP" : "")}）：{u.Host} {ex.Message} {ex.InnerException?.Message}");
						await Task.Delay(300, ct).ConfigureAwait(continueOnCapturedContext: false);
						goto end_IL_0224;
					}
					end_IL_0224:;
				}
			}
			if (last is OperationCanceledException)
			{
				throw new TaskCanceledException("连接超时：" + u.Host, last);
			}
			throw (last as HttpRequestException) ?? new HttpRequestException(last?.Message ?? "网络请求失败", last);
		}

		private static HttpRequestMessage Clone(HttpRequestMessage r, bool plain)
		{
			Uri uri = r.RequestUri;
			if (plain)
			{
				uri = new UriBuilder(uri)
				{
					Scheme = "http",
					Port = -1
				}.Uri;
			}
			HttpRequestMessage httpRequestMessage = new HttpRequestMessage(r.Method, uri)
			{
				Version = r.Version,
				Content = r.Content
			};
			foreach (KeyValuePair<string, IEnumerable<string>> header in r.Headers)
			{
				httpRequestMessage.Headers.TryAddWithoutValidation(header.Key, header.Value);
			}
			return httpRequestMessage;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_proxied.Dispose();
				_direct.Dispose();
			}
			base.Dispose(disposing);
		}
	}

	public const string BrowserUA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36";

	public static string Route = "";

	private static readonly Dictionary<string, (IPAddress[] ips, DateTime until)> _doh = new Dictionary<string, (IPAddress[], DateTime)>();

	private static readonly string[] DohServers = new string[4] { "https://223.5.5.5/resolve?type=1&name=", "https://223.6.6.6/resolve?type=1&name=", "https://1.12.12.12/resolve?type=1&name=", "https://1.1.1.1/dns-query?type=A&name=" };

	private static HttpClient _dohHttp;

#if NET48
	private static bool _tlsDone;

	public static void InitTls()
	{
		if (!_tlsDone)
		{
			_tlsDone = true;
			try
			{
				ServicePointManager.SecurityProtocol |= (SecurityProtocolType.Tls12 | (SecurityProtocolType)768 | (SecurityProtocolType)3072);
			}
			catch
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
			}
			ServicePointManager.DefaultConnectionLimit = 16;
			ServicePointManager.CheckCertificateRevocationList = false;
			ServicePointManager.Expect100Continue = false;
		}
	}
#else
	public static void InitTls()
	{
	}
#endif

	public static HttpClient CreateClient()
	{
		InitTls();
		HttpClient httpClient = new HttpClient(new SmartHandler(MakeSocket(useProxy: true), MakeSocket(useProxy: false)));
		httpClient.Timeout = TimeSpan.FromSeconds(100.0);
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("YunCal/4.1");
		return httpClient;
	}

#if NET48
	public static HttpMessageHandler MakeSocket(bool useProxy)
	{
		return new HttpClientHandler
		{
			UseProxy = useProxy,
			AutomaticDecompression = (DecompressionMethods.GZip | DecompressionMethods.Deflate),
			ServerCertificateCustomValidationCallback = (HttpRequestMessage req, X509Certificate2 cert, X509Chain chain, SslPolicyErrors err) => Paths.CertOk(err, chain, cert)
		};
	}
#else
	public static SocketsHttpHandler MakeSocket(bool useProxy)
	{
		return new SocketsHttpHandler
		{
			ConnectTimeout = TimeSpan.FromSeconds(15.0),
			PooledConnectionLifetime = TimeSpan.FromMinutes(5.0),
			PooledConnectionIdleTimeout = TimeSpan.FromSeconds(60.0),
			AutomaticDecompression = DecompressionMethods.All,
			UseProxy = useProxy,
			ConnectCallback = ConnectAsync,
			SslOptions = 
			{
				EnabledSslProtocols = (SslProtocols.Tls12 | SslProtocols.Tls13),
				CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
				RemoteCertificateValidationCallback = (object _, X509Certificate? cert, X509Chain? chain, SslPolicyErrors err) => Paths.CertOk(err, chain, cert)
			}
		};
	}
#endif

	public static bool HasProxy(Uri u)
	{
		try
		{
#if NET48
			Uri proxy = WebRequest.GetSystemWebProxy().GetProxy(u);
#else
			Uri proxy = HttpClient.DefaultProxy.GetProxy(u);
#endif
			return proxy != null && proxy != u && !proxy.Equals(u);
		}
		catch
		{
			return false;
		}
	}

#if !NET48
	public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext ctx, CancellationToken ct)
	{
		string host = ctx.DnsEndPoint.Host;
		int port = ctx.DnsEndPoint.Port;
		Exception last = null;
		HashSet<IPAddress> tried = new HashSet<IPAddress>();
		for (int round = 0; round < 2; round++)
		{
			IPAddress[] a;
			try
			{
				IPAddress[] array = ((round != 0) ? (await DohResolve(host, ct)) : (await SystemResolve(host, ct)));
				a = array;
			}
			catch (Exception ex) when (!ct.IsCancellationRequested)
			{
				last = ex;
				continue;
			}
			foreach (IPAddress item in Order(a))
			{
				if (!tried.Add(item))
				{
					continue;
				}
				Socket s = new Socket(item.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
				{
					NoDelay = true
				};
				using CancellationTokenSource one = CancellationTokenSource.CreateLinkedTokenSource(ct);
				one.CancelAfter((item.AddressFamily == AddressFamily.InterNetwork) ? 6000 : 3000);
				try
				{
					await s.ConnectAsync(new IPEndPoint(item, port), one.Token);
					return new NetworkStream(s, ownsSocket: true);
				}
				catch (Exception ex2) when (!ct.IsCancellationRequested)
				{
					s.Dispose();
					last = ex2;
				}
				catch
				{
					s.Dispose();
					throw;
				}
			}
		}
		throw new HttpRequestException("无法连接 " + host + "：" + last?.Message, last);
	}

	private static IEnumerable<IPAddress> Order(IPAddress[] a)
	{
		return a.Where((IPAddress x) => x.AddressFamily == AddressFamily.InterNetwork).Concat(a.Where((IPAddress x) => x.AddressFamily == AddressFamily.InterNetworkV6));
	}

	private static async Task<IPAddress[]> SystemResolve(string host, CancellationToken ct)
	{
		if (IPAddress.TryParse(host, out IPAddress address))
		{
			return new IPAddress[1] { address };
		}
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		cts.CancelAfter(6000);
		IPAddress[] r;
		try
		{
			r = await Dns.GetHostAddressesAsync(host, cts.Token);
		}
		catch (Exception) when (!ct.IsCancellationRequested)
		{
			return await DohResolve(host, ct);
		}
		IPAddress[] array = r.Where((IPAddress x) => !Bogus(x)).ToArray();
		if (array.Length != 0)
		{
			return array;
		}
		return await DohResolve(host, ct);
	}

	private static bool Bogus(IPAddress ip)
	{
		if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
		{
			return true;
		}
		if (ip.AddressFamily != AddressFamily.InterNetwork)
		{
			return false;
		}
		return ip.GetAddressBytes()[0] == 0;
	}

	public static async Task<IPAddress[]> DohResolve(string host, CancellationToken ct)
	{
		if (IPAddress.TryParse(host, out IPAddress address))
		{
			return new IPAddress[1] { address };
		}
		lock (_doh)
		{
			if (_doh.TryGetValue(host, out (IPAddress[], DateTime) value) && value.Item2 > DateTime.Now)
			{
				return value.Item1;
			}
		}
		if (_dohHttp == null)
		{
			_dohHttp = new HttpClient(new SocketsHttpHandler
			{
				UseProxy = false,
				ConnectTimeout = TimeSpan.FromSeconds(4.0),
				SslOptions = 
				{
					CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
					RemoteCertificateValidationCallback = (object _, X509Certificate? cert, X509Chain? chain, SslPolicyErrors err) => Paths.CertOk(err, chain, cert)
				}
			})
			{
				Timeout = TimeSpan.FromSeconds(6.0)
			};
		}
		string[] dohServers = DohServers;
		foreach (string text in dohServers)
		{
			try
			{
				using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, text + Uri.EscapeDataString(host));
				req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/dns-json"));
				using HttpResponseMessage resp = await _dohHttp.SendAsync(req, ct);
				if (!Json.Root(await resp.Content.ReadAsStringAsync(ct)).TryGetProperty("Answer", out var value2))
				{
					continue;
				}
				IPAddress[] array = (from a in value2.EnumerateArray()
					where a.TryGetProperty("type", out var value3) && value3.GetInt32() == 1
					select (!IPAddress.TryParse(a.GetProperty("data").GetString(), out IPAddress address2)) ? null : address2 into x
					where x != null
					select x).ToArray();
				if (array.Length == 0)
				{
					continue;
				}
				lock (_doh)
				{
					_doh[host] = (array, DateTime.Now.AddMinutes(30.0));
				}
				return array;
			}
			catch (Exception) when (!ct.IsCancellationRequested)
			{
			}
		}
		throw new HttpRequestException("无法解析服务器地址 " + host);
	}
#endif
}
