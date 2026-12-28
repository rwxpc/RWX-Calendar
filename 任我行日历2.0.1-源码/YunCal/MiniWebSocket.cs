using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public sealed class MiniWebSocket : IDisposable
{
	public sealed class OptionsClass
	{
		internal readonly List<KeyValuePair<string, string>> Headers = new List<KeyValuePair<string, string>>();

		public void SetRequestHeader(string k, string v)
		{
			Headers.Add(new KeyValuePair<string, string>(k, v));
		}
	}

	private sealed class HandshakeException : Exception
	{
		public HandshakeException(string m)
			: base(m)
		{
		}
	}

	private TcpClient _tcp;

	private Stream _s;

	private readonly Random _rnd = new Random();

	private WebSocketMessageType _curType = WebSocketMessageType.Binary;

	private long _left;

	private bool _fin = true;

	private byte[] _mask;

	private readonly SemaphoreSlim _wlock = new SemaphoreSlim(1, 1);

	public OptionsClass Options { get; } = new OptionsClass();

	public WebSocketState State { get; private set; }

	public async Task ConnectAsync(Uri uri, CancellationToken ct)
	{
		Net.InitTls();
		int port = ((uri.Port > 0) ? uri.Port : 443);
		Exception ex = null;
		bool[] array = ((!Net.HasProxy(new Uri("https://" + uri.Host + "/"))) ? new bool[1] : new bool[2] { true, false });
		foreach (bool viaProxy in array)
		{
			try
			{
				await OpenAsync(uri, port, viaProxy, ct).ConfigureAwait(continueOnCapturedContext: false);
				ex = null;
			}
			catch (Exception ex2) when (!(ex2 is HandshakeException))
			{
				ex = ex2;
				Close();
				continue;
			}
			break;
		}
		if (ex != null)
		{
			throw ex;
		}
	}

	private async Task OpenAsync(Uri uri, int port, bool viaProxy, CancellationToken ct)
	{
		_tcp = new TcpClient();
		_tcp.NoDelay = true;
		using (ct.Register(() =>
		{
			try
			{
				_tcp?.Close();
			}
			catch
			{
			}
		}))
		{
			if (!viaProxy)
			{
				await _tcp.ConnectAsync(uri.Host, port).ConfigureAwait(continueOnCapturedContext: false);
			}
			else
			{
				Uri proxy = WebRequest.GetSystemWebProxy().GetProxy(new Uri("https://" + uri.Host + "/"));
				await _tcp.ConnectAsync(proxy.Host, proxy.Port).ConfigureAwait(continueOnCapturedContext: false);
				NetworkStream ns = _tcp.GetStream();
				byte[] bytes = Encoding.ASCII.GetBytes($"CONNECT {uri.Host}:{port} HTTP/1.1\r\nHost: {uri.Host}:{port}\r\n\r\n");
				await ns.WriteAsync(bytes, 0, bytes.Length, ct).ConfigureAwait(continueOnCapturedContext: false);
				string text = await ReadHead(ns, ct).ConfigureAwait(continueOnCapturedContext: false);
				if (!text.StartsWith("HTTP/1.") || text.Split(' ')[1] != "200")
				{
					throw new IOException("代理拒绝连接：" + text.Split('\r')[0]);
				}
			}
			SslStream ssl = new SslStream(_tcp.GetStream(), leaveInnerStreamOpen: false, (object _, X509Certificate cert, X509Chain chain, SslPolicyErrors err) => Paths.CertOk(err, chain, cert));
			await ssl.AuthenticateAsClientAsync(uri.Host, null, SslProtocols.Tls12 | SslProtocols.Tls13, checkCertificateRevocation: false).ConfigureAwait(continueOnCapturedContext: false);
			_s = ssl;
			string value = System.Convert.ToBase64String(Guid.NewGuid().ToByteArray());
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append("GET ").Append(uri.PathAndQuery).Append(" HTTP/1.1\r\n");
			stringBuilder.Append("Host: ").Append(uri.Host).Append("\r\n");
			stringBuilder.Append("Upgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Version: 13\r\n");
			stringBuilder.Append("Sec-WebSocket-Key: ").Append(value).Append("\r\n");
			foreach (KeyValuePair<string, string> header in Options.Headers)
			{
				stringBuilder.Append(header.Key).Append(": ").Append(header.Value)
					.Append("\r\n");
			}
			stringBuilder.Append("\r\n");
			byte[] bytes2 = Encoding.UTF8.GetBytes(stringBuilder.ToString());
			await _s.WriteAsync(bytes2, 0, bytes2.Length, ct).ConfigureAwait(continueOnCapturedContext: false);
			string[] array = (await ReadHead(_s, ct).ConfigureAwait(continueOnCapturedContext: false)).Split(' ');
			string text2 = ((array.Length > 1) ? array[1] : "?");
			if (text2 != "101")
			{
				throw new HandshakeException("The server returned status code '" + text2 + "' when status code '101' was expected.");
			}
			State = WebSocketState.Open;
		}
	}

	private static async Task<string> ReadHead(Stream s, CancellationToken ct)
	{
		MemoryStream ms = new MemoryStream();
		byte[] one = new byte[1];
		while (ms.Length < 16384)
		{
			if (await s.ReadAsync(one, 0, 1, ct).ConfigureAwait(continueOnCapturedContext: false) <= 0)
			{
				throw new IOException("连接被关闭");
			}
			ms.WriteByte(one[0]);
			byte[] buffer = ms.GetBuffer();
			long length = ms.Length;
			if (length >= 4 && buffer[length - 4] == 13 && buffer[length - 3] == 10 && buffer[length - 2] == 13 && buffer[length - 1] == 10)
			{
				break;
			}
		}
		return Encoding.ASCII.GetString(ms.ToArray());
	}

	private async Task SendFrame(int opcode, byte[] data, int off, int len, CancellationToken ct)
	{
		MemoryStream memoryStream = new MemoryStream();
		memoryStream.WriteByte((byte)(0x80 | opcode));
		if (len < 126)
		{
			memoryStream.WriteByte((byte)(0x80 | len));
		}
		else if (len <= 65535)
		{
			memoryStream.WriteByte(254);
			memoryStream.WriteByte((byte)(len >> 8));
			memoryStream.WriteByte((byte)len);
		}
		else
		{
			memoryStream.WriteByte(byte.MaxValue);
			for (int num = 7; num >= 0; num--)
			{
				memoryStream.WriteByte((byte)((long)len >> 8 * num));
			}
		}
		byte[] array = new byte[4];
		_rnd.NextBytes(array);
		memoryStream.Write(array, 0, 4);
		byte[] array2 = new byte[len];
		for (int i = 0; i < len; i++)
		{
			array2[i] = (byte)(data[off + i] ^ array[i & 3]);
		}
		memoryStream.Write(array2, 0, len);
		byte[] frame = memoryStream.ToArray();
		await _wlock.WaitAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			await _s.WriteAsync(frame, 0, frame.Length, ct).ConfigureAwait(continueOnCapturedContext: false);
			await _s.FlushAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		}
		finally
		{
			_wlock.Release();
		}
	}

	public Task SendAsync(byte[] data, WebSocketMessageType type, bool end, CancellationToken ct)
	{
		return SendFrame((type == WebSocketMessageType.Text) ? 1 : 2, data, 0, data.Length, ct);
	}

	public Task SendAsync(ArraySegment<byte> data, WebSocketMessageType type, bool end, CancellationToken ct)
	{
		return SendFrame((type == WebSocketMessageType.Text) ? 1 : 2, data.Array, data.Offset, data.Count, ct);
	}

	private async Task ReadFull(byte[] b, int n, CancellationToken ct)
	{
		int num;
		for (int o = 0; o < n; o += num)
		{
			num = await _s.ReadAsync(b, o, n - o, ct).ConfigureAwait(continueOnCapturedContext: false);
			if (num <= 0)
			{
				throw new IOException("连接被关闭");
			}
		}
	}

	public Task<WebSocketReceiveResult> ReceiveAsync(byte[] buf, CancellationToken ct)
	{
		return ReceiveAsync(new ArraySegment<byte>(buf), ct);
	}

	public async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> seg, CancellationToken ct)
	{
		using (ct.Register(() =>
		{
			try
			{
				_tcp?.Close();
			}
			catch
			{
			}
		}))
		{
			byte[] hb = new byte[8];
			while (_left == 0L)
			{
				await ReadFull(hb, 2, ct).ConfigureAwait(continueOnCapturedContext: false);
				bool fin = (hb[0] & 0x80) != 0;
				int op = hb[0] & 0xF;
				bool masked = (hb[1] & 0x80) != 0;
				long len = hb[1] & 0x7F;
				switch (len)
				{
				case 126L:
					await ReadFull(hb, 2, ct).ConfigureAwait(continueOnCapturedContext: false);
					len = (hb[0] << 8) | hb[1];
					break;
				case 127L:
				{
					await ReadFull(hb, 8, ct).ConfigureAwait(continueOnCapturedContext: false);
					len = 0L;
					for (int num = 0; num < 8; num++)
					{
						len = (len << 8) | hb[num];
					}
					break;
				}
				}
				_mask = null;
				if (masked)
				{
					_mask = new byte[4];
					await ReadFull(_mask, 4, ct).ConfigureAwait(continueOnCapturedContext: false);
				}
				if (op >= 8)
				{
					byte[] ctl = new byte[len];
					if (len > 0)
					{
						await ReadFull(ctl, (int)len, ct).ConfigureAwait(continueOnCapturedContext: false);
					}
					switch (op)
					{
					case 8:
						State = WebSocketState.CloseReceived;
						return new WebSocketReceiveResult(0, WebSocketMessageType.Close, endOfMessage: true);
					case 9:
						await SendFrame(10, ctl, 0, ctl.Length, ct).ConfigureAwait(continueOnCapturedContext: false);
						break;
					}
					continue;
				}
				switch (op)
				{
				case 1:
					_curType = WebSocketMessageType.Text;
					break;
				case 2:
					_curType = WebSocketMessageType.Binary;
					break;
				}
				_fin = fin;
				_left = len;
				if (len == 0L)
				{
					return new WebSocketReceiveResult(0, _curType, fin);
				}
			}
			int count = (int)System.Math.Min(_left, seg.Count);
			int num2 = await _s.ReadAsync(seg.Array, seg.Offset, count, ct).ConfigureAwait(continueOnCapturedContext: false);
			if (num2 <= 0)
			{
				throw new IOException("连接被关闭");
			}
			_left -= num2;
			return new WebSocketReceiveResult(num2, _curType, _left == 0L && _fin);
		}
	}

	public async Task CloseAsync(WebSocketCloseStatus st, string desc, CancellationToken ct)
	{
		try
		{
			if (State == WebSocketState.Open && _s != null)
			{
				await SendFrame(8, new byte[2]
				{
					(byte)((int)st >> 8),
					(byte)st
				}, 0, 2, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
		}
		catch
		{
		}
		State = WebSocketState.Closed;
		Close();
	}

	private void Close()
	{
		try
		{
			_s?.Dispose();
		}
		catch
		{
		}
		try
		{
			_tcp?.Close();
		}
		catch
		{
		}
		_s = null;
		_tcp = null;
	}

	public void Dispose()
	{
		Close();
	}
}
